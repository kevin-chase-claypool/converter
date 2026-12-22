---
id: WSW-20261222-002
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/live-preview.js
  - hmi/styles.css
  - hmi/desktop/desktop.css
  - hmi/app.js
  - hmi/desktop/desktop.js
tags:
  - converter-v2
  - hmi
  - live-preview
  - zoom
  - pinch
  - vector
related:
  - WSW-20261222-001
  - WSW-20261221-022
---

# Add wheel and pinch zoom to the live preview

## Summary

The phone and laptop live plasma previews now zoom from 100% to 16× using the
mouse wheel, trackpad zoom, phone pinch, or fixed − / percentage / + buttons.
Dragging pans when zoomed, and double-click or the percentage button fits the
view. Zoom uses a native SVG camera transform with non-scaling strokes, so the
paths become sharper rather than magnifying a coarse bitmap.

## Reason

The dense completed-job preview was hard to inspect at the fixed 320×220
composition. Mouse-wheel and pinch zoom were absent, and CSS bitmap scaling
would not be sufficient for vector G-code detail.

## Implementation

- Wrapped SVG geometry in `.preview-camera` while leaving background, title,
  defs, and caption fixed outside the camera transform.
- Added a 1–16× SVG matrix camera with cursor-centred wheel zoom, two-pointer
  pinch distance/centre tracking, one-pointer drag panning, bounded translation,
  double-click reset, and fixed zoom controls.
- Added `vector-effect: non-scaling-stroke` to stroked vector geometry so dense
  paths remain thin and readable while geometry expands.
- Applied the interaction and controls identically through the shared
  `live-preview.js` used by touch and desktop.
- Shortened the preview caption and kept the zoom controls in the top-right
  overlay so they do not overlap on the touch layout.

## Verification

- `node --check hmi/live-preview.js`, touch smoke, and desktop smoke passed.
- Pure zoom tests cover cursor-centred zoom, 16× clamp, and bounded horizontal
  and vertical pan.
- Full HMI Python suite: **68/68 passed**; proxy/CSS contracts assert wheel and
  pointer handlers, touch-action capture, non-scaling strokes, and zoom
  controls in both views.
- Live OTA `49b8f7f3-dirty-20261222135334` passed checksum and service health.
- Authenticated browser review on the deployed completed preview showed:
  - real wheel input changed zoom from 100% to 146% while page scroll remained
    unchanged at `scrollY=553`;
  - two + button presses reached 182% with
    `matrix(1.822500 0 0 1.822500 -131.600 -90.475)`;
  - drag pan changed translation without changing scale;
  - paths remained sharp at 182%, and the phone layout showed the zoom controls
    without covering the shortened caption.

## Struggles and rejected approaches

- Scaling the raster/screenshot or CSS-transforming the entire SVG risked
  blurry or coarse paths and also magnified strokes and the fixed caption.
- Changing the root `viewBox` interfered conceptually with live bed rotation
  and head coordinates. A nested SVG camera group keeps all live coordinates
  unchanged.
- Allowing the preview to scroll the page on the same wheel gesture would make
  zoom unreliable; a loaded preview captures wheel and touch gestures while
  page scrolling remains available outside the preview.

## Risks and follow-up

- Mouse-wheel zoom, button zoom, drag panning, and crisp vector rendering were
  exercised live. Pinch uses the shared two-pointer handler and zoom math but
  was not physically exercised with two fingers during this deployment.
- The preview is intentionally capped at the Sender renderer's vector
  complexity; zoom improves inspection of those paths but does not regenerate
  omitted high-density G-code segments.

## Files

- `hmi/live-preview.js`: SVG camera, gestures, bounds, reset, and overlay
  controls.
- `hmi/styles.css`, `hmi/desktop/desktop.css`: gesture capture, cursor,
  non-scaling strokes, and control styling.
- `hmi/app.js`, `hmi/desktop/desktop.js`: accessible interactive-preview
  container semantics.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`: zoom math and
  deployed asset contracts.
- `hmi/README.md`, `hmi/deploy/OTA.md`: current-state and release record.
- `docs/report/lab-notes/2026-12-22-hmi-preview-wheel-pinch-zoom.md`: live
  verification evidence.
