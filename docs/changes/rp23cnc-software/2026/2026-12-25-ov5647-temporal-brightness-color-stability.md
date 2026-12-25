---
id: RPSW-20261225-001
date: 2026-12-25
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
  - hardware
status: verified
components:
  - firmware/esp32p4_eth/main/camera_service.c
  - firmware/esp32p4_eth/main/http_service.c
  - tools/camera_color_stability.py
tags:
  - camera
  - ov5647
  - exposure
  - gain
  - flicker
  - low-luma
  - stability
related:
  - docs/report/lab-notes/2026-12-25-ov5647-temporal-brightness-color-stability.md
---

# Stabilize temporal OV5647 camera brightness and color

## Summary

Firmware 0.2.16 adds a low-luma frame guard at the ESP32-P4 capture boundary
and exposes temporal-stability diagnostics. It preserves the OV5647's
automatic exposure, gain and white balance but prevents known dark buffers
from reaching the HMI stream or metrology captures. A live camera stability
command now turns the reported blinking into a pass/fail regression check.

Intermediate power-cycle/guard builds left the camera in a stable dark
fallback. Firmware 0.2.19 added dual-sensor detection/generalized camera
startup and recovered the existing OV5647; a 30-frame run then passed every
absolute and temporal stability gate with zero skipped buffers.

## Reason

Three operator screenshots showed the camera feed changing brightness/color
between captures. A 30-frame HMI loop reproduced the defect: neutral-bed luma
ranged from 62.9963 to 98.9712/255, JPEG size from 180,071 to 322,218 bytes,
R/G from 0.9748 to 1.0017, and B/G from 0.9311 to 0.9715. Direct Pi-to-ESP32
sampling showed a repeating three-state pattern while exposure read 1554
lines; the delivered JPEG alternated roughly 312-322 KB bright frames with
180 KB dark frames. The Pi proxy is not the owner: it forwards the already
encoded upstream JPEG.

## Implementation

- `camera_service.c` samples RGB565 pixels before hardware JPEG encoding and
  computes mean luma. A warm-up high-luma reference is maintained; buffers
  below `max(72, 0.82 * reference)` are rejected and the next V4L2 buffer is
  dequeued, bounded to 12 attempts. Normal automatic AEC/AGC/AWB remains
  enabled.
- The capture path records `last_frame_mean_luma`, `good_luma_threshold` and
  cumulative `skipped_low_luma_frames`; startup explicitly writes
  `0x3503=0`, and `/camera/status` reports `aec_agc_control` plus the frame
  quality fields.
- `tools/camera_color_stability.py` samples a still endpoint and enforces
  absolute minimum neutral-scene luma plus luma, R/G and B/G range gates. The
  absolute gate was added after the power-cycle test showed a stably dark
  fallback could pass the range-only check. It is a live regression check
  with explicit pass/fail exit status and optional JSON trace output.

## Verification

- Pre-fix live command returned exit 1 with all three stability gates red:
  neutral-luma range 35.9749, R/G range 0.026887 and B/G range 0.040369.
- Python 3.13 tool tests cover neutral-scene masking and red/green verdicts.
- ESP-IDF 5.5.4 builds 0.2.16 (`firmware/esp32p4_eth/build/xytheta_esp32p4_eth.bin`,
  1,001,920 bytes). Signed release verification passed with SHA-256
  `22fe413e7179078e9fdef4ff8093257c3275e6f1718ead3902f000a0c3b41c4f`; the
  PI4 triggered a verified OTA and the ESP32 booted 0.2.16 with Ethernet and
  camera ready.
- The frame guard executed correctly during intermediate failures: luma
  measured29-30, threshold72, and 11/12 buffers were rejected.
- Physical PoE cycle confirmed by uptime reset, with room lights confirmed on:
  builds0.2.16-0.2.18 still returned dark frames (luma28.9-31.8, JPEG163-181KB,
  gain1023/1023). Version0.2.17 bounded the warm-up reference and added
  rejection decay; 0.2.18 removed `0x3503=0`; neither recovered brightness
  alone.
- Version0.2.19 added pre-init OV5647/IMX477 SCCB detection and generalized
  camera startup. After signed OTA and boot, live OV5647 reported chip ID
  `0x5647`; after one transitional68.60-luma frame,29 frames were stable:
  neutral luma97.7878-98.5804 (range0.7926), R/G range0.002266, B/G range
  0.002224, JPEG245,595-247,347 bytes. Gain settled608/1023, exposure
  1554/1729, threshold90.19, skipped buffers0. All four gates passed.

## Struggles and rejected approaches

- Manual AEC/AGC lock (`0x3503=3`) held brightness steady but produced a dark
  green image (`Y≈29`, R/G≈0.78, B/G≈0.55) even at maximum analog gain.
  Versions 0.2.11 and 0.2.12 were rejected.
- Lower AGC gain ceilings (`0x0220` and `0x03e0`) also held the sensor at the
  dark green response rather than eliminating the faulty top-end state.
  Versions 0.2.13 and 0.2.14 were rejected.
- OTA reboot did not clear the internal sensor state after manual control.
  Version 0.2.16 therefore explicitly requests automatic mode at startup, but
  a PoE power cycle is still required once to establish a clean comparison.
- Raising brightness or contrast in the HMI would only mask upstream frame
  instability and would contaminate color-based vision; it was not used.

## Risks and follow-up

The live OV5647 now passes the absolute and temporal gate with zero skipped
buffers. The first post-boot frame is transitional, so calibration/capture
sessions should discard an initial settling burst. Keep monitoring skipped
counts; the guard remains defense-in-depth, not proof the OV loop can never
misbehave again. The OV camera remains a placeholder pending the purchased
IMX477 module.

## Files

- `firmware/esp32p4_eth/main/camera_service.c/.h`: frame-luma guard,
  automatic-mode restart and status fields.
- `firmware/esp32p4_eth/main/http_service.c`: status JSON fields.
- `firmware/esp32p4_eth/version.txt`: 0.2.16.
- `tools/camera_color_stability.py` and
  `tools/tests/test_camera_color_stability.py`: live regression tool and tests.
- `firmware/esp32p4_eth/README.md`, `firmware/README.md`,
  `docs/integration/INTERFACES.md`: current firmware/interface state.
- `docs/report/lab-notes/2026-12-25-ov5647-temporal-brightness-color-stability.md`,
  `docs/report/lab-notes/README.md`, `docs/project/ENGINEERING_LOG.md`:
  measurements, history and pending validation gate.
