---
id: WSW-20261221-001
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Planning/MotionPreviewPlanner.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs
  - v2/tests/ConverterV2.Tests/MotionPreviewPlannerTests.cs
  - v2/tests/ConverterV2.Tests/WorkflowTests.cs
tags:
  - converter-v2
  - preview
  - planned-motion
  - gcode-readback
  - workflow
  - temporary-output
  - motion-authority
related:
  - WSW-20261213-011
  - docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md
---

# Preview Converter V2 motion without saving G-code

## Summary

Converter V2's single-artwork **Preview** button now builds and plays the
converted motion immediately. It does not ask for an output path, create a
`.gcode` file the operator must keep, or turn the result into a Planned job.
**Plan G-code...** remains the separate save action.

## Reason

The owner loaded an SVG and expected to inspect the converted preview without
first planning and naming a G-code output. Live inspection confirmed that the
53,098-vertex artwork was loaded, but the old Preview button only refreshed the
source SVG scene. Planned-motion playback existed only after a successful
saved plan, and the playback controls were in Prepare rather than the Preview
stage reached after planning. An artwork review must not require producing a
device-uploadable job to inspect the path.

## Implementation

- `MotionPreviewPlanner` runs the same native/Python capability-routed backend
  as planning, writing only to a unique directory beneath the OS temporary
  path. It reads that G-code through `GCodeMotionReader`, reconstructs the
  shared `MotionProgram`, replaces the temporary path in backend output, and
  removes the directory before returning the program.
- Single-artwork Preview has its own command, progress, cancellation, ready,
  and failure state. It does not set `HasPlannedJob`, populate `GcodePath`, or
  satisfy the sender's upload gate. Planning still records those fields and
  retains its selected output file.
- Playback controls now live in the Preview stage where successful Preview or
  Plan G-code work arrives. Playback initialization resets the view directly
  to machine origin so the complete bed and pending path are visible before
  Play is pressed.
- CMYK's live four-ink screen Preview is unchanged. The existing Plan G-code
  workflow and saved-G-code readback remain unchanged.

## Verification

- The new regression first failed at the missing `MotionPreviewPlanner` and
  ViewModel preview API, then passed after implementation.
- `dotnet test ConverterV2.slnx --no-restore -c Debug`: **433/433 passed**, no
  failures or skips.
- Release build: **0 warnings, 0 errors**.
- `dotnet test ConverterV2.slnx --no-build --no-restore -c Release`:
  **433/433 passed**, no failures or skips.
- Live Release validation with `plotropolis-1908.svg` (`8,738` GPU paths;
  `53,098` vertices): Preview used the documented Python fallback, generated
  `27,056` lines / `856.0 KB` in `6.5 s`, reconstructed `2,192` contours,
  reset to center `0.0, 0.0 mm` at zoom `142%`, enabled Play and Restart, and
  reported “Preview only; no G-code file was saved.” The temporary path was
  redacted and no preview directory remained under the OS temp path.
- Play moved current position from zero to `X -8.66 | Y -5.04 | A 0.00` with
  a nonzero progress value. The application still reported no Planned job,
  kept upload locked, and did not expose the preview as `GcodePath`.

## Struggles and rejected approaches

- Reusing `SetPlanResult` for Preview was rejected because success there
  necessarily records a Planned job and output path, which would incorrectly
  make preview-only motion upload-eligible.
- Adding an in-memory output mode to every planner backend was not required.
  Native and Python planners already share precise executable G-code emission;
  temporary output plus the established readback keeps Preview identical to
  what Plan would save without widening the backend interface.
- Merely relabeling Plan G-code as Preview was rejected because it would keep
  the filesystem dialog and retained artifact that prompted the workflow fix.

## Risks and follow-up

- Preview performs real planning and can take as long as Plan G-code for large
  artwork. Progress and Cancel apply to that work; a 53k-vertex fallback case
  completed in about 6.5 s on this host.
- Temporary deletion is best-effort, as with other generated temporary
  settings. An external process holding the preview file could leave an
  orphan under `%TEMP%\ConverterV2`; it is never recorded as a Planned job.
- Preview-only motion remains non-authoritative and cannot be uploaded or
  started. Physical execution still requires the explicit saved-plan and
  sender/controller safety gates.

## Files

- `v2/src/ConverterV2.Planning/MotionPreviewPlanner.cs`: temporary planning,
  readback, path redaction, and cleanup.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `MainWindow.xaml.cs`:
  single-artwork motion preview, cancellation, playback loading, Preview-stage
  controls, and viewport reset.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: separate preview and
  saved-plan state.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: updated preview
  description.
- `v2/tests/ConverterV2.Tests/MotionPreviewPlannerTests.cs` and
  `WorkflowTests.cs`: cleanup, redaction, readback, command, and state
  regressions.
- `v2/README.md`, `software/README.md`,
  `docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`, and
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`: current behavior and evidence.
