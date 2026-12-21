---
id: WSW-20261221-014
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/ViewModels/PlanSummaryRow.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/tests/ConverterV2.Tests/WorkflowTests.cs
tags:
  - converter-v2
  - preview
  - plan-status
  - motion-review
  - ui
  - table
  - readability
related:
  - WSW-20261221-006
  - WSW-20261221-013
  - docs/architecture/CONVERTER_V2_WORKFLOW.md
---

# Present Plan Status as a scrollable two-column metrics table

## Summary

The right-hand **Plan Status** card no longer renders the entire planner result
as one dense wrapped paragraph. It now uses a bounded, independently scrollable
table with two columns: label and value.

The table exposes the same information in scannable rows:

- result and backend;
- preview versus saved-G-code mode, elapsed time, cache hit state, and omitted
  compensation where applicable;
- contour, point, draw-length, and travel-length totals;
- simplified, joined, routed, and reversed geometry counts;
- hatch segment and hatch-length totals;
- G-code line count, file size, and file name for saved plans.

Cached repeats are explicit as `0.00 s (cached)` plus a **Cache: Reused
in-memory result** row.

## Reason

The operator supplied a screenshot of the Plan Status card and reported that
the long paragraph was hard to read. The text combined result state, backend,
timing, output mode, compensation behavior, motion geometry, six
post-processing counters, and hatch metrics into one monospaced/wrapped string.

## Implementation

- Added `PlanSummaryRow(Label, Value)` as the table row contract.
- `MainViewModel.PlanSummaryRows` is updated alongside `PlanSummary` for
  artwork load, planning progress, failures, cancellation, preview ready, and
  saved-plan ready states.
- `CreatePlanSummaryRows` builds preview or saved-output metadata directly from
  `PlanningResult`. A fixed regex extracts the native planner's motion mode and
  geometry/hatch counters. Captured length values are parsed invariantly and
  displayed with thousands separators and one decimal place.
- Unknown or future planner output is not discarded: it appears in a wrapped
  **Planner output** row so the card remains scrollable and lossless.
- The original `PlanSummary` property and `FormatPlanSummary` contract remain
  unchanged for status consumers and existing diagnostics.
- `MainWindow.xaml` replaces the Plan Status paragraph with a 246-pixel-high
  dark bordered `ScrollViewer` containing an `ItemsControl`. Each row uses a
  `102,*` two-column grid, muted label column, light value column, wrapping,
  and horizontal separators.

## Verification

- `WorkflowTests` cover cached fast-preview rows, formatted counts/lengths,
  cache-hit metadata, and saved-plan G-code/motion metadata.
- Debug and Release suites: **458/458 passed**.
- Debug and Release builds completed with 0 warnings and 0 errors.
- Live Release inspection confirmed the Plan Status card renders the table
  columns inside its own vertical scrollbar, showing result/backend/mode/
  elapsed/output/preview/compensation rows first with geometry rows available
  by scrolling.

## Struggles and rejected approaches

- Replacing `PlanSummary` itself was rejected because other UI surfaces and
  diagnostics still consume the complete string.
- Using a single selectable text block was rejected because it would not solve
  the scanability problem or provide a stable two-column comparison.
- Hiding rows outside the first viewport was rejected; the entire result stays
  available through the inner scrollbar, and unrecognized output falls back to
  a visible wrapped row.

## Risks and follow-up

- Native planner metrics are parsed from its established human-readable output
  contract. Adding fields to that output does not break the table because
  unrecognized output falls back to the full `Planner output` row; future new
  fields can be promoted to dedicated rows here.
- The left **Motion Output** card still retains the compact `PlanSummary`
  paragraph. If desired, it can reuse the same row collection later.

## Files

- `v2/src/ConverterV2.Host/ViewModels/PlanSummaryRow.cs`: two-column row model.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: structured result rows,
  formatting, cache state, and planner output parsing.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: bounded scrollable Plan Status
  table.
- `v2/tests/ConverterV2.Tests/WorkflowTests.cs`: preview/save table-row tests.
- `software/README.md`, `v2/README.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and evidence.
