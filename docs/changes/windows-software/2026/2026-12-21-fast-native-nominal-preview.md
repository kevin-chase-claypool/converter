---
id: WSW-20261221-005
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs
  - v2/src/ConverterV2.NativePlanning/CmykArtworkPlacement.cs
  - v2/src/ConverterV2.Host/Services/PrepareArtworkSceneBuilder.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs
  - v2/tests/ConverterV2.Tests/PrepareArtworkSceneBuilderTests.cs
tags:
  - converter-v2
  - preview
  - performance
  - native-planner
  - nominal-motion
  - in-memory
  - cache
  - clipping
related:
  - ADR-103
  - WSW-20261023-007
  - WSW-20261221-001
---

# Restore fast nominal native Preview in Converter V2

## Summary

Normal single-artwork Preview no longer pays the exact G-code export cost.
Converter V2 fits the source placement, plans a nominal native motion program
in memory, clips display polylines to the drawable circle, and sends that
program straight to playback. It writes no G-code and performs no readback.
Unchanged repeated Preview requests hit an in-memory cache. Exact Preview and
Plan G-code retain the authoritative compensation-aware path.

## Reason

The operator reported that Preview still took too long and asked how V1 made
it faster. V1 used in-process nominal preview moves, skipped exact bed
compensation by default, emitted no G-code during Preview, shared one plan,
and cached fitted geometry.

V2 had replaced that with a fresh exact backend invocation, temporary G-code
write, and G-code readback. Fill bed forced Python fallback; the operator's
53k-vertex file took `6-10.6 s`, with the last exact baseline at `8.9 s`.

## Implementation

- `NativePlannerBackend.PlanPreviewAsync` calls the same geometry and motion
  construction as native planning with `writeGCode:false`. It uses four
  progress stages, returns the existing in-memory artifact, reports zero file
  lines/bytes and an empty output path, and never creates a file.
- The fast profile is derived from Prepare placement: Fill bed/Fit inside are
  converted to explicit fitted Manual scale using the compensation- and
  pen-aware radius with margin `0.98`. Measured bed compensation and pen-width
  geometry compensation are cleared for nominal visualization.
- Native preview clips post-processed contour polylines against the preview
  planning radius before strict reach validation. The general saved planner
  remains unchanged and does not silently clip over-range native output.
- `MainWindow` tries the native fast route first for ordinary Convert Preview.
  Native capability rejection falls back to the existing exact
  `MotionPreviewPlanner` temporary-G-code route. Exact compensated preview
  also bypasses the fast path. Plan G-code remains on the exact hybrid backend.
- The cache key includes source path, byte length, last-write ticks, and the
  fitted fast-profile fingerprint. An unchanged repeat returns the cached
  program with `0.00 s` and a `Cached` explanation. Source changes, profile
  changes, and placement/offset changes miss the cache.
- Fast summaries identify native fast nominal preview and explicitly state that
  no G-code was generated and bed/pen-width compensation were omitted.

## Verification

- `NativePlannerBackendTests` passed the fast in-memory/no-file contract and
  preview-clipping contract: scaled overflow is clipped by `PlanPreviewAsync`
  while strict `PlanNativeAsync` rejects it and still writes no file.
- `PrepareArtworkSceneBuilderTests` verifies the fitted fast profile is Manual,
  removes both compensation forms, and preserves the expected display span.
- Targeted native-preview/clipping tests passed **5/5**.
- Debug suite passed **446/446**; Release build had **0 warnings and 0 errors**.
  The first Release run hit one transient loopback socket teardown failure in
  unchanged `GrblHalProbeTests`; an immediate complete Release rerun passed
  **446/446**.
- On `plotropolis-1908.svg`, the exact Python/G-code benchmark took `8.9 s`.
  Native fast path took `2.08 s` on the first measured run and `1.82 s` in the
  Debug rerun. The final Release build reported **`0.55 s`** for the same
  profile. An immediate unchanged repeat reported `0.00 s`, cached. The native
  program contained 8,338 contours / 40,206 points, remained inside the green
  drawable circle, and generated no file.

## Struggles and rejected approaches

- Merely caching exact results was rejected because first Preview and every
  placement/settings change would remain slow.
- Always displaying exact G-code readback was rejected for interactive review;
  it conflated visualization with output verification and discarded V1's fast
  nominal preview contract.
- Using Fit inside silently to avoid native overflow was rejected because it
  would shrink the whole drawing rather than show Fill bed's intended corner
  clipping. Preview-only circle clipping preserves the placement.
- Enabling the fast profile with default pen-width compensation was tried and
  fell back to Python in `8.9 s`; native does not yet implement that geometry
  transform. The fast path now omits it and discloses the approximation.
- Treating nominal native output as exact was rejected. The fast path can have
  different contour density and omits compensation. Exact Preview and Plan
  remain authoritative.

## Risks and follow-up

- Fast nominal geometry is approximate. In the benchmark, exact Python output
  had 2,192 contours while native fast output had 8,338 because pen-width
  geometry compensation and different planner implementations affect output.
  Use Exact compensated preview and Plan G-code before judging final density,
  line count, or machine coordinates.
- Unsupported native profiles still take the slower exact fallback. A
  persistent Python preview worker, scale-aware geometry cache reuse across
  offset changes, and native pen-width compensation remain performance work.
- Cache reuse is process-local and invalidates on source timestamps/length or
  fitted-profile fingerprint. Plan G-code never reads the fast cache.

## Files

- `NativePlannerBackend.cs`: in-memory preview planning and preview clipping.
- `CmykArtworkPlacement.cs`: reusable polyline-to-circle clipping primitive.
- `PrepareArtworkSceneBuilder.cs`: fitted nominal profile derivation.
- `MainWindow.xaml.cs`: fast-first routing, exact fallback, cache, and
  disclosure.
- `MainViewModel.cs`: in-memory summary formatting.
- `NativePlannerBackendTests.cs` and `PrepareArtworkSceneBuilderTests.cs`:
  no-file, clipping, and nominal-profile regressions.
- `v2/README.md`, `software/README.md`,
  `CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`, and `ADR-103`: current behavior
  and decision.
