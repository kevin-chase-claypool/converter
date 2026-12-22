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
- Reads actual layout, visual viewport, outer window, screen, and DPR values.
  The measured handset reports layout `980×1783`, outer/screen `412×919`,
  visual `979.81×1782.71` at scale `0.4199`, and DPR `2.625`.
- Applies the normalized 480 px logical layout with CSS `zoom` at
  `scale = min(width / 480, height / 600)`. For the measured handset this is
  about `2.041`, expanding the body to Chrome's 980 px layout viewport while
  Chrome's existing visual scale maps it to the 412 px display.
- Coarse-pointer clients now also POST the same bounded numeric report to
  same-origin `/api/client-diagnostics`; the Pi logs one canonical
  `HMI_CLIENT_VIEWPORT` line. This allows measured diagnosis from an ordinary
  page refresh without relying on the phone following a query URL.
- A second post-layout report is sent 250 ms after applying zoom and records
  computed body/shell zoom and transform plus root/body/shell rectangles and
  the post-application visual viewport.
- Sets explicit zoomed body dimensions and shell width/height through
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
  - measured handset layout 980×1783 / visual 979.81×1782.71: 480 px logical
    width at scale about `2.041`, with CSS `zoom` rather than a body transform;
  - fine-pointer 980×1740: excluded;
  - 720×1280 kiosk: excluded;
  - 1280×720 and 800×360 landscape: excluded.
- HMI server contract covers serving and loading `viewport-fit.js` only on the
  touch interface, the zoomed-shell CSS selector, same-origin diagnostic POST,
  and cross-origin rejection.
- Post-layout diagnostic HMI OTA `60255a32-dirty-20261222151315` is live with
  rollback `984a8b75-dirty-20261222151112`.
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
