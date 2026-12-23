---
id: RPSW-20261223-003
date: 2026-12-23
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - firmware/esp32p4_eth
tags:
  - esp32-p4
  - camera
  - mipi-csi
  - ov5647
  - jpeg
  - ota
  - raspberry-pi
  - poe
related:
  - RPSW-20261223-001
  - RPSW-20261223-002
  - HW-20261223-001
  - ADR-019
---

# Add the ESP32-P4 camera capture service

## Summary

ESP32-P4 firmware version 0.2.6 adds an optional OV5647 MIPI-CSI/ISP capture
service and hardware-JPEG still endpoint while preserving the production
Ethernet and signed OTA behavior. Signed releases through 0.2.6 were deployed
through the actual PI4 over the PoE switch. After the ribbon was corrected and
reseated at both ends and PoE was cycled, the OV5647 acknowledged at SCCB
`0x36`; the camera returned a clean 800x800 hardware JPEG.

## Reason

The headless endpoint is now production-reachable and updateable. The next
useful vision-node increment is one bounded still-image path over the same
Ethernet interface, without allowing camera faults to take down networking,
OTA, or any independent motion/safety boundary.

## Implementation

- Added `main/idf_component.yml` with esp_video 2.2.0 and configured the
  OV5647 MIPI RAW8 800x1280 50 FPS mode plus ISP pipeline controller.
- Added `camera_service.c/.h`: owns the SCCB master bus on port 1/GPIO8/7 at
  400 kHz, scans camera addresses for diagnostics, initializes esp_video on
  MIPI-CSI when a supported device appears, selects the V4L2 capture path, allocates three
  mmap frame buffers, and owns one ESP32-P4 hardware JPEG encoder at quality
  80.
- `GET /camera/status` reports state, detail, dimensions, quality, frame count
  and last JPEG size.
- `GET /camera/frame.jpg` dequeues a completed frame, hardware-encodes it,
  returns `image/jpeg`, records counters, and always requeues the V4L2 buffer.
- `/health` now includes camera state. Camera initialization failure is logged
  as degraded state while Ethernet and OTA continue normally.
- Versions 0.2.1–0.2.4 added stage-specific SCCB diagnostics and an owned-bus
  address scan. Versions 0.2.5–0.2.6 discard ten startup frames, spaced 60 ms
  apart, before marking capture ready.
- Each version was built, signed, published binary-before-manifest on the PI4,
  delivered by real OTA, and confirmed healthy over Ethernet.

## Verification

- ESP-IDF v5.5.4 builds passed throughout; version 0.2.0 started at 998,144
  bytes and the final warm-up build remains about 1 MB with 88% of an OTA slot
  free.
- Release signature and digest verified locally and hashes matched on the PI4.
- Actual PI4-triggered OTA repeatedly downloaded a signed newer release,
  verified it, rebooted to the inactive slot, and restored Ethernet/OTA.
- Diagnostic 0.2.4 found only SCCB `0x18` (audio) on GPIO8/7, narrowing the
  fault to the ribbon/camera electrical path. After both ends were
  inspected/reseated and PoE cycled, camera status became `ready` at
  800x800, quality 80, and SCCB `0x36` was available.
- Early frames exposed a warm-up artifact. Final 0.2.6 returned its first JPEG
  as HTTP 200 `image/jpeg`, 75,642 bytes, in 15.8 ms:
  SHA-256 `f487f73d62adc4a26b0c70c553f4de52daa1bfbfbbb701059b8992c0e7c1db98`.
  The image shows the expected ceiling and woven fixture.
- Raw log/state evidence is in
  `docs/report/lab-notes/2026-12-23-esp32p4-camera-probe.md`.

## Struggles and rejected approaches

- First build used a non-existent HTTP 503 server error enum; the busy path now
  sets status and content type explicitly.
- The generated Kconfig symbol uses uppercase `800X1280`; the defaults file was
  corrected to match the component.
- Camera initialization was deliberately not made part of the boot-validation
  gate. A missing/unsupported camera must not roll back a working network/OTA
  image or make the node unreachable.
- No frame was synthesized, substituted, or inferred from link status during
  the sensor failure. Once the physical path was restored, actual frames
  exposed first-frame corruption and auto-exposure settling; both were fixed
  by timed warm-up frames rather than serving the first encoded frame.
- Adding managed camera dependencies exposed their upstream example Markdown
  to the repository link checker. `tools/docs_index.py` now excludes the
  generated `managed_components` tree alongside Git and `node_modules`.

## Risks and follow-up

- The first usable image is a bring-up frame of the ceiling. Optics, focus,
  exposure/white-balance behavior, orientation and metrology suitability have
  not been characterized.
- The configured 800x1280 sensor mode supplied an 800x800 frame; the desired
  native mode/FoV and possible crop need follow-up.
- Deliberate bad-image rollback, sustained capture/Ethernet load, PSRAM/CPU,
  PoE current and thermal margin remain open.

## Files

- `firmware/esp32p4_eth/version.txt`, `sdkconfig.defaults`,
  `main/idf_component.yml`, `main/CMakeLists.txt`: camera build configuration.
- `firmware/esp32p4_eth/main/camera_service.c/.h`: MIPI-CSI/JPEG service.
- `firmware/esp32p4_eth/main/http_service.c`, `app_main.c`: routes and optional
  startup boundary.
- `firmware/esp32p4_eth/README.md`: operating/status documentation.
- `camera-inspection/README.md`, `architecture.md`, `roadmap.md`,
  `hardware-inventory.md`: verified service, recovered sensor path and remaining
  image-characterization work.
- `hmi/README.md`, `docs/integration/INTERFACES.md`, `docs/hardware/BOM.md`,
  `docs/decisions/ADR-019-esp32p4-signed-pi-ota.md`: rollout and interface
  state.
- `docs/report/lab-notes/2026-12-23-esp32p4-camera-probe.md`: evidence.
- `docs/report/lab-notes/README.md`, `docs/project/ENGINEERING_LOG.md`, and
  generated indexes.
- `tools/docs_index.py`: excludes generated managed component documentation
  from repository link validation.
