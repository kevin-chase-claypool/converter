---
id: WSW-20261217-002
date: 2026-12-17
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - device-actions
  - workflow-selection
  - single-gcode
  - cmyk
  - work-queue
related:
  - WSW-20261217-001
  - software/README.md
  - v2/README.md
---

# Make Device upload actions workflow-specific

## Summary

The Converter V2 Device stage now shows the upload action that matches the
selected preparation workflow. The Convert workflow exposes only single
G-code actions, while the CMYK workflow exposes only the four-program
Y → C → M → K package upload.

## Reason

Both upload paths were previously displayed together and their commands were
gated independently. After preparing one workflow, an older result from the
other workflow could leave an irrelevant or misleading action available. A
single-pen job produces one G-code file, whereas a CMYK job is one physical
result composed of four programs and must enter the sender as one package.

## Implementation

- `MainViewModel` now derives `IsSingleArtworkWorkflow` and `IsCmykWorkflow`
  from `SelectedPreparationTool`, independent of whether the user is currently
  on Prepare, Preview, or Device.
- Single upload, upload-and-start, and start-print commands require the Convert
  workflow. CMYK package upload requires the CMYK workflow. Hidden actions
  therefore cannot execute from a stale result produced by the other workflow.
- At this milestone, Device rendered two mutually exclusive action groups. Convert showed
  **Upload single G-code**, upload-and-start, and Start print with its safety
  explanation. CMYK showed **Upload CMYK package · Y → C → M → K**, package
  status, and the work-queue explanation. `WSW-20261217-003` later consolidated
  the send controls into one **Upload only / Upload and print** dropdown; the
  workflow isolation and command predicates remain in force.
- The Device gate summary follows the selected workflow. Convert retains the
  existing single-job authority gate; CMYK reports whether a passed export and
  authenticated sender are ready for package upload and keeps machine start
  under the sender safety/completion boundary.
- Window event handlers recheck the workflow-specific command gates so they
  cannot start a single-file operation with a stale CMYK selection or vice
  versa.

## Verification

- `dotnet build ConverterV2.slnx --no-restore`: succeeded with 0 warnings and
  0 errors.
- `dotnet test --solution ConverterV2.slnx --no-build -c Debug`: **417/417**
  passed. The new ViewModel test prepares both artifacts, verifies only the
  selected workflow's actions are enabled, switches between Convert and CMYK,
  and confirms ready single-job Start Print is blocked while CMYK is selected.
- `git diff --check`: passed.

## Struggles and rejected approaches

- Hiding the buttons alone was rejected because the view model still saw both
  artifacts and could keep hidden commands enabled. Command predicates now
  include the selected workflow as their first gate.
- Keeping the single upload action visible in CMYK mode was rejected because
  one CMYK channel is not an independent print task; all four programs must
  remain one ordered sender package.

## Risks and follow-up

- Future preparation tools must declare whether they produce one G-code
  program or a multi-program package before adding Device upload actions.
  The current explicit mapping covers the two available workflows.
- No sender API or persistence format changed; the existing package endpoint
  and Y → C → M → K ordering remain authoritative.

## Files

- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: workflow-derived
  visibility, command gating, and workflow-specific gate summaries.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: mutually exclusive Convert and
  CMYK Device action groups.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: handler guards use
  workflow-specific command state.
- `v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs`: workflow switching
  and stale-artifact isolation coverage.
- `software/README.md` and `v2/README.md`: current Device-stage behavior.
- `docs/project/ENGINEERING_LOG.md`: follow-up decision and updated suite
  result.
