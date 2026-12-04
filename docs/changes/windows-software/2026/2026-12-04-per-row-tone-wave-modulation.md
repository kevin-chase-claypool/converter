---
id: WSW-20261204-008
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/wave_rows.py
  - software/converter_core/cmyk.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_wave_rows_geometry.py
  - software/tests/test_cmyk_tab.py
  - software/tests/test_check_cmyk_wave_spacing.py
  - tools/check_cmyk_wave_spacing.py
  - tools/cmyk_wave_fidelity.py
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - wave-even
  - per-row-tone
  - tone-driven
  - amplitude
  - variable-period
  - equal-baselines
  - local-clearance
  - portrait
  - physical-validation-pending
related:
  - WSW-20261204-007
  - WSW-20261204-006
  - WSW-20261204-005
---

# Give every even-baseline Wave row its own tone response

The portrait recipe selected by this change was later superseded by
`WSW-20261204-010`; the per-row Wave implementation remains current.

## Summary

Equidistant Wave rows now integrate image tone independently. Rows start from
the same carrier phase, then shorten and deepen in shadows or lengthen and
flatten in highlights according to the tone sampled along each row.

## Reason

The `WSW-20261204-007` even-row portrait preserved faces better than the
fixed-baseline version, but every row kept one wavelength and therefore did
not visibly express image tone in the wave itself. A first revision used one
shared tone path, but the owner correctly rejected it because every row
changed identically. The Picture2Plotter reference requires each row to
sample its own image tone while still starting from a coordinated phase.

## Implementation

- `waves_even` now uses the configured Wave period as its base wavelength.
- When Period variation is above zero, the visible scene tone is normalized
  between its 5th and 95th percentiles.
- Every row samples that field independently. Its normalized tone drives
  amplitude and integrates its own local carrier frequency. At `125 %`
  variation, dark tone uses up to `1.625 x` the base frequency and light tone
  slows to `0.5 x`.
- Rows share the initial phase seed, so crest columns begin together and then
  diverge according to vertical and horizontal image structure.
- The row amplitude is capped by the actual pen-plus-edge clearance budget.
  The exact shortest-segment audit damps local conflicts before falling back
  to a flatter row.
- Wave period, Period variation, and Depth intensity are now enabled for
  equidistant rows instead of being fixed-baseline-only controls.
- The set manifest records `per_row_tone_frequency`,
  `normalized_per_row_tone_with_clearance`, fixed uniform baselines, and
  variable instantaneous gaps when this mode is active.

## Verification

- The new geometry regression uses a light/dark field with vertical tone
  variation at the saved `1.43 mm` pitch. It verifies that dark regions gain
  more than four crossings and three times the wave travel, that different
  rows gain different cycle counts and amplitudes, that every adjacent row
  remains clear, and that the baseline gaps stay uniform.
- The live rebuilt Qt preview completes in `5.8 s` with `333,418` moves and
  C/M/Y/K pen-down cycles `2568/1504/1129/2295`.
- The calibrated controller estimate is `9h 12m 6s`.
- At the 512-pixel benchmark with `125 %` variation and `175 %` depth, RGB MAE
  is `0.228`, lightness MAE `18.44`, hue error `48.32 degrees`, structure
  correlation `0.847`, and edge correlation `0.459`. Face luminance MAE is
  child `0.248`, left face `0.243`, and right face `0.241`.
- The spacing checker accepts the per-row manifest as a fixed-baseline
  contract with variable instantaneous gaps while the raw row baselines remain
  uniform.
- The focused CMYK and spacing-check suites pass `223` tests.
- Complete converter discovery passes `787` tests in `237.426 s` with one
  expected OpenGL-context skip.

## Struggles and rejected approaches

- Keeping Period variation at `0 %` preserved the best global colour score,
  but produced the reported visually tone-blind carrier.
- One shared tone-driven carrier made every row change together. It was
  rejected because it did not match Picture2Plotter or the owner's requested
  per-row response.
- Fixed-baseline rows expressed tone strongly but lost the phase-locked crest
  columns from the reference and reduced face structure.
- Fully unconstrained per-row amplitude and phase can cross at the tight
  portrait pitch. The accepted design retains independent responses but caps
  amplitude and damps only local conflict neighbourhoods.

## Risks and follow-up

- The stronger waveform changes coverage and raises the estimated plot time
  to roughly `9 h 39 m`.
- Per-row phase divergence can make local visible gaps narrower than the
  nominal baseline pitch. The software clearance audit passes, but physical
  plotting must verify the pen-plus-edge separation.
- This remains a software simulation; paper colour, ink spread, and overprint
  require a physical test.

## Files

- `software/converter_core/wave_rows.py`: implements per-row normalized tone,
  independent frequency integration, amplitude caps, and local clearance.
- `software/converter_core/cmyk.py`: updates the production Wave contract.
- `software/generator_tabs/cmyk_tab.py`: enables and explains the tone controls,
  status, and manifest fields.
- `software/tests/test_wave_rows_geometry.py`: adds the light/dark per-row
  response and clearance regression.
- `software/tests/test_cmyk_tab.py`: verifies the equidistant tone controls and
  status.
- `software/tests/test_check_cmyk_wave_spacing.py` and
  `tools/check_cmyk_wave_spacing.py`: accept and audit the per-row-tone
  fixed-baseline manifest contract.
- `tools/cmyk_wave_fidelity.py`: uses the same explicit per-row-tone mode as
  the CMYK tab.
- `software/README.md`: records the current recipe and behavior.
- `docs/project/ENGINEERING_LOG.md`: records the live comparison and accepted
  tradeoff.
