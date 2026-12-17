# Lab Note: 2026-12-16 - Original fam5 yellow/cyan photo audit

## Objective

Use the original `1323 x 1757 px` Pixel 10 Pro image—not a screenshot—to
measure the actual cyan-versus-yellow placement in the printed `fam5`
portrait relative to the saved G-code.

## Evidence

- Original image:
  [`photo.jpg`](assets/2026-12-16-fam5-original-photo-audit/photo.jpg),
  `1323 x 1757 px`, SHA-256
  `2D5BB85C9C1E980ECA5C00FC75A5F26820B51646B0546DB6674FDEEAFED064B5`.
- Programs:
  `samples/gcode/fam5/Golden Sunset Winter Family Selfie-cmyk-yellow.gcode`
  and `...-cyan.gcode`, matching the fam5 set manifest.
- Printing settings at photo time: UI X `$110/y` limits had been reduced to
  `5600 mm/min`; accelerations to X `420 mm/s^2`, Y `350 mm/s^2`.
  Photo EXIF time `2026-12-16 19:15:18` was after the motion-limit reduction.

## Method

1. Recover all yellow and cyan draw points from the saved programs, including
   their declared fixed tilts and production row-locked compensation, into one
   common paper frame at `4 px/mm`.
2. Build observed ink-presence masks from the original image:
   yellow/overlap from blue absorption and cyan/overlap from red absorption
   while excluding blue tape.
3. Apply the same Gaussian smoothing to predicted and observed masks at
   multiple smoothing scales (`2-12` low-resolution pixels, roughly
   `2.4-14 mm`) so individual 3 mm wave phases cannot drive the fit.
4. Search paper-to-photo similarity and translation with normalized
   cross-correlation. Yellow fixes the registration frame; cyan is then fitted
   with the same transform.

## Results

Yellow matches the saved fam5 yellow program strongly (correlation
`0.977-0.992` through the smoothing range). Cyan also matches its saved
program strongly (`0.845-0.951`), but at a displaced location.

Observed cyan displacement from the yellow-registered paper frame is stable
across all smoothing scales:

| Smoothing low-res sigma | Paper X shift mm | Paper Y shift mm |
|---:|---:|---:|
| 2 | -5.37 | -3.48 |
| 3 | -5.52 | -3.63 |
| 4 | -5.47 | -3.79 |
| 5 | -5.37 | -3.91 |
| 6 | -5.30 | -3.99 |
| 8 | -5.24 | -3.94 |
| 10 | -5.25 | -3.74 |
| 12 | -5.22 | -3.52 |

The threshold-mask envelope initially gave about `(-5.3,-3.7) mm`
(`6.4 mm` magnitude). An independent continuous optical-density recheck was
then run without hard binary color masks: `log(G/B)` for yellow absorption
and `log(G/R)` for cyan/overprint absorption, registered to the same saved
G-code after `6, 8, 10, 12` low-resolution-pixel smoothing.

| Continuous-density sigma | Paper X shift mm | Paper Y shift mm | Magnitude mm |
|---:|---:|---:|---:|
| 6 | -2.40 | -3.22 | 4.02 |
| 8 | -1.74 | -3.12 | 3.57 |
| 10 | -1.33 | -2.96 | 3.24 |
| 12 | -0.81 | -2.54 | 2.67 |

The hard-mask result over-weighted cyan strokes that remained visibly pure
cyan instead of yellow-overprinted green. The continuous-density result is
the better estimate and agrees with the operator's repeated physical
observation of roughly **3-4 mm**. Best summary: cyan is displaced by a few
millimetres—approximately **1.5-2.5 mm west and 2.5-3.2 mm south** in the
central estimates—not merely under 0.3 mm and not the earlier single `6.4 mm`
threshold figure.

The original image is coarse (`~3.36 px/mm`; the 0.95 mm pen is about 3 px),
so these values are not sub-millimetre metrology. The multi-scale persistence
of a several-millimetre west/south vector is nevertheless clear at the
photo's intended coarse scale.

## Interpretation

The cyan-versus-yellow gap in this print is a real positional displacement,
not merely the expected appearance of two different Wave screen angles. The
short identity-compensated rings, same-pen park test, and colored-pen coupon
did not reproduce this production-print failure; their sub-millimetre results
cannot be used to claim the actual fam5 artwork is aligned.

The photo timestamp followed the X/Y velocity/acceleration reduction by
hours, although the operator should confirm whether the print was started
after the save or was already in progress from an earlier start. A recurring
same-direction offset makes a purely random tooth-skip event less likely;
the full compensated production G-code path, cumulative motion/toolhead
effects during the long cyan load, pen seating/seating slip, or paper/bed
movement must be investigated directly.

## Decision

Retract previous statements that the `fam5` artwork itself had been shown
aligned. Treat the full printed production path as still failing. No further
full yellow pass is justified until a production-equivalent diagnostic
reproduces and isolates this displacement.

Related records:
`docs/report/lab-notes/2026-12-16-cmyk-color-pen-park-check.md`,
`docs/report/lab-notes/2026-12-16-cmyk-inter-file-park-geometry-check.md`.
