# Lab Note: 2026-12-16 - Original fam5 yellow/cyan photo audit

> **Confirmed 2026-12-17:** changing only `$1=25 -> 255` made cyan draw
> directly over yellow, confirming unpowered loaded-idle creep. See
> [`2026-12-17-stepper-idle-shutdown-fix.md`](2026-12-17-stepper-idle-shutdown-fix.md).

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

### Deep two-ink optical-density result

A subsequent discovery-swarm reconstruction fitted photographed paper
illumination per RGB channel, linearized camera RGB, computed optical density
against paper, and unmixed yellow/cyan using measured absorption directions
before registering to saved G-code. It gives:

- paper-frame displacement **`(-3.37, -3.73) mm`**, magnitude **`5.03 mm`**;
- equivalent machine frame at cyan's parked 45 deg:
  **`(+0.25, -5.02) mm`**, essentially pure negative machine Y;
- magnitude **`4.98-5.15 mm`** across optical smoothing `sigma=2..12`.

This matches the earlier independent `fam4` audit's machine-frame
`(+0.09,-4.97) mm`. The best photo estimate is therefore a repeatable
near-rigid **~5.0 mm negative-machine-Y displacement**, not random loss.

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

The photo timestamp followed the X/Y velocity/acceleration reduction by hours,
although the operator should confirm whether the print was started after the
save or already in progress. The repeatable vector across `fam4` and `fam5`
argues against random tooth skipping and toward a deterministic machine-state
effect.

The leading mechanism found in the deeper swarm is stepper idle shutdown.
Saved live settings show `$1=25` ms and `$4=15` (all enable outputs inverted).
With `$1=25`, X/Y stepper outputs disable about 25 ms after motion stops.
Every contour then spends seconds stopped inside `M3` + `G65 P115` while the
toolhead seeks/loads, and again in `M5` + P115 while drivers are disabled.
Physical carriage/toolhead creep during those unpowered loaded intervals is
invisible to open-loop coordinates and carries into following moves. Cyan has
2,066 loaded cycles versus 1,540 yellow and 8-32 in short diagnostics. Since
all cyan pen-down motion is +Y, lost positive-Y carriage position appears as
negative machine-Y print shift—the measured direction and repeatable size.

## Decision

Retract previous statements that the `fam5` artwork itself had been shown
aligned. Treat the full printed production path as still failing. No further
full yellow pass is justified. Decisive low-ink test: read `$1` live, set
`$1=255` so X/Y steppers stay enabled between moves, then replay a
production-load black-ink witness with many short loaded +Y starts/M3/M5
cycles (or replay cyan geometry with black pen) and compare against its
G-code. If drift disappears or changes materially at `$1=255`, unpowered
loaded creep is confirmed.

Related records:
`docs/report/lab-notes/2026-12-16-cmyk-color-pen-park-check.md`,
`docs/report/lab-notes/2026-12-16-cmyk-inter-file-park-geometry-check.md`.
