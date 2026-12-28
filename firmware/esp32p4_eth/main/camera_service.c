#include "camera_service.h"

#include <errno.h>
#include <fcntl.h>
#include <stdio.h>
#include <string.h>
#include <sys/ioctl.h>
#include <sys/mman.h>
#include <unistd.h>

#include "driver/jpeg_encode.h"
#include "driver/i2c_master.h"
#include "esp_check.h"
#include "esp_heap_caps.h"
#include "esp_log.h"
#include "esp_video_device.h"
#include "esp_video_init.h"
#include "freertos/FreeRTOS.h"
#include "freertos/semphr.h"
#include "linux/videodev2.h"

#define CAMERA_I2C_PORT 1
#define CAMERA_I2C_SCL_GPIO 8
#define CAMERA_I2C_SDA_GPIO 7
#define CAMERA_I2C_FREQ_HZ 100000
#define CAMERA_BUFFER_COUNT 3
#define CAMERA_JPEG_QUALITY 80
#define CAMERA_WARMUP_FRAMES 10
#define OV5647_I2C_ADDRESS 0x36
#define IMX477_I2C_ADDRESS 0x1a
#define OV5647_CHIP_ID 0x5647
#define IMX477_CHIP_ID 0x0477
#define CAMERA_I2C_TIMEOUT_MS 100
#define CAMERA_MAX_CAPTURE_ATTEMPTS 12
#define CAMERA_MIN_GOOD_LUMA 72.0f
#define CAMERA_GOOD_LUMA_RATIO 0.82f
#define CAMERA_MAX_REFERENCE_LUMA 110.0f
#define CAMERA_REFERENCE_DECAY_AFTER_REJECTIONS 8
#define CAMERA_USERPTR_ALIGN 256

typedef struct {
    uint16_t reg;
    uint8_t value;
} camera_sensor_register_t;

typedef enum {
    CAMERA_SENSOR_UNKNOWN,
    CAMERA_SENSOR_OV5647,
    CAMERA_SENSOR_IMX477,
} camera_sensor_kind_t;

#define OV5647_AEC_AGC_CONTROL_REG 0x3503

/*
 * The vendor 800x1280 RAW8 mode leaves the sensor's internal AEC/AGC ceilings
 * at 0x0040 exposure lines and 0x0022 gain. The full exposure ceiling and a
 * high gain ceiling are therefore required for the mounted scene. A 0x03ff
 * gain ceiling allows the autonomous loop to enter an intermittent dark state:
 * neutral-bed luma falls from about 96-99 to 63/255 roughly every third frame.
 * Lower ceilings and forced manual control were tested and rejected because
 * they held a dark green image. Keep automatic AEC/AGC/AWB in their calibrated
 * range and reject spoiled low-luma buffers at the capture boundary instead.
 */
static const camera_sensor_register_t s_sensor_exposure_tuning[] = {
    {0x3a14, 0x06}, /* AEC max exposure high: 0x06c1 = 1729 lines (VTS - 4) */
    {0x3a15, 0xc1}, /* AEC max exposure low */
    {0x3a18, 0x03}, /* AGC max gain high: 0x03ff */
    {0x3a19, 0xff}, /* AGC max gain low */
};

static const char *TAG = "xytheta_camera";

static SemaphoreHandle_t s_status_lock;
static SemaphoreHandle_t s_capture_lock;
static camera_status_t s_status;

static int s_video_fd = -1;
static uint8_t *s_video_buffers[CAMERA_BUFFER_COUNT];
static uint32_t s_video_buffer_size;
static uint8_t *s_userptr_arena;
static enum v4l2_memory s_memory_type = V4L2_MEMORY_MMAP;
static struct v4l2_format s_video_format;
static bool s_streaming;

static jpeg_encoder_handle_t s_jpeg_encoder;
static jpeg_encode_cfg_t s_jpeg_config;
static uint8_t *s_jpeg_buffer;
static uint32_t s_jpeg_buffer_size;
static i2c_master_bus_handle_t s_i2c_bus;
static i2c_master_dev_handle_t s_sensor_i2c;
static char s_failure_detail[160];
static float s_good_luma_reference;
static uint32_t s_low_luma_rejection_streak;
static camera_sensor_kind_t s_sensor_kind;

void imx477_bringup_stage(const char *stage);

static void set_state(camera_state_t state, const char *detail)
{
    if (s_status_lock != NULL) {
        xSemaphoreTake(s_status_lock, portMAX_DELAY);
    }
    s_status.state = state;
    strlcpy(s_status.detail, detail, sizeof(s_status.detail));
    if (s_status_lock != NULL) {
        xSemaphoreGive(s_status_lock);
    }
}

void imx477_bringup_stage(const char *stage)
{
    set_state(
        CAMERA_STATE_INITIALIZING,
        stage != NULL ? stage : "IMX477 driver stage");
}

const char *camera_state_name(camera_state_t state)
{
    switch (state) {
    case CAMERA_STATE_NOT_STARTED: return "not-started";
    case CAMERA_STATE_INITIALIZING: return "initializing";
    case CAMERA_STATE_READY: return "ready";
    case CAMERA_STATE_ERROR: return "error";
    }
    return "unknown";
}

void camera_service_get_status(camera_status_t *status)
{
    if (s_status_lock != NULL) {
        xSemaphoreTake(s_status_lock, portMAX_DELAY);
    }
    *status = s_status;
    if (s_status_lock != NULL) {
        xSemaphoreGive(s_status_lock);
    }
}

static esp_err_t configure_jpeg(const struct v4l2_format *format)
{
    memset(&s_jpeg_config, 0, sizeof(s_jpeg_config));
    s_jpeg_config.width = format->fmt.pix.width;
    s_jpeg_config.height = format->fmt.pix.height;
    s_jpeg_config.image_quality = CAMERA_JPEG_QUALITY;

    uint32_t input_size;
    switch (format->fmt.pix.pixelformat) {
    case V4L2_PIX_FMT_RGB565:
        s_jpeg_config.src_type = JPEG_ENCODE_IN_FORMAT_RGB565;
        s_jpeg_config.sub_sample = JPEG_DOWN_SAMPLING_YUV422;
        input_size = s_jpeg_config.width * s_jpeg_config.height * 2;
        break;
    case V4L2_PIX_FMT_RGB24:
        s_jpeg_config.src_type = JPEG_ENCODE_IN_FORMAT_RGB888;
        s_jpeg_config.sub_sample = JPEG_DOWN_SAMPLING_YUV444;
        input_size = s_jpeg_config.width * s_jpeg_config.height * 3;
        break;
    case V4L2_PIX_FMT_UYVY:
        s_jpeg_config.src_type = JPEG_ENCODE_IN_FORMAT_YUV422;
        s_jpeg_config.sub_sample = JPEG_DOWN_SAMPLING_YUV422;
        input_size = s_jpeg_config.width * s_jpeg_config.height * 2;
        break;
    default:
        return ESP_ERR_NOT_SUPPORTED;
    }

    s_jpeg_buffer_size = input_size * 3 / 4;
    jpeg_encode_memory_alloc_cfg_t memory = {
        .buffer_direction = JPEG_DEC_ALLOC_OUTPUT_BUFFER,
    };
    size_t allocated = 0;
    s_jpeg_buffer = jpeg_alloc_encoder_mem(s_jpeg_buffer_size, &memory, &allocated);
    ESP_RETURN_ON_FALSE(s_jpeg_buffer != NULL, ESP_ERR_NO_MEM, TAG, "Allocate JPEG output buffer");
    s_jpeg_buffer_size = (uint32_t)allocated;
    return ESP_OK;
}

static void scan_sccb(char *output, size_t output_size)
{
    size_t used = 0;
    int found = 0;
    for (uint8_t address = 0x08; address <= 0x77; ++address) {
        if (i2c_master_probe(s_i2c_bus, address, pdMS_TO_TICKS(20)) == ESP_OK) {
            const int written = snprintf(output + used, output_size - used, "%s0x%02x",
                                         found == 0 ? "" : ",", address);
            if (written < 0 || (size_t)written >= output_size - used) {
                break;
            }
            used += (size_t)written;
            found++;
        }
    }
    if (found == 0) {
        strlcpy(output, "none", output_size);
    }
}

static esp_err_t write_sensor_registers(
    const camera_sensor_register_t *settings,
    size_t setting_count)
{
    esp_err_t ret = ESP_OK;
    for (size_t i = 0; i < setting_count; ++i) {
        const camera_sensor_register_t *setting = &settings[i];
        const uint8_t payload[3] = {
            (uint8_t)(setting->reg >> 8),
            (uint8_t)(setting->reg & 0xff),
            setting->value,
        };
        ret = i2c_master_transmit(s_sensor_i2c, payload, sizeof(payload), CAMERA_I2C_TIMEOUT_MS);
        if (ret != ESP_OK) {
            ESP_LOGW(TAG, "Sensor tuning write 0x%04x failed: %s", setting->reg, esp_err_to_name(ret));
            return ret;
        }
    }
    return ESP_OK;
}

static esp_err_t read_sensor_register(uint16_t reg, uint8_t *value)
{
    const uint8_t address[2] = {
        (uint8_t)(reg >> 8),
        (uint8_t)(reg & 0xff),
    };
    return i2c_master_transmit_receive(
        s_sensor_i2c, address, sizeof(address), value, 1, CAMERA_I2C_TIMEOUT_MS);
}

static esp_err_t add_sensor_i2c_device(uint8_t address)
{
    if (s_sensor_i2c != NULL) {
        return ESP_OK;
    }
    const i2c_device_config_t device = {
        .dev_addr_length = I2C_ADDR_BIT_LEN_7,
        .device_address = address,
        .scl_speed_hz = CAMERA_I2C_FREQ_HZ,
    };
    return i2c_master_bus_add_device(s_i2c_bus, &device, &s_sensor_i2c);
}

static esp_err_t probe_sensor_kind(
    uint8_t address,
    uint16_t id_high_reg,
    uint16_t id_low_reg,
    uint16_t expected_id)
{
    if (i2c_master_probe(s_i2c_bus, address, pdMS_TO_TICKS(20)) != ESP_OK) {
        return ESP_ERR_NOT_FOUND;
    }
    esp_err_t ret = add_sensor_i2c_device(address);
    if (ret != ESP_OK) {
        return ret;
    }
    uint8_t high = 0;
    uint8_t low = 0;
    ret = read_sensor_register(id_high_reg, &high);
    if (ret == ESP_OK) {
        ret = read_sensor_register(id_low_reg, &low);
    }
    const bool matched = ret == ESP_OK &&
                         ((((uint32_t)high << 8) | low) == expected_id);
    i2c_master_bus_rm_device(s_sensor_i2c);
    s_sensor_i2c = NULL;
    if (matched) {
        s_status.sensor_chip_id = expected_id;
        return ESP_OK;
    }
    return ret == ESP_OK ? ESP_ERR_NOT_FOUND : ret;
}

static void detect_sensor_kind(void)
{
    strlcpy(s_status.sensor, "unknown", sizeof(s_status.sensor));
    s_status.low_luma_guard_enabled = false;
    s_sensor_kind = CAMERA_SENSOR_UNKNOWN;
    if (probe_sensor_kind(
            OV5647_I2C_ADDRESS, 0x300a, 0x300b, OV5647_CHIP_ID) == ESP_OK) {
        s_sensor_kind = CAMERA_SENSOR_OV5647;
        strlcpy(s_status.sensor, "OV5647", sizeof(s_status.sensor));
        s_status.low_luma_guard_enabled = true;
        ESP_LOGI(TAG, "Detected OV5647 at SCCB 0x%02x (chip ID 0x%04x)",
                 OV5647_I2C_ADDRESS, OV5647_CHIP_ID);
        return;
    }
    if (probe_sensor_kind(
            IMX477_I2C_ADDRESS, 0x0016, 0x0017, IMX477_CHIP_ID) == ESP_OK) {
        s_sensor_kind = CAMERA_SENSOR_IMX477;
        strlcpy(s_status.sensor, "IMX477", sizeof(s_status.sensor));
        s_status.low_luma_guard_enabled = false;
        ESP_LOGI(TAG, "Detected IMX477 at SCCB 0x%02x (chip ID 0x%04x)",
                 IMX477_I2C_ADDRESS, IMX477_CHIP_ID);
        return;
    }
    ESP_LOGW(TAG, "No supported OV5647 or IMX477 chip ID detected before video init");
}

static esp_err_t tune_sensor_exposure(void)
{
    esp_err_t ret = add_sensor_i2c_device(OV5647_I2C_ADDRESS);
    if (ret != ESP_OK) {
        ESP_LOGW(TAG, "Sensor tuning bus handle failed: %s", esp_err_to_name(ret));
        return ret;
    }
    ret = write_sensor_registers(
        s_sensor_exposure_tuning,
        sizeof(s_sensor_exposure_tuning) / sizeof(s_sensor_exposure_tuning[0]));
    if (ret != ESP_OK) {
        return ret;
    }
    ESP_LOGI(TAG,
             "OV5647 automatic capture enabled: max exposure 1729 lines, max gain 0x03ff");
    return ESP_OK;
}

static uint32_t sensor_pair(const uint8_t *registers)
{
    return ((uint32_t)registers[0] << 8) | registers[1];
}

static void capture_sensor_exposure_status(void)
{
    if (s_sensor_kind != CAMERA_SENSOR_OV5647) {
        return;
    }
    uint8_t exposure[3];
    uint8_t gain[2];
    uint8_t max_exposure[2];
    uint8_t max_gain[2];
    uint8_t control;
    if (read_sensor_register(0x3500, &exposure[0]) != ESP_OK ||
        read_sensor_register(0x3501, &exposure[1]) != ESP_OK ||
        read_sensor_register(0x3502, &exposure[2]) != ESP_OK ||
        read_sensor_register(0x350a, &gain[0]) != ESP_OK ||
        read_sensor_register(0x350b, &gain[1]) != ESP_OK ||
        read_sensor_register(0x3a14, &max_exposure[0]) != ESP_OK ||
        read_sensor_register(0x3a15, &max_exposure[1]) != ESP_OK ||
        read_sensor_register(0x3a18, &max_gain[0]) != ESP_OK ||
        read_sensor_register(0x3a19, &max_gain[1]) != ESP_OK ||
        read_sensor_register(OV5647_AEC_AGC_CONTROL_REG, &control) != ESP_OK) {
        return;
    }
    xSemaphoreTake(s_status_lock, portMAX_DELAY);
    uint32_t exposure_raw =
        (((uint32_t)exposure[0] & 0x0f) << 16) |
        ((uint32_t)exposure[1] << 8) |
        exposure[2];
    /* OV5647 reports integration time in 1/16-line units. */
    s_status.exposure_lines = exposure_raw >> 4;
    s_status.analog_gain = (uint16_t)sensor_pair(gain);
    s_status.max_exposure_lines = sensor_pair(max_exposure);
    s_status.max_gain = (uint16_t)sensor_pair(max_gain);
    s_status.aec_agc_control = control;
    xSemaphoreGive(s_status_lock);
}

static float measure_frame_mean_luma(const uint8_t *frame)
{
    if (frame == NULL || s_video_format.fmt.pix.pixelformat != V4L2_PIX_FMT_RGB565) {
        return -1.0f;
    }

    const uint16_t *pixels = (const uint16_t *)frame;
    const uint32_t pixel_count =
        s_video_format.fmt.pix.width * s_video_format.fmt.pix.height;
    uint64_t luma_sum = 0;
    uint32_t sample_count = 0;
    for (uint32_t index = 0; index < pixel_count; index += 97) {
        const uint16_t pixel = pixels[index];
        const uint32_t red = ((pixel >> 11) & 0x1f) * 527 + 23;
        const uint32_t green = ((pixel >> 5) & 0x3f) * 259 + 33;
        const uint32_t blue = (pixel & 0x1f) * 527 + 23;
        const uint32_t red8 = red >> 6;
        const uint32_t green8 = green >> 6;
        const uint32_t blue8 = blue >> 6;
        luma_sum += (77 * red8 + 150 * green8 + 29 * blue8) >> 8;
        sample_count++;
    }
    return sample_count == 0 ? -1.0f : (float)luma_sum / (float)sample_count;
}

static float good_luma_threshold(void)
{
    const float relative = s_good_luma_reference * CAMERA_GOOD_LUMA_RATIO;
    return relative > CAMERA_MIN_GOOD_LUMA ? relative : CAMERA_MIN_GOOD_LUMA;
}

static bool accept_frame_luma(float mean_luma)
{
    if (mean_luma < 0.0f) {
        return true;
    }
    if (mean_luma > s_good_luma_reference &&
        mean_luma <= CAMERA_MAX_REFERENCE_LUMA) {
        s_good_luma_reference = mean_luma;
    }
    const float threshold = good_luma_threshold();
    if (mean_luma >= threshold) {
        s_low_luma_rejection_streak = 0;
        const float update = s_good_luma_reference * 0.995f + mean_luma * 0.005f;
        if (update < s_good_luma_reference) {
            s_good_luma_reference = update;
        }
        return true;
    }
    s_low_luma_rejection_streak++;
    if (s_low_luma_rejection_streak >=
        CAMERA_REFERENCE_DECAY_AFTER_REJECTIONS) {
        s_good_luma_reference *= 0.90f;
        if (s_good_luma_reference < CAMERA_MIN_GOOD_LUMA) {
            s_good_luma_reference = CAMERA_MIN_GOOD_LUMA;
        }
        s_low_luma_rejection_streak = 0;
    }
    return false;
}

static esp_err_t initialize_camera(void)
{
    esp_err_t ret = ESP_OK;
    i2c_master_bus_config_t i2c_bus = {
        .clk_source = I2C_CLK_SRC_DEFAULT,
        .i2c_port = CAMERA_I2C_PORT,
        .scl_io_num = CAMERA_I2C_SCL_GPIO,
        .sda_io_num = CAMERA_I2C_SDA_GPIO,
        .glitch_ignore_cnt = 7,
        .flags.enable_internal_pullup = true,
    };
    ret = i2c_new_master_bus(&i2c_bus, &s_i2c_bus);
    if (ret != ESP_OK) {
        snprintf(s_failure_detail, sizeof(s_failure_detail),
                 "SCCB bus %d on SCL=%d/SDA=%d creation failed: %s",
                 CAMERA_I2C_PORT, CAMERA_I2C_SCL_GPIO, CAMERA_I2C_SDA_GPIO,
                 esp_err_to_name(ret));
        return ret;
    }
    detect_sensor_kind();

    esp_video_init_csi_config_t csi = {
        .sccb_config = {
            .init_sccb = false,
            .i2c_handle = s_i2c_bus,
            .freq = CAMERA_I2C_FREQ_HZ,
        },
        .reset_pin = GPIO_NUM_NC,
        .pwdn_pin = GPIO_NUM_NC,
    };
    esp_video_init_config_t config = {
        .csi = &csi,
    };

    if (s_sensor_kind == CAMERA_SENSOR_IMX477) {
        /*
         * Keep the two initialization stages observable during IMX477
         * bring-up.  Full esp_video_init() also creates H.264 and JPEG video
         * devices that this service does not use; the camera path owns its
         * hardware JPEG encoder directly below.  A blocking stage remains
         * visible in /camera/status while the network/OTA tasks stay live.
         */
        set_state(CAMERA_STATE_INITIALIZING, "initializing IMX477 hardware ISP");
        ret = esp_video_init_with_flags(&config, ESP_VIDEO_INIT_FLAGS_ISP);
        if (ret != ESP_OK) {
            char addresses[96];
            scan_sccb(addresses, sizeof(addresses));
            snprintf(s_failure_detail, sizeof(s_failure_detail),
                     "IMX477 ISP initialization failed (%s); SCCB addresses: %s",
                     esp_err_to_name(ret), addresses);
            return ret;
        }
        set_state(CAMERA_STATE_INITIALIZING, "initializing IMX477 MIPI-CSI sensor");
        ret = esp_video_init_with_flags(&config, ESP_VIDEO_INIT_FLAGS_MIPI_CSI);
    } else {
        set_state(CAMERA_STATE_INITIALIZING, "initializing MIPI-CSI camera");
        ret = esp_video_init(&config);
    }
    if (ret != ESP_OK) {
        char addresses[96];
        scan_sccb(addresses, sizeof(addresses));
        snprintf(s_failure_detail, sizeof(s_failure_detail),
                 "sensor probe failed (%s); SCCB addresses: %s", esp_err_to_name(ret), addresses);
        return ret;
    }
    if (s_sensor_kind == CAMERA_SENSOR_IMX477) {
        set_state(CAMERA_STATE_INITIALIZING, "IMX477 video devices initialized");
    }

    if (s_sensor_kind == CAMERA_SENSOR_OV5647) {
        if (tune_sensor_exposure() != ESP_OK) {
            ESP_LOGW(TAG, "Continuing with vendor OV5647 exposure ceilings");
        }
    } else if (s_sensor_kind == CAMERA_SENSOR_IMX477) {
        ESP_LOGI(TAG, "IMX477 selected: keeping driver/ISP tuning and skipping OV5647 register writes");
    }

    char sccb_addresses[96];
    scan_sccb(sccb_addresses, sizeof(sccb_addresses));
    s_video_fd = open(ESP_VIDEO_MIPI_CSI_DEVICE_NAME, O_RDWR);
    if (s_video_fd < 0) {
        snprintf(s_failure_detail, sizeof(s_failure_detail),
                 "no supported sensor device (%s errno=%d); SCCB addresses: %s",
                 strerror(errno), errno, sccb_addresses);
        return ESP_FAIL;
    }
    if (s_sensor_kind == CAMERA_SENSOR_IMX477) {
        set_state(CAMERA_STATE_INITIALIZING, "IMX477 video device opened");
    }

    memset(&s_video_format, 0, sizeof(s_video_format));
    s_video_format.type = V4L2_BUF_TYPE_VIDEO_CAPTURE;
    ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_G_FMT, &s_video_format), fail, TAG, "Read video format");

    if (s_video_format.fmt.pix.pixelformat == V4L2_PIX_FMT_RGB565X) {
        s_video_format.fmt.pix.pixelformat = V4L2_PIX_FMT_RGB565;
        ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_S_FMT, &s_video_format), fail, TAG,
                          "Select little-endian RGB565");
    }
    if (s_sensor_kind == CAMERA_SENSOR_IMX477) {
        set_state(CAMERA_STATE_INITIALIZING, "IMX477 video format selected");
    }
    ESP_LOGI(TAG, "Video format %ux%u fourcc=0x%08x bytes=%u", s_video_format.fmt.pix.width,
             s_video_format.fmt.pix.height, (unsigned)s_video_format.fmt.pix.pixelformat,
             s_video_format.fmt.pix.sizeimage);

    struct v4l2_requestbuffers request = {
        .count = CAMERA_BUFFER_COUNT,
        .type = V4L2_BUF_TYPE_VIDEO_CAPTURE,
        .memory = s_sensor_kind == CAMERA_SENSOR_IMX477
                      ? V4L2_MEMORY_USERPTR
                      : V4L2_MEMORY_MMAP,
    };
    s_memory_type = request.memory;
    ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_REQBUFS, &request), fail, TAG, "Request video buffers");
    ESP_GOTO_ON_FALSE(request.count >= CAMERA_BUFFER_COUNT, ESP_ERR_NO_MEM, fail, TAG,
                      "Insufficient video buffers: %u", request.count);

    if (s_memory_type == V4L2_MEMORY_USERPTR) {
        const size_t frame_bytes =
            (size_t)s_video_format.fmt.pix.width * s_video_format.fmt.pix.height * 2;
        s_video_buffer_size =
            (uint32_t)((frame_bytes + CAMERA_USERPTR_ALIGN - 1) &
                       ~(size_t)(CAMERA_USERPTR_ALIGN - 1));
        s_userptr_arena = heap_caps_aligned_alloc(
            CAMERA_USERPTR_ALIGN,
            (size_t)s_video_buffer_size * CAMERA_BUFFER_COUNT,
            MALLOC_CAP_SPIRAM | MALLOC_CAP_8BIT);
        ESP_GOTO_ON_FALSE(s_userptr_arena != NULL, ESP_ERR_NO_MEM, fail, TAG,
                          "Allocate contiguous PSRAM USERPTR arena");
        for (uint32_t i = 0; i < CAMERA_BUFFER_COUNT; ++i) {
            s_video_buffers[i] = s_userptr_arena + (size_t)i * s_video_buffer_size;
        }
    } else {
        for (uint32_t i = 0; i < CAMERA_BUFFER_COUNT; ++i) {
            struct v4l2_buffer buffer = {
                .type = V4L2_BUF_TYPE_VIDEO_CAPTURE,
                .memory = V4L2_MEMORY_MMAP,
                .index = i,
            };
            ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_QUERYBUF, &buffer), fail, TAG,
                              "Query video buffer %u", i);
            s_video_buffers[i] = mmap(NULL, buffer.length, PROT_READ | PROT_WRITE, MAP_SHARED, s_video_fd,
                                      buffer.m.offset);
            ESP_GOTO_ON_FALSE(s_video_buffers[i] != MAP_FAILED, ESP_ERR_NO_MEM, fail, TAG,
                              "Map video buffer %u", i);
            s_video_buffer_size = buffer.length;
        }
    }
    for (uint32_t i = 0; i < CAMERA_BUFFER_COUNT; ++i) {
        struct v4l2_buffer buffer = {
            .type = V4L2_BUF_TYPE_VIDEO_CAPTURE,
            .memory = s_memory_type,
            .index = i,
        };
        if (s_memory_type == V4L2_MEMORY_USERPTR) {
            buffer.m.userptr = (unsigned long)s_video_buffers[i];
            buffer.length = s_video_buffer_size;
        }
        ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_QBUF, &buffer), fail, TAG, "Queue video buffer %u", i);
    }
    if (s_sensor_kind == CAMERA_SENSOR_IMX477) {
        set_state(CAMERA_STATE_INITIALIZING, "IMX477 frame buffers mapped");
    }

    jpeg_encode_engine_cfg_t engine = {
        .timeout_ms = 5000,
    };
    ESP_GOTO_ON_ERROR(jpeg_new_encoder_engine(&engine, &s_jpeg_encoder), fail, TAG,
                      "Create hardware JPEG encoder");
    ESP_GOTO_ON_ERROR(configure_jpeg(&s_video_format), fail, TAG, "Configure hardware JPEG encoder");
    if (s_sensor_kind == CAMERA_SENSOR_IMX477) {
        set_state(CAMERA_STATE_INITIALIZING, "IMX477 JPEG configured");
    }

    enum v4l2_buf_type type = V4L2_BUF_TYPE_VIDEO_CAPTURE;
    ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_STREAMON, &type), fail, TAG, "Start video stream");
    s_streaming = true;

    for (uint32_t i = 0; i < CAMERA_WARMUP_FRAMES; ++i) {
        struct v4l2_buffer buffer = {
            .type = V4L2_BUF_TYPE_VIDEO_CAPTURE,
            .memory = s_memory_type,
        };
        ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_DQBUF, &buffer), fail, TAG,
                          "Warm-up dequeue %u", i);
        if (s_status.low_luma_guard_enabled) {
            const float luma = measure_frame_mean_luma(s_video_buffers[buffer.index]);
            if (luma > s_good_luma_reference &&
                luma <= CAMERA_MAX_REFERENCE_LUMA) {
                s_good_luma_reference = luma;
            }
        }
        if (s_memory_type == V4L2_MEMORY_USERPTR) {
            ESP_GOTO_ON_FALSE(buffer.index < CAMERA_BUFFER_COUNT, ESP_ERR_INVALID_RESPONSE, fail, TAG,
                              "Warm-up buffer index out of range: %u", buffer.index);
            buffer.m.userptr = (unsigned long)s_video_buffers[buffer.index];
            buffer.length = s_video_buffer_size;
        }
        ESP_GOTO_ON_ERROR(ioctl(s_video_fd, VIDIOC_QBUF, &buffer), fail, TAG,
                          "Warm-up requeue %u", i);
        vTaskDelay(pdMS_TO_TICKS(60));
    }

    xSemaphoreTake(s_status_lock, portMAX_DELAY);
    s_status.width = s_video_format.fmt.pix.width;
    s_status.height = s_video_format.fmt.pix.height;
    s_status.jpeg_quality = CAMERA_JPEG_QUALITY;
    xSemaphoreGive(s_status_lock);
    set_state(CAMERA_STATE_READY, "capture ready");
    return ESP_OK;

fail:
    if (s_streaming) {
        enum v4l2_buf_type type = V4L2_BUF_TYPE_VIDEO_CAPTURE;
        ioctl(s_video_fd, VIDIOC_STREAMOFF, &type);
        s_streaming = false;
    }
    if (s_jpeg_encoder != NULL) {
        jpeg_del_encoder_engine(s_jpeg_encoder);
        s_jpeg_encoder = NULL;
    }
    if (s_jpeg_buffer != NULL) {
        free(s_jpeg_buffer);
        s_jpeg_buffer = NULL;
    }
    if (s_userptr_arena != NULL) {
        free(s_userptr_arena);
        s_userptr_arena = NULL;
    }
    if (s_video_fd >= 0) {
        close(s_video_fd);
        s_video_fd = -1;
    }
    return ret;
}

esp_err_t camera_service_start(void)
{
    s_status_lock = xSemaphoreCreateMutex();
    s_capture_lock = xSemaphoreCreateMutex();
    if (s_status_lock == NULL || s_capture_lock == NULL) {
        return ESP_ERR_NO_MEM;
    }
    memset(&s_status, 0, sizeof(s_status));
    s_status.state = CAMERA_STATE_NOT_STARTED;
    strlcpy(s_status.detail, "camera service not started", sizeof(s_status.detail));
    strlcpy(s_status.sensor, "unknown", sizeof(s_status.sensor));

    const esp_err_t err = initialize_camera();
    if (err != ESP_OK) {
        char detail[160];
        if (s_failure_detail[0] != '\0') {
            strlcpy(detail, s_failure_detail, sizeof(detail));
        } else if (s_status.detail[0] != '\0') {
            snprintf(detail, sizeof(detail), "failed at %.110s: %.32s",
                     s_status.detail, esp_err_to_name(err));
        } else {
            snprintf(detail, sizeof(detail), "initialization failed: %s", esp_err_to_name(err));
        }
        set_state(CAMERA_STATE_ERROR, detail);
        ESP_LOGE(TAG, "%s", detail);
    }
    return err;
}

esp_err_t camera_service_frame_handler(httpd_req_t *request)
{
    camera_status_t status;
    camera_service_get_status(&status);
    if (status.state != CAMERA_STATE_READY) {
        httpd_resp_set_status(request, "503 Service Unavailable");
        httpd_resp_set_type(request, "application/json");
        httpd_resp_set_hdr(request, "Cache-Control", "no-store");
        return httpd_resp_sendstr(request, "{\"error\":\"camera unavailable\",\"detail\":\"see /camera/status\"}\n");
    }

    if (xSemaphoreTake(s_capture_lock, pdMS_TO_TICKS(10000)) != pdPASS) {
        httpd_resp_set_status(request, "503 Service Unavailable");
        httpd_resp_set_type(request, "application/json");
        httpd_resp_set_hdr(request, "Cache-Control", "no-store");
        return httpd_resp_sendstr(request, "{\"error\":\"camera busy\"}\n");
    }

    struct v4l2_buffer buffer = {
        .type = V4L2_BUF_TYPE_VIDEO_CAPTURE,
        .memory = s_memory_type,
    };
    if (s_memory_type == V4L2_MEMORY_USERPTR) {
        buffer.m.userptr = (unsigned long)s_userptr_arena;
        buffer.length = s_video_buffer_size;
    }
    esp_err_t err = ESP_OK;
    bool dequeued = false;
    float mean_luma = -1.0f;
    uint32_t attempt = 0;
    for (; attempt < CAMERA_MAX_CAPTURE_ATTEMPTS; ++attempt) {
        if (ioctl(s_video_fd, VIDIOC_DQBUF, &buffer) != 0) {
            err = ESP_FAIL;
            ESP_LOGE(TAG, "Dequeue frame failed");
            goto out;
        }
        dequeued = true;
        if (!(buffer.flags & V4L2_BUF_FLAG_DONE) || buffer.index >= CAMERA_BUFFER_COUNT) {
            err = ESP_ERR_INVALID_RESPONSE;
            ESP_LOGE(TAG, "Invalid dequeued frame");
            goto out;
        }
        mean_luma = s_status.low_luma_guard_enabled
                        ? measure_frame_mean_luma(s_video_buffers[buffer.index])
                        : -1.0f;
        if (accept_frame_luma(mean_luma) || attempt + 1 == CAMERA_MAX_CAPTURE_ATTEMPTS) {
            break;
        }
        xSemaphoreTake(s_status_lock, portMAX_DELAY);
        s_status.skipped_low_luma_frames++;
        s_status.last_frame_mean_luma =
            s_status.low_luma_guard_enabled ? mean_luma : 0.0f;
        s_status.good_luma_threshold =
            s_status.low_luma_guard_enabled ? good_luma_threshold() : 0.0f;
        xSemaphoreGive(s_status_lock);
        if (s_memory_type == V4L2_MEMORY_USERPTR) {
            buffer.m.userptr = (unsigned long)s_video_buffers[buffer.index];
            buffer.length = s_video_buffer_size;
        }
        if (ioctl(s_video_fd, VIDIOC_QBUF, &buffer) != 0) {
            ESP_LOGE(TAG, "Requeue rejected frame failed");
            err = ESP_FAIL;
            goto out;
        }
        dequeued = false;
    }

    capture_sensor_exposure_status();

    uint32_t encoded_size = 0;
    err = jpeg_encoder_process(s_jpeg_encoder, &s_jpeg_config, s_video_buffers[buffer.index],
                               s_video_buffer_size, s_jpeg_buffer, s_jpeg_buffer_size, &encoded_size);
    if (err != ESP_OK) {
        ESP_LOGE(TAG, "JPEG encode failed: %s", esp_err_to_name(err));
        goto out;
    }

    httpd_resp_set_type(request, "image/jpeg");
    httpd_resp_set_hdr(request, "Cache-Control", "no-store");
    err = httpd_resp_send(request, (const char *)s_jpeg_buffer, encoded_size);
    if (err == ESP_OK) {
        xSemaphoreTake(s_status_lock, portMAX_DELAY);
        s_status.frames_encoded++;
        s_status.last_jpeg_bytes = encoded_size;
        s_status.last_frame_mean_luma =
            s_status.low_luma_guard_enabled ? mean_luma : 0.0f;
        s_status.good_luma_threshold =
            s_status.low_luma_guard_enabled ? good_luma_threshold() : 0.0f;
        xSemaphoreGive(s_status_lock);
        ESP_LOGI(TAG, "Captured JPEG: %u bytes", encoded_size);
    }

out:
    if (dequeued) {
        if (s_memory_type == V4L2_MEMORY_USERPTR) {
            buffer.m.userptr = (unsigned long)s_video_buffers[buffer.index];
            buffer.length = s_video_buffer_size;
        }
        if (ioctl(s_video_fd, VIDIOC_QBUF, &buffer) != 0) {
            ESP_LOGE(TAG, "Requeue frame failed");
        }
    }
    xSemaphoreGive(s_capture_lock);
    return err;
}
