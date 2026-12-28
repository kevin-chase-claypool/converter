---
id: WSW-20261228-005
date: 2026-12-28
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - hmi/desktop/desktop.js
  - hmi/desktop/desktop.css
  - hmi/desktop/index.html
  - hmi/tests/desktop_smoke.cjs
tags:
  - hmi
  - camera
  - focus
  - digital-zoom
  - still-capture
  - full-resolution
related:
  - WSW-20261228-003
  - WSW-20261228-004
---

# Use refreshed full-resolution captures for Machine camera zoom above 1×

## Summary

Machine camera zoom presets **2× / 4× / 10×** now display the full-resolution
`1920x1520` `/api/camera/still` source, refreshed about once per second,
instead of enlarging the `960x760` MJPEG preview. **1×** remains the efficient
live MJPEG feed. This gives manual focus inspection the maximum pixels the
sensor currently provides.

## Reason

The earlier CSS zoom enlarged reduced monitoring pixels and made the focused
image look blurry/pixelated. The owner asked to stream/capture with digital
zoom so the lens could be focused maximally. The full-resolution still route
already exists and preserves sensor detail; polling it only while zoomed
avoids raising bandwidth for ordinary phone/desktop monitoring.

## Implementation

- Added `refreshCameraZoomStill()`: when zoom is above 1×, camera mode is
  Preview and status is streamable, preload one full-resolution
  `/api/camera/still?zoom=N&capture=timestamp`; swap the zoomed image only
  after it loads, preventing blank flicker.
- Zoomed view uses `data-camera-zoom-still`, natural `1920x1520` JPEG and the
  existing centered 2×/4×/10× transforms. Label reports `HQ capture zoom`.
- A one-second interval refreshes zoomed stills; requests are client-driven
  and stop when zoom returns to 1× or page closes.
- 1× keeps the existing `/api/camera/stream` MJPEG at `960x760`.
- Advanced CSS/JS cache keys to `20261228-camera-hq-zoom`.

## Verification

- `node hmi/tests/desktop_smoke.cjs` passed with full-resolution zoom and
  refresh assertions.
- Installed hashes matched:
  JS `82277da1933e9bb6c8e711c696673175009cc1aacb5ffbf5dc0e6bb167a772af`,
  CSS `12d0e7fcbb3e8e28cb293181c8e88cc8f8c979366487c9a772ce1b199a5b935e`,
  index `63b76366c080b222abe1f59513c733fbf728e4482f50532f7acf9fa61f7eb241`.
- Live Chromium CDP verified:
  - 1×: `/api/camera/stream`, natural `960x760`, identity centered transform.
  - 2×: `/api/camera/still`, natural `1920x1520`, transform scale2.
  - After 1.5 s: capture timestamp changed while natural size stayed
    `1920x1520`, proving periodic refresh.
  - 10×: full `1920x1520` still source, transform scale10.
  - Clicking 1× returned to `/api/camera/stream` at `960x760`.

## Struggles and rejected approaches

- Merely raising global Pi MJPEG preview size/bandwidth was rejected because
  it burdens phone/live monitoring even when nobody is focusing.
- Server-side cropping was rejected: full-resolution browser zoom already
  accesses all available pixels without additional Pi CPU.
- No software focus was added; this lens is manual only. The feature improves
  what the operator can see while turning the ring.

## Risks and follow-up

- While zoomed, full-resolution stills refresh about once per second and use
  significantly more bandwidth than 1× MJPEG (~300–370 KB per refresh on the
  current scene). Return to 1× after focusing to restore normal monitoring;
  reload also resets zoom to 1×.
- This is monitoring/focus assistance, not a metrology record stream. Use a
  captured full still or calibration adapter for evidence.
- Centered zoom still has no pan.

## Files

- `hmi/desktop/desktop.js`: full-resolution zoom refresh and UI label.
- `hmi/desktop/desktop.css`, `index.html`: updated comments/cache keys.
- `hmi/tests/desktop_smoke.cjs`, `hmi/README.md`: checks/current behavior.
- `docs/report/lab-notes/2026-12-28-desktop-camera-hq-zoom.md`.
- Engineering log and generated indexes.
