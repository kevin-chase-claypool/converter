---
id: WSW-20261204-005
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
components:
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - wave-fixed
  - variable-period
  - sinusoids
  - portrait
  - facial-shading
  - saved-sidecar
  - conditional-fidelity-tradeoff
  - physical-validation-pending
status: superseded
related:
  - WSW-20261204-004
  - WSW-20261204-003
  - WSW-20261204-002
  - WSW-20261204-006
---

# Restore variable-period tone in the sinusoidal portrait (superseded)

Superseded by `WSW-20261204-006`. The saved recipe was correct, but this
implementation still capped dark fixed-baseline waveforms at a shallow
clearance reserve and did not provide enough amplitude contrast.

## Summary

The owner's saved family portrait now uses **Variable-depth Wave - fixed
baselines**, not equidistant rows. The new recipe keeps continuous sinusoidal
rows on a fixed baseline lattice while scene tone changes both winding rate
and amplitude.

## Reason

The superseded `WSW-20261204-004` recipe selected `waves_even`, whose common
waveform deliberately gives every row the same period. The owner requires
period variation because dark and light facial tone should convert into
tighter and looser winding. Fixed periods remove that tonal mechanism.

A first `waves_fixed` attempt at `1.20 mm` source pitch did vary period in the
model, but the `0.95 mm` pen and edge-clearance envelope left only `0.059 mm`
median black-row travel. At normal viewing scale the curves still read as
nearly straight and the intended shading was effectively hidden.

## Implementation

The saved image recipe now records:

- Style: `waves_fixed` (**Variable-depth Wave - fixed baselines**).
- Dot pitch: `1.30 mm` source (`1.43 mm` on paper at `110 %` scale).
- Wave period: `4.0 x pitch` (`5.72 mm` base period on paper).
- Period variation: `150 %`; the UI reports `3.27 mm` dark-region and
  `22.88 mm` light-region limits.
- Depth intensity: `200 %`; Dot size: `100 %`.
- Brightness `105 %`, contrast `110 %`, ink gamma `0.75`, GCR `65 %`, and
  C/M/Y/K weights `100/80/80/25 %`.
- Fixed bed angles K `0`, Y `22.5`, C `45`, M `67.5` degrees, with A parked
  during drawing.

Every row keeps its equally spaced baseline. Neighbouring rows start in
antiphase, and the shared smoothed scene-luminance field drives local period
and amplitude. The CMYK coverage masks still decide where each pen may draw,
so this remains a sinusoidal screen rather than a halftone, stipple, or
discontinuous density screen.

## Verification

- The live Qt preview reports `297,110` moves, completes in `6.3 s`, and
  shows continuous fixed-baseline rows with the image-side frequency
  controls active.
- The saved sidecar contains `"style": "waves_fixed"`,
  `"dot_pitch_mm": 1.3`, `"wave_period_pitches": 4.0`,
  `"wave_period_variation_pct": 150.0`, and
  `"wave_depth_intensity_pct": 200.0`.
- A 512-pixel software comparison raises median black-row excursion from
  `0.059 mm` to `0.125 mm` (`2.1 x`) and improves low-pass facial luminance
  spread in the child, left-face, and right-face regions.
- The same comparison records the deliberate tradeoff: RGB MAE
  `0.239 -> 0.249`, lightness MAE `19.87 -> 20.92`, structure correlation
  `0.817 -> 0.792`, and edge correlation `0.151 -> 0.090`.

## Struggles and rejected approaches

- `waves_even` was rejected because its common waveform cannot vary period.
- `waves_fixed` at `1.20 mm` and `100 %` variation was rejected because the
  available waveform travel was too small to read as sinusoids.
- `waves_fidelity` was rejected because its intentional row-density gaps break
  the requested continuous sinusoidal screen.
- Halftone and stipple screens were rejected because the owner explicitly
  requires sinusoids.
- `1.60 mm` and wider fixed-baseline pitches produce more visible travel but
  materially reduce facial structure and detail at the same pen width.

## Risks and follow-up

- This is software-preview evidence. A physical four-ink print is required to
  verify paper colour, overprint, pen spread, and the `1.43 mm` row clearance.
- The recipe intentionally prioritizes visible tonal waveforms over the best
  aggregate image-fidelity score.
- The owner sidecar is saved outside the repository. Reopening the image should
  restore the exact `waves_fixed` controls described here.

## Files

- `software/README.md`: replaces the fixed-period portrait starting recipe
  with the tested variable-period recipe and records its tradeoff.
- `docs/project/ENGINEERING_LOG.md`: records the correction, evidence, and
  superseded decision.
- `docs/changes/windows-software/2026/2026-12-04-variable-period-sinusoidal-portrait-recipe.md`:
  this change note.

The owner's saved image sidecar is
`C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie.png.theta-layout.json`.
