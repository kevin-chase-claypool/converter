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
3. Transform the body to fill the reported viewport and size the shell,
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

## Results

- 390×844 coarse phone: existing responsive layout, no transform.
- 980×1740 coarse wide phone: 480 logical width at scale `2.041667`, scaled
  logical height `852.245`, which fills the phone width after browser scaling.
- Fine-pointer desktop, 720×1280 kiosk, and landscape cases: no transform.
- Chromium reproduction of `/?hmiDiag=1#/run` displayed the diagnostic overlay
  and reported plan=null, inner 1280×720, visual 1280×720 at scale 1, DPR 1,
  fine pointer, and touch-point enumeration; this verifies the route/query
  trigger itself.
- Layout 606×1080 / visible 480×900: visible-fit mode at scale 1, width 480,
  height 900; apply path sets those CSS variables and mode attribute.
- Layout 606×1080 / visible 480×900 on screen 360×800: device mode, width 360,
  height 800, scale 1.
- Touch/desktop Node smokes and HMI asset/header tests passed.
- Diagnostic/fallback HMI OTA release:
  `165e5337-dirty-20261222150846`.
- Corrected archive SHA-256:
  `7730047535bdfc42517764a908b1511ac1c83f8ba2d2ec4e5c583d59f759d5d9`.

## Interpretation

Three guessed bounds proved unreliable under the handset's page zoom:
layout width over-magnified, visual width still clipped, and `screen.width`
under-sized to one-third. The safe default is therefore the normal responsive
layout until `?hmiDiag=1` supplies the actual runtime dimensions.

## Decisions and next action

Open `https://rpi4-hmi.tail9c7564.ts.net/?hmiDiag=1#/run` on the phone and send
the diagnostic screenshot. It prints inner/outer/screen/available dimensions,
visual viewport and scale, DPR, client size, pointer media, and touch count.

Alternatively, a normal refresh now posts the same fields to the Pi service log;
the operator only needs to refresh the ordinary HMI URL and report that it was
reloaded.
