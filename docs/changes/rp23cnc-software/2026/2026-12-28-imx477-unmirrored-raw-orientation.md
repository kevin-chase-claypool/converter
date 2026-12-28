---
id: RPSW-20261228-002
date: 2026-12-28
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
  - hardware
status: verified
components:
  - firmware/esp32p4_eth/sdkconfig.defaults
  - firmware/esp32p4_eth/version.txt
tags:
  - camera
  - imx477
  - orientation
  - mirror
  - hmi
  - jpeg
related:
  - RPSW-20261228-001
---

# Remove the IMX477 sensor mirror so text has the correct chirality

## Summary

Firmware `0.2.29` disables the IMX477 horizontal sensor mirror. Raw ESP32 and
Pi frames are now unmirrored landscape images from the sideways-mounted
sensor. The deployed HMI rotates that source clockwise 90° into the operator's
upright portrait view, so the printed words read normally and the A-axis motor
is at the lower-left/SW corner.

## Reason

With the upstream `CONFIG_CAMERA_IMX477_HMIRROR=y` setting, printed words on
the bed appeared reversed. Applying only a UI rotation corrected the motor
position but preserved the mirror. The letters provided an unambiguous
chirality reference: the raw source itself had to stop mirroring.

## Implementation

- Replaced `CONFIG_CAMERA_IMX477_HMIRROR=y` with an explicit unset in
  `firmware/esp32p4_eth/sdkconfig.defaults`; VFLIP remains unset.
- Advanced the signed firmware version to `0.2.29`.
- Kept the raw sensor output landscape. This does not make the raw JPEG
  operator-upright by itself: it is an unmirrored quarter-turn view.
- The presentation rotation is owned by the HMI on `v2/csharp-desktop`:
  `WSW-20261228-001` replaces the retired counter-clockwise OV5647 rotation
  with the clockwise IMX477 rotation required by this source.

## Verification

- ESP-IDF `5.5.4` built `0.2.29`: `1,026,240` bytes, SHA-256
  `ea8613e2c83e5a2eee21f55a6a8c46c7903567d0ca0bb551a3a658207c11adf9`.
  The signed image verified against the embedded public key and installed
  through the production Pi OTA path, rebooting `ota_1`.
- `/health` and `/camera/status` reported version `0.2.29`, Ethernet healthy,
  `IMX477`, chip ID `1143`, `ready`, `1920x1520`.
- Direct `/camera/frame.jpg` returned a valid `1920x1520` JPEG of `318,916`
  bytes, SHA-256
  `2c3dd04bcc0af24b407f2e7328febbeed841de359493832893879f733c9570e9`.
  Inspection confirmed the words were no longer reversed in the raw source;
  the sensor remains rotated a quarter-turn relative to the operator view.
- A live headless-Chromium render of the deployed desktop HMI after the paired
  `WSW-20261228-001` deployment showed the full portrait frame with upright
  "Tombow ABT" text and the A-axis motor at lower-left. Computed transform:
  `matrix(0, 1, -1, 0, -441.75, -349.719)`, a 90° clockwise rotation with no
  reflection.
- Documentation index rebuild/check passed for 652 change notes.

## Struggles and rejected approaches

- Removing the HMI rotation while the sensor mirror remained left the raw
  landscape frame sideways and reversed on screen.
- Adding `scaleX(-1)` in the HMI would have corrected the letters but pushed
  the A-axis motor to the wrong side and preserved a mirrored metrology source.
- Enabling VFLIP or both sensor flips cannot produce the required quarter-turn;
  the physical mounting needs the separate HMI rotation.

## Risks and follow-up

- Raw API clients and calibration code must treat `1920x1520` frames as
  unmirrored sensor-aligned landscape pixels that require a clockwise quarter
  turn for the operator portrait frame. Do not infer operator orientation from
  raw pixel axes without applying that documented extrinsic rotation.
- The HMI has a presentation-only rotation. Saved stills and MJPEG bytes
  remain in the unmirrored raw orientation for future calibration.
- Focus, exposure/white balance, FOV and ring commissioning remain open.

## Files

- `firmware/esp32p4_eth/sdkconfig.defaults`: disable the IMX477 sensor mirror.
- `firmware/esp32p4_eth/version.txt`: `0.2.29`.
- Firmware, camera-handoff, BOM and engineering-log orientation state.
- `docs/report/lab-notes/2026-12-28-imx477-unmirrored-raw.md`: raw evidence.
- Paired HMI change `WSW-20261228-001` on `v2/csharp-desktop`.
