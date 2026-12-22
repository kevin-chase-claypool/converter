---
id: WSW-20261222-004
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/viewport-fit.js
  - hmi/styles.css
  - hmi/index.html
  - hmi/server.py
tags:
  - hmi
  - phone
  - mobile
  - viewport
  - responsive
  - android
related:
  - WSW-20261221-021
  - WSW-20261222-001
---

# Fill the phone width when the browser reports a wide viewport

## Summary

The touch HMI now detects coarse-pointer portrait devices whose browser reports
a wide layout viewport and normalizes them to a 480 CSS-pixel layout scaled to
the full physical phone width. Ordinary narrow phones use the existing phone
breakpoint, while the physical 720×1280 kiosk and landscape layouts are
excluded.

## Reason

The phone screenshot showed the 720 px HMI occupying only about four-fifths of
the display with substantial black side gutters. A normal `width=device-width`
phone with a 360–430 px CSS viewport would already force `.app-shell` to 100%
because it is below the 720 px cap. The observed ratio matches a wide layout
viewport (about 900–980 CSS pixels, such as Chrome desktop-site mode or a
browser accessibility override) selecting the capped 720 px centered shell.

## Implementation

- Added `viewport-fit.js`, loaded before the touch app, which recognizes
  `(pointer: coarse)` portrait viewports from 601–1200 CSS pixels.
- Normalizes that layout to 480 CSS pixels wide and computes
  `scale = min(width / 480, height / 600)` so text and controls become readable
  rather than merely stretching the wide desktop layout.
- Uses `visualViewport.width/height` as the visible bounds. When browser page
  zoom makes the visible width narrower than the layout viewport (for example
  layout 606 / visible 480), the app fits the visible width at scale 1 rather
  than magnifying past the right edge.
- Uses the physical CSS short edge from `screen.width/height` as the final
  authority when the browser still reports a wider viewport than the handset
  (for example layout/visible 480+ with a 360 px device), fitting that actual
  device width at scale 1.
- The physical-screen branch shrank one real handset to about one-third width,
  proving that browser's `screen.width` is also affected by page zoom. Automatic
  application is disabled by default pending calibration; candidates require
  `?hmiFit=1`, and `?hmiDiag=1` renders the complete viewport dimensions.
- Coarse-pointer clients now also POST the same bounded numeric report to
  same-origin `/api/client-diagnostics`; the Pi logs one canonical
  `HMI_CLIENT_VIEWPORT` line. This allows measured diagnosis from an ordinary
  page refresh without relying on the phone following a query URL.
- Sets explicit transformed body dimensions and shell width/height through
  `--phone-fit-scale`, `--phone-fit-width`, and `--phone-fit-height`.
- Recomputes on resize/orientation change and removes the fit outside the
  qualifying range.
- Exempts the physical 720×1280 touch kiosk and landscape viewports.
- Bundles and serves the new module through the normal HMI OTA checksum and
  no-store asset path.

## Verification

- Node syntax and touch/desktop smoke suites passed.
- Pure viewport tests cover:
  - normal 390×844 phone: no normalization;
  - coarse 980×1740 wide phone: 480 px logical width, scale `980/480`,
    matching scaled height;
  - layout 606×1080 with visible 480×900: visible-fit mode, scale 1,
    480×900 logical dimensions, avoiding right-edge clipping;
  - the same viewport with physical screen 360×800: device mode, scale 1,
    360×800 logical dimensions;
  - fine-pointer 980×1740: excluded;
  - 720×1280 kiosk: excluded;
  - 1280×720 and 800×360 landscape: excluded.
- HMI server contract covers serving and loading `viewport-fit.js` only on the
  touch interface and the transformed-shell CSS selector.
- Diagnostic/fallback HMI OTA `165e5337-dirty-20261222150846` is live with
  rollback `f8099c4c-dirty-20261222150610`. Default normal pages no longer
  auto-apply a transform.
- Diagnostic trigger accepts parameters before or after the hash route, so both
  `/?hmiDiag=1#/run` and `/#/run?hmiDiag=1` display the measurement overlay.
- Fixed full-URL matching so a trailing `#/run` after `hmiDiag=1` is accepted;
  Chromium reproduction confirmed the overlay renders the requested values.
- Server/unit tests confirm same-origin reports return 204, cross-origin reports
  return 403, and canonical viewport rows are logged.
- Desktop IAB review at 1280×720 kept `phone-fit-active=false`, preserving the
  720 px centered touch layout on non-qualifying viewports.

## Struggles and rejected approaches

- Removing `max-width:720px` globally would fill a desktop-site phone viewport
  but leave its text and controls physically tiny.
- Applying the transform to every coarse pointer was rejected because it would
  alter the dedicated 720×1280 kiosk and could break landscape orientation.
- Changing only the viewport meta tag cannot override Chrome desktop-site mode.

## Risks and follow-up

- The first live handset attempt produced the fitted/readable layout but clipped
  the right edge because the calculation used the wider layout viewport.
  The visual-viewport branch now removes that magnification. The operator
  should reload and confirm the corrected branch on the handset.

## Files

- `hmi/viewport-fit.js`: coarse wide-phone detection and scaling plan.
- `hmi/styles.css`: transformed phone-fit root, dimensions, overlays, and
  transport sizing.
- `hmi/index.html`, `hmi/server.py`, HMI deploy scripts: bundle and serve the
  module.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`: viewport plan and
  asset contracts.
- `hmi/README.md`, `hmi/deploy/OTA.md`: current deployment documentation.
- `docs/report/lab-notes/2026-12-22-phone-wide-viewport-fill.md`: deployment
  and verification evidence.
