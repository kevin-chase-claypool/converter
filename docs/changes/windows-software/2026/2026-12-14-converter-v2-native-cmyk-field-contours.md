---
id: WSW-20261214-003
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
  - gyroid
  - contours
  - marching-squares
related:
  - ADR-055
  - ADR-056
  - ADR-058
  - ADR-059
---

# Add native Converter V2 CMYK gyroid and contour screens

## Summary

Converter V2 now screens CMYK channels with the `gyroid` and tonal `contours`
styles through one native field-contour engine. Both styles can pass through
the audited fixed-angle four-program generator alongside the existing line and
halftone screens.

## Reason

Gyroid and contours both extract level sets from a scalar tone field. Porting
them together avoids duplicating grid construction, crossing interpolation,
saddle selection, density thinning, and topological stitching while keeping
two production CMYK styles on the native path.

## Implementation

- Added `CmykFieldContourScreen` with typed options, results, and statistics.
- Mapped contour tone directly to elevation and applied quarter-spacing
  separable box blur.
- Mapped gyroid tone into a sinusoidal field without blur.
- Calibrated the level interval from the mean inked-cell gradient above the
  shading `0.04` floor and clamped the ladder to 6-256 levels.
- Added canonical marching-squares crossings and saddle cases, longest-first
  half-spacing density thinning, exact endpoint stitching, a configurable
  grid-cell cap with a four-cell minimum, and cancellation.
- Extended `CmykFixedAngleGCodeGenerator` with gyroid/contour routing and a
  `FieldMaximumCells` bound.
- Updated feature migration status.
- Serialized the three GDI-backed raster test classes in one xUnit collection
  to prevent concurrent `Bitmap.Save` encoder creation from intermittently
  returning a null encoder.

## Verification

- Debug build: zero warnings and errors.
- Release build: zero warnings and errors.
- xUnit v3/MTP Debug and Release: `219/219` passed.
- Native gyroid and contour marks match Python `screen_channel` point-for-point
  at seven-decimal coordinate precision.
- Flat and white field inputs produce no marks; cancellation stops sampling.
- Cell caps below four samples are rejected instead of trapping grid reduction.
- Fixed-angle G-code routes gyroid and contours for all four channels.
- Focused Python reference tests
  `test_wave_gyroid_and_tsp_styles` and `test_contours_need_a_gradient` pass
  `2/2`.

## Struggles and rejected approaches

- Calibrating contour levels with the screen's `0.06` ink floor produced 23
  levels instead of Python's 24. The shading oracle uses a distinct `0.04`
  cell floor, so the native calibration now preserves that boundary.
- Parallel GDI-backed raster tests occasionally failed to create an image
  encoder. Production image handling was correct; the test classes now share
  one xUnit collection so their encoder work is serialized.

## Risks and follow-up

- Wave, stipple, and TSP CMYK screens remain Python behavior.
- Large-grid throughput and the physical ink density of gyroid/contours need
  production benchmarks and paper evidence.
- Shared rotating-A CMYK generation and the physical four-pen overlay remain
  open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykFieldContourScreen.cs`: native field
  engine and statistics.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`:
  gyroid/contour routing and cell cap.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: status update.
- `v2/tests/ConverterV2.Tests/CmykFieldContourScreenTests.cs`: Python parity
  and behavior.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`: route
  coverage.
- `v2/tests/ConverterV2.Tests/CmykImagePreparationTests.cs`,
  `SvgToneSurfaceReaderTests.cs`, and `NativePlannerBackendTests.cs`: GDI test
  serialization.
- `docs/decisions/ADR-059-native-cmyk-field-contour-screens.md`: decision.
- Architecture, workflow, roadmap, software, and V2 current-state documents.
