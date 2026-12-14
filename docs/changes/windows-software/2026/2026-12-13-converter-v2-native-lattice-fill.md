---
id: WSW-20261213-021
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
  - lattice
tags:
  - converter-v2
  - python-to-csharp
  - dots
  - circles
  - diamonds
  - hexagonal
  - triangular
related:
  - ADR-040
  - ADR-046
  - ADR-047
  - ADR-048
---

# Add native Converter V2 lattice fill

## Summary

Converter V2 now supports native `dots`, `circles`, `diamonds`, `hexagonal`,
and `triangular` fill. The generator reuses one exact even-odd region clipper
and chains shared lattice edges into longer pen-down paths.

## Reason

These patterns were the next self-contained fill families after line and Wave
fill. They need different local layouts but no tone raster or advanced image
processing.

## Implementation

- Extracted `RegionClipper` for exact segment/polyline clipping and graph
  chaining.
- Added `LatticeFillGenerator`.
- Dots are hex-packed tiny horizontal marks whose centers must be inside the
  even-odd region.
- Circles are hex-packed circle outlines.
- Diamonds use a shared-edge rhombic lattice.
- Hexagons use a shared-edge 60-degree lattice.
- Triangles use a shared-edge triangular lattice.
- Dedicated size fields override fallback spacing; cell patterns use `6 x`
  spacing when their size is zero.
- Limits are 250,000 marks and 250,000 contours.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `144/144` passed.
- Python parity baseline: current with twenty-three planner scenarios.
- All five patterns remain inside a rotated square.
- Dedicated size activates fill with zero fallback spacing.
- Native planner routes all five patterns and a nested-hole clipping regression
  passes through the shared clipper.

## Struggles and rejected approaches

- Implementing a separate clipper per lattice family was rejected; they differ
  in geometry layout, not containment.
- Using fill spacing directly for zero-size cell patterns was rejected because
  it makes cells impractically dense; the Python `6 x` fallback is preserved.
- Chaining circle arcs at this stage was rejected in favor of bounded
  mark-level output; shared-edge families use graph chaining.

## Risks and follow-up

- Concentric, gyroid, terrain, tone-driven sine gradients, and CMYK remain open.
- Dense lattice fills need large-job performance evidence.
- Physical lattice coupons are not part of this software milestone.
- WPF/OpenGL verification remains blocked by the current automation session's
  unavailable WGL context; renderer code did not change.

## Files

- `v2/src/ConverterV2.NativePlanning/RegionClipper.cs`: shared clipping and
  chaining.
- `v2/src/ConverterV2.NativePlanning/LatticeFillGenerator.cs`: five lattice
  families and limits.
- `v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs`: routing.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/LatticeFillGeneratorTests.cs`: pattern tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native routing.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python
  parity scenarios.
- `docs/architecture/CONVERTER_V2_FILL_HATCH.md`: lattice algorithms and limits.
- `docs/decisions/ADR-048-native-lattice-fill.md`: lasting lattice scope.
