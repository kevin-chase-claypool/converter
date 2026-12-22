# Lab Note: 2026-12-22 - Persistent HMI status and compact splash logo

## Objective

Verify that every touch HMI page has a fixed basic status that opens Run, and
that the phone startup/inactivity-timeout splash no longer displays an
oversized XYθ logo.

## Procedure and verification

1. Replace the static header machine badge with a semantic status button fed by
   offline/connecting, alarm, active-job/progress, busy, and ready/idle state.
2. Update the button in place when only job progress changes so live progress
   does not rebuild the page or change scroll position.
3. Add base, Turnstone, compact-phone, and fitted-phone styles without adding a
   row to the fixed transport deck.
4. Reduce the phone splash core to 34% of the stage with a
   `clamp(44px, 8.5vw, 58px)` font cap.
5. Run JavaScript syntax/smoke checks and the HMI server CSS contract test.
6. Render the fitted-phone layout in Chromium at the measured 980 px browser
   layout width with the 480 logical-pixel phone-fit zoom, then render the
   timeout splash and measure the status button, title, stage, and logo core.
7. Deploy the checksummed HMI OTA while the controller was Idle with no active
   job, then verify the active service and live Tailscale-served assets.

## Results

- `node --check hmi/app.js`: passed.
- `node hmi/tests/smoke.cjs`: passed, including `IDLE · READY`,
  `RUNNING · 42%`, busy fallback, and status-to-Run navigation.
- Focused HMI proxy/asset contract test: passed with the new status-link and
  compact splash selectors.
- Fitted phone headless render:
  - shell `979.81×1782.71` layout pixels, client/scroll width `470/470`;
  - fixed app bar width `960` layout pixels with no horizontal overflow;
  - status link `314.34` layout pixels = `154` logical pixels;
  - page title `498.52` layout pixels = `244` logical pixels;
  - rendered demo status label `READY`; accessible label
    `Current status: Ready in simulation. Open Run details.`
- Timeout splash render:
  - rune stage `675.18×675.18` layout pixels = `330.8` logical pixels square;
  - XYθ core `229.56×229.56` layout pixels = `112.4` logical pixels square;
  - core width measured exactly 34% of the rune stage.
- Live deployment:
  - active release `6e4134e1-dirty-20261222153018`;
  - rollback `a935f0b1-dirty-20261222151452`;
  - archive SHA-256
    `eefd3c10748bfc198e0af8e49dd1d41c73f0575b8af4c069bc53105c8778a7ed`;
  - `xytheta-hmi-web.service` active and `/home/rpi/xytheta-hmi` resolved to
    the new release;
  - Tailscale-served `app.js` contained the status-link implementation and
    `styles.css` contained the fitted splash-logo rule.
- Live Tailscale Chromium check on the deployed page:
  - status label `IDLE · READY`;
  - accessible label `Current status: IDLE · READY. Latest job:
    plotropolis-1908.gcode. Open Run details.`;
  - status width `153.99` logical pixels;
  - shell scroll/client width `470/470`;
  - clicking the status control changed `#/home` to `#/run` and displayed the
    Run title.

## Interpretation

The persistent header status uses existing fixed chrome, so it remains visible
on every page without reducing the already confined scrolling content area.
The status link is wide enough to remain obvious and clickable while leaving
the Run title readable at the handset's fitted scale. The smaller splash core
keeps XYθ as the visual anchor while returning emphasis to the rune ring and
timeout messaging.

## Decision

Keep the status control in the fixed header rather than the transport deck.
Any future status content must remain short enough for the 132 logical-pixel
phone minimum width; full detail belongs in the accessible label and linked
Run view.
