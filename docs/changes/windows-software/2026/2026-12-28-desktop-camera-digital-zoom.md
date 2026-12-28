---
id: WSW-20261228-003
date: 2026-12-28
category: windows-software
affected_categories:
  - windows-software
status: superseded
components:
  - hmi/desktop/desktop.css
  - hmi/desktop/desktop.js
  - hmi/desktop/index.html
  - hmi/tests/desktop_smoke.cjs
tags:
  - hmi
  - desktop
  - camera
  - mjpeg
  - digital-zoom
  - monitoring
  - converter-v2
related:
  - WSW-20261228-002
  - WSW-20261228-005
---

# Add monitoring-only 1×/2×/4× digital zoom to the desktop Machine camera

> Superseded for zoom above 1× by `WSW-20261228-005`: zoomed views now use
> refreshed full-resolution still captures rather than enlarging MJPEG preview.

## Summary

The desktop Machine camera now offers **1× / 2× / 4× digital zoom** for visual
focus and detail checks in both the full Camera page and the embedded overview
card used by Converter V2. Zoom scales the already-received MJPEG/still
presentation around the stage center. Raw API images, saved stills, bandwidth
and metrology evidence are unchanged.

## Reason

Manual lens focus and small bed text need a larger operator view. Server-side
cropping or higher-bandwidth streaming would add Pi work and could create a
different monitoring image. CSS enlargement costs no additional upstream
request and preserves the calibrated frame.

## Implementation

- Added `app.camera.zoom`, default `1`, and a shared `cameraZoomButtons()`
  control used by both overview and Camera-page rendering.
- Added `.camera-zoom-2` / `.camera-zoom-4` transforms as uniform CSS `scale`
  around the existing centered camera feed. No rotation, reflection, crop,
  server transcoding change or raw-frame mutation is applied.
- Controls expose `aria-pressed`, and each button notes that zoom is monitoring
  only with raw stills unchanged.
- Advanced CSS and JS cache keys to `20261228-camera-digital-zoom-2`.

## Verification

- `node hmi/tests/desktop_smoke.cjs` passed with added default-zoom, control
  presence and 2×/4× CSS assertions.
- Deployed hashes matched local:
  - `desktop.css`:
    `998cef5b49075c846b461e6918f2e4122e164000a9464c881cee51c31d608eae`
  - `desktop.js`:
    `7c0d65951ba56a614ba5a9081612c5fd5ad923e30bd95cdbf49f30401c054f84`
  - `index.html`:
    `bfd3379f995c04210ffeead23096dd75a7e66803cee3a198ab46311970f78f06`
- Live headless Chromium on `/desktop/?embed=monitor` found buttons `1×`,
  `2×`, `4×` with `1×` pressed. Clicking 2× produced computed transform
  `matrix(2,0,0,2,-643,-441.75)` and `aria-pressed=true`; clicking 4×
  produced `matrix(4,0,0,4,-643,-441.75)` and `aria-pressed=true`. The live
  image remained connected at natural preview `960x760`.
- The 1424x1005 live 4× capture showed enlarged paper detail with the stream
  label still `Live MJPEG · Streaming`; SHA-256
  `3c919a31acb06fec95091845da900a1cbb4328a9467755616bec600026fac94b`.

## Struggles and rejected approaches

- The first deployment put zoom controls only in `renderCamera()`. Live CDP
  testing of Converter V2's `embed=monitor` overview found no buttons because
  that path uses `overviewCameraCard()`. The controls were extracted into one
  helper and included in both render paths before acceptance.
- Server-side zoom/crop was rejected because it would consume Pi CPU or alter
  the monitoring bytes and still offers no metrology benefit.

## Risks and follow-up

- Digital zoom cannot create detail absent from the 960x760 preview; 4× is for
  manual focus/framing assistance, not measurement.
- Zoom is centered with no pan. If off-center targets need enlargement, a
  future monitoring-only pan control can be added without changing the raw
  stream.
- Open pages need reload/reopen to fetch the new cache key.

## Files

- `hmi/desktop/desktop.js`: shared zoom controls and state.
- `hmi/desktop/desktop.css`: 2×/4× monitoring scale transforms.
- `hmi/desktop/index.html`: new CSS/JS cache keys.
- `hmi/tests/desktop_smoke.cjs`: zoom regression assertions.
- `hmi/README.md`: current camera zoom behavior.
- `docs/report/lab-notes/2026-12-28-desktop-camera-digital-zoom.md`: live proof.
- Engineering log and generated indexes.
