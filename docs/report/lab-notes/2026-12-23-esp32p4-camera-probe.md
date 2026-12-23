# Lab Note: 2026-12-23 - ESP32-P4 camera service and first OV5647 probe

## Objective

Add an optional still-image service to the production ESP32-P4 firmware,
deliver it through the real PI4 OTA path over PoE Ethernet, and obtain a first
image from the camera connected to the board's MIPI-CSI connector.

## Configuration

- Device: UeeKKoo ESP32-P4-POE-ETH, ESP32-P4 rev v3.2, 32 MB flash.
- Deployed prior firmware: 0.1.1 in `ota_0`.
- PI4 release service: signed 0.2.0 published on `10.10.10.1:8080`.
- Camera path implemented: esp_video 2.2.0, OV5647 sensor support,
  MIPI-CSI/ISP pipeline, RAW8 `800x1280_50FPS` sensor mode, hardware JPEG
  quality 80.
- SCCB configuration: I2C port 1, SCL GPIO8, SDA GPIO7, 400 kHz; camera
  reset/power-down unconnected, matching the board family reference.
- Camera history: the user reported the ribbon was initially inserted
  backward and stated it was corrected before this firmware probe. The exact
  attached camera model was not independently identified.

## Build and release

The application built with ESP-IDF v5.5.4 and these managed components:

```text
esp_video       2.2.0
esp_cam_sensor  2.2.0
esp_ipa         2.1.0
esp_h264        1.3.0
usb_host_uvc    2.5.2
```

New routes:

```text
GET /camera/status
GET /camera/frame.jpg
```

The latter is intended to return one `image/jpeg`; camera initialization
failure leaves Ethernet, health and OTA running. The application binary is
998,144 bytes:

```text
SHA-256: c9f048c7eed1e9cde91580e1f1116a23397c9c3bdbd801bfb98bcb2f376d1b62
```

It was signed as version 0.2.0 and verified against the firmware public key
before publication. The PI4 stored the binary first and atomically replaced
the manifest. The transferred binary hash on the PI4 matched the local build.

## Production OTA result

With the ESP32 powered and connected only through the switch PoE path, the PI4
issued `POST http://10.10.10.3/ota/check` and received HTTP 202. The observed
status progression was:

```text
downloading | downloading 0.2.0 | 0
downloading | downloading 0.2.0 | 229376
downloading | downloading 0.2.0 | 540672
downloading | downloading 0.2.0 | 851968
rebooting   | verified 0.2.0; rebooting | 998144
idle        | ready | 0
```

The ESP32 verified the manifest signature and signed SHA-256, wrote the
inactive slot, rebooted, and restored Ethernet and OTA service. Final health:

```json
{
  "service": "xytheta-esp32p4-eth",
  "version": "0.2.0",
  "ethernet": {
    "link_up": true,
    "speed_mbps": 100,
    "duplex": "full",
    "ipv4": "10.10.10.3"
  },
  "camera": {
    "state": "error",
    "ready": false,
    "detail": "initialization failed: ESP_ERR_NOT_FOUND",
    "frames_encoded": 0
  },
  "ota": {
    "state": "idle",
    "detail": "ready",
    "running_partition": "ota_1"
  }
}
```

This verifies the full production update path: signed newer release on the
actual PI4 -> ESP32 pull over the switch -> inactive-slot write -> reboot to
`ota_1` -> healthy Ethernet/OTA services.

## Camera result

The camera service did not find a supported OV5647 sensor and produced no
frame. `GET /camera/frame.jpg` is therefore unavailable and no image can be
shown. `ESP_ERR_NOT_FOUND` is consistent with a sensor/probe mismatch or an
unavailable SCCB sensor, but this single error does not distinguish among:

- the attached module is not an OV5647 (for example, the separately listed
  Arducam Camera Module 3/IMX708);
- connector contact/ribbon damage or residual seating/orientation problem
  after the reported reversed insertion;
- incorrect SCCB routing/power/clock assumptions for this exact UeeKKoo board.

No physical damage conclusion is drawn from the software error.

## Next checks

1. Identify the actual camera module by product link, board marking, or photo.
2. If it is OV5647, inspect the ribbon and connector contacts and confirm
   sensor I2C acknowledgement/address and camera supply/clock.
3. If it is IMX708/Camera Module 3, select/port the correct sensor driver
   instead of retrying OV5647.
4. Only after `/camera/status` is `ready`, request `/camera/frame.jpg` through
   the PI4, inspect the JPEG, and record dimensions, focus, exposure,
   orientation, latency and sustained-load behavior.
