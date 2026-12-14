---
id: WSW-20261213-023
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
  - terrain
tags:
  - converter-v2
  - python-to-csharp
  - terrain
  - marching-squares
  - gradient-noise
related:
  - ADR-046
  - ADR-049
  - ADR-050
---

# Add native Converter V2 synthetic terrain fill

## Summary

Converter V2 now generates deterministic synthetic terrain contours natively.
The implementation ports the existing three-octave gradient-noise field,
calibrated level ladder, marching-squares topology, exact contour stitching,
region clipping, and pen-down chaining.

## Reason

Terrain was the final non-tone shape fill still routed to Python. It is
deterministic and bounded, so it does not require the image-tone raster pipeline.

## Implementation

- Added `TerrainFillGenerator`.
- Terrain size sets hill width, with `8 * Fill spacing` fallback.
- Fill spacing remains the contour pitch and is required.
- Level interval is `0.55 * pitch / hill`, capped at 96 levels.
- Sampling uses three octaves of deterministic 32-bit-hashed gradient noise.
- Contour grid caps at 262,144 cells.
- Marching squares handles all 16 cases, including saddle disambiguation.
- Canonical edge crossings are stitched into continuous contours.
- Lines are clipped to the even-odd region and chained before motion planning.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `152/152` passed.
- Python parity baseline: current with twenty-six planner scenarios.
- Terrain output is deterministic, clipped, and requires nonzero fill spacing.
- Native planner emits terrain fill and `TERRAIN_FILL` diagnostics.

## Struggles and rejected approaches

- Using a random raster field was rejected; deterministic seeded gradient noise
  keeps output reproducible.
- Enabling terrain from Terrain size alone was rejected because Fill spacing is
  the contour pitch and zero spacing disables fill in the existing contract.
- Approximating contours with concentric rings was rejected; terrain is a
  height-field level set, not an outline offset.

## Risks and follow-up

- Image-tone terrain and sine-gradient tone synthesis remain open.
- Large terrain grids are bounded but need benchmark evidence.
- Physical terrain coupons and WPF/OpenGL verification remain pending.

## Files

- `v2/src/ConverterV2.NativePlanning/TerrainFillGenerator.cs`: noise field,
  marching squares, stitching, and limits.
- `v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs`: routing.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/TerrainFillGeneratorTests.cs`: geometry tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native routing.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python
  parity.
- `docs/architecture/CONVERTER_V2_FILL_HATCH.md`: current algorithm and limits.
- `docs/decisions/ADR-050-native-synthetic-terrain-fill.md`: lasting terrain
  decision.
