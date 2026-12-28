---
id: WSW-20261228-001
date: 2026-12-28
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: superseded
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
  - rotation
  - converter-v2
related:
  - WSW-20261224-001
  - RPSW-20261228-002
  - WSW-20261228-002
---

# Present the unmirrored IMX477 frame upright in the desktop machine camera

> Superseded later on 2026-12-28 by `WSW-20261228-002` after the camera module
> was physically rolled 90° counter-clockwise. The raw source is now upright
> landscape, so the desktop stage no longer rotates it.

## Summary

The deployed desktop **Machine camera** stage now turns the installed IMX477's
unmirrored `1920x1520` landscape source clockwise 90° into the operator's
upright portrait view. Printed words read normally and the A-axis motor is at
the lower-left/SW corner. The old OV5647 counter-clockwise rotation and its
portrait-specific sizing are retired.

## Reason

Firmware `0.2.29` removed the IMX477 sensor mirror after printed text on the
bed proved the raw source was reversed. The old HMI CSS still rotated every
source counter-clockwise by 90°, which turned the new landscape image into a
portrait frame with reversed text and the A-axis motor at lower-right. The
owner supplied the accepted orientation: words upright, motor lower-left.

## Implementation

- Scoped `.camera-stage .camera-feed` sizes the pre-turn landscape element with
  `width: min(100cqh, 126.3158cqw); height: auto`, capped so the post-turn
  portrait height fits the shared monitor stage.
- Applies `translate(-50%, -50%) rotate(90deg)` only. There is no reflection;
  raw ESP32/Pi pixels remain unmirrored for calibration and vision.
- Advances the desktop stylesheet cache key to
  `20261228-upright-imx477`, including Converter V2's embedded Device pane.
- Updates the desktop smoke assertion to require clockwise rotation and reject
  `scaleX(-1)` or `rotate(-90deg)` on the machine-camera feed.

## Verification

- `node hmi/tests/desktop_smoke.cjs` passed.
- Desktop CSS SHA-256:
  `30d57c4dc88eff1084d51c3033fcf2921e8187062e6162bd4a184b08cf80e73a`;
  index SHA-256:
  `878534d1d744824d517dac00b36ef951431792511fde6b0cb98f59921f795ef9`.
  Both were backed up and atomically installed under
  `/home/rpi/xytheta-hmi/desktop/`; installed hashes matched.
- A live headless-Chromium render of
  `/desktop/?embed=monitor&verify=upright-imx477` against the deployed HMI
  fetched the new stylesheet, connected to the live MJPEG stream and reported
  natural preview size `960x760` and computed transform
  `matrix(0, 1, -1, 0, -441.75, -349.719)`—clockwise 90° with no reflection.
- The captured 1424x1005 live frame showed the complete portrait picture
  fitted inside the wide stage, "Tombow ABT" text upright and readable, and
  the A-axis motor at lower-left. Screenshot SHA-256:
  `141c57f76f6be15662ec690c6d7d4076a56b87b853437cd4a6fc511f85c43701`.
- Documentation index rebuild/check passed for the branch's change notes.

## Struggles and rejected approaches

- First-pass removal of the old rotation left raw text sideways/mirrored
  because sensor HMIRROR was still enabled.
- CSS `scaleX(-1)` plus rotation was rejected: it could match letters, but it
  would leave the calibration source mirrored and put the A-axis motor on the
  wrong side.
- The counter-clockwise OV5647 rule was correct for the former portrait sensor
  but cannot be reused for the IMX477 landscape source.

## Risks and follow-up

- This is presentation only. `/api/camera/still`, `/api/camera/stream` bytes
  and saved source frames remain unmirrored sensor-aligned landscape pixels
  rotated 90° counter-clockwise relative to the operator portrait view.
- Future overlay/fiducial renderers must apply the same documented clockwise
  quarter-turn or work in raw coordinates explicitly.
- An already-open embedded Device WebView must be reopened/reloaded to fetch
  the new cached stylesheet key.

## Files

- `hmi/desktop/desktop.css`: clockwise portrait rotation and stage fitting.
- `hmi/desktop/index.html`: stylesheet cache key.
- `hmi/tests/desktop_smoke.cjs`: orientation/no-reflection regression checks.
- `hmi/README.md`: current desktop camera presentation.
- `docs/report/lab-notes/2026-12-28-desktop-imx477-upright.md`: live evidence.
- Engineering log and generated indexes.
