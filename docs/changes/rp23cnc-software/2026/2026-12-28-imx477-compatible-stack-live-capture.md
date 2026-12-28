---
id: RPSW-20261228-001
date: 2026-12-28
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - firmware/esp32p4_eth/main/camera_service.c
  - firmware/esp32p4_eth/components/esp_cam_sensor_imx477
tags:
  - camera
  - imx477
  - arducam-b0271
  - esp32-p4
  - esp-video
  - mipi-csi
  - jpeg
related:
  - RPSW-20261225-002
  - RPSW-20261223-003
---

# Upgrade the ESP32-P4 camera stack and verify live IMX477 capture

## Summary

Firmware `0.2.28` now runs the Arducam B0271 IMX477 at `1920x1520` and returns
live `image/jpeg` frames through both the ESP32 endpoint and the deployed Pi
still/preview routes. This replaces the compile-only IMX477 path that had been
ported against the older camera stack.

## Reason

The installed IMX477 answered SCCB at `0x1a` with chip ID `0x0477`, powered
normally and accepted format/stream commands, but the `esp_video 2.2.0`
integration produced no completed MIPI frames. The upstream hardware-proven
driver uses `esp_video 2.4.x` and `esp_cam_sensor 2.4.x`. The physical link was
already carrying sensor telemetry, so the correction belonged in the ESP32
software stack.

## Implementation

- Raised `espressif/esp_video` to `2.4.1` and the local GPL-2.0-only
  `esp_cam_sensor_imx477` component's `espressif/esp_cam_sensor` dependency to
  `2.4.0`, while retaining ESP-IDF `5.5.4`.
- Kept OV5647 on MMAP buffers. IMX477 now uses one 256-byte-aligned,
  contiguous PSRAM arena containing three RGB565 USERPTR buffers. Warm-up and
  capture requeues restore the pointer and length selected by the dequeued
  buffer index.
- Initialized the IMX477 ISP and MIPI-CSI devices with explicit flags and
  exposed bring-up stages in `/camera/status` while leaving Ethernet and OTA
  live.
- Writes `0x0600 = 0` on every IMX477 mode selection. A diagnostic colour-bar
  pattern programmed by an earlier firmware survived an OTA reset while the
  sensor remained powered; startup now always returns the sensor to live
  pixels.

## Verification

- ESP-IDF `5.5.4` built the `0.2.28` application: `1,026,240` bytes,
  SHA-256 `dd09c067790a8c8d2987427e6c940118eaaa544bff2202f59b07c46f351a97ce`.
  The signed release verified against the embedded public key and installed
  from the Pi through the production OTA path, booting `ota_0`.
- `/health` reported version `0.2.28`, 100 Mbps full-duplex Ethernet and
  camera state `ready`. `/camera/status` reported sensor `IMX477`, chip ID
  `1143` (`0x0477`), dimensions `1920x1520`, quality `80`,
  `low_luma_guard_enabled: false` and advancing `frames_encoded`.
- Ten consecutive full-resolution requests all returned decodable RGB JPEGs.
  The first live frame was `364,310` bytes (SHA-256
  `1f31ef34e7bd48ad7b7d1ec747d47ebd76f747a76ffb85ea802feed812b9f86b`);
  the ten-frame set measured `364,853-366,758` bytes. Per-frame mean RGB
  ranges were R `33.30-33.90`, G `77.99-79.15`, B `55.40-56.45` over 255.
- The Pi `/api/v1/still` route returned an unchanged `1920x1520` JPEG of
  `367,348` bytes. A four-second local `/api/v1/stream` sample contained eight
  decodable `960x760` preview JPEGs (`627,791` bytes total, about
  `157 KB/s` at the Pi loopback), with the final seven frames visibly stable.
- Raw bench commands and measurements are in
  `docs/report/lab-notes/2026-12-28-imx477-live-capture.md`.
- Documentation index rebuild/check passed for 651 change notes.

## Struggles and rejected approaches

- Firmware `0.2.19` compiled the IMX477 driver against `esp_video 2.2.0`.
  Detection and register control worked, but no frame completed. The
  `2.4.1`/`2.4.0` stack resolved the sensor-to-video pipeline.
- Firmware `0.2.25`/`0.2.26` then failed immediately after stream-on because
  the warm-up loop requeued USERPTR buffers without restoring `m.userptr` and
  `length`. Firmware `0.2.27` completed captures but inherited the sensor's
  colour-bar test pattern from an earlier diagnostic boot.
- No cable reseat, orientation change or replacement camera was used for this
  fix. Explicitly disabling the persisted test pattern produced the live bed
  image.

## Risks and follow-up

- Detection, framing, PSRAM/JPEG operation, direct stills and the Pi
  still/preview routes are now hardware-verified. Focus, lens distortion,
  exposure/white-balance quality, pixel scale, field coverage at bed height,
  metrology cadence and sustained thermal/bandwidth margin still require the
  guided bring-up gates.
- The OV5647 path remains compiled and retains MMAP capture, but it was not
  re-run after the IMX477 replacement.
- The phone/Tailscale path was not benchmarked end to end in this test; the
  `157 KB/s` figure is the Pi adapter loopback measurement.

## Files

- `firmware/esp32p4_eth/main/idf_component.yml`,
  `firmware/esp32p4_eth/components/esp_cam_sensor_imx477/idf_component.yml`:
  compatible camera dependency versions.
- `firmware/esp32p4_eth/main/camera_service.c`: USERPTR arena/requeue and
  staged IMX477 initialization/status.
- `firmware/esp32p4_eth/components/esp_cam_sensor_imx477/imx477.c`: bring-up
  observation and explicit live-pixel mode start.
- `firmware/esp32p4_eth/version.txt`: signed release `0.2.28`.
- `docs/report/lab-notes/2026-12-28-imx477-live-capture.md`: raw verification.
- Firmware, camera-handoff, hardware/BOM and engineering-log current state.
