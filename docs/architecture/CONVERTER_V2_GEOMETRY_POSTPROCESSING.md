# Converter V2 Native Geometry Post-Processing

## Status

Native simplification, open-contour joining, intersection routing, linear/
crosshatch fill, and travel ordering are implemented for the fixed-bed outline
Convert slice. Advanced fill families and stroke-width geometry remain outside
this module.

## Data path

```text
typed SVG paths
  -> flatten at Artwork.ToleranceMm
  -> deduplicate points
  -> simplify within Artwork.ToleranceMm
  -> optional join touching open endpoints
  -> optional route open-contour intersections
  -> optional native linear/crosshatch fill
  -> nearest/reversed contour ordering
  -> reach validation
  -> motion planning / G-code
```

`GeometryPostProcessor.Process` is the single seam. It accepts contours, typed
settings, and cancellation, then returns processed contours, statistics, and
motion diagnostics.

Fill generation is delegated to
[`HatchFillGenerator`](../../v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs)
inside this seam. See
[`CONVERTER_V2_FILL_HATCH.md`](CONVERTER_V2_FILL_HATCH.md).

## Operations

### Simplification

Consecutive duplicates are removed, then Ramer-Douglas-Peucker simplification
uses the existing artwork tolerance as its maximum deviation. Endpoints are
preserved; a result below two points falls back to the original contour.

No new setting is introduced. The existing path tolerance already expresses the
maximum permitted chord deviation.

### Endpoint joining

Enabled by `join_touching_contours`. Only open contours participate. Both the
head and tail of each chain can connect to the nearest compatible endpoint
within `path_join_tolerance_mm`; distance and turn penalty select orientation.

Closed contours remain unchanged.

### Intersection routing

Enabled by `route_intersecting_contours`. The module:

1. detects pair intersections among open segments;
2. splits segments at intersection parameters;
3. quantizes shared nodes within join tolerance;
4. builds an undirected graph of existing edges;
5. inspects odd-degree graph vertices;
6. when more than two exist, pairs them with temporary graph-only bridges,
   finds an Euler circuit, then removes those bridges and splits the circuit
   into separate pen-down trails.

No connector is invented through blank paper. Closed contours remain unchanged.
Temporary parity bridges are never emitted. Every consecutive output segment
corresponds to an original graph edge in either direction, and each graph edge
is drawn at most once. Removing a bridge inserts a normal pen-up/pen-down
boundary instead of retracing an existing branch. Native routing therefore has
zero retraced length; the legacy Python exact fallback retains its documented
existing-edge retrace policy.

### Ordering and reversal

After optional transforms, contours are selected greedily from the current
machine origin. The nearest endpoint wins, and the contour is reversed when its
far endpoint is closer.

This is a bounded first ordering algorithm, not a full 2-opt or time-optimal
travel solver.

## Statistics

`GeometryPostProcessStats` records:

- input/output contours and points;
- simplified points removed;
- joined and routed contour counts;
- intersection components;
- reversed contours;
- fill pattern, closed-region count, scanline/segment count, and hatch length;
- source route length;
- final route length and derived retraced length.

The native planning result includes these values and a
`GEOMETRY_POSTPROCESS` diagnostic.

## Safety

- Every transformed point still passes the same planning-envelope check.
- The path-join tolerance remains bounded by typed validation, including pen
  width when joining/routing is enabled.
- Closed contours are not merged or rerouted by this outline slice.
- Cancellation is checked during graph detection, edge construction, and route
  traversal.
- Advanced fill families, stroke expansion, pen-width compensation, Z, and
  rotating-bed motion remain explicit Python fallbacks.

## Verification

- Collinear simplification reduces points within `0.05 mm`.
- Touching open endpoints join within `0.02 mm`.
- Crossing lines split at the intersection and produce one routed walk.
- Ordering starts at the nearest endpoint and reverses when appropriate.
- Native planner capability accepts join/route settings.
- Native planner artifacts expose joined/routed statistics for SVG fixtures.
- Complete .NET suite: `235/235`.
