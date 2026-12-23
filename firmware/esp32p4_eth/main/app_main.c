#include "esp_err.h"
#include "esp_event.h"
#include "esp_log.h"
#include "esp_netif.h"
#include "esp_ota_ops.h"
#include "esp_system.h"
#include "camera_service.h"
#include "http_service.h"
#include "nvs.h"
#include "nvs_flash.h"
#include "ota_service.h"
#include "network.h"
#include "freertos/FreeRTOS.h"
#include "freertos/task.h"

static const char *TAG = "xytheta_app";

static void confirm_or_rollback(void)
{
    const esp_partition_t *running = esp_ota_get_running_partition();
    esp_ota_img_states_t state = ESP_OTA_IMG_UNDEFINED;
    if (running != NULL && esp_ota_get_state_partition(running, &state) == ESP_OK &&
        state == ESP_OTA_IMG_PENDING_VERIFY) {
        ESP_LOGE(TAG, "Startup self-test failed; rolling back");
        esp_ota_mark_app_invalid_rollback_and_reboot();
    }
}

void app_main(void)
{
    esp_err_t err = nvs_flash_init();
    if (err == ESP_ERR_NVS_NO_FREE_PAGES || err == ESP_ERR_NVS_NEW_VERSION_FOUND) {
        ESP_ERROR_CHECK(nvs_flash_erase());
        err = nvs_flash_init();
    }
    ESP_ERROR_CHECK(err);
    ESP_ERROR_CHECK(esp_netif_init());
    ESP_ERROR_CHECK(esp_event_loop_create_default());

    err = network_start();
    if (err != ESP_OK) {
        ESP_LOGE(TAG, "Network startup failed: %s", esp_err_to_name(err));
        confirm_or_rollback();
        ESP_ERROR_CHECK(err);
    }
    err = ota_service_start();
    if (err != ESP_OK) {
        ESP_LOGE(TAG, "OTA service startup failed: %s", esp_err_to_name(err));
        confirm_or_rollback();
        ESP_ERROR_CHECK(err);
    }
    err = http_service_start();
    if (err != ESP_OK) {
        ESP_LOGE(TAG, "HTTP startup failed: %s", esp_err_to_name(err));
        confirm_or_rollback();
        ESP_ERROR_CHECK(err);
    }

    ota_service_confirm_running_image();
    err = camera_service_start();
    if (err != ESP_OK) {
        ESP_LOGW(TAG, "Camera unavailable; network endpoint remains healthy: %s", esp_err_to_name(err));
    }
    ESP_LOGI(TAG, "Ready at http://%s/health", network_ipv4_address());
    for (;;) {
        vTaskDelay(pdMS_TO_TICKS(10000));
    }
}
