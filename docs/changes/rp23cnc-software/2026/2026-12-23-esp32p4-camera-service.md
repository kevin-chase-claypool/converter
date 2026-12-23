---
id: RPSW-20261223-003
date: 2026-12-23
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: implemented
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

ESP32-P4 firmware version 0.2.0 adds an optional OV5647 MIPI-CSI/ISP capture
service and hardware-JPEG still endpoint while preserving the production
Ethernet and signed OTA behavior. Signed 0.2.0 was deployed through the actual
PI4 over the PoE switch and now runs from `ota_1`.

The user confirmed the connected camera as a Waveshare OV5647 module.
Iterative signed diagnostics through version 0.2.4 show that the SCCB bus on
GPIO8/7 responds only at the audio device address `0x18`; the OV5647's required
`0x36` address does not acknowledge. No capture device or frame was created.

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
- Bumped firmware to 0.2.0, built it, signed its release and published binary
  before manifest on the PI4.

## Verification

- ESP-IDF v5.5.4 build passed; binary 998,144 bytes, SHA-256
  `c9f048c7eed1e9cde91580e1f1116a23397c9c3bdbd801bfb98bcb2f376d1b62`,
  with 88% of one OTA slot still free.
- Release signature and digest verified locally and hashes matched on the PI4.
- Actual PI4-triggered OTA observed download through 998,144 bytes, signature
  and digest verification, reboot, and `ota_1` healthy as version 0.2.0.
- Final `/health`: Ethernet 100 Mbps full duplex, OTA idle, camera `error`,
  zero encoded frames. Version 0.2.4 reports `no supported sensor device
  (No such file or directory errno=2); SCCB addresses: 0x18`.
- No image exists. Raw log/state evidence is in
  `docs/report/lab-notes/2026-12-23-esp32p4-camera-probe.md`.
- Versions 0.2.1–0.2.4 were each signed, published on the real PI4, pulled
  over the switch, and booted successfully, demonstrating repeatable signed
  rollout while camera recovery work continued.

## Struggles and rejected approaches

- First build used a non-existent HTTP 503 server error enum; the busy path now
  sets status and content type explicitly.
- The generated Kconfig symbol uses uppercase `800X1280`; the defaults file was
  corrected to match the component.
- Camera initialization was deliberately not made part of the boot-validation
  gate. A missing/unsupported camera must not roll back a working network/OTA
  image or make the node unreachable.
- A frame is not synthesized, substituted, or inferred from link status.
  `ESP_ERR_NOT_FOUND` is reported as failure until the sensor is identified.
- Adding managed camera dependencies exposed their upstream example Markdown
  to the repository link checker. `tools/docs_index.py` now excludes the
  generated `managed_components` tree alongside Git and `node_modules`.

## Risks and follow-up

- The connected camera is confirmed as a Waveshare OV5647. GPIO8/7 SCL/SDA
  match the carrier-board schematic and the bus answers at `0x18` (audio), so
  the failure is narrowed to ribbon seating/contact/power/clock/camera
  condition rather than sensor selection.
- The user reported the ribbon was initially reversed and later corrected.
  Contact/ribbon/sensor condition after that event has not been inspected by
  the assistant; the software error alone does not prove damage. Reseat both
  ribbon ends, then try a known-good cable/module if `0x36` remains absent.
- Deliberate bad-image rollback, sustained camera/Ethernet load, image
  quality/focus and metrology suitability remain open.

## Files

- `firmware/esp32p4_eth/version.txt`, `sdkconfig.defaults`,
  `main/idf_component.yml`, `main/CMakeLists.txt`: camera build configuration.
- `firmware/esp32p4_eth/main/camera_service.c/.h`: MIPI-CSI/JPEG service.
- `firmware/esp32p4_eth/main/http_service.c`, `app_main.c`: routes and optional
  startup boundary.
- `firmware/esp32p4_eth/README.md`: operating/status documentation.
- `camera-inspection/README.md`, `architecture.md`, `roadmap.md`,
  `hardware-inventory.md`: implemented service versus failed sensor probe.
- `hmi/README.md`, `docs/integration/INTERFACES.md`, `docs/hardware/BOM.md`,
  `docs/decisions/ADR-019-esp32p4-signed-pi-ota.md`: rollout and interface
  state.
- `docs/report/lab-notes/2026-12-23-esp32p4-camera-probe.md`: evidence.
- `docs/report/lab-notes/README.md`, `docs/project/ENGINEERING_LOG.md`, and
  generated indexes.
- `tools/docs_index.py`: excludes generated managed component documentation
  from repository link validation.
