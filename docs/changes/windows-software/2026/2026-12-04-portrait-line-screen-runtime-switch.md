---
id: WSW-20261204-017
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: superseded
components:
  - Golden Sunset Winter Family Selfie.png.theta-layout.json
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - portrait
  - line-screen
  - pen-cycles
  - runtime
  - saved-sidecar
  - physical-validation-pending
related:
  - WSW-20261204-016
  - WSW-20261204-015
  - WSW-20261204-014
---

# Switch the portrait to a single-family line screen (rejected)

## Summary

An attempt to use **Line screen (tone pitch)** instead of eight-level
Crosshatch reduced the live pen-cycle estimate from about `6,001` to `1,715`,
but the resulting single-family preview was visibly sparse and lost the
portrait detail. It was rejected and the Crosshatch recipe was restored.

## Reason

The bounded Crosshatch serpentine routing substantially reduced lifting, but
the optimized recipe still required C `173`, M `854`, Y `945`, and K `4,029`
pen cycles. With roughly three seconds per engage/lift cycle, the toolhead
alone still dominated the plot. A single-family screen preserves tonal
shading through adaptive line spacing while avoiding seven intersecting hatch
families.

## Implementation

The external image sidecar now stores:

- Style: `lines`.
- `1.10 mm` Dot pitch, `100 %` Dot size, and leave-white-empty enabled.
- `12 mm` margin and `110 %` artwork scale.
- Auto levels on, saturation `100 %`, contrast `62 %`, brightness `62 %`.
- Unsharp mask `100 %` at `2.5 mm`.
- Ink gamma `0.75`, GCR `99 %`, and C/M/Y/K weights
  `115/52/50/55 %`.
- K-only neutral shadows enabled at `60 %` start and `20 %` tolerance.
- Fixed `22.5` degree per-ink bed offsets and all-ink registration crosses.

## Verification

- The line-screen live preview completed in `1.2 s`.
- Pen-down counts are C `419`, M `591`, Y `605`, and K `100`, for `1,715`
  total cycles.
- The calibrated controller-time estimate is `1h 48m 45s`.
- The owner rejected the sparse visual result immediately. The sidecar was
  restored and read back as `style: crosshatch`, `8` levels, `1.10 mm` pitch,
  fixed ink offsets, and registration marks enabled.

## Struggles and rejected approaches

- The optimized Crosshatch screen reduced the old `10,675` cycles to about
  `6,001`, but this remained about `6h 17m 51s` of controller time.
- Reducing Crosshatch to a few levels would lower cycles further but leave a
  flatter screen and fewer tonal families.
- Rectilinear fill is faster still, but changes the image from a line screen to
  a connected serpentine fill and is a larger visual departure.

## Risks and follow-up

- The restored Crosshatch preview still reports about `6,001` pen cycles and an
  estimated `6h 17m 51s`. Further runtime work must preserve its facial tone.
- A physical coupon must verify overprint, row spacing after bed compensation,
  pen-offset registration, and any lower-level Crosshatch candidate.

## Files

- `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie.png.theta-layout.json`:
  rejected Line-screen experiment; current file restored to Crosshatch.
- `software/README.md`: current portrait recipe and live measurements.
- `docs/project/ENGINEERING_LOG.md`: runtime decision and tradeoff.
