#pragma once

#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

#include "esp_err.h"

typedef enum {
    OTA_STATE_IDLE,
    OTA_STATE_CHECK_REQUESTED,
    OTA_STATE_CHECKING,
    OTA_STATE_DOWNLOADING,
    OTA_STATE_VERIFYING,
    OTA_STATE_UP_TO_DATE,
    OTA_STATE_REBOOTING,
    OTA_STATE_FAILED,
} ota_state_t;

typedef struct {
    ota_state_t state;
    char detail[160];
    char available_version[24];
    char running_partition[17];
    size_t bytes_written;
    size_t total_bytes;
} ota_snapshot_t;

esp_err_t ota_service_start(void);
bool ota_service_request_check(void);
void ota_service_get_snapshot(ota_snapshot_t *snapshot);
const char *ota_state_name(ota_state_t state);
void ota_service_confirm_running_image(void);
