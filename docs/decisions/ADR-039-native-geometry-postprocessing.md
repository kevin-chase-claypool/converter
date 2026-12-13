# ADR-039: Make native geometry post-processing an explicit bounded stage

- Status: accepted
- Date: 2026-12-13
- Related: ADR-036, ADR-037, ADR-038

## Context

The native Convert slice originally moved flattened SVG contours directly into
ordering and motion planning. The Python converter applies additional geometry
preparation controlled by typed settings, and doing those transformations in
motion planning would duplicate logic and make their effects invisible.

Joining, intersection routing, simplification, and contour reversal can change
ink, travel, and runtime. They need one seam, bounded tolerances, cancellation,
and evidence in the saved plan.

## Decision

Insert `GeometryPostProcessor` between SVG flattening and native motion planning.

The module always:

- removes consecutive duplicate points;
- simplifies each contour within `Artwork.ToleranceMm`;
- orders remaining contours by nearest compatible endpoint and reverses when
  the far endpoint is closer.

The module conditionally:

- joins open contours whose endpoints fall within
  `Geometry.PathJoinToleranceMm`;
- routes connected open-contour intersections after joining.

Closed contours are preserved through join/routing. Stroke-width expansion,
wide-stroke fill, and actual hatch/fill generation remain outside this stage and
remain unsupported native capabilities.

Routing is allowed to retrace existing graph edges to produce a connected walk.
It does not invent connectors through blank paper. The processor reports source
length, route length, retraced length, component count, joined/routed contour
counts, removed points, and reversals in `GeometryPostProcessStats`.

## Consequences

- Native capability now accepts the existing join/route settings.
- Geometry behavior is testable without G-code or OpenGL.
- Native output stays within the configured flattening/simplification tolerance.
- Closed/tagged Wave or CMYK contours keep their specialized behavior outside
  this outline-only slice.
- Richer chart/graph routing and fill remain later work.

## Verification

Tests cover collinear simplification, endpoint joining, crossing split/routing
with retrace, nearest/reversed ordering, native capability acceptance, and
native-plan statistics for joined and routed SVG fixtures.
