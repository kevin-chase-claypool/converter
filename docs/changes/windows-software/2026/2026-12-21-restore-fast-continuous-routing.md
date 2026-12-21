---
id: WSW-20261221-008
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs
  - v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs
  - v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs
tags:
  - converter-v2
  - intersection-routing
  - rollback
  - performance
  - projected-print-time
  - operator-choice
related:
  - WSW-20261221-007
  - WSW-20261221-006
---

# Restore fast continuous native routing

## Summary

The native intersection-router changes from commits `4b9d1764` and `0682ed89`
were rolled back at the operator's request. Native routing is again the fast
continuous walk present immediately before those changes, at `bdd1a21a`.
Projected print time returns to the lower value observed with that behavior.

## Reason

The operator prioritized the earlier projected printing timeframe, which was
about half the later value. The corrective routers had removed non-adjacent
chords and retraces but produced many more separate trails, more pen cycles,
and substantially more pen-dwell time. On dense city artwork the later
no-retrace route reduced native geometry transformations to only one contour
while raising the projection from roughly half to the observed 5-7 hour range.
The operator chose the faster continuous result despite its documented
geometric artifacts.

## Implementation

- Reverted `0682ed89` (stop retracing through bridge-split trails).
- Reverted `4b9d1764` (prevent non-adjacent chords and use parity-corrected
  routing).
- Verified `git diff bdd1a21a -- v2 docs software` is empty for implementation
  and pre-existing documentation before this rollback note was added.
- The restored native `RouteIntersections` again uses the original direct
  Hierholzer-style walk that preceded the correction attempts.
- Calibrated projected print time remains the restored V1 calculation from
  `bdd1a21a`.

## Verification

- Working implementation/tests match `bdd1a21a` exactly.
- `dotnet test ConverterV2.slnx --no-restore -c Debug`: **448/448 passed**.
- Release build: **0 warnings, 0 errors**. Release suite: **448/448 passed**.
- These totals are two fewer than the reverted branch because the two temporary
  routing bug regressions were removed with the rollback.

## Struggles and rejected approaches

- Keeping only the first parity-corrected fix was rejected: it still retraced
  and still produced a much higher projected print time.
- Keeping the second no-retrace fix was rejected: it increased the number of
  pen-down trails and pen cycles, which drove up both route time and projected
  print time.
- Retaining the corrective code behind a second toggle was rejected for this
  rollback because the operator asked to return to the earlier behavior, not
  add another routing mode.

## Risks and follow-up

- This deliberately restores the known risk that routing can draw connectors
  between non-adjacent graph nodes and can retrace existing ink. These may look
  like added lines or darkened strokes.
- For visual fidelity, leave **Route intersecting strokes** off. Only enable it
  when the lower continuous-route pen-cycle cost is more important than those
  artifacts.
- Any future routing improvement must preserve the early continuous projection
  benchmark or be offered separately rather than replacing the faster mode.

## Files

- `v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs`: restored to
  `bdd1a21a`.
- `v2/tests/ConverterV2.Tests/GeometryPostProcessorTests.cs` and
  `NativePlannerBackendTests.cs`: restored to `bdd1a21a`.
- Documentation indexes/logs: remove the reverted correction record and add
  this operator-directed rollback record.
