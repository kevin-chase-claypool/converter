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
between non-adjacent lines. It now covers each connected graph component with
a valid trail made only from existing stroke segments, retracing existing
edges when graph parity requires it.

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

## Implementation

- `RouteComponent` now extracts one connected component and its existing graph
  edges, then measures each node's degree.
- Components with zero or two odd vertices run an Euler trail directly.
- Components with more than two odd vertices choose two route endpoints and
  compute a T-join using a deterministic minimum spanning tree over existing
  graph edges. Odd-parity child paths mark those existing edges for one
  duplicate traversal.
- The augmented adjacency contains only the original edges plus those
  duplicates. The iterative Euler walk then consumes each edge copy at most
  once.
- No connector edge is synthesized. Consecutive routed points therefore always
  represent an original SVG segment in one direction. Added path length is
  retracing of existing segments, which is surfaced as retraced length and may
  darken those strokes.
- Component discovery uses the existing adjacency instead of rescanning all
  edges per node on the large path.

## Verification

- The new four-leaf regression failed before the fix at
  `(10,-10) -> (0,-10) is not an original branch`; all six
  `GeometryPostProcessorTests` pass after the fix.
- The test asserts every consecutive routed point pair is center-to-leaf or
  leaf-to-center, never leaf-to-leaf.
- Debug suite passed **449/449**. Release build succeeded with **0 warnings and
  0 errors**; Release suite passed **449/449**.
- With both Join touching contours and Route intersecting strokes enabled,
  `plotropolis-1908.svg` completed with 2,817 contours / 88,174 points and
  `5,730` routed contours. The resulting city preview contained no invented
  long chords across blank regions.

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

- Valid routing can be substantially slower and add much more pen-down path
  than the faulty shortcut. The Debug run on the city file took about `59.87 s`
  with heavy retracing and raised projected print time; Release timing was not
  substituted for a physical run. Leave routing off for dense artwork unless
  reduced pen lifts justify retraced/darkened ink.
- The native intersection search remains quadratic in source segment count.
  Spatial indexing and pruning crossings on dense artwork are follow-up
  performance work.
- Fast nominal preview uses the corrected native router. Exact Plan/Python
  fallback already used parity-corrected routing and was not changed.

## Files

- `v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs`: valid
  component routing, T-join retracing, adjacency and Euler walk.
- `v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs`: red/green chord
  regression.
- `docs/architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md`: explicit
  existing-edge-only invariant.
