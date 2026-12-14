---
id: WSW-20261213-022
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
  - concentric
  - gyroid
tags:
  - converter-v2
  - python-to-csharp
  - concentric
  - gyroid
  - polygon-inset
  - implicit-surface
related:
  - ADR-046
  - ADR-048
  - ADR-049
---

# Add native Converter V2 concentric and gyroid fill

## Summary

Converter V2 now generates concentric inset rings and clipped gyroid
zero-crossing segments natively. Dedicated size fields can enable either
pattern independently of fallback fill spacing.

## Reason

These were the last non-tone, non-terrain shape fills still routed to Python.
They need dedicated geometry generation, but share the existing even-odd,
compensation, reach, G-code, and playback safety contracts.

## Implementation

- Added `ConcentricFillGenerator`, progressively insetting each polygon.
- Stops on winding inversion, area growth, area collapse, or leaving the region.
- Uses 500 rings per region and the shared 250,000-contour limit.
- Added `GyroidFillGenerator`, evaluating
  `sin(x)cos(y) + sin(y)cos(x)` in a rotated local frame.
- Gyroid cell size is `max(pitch / 6, 0.1 mm)` and field wavelength is twice
  the pitch.
- Zero crossings are clipped through the shared even-odd region clipper.
- Gyroid is capped at 2,000,000 cells.
- Both patterns support dedicated size overrides and native planner routing.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `149/149` passed.
- Python parity baseline: current with twenty-five planner scenarios.
- Concentric rings remain inside the region and stop before nested holes.
- Gyroid segments remain inside a rotated region.
- Dedicated sizes enable both patterns with zero fallback spacing.
- Native planner and Python parity cover both patterns.

## Struggles and rejected approaches

- Reusing scanline or static lattice generation was rejected because both
  patterns require different topology.
- Applying an inset without containment checks was rejected because concave
  geometry or holes can create self-intersecting rings.
- Filling entire gyroid cells was rejected; only zero-crossing segments are
  emitted and clipped, matching the bounded Python approach.

## Risks and follow-up

- The simple concentric inset is not a general polygon offsetter for complex
  concave contours; containment checks stop unsafe rings but may terminate some
  valid sequences early.
- Terrain and tone-driven fills remain open.
- Dense concentric/gyroid performance needs large-job benchmarks.
- Physical coupons and WPF/OpenGL verification remain pending; renderer code
  did not change.

## Files

- `v2/src/ConverterV2.NativePlanning/ConcentricFillGenerator.cs`: inset and
  containment.
- `v2/src/ConverterV2.NativePlanning/GyroidFillGenerator.cs`: implicit cell
  crossings.
- `v2/src/ConverterV2.NativePlanning/RegionClipper.cs`: boundary-aware
  containment.
- `v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs`: routing.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/ConcentricGyroidFillGeneratorTests.cs`: geometry
  tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native routing.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python
  parity scenarios.
- `docs/architecture/CONVERTER_V2_FILL_HATCH.md`: current algorithms and limits.
- `docs/decisions/ADR-049-native-concentric-and-gyroid-fill.md`: lasting scope.
