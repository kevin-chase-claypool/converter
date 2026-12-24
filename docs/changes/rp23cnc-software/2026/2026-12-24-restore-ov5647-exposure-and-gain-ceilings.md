---
id: RPSW-20261224-001
date: 2026-12-24
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
  - windows-software
status: verified
components:
  - firmware/esp32p4_eth/main/camera_service.c
  - firmware/esp32p4_eth/version.txt
tags:
  - esp32-p4
  - ov5647
  - camera
  - exposure
  - gain
  - brightness
  - ota
  - mounted-camera
related:
  - RPSW-20261223-005
  - RPSW-20261223-003
---

# Restore OV5647 exposure and gain ceilings for the mounted view

## Summary

ESP32-P4 camera firmware 0.2.8 raises the OV5647's internal auto-exposure and
auto-gain ceilings after `esp_video_init`. On the mounted bed-facing view this
raised mean luma from **8.15/255** to **64.26-100.19/255** across four
post-upgrade stills. The live HMI camera returned to `Streaming` and the image
is visibly bright instead of near-black.

## Reason

The operator reported that the installed machine camera looked very dim.
The feed was healthy: 800x1280 streaming, fresh status, valid JPEG, and the
device frame counter advanced. Pixel measurement showed a genuine exposure
problem rather than a dark UI theme:

- pre-upgrade luma mean 8.15, range 1-24, p1/p50/p99 = 5/8/12;
- 99.83% of pixels below 16 and none above 235;
- 43,685-byte JPEG with almost no usable image contrast.

The vendor OV5647 800x1280 RAW8 mode programs the sensor's auto-exposure and
auto-gain ceilings at `0x0040` exposure lines and `0x0022` gain. Under the
mounted bed lighting the sensor's internal AE loop could not raise the image
brightness enough within those limits.

## Implementation

- `camera_service.c` now adds an I2C device handle for the OV5647 at `0x36`
  after `esp_video_init` and writes four documented AEC/AGC ceiling registers
  through the existing camera SCCB bus.
- `0x3a14/0x3a15` are set to `0x06c1` (1729 lines, the nominal VTS - 4
  exposure limit) instead of the vendor mode's `0x0040`.
- `0x3a18/0x3a19` are set to `0x03ff` instead of `0x0022`, restoring a
  practical analog gain ceiling.
- The sensor's own auto-exposure/auto-gain loop remains enabled and chooses
  actual exposure and gain frame by frame. No fixed exposure, host-side
  brightness filter, JPEG quality change, resolution change, new HTTP route,
  or motion interface was added.
- If the tuning writes fail, the service logs a warning and continues with the
  vendor ceilings; camera readiness and failure behavior are unchanged.
- `version.txt` advances from 0.2.7 to 0.2.8.

## Verification

- ESP-IDF 5.5.4 `idf.py build` completed with project version 0.2.8; binary
  size 1,000,192 bytes.
- `tools/ota_release.py sign` and `verify` succeeded with the production
  private/public key pair. Signed SHA-256:
  `a2a5bc8566779c8a2cf0329860c12dac794146b64de851173764fe7abcf881d3`.
- The Pi4 release server backed up 0.2.7 to
  `/var/backups/xytheta-esp32p4-ota-0.2.7-20261224T214456Z/`, installed the
  binary before its atomically moved manifest, and accepted `POST /ota/check`.
- The ESP32 rebooted into `ota_1`, reported version 0.2.8, Ethernet
  100 Mb/s full duplex, camera `ready`, 800x1280, JPEG quality 80. Pi services
  `xytheta-camera.service` and `xytheta-hmi-web.service` remained active.
- Four post-upgrade stills fetched through the Tailscale HMI route were valid
  distinct 800x1280 JPEGs measuring:

| Sample | Luma mean | Luma range | p1 / p50 / p99 | JPEG bytes |
|---|---:|---:|---|---:|
| Before 0.2.8 | 8.15 | 1-24 | 5 / 8 / 12 | 43,685 |
| After 1 | 97.89 | 5-233 | 53 / 94 / 166 | 291,451 |
| After 2 | 100.01 | 1-235 | 54 / 96 / 167 | 304,073 |
| After 3 | 64.26 | 4-153 | 36 / 62 / 104 | 173,961 |
| After 4 | 100.19 | 4-231 | 54 / 96 / 167 | 303,730 |

- After clicking **Open / reload monitor** in Converter V2, the embedded HMI
  reported `Live MJPEG · Streaming`; `/api/camera/status` reported Streaming,
  fresh 800x1280, and the ESP32 frame counter advanced 19 -> 20 -> 21 at the
  camera service's one-second preview poll.
- Visual inspection of the rotated still showed a bright green bed surface
  and the blue tape region clearly distinguishable. No motion, macro, or
  controller setting was touched.

## Struggles and rejected approaches

- The earlier 800x800 near-black frames were caused by the lens cap; this
  mounted-view frame was taken with the cap off, was clearly structured after
  six-times brightening, and had a maximum of only 24, so it was not the old
  cap symptom.
- Raising JPEG quality or applying CSS brightness would not restore detail
  that the sensor never captured. The raw JPEG itself was underexposed.
- A fixed manual exposure was rejected because room lighting and the bed view
  can change; restoring the auto-loop ceilings lets the sensor adapt.

## Risks and follow-up

- The 0.2.8 image is bright enough to monitor but still visibly noisy and
  green-tinted under current lighting. White balance, colour, focus, lens
  distortion, lighting uniformity, and metrology suitability are not
  qualified by this change.
- Only four post-upgrade stills were measured; sample 3 was lower at 64.26 and
  the cause of that dip was not isolated. A longer mounted-view exposure
  stability and frame-rate soak remains open.
- The ceiling values are OV5647-specific firmware constants. A different
  sensor or driver mode must not inherit them without review.
- Firmware rollback remains available by restoring the backed-up 0.2.7 pair;
  automatic rollback of an intentionally bad image is still unevidenced.

## Files

- `firmware/esp32p4_eth/main/camera_service.c`: OV5647 SCCB ceiling tuning.
- `firmware/esp32p4_eth/version.txt`: 0.2.8 release identity.
- `firmware/esp32p4_eth/README.md`: current deployed version and measurements.
- `docs/integration/INTERFACES.md`: current camera firmware capability note.
- `docs/report/lab-notes/2026-12-24-ov5647-mounted-view-brightness.md`: raw
  before/after evidence.
- `docs/project/ENGINEERING_LOG.md`: deployment and verification event.
