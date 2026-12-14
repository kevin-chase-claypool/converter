---
id: WSW-20261214-012
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - workflow
  - navigation
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - workflow
  - cmyk
  - preparation-tools
  - preview
  - tests
related:
  - ADR-020
  - ADR-038
  - ADR-063
  - ADR-068
  - WSW-20261213-011
  - WSW-20261214-011
---

# Move CMYK into Prepare feature selection

## Summary

The Converter V2 top bar now contains only **Prepare**, **Preview**, and
**Device**. CMYK is selectable in a new **Converter feature** list inside
Prepare alongside Convert, Picture2Plotter, Plotterfun, and the remaining
planned generator families.

## Reason

CMYK is a tool that transforms an image, not a lifecycle stage. Giving it a
top-level tab placed it beside Prepare and Preview and hid the fact that the
Preview stage is always available for saved-job review and playback.

## Implementation

- Removed `Cmyk` from `WorkflowStage` and added a separate
  `PreparationToolKind`/`PreparationToolChoice` model.
- Added `PreparationToolCatalog` with available Convert and CMYK tools plus
  disabled planned entries for Picture2Plotter, Plotterfun, and the remaining
  generator migration surface.
- Added `SelectedPreparationTool` and `IsSingleArtworkStage`/`IsCmykStage`
  derived state to `MainViewModel`; `OpenCmykCommand` now selects CMYK while
  keeping the stage at Prepare.
- Added a **Converter feature** dropdown to the top of the Prepare settings
  pane with status text, descriptions, disabled planned rows, and a
  `WORKFLOW / Prepare / CMYK` breadcrumb.
- Updated scene-change handling to react to `IsCmykStage`, so switching
  between Convert and CMYK updates the shared viewport without changing
  workflow stage.
- Added an explicit completed planned-motion playback item to the roadmap's
  Preview section and retained full preview/renderer fidelity as the open
  Preview task.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `294/294` passed.
- Tests assert the three-stage workflow enum, CMYK opening inside Prepare,
  preserved tool selection across Preview/Prepare navigation, rejection of
  planned tool selection, and the available/planned catalog entries.
- Interactive WPF inspection confirmed the three top tabs, available Convert
  and CMYK entries, disabled Picture2Plotter/Plotterfun/future tools, the
  Prepare/CMYK breadcrumb, and CMYK preservation across a Preview round-trip.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Leaving CMYK as a hidden alias of the Prepare tab without a feature selector
  was rejected; it would remove navigation visibility without giving CMYK a
  clear home beside other tools.
- Making planned generator names selectable was rejected because they do not
  yet have Converter V2 implementations. They are visible, disabled, and
  labeled with migration status.
- Moving the live four-ink preview into the Preview stage was rejected; the
  screen preview belongs to CMYK preparation, while Preview remains saved
  G-code playback and validation.

## Risks and follow-up

- The planned tool list is descriptive only. Implementing any of those tools
  must add a real typed host/planner path and change its status from Planned.
- `Picture2Plotter` remains an external four-layer SVG workflow rather than a
  built-in Converter V2 tool.
- Measured-offset import, export progress/cancellation, custom ink profiles,
  sharpening/k-only cleanup, ICC management, and physical four-pen overlay
  remain open.

## Files

- `v2/src/ConverterV2.Workflow/WorkflowStage.cs`: remove CMYK from stages.
- `v2/src/ConverterV2.Workflow/PreparationToolCatalog.cs`: available/planned
  preparation-tool catalog.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: separate tool and
  stage state, navigation, and derived visibility.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: three-tab top bar and Converter
  feature selector.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: scene updates from
  `IsCmykStage` transitions.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: user-facing status
  copy.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs` and `WorkflowTests.cs`:
  navigation and catalog coverage.
- `docs/decisions/ADR-068-workflow-stages-and-preparation-tools.md`: decision.
- Roadmap, workflow, software/V2 README, test-plan, shared-A, native-slice,
  documentation-map, and engineering-log updates.
