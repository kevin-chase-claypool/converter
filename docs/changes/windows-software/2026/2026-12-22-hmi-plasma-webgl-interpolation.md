---
id: WSW-20261222-011
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/plasma-renderer.js
  - hmi/live-preview.js
  - hmi/index.html
  - hmi/desktop/index.html
  - hmi/styles.css
  - hmi/desktop/desktop.css
  - hmi/server.py
  - hmi/tools/deploy-rpi4-hmi.ps1
  - hmi/deploy/install-hmi-release.sh
  - hmi/tests/smoke.cjs
  - hmi/tests/plasma-renderer.cjs
tags:
  - hmi
  - plasma
  - webgl
  - interpolation
  - animation
  - live-preview
  - desktop
  - smooth-motion
related:
  - WSW-20261221-022
  - WSW-20261222-009
---

# Render the HMI plasma head with interpolated WebGL motion

## Summary

The touch HMI and desktop browser console now use one renderer-neutral motion
clock with a WebGL plasma overlay. Between Sender telemetry samples, the
display refreshes at browser frame cadence: bed rotation and head position are
predicted with bounded velocity and eased toward each new sample. The SVG
artwork stays sharp; WebGL draws the additive glow, white core, and procedural
sparks. Browsers without WebGL retain the SVG/CSS fallback.

## Reason

The previous live plasma view updated SVG transforms only when a new monitor
snapshot arrived, roughly every 500 ms, and restarted a 520 ms CSS transition
on every update. That produced visible stepping and pulses that were worse
during slow or irregular controller telemetry.

## Implementation

- `plasma-renderer.js` creates a transparent WebGL canvas over the existing
  vector preview. It renders 17 additive point sprites: broad glow, inner
  glow, white core, and 14 deterministic sparks. Shader compilation and
  context failure return `null`, preserving the old SVG head path.
- `live-preview.js` adds scalar followers for mapped X, mapped Y, and unwrapped
  bed degrees. Each observation estimates velocity from the prior target;
  animation predicts at most 0.55-0.65 seconds, clamps velocity, and applies
  an 85 ms exponential correction. Stale or inactive jobs decay to rest.
- One `requestAnimationFrame` clock advances all three followers and applies
  the bed transform and head render in the same frame. CSS transitions remain
  disabled on the animated properties. The WebGL transform uses the same zoom
  and pan camera as the SVG.
- The existing vector artwork, progress-band reveal, zoom/pan/pinch controls,
  captions, and renderer-independent telemetry semantics remain. The new
  canvas is pointer-transparent and contains no controller authority.
- Touch HMI, kiosk, and desktop browser console load the shared renderer.
  Converter V2's native planned-motion preview remains its separate WPF/
  OpenGL renderer; device HMI views inherit the browser renderer.

## Verification

- `node --check` passed for the new renderer and updated preview module.
- Dependency-free renderer contract test validates WebGL initialization,
  buffer layout, 17 finite point sprites, viewport transform, active draw, and
  inactive clear behavior against a fake GL context.
- HMI and desktop smoke suites passed, including follower advancement between
  telemetry samples and bounded predicted position.
- `test_monitor_proxy` ran 36 tests: 34 passed immediately; two pre-existing
  negative-request cases hit the known Windows socket-reset flake. Both
  focused reruns passed. The new served-asset check confirmed both HTML
  surfaces load `plasma-renderer.js` and the proxy serves it.
- A local headless Chrome render loaded the updated HMI successfully.
- The Windows Converter Release was rebuilt and relaunched with zero warnings
  or errors while the Pi job remained `Running`.
- HMI-only OTA `83a04a8d-dirty-20261222183855` installed successfully with
  archive SHA-256
  `9d197f0cfb243d4de150290307fc653ef8efc1e5e8f95ed6a763563ada8d9894`;
  rollback is `196706ea-dirty-20261222174048`. Tailnet requests returned 200
  and `Cache-Control: no-store` for `/`, `/desktop/`, and
  `/plasma-renderer.js`; both entry points reference the renderer and the
  served preview module contains the frame clock and WebGL selection.
- Throughout deployment the Sender remained the same process/build
  (`7e1796f4-dirty-20261222172326`, PID `311654`, started 11:49:55). The print
  remained `Running`, started 12:24:53, with active operation
  `Running plotropolis-1908.gcode`.

## Struggles and rejected approaches

- A larger CSS transition was rejected because resetting it for each sparse
  telemetry sample creates the observed stepping.
- Replacing the exact SVG artwork with a raster texture was rejected because
  it would soften fine strokes and complicate the existing zoom path.
- Enabling Sender runtime controls or restarting services during the active
  print was rejected. This change is frontend-only and was not deployed while
  the job was running.
- A single renderer for every application surface was rejected. Motion
  interpolation may share concepts, but WPF/OpenGL, touch Chromium, desktop
  browser, and no-WebGL fallback have different APIs and capability limits.

## Risks and follow-up

- This is display prediction, not measured bed position. Network loss or
  controller staleness can make the visual lag or settle; it never commands
  motion and must not be used as position feedback.
- The live Sender exposes sampled controller position rather than encoder
  timestamps. Velocity prediction can slightly overshoot at abrupt reversals;
  the bounded horizon and 85 ms correction limit that effect. A later telemetry
  change can carry controller sample time/subtick data for tighter phase.
- The HMI deployed without restarting the Sender, but a phone or browser that
  already has the old page open must refresh once to load the no-store assets.
  Live phone/kiosk frame pacing and GPU load have not yet been measured; those
  observations belong to the running-print visual acceptance check.

## Files

- `hmi/plasma-renderer.js`: WebGL point-sprite renderer and fallback contract.
- `hmi/live-preview.js`: followers, frame clock, renderer selection, and
  synchronized bed/head transforms.
- `hmi/index.html`, `hmi/desktop/index.html`, `hmi/server.py`,
  `hmi/styles.css`, and `hmi/desktop/desktop.css`: load, allowlist, and overlay
  styling for both browser surfaces.
- `hmi/tools/deploy-rpi4-hmi.ps1` and `hmi/deploy/install-hmi-release.sh`:
  package and verify the new renderer asset in HMI-only OTA releases.
- `hmi/tests/smoke.cjs`, `hmi/tests/plasma-renderer.cjs`, and
  `hmi/tests/test_monitor_proxy.py`: syntax, interpolation, WebGL contract, and
  served-asset coverage.
- `hmi/README.md` and `docs/project/ENGINEERING_LOG.md`: current behavior and
  evidence.
