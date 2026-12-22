# Lab Note: 2026-12-22 - Phone wide-viewport fill correction

## Objective

Determine why the root HMI occupied only roughly four-fifths of a phone
screenshot despite a `width=device-width` meta tag and a ≤600 px responsive
breakpoint, then prevent the wide-layout gutter.

## Evidence

- Phone screenshot ratio showed the themed 720 px shell occupying about 79% of
  the screen width, consistent with a roughly 900–980 CSS-pixel layout
  viewport selecting the centered `max-width:720px` shell rather than the
  phone breakpoint.
- The deployed HTML contains
  `<meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover">`.
- Base CSS already sets `.app-shell { width:100%; max-width:720px; margin:auto }`
  and switches to compact phone spacing at max-width 600.

## Procedure and verification

1. Add `viewport-fit.js` for coarse-pointer portrait viewports wider than
   600 CSS pixels.
2. Normalize to a 480 px logical width using a bounded scale that preserves at
   least 600 logical vertical pixels.
3. Expand the body layout with CSS `zoom` and size the shell,
   splash, and scrim against the normalized dimensions.
4. Exclude the exact 720×1280 kiosk and all landscape viewports.
5. Run Node smoke tests for 390×844, 980×1740, 720×1280, 1280×720, and 800×360
   plans.
6. Deploy HMI release `c762ff63-dirty-20261222142303` and verify non-qualifying
   desktop review remains unchanged.
7. Handset review showed the fitted content readable but clipped on the right.
   Add a visible-viewport mode: when layout 606×1080 has visible 480×900,
   set width/height to the visible dimensions and scale 1.
8. Update the smoke suite to exercise the `viewport-fit.js` apply path and CSS
   custom properties, then redeploy.
9. A second handset image remained right-clipped, showing that the browser's
   reported visible width could still exceed the handset's CSS width. Add a
   device-authoritative branch using `screen.width/height`; when the physical
   short edge is ≤600 and differs from the browser viewport, fit that exact
   width at scale 1.
10. A third handset image rendered only about one-third width at top-left,
    proving `screen.width` also reflects the browser's page zoom rather than a
    stable physical target. Disable automatic fit by default, retain candidates
    behind `?hmiFit=1`, and add `?hmiDiag=1` to display actual runtime values.
11. Chromium confirmed the diagnostic overlay works when the URL reaches the
    current module. Add automatic same-origin reporting for coarse-pointer
    clients so a normal handset refresh writes `HMI_CLIENT_VIEWPORT` to the Pi
    journal without requiring a special link.
12. The ordinary handset refresh logged the measured report:
    `inner/client 980×1783`, `outer/screen 412×919`,
    `available 412×806`, `visual 979.81×1782.71` at scale `0.4199`,
    DPR `2.625`, coarse pointer, hover none, 5 touch points. Apply the original
    480-logical-width scale to the layout viewport using CSS `zoom` rather than
    a body transform.
13. The first zoom render still clipped on the right. Add a 250 ms post-layout
    report containing computed zoom/transform and root/body/shell rectangles
    plus visual viewport after application to identify the post-zoom geometry.
14. The post-layout report showed the fitted shell itself was exactly
    `979.81×1782.71`, but the desktop header, DRO, and transport internals were
    still overflowing. Media queries continued to see the 980 px layout
    viewport rather than matching `max-width:600px`. Mirror the complete
    compact phone rule set under `html.phone-fit-active` and add app-bar, DRO,
    transport, and shell-scroll geometry to the diagnostic.
15. Deploy compact fitted-layout release
    `a935f0b1-dirty-20261222151452` with rollback
    `60255a32-dirty-20261222151315`, archive SHA-256
    `43d797ee71435ecd7c649d0c6eddafa928a833b98de6009eea9610f5ee754d2f`.

## Results

- 390×844 coarse phone: existing responsive layout, no transform.
- 980×1740 coarse wide phone: 480 logical width at scale `2.041667`, scaled
  logical height `852.245`, which fills the phone width after browser scaling.
- Fine-pointer desktop, 720×1280 kiosk, and landscape cases: no transform.
- Chromium reproduction of `/?hmiDiag=1#/run` displayed the diagnostic overlay
  and reported plan=null, inner 1280×720, visual 1280×720 at scale 1, DPR 1,
  fine pointer, and touch-point enumeration; this verifies the route/query
  trigger itself.
- Measured handset report: plan `scaled`, width 480, scale about `2.041`,
  height about `873`; body CSS `zoom` expands to the 980 px layout viewport,
  which Chrome visually maps to the 412 px screen.
- Touch/desktop Node smokes and HMI asset/header tests passed.
- Final handset report: layout/client `980×1783`, screen `412×919`, visual
  scale `0.4199067`, DPR `2.625`; plan `scaled`, logical `480×873.333`, CSS
  zoom `2.04127`; body/shell `979.81×1782.71`; app bar `960×118.39`, DRO
  `960×138.80`, transport `960×297.11`; shell scroll/client width `470/470`.
  Every fitted row therefore remained inside the shell.
- The 09:20 handset screenshot showed the full Turnstone frame across the
  display, all five DRO axes (X, Y, A, Z, B), the complete preview zoom row,
  and all three transport actions through the full Stop button.
- Compact fitted-layout HMI OTA release:
  `a935f0b1-dirty-20261222151452`.
- Full HMI runner: 69 tests attempted twice; each run aborted one unrelated
  runtime-proxy HTTP connection with Windows `WinError 10053` (a different test
  each time). Both affected tests and the fitted-layout asset contract passed
  immediately when rerun in isolation. Node syntax and smoke checks passed.

## Interpretation

The handset uses a 980 px desktop layout viewport with browser visual scale
0.4199 to fit a 412 px screen. Transform-based fitting changed the painted box
without participating correctly in layout. CSS `zoom` at 980/480 expands the
normalized 480 px phone layout to the full layout viewport, after which the
browser's existing visual scale maps it exactly to the handset. Because media
queries still evaluate against the 980 px layout width, the compact phone
styles must be selected explicitly from the applied fit class.

## Decision

Keep the explicit `html.phone-fit-active` compact rules and the post-layout
geometry report. The handset is confirmed full-width and unclipped; any future
compact-layout change must keep the app bar, DRO, and transport no wider than
the fitted shell.
