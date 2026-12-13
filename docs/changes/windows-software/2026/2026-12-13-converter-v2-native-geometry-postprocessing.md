---
id: WSW-20261213-012
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - geometry
  - path-join
  - intersection-routing
tags:
  - converter-v2
  - python-to-csharp
  - geometry
  - simplification
  - contour-join
  - intersection-routing
  - contour-order
related:
  - ADR-037
  - ADR-039
  - WSW-20261213-010
  - WSW-20261213-011
---

# Add native Converter V2 geometry post-processing

## Summary

Added the geometry-preparation stage between flattened SVG contours and native
motion planning. The native outline path now removes duplicates, simplifies
within the existing tolerance, joins touching open contours, routes open
intersections by walking existing graph edges, reverses contours where useful,
and orders them by nearest endpoint.

## Reason

The initial native outline slice passed flattened contours directly into motion
planning and routed all join/route settings to Python. Geometry preparation is
distinct from motion planning and needed a named, testable module whose effects
could be observed in the resulting plan.

## Implementation

- Added `GeometryPostProcessor` and `GeometryPostProcessStats`.
- Consecutive duplicate points within `1e-7 mm` are removed.
- Ramer-Douglas-Peucker simplification uses `Artwork.ToleranceMm` as its maximum
  deviation and preserves contour endpoints.
- `join_touching_contours` joins open contours from both head and tail using
  distance plus turn penalty within `path_join_tolerance_mm`.
- `route_intersecting_contours`:
  - detects open-segment intersections;
  - splits segments at those intersections;
  - quantizes shared graph nodes;
  - traverses each connected edge component;
  - retraces existing edges where required, never inventing a blank-paper
    connector.
- Closed contours remain unchanged by joining/routing.
- Final ordering selects the nearest start/end endpoint and reverses when the
  far endpoint is closer.
- Native capability now accepts join/route settings while still rejecting
  stroke-width expansion, wide-stroke fill, compensation, Z, and rotating-bed
  planning.
- Native planning output reports simplified point count, joined/routed/reversed
  contours, intersection component count, source/route length, and retraced
  length.
- Added a Python parity scenario and SVG fixture covering touching and crossing
  open contours.

## Verification

- Release build: zero warnings and zero errors.
- xUnit v3/MTP: `102/102` passed.
- WPF/OpenGL render self-test remained successful with complete framebuffer and
  `NoError`.
- Simplification retains the original geometry within `0.05 mm`.
- Touching endpoints within `0.02 mm` merge into one contour.
- Crossing lines split at their intersection and produce one routed walk with
  measurable retrace length.
- Ordering starts at the nearest endpoint and increments reversal statistics.
- Native capability accepts join/route settings.
- Native planning artifacts report joined/routed statistics for fixture SVGs.
- Python parity baseline is current with seven planner scenarios.

## Struggles and rejected approaches

- Routing cannot always form one Euler trail because open artwork components may
  have more than two odd graph vertices. The implementation walks all existing
  edges and permits retracing rather than drawing an unrequested blank-paper
  connector.
- Applying simplification only to source curves was rejected because flattened
  arcs and Béziers can still contain nearly collinear sample points. The
  post-flattening stage is where tolerance semantics are clear.
- Adding another simplify tolerance setting was rejected; the existing artwork
  tolerance already defines allowed path deviation.
- Reusing the old private greedy sorter in `NativePlannerBackend` was rejected so
  ordering, reversal statistics, and post-processing stay behind one interface.

## Risks and follow-up

- This is not full Python 2-opt/time-optimal contour ordering.
- Routing retraces existing ink when graph topology requires it; the retraced
  length is reported for inspection.
- Fill/hatch and stroke-width geometry remain unsupported native capabilities.
- Routing performance on very large contour networks has not been benchmarked.
- Rich Wave/CMYK-tagged contours remain outside the native outline slice.

## Files

- `v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs`: simplification,
  join, route, ordering, stats, and diagnostics.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability update
  and post-processing integration.
- `v2/src/ConverterV2.NativePlanning/NativePlanningModels.cs`: artifact stats.
- `v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs`: focused geometry
  tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native integration.
- `v2/tests/ConverterV2.Tests/Fixtures/geometry-postprocess.svg`,
  `v2/migration/parity-scenarios.json`: Python reference case.
- `docs/decisions/ADR-039-native-geometry-postprocessing.md`: lasting seam.
- `docs/architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md`: current behavior,
  safety, statistics, and limitations.
