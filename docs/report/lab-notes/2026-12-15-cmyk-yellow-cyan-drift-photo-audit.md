# Lab Note: 2026-12-15 - CMYK yellow/cyan drift photo audit

## Objective

Determine whether the Golden Sunset cyan/yellow print failure comes from the
saved fixed-angle G-code or from physical pass-to-pass displacement, and
measure the residual before asking for another full yellow pass.

## Evidence

- User photo:
  [`photo.png`](assets/2026-12-15-cmyk-yellow-cyan-drift/photo.png),
  `505 x 813 px`, SHA-256
  `B82155B2E760808B5A9D621E40016F0B1D75C73A6840FE4C0EBE88C36EF15A83`.
- Saved programs:
  `samples/gcode/fam4/Golden Sunset Winter Family Selfie-cmyk-cyan.gcode`
  and `...-yellow.gcode`, with SHA-256 and byte counts matching
  `Golden Sunset Winter Family Selfie-cmyk-set.json`.
- Compensation profile `745e3d264cc5` and fixed tilts
  C45/M67.5/Y22.5/K0.

## Software recovery

Inverse-transforming every draw point with its declared theta ratio, fixed bed
angle, row angle, and row-locked compensation recovered:

| Check | Cyan | Yellow |
|---|---:|---:|
| Initial bed tilt | 45.000 deg | 22.500 deg |
| Declared/recovered paper row angle | 45 / 44.997 deg | 67.5 / 67.523 deg |
| Recovered artwork bounds mm | (-50.176,-50.164) to (302.174,302.076) | (-50.154,-50.163) to (302.183,302.183) |
| Recovered centre mm | (125.999,125.956) | (126.015,126.010) |
| Maximum radius mm | 176.183 | 176.183 |
| Corner crosses mm | (3,249), (249,249), (3,3), (249,3) | Same within 0.00003 |

Each file has only the common `A0` origin and one initial tilt carrying an A
word. Every later move is X/Y-only. The saved G-code does not share a rotating
A and does not command a channel translation.

The saved programs have a **3.0 mm final Wave pitch** (117-118 rows and
autocorrelation peaks at 3, 6, 9 mm), not the currently loaded 4 mm / 152%
preset. They are therefore stale relative to the latest preset but still valid
inputs for diagnosing the printed photo.

## Photo-to-G-code registration

The G-code marks were rasterized at their recovered paper coordinates and
matched to color-separated photo masks.

- Yellow matches the saved yellow program at a page-to-photo rotation of about
  `+44 deg` and photo scale `4.83 px/mm` at `0.48` image downscale
  (`10.06 px/mm` original): normalized correlation `0.781`, mask IoU `0.695`
  with the nominal `0.95 mm` pen (`0.762` with a `1.15 mm` ink-spread model).
- Cyan tested with the same rotation, scale, and registration alignment gives
  correlation `0.424` and IoU `0.292`.
- Cyan's sharp best fit keeps the same rotation and X but moves `24` small
  pixels (`50` original pixels, `4.97 mm`) vertically in the rotated photo
  frame: correlation `0.753`, IoU `0.556` (`0.61` with `1.20 mm` ink spread).
- Inverting that camera rotation gives a paper-space physical displacement of
  about `(-3.45,-3.58) mm` for cyan relative to yellow. Rotating through
  cyan's parked `45 deg` bed angle gives approximately
  **machine `(0.09,-4.97) mm`**, i.e. a dominant `5 mm` machine-Y error.

This is consistent with the user's report that cyan appears shifted relative
to the first-printed yellow pass. It is too large to come from the corrected
row-lock projection, whose corrected production row-common vector has a
maximum magnitude of `0.695 mm` for cyan.

## Interpretation

- The rigid fixed-angle transforms, shared origin, page frame, theta ratio,
  and selected-A contract are intact.
- Row-lock had a real screen-basis reconstruction and handedness defect and was
  corrected separately; it accounts for sub-millimeter directional error, not
  the dominant `5 mm` shift.
- The A0 measurement importer also required correction before calibration
  could work at fixed parked angles.
- The dominant remaining `~5 mm` machine-Y displacement is a physical
  pen-tip/seat difference between the yellow and cyan pens in the printed
  setup.
- Yellow is the first pass and P100 reference in the production order
  **Yellow -> Cyan -> Magenta -> Black**.

## Decisions and next action

1. Do not run another full portrait to measure pen alignment and do not change
   P100 again.
2. Run the small five-cross `samples/gcode/cmyk-pen-alignment.gcode` once with
   yellow, cyan, magenta, and black on one sheet after one `G65 P113`, without
   re-registering between pens.
3. Record each non-yellow pen's machine-frame cross displacement relative to
   yellow and import a yellow-reference `*.cmyk-alignment.json`. The corrected
   converter rotates each correction through that ink's parked bed angle.
4. Regenerate the portrait from the corrected build and verify the manifest
   offsets before printing. This should replace the old 3 mm set and its
   pre-fix fingerprints.

No further full-image yellow pass is justified until the coupon-derived offsets
are applied.

## Related records

- `WSW-20261215-015`
- ADR-100
