---
id: WSW-20261215-002
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - waves-color
  - preview
  - tests
tags:
  - converter-v2
  - cmyk
  - sine
  - fixed-rows
  - equidistant
  - cyan
  - global-phase
  - clearance
  - tests
related:
  - ADR-085
  - ADR-086
  - ADR-087
  - ADR-088
  - ADR-089
  - WSW-20261215-001
---

# Make CMYK sine rows strictly stationary per channel

## Summary

Color-matched CMYK sine rows no longer move, deepen, disappear, or restart
their phase according to image tone. Cyan uses its own uniformly spaced
`8 mm` rows at the `4 mm` production setting; magenta, yellow, and black use
uniform `4 mm` rows. Every row has a fixed clearance-bounded envelope and one
global phase origin.

## Reason

After the prior detail restoration, operator inspection still found cyan rows
pulled from stationary positions. Isolating cyan proved that its amplitude was
already nearly constant; the visible defects came from tone-driven whole-row
gating (mixed 4/8/16 mm gaps), phase restarting at each clipped entry point,
and unconstrained envelope depth exceeding Converter V1's clearance budget.

## Implementation

- Remove all tone-driven amplitude changes and whole-row gating from
  `waves_color`.
- Select one fixed lattice per ink once, before row tone is inspected: cyan
  every second band (`8 mm` at `4 mm` pitch), M/Y/K every band (`4 mm`).
  This gives cyan an `11.9%` geometric full-row floor instead of the `23.75%`
  floor that would otherwise overprint its `14.1%` mean at a `0.95 mm` pen.
- Compute one constant envelope per ink from the channel's global mean tone,
  capped at `(pitch - clearance) * 0.48`; at the production settings this is
  `1.44 mm`.
- Integrate phase from the first local-frame X sample for every row, across
  invisible/masked columns. Masks only control emitted points and no longer
  reset phase. Normalize mean/detail response from geometry pixels independent
  of the paper mask and planning clip.
- Use tone only to change calibrated horizontal frequency; between-baseline
  detail probes retain their frequency effect but cannot alter row height.

## Verification

- Release and Debug suites pass `358/358`; Release solution build reports zero
  warnings and zero errors.
- Regressions cover the fixed cyan `8 mm` / magenta `4 mm` lattices without
  low-tone deletion, exact `1.44 mm` clearance-capped envelope, mask-split
  phase identity, frequency-only detail response, and between-baseline phase
  effect.
- Golden Sunset Manual `160%`, `4 mm`, `512 px`: coverage
  `0.139 / 0.520 / 0.578 / 0.404` vs target `0.129 / 0.508 / 0.586 / 0.358`;
  channel/global correlation and MAE are `0.503/0.657/0.170` at 2 px,
  `0.685/0.800/0.127` at 3 px, `0.868/0.900/0.102` at 6 px, and
  `0.890/0.913/0.091` at 12 px.
- Export: `755` marks / `449,657` points, manifest pass, zero configured-reach
  problems; max ink radii K `177.028`, C `176.987`, M `176.943`, Y
  `176.875 mm` inside `177.8 mm`.
- WPF/OpenGL runtime probe: `64/64` temporal samples, complete framebuffer,
  `NoError`.
- Isolated cyan preview inspection confirms one complete `8 mm` lattice with
  identical envelopes and no hash-gating clusters or entry-phase drift.

## Struggles and rejected approaches

- Tone-dependent amplitude was rejected after operator review: it made dark
  rows visibly deeper than stationary neighbors.
- Hash-gated and low-discrepancy tone gating were rejected because individual
  row probabilities still changed the visible lattice from image tone.
- Clearance capping alone was insufficient; it did not remove row deletion or
  clipped-entry phase drift.
- Keeping every cyan band at `4 mm` with the `0.95 mm` pen is physically
  incompatible with the photo's `14.1%` mean cyan coverage because the
  continuous-line floor is `23.75%`.

## Risks and follow-up

- Strict fixed-row frequency modulation has less local contrast than the
  rejected variable-excursion mode. Use a thinner cyan pen if a `4 mm` cyan
  lattice is required physically.
- Physical four-pen overlay validation on paper remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`
