---
id: WSW-20261222-007
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Planning/TransientGcodePlanner.cs
  - v2/src/ConverterV2.Planning/MotionPreviewPlanner.cs
  - v2/src/ConverterV2.Sender.Client/SenderClientContracts.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/MotionPreviewPlannerTests.cs
  - v2/tests/ConverterV2.Tests/SenderApiClientTests.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
  - v2/tests/ConverterV2.Tests/WorkflowTests.cs
tags:
  - converter-v2
  - workflow
  - slice
  - gcode
  - sender
  - upload
  - in-memory
  - orcaslicer
  - no-save
related:
  - ADR-107
  - ADR-103
  - WSW-20261221-010
---

# Slice Converter V2 directly for sending without saving G-code

## Summary

Converter V2 Convert now follows the OrcaSlicer-style two-click flow:
**Slice plate**, then **Send to printer** or **Send and print**. Slicing uses
the authoritative native/Python output but keeps exact executable G-code in
memory and shows the motion preview without opening a save dialog.

**Export G-code...** remains in Motion Review when the operator deliberately
wants a retained local `.gcode` file. It is no longer part of the send path.

## Reason

The prior **Plan G-code** action required choosing a computer location and
writing a file before either send action became available. That made a normal
print look like an export task and differed from OrcaSlicer, where slicing
produces an internal job that can be sent directly.

## Implementation

- `TransientGcodePlanner` shares the backend's isolated temporary
  output/readback/removal sequence with exact preview. It retains strict UTF-8
  executable G-code and the shared `MotionProgram`, clears the temporary path
  from the result, and removes the directory before returning.
- Convert's upper split action is **Slice plate** with **Preview only** in its
  dropdown. Slicing records `HasTransientSlice`, reports “Held in memory for
  sending; no G-code file was saved,” and leaves `HasPlannedJob` and `GcodePath`
  empty.
- `SenderJobUploadPlan.FromGCode` performs the same strict UTF-8 byte count,
  SHA-256, profile, duration, and idempotency handling as `FromFileAsync`.
  Upload no longer reopens a local file for a memory-only slice.
- Upload eligibility requires a slice or retained export plus the current
  planner-settings fingerprint, authenticated sender, and matching profile.
  Source replacement or a fingerprint change invalidates the old slice. An
  in-flight completion checked against stale settings is not uploadable.
- The header's send commands, sender validation/Preflight/owner lease, and
  hardware/fresh-safety Start gates are unchanged. CMYK retains its audited
  four-program package path.

## Verification

- Debug build: **0 warnings, 0 errors**.
- Debug tests: **499/499 passed**.
- Release build: **0 warnings, 0 errors**; Release tests: **499/499 passed**.
- New tests cover transient exact text/readback and temporary-file removal,
  direct in-memory sender upload identity, no-save upload eligibility, settings
  invalidation, and rejection of stale in-flight slice results.
- A live Debug WPF smoke check on `sample.svg` executed **Slice plate** from
  the header. The app moved directly to Motion Review with **Slice ready**,
  “Held in memory for sending; no G-code file was saved,” an optional **Export
  G-code...** button, and no save dialog. **Send to printer** remained disabled
  because no authenticated sender was connected, as required by the existing
  gate.
- The normal in-place Release build first failed at the Host copy step because
  the already-running Release app (`ConverterV2.Host`, PID 33664) held its
  binaries. That user process was left untouched. An isolated Release build
  succeeded, and an in-repository ignored artifacts path was used for the full
  Release test run. Two process tests initially derived the service output
  layout from the artifacts path; a temporary untracked `bin` junction let them
  resolve the unchanged Release Sender.Service build, after which all 499
  Release tests passed.

## Struggles and rejected approaches

- Writing a hidden persistent copy under application data was rejected: it
  would still make send depend on a retained computer file and blur the
  difference between an internal job and an export.
- Reusing `HasPlannedJob` for memory-only output was rejected because the
  current-state contract defines a Planned job as a saved file. A separate
  transient state keeps status, path display, and sender ownership honest.
- Making Send automatically re-slice was rejected for this change because
  OrcaSlicer exposes an explicit Slice step and the current split-action layout
  can mirror it directly. Automatic re-slicing can be evaluated separately if
  operator evidence shows the explicit Slice click is still unwanted.
- The first isolated Release test attempt placed artifacts under the user
  temp directory. Fixture-dependent tests correctly rejected that location
  because they could not find the repository root; rerunning from ignored
  in-repo artifacts fixed the location without changing product code.

## Risks and follow-up

- No authenticated sender was available for this smoke check, so the live
  evidence stops at the upload gate. The final network upload uses the
  tested in-memory plan constructor and existing sender actions, but a real
  authenticated no-save send remains to be exercised with the Pi sender.
- An in-memory slice is intentionally session-only. Closing Converter V2 or
  changing source/settings requires slicing again; use **Export G-code...**
  when retained output is required.
- Sending retains up to the existing 8 MiB sender limit in managed memory.
  Measured memory pressure on the largest artwork has not been recorded.

## Files

- `v2/src/ConverterV2.Planning/TransientGcodePlanner.cs` and
  `MotionPreviewPlanner.cs`: shared exact temporary-output/readback/removal
  path and retained in-memory executable result.
- `v2/src/ConverterV2.Sender.Client/SenderClientContracts.cs`: upload plans
  from strict UTF-8 text without a file.
- `v2/src/ConverterV2.Host/MainWindow.xaml`, `MainWindow.xaml.cs`,
  `ViewModels/MainViewModel.cs`, and
  `Views/ConvertSettingsView.xaml`: Slice plate, Preview only, optional Export,
  memory-only upload, and fingerprint invalidation.
- `v2/tests/ConverterV2.Tests/MotionPreviewPlannerTests.cs`,
  `SenderApiClientTests.cs`, `SenderMainViewModelTests.cs`, and
  `WorkflowTests.cs`: regression coverage.
- `v2/README.md`, `v2/src/ConverterV2.Sender.Client/README.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`,
  `docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`,
  `docs/architecture/CONVERTER_V2_SETTINGS_PROFILES.md`,
  `docs/decisions/ADR-107-transient-slice-for-direct-send.md`,
  `docs/project/ROADMAP.md`, and `docs/project/ENGINEERING_LOG.md`: current
  behavior, decision, status, and evidence.
