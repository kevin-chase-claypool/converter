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
- Camera: Waveshare Pi Camera Module Kit, 5 MP OV5647 adjustable-focus sensor,
  Amazon ASIN `B071VSVY5X`, confirmed by the user.
- Camera history: the user reported the ribbon was initially inserted
  backward and stated it was corrected before this firmware probe.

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

The camera service did not create a supported OV5647 capture device and
produced no frame. Subsequent signed diagnostics were delivered through the
same real PI4 OTA path:

- 0.2.1/0.2.2 confirmed that the failure needed stage-specific reporting; the
  high-level `ESP_ERR_NOT_FOUND` was not sufficient.
- 0.2.3 initialized the SCCB bus itself on GPIO8/7 and showed that the camera
  helper returned without registering `/dev/video0`.
- 0.2.4 owns that bus, scans addresses `0x08..0x77`, and reports:

```text
version 0.2.4, running_partition ota_1
camera.state: error
camera.detail: no supported sensor device
  (No such file or directory errno=2); SCCB addresses: 0x18
frames_encoded: 0
binary: 999,456 bytes
SHA-256: 01413dd58a1c35723bcc83f7ea46f101d4e216997e4c70960fe3a1d78a220095
```

The SCCB bus is electrically responsive: `0x18` is consistent with the
board's onboard audio codec. The OV5647 must acknowledge at `0x36`, and that
address is absent. GPIO8 is the board schematic's `ESP_I2C_SCL` and GPIO7 is
`ESP_I2C_SDA`, so the selected controller pins match the documented board.

This narrows the fault to the camera electrical path: ribbon seating at one or
both ends, contact/ribbon integrity, camera power/clock, or damage/condition
of the camera after the reported reversed insertion. The software evidence
alone does not prove which item failed and does not prove physical damage.

## Next checks

1. Power down PoE, inspect and reseat the ribbon at both the board `CAMERA`
   connector and the camera-module connector, checking pin 1/contact side and
   contacts for damage.
2. Power-cycle through PoE and confirm `/camera/status` sees `0x36`.
3. If `0x36` remains absent, substitute a known-good OV5647/ribbon to separate
   camera/cable damage from the carrier-board CSI power/clock path.
4. Only after `/camera/status` is `ready`, request `/camera/frame.jpg` through
   the PI4, inspect the JPEG, and record dimensions, focus, exposure,
   orientation, latency and sustained-load behavior.
