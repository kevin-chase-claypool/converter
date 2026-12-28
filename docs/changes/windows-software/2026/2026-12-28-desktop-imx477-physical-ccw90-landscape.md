---
id: WSW-20261228-002
date: 2026-12-28
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: verified
components:
  - hmi/desktop/desktop.css
  - hmi/desktop/index.html
  - hmi/tests/desktop_smoke.cjs
tags:
  - hmi
  - desktop
  - camera
  - imx477
  - orientation
  - landscape
  - converter-v2
related:
  - WSW-20261228-001
  - RPSW-20261228-002
---

# Present the physically rolled IMX477 directly as upright landscape

## Summary

The IMX477 module was physically rolled 90° counter-clockwise on its fixed
mount. Its raw `1920x1520` sensor frame is now upright landscape with readable
words, so the desktop **Machine camera** shows that frame directly with no
rotation, reflection or cropping. This supersedes the temporary clockwise
portrait presentation in `WSW-20261228-001`.

## Reason

The prior physical roll required the desktop HMI to turn an unmirrored
landscape sensor frame clockwise into portrait. After the owner rolled the
camera counter-clockwise, the wide 1920-pixel/75° sensor axis crossed the
west-perimeter-to-center corridor and the raw words were already upright. The
old HMI rotation would have turned the correct frame sideways and reduced its
useful field.

## Implementation

- Changed `.camera-stage .camera-feed` to fill a 100% by 100% stage with
  `object-fit: contain` and only `translate(-50%, -50%)` for centering.
- Removed the clockwise `rotate(90deg)` and the landscape-source pre-turn
  width cap.
- Advanced the desktop stylesheet cache key to
  `20261228-ccw90-landscape-imx477`.
- Updated the desktop smoke test to require direct landscape fitting and
  reject any `rotate()` or `scaleX(-1)` on the camera feed.

## Verification

- `node hmi/tests/desktop_smoke.cjs` passed.
- Local and installed hashes matched:
  - `desktop.css`:
    `f36907bb2fa4cca59d5c1b0aee32d1a9d1387026d2ccb9d6dc4a8052ec7f0ac2`
  - `index.html`:
    `75fa88f9e5a5da8d2361a95181d1b64a1416e7ce4b69280f10749c470defec44`
- A cache-busted direct ESP32 capture at `1920x1520` showed upright readable
  "WHAT DOES KNIGHTS OF COLUMBUS..." text and the center magnet at right. Raw
  SHA-256:
  `eecc8f68ba249673f471be3343aa01cd581ca9aa881679d29957775d3f3314b2`.
- Headless Chromium rendering of the deployed embedded monitor against the
  live MJPEG stream reported preview `960x760` and computed transform
  `matrix(1, 0, 0, 1, -643, -441.75)`—translation only, with identity rotation
  and no reflection. The `1424x1005` capture showed the full camera stage in
  upright landscape; SHA-256
  `b0d7101a00f4c1e6970fceb8f3e7d0e36777fd36bc3925ef3572550d03c2448f`.

## Struggles and rejected approaches

- `WSW-20261228-001` was correct for the sideways physical mount, not for the
  subsequently rolled camera. Keeping its clockwise rotation would display the
  now-upright source sideways.
- Mirroring was not introduced. Firmware `0.2.29` still has sensor HMIRROR and
  VFLIP off, so raw and operator pixels have the same chirality.
- Cropping to portrait was rejected because the rotated camera's wide
  horizontal field is useful for the radial framing and closer working height.

## Risks and follow-up

- Raw stills, MJPEG bytes, HMI preview and calibration frames are now the same
  upright landscape orientation. Future overlays should use these coordinates
  without an implicit quarter-turn.
- An already-open embedded Device WebView must be reopened/reloaded to fetch
  the new stylesheet key.
- Focus and working-distance qualification remain ongoing; this UI change
  does not alter optics.

## Files

- `hmi/desktop/desktop.css`: direct upright landscape fit, no transform.
- `hmi/desktop/index.html`: new stylesheet cache key.
- `hmi/tests/desktop_smoke.cjs`: no-rotation/no-reflection regression checks.
- `hmi/README.md`: current desktop camera presentation.
- `docs/report/lab-notes/2026-12-28-desktop-imx477-ccw90-landscape.md`: live
  verification.
- Superseded note `WSW-20261228-001`, engineering log and generated indexes.
