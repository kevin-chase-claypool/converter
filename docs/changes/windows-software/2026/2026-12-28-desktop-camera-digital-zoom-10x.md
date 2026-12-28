---
id: WSW-20261228-004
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
  - camera
  - mjpeg
  - digital-zoom
  - monitoring
related:
  - WSW-20261228-003
  - WSW-20261228-005
---

# Extend desktop Machine camera monitoring zoom to 10×

> Superseded for zoom above 1× by `WSW-20261228-005`: the 10× preset remains,
> but now enlarges refreshed full-resolution captures rather than 960×760
> MJPEG preview pixels.

## Summary

The Machine camera toolbar now offers **1× / 2× / 4× / 10×** digital zoom.
The added 10× setting is centered CSS enlargement for coarse focus/framing.
It remains presentation-only and is expected to look pixelated because the
monitoring preview is `960x760`.

## Reason

The owner asked whether zoom could exceed 4× and suggested 10×. Because zoom
scales already-received browser pixels, extending the range adds no Pi CPU,
network traffic, upstream framing change or metrology data change.

## Implementation

- Added `10` to the shared zoom button list and `camera-zoom-10` class mapping.
- Added `.camera-feed.camera-zoom-10 { transform: translate(-50%,-50%)
  scale(10); }`.
- Advanced CSS/JS cache keys to `20261228-camera-digital-zoom-10x`.
- Updated README and smoke assertions for the 10× button and scale.

## Verification

- `node hmi/tests/desktop_smoke.cjs` passed.
- Installed hashes matched local:
  CSS `3d4d496729b1b4b0c1695fa4d013daa5db6cfda15cce6231d4e6c89a65fd5dd4`,
  JS `f5a326db05e77b51f094107c0d27ac1f20f28227f2f6f82781a07318279a3ab7`,
  index `ebb3c5442ba0017b94f8ecc44f4397165c05823f704911462388b7990bb2c9ad`.
- Live headless Chromium on `embed=monitor` found buttons
  `1×,2×,4×,10×`. Clicking 10× reported class
  `camera-feed camera-zoom-10`, computed transform
  `matrix(10,0,0,10,-643,-441.75)`, `aria-pressed=true`, and natural preview
  `960x760`.

## Struggles and rejected approaches

- None. Existing shared zoom helper accepted the additional scale directly.
- Server-side 10× crop was rejected because it would add Pi work and still
  cannot create source detail.

## Risks and follow-up

- At 10× the preview is intentionally very pixelated: each preview pixel is
  enlarged about ten display times. Use it only for coarse focus/framing, not
  measurements or fine text verification.
- Zoom remains centered with no pan.

## Files

- `hmi/desktop/desktop.js`, `desktop.css`, `index.html`: 10× zoom.
- `hmi/tests/desktop_smoke.cjs`, `hmi/README.md`: checks/current behavior.
- Engineering log, change/lab indexes and dated lab note.
