---
id: WSW-20261221-015
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/WorkflowTests.cs
tags:
  - converter-v2
  - preview
  - plan-status
  - motion-review
  - m3
  - m5
  - table
related:
  - WSW-20261221-014
  - docs/architecture/CONVERTER_V2_WORKFLOW.md
---

# Show M3 and M5 command counts at the top of Plan Status

## Summary

The first two rows of the Motion Review Plan Status table now show:

- **M3 commands** — count of actual pen-down commands in the reviewed motion
  program.
- **M5 commands** — count of actual pen-up commands in the reviewed motion
  program.

Counts are formatted with thousands separators. The routed `plotropolis`
Preview reports `3,568` M3 and `3,568` M5 commands.

## Reason

The operator requested the number of M3 and M5 occurrences at the top of the
Plan Status table.

## Implementation

- `CountPenCommands` in `MainWindow.xaml.cs` walks the `MotionProgram.Events`
  used for playback and counts `MotionEventKind.PenDown` as M3 and
  `MotionEventKind.PenUp` as M5.
- Native fast Preview passes those counts directly into
  `SetMotionPreviewReady`.
- Saved plans read their executable G-code back through `GCodeMotionReader`
  before `SetPlanResult`, so table counts reflect the read-back motion program
  rather than assuming one command pair per contour.
- The optional count arguments keep existing callers and tests compatible;
  callers without a program display `Unavailable`.
- `MainViewModel` inserts `M3 commands` and `M5 commands` before all existing
  Plan Status rows, including cached Preview repeats.

## Verification

- Workflow tests pin M3/M5 as the first two row labels, formatted values, and
  the cached Preview/saved-plan paths.
- Debug and Release suites: **458/458 passed**.
- Debug and Release builds completed with 0 warnings and 0 errors.
- Live final Release routed Preview showed `M3 commands 3,568` and
  `M5 commands 3,568`, matching 3,568 contours and the reviewed motion program.

## Struggles and rejected approaches

- Reusing the contour count for M3/M5 was rejected because exact and fallback
  programs may add or omit pen events. Counting `MotionProgram` events reflects
  the executable program shown in playback.
- Counting only native `StandardOutput` prose was rejected because it is not
  part of the Python fallback output and could drift from actual G-code.

## Risks and follow-up

- M3/M5 counts are derived from parsed motion events. The current G-code
  reader maps the supported M3/M5 pen contract one-to-one; future modal command
  minimization would need the writer and event reader updated together.

## Files

- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: counts pen events for Preview
  and saved-plan readback.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: accepts optional M3/M5
  totals and inserts them as the first table rows.
- `v2/tests/ConverterV2.Tests/WorkflowTests.cs`: row order and count assertions.
- `software/README.md`, `v2/README.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and evidence.
