---
id: WSW-20261221-007
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs
  - v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs
tags:
  - converter-v2
  - geometry
  - intersection-routing
  - bug
  - retrace
  - euler-trail
  - pen-lifts
related:
  - WSW-20261103-002
  - docs/architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md
---

# Never connect non-adjacent strokes during intersection routing

## Summary

The native **Route intersecting strokes** transform no longer invents chords
between non-adjacent lines or redraws existing branches. It decomposes each
connected graph component into valid trails made only from original stroke
segments. Every post-processed segment is drawn at most once; removing a
temporary trail bridge becomes a normal pen lift.

## Reason

The operator enabled join/routing on `plotropolis-1908.svg` and reported that
routing connected non-adjacent lines and drew lines absent from the SVG. The
running Release confirmed routing 5,771 contours, and the viewport showed long
straight connectors across the city artwork.

A four-branch star reproduced the defect. The old native router ran one
Hierholzer-style walk directly on a graph with more than two odd-degree
endpoints. On the backtrack it could emit consecutive circuit nodes such as
leaf A followed by leaf B even though no A-B edge existed. Those consecutive
points became a pen-down connector through blank paper.

The Python fallback's intersection router already includes parity correction
before its Euler walk. This was a native implementation regression.

The first correction removed non-adjacent chords but retained the legacy
T-join policy of duplicating existing graph paths to force one continuous
route. The operator still saw residual line artifacts on the zoomed city
preview. The duplicated paths account for roughly 20% extra geometry, and a
retraced edge can rasterize slightly apart from its first traversal through
the rotating-bed motion solver. The native contract now forbids retracing as
well as invented connectors.

## Implementation

- `RouteComponent` now extracts one connected component and its existing graph
  edges, then measures each node's degree.
- Components with zero or two odd vertices run an Euler trail directly.
- Components with more than two odd vertices pair odd nodes with temporary
  graph-only bridge edges, find one Euler circuit, and split that circuit
  wherever it crosses a bridge.
- Temporary bridges never enter the emitted point lists. Each split becomes a
  separate pen-down trail, so a pen lift replaces branch retracing.
- The iterative edge circuit tracks edge identity rather than only nodes. No
  connector or duplicate traversal is synthesized. Consecutive routed points
  always represent an original segment in one direction, and native
  `RetracedLengthMm` is zero.
- Component discovery uses the existing adjacency instead of rescanning all
  edges per node on the large path.

## Verification

- The four-leaf regression failed at the original chord
  `(10,-10) -> (0,-10) is not an original branch`. After the final no-retrace
  implementation all six `GeometryPostProcessorTests` pass.
- The star test asserts two trails, exactly four branch traversals, every
  consecutive pair center-to-leaf or leaf-to-center, and zero retraced length.
  The crossing test asserts two crossing-stroke trails, zero diagonal chords,
  and zero retraced length.
- Debug suite passed **449/449**. Release build succeeded with **0 warnings and
  0 errors**; Release suite passed **449/449**.
- Native planner geometry-statistics coverage was updated to assert the
  intersection component exists and retraced length is zero.

## Struggles and rejected approaches

- Dropping the route option or silently falling back to endpoint joining was
  rejected. Routing can still reduce pen cycles when the SVG is genuinely a
  connected stroke network.
- Adding retrace edges only when a jump was about to occur was rejected: a
  valid walk needs global odd-degree parity correction, not a local guess.
- Suppressing suspicious long segments after routing was rejected because a
  legitimate original SVG edge may be long. The graph must be traversed
  correctly in the first place.

## Risks and follow-up

- No-retrace routing creates more pen-lift trails than Chinese-postman routing
  on highly branched graphs. It deliberately favors exact visual geometry over
  minimizing every possible pen cycle.
- The native intersection search remains quadratic in source segment count.
  Spatial indexing and pruning crossings on dense artwork are follow-up
  performance work.
- Fast nominal preview uses the corrected native router. Exact Plan/Python
  fallback retains its documented existing-edge retrace policy and can render
  differently on highly branched artwork.

## Files

- `v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs`: valid
  component routing, bridge-split trails, edge-identity circuit, and no
  retracing.
- `v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs`: red/green chord
  regression.
- `docs/architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md`: explicit
  existing-edge-only invariant.
