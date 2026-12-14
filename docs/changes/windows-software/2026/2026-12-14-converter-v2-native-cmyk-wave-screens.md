---
id: WSW-20261214-005
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - cmyk
  - screening
  - tests
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - wave
  - clearance
  - fidelity-density
related:
  - ADR-055
  - ADR-056
  - ADR-060
  - ADR-061
---

# Add native Converter V2 CMYK Wave screens

## Summary

Converter V2 now screens CMYK channels with the complete Wave family:
equidistant `waves_even`, fixed-baseline `waves_fixed`, tone-density
`waves_fidelity`, and the explicitly enabled legacy `waves` and `waves_zero`
diagnostics. Every style can pass through the audited fixed-angle four-program
generator.

## Reason

Wave was the last Python CMYK screen family. Its production styles share tone
sampling, smoothed depth, frequency integration, white-paper gating, and exact
segment clearance, but preserve materially different row contracts. Porting
one simplified sinusoid would have changed saved recipes, row spacing,
clearance, and tonal response.

## Implementation

- Added `CmykWaveScreen` with typed options, rows, marks, and statistics.
  Every returned row retains its index, baseline, policy, period controls,
  depth intensity, and clearance scale for the later rotating-A planner.
- Ported `waves_even` in both shared-carrier and per-row-tone modes,
  fixed-baseline `waves_fixed`, `waves_fidelity`, and opt-in legacy
  `waves`/`waves_zero`.
- Preserved Python's tone/depth sampling, box smoothing, per-row frequency
  integration, fixed-baseline phase windows, fidelity cell dithering and duty
  guard, absolute-tone contrast spikes, source-white gating, local conflict
  damping, and exact shortest-segment clearance.
- Kept legacy `waves` and `waves_zero` promoted to equidistant geometry unless
  variable spacing is explicitly requested.
- Extracted the shared Wave math and clearance geometry into focused internal
  helpers and bounded generation to 100,000 candidate rows and 2,000,000
  samples with cancellation checks.
- Extended fixed-angle G-code generation to all Wave styles. Production Wave
  styles use the shared seed and C45/M67.5/Y22.5/K0 bed/screen angles; legacy
  diagnostics retain the ordinary fixed-angle defaults and channel seeds.
- Updated the feature migration catalog.

## Verification

- Debug build: zero warnings and zero errors.
- Release build: zero warnings and zero errors.
- xUnit v3/MTP Debug and Release: `255/255` passed.
- Native marks match Python `screen_channel` with identical mark and point
  counts and a maximum coordinate difference below `1e-7 mm` for shared
  `waves_even`, per-row `waves_even`, `waves_fixed`, non-tight and tight
  `waves_fidelity`, `waves_zero`, and legacy `waves`.
- Fixed-angle tests cover Wave routing, the production angle map, audit
  publication, and `tools/check_gcode_motion.py --strict`.
- Legacy promotion, masked white paper, fixed-baseline row metadata, pen
  clearance rejection, and cancellation are covered.
- Focused Python oracle tests: `37/37` passed, including the complete
  `test_wave_rows_geometry` module and the shared Wave/gyroid/TSP screen test.

## Struggles and rejected approaches

- The first port differed by about `1e-8 mm` because the visible depth median
  was forced through the float32 percentile helper. Python computes that
  median over double-precision smoothed values; a matching double median
  removed the discrepancy.
- Using `waves_even` for every Wave style was rejected because it erases the
  fixed-baseline and fidelity contracts and changes saved portraits.
- Applying the production Wave angle map to legacy diagnostics was rejected;
  Python keeps those legacy styles on the ordinary screen mapping and channel
  seed offsets.

## Risks and follow-up

- Large production Wave jobs still need throughput measurements; maximum
  sampling bounds prevent unbounded allocation but do not establish a runtime
  budget on every photo.
- Shared rotating-A CMYK planning is still open. The native row metadata is
  intended to avoid reconstructing it from emitted G-code.
- Physical four-pen overlay, paper ink spread, row clearance, and elapsed time
  still require one registered print.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.cs`: public contract,
  sampling, tone shaping, phases, and row emission.
- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.Positioning.cs`: style
  positioning, local damping, and exact clearance fallback.
- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.Density.cs`: fidelity
  cell dithering, duty limiting, and contrast-row control.
- `v2/src/ConverterV2.NativePlanning/CmykWaveMath.cs`: shared tone, density,
  amplitude, and Wave constants.
- `v2/src/ConverterV2.NativePlanning/CmykWaveGeometry.cs`: segment ordering,
  distance, conflict, and slope-limited amplitude checks.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`: Wave
  routing, production angle map, and shared channel seed.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: status update.
- `v2/tests/ConverterV2.Tests/CmykWaveScreenTests.cs`: Python parity and
  behavior coverage.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`: Wave
  routing, angles, audit, and saved-motion guard.
- `docs/decisions/ADR-061-native-cmyk-wave-screens.md`: decision.
- Architecture, workflow, roadmap, software, and V2 current-state documents.
