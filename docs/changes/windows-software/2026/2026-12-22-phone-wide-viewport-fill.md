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
  computed body/shell zoom and transform plus root/body/shell rectangles,
  shell scroll/client widths, app-bar/DRO/transport rectangles, and the
  post-application visual viewport.
- Mirrors the compact ≤600 px phone rule set under the explicit
  `html.phone-fit-active` state. Media queries still see the handset's 980 px
  layout viewport, so without those explicit selectors the zoomed shell was the
  correct size while its desktop-sized header, five-axis DRO, and transport
  controls overflowed and were clipped.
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
- Compact fitted-layout HMI OTA `a935f0b1-dirty-20261222151452` is live with
  rollback `60255a32-dirty-20261222151315`; archive SHA-256
  `43d797ee71435ecd7c649d0c6eddafa928a833b98de6009eea9610f5ee754d2f`.
- Diagnostic trigger accepts parameters before or after the hash route, so both
  `/?hmiDiag=1#/run` and `/#/run?hmiDiag=1` display the measurement overlay.
- Fixed full-URL matching so a trailing `#/run` after `hmiDiag=1` is accepted;
  Chromium reproduction confirmed the overlay renders the requested values.
- Server/unit tests confirm same-origin reports return 204, cross-origin reports
  return 403, and canonical viewport rows are logged.
- Desktop IAB review at 1280×720 kept `phone-fit-active=false`, preserving the
  720 px centered touch layout on non-qualifying viewports.
- The refreshed handset logged layout `980×1783`, screen `412×919`, and plan
  `scaled` at `480×873.333` logical pixels with zoom `2.04127`. After layout,
  the body/shell were `979.81×1782.71`, the app bar `960×118.39`, DRO
  `960×138.80`, and transport `960×297.11`; shell scroll/client width was
  `470/470`, so no row exceeded the shell.
- The operator's 09:20 handset screenshot confirmed all five DRO axes, both
  preview zoom controls, and the complete Start/Pause/Stop transport row were
  visible across the display.
- Two full 69-test HMI runs each hit one transient Windows
  `ConnectionAbortedError [WinError 10053]` in a different unrelated runtime
  proxy request. Both failed tests and the fitted-layout contract test passed
  immediately in isolation; Node syntax/smoke checks also passed. The abort is
  recorded as an environment/socket-test flake rather than a fitted-layout
  failure.

## Struggles and rejected approaches

- Removing `max-width:720px` globally would fill a desktop-site phone viewport
  but leave its text and controls physically tiny.
- Applying the transform to every coarse pointer was rejected because it would
  alter the dedicated 720×1280 kiosk and could break landscape orientation.
- Changing only the viewport meta tag cannot override Chrome desktop-site mode.

## Risks and follow-up

- CSS `zoom` remains required for this Android browser because it lays out a
  coarse-pointer handset at 980 px and applies a 0.4199 visual scale. Future
  layout changes must include the explicit `html.phone-fit-active` compact rules
  and preserve the post-layout geometry check.

## Files

- `hmi/viewport-fit.js`: coarse wide-phone detection and scaling plan.
- `hmi/styles.css`: transformed phone-fit root, dimensions, overlays, and
  transport sizing.
- `hmi/index.html`, `hmi/server.py`, HMI deploy scripts: bundle and serve the
  module.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`: viewport plan and
  asset and fitted compact-layout contracts.
- `hmi/README.md`, `hmi/deploy/OTA.md`: current deployment documentation.
- `docs/report/lab-notes/2026-12-22-phone-wide-viewport-fill.md`: deployment
  and verification evidence.
- `docs/project/ENGINEERING_LOG.md`, `docs/project/ROADMAP.md`: completed
  phone-fit evidence and current release.
