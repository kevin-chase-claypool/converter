---
id: WSW-20261211-001
date: 2026-12-11
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/path_join.py
  - software/converter_core/gcode.py
  - software/converter_core/settings.py
  - software/tests/test_path_join.py
tags:
  - path-routing
  - intersection
  - t-junction
  - pen-cycles
  - m3-m5
  - picture2plotter
  - physical-validation-pending
related:
  - ADR-018-intersection-aware-stroke-router
  - WSW-20261208-002
---

# Add an optional intersection-aware stroke router

## Summary

Added **Route intersecting strokes (keep pen down)** as a separate opt-in
Geometry transform. It joins open artwork through T-junctions and, on sparse
artwork, true crossings. Each connected component becomes one continuous
pen-down traversal. The router retraces existing graph edges when parity
requires it instead of moving across blank paper.

## Reason

The Picture2Plotter family source contains 19,826 independent paths. Endpoint
joining reduced the current program from 19,829 to 17,888 contours, but a
direct geometry audit found 9,131 path endpoints landing on the interior of
another path within `0.02 mm`. The existing endpoint-only join intentionally
ignores those T-junctions, leaving 17,888 M3 cycles.

## Implementation

- Added `route_intersecting_contours()` in `path_join.py` as the public seam.
- Built a spatial segment index, split open paths at crossings and
  endpoint-to-segment projections, and formed an undirected multigraph.
- Added sub-pen connectors only when a projected T-junction is within the
  configured path-join tolerance.
- Used connected components plus Euler traversal for components with zero or
  two odd vertices.
- For components with more odd vertices, built a minimum spanning-tree T-join
  that retraces existing edges to make a continuous route while avoiding an
  impractical all-pairs matching search.
- Preserved `ArtworkTrail`/`InkTrail` types and grouped routing by ink.
- Protected closed contours and semantic Wave, registration, and generated-fill
  trails.
- Added a 50,000-segment dense-crossing guard. Larger artwork routes
  endpoint-to-stroke T-junctions and leaves incidental mid-stroke crossings
  alone, preventing the observed graph from expanding to 1.34 million nodes and
  4.6 million output points.
- Added the sidebar setting, tooltip, planner integration, G-code metadata, and
  preview-log statistics.

The new setting defaults off. Existing endpoint joining and generated-fill
bridging remain unchanged when it is off.

## Verification

- Focused path routing suite: 21 tests passed, including T, X, hairline T,
  refusal to bridge a visible gap, ink grouping, semantic-trail protection,
  opt-in G-code behavior, sidebar presence, and tolerance validation.
- Planner contract tests: 4 passed.
- Background exact-save tests: 2 passed.
- Generator/UI integration tests: 51 passed with one expected OpenGL skip.
- Theta-feed/planner tests: 26 passed.
- Complete converter discovery: 835 tests, 834 passed and one expected OpenGL
  context skip.
- On `family_3up_15in_600dpi (4).svg`, the density-guarded planner reduced the
  joined set to about 868 pen-down routes. The resulting program contained
  868 M3 and 869 M5 commands instead of 17,888 and 17,889.
- The same benchmark produced 582,528 planned points and about
  `106,325 mm` of retracing, roughly 27% of the original source path length.
  G-code emission completed at `587,759` lines in about 212 seconds.

## Struggles and rejected approaches

The first unrestricted crossing graph was rejected as unusable. Dense scribble
artwork created about 1.34 million nodes, 2.38 million edges, a 4.6 million
point plan, nearly double the path length, and more than 50 seconds before
G-code generation even began.

An edge-disjoint-tour-only approach was rejected because it would preserve
length but leave most M3/M5 cycles in place. Arbitrary nearest-endpoint
bridging was rejected because it adds visible ink outside the source.

The dense-crossing guard is a deliberate compromise: sparse vector work gets
full crossing routing, while dense Picture2Plotter work gets T-junction
contact routing with bounded expansion.

## Risks and follow-up

- Retracing existing edges changes over-ink and may darken portions of the
  drawing. A physical coupon must compare it with the un-routed program.
- The 50,000-segment crossing threshold is a software performance boundary,
  not a physical accuracy result.
- Dense jobs remain expensive: the live family source routes in roughly
  26 seconds and emits G-code in about 212 seconds.
- The running Qt instance must be restarted before the new sidebar checkbox is
  visible.
- `path_join.py` now owns both conservative endpoint joining and the much larger
  graph router. It should be split into a focused router module once the
  current interface and physical behavior settle.
- Physical paper validation remains required.

## Files

- `software/converter_core/path_join.py`: graph construction, T-join,
  traversal, dense-crossing guard, and statistics.
- `software/converter_core/gcode.py`: planner integration and G-code metadata.
- `software/converter_core/settings.py`: option, validation, checkbox, and
  tooltip.
- `software/qt_svg_to_gcode.pyw`: preview-log reporting.
- `software/tests/test_path_join.py`: routing and integration regressions.
- `software/README.md`: current behavior and limitations.
- `docs/decisions/ADR-018-intersection-aware-stroke-router.md`: design decision.
