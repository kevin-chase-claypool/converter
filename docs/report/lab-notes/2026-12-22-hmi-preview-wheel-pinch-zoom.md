# Lab Note: 2026-12-22 - HMI preview wheel and pinch zoom

## Objective

Make the phone/touch and laptop live plasma preview inspectable at high
magnification with mouse-wheel zoom, phone pinch, drag pan, and crisp vector
detail.

## Configuration

- HMI release: `49b8f7f3-dirty-20261222135334`.
- Archive SHA-256:
  `75a0ffe0178d7bc73c07ab078524c95b9953e164924bde4f6298cce78363d2f9`.
- Rollback: `49b8f7f3-dirty-20261222134956`.
- Live job displayed: Completed `plotropolis-1908.gcode`.

## Procedure and evidence

1. Run JavaScript syntax, touch smoke, desktop smoke, and the full HMI Python
   suite.
2. Deploy through the atomic HMI OTA and verify checksums and service health.
3. Open the deployed desktop and touch pages through an authenticated SSH
   forward in Chromium.
4. Exercise wheel input, zoom buttons, and pointer drag against the completed
   job preview.
5. Inspect zoom percentage, SVG camera matrix, page scroll position, caption,
   control layout, and rendered path sharpness.

## Results

- HMI Python suite: **68/68 passed**; JavaScript and both Node smoke suites
  passed.
- Wheel input changed the preview from 100% to 146% while page `scrollY`
  remained `553`.
- Two + button presses reached 182% with camera transform
  `matrix(1.822500 0 0 1.822500 -131.600 -90.475)`.
- Pointer drag moved the zoomed translation from
  `(-131.600, -90.475)` to `(-79.483, -64.416)` without changing scale.
- The 182% paths appeared as sharp thin vector strokes rather than magnified
  coarse blocks.
- Desktop and phone views displayed `−`, percentage/reset, and `+` controls.
  The caption `LIVE PLASMA · pending → completed` did not collide with them.

## Interpretation

The deployed previews now support practical high-magnification inspection and
retain vector sharpness. The wheel gesture is consumed only while over the
loaded preview; scrolling elsewhere still moves the page.

## Decisions and next action

Physically exercise two-finger pinch on the phone during the next live review.
The two-pointer distance/centre handler uses the same bounded camera math
verified in the smoke suite. No Sender renderer change was made; preview
complexity remains subject to the existing G-code sampling cap.
