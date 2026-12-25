---
id: RPSW-20261224-003
date: 2026-12-24
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: verified
tags:
  - esp32-p4
  - ov5647
  - camera
  - exposure
  - gain
  - diagnostics
  - low-light
  - ota
components:
  - firmware/esp32p4_eth/main/camera_service.c
  - firmware/esp32p4_eth/main/camera_service.h
  - firmware/esp32p4_eth/main/http_service.c
  - firmware/esp32p4_eth/version.txt
related:
  - RPSW-20261224-001
  - RPSW-20261224-002
---

# Expose OV5647 exposure and gain diagnostics for the dark mounted view

## Summary

Firmware 0.2.10 adds read-only OV5647 exposure and gain readback to
`GET /camera/status`. When the mounted view later became nearly black, the
readback showed the sensor already at **maximum analog gain (1023/1023)** and
**1554 of 1729 maximum exposure lines (about 90%)**. The dark image was
light-starved; the restored ceilings from 0.2.8 were not stopping the auto
loop early.

## Reason

The operator reported no visible image after the camera had earlier produced
bright frames. The HMI label said `Live MJPEG · Streaming`, but the raw still
was only:

- luma mean 4.95/255, range 0-42, p1/p50/p99 = 1/5/9;
- an 81,806-byte 800x1280 JPEG that contained amplified colour noise;
- operator confirmation that only the blue tape could barely be made out.

The adapter, HMI proxy and ESP32 were all fresh and streaming; the device had
encoded about 61,000 frames. There was no firmware register evidence to say
whether auto-exposure was pinned low, at its ceiling, or seeing no light, so
version 0.2.8 could not distinguish a control defect from an illumination
problem.

## Implementation

- `camera_service.c` adds a small SCCB register reader on the existing OV5647
  I2C handle. After each dequeued frame it reads the live exposure registers
  `0x3500-0x3502`, gain registers `0x350a-0x350b`, exposure ceiling
  `0x3a14-0x3a15`, and gain ceiling `0x3a18-0x3a19`.
- The OV5647 reports exposure with four fractional bits. `exposure_lines` is
  published as the integer line count (`raw >> 4`); `max_exposure_lines`, raw
  `analog_gain` code and `max_gain` code are published alongside it.
- `camera_status_t` and `http_service.c` expose the four additional JSON
  fields. They are diagnostic output only. Capture timing, resolution, JPEG
  quality, streaming and motion authority are unchanged.
- `version.txt` advances to 0.2.10. A brief intermediate 0.2.9 exposed the
  unscaled exposure register as if it were lines; 0.2.10 corrected that before
  the measurements below.

## Verification

- ESP-IDF 5.5.4 built version 0.2.10. Production signing and verification
  passed: 1,000,880 bytes, SHA-256
  `1ee930031ca849ac7f173ccfc980a131dc642546c4b08442c1a8b58c2833eb08`.
- The Pi4 OTA server backed up the prior release, published 0.2.10 through the
  signed manifest and the ESP32 rebooted into `ota_1`, reporting version
  0.2.10, Ethernet 100 Mb/s full duplex and camera ready.
- Three consecutive `/camera/status` reads after one fresh frame returned:

  ```json
  {"width":800,"height":1280,"jpeg_quality":80,
   "exposure_lines":1554,"max_exposure_lines":1729,
   "analog_gain":1023,"max_gain":1023}
  ```

  The same values were observed after a fresh reboot, so this was not an
  accumulated drift state in the old process.
- The post-upgrade HMI still measured RGB means 5.15/4.92/1.78, luma mean
  4.63, range 0-47 and 75,492 bytes. Bright green/blue frames from the earlier
  illuminated view were approximately luma 64-100 with 174-304 KB JPEGs.
- No motion, macro, controller setting or camera physical position changed.

## Struggles and rejected approaches

- Raising the gain ceiling again was rejected: the sensor is already at its
  reported maximum gain code 1023. The earlier dark-frame fix restored the
  ceiling; it did not guarantee enough light in every later scene.
- Treating the HMI as stale was rejected because a direct `/camera/still`
  fetch contained the same dark noise and the device frame counter advanced.
- Reporting the raw 24,864 exposure register as lines was misleading because
  the low four bits are fractional. 0.2.10 publishes the correct integer 1554
  lines while retaining the ceiling value 1729.

## Risks and follow-up

- The present camera is light-limited. More scene illumination is the clean
  fix for a low-noise colour image. No IR illuminator or low-light lamp is
  part of the current hardware.
- Raising exposure further requires extending sensor vertical blanking and
  lowering frame rate; at maximum analog gain this trades monitoring cadence
  and motion blur for signal and cannot recover colour detail that is not
  present. That mode is not enabled by this diagnostic change.
- The diagnostic fields are read once per captured frame over SCCB and have
  not had a long thermal or concurrent-client soak.

## Files

- `firmware/esp32p4_eth/main/camera_service.c` and `.h`: register readback and
  corrected line units.
- `firmware/esp32p4_eth/main/http_service.c`: status JSON fields.
- `firmware/esp32p4_eth/version.txt` and `README.md`: 0.2.10 identity and
  measured low-light finding.
- `docs/integration/INTERFACES.md`: status-field documentation.
- `docs/report/lab-notes/2026-12-24-ov5647-dark-frame-register-readback.md`:
  raw measurements.
- `docs/project/ENGINEERING_LOG.md`: deployment and diagnosis event.
