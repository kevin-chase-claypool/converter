#include "http_service.h"

#include <stdio.h>

#include "cJSON.h"
#include "esp_app_desc.h"
#include "esp_http_server.h"
#include "esp_log.h"
#include "esp_timer.h"
#include "network.h"
#include "ota_service.h"

static const char *TAG = "xytheta_http";
static httpd_handle_t s_server;

static esp_err_t send_json(httpd_req_t *request, cJSON *root)
{
    char *body = cJSON_PrintUnformatted(root);
    cJSON_Delete(root);
    if (body == NULL) {
        return httpd_resp_send_err(request, HTTPD_500_INTERNAL_SERVER_ERROR, "JSON allocation failed");
    }

    httpd_resp_set_type(request, "application/json");
    httpd_resp_set_hdr(request, "Cache-Control", "no-store");
    const esp_err_t err = httpd_resp_sendstr(request, body);
    cJSON_free(body);
    return err;
}

static cJSON *add_ota_status(cJSON *root)
{
    ota_snapshot_t ota;
    ota_service_get_snapshot(&ota);

    cJSON *object = cJSON_AddObjectToObject(root, "ota");
    cJSON_AddStringToObject(object, "state", ota_state_name(ota.state));
    cJSON_AddStringToObject(object, "detail", ota.detail);
    cJSON_AddStringToObject(object, "running_partition", ota.running_partition);
    cJSON_AddStringToObject(object, "available_version", ota.available_version);
    cJSON_AddNumberToObject(object, "bytes_written", (double)ota.bytes_written);
    cJSON_AddNumberToObject(object, "total_bytes", (double)ota.total_bytes);
    return object;
}

static esp_err_t health_handler(httpd_req_t *request)
{
    const esp_app_desc_t *app = esp_app_get_description();
    network_status_t network;
    network_get_status(&network);

    cJSON *root = cJSON_CreateObject();
    if (root == NULL) {
        return httpd_resp_send_err(request, HTTPD_500_INTERNAL_SERVER_ERROR, "JSON allocation failed");
    }
    cJSON_AddNumberToObject(root, "schema", 1);
    cJSON_AddStringToObject(root, "service", "xytheta-esp32p4-eth");
    cJSON_AddStringToObject(root, "version", app->version);
    cJSON_AddNumberToObject(root, "uptime_ms", (double)(esp_timer_get_time() / 1000));

    cJSON *ethernet = cJSON_AddObjectToObject(root, "ethernet");
    cJSON_AddBoolToObject(ethernet, "link_up", network.link_up);
    cJSON_AddNumberToObject(ethernet, "speed_mbps", network.speed_mbps);
    cJSON_AddStringToObject(ethernet, "duplex", network.full_duplex ? "full" : "half");
    char mac[18];
    snprintf(mac, sizeof(mac), "%02x:%02x:%02x:%02x:%02x:%02x", network.mac[0], network.mac[1],
             network.mac[2], network.mac[3], network.mac[4], network.mac[5]);
    cJSON_AddStringToObject(ethernet, "mac", mac);
    cJSON_AddStringToObject(ethernet, "ipv4", network_ipv4_address());
    cJSON_AddStringToObject(ethernet, "netmask", network_ipv4_netmask());
    cJSON_AddStringToObject(ethernet, "gateway", network_ipv4_gateway());
    add_ota_status(root);
    return send_json(request, root);
}

static esp_err_t ota_status_handler(httpd_req_t *request)
{
    cJSON *root = cJSON_CreateObject();
    if (root == NULL) {
        return httpd_resp_send_err(request, HTTPD_500_INTERNAL_SERVER_ERROR, "JSON allocation failed");
    }
    add_ota_status(root);
    return send_json(request, root);
}

static esp_err_t ota_check_handler(httpd_req_t *request)
{
    if (!ota_service_request_check()) {
        httpd_resp_set_status(request, "409 Conflict");
        httpd_resp_set_type(request, "application/json");
        httpd_resp_set_hdr(request, "Cache-Control", "no-store");
        return httpd_resp_sendstr(request, "{\"accepted\":false,\"detail\":\"update already active\"}\n");
    }
    httpd_resp_set_status(request, "202 Accepted");
    httpd_resp_set_type(request, "application/json");
    httpd_resp_set_hdr(request, "Cache-Control", "no-store");
    return httpd_resp_sendstr(request, "{\"accepted\":true,\"detail\":\"update check queued\"}\n");
}

esp_err_t http_service_start(void)
{
    httpd_config_t config = HTTPD_DEFAULT_CONFIG();
    config.server_port = 80;
    config.max_open_sockets = 4;
    config.stack_size = 6144;
    config.lru_purge_enable = true;

    esp_err_t err = httpd_start(&s_server, &config);
    if (err != ESP_OK) {
        ESP_LOGE(TAG, "HTTP server start failed: %s", esp_err_to_name(err));
        return err;
    }

    const httpd_uri_t routes[] = {
        {.uri = "/", .method = HTTP_GET, .handler = health_handler},
        {.uri = "/health", .method = HTTP_GET, .handler = health_handler},
        {.uri = "/ota/status", .method = HTTP_GET, .handler = ota_status_handler},
        {.uri = "/ota/check", .method = HTTP_POST, .handler = ota_check_handler},
    };
    for (size_t i = 0; i < sizeof(routes) / sizeof(routes[0]); ++i) {
        err = httpd_register_uri_handler(s_server, &routes[i]);
        if (err != ESP_OK) {
            ESP_LOGE(TAG, "Register %s failed: %s", routes[i].uri, esp_err_to_name(err));
            httpd_stop(s_server);
            s_server = NULL;
            return err;
        }
    }
    ESP_LOGI(TAG, "HTTP service listening on port 80");
    return ESP_OK;
}
