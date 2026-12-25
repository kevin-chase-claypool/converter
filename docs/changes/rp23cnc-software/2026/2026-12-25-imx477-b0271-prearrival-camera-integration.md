---
id: RPSW-20261225-002
date: 2026-12-25
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: implemented
components:
  - firmware/esp32p4_eth/components/esp_cam_sensor_imx477
  - firmware/esp32p4_eth/main/camera_service.c
tags:
  - camera
  - imx477
  - arducam-b0271
  - gpl-2.0
  - mipi-csi
related:
  - RPSW-20261225-001
---

# Prepare OV5647/IMX477 dual-sensor camera firmware for the incoming module

## Summary

Firmware 0.2.19 builds both the existing OV5647 driver and a local IMX477
driver into the ESP32-P4 endpoint, auto-detects the fitted sensor before video
initialization and selects sensor-specific tuning. The signed image was
deployed to the plotter; the fitted OV5647 is detected and its image-stability
gate now passes. The Arducam B0271 IMX477 replacement is compile-ready but not
hardware-verified until it arrives.

## Reason

The owner purchased the Arducam B0271 mini IMX477 M12 camera (Amazon
`B0B1MN721K`). The existing Espressif `esp_cam_sensor2.2.0` package does not
include an IMX477 driver and the camera service was OV5647-only. The Amazon
Raspberry Pi libcamera instructions do not apply to the ESP32-P4.

## Implementation

- Vendored only the standalone `components/esp_cam_sensor_imx477` from
  `dwilson2547/esp32-p4-camera` commit
  `ac2ff97b114d9f2f240554378e3d149e49b9d1a0`, adapted to installed
  `esp_cam_sensor2.2.x`/IDF5.5.4. The driver is GPL-2.0-only because register
  tables derive from Linux; notices and the full license are preserved.
- IMX477 primary mode is1920x1520 RAW10,2x2-binned full field,nominal38fps,
  I2C0x1a/chip ID0x0477,2-lane24MHzMIPI-CSI. The full4056x3040 raw mode is
  retained only for experiments and is not an ISP/JPEG production mode.
- Registered `cfg/imx477_default.json` with ESP-IPA and enabled both
  OV5647/IMX477 auto-detect linker entries. ELF inspection confirms both
  detect functions and generated IPA profiles are present.
- Camera service probes SCCB before `esp_video_init`, detects chip IDs, and
  removes its temporary I2C device handle before driver initialization.
  OV5647 retains its register tuning/readback and low-luma guard; IMX477 skips
  all OV writes/readback and starts without the OV-specific filter.
- `/camera/status` adds `sensor`, `sensor_chip_id` and
  `low_luma_guard_enabled`.

## Verification

- ESP-IDF5.5.4 build succeeded zero warnings/errors: `xytheta_esp32p4_eth.bin`
  is1,013,328 bytes (`0xF7650`) with both sensor symbols/profiles.
- Signed release0.2.19 is1,013,328 bytes, SHA-256
  `9f277db13d3e5b3cfdf0fe0e68723ebbfe00d98d1e31bee6fc15c008d5138ff3`;
  PI4 triggered verified OTA and the ESP32 booted `ota_0`.
- Live fitted OV5647 was detected as chip ID`0x5647` and remained ready at
  800x1280. Post-boot capture recovered brightness and passed the30-frame
  absolute/range stability gate with zero skipped buffers.
- IMX477 hardware detection,1920x1520 capture, PSRAM/JPEG allocation, FOV,
  focus, orientation and exposure behavior remain untested because the module
  has not arrived/been fitted.

## Struggles and rejected approaches

- The Amazon product advertises Raspberry Pi libcamera/config.txt support;
  that software is not reusable by the ESP32-P4 firmware.
- Espressif registry camera components currently contain no IMX477 sensor
  driver; the Arducam Pivariety driver is for Pivariety camera firmware, not
  assumed compatible with standard B0271.
- Upgrading the whole ESP-IDF/esp_video stack speculatively before hardware is
  unnecessary: the community driver compiled against existing2.2.0 after a
  local dependency port.
- Three1920x1520 RGB565 MMAP buffers (~17.5MB) plus hardware-JPEG output
  (~4.4MB) are estimated around21.9MB of32MB PSRAM. This may fit but remains
  an arrival gate; a contiguous USERPTR arena is the first fallback if
  allocation fragments.

## Risks and follow-up

The vendored driver is GPL-2.0-only, creating distribution obligations for
the combined firmware binary/source. Confirm cable pinout/side and 15-pin
connector, chip ID, RGB565 ISP output and PSRAM allocation on arrival. The
IMX477 has a75°H,3.9mm,F2.8 manual-focus M12 lens; real bed coverage at the
mounted height, focus, intrinsics/distortion, physical-angle ring work and
lighting/WB stability require physical qualification. OV5647 remains a dark
placeholder except for transport/stability testing.

## Files

- `firmware/esp32p4_eth/components/esp_cam_sensor_imx477/`: local GPL-2.0
  driver, settings/IPA, notices and integration README.
- `firmware/esp32p4_eth/main/camera_service.c/.h`, `http_service.c`: sensor
  detection/status and sensor-specific behavior.
- `firmware/esp32p4_eth/main/idf_component.yml`,
  `firmware/esp32p4_eth/sdkconfig.defaults`: dual-sensor build.
- `firmware/esp32p4_eth/version.txt`:0.2.19.
- `docs/research/2026-12-25-imx477-b0271-prearrival-integration.md`: hardware,
  software and arrival qualification map.
- `docs/hardware/BOM.md`, `firmware/README.md`,
  `firmware/esp32p4_eth/README.md`, `docs/integration/INTERFACES.md`: current
  state and purchasing/license/interface records.
- `docs/project/ENGINEERING_LOG.md`: chronological milestone.
