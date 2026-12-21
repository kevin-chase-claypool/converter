---
id: WSW-20261221-013
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs
  - v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs
  - v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs
tags:
  - converter-v2
  - preview
  - performance
  - geometry
  - join-touching
  - intersection-routing
  - spatial-index
  - cancellation
  - cache
  - equivalence
related:
  - WSW-20261221-005
  - WSW-20261221-007
  - docs/architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md
---

# Accelerate native Preview without changing routed output

## Summary

The native fast Preview now produces the same routed traversal while avoiding
the exhaustive geometry scans that dominated dense artwork:

- `plotropolis-1908 (2).svg`, Join + Route enabled, unchanged `.63` manual
  placement: live Release Preview **15.66 s -> 1.73 s** (about **9x** faster),
  with identical contours, points, route counts, draw/travel length, and event
  order.
- The complete 97,348-event pre/post traversal SHA-256 digest is identical:
  `1A0CD2C3618A5EFB6FB5095901908390FEB8520642BD79626C7975A9DF15C4A8`.
- Planning now runs off the WPF dispatcher; progress is visible and **Cancel
  preview** can interrupt the active run.
- The SVG parsed for Prepare is reused across setting changes until its path,
  length, or last-write timestamp changes.

## Reason

The operator reported that Preview was very slow. Measurement on their loaded
artwork showed Join + Route taking 15.66 s live and 17-24 s in a cold Release
harness. Variant runs isolated the cause: no Join/Route about 1.3 s, Join only
about 3.8 s, Route only about 14.5 s. The renderer was not the wait: playback
construction plus scene build measured 29-36 ms.

`GeometryPostProcessor.RouteIntersections` compared every segment with every
later segment. After simplification/joining, that reached roughly 33,000
segments and up to about 553 million exact pair tests. `JoinTouching` scanned
every remaining open contour for each chain endpoint, and connected-component
extraction rescanned the entire graph for every component.

The native Preview backend also performs CPU-bound work synchronously before
returning its task. Calling it directly from the WPF event path blocked the UI
thread: queued progress could not paint and Cancel could not signal the token.
Finally, opening an SVG parsed it once for Prepare and `NativePlannerBackend`
parsed the same file again for each uncached profile.

## Implementation

### Output-preserving geometry acceleration

- `JoinTouching` builds a spatial grid of open-contour endpoints using a cell
  size of twice the join tolerance. It queries the current cell and eight
  neighbours for the chain head/tail, deduplicates candidates, sorts them back
  to original contour index order, and runs the unchanged distance/turn
  evaluation and tie rules.
- `RouteIntersections` sorts segments by minimum X and keeps an active set whose
  expanded X AABB still overlaps the sweep position. Y AABB filtering rejects
  further non-overlap. Surviving pairs always call the unchanged exact
  `TryIntersection` with the lower original segment index first, so segment
  split values, node quantization, source lengths, and edge insertion order are
  unchanged.
- Connected components are collected through the existing adjacency while
  walking nodes, then their edge indices are sorted before building component
  edges. Component discovery order, odd-node ordering, duplicated existing
  edges, Euler walk, and output contour order therefore stay identical.
- Cancellation checks were added to the sweep and the inner join loop.

### Responsive Preview and parsed-scene reuse

- `MainWindow.PlanMotionPreviewAsync` runs both native fast planning and
  `MotionPreviewPlanner` fallback planning through `Task.Run`. Continuations
  return to the WPF context for playback/scene installation and status updates.
- Native fast Preview now yields the UI thread immediately, its
  `Progress<PlanningProgress>` callbacks paint while work is active, and Cancel
  can signal the token observed during contour, join, sweep, graph, and motion
  loops.
- `NativePlannerBackend.CacheSvgScene` receives the scene already parsed by the
  host on file open. `ReadSvgScene` reuses it only when full path, file length,
  and `LastWriteTimeUtc` match; otherwise it reparses and refreshes the
  single-entry thread-safe cache.

## Verification

- Before optimization, a deterministic dense grid join/route fixture produced
  SHA-256
  `87B17C3DBD0ECBE202DA7A1E25ED9E2C782063C89B8B578988E08869B001A84A`.
  The optimized implementation produces the same digest over contour order,
  points, and statistics.
- Before optimization, `plotropolis-1908 (2).svg` produced traversal digest
  `1A0CD2C3618A5EFB6FB5095901908390FEB8520642BD79626C7975A9DF15C4A8`
  with 3,568 contours, 89,961 points, 324,933.9 mm draw, 14,767.8 mm travel,
  18,824 simplified points, 349 joined, 11,016 routed, 1,809 reversed, and
  97,348 motion events. The optimized build produced the identical digest and
  every statistic.
- Direct profile benchmark before optimization: 23.695 s cold for Join + Route.
  After spatial acceleration: 3.949 s cold; after parsed-scene reuse seeded as
  in the host: **2.342 s** without output changes.
- Live final Release Preview with the operator's `.63` Manual profile: **1.73 s**
  versus **15.66 s** before, with the same Preview statistics and projected
  print time.
- Live Debug responsiveness: header Preview input returned in 92-331 ms, the
  running state showed **Building motion preview** with **Cancel preview**, and
  Cancel on a heavier 160,300-point workload changed status to **Motion preview
  cancelled** within the ~0.6 s observation window.
- Parsed-scene cache regression rewrites the same SVG path with different
  geometry and confirms the changed file is reparsed rather than served stale.
- Debug and Release suites: **456/456 passed**; Release build: 0 warnings,
  0 errors.

## Struggles and rejected approaches

- Replacing nearest-neighbour contour order, retrace selection, or rtheta
  solving was rejected for this change because those algorithms can alter
  traversal order or visual/timing output. Only candidate discovery and graph
  bookkeeping were accelerated around the unchanged decisions.
- Parallelizing routing was rejected because merge order could affect floating
  split ordering and determinism. The single-threaded sweep already removes the
  quadratic candidate scan while preserving exact ordering.
- Keeping native preview synchronous would reduce reported compute but still
  freeze the window and prevent Cancel, so background execution was included.
- Caching only the final Preview was insufficient because any setting edit
  invalidated it and forced a fresh SVG parse. Scene reuse is now independent
  of the planner profile fingerprint but invalidates on file identity changes.

## Risks and follow-up

- Sweep-line broad phase can still retain many active segments if artwork has
  unusually long segments spanning the full page. Exact output remains correct;
  only the acceleration benefit decreases for that pathological topology.
- The scene cache holds one parsed SVG. That matches the single-canvas workflow;
  switching between multiple open documents would need a bounded multi-entry
  cache.
- Playback animation still rebuilds and uploads its scene every 33 ms and is
  outside this initial-Preview latency change. Batching playback layers remains
  a separate optimization if motion review playback is choppy on dense plans.

## Files

- `v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs`: spatial endpoint
  grid, sweep-line broad phase, adjacency component collection, cancellation
  checks.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: thread-safe
  parsed SVG scene cache and freshness invalidation.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: cache seeding and background
  native/fallback preview planning.
- `v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs`: exact dense
  join/route digest regression.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: scene-cache
  invalidation regression.
- `software/README.md`, `v2/README.md`,
  `docs/architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and
  `docs/project/ENGINEERING_LOG.md`; `docs/project/ROADMAP.md`: current
  behavior, evidence, and dense playback batching follow-up.
