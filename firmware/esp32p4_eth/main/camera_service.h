#pragma once

#include <stdbool.h>
#include <stdint.h>

#include "esp_err.h"
#include "esp_http_server.h"

typedef enum {
    CAMERA_STATE_NOT_STARTED,
    CAMERA_STATE_INITIALIZING,
    CAMERA_STATE_READY,
    CAMERA_STATE_ERROR,
} camera_state_t;

typedef struct {
    camera_state_t state;
    char detail[160];
    char sensor[16];
    uint16_t sensor_chip_id;
    bool low_luma_guard_enabled;
    uint32_t width;
    uint32_t height;
    uint32_t jpeg_quality;
    uint32_t frames_encoded;
    uint32_t last_jpeg_bytes;
    uint32_t exposure_lines;
    uint16_t analog_gain;
    uint32_t max_exposure_lines;
    uint16_t max_gain;
    uint8_t aec_agc_control;
    float last_frame_mean_luma;
    float good_luma_threshold;
    uint32_t skipped_low_luma_frames;
} camera_status_t;

const char *camera_state_name(camera_state_t state);
void camera_service_get_status(camera_status_t *status);
esp_err_t camera_service_start(void);
esp_err_t camera_service_frame_handler(httpd_req_t *request);
