#include "ota_service.h"

#include <ctype.h>
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "cJSON.h"
#include "esp_app_desc.h"
#include "esp_http_client.h"
#include "esp_log.h"
#include "esp_ota_ops.h"
#include "freertos/FreeRTOS.h"
#include "freertos/queue.h"
#include "freertos/semphr.h"
#include "freertos/task.h"
#include "mbedtls/base64.h"
#include "mbedtls/md.h"
#include "mbedtls/pk.h"
#include "mbedtls/sha256.h"
#include "sdkconfig.h"

#define OTA_MANIFEST_MAX_BYTES 2048
#define OTA_VERSION_MAX_LEN 23
#define OTA_FILE_MAX_LEN 63
#define OTA_SIGNATURE_MAX_BYTES 80
#define OTA_DOWNLOAD_BUFFER_BYTES 4096

extern const uint8_t ota_public_key_pem_start[] asm("_binary_ota_public_key_pem_start");
extern const uint8_t ota_public_key_pem_end[] asm("_binary_ota_public_key_pem_end");

static const char *TAG = "xytheta_ota";

typedef struct {
    char version[OTA_VERSION_MAX_LEN + 1];
    char file[OTA_FILE_MAX_LEN + 1];
    char sha256[65];
    uint8_t signature[OTA_SIGNATURE_MAX_BYTES];
    size_t signature_len;
    size_t size;
} ota_manifest_t;

static QueueHandle_t s_requests;
static SemaphoreHandle_t s_lock;
static ota_snapshot_t s_snapshot;

static const char *state_name(ota_state_t state)
{
    switch (state) {
    case OTA_STATE_IDLE: return "idle";
    case OTA_STATE_CHECK_REQUESTED: return "check-requested";
    case OTA_STATE_CHECKING: return "checking";
    case OTA_STATE_DOWNLOADING: return "downloading";
    case OTA_STATE_VERIFYING: return "verifying";
    case OTA_STATE_UP_TO_DATE: return "up-to-date";
    case OTA_STATE_REBOOTING: return "rebooting";
    case OTA_STATE_FAILED: return "failed";
    }
    return "unknown";
}

const char *ota_state_name(ota_state_t state)
{
    return state_name(state);
}

static void publish_state(ota_state_t state, const char *format, ...)
{
    xSemaphoreTake(s_lock, portMAX_DELAY);
    s_snapshot.state = state;
    if (format != NULL) {
        va_list args;
        va_start(args, format);
        vsnprintf(s_snapshot.detail, sizeof(s_snapshot.detail), format, args);
        va_end(args);
    }
    xSemaphoreGive(s_lock);
}

static void publish_progress(size_t written, size_t total)
{
    xSemaphoreTake(s_lock, portMAX_DELAY);
    s_snapshot.bytes_written = written;
    s_snapshot.total_bytes = total;
    xSemaphoreGive(s_lock);
}

static esp_err_t fail_stage(const char *stage, esp_err_t err)
{
    publish_state(OTA_STATE_FAILED, "%s: %s", stage, esp_err_to_name(err));
    ESP_LOGE(TAG, "%s: %s", stage, esp_err_to_name(err));
    return err == ESP_OK ? ESP_FAIL : err;
}

static bool active_state(ota_state_t state)
{
    return state == OTA_STATE_CHECK_REQUESTED || state == OTA_STATE_CHECKING ||
           state == OTA_STATE_DOWNLOADING || state == OTA_STATE_VERIFYING ||
           state == OTA_STATE_REBOOTING;
}

bool ota_service_request_check(void)
{
    if (s_requests == NULL || s_lock == NULL) {
        return false;
    }

    xSemaphoreTake(s_lock, portMAX_DELAY);
    if (active_state(s_snapshot.state)) {
        xSemaphoreGive(s_lock);
        return false;
    }
    s_snapshot.state = OTA_STATE_CHECK_REQUESTED;
    snprintf(s_snapshot.detail, sizeof(s_snapshot.detail), "update check queued");
    xSemaphoreGive(s_lock);

    if (xQueueSend(s_requests, &(uint8_t){1}, 0) != pdPASS) {
        publish_state(OTA_STATE_FAILED, "request queue unavailable");
        return false;
    }
    return true;
}

void ota_service_get_snapshot(ota_snapshot_t *snapshot)
{
    xSemaphoreTake(s_lock, portMAX_DELAY);
    *snapshot = s_snapshot;
    xSemaphoreGive(s_lock);
}

static bool all_digits(const char *text, size_t len)
{
    if (len == 0) {
        return false;
    }
    for (size_t i = 0; i < len; ++i) {
        if (!isdigit((unsigned char)text[i])) {
            return false;
        }
    }
    return true;
}

static bool parse_version(const char *text, unsigned long out[3])
{
    const char *part = text;
    for (int i = 0; i < 3; ++i) {
        const char *end = strchr(part, '.');
        if ((i < 2) != (end != NULL)) {
            return false;
        }
        const size_t len = end != NULL ? (size_t)(end - part) : strlen(part);
        if (len == 0 || len > 9 || !all_digits(part, len)) {
            return false;
        }
        char number[10] = {0};
        memcpy(number, part, len);
        out[i] = strtoul(number, NULL, 10);
        part = end != NULL ? end + 1 : part + len;
    }
    return *part == '\0';
}

static int compare_versions(const char *left, const char *right)
{
    unsigned long a[3] = {0};
    unsigned long b[3] = {0};
    if (!parse_version(left, a) || !parse_version(right, b)) {
        return 0;
    }
    for (int i = 0; i < 3; ++i) {
        if (a[i] < b[i]) {
            return -1;
        }
        if (a[i] > b[i]) {
            return 1;
        }
    }
    return 0;
}

static bool valid_sha256(const char *text)
{
    if (strlen(text) != 64) {
        return false;
    }
    for (size_t i = 0; i < 64; ++i) {
        if (!((text[i] >= '0' && text[i] <= '9') || (text[i] >= 'a' && text[i] <= 'f'))) {
            return false;
        }
    }
    return true;
}

static bool valid_filename(const char *text)
{
    const size_t len = strlen(text);
    if (len == 0 || len > OTA_FILE_MAX_LEN || text[0] == '.' || text[0] == '-') {
        return false;
    }
    for (size_t i = 0; i < len; ++i) {
        const unsigned char c = (unsigned char)text[i];
        if (!(isalnum(c) || c == '.' || c == '_' || c == '-')) {
            return false;
        }
    }
    return len > 4 && strcmp(text + len - 4, ".bin") == 0;
}

static int canonical_manifest(const ota_manifest_t *manifest, char *output, size_t output_size)
{
    return snprintf(output, output_size, "xytheta-esp32p4-ota-v1\n%s\n%s\n%zu\n%s\n", manifest->version,
                    manifest->file, manifest->size, manifest->sha256);
}

static esp_err_t verify_manifest_signature(const ota_manifest_t *manifest)
{
    char payload[256];
    const int payload_len = canonical_manifest(manifest, payload, sizeof(payload));
    if (payload_len <= 0 || (size_t)payload_len >= sizeof(payload)) {
        return ESP_ERR_INVALID_SIZE;
    }

    unsigned char digest[32];
    mbedtls_md_context_t md;
    mbedtls_md_init(&md);
    const mbedtls_md_info_t *info = mbedtls_md_info_from_type(MBEDTLS_MD_SHA256);
    int result = mbedtls_md_setup(&md, info, 0);
    if (result == 0) {
        result = mbedtls_md_starts(&md);
    }
    if (result == 0) {
        result = mbedtls_md_update(&md, (const unsigned char *)payload, (size_t)payload_len);
    }
    if (result == 0) {
        result = mbedtls_md_finish(&md, digest);
    }
    mbedtls_md_free(&md);
    if (result != 0) {
        return ESP_ERR_INVALID_STATE;
    }

    const size_t key_len = (size_t)(ota_public_key_pem_end - ota_public_key_pem_start);
    unsigned char *key = malloc(key_len + 1);
    if (key == NULL) {
        return ESP_ERR_NO_MEM;
    }
    memcpy(key, ota_public_key_pem_start, key_len);
    key[key_len] = '\0';

    mbedtls_pk_context pk;
    mbedtls_pk_init(&pk);
    result = mbedtls_pk_parse_public_key(&pk, key, key_len + 1);
    free(key);
    if (result == 0) {
        result = mbedtls_pk_verify(&pk, MBEDTLS_MD_SHA256, digest, 0, manifest->signature,
                                   manifest->signature_len);
    }
    mbedtls_pk_free(&pk);
    return result == 0 ? ESP_OK : ESP_ERR_INVALID_CRC;
}

static esp_err_t parse_manifest(const char *json, size_t json_len, ota_manifest_t *manifest,
                                const char *running_version)
{
    memset(manifest, 0, sizeof(*manifest));
    cJSON *root = cJSON_ParseWithLength(json, json_len);
    if (root == NULL || !cJSON_IsObject(root)) {
        cJSON_Delete(root);
        return ESP_ERR_INVALID_ARG;
    }

    const cJSON *schema = cJSON_GetObjectItemCaseSensitive(root, "schema");
    const cJSON *version = cJSON_GetObjectItemCaseSensitive(root, "version");
    const cJSON *file = cJSON_GetObjectItemCaseSensitive(root, "file");
    const cJSON *size = cJSON_GetObjectItemCaseSensitive(root, "size");
    const cJSON *sha256 = cJSON_GetObjectItemCaseSensitive(root, "sha256");
    const cJSON *signature = cJSON_GetObjectItemCaseSensitive(root, "signature");

    const esp_partition_t *partition = esp_ota_get_next_update_partition(NULL);
    esp_err_t err = ESP_ERR_INVALID_ARG;
    if (!cJSON_IsNumber(schema) || schema->valuedouble != 1.0 || !cJSON_IsString(version) ||
        !cJSON_IsString(file) || !cJSON_IsNumber(size) || !cJSON_IsString(sha256) ||
        !cJSON_IsString(signature) || partition == NULL) {
        goto out;
    }
    if (strlen(version->valuestring) > OTA_VERSION_MAX_LEN ||
        strlen(file->valuestring) > OTA_FILE_MAX_LEN || !valid_filename(file->valuestring) ||
        !valid_sha256(sha256->valuestring)) {
        goto out;
    }
    unsigned long ignored[3];
    if (!parse_version(version->valuestring, ignored)) {
        goto out;
    }
    if (size->valuedouble < 1.0 || size->valuedouble > (double)partition->size ||
        size->valuedouble != (double)(size_t)size->valuedouble) {
        goto out;
    }

    const unsigned char *signature_text = (const unsigned char *)signature->valuestring;
    const size_t signature_text_len = strlen(signature->valuestring);
    size_t decoded_len = sizeof(manifest->signature);
    if (mbedtls_base64_decode(manifest->signature, sizeof(manifest->signature), &decoded_len,
                              signature_text, signature_text_len) != 0 ||
        decoded_len == 0) {
        goto out;
    }
    manifest->signature_len = decoded_len;
    manifest->size = (size_t)size->valuedouble;
    strlcpy(manifest->version, version->valuestring, sizeof(manifest->version));
    strlcpy(manifest->file, file->valuestring, sizeof(manifest->file));
    strlcpy(manifest->sha256, sha256->valuestring, sizeof(manifest->sha256));

    if (compare_versions(manifest->version, running_version) <= 0) {
        err = ESP_ERR_INVALID_VERSION;
        goto out;
    }
    err = verify_manifest_signature(manifest);

out:
    cJSON_Delete(root);
    return err;
}

static esp_err_t get_manifest(const char *url, char *body, size_t body_size, size_t *body_len)
{
    esp_http_client_config_t config = {
        .url = url,
        .timeout_ms = 10000,
        .disable_auto_redirect = true,
    };
    esp_http_client_handle_t client = esp_http_client_init(&config);
    if (client == NULL) {
        return ESP_ERR_NO_MEM;
    }

    esp_err_t err = ESP_OK;
    if (esp_http_client_open(client, 0) != ESP_OK) {
        err = ESP_ERR_HTTP_CONNECT;
        goto out;
    }
    const int64_t content_length = esp_http_client_fetch_headers(client);
    if (esp_http_client_get_status_code(client) != 200) {
        err = ESP_ERR_HTTP_BASE;
        goto out;
    }
    if (content_length < -1 || content_length >= (int64_t)body_size - 1) {
        err = ESP_ERR_INVALID_SIZE;
        goto out;
    }

    size_t used = 0;
    while (used < body_size - 1) {
        const int read_len = esp_http_client_read(client, body + used, (int)(body_size - 1 - used));
        if (read_len < 0) {
            err = ESP_FAIL;
            goto out;
        }
        if (read_len == 0) {
            break;
        }
        used += (size_t)read_len;
    }
    body[used] = '\0';
    *body_len = used;

out:
    esp_http_client_close(client);
    esp_http_client_cleanup(client);
    return err;
}

static esp_err_t firmware_url(const char *manifest_url, const char *file, char *url, size_t url_size)
{
    const char *slash = strrchr(manifest_url, '/');
    if (slash == NULL || slash == manifest_url || strstr(manifest_url, "://") == NULL) {
        return ESP_ERR_INVALID_ARG;
    }
    const size_t directory_len = (size_t)(slash - manifest_url + 1);
    if (directory_len + strlen(file) >= url_size) {
        return ESP_ERR_INVALID_SIZE;
    }
    memcpy(url, manifest_url, directory_len);
    strlcpy(url + directory_len, file, url_size - directory_len);
    return ESP_OK;
}

static esp_err_t download_and_stage(const ota_manifest_t *manifest)
{
    char url[320];
    esp_err_t err = firmware_url(CONFIG_XYTHETA_OTA_MANIFEST_URL, manifest->file, url, sizeof(url));
    if (err != ESP_OK) {
        return err;
    }

    const esp_partition_t *partition = esp_ota_get_next_update_partition(NULL);
    if (partition == NULL || partition->size < manifest->size) {
        return ESP_ERR_INVALID_SIZE;
    }

    char *buffer = malloc(OTA_DOWNLOAD_BUFFER_BYTES);
    if (buffer == NULL) {
        return ESP_ERR_NO_MEM;
    }
    esp_ota_handle_t ota_handle = 0;
    esp_http_client_handle_t client = NULL;
    bool ota_started = false;
    bool client_open = false;
    mbedtls_sha256_context sha;
    mbedtls_sha256_init(&sha);

    publish_state(OTA_STATE_DOWNLOADING, "downloading %s", manifest->version);
    publish_progress(0, manifest->size);
    ESP_LOGI(TAG, "Downloading %s (%zu bytes) from %s", manifest->version, manifest->size, url);

    err = esp_ota_begin(partition, manifest->size, &ota_handle);
    if (err != ESP_OK) {
        goto out;
    }
    ota_started = true;
    if (mbedtls_sha256_starts(&sha, 0) != 0) {
        err = ESP_FAIL;
        goto out;
    }

    esp_http_client_config_t config = {
        .url = url,
        .timeout_ms = 15000,
        .buffer_size = OTA_DOWNLOAD_BUFFER_BYTES,
        .disable_auto_redirect = true,
    };
    client = esp_http_client_init(&config);
    if (client == NULL) {
        err = ESP_ERR_NO_MEM;
        goto out;
    }
    if (esp_http_client_open(client, 0) != ESP_OK) {
        err = ESP_ERR_HTTP_CONNECT;
        goto out;
    }
    client_open = true;
    const int64_t content_length = esp_http_client_fetch_headers(client);
    if (esp_http_client_get_status_code(client) != 200) {
        err = ESP_ERR_HTTP_BASE;
        goto out;
    }
    if (content_length >= 0 && (uint64_t)content_length != manifest->size) {
        err = ESP_ERR_INVALID_SIZE;
        goto out;
    }

    size_t total = 0;
    while (total < manifest->size) {
        const size_t remaining = manifest->size - total;
        const int wanted = remaining > OTA_DOWNLOAD_BUFFER_BYTES ? OTA_DOWNLOAD_BUFFER_BYTES : (int)remaining;
        const int received = esp_http_client_read(client, buffer, wanted);
        if (received <= 0) {
            err = ESP_ERR_INVALID_SIZE;
            goto out;
        }
        if (mbedtls_sha256_update(&sha, (const unsigned char *)buffer, (size_t)received) != 0) {
            err = ESP_FAIL;
            goto out;
        }
        err = esp_ota_write(ota_handle, buffer, (size_t)received);
        if (err != ESP_OK) {
            goto out;
        }
        total += (size_t)received;
        publish_progress(total, manifest->size);
    }
    esp_http_client_close(client);
    client_open = false;

    publish_state(OTA_STATE_VERIFYING, "checking image SHA-256");
    unsigned char actual[32];
    if (mbedtls_sha256_finish(&sha, actual) != 0) {
        err = ESP_FAIL;
        goto out;
    }
    unsigned char expected[32];
    for (size_t i = 0; i < sizeof(expected); ++i) {
        char hex[3] = {manifest->sha256[i * 2], manifest->sha256[i * 2 + 1], 0};
        expected[i] = (unsigned char)strtoul(hex, NULL, 16);
    }
    if (memcmp(actual, expected, sizeof(actual)) != 0) {
        err = ESP_ERR_INVALID_CRC;
        goto out;
    }
    err = esp_ota_end(ota_handle);
    ota_started = false;
    if (err != ESP_OK) {
        goto out;
    }
    err = esp_ota_set_boot_partition(partition);
    if (err != ESP_OK) {
        goto out;
    }
    ESP_LOGI(TAG, "Staged %s in %s; restarting", manifest->version, partition->label);

out:
    mbedtls_sha256_free(&sha);
    if (client_open) {
        esp_http_client_close(client);
    }
    if (client != NULL) {
        esp_http_client_cleanup(client);
    }
    if (ota_started) {
        esp_ota_abort(ota_handle);
    }
    free(buffer);
    return err;
}

static esp_err_t perform_check(void)
{
    const esp_app_desc_t *running = esp_app_get_description();
    publish_state(OTA_STATE_CHECKING, "fetching signed manifest");
    ESP_LOGI(TAG, "Checking %s (running %s)", CONFIG_XYTHETA_OTA_MANIFEST_URL, running->version);

    char *body = malloc(OTA_MANIFEST_MAX_BYTES);
    if (body == NULL) {
        return fail_stage("allocating manifest buffer", ESP_ERR_NO_MEM);
    }
    size_t body_len = 0;
    esp_err_t err = get_manifest(CONFIG_XYTHETA_OTA_MANIFEST_URL, body, OTA_MANIFEST_MAX_BYTES, &body_len);
    if (err != ESP_OK) {
        free(body);
        return fail_stage("fetching manifest", err);
    }

    ota_manifest_t manifest;
    err = parse_manifest(body, body_len, &manifest, running->version);
    free(body);
    if (err == ESP_ERR_INVALID_VERSION) {
        publish_state(OTA_STATE_UP_TO_DATE, "no newer signed release");
        ESP_LOGI(TAG, "No newer release is available");
        return ESP_OK;
    }
    if (err != ESP_OK) {
        return fail_stage("validating manifest", err);
    }
    xSemaphoreTake(s_lock, portMAX_DELAY);
    strlcpy(s_snapshot.available_version, manifest.version, sizeof(s_snapshot.available_version));
    xSemaphoreGive(s_lock);

    err = download_and_stage(&manifest);
    if (err != ESP_OK) {
        return fail_stage("staging update", err);
    }
    publish_state(OTA_STATE_REBOOTING, "verified %s; rebooting", manifest.version);
    return ESP_OK;
}

static void ota_task(void *arg)
{
    (void)arg;
    uint8_t ignored;
    for (;;) {
        xQueueReceive(s_requests, &ignored, portMAX_DELAY);
        if (perform_check() == ESP_OK) {
            xSemaphoreTake(s_lock, portMAX_DELAY);
            const bool reboot = s_snapshot.state == OTA_STATE_REBOOTING;
            xSemaphoreGive(s_lock);
            if (reboot) {
                vTaskDelay(pdMS_TO_TICKS(2000));
                esp_restart();
            }
        }
    }
}

esp_err_t ota_service_start(void)
{
    s_lock = xSemaphoreCreateMutex();
    s_requests = xQueueCreate(1, sizeof(uint8_t));
    if (s_lock == NULL || s_requests == NULL) {
        return ESP_ERR_NO_MEM;
    }
    const esp_partition_t *running = esp_ota_get_running_partition();
    memset(&s_snapshot, 0, sizeof(s_snapshot));
    s_snapshot.state = OTA_STATE_IDLE;
    strlcpy(s_snapshot.detail, "ready", sizeof(s_snapshot.detail));
    if (running != NULL) {
        strlcpy(s_snapshot.running_partition, running->label, sizeof(s_snapshot.running_partition));
    }
    if (xTaskCreate(ota_task, "xytheta_ota", 10240, NULL, 5, NULL) != pdPASS) {
        return ESP_ERR_NO_MEM;
    }
    return ESP_OK;
}

void ota_service_confirm_running_image(void)
{
    const esp_partition_t *running = esp_ota_get_running_partition();
    esp_ota_img_states_t state = ESP_OTA_IMG_UNDEFINED;
    if (running == NULL || esp_ota_get_state_partition(running, &state) != ESP_OK) {
        ESP_LOGW(TAG, "Could not read running image state");
        return;
    }
    if (state == ESP_OTA_IMG_PENDING_VERIFY) {
        const esp_err_t err = esp_ota_mark_app_valid_cancel_rollback();
        if (err == ESP_OK) {
            ESP_LOGI(TAG, "New image passed startup self-test; rollback cancelled");
        } else {
            ESP_LOGE(TAG, "Could not confirm image: %s", esp_err_to_name(err));
        }
    } else {
        ESP_LOGI(TAG, "Running image is not awaiting rollback confirmation");
    }
}
