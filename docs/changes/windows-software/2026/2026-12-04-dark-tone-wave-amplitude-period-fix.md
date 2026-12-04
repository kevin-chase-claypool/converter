---
id: WSW-20261204-006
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
  - software/tests/test_cmyk_wave_fidelity.py
  - tools/cmyk_wave_fidelity.py
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - wave-fixed
  - dark-tone
  - amplitude
  - variable-period
  - phase-window
  - local-clearance
  - all-inks
  - physical-validation-pending
related:
  - WSW-20261204-005
  - WSW-20261204-004
  - WSW-20261204-003
---

# Deepen and tighten dark CMYK Wave tone

## Summary

The fixed-baseline sinusoidal portrait now gives dark regions visibly taller
waves with a shorter local period in cyan, magenta, yellow, and black. Both
amplitude and period follow each plate's own tone, so multiple dark levels do
not collapse onto one shared carrier. Light regions flatten and stretch.

## Reason

`WSW-20261204-005` selected the correct `waves_fixed` recipe, but its geometry
still reserved half of the remaining same-column pen gap before clamping each
crest. At the saved `1.43 mm` paper pitch, the resulting dark waveform was
capped at `0.209 mm` peak-to-peak in every CMYK direction. The zoomed owner
preview correctly showed that this was barely a ripple and did not vary the
dark waveform enough to produce tone.

## Implementation

- Fixed row baselines remain unchanged at `y_i = y0 + i * pitch`.
- Each plate uses its own separated CMYK tone field as the depth signal. The
  darkest visible row at each column then drives that plate's shared sinusoid
  carrier, so dark image regions tighten the period across the local row
  family.
- Each row receives a bounded tonal phase warp of at most `0.9 rad`. The warp
  re-anchors every two carrier wavelengths, preserving visible light/dark
  period differences without accumulating a permanent anti-phase crossing.
- The previous half-gap amplitude reserve is removed. The requested full-tone
  amplitude is limited by the actual wave slope and pen envelope instead.
- The exact shortest-segment audit damps local conflict columns first. In a
  conflict pair, the smaller adjacent displacement is reduced more
  aggressively than the larger dark crest. A whole-row fallback remains only
  for conflicts the local pass cannot resolve.
- `waves_fidelity` retains its separate antiphase tone-density behavior.
- The set manifest now records
  `darkest_row_carrier_with_bounded_per_row_warp`, the phase-window constants,
  and `localized_offset_aware_column_scaling`.

## Verification

- The new all-angle regression failed all four CMYK channels before the fix:
  dark peak-to-peak amplitude `0.209 mm` against a required `0.5005 mm`.
- After the fix, the same `1.43 mm` lattice retains C/M/Y `0.412 mm` and K
  `0.634 mm` dark-field travel. Light fields remain below `5 %` of the dark
  amplitude, and dark fields complete at least eight cycles across the 40 mm
  test field.
- A three-level dark-field test over tone `0.45/0.65/0.85` orders both
  responses monotonically: representative median peak-to-peak amplitude is
  `0.018/0.326/0.634 mm` and median zero-crossing period is
  `5.78/2.75/1.65 mm`.
- On the owner's 512-pixel portrait, median residual wave travel is C
  `0.351 mm`, M `0.904 mm`, Y `0.358 mm`, and K `0.343 mm`.
- The 512-pixel portrait reports RGB MAE `0.248`, lightness MAE `20.79`,
  chroma MAE `30.21`, structure correlation `0.797`, and hue error
  `55.16 degrees`. Face luminance-spread ratios remain `1.20-1.41x`.
- The refreshed live Qt preview completes in `5.1 s` with `297,114` moves
  and restores all saved controls from the image sidecar.
- The saved sidecar still selects `waves_fixed`, `1.30 mm` pitch, `4 x`
  period, `150 %` variation, and `200 %` depth intensity.
- Complete converter discovery passes `784` tests in `346.890 s` with one
  expected OpenGL-context skip.

## Struggles and rejected approaches

- Retaining the existing half-clearance reserve reproduced the owner's nearly
  flat preview regardless of Depth intensity.
- Starting all rows in phase restored amplitude but removed the required
  per-row period variation.
- Full-strength per-row frequency accumulated phase until the clearance audit
  flattened complete rows.
- Whole-row collision damping preserved safety but erased the waveform far
  from the actual conflict.
- The accepted design combines a darkest-row shared carrier, a bounded row
  phase window, per-ink depth, and local offset-aware clearance damping.

## Risks and follow-up

- This is software-preview evidence. A physical four-ink print is required to
  verify paper colour, overprint, pen spread, and real separation.
- Local clearance damping may still soften narrow transition bands where two
  rows approach the pen envelope.
- The additional local collision pass increases planning cost on large
  Xθ/Yθ rows; the final end-to-end converter suite remains the performance
  gate.

## Files

- `software/converter_core/wave_rows.py`: implements the deepest-row carrier,
  bounded row warp, and localized clearance damping.
- `software/converter_core/cmyk.py`: updates the production screen contract
  and exports the new phase-window controls.
- `software/generator_tabs/cmyk_tab.py`: records the new mode in manifests and
  updates the Screen guidance.
- `software/tests/test_wave_rows_geometry.py`: adds an all-angle CMYK
  dark/light amplitude and period regression.
- `software/tests/test_cmyk_tab.py`: updates fixed-baseline and manifest
  coverage for the new carrier contract.
- `software/tests/test_cmyk_wave_fidelity.py`: verifies the analysis oracle
  uses each plate's tone as its fixed-baseline depth field.
- `tools/cmyk_wave_fidelity.py`: mirrors the per-ink production depth choice
  in the analysis oracle.
- `software/README.md`: documents the new waveform behavior and measurements.
- `docs/project/ENGINEERING_LOG.md`: records the failure, correction, and
  rejected alternatives.
