---
id: WSW-20261222-012
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/plasma-renderer.js
  - hmi/live-preview.js
  - hmi/styles.css
  - hmi/desktop/desktop.css
  - hmi/tests/plasma-renderer.cjs
tags:
  - hmi
  - plasma
  - webgl
  - xy
  - reticle
  - visualization
related:
  - WSW-20261222-011
---

# Add full-gantry translucent XY axes to the live plasma preview

## Summary

The live plasma view now draws both full XY gantry axes as two full-viewport
translucent cyan lines. The horizontal line is at the interpolated pen Y and
the vertical line at pen X; they intersect exactly at the pen point and leave
the completed white artwork dominant. WebGL draws the cross and plasma head in
the same frame; the SVG fallback carries an equivalent full-span cross with the
animated head.

## Reason

The plasma head and rotating bed showed motion, but the current X and Y gantry
planes were not readable as a distinct spatial reference. Full-length
translucent axes make their intersection—the pen point—legible without
obscuring fine completed strokes or implying a new measurement.

## Implementation

- `plasma-renderer.js` compiles a second lightweight WebGL line program.
  Each active frame draws the two viewport-spanning axes at 0.22 alpha, from
  screen edge to screen edge, before the additive plasma glow and spikes.
- The cross uses the same predicted X/Y position, zoom, device-pixel scale, and
  animation-frame timestamp as the plasma head. It therefore moves on the
  same interpolated clock as the bed and head.
- The SVG/CSS fallback adds two overextended `.plasma-xy-cross-axis` lines
  inside the moving head group; the SVG viewport clips them to full-gantry
  spans and the pen translation positions their intersection.
- The reticle is pointer-transparent, display-only, and absent when the active
  job/head is not visible. No Sender telemetry, controller command, or safety
  state changed.

## Verification

- Updated the dependency-free fake-GL contract: an active frame performs one
  8-vertex `gl.LINES` draw followed by the existing 17-point sprite draw;
  inactive frames draw neither. All uploaded vertex/color values are finite.
- JavaScript syntax, HMI smoke, desktop smoke, and renderer contract tests pass.
- The packaged HMI asset list already includes `plasma-renderer.js`; no Sender
  code or service is changed.
- HMI OTA `5b324ed6-dirty-20261222184346` installed successfully over rollback
  `83a04a8d-dirty-20261222183855`, archive SHA-256
  `db40d4991829ef915848d9cc92be0c7b823ae0e3067040ade55437db9fcbc4cc`.
  The tailnet-served renderer contains the edge-to-edge horizontal/vertical
  spans and 0.22 cyan alpha. The Sender stayed at build
  `7e1796f4-dirty-20261222172326`, PID `311654`, and the print remained
  `Running` with `Running plotropolis-1908.gcode`.

## Struggles and rejected approaches

- Reusing the radial point-sprite shader for the cross was rejected because it
  cannot produce crisp orthogonal translucent arms.
- Drawing a full-page coordinate grid was rejected because it would add visual
  noise and could be mistaken for bed geometry. The reticle is local to the
  live XY point.
- A DOM/CSS overlay was kept only as the no-WebGL fallback; the primary path
  stays in the same GPU frame as the plasma head.

## Risks and follow-up

- Like the plasma head, the reticle is a predicted display position between
  sampled controller reports, not encoder-exact position feedback.
- The axes span the entire visible viewport and intersect at the predicted pen
  point; their opacity and 0.7-1 CSS-pixel stroke should be checked on the
  phone/kiosk during the supervised visual acceptance pass.
- Browsers that still have the prior page loaded need one refresh to receive
  the no-store full-gantry renderer.

## Files

- `hmi/plasma-renderer.js`: WebGL line program, cross buffers, draw ordering.
- `hmi/live-preview.js`, `hmi/styles.css`, and `hmi/desktop/desktop.css`:
  fallback cross and shared visual style.
- `hmi/tests/plasma-renderer.cjs`, `hmi/tests/test_monitor_proxy.py`, and
  `hmi/README.md`: renderer contract, served assets, and current behavior.
- `docs/project/ENGINEERING_LOG.md`: verification/deployment evidence.
