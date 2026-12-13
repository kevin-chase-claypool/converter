---
id: WSW-20261213-019
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - fill
  - waves
tags:
  - converter-v2
  - python-to-csharp
  - wave-fill
  - even-odd
  - row-lock
  - compensation
related:
  - ADR-040
  - ADR-043
  - ADR-044
  - ADR-046
---

# Add native Converter V2 uniform Wave fill

## Summary

Converter V2 now generates uniform `waves` fill natively for closed SVG shape
regions. Wave rows use alternating phase, honor the Wave-size override, clip
against even-odd polygons and holes, and flow through the existing
row-locked compensation, ordering, reach, G-code, and playback paths.

## Reason

Native row-lock compensation and cross-ink projection preparation were ready,
but uniform Wave artwork still forced a Python plan. A bounded shape-source Wave
generator completes that native vertical slice without approximating tone-driven
CMYK screens.

## Implementation

- Added `WaveFillGenerator`.
- Effective pitch is `wave_size_mm` when non-zero, otherwise fill spacing.
- Wavelength is twice the pitch; crest amplitude is `0.42 * pitch`.
- Rows use 24 samples per wavelength and alternating half-period phase.
- Every row is rotated into the requested fill frame and clipped against the
  complete even-odd polygon set.
- Segment intersections split rows at region boundaries; only inside intervals
  are chained into contours.
- Caps: 100,000 rows, 2,000,000 samples, and 250,000 contours.
- Native fill capability accepts `waves` with shape/auto fill and one shade
  level.
- Wave fill can be combined with row-locked compensation.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `133/133` passed.
- Python parity baseline: current with sixteen planner scenarios.
- Tests verify square clipping, nested-hole exclusion, Wave-size override,
  native Wave statistics, and row-locked compensation integration.

## Struggles and rejected approaches

- Bounding-box Wave fill was rejected because it would draw outside concave
  shapes and holes.
- Per-segment contours were rejected as the final output because they would
  spend one pen cycle per sample. Clipped intervals are chained into continuous
  rows.
- Treating zero fallback spacing as disabling fill was rejected when
  `wave_size_mm` provides an explicit valid pitch.
- Applying tone-driven `sine_gradient` without a native image-tone source was
  rejected; that remains Python fallback.

## Risks and follow-up

- Tone-driven `sine_gradient`, CMYK Wave variants, multi-level density, and
  advanced screens remain open.
- Wave fill performance on very large polygons and high row densities needs
  benchmark evidence.
- No physical uniform-Wave coupon is part of this software milestone.
- WPF/OpenGL verification remains blocked by the current automation session's
  unavailable WGL context; renderer code did not change.

## Files

- `v2/src/ConverterV2.NativePlanning/WaveFillGenerator.cs`: row generation,
  even-odd clipping, and limits.
- `v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs`: fill routing.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/WaveFillGeneratorTests.cs`: clipping and holes.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native Wave and
  row-lock integration.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python Wave
  oracle.
- `docs/architecture/CONVERTER_V2_FILL_HATCH.md`: current algorithm and bounds.
- `docs/decisions/ADR-046-native-uniform-wave-fill.md`: lasting first Wave fill
  scope.
