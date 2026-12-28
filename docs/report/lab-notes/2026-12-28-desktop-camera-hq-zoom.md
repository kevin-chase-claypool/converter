# Lab Note: 2026-12-28 - Full-resolution capture-backed Machine camera zoom

## Objective

Give 2×/4×/10× desktop Machine camera zoom access to the `1920x1520` source
instead of enlarging the `960x760` MJPEG preview, and verify return to normal
live feed at 1×.

## Configuration

- Embedded desktop page on Pi port 8766.
- Headless Chromium `156.0.8078.79`, viewport `1424x1005`.
- Installed JS:
  `82277da1933e9bb6c8e711c696673175009cc1aacb5ffbf5dc0e6bb167a772af`.
- Installed CSS:
  `12d0e7fcbb3e8e28cb293181c8e88cc8f8c979366487c9a772ce1b199a5b935e`.
- Installed index:
  `63b76366c080b222abe1f59513c733fbf728e4482f50532f7acf9fa61f7eb241`.

## Code and commands used

`refreshCameraZoomStill()` preloads `/api/camera/still` with zoom and timestamp
parameters, swaps only after load, and runs on a one-second interval while
zoom is above 1×. Smoke test:

```powershell
node hmi\tests\desktop_smoke.cjs
```

Live CDP evaluated the image tag/source, natural dimensions and computed CSS
transform before and after clicking the zoom controls.

## Procedure and results

```text
1x     MJPEG stream,      960x760,   matrix(1,0,0,1,...)
2x     HQ still capture,  1920x1520, matrix(2,0,0,2,...)
       capture timestamp changed after 1.5 s; size stayed 1920x1520
10x    HQ still capture,  1920x1520, matrix(10,0,0,10,...)
1x     returned to MJPEG, 960x760,   matrix(1,0,0,1,...)
```

The 2× first source token was `1798482422776`; after 1.5 s it was `1798482424114`.
This proves the zoomed view refreshes from new full-resolution captures.

## Limitations

Full-resolution stills transfer roughly `300–370 KB` each at about one refresh
per second while zoomed. This is acceptable for temporary manual focus on the
requesting desktop/browser but not desirable as a permanent phone stream. 1×
restores the low-bandwidth MJPEG path; page reload also defaults to 1×.

The image source remains full-resolution monitoring, not a saved/metrology
record. Zoom is centered and cannot exceed source detail; lens chromatic
aberration/softness at extreme enlargement remains physically visible.

## Decision and next action

Use HQ zoom to tune focus, then click 1× to return to normal monitoring. No
persistent camera or Pi service configuration was changed.
