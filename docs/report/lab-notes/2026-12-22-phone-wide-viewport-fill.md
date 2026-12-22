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

## Results

- 390×844 coarse phone: existing responsive layout, no transform.
- 980×1740 coarse wide phone: 480 logical width at scale `2.041667`, scaled
  logical height `852.245`, which fills the phone width after browser scaling.
- Fine-pointer desktop, 720×1280 kiosk, and landscape cases: no transform.
- Touch/desktop Node smokes and HMI asset/header tests passed.
- HMI OTA archive SHA-256:
  `3d4d7b54b5da48943dcbfc048a7eafede0409010bf6b6783fb0c439fc6fd9a27`.

## Interpretation

The existing breakpoint was not the problem for a normal 360–430 px CSS
viewport; the screenshot behavior points to the handset reporting an unusually
wide layout viewport. The new coarse-wide normalization makes that case fill
the display without changing the physical kiosk.

## Decisions and next action

Reload the HMI on the actual phone and confirm the themed frame reaches both
screen edges. If the handset still reports a narrow viewport, inspect its
browser desktop-site/page-zoom state and collect `innerWidth`, visual viewport
width, and `screen.width`; the current transform intentionally remains inactive
below 601 CSS pixels.
