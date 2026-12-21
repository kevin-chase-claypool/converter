---
id: WSW-20261221-010
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/Controls/SplitActionMenu.xaml
  - v2/src/ConverterV2.Host/Controls/SplitActionMenu.xaml.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/WorkflowTests.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - prepare
  - layout
  - process-settings
  - feature-settings
  - header-actions
  - dropdown
  - preview
  - plan-gcode
  - send
  - migration-catalog
related:
  - WSW-20261221-001
  - WSW-20261221-002
  - WSW-20261221-009
  - docs/architecture/CONVERTER_V2_WORKFLOW.md
---

# Separate Prepare process/feature panels and add header action menus

## Summary

Converter V2 Prepare now puts **Process settings** in the left panel and
**Feature settings** in the right panel. The visible migration list is removed
while its catalog remains tracked internally, and the feature selector offers
only the available Convert and CMYK tools.

The upper-right planner/authority text block is replaced by two Orca-style
split action menus:

- **Preview**, with **Plan G-code** in its dropdown.
- **Send to printer**, with **Send and print** in its dropdown.

The menus remain available across Prepare, Preview, and Device. The duplicate
device send dropdown is removed; Device retains connection, diagnostics,
controller settings, and **Start print** for an already uploaded Ready job.

## Reason

The operator wanted the V1 distinction between process and feature controls to
survive in V2, without exposing the internal migration inventory as product UI.
The legacy placement also mixed Convert process controls into the feature
panel, kept source selection in the process panel, and left multiple Preview,
Plan G-code, and send actions in different regions.

The requested endpoint was an OrcaSlicer-like header: output actions together
in one dropdown and device actions together in the adjacent dropdown.

## Implementation

- `SplitActionMenu` is a reusable WPF control with a primary action and a
  two-option dark popup. The main body executes the first action; the chevron
  exposes both actions with command-driven enabled states and tooltips.
- `MainViewModel` adds guarded header commands for the active feature:
  `PreviewActionCommand` routes Convert to the fast motion preview and CMYK to
  screen preview; `PlanGcodeActionCommand` routes Convert to authoritative
  planning and CMYK to four-ink G-code generation.
- `SendToPrinterCommand` and `SendAndPrintCommand` set the existing upload-only
  or upload-and-print intent before invoking the existing guarded send command.
  They do not bypass sender authentication, planned-job/manifest checks,
  fresh-preflight checks, or hardware-authority requirements.
- `AvailablePreparationTools` exposes only Convert and CMYK to the selector.
  `PreparationTools`, `MigrationFeatures`, `FeatureMigrationCatalog`, and their
  parity coverage remain intact internally.
- Convert Prepare keeps the typed profile/fingerprint, planning backend and
  motion-authority summary, pen width, reset control, and full grouped Convert
  editor on the left. Source artwork moves to the right feature panel.
- CMYK Prepare keeps publication scope/status and export cancellation in the
  left process panel. Source image selection, screen visibility, feature
  controls, advanced controls, and presets remain in the right feature panel.
- The bottom-center viewport action is now **Cancel preview**, shown only while
  Convert or CMYK preview work is active. Persistent Preview and Plan G-code
  entry points live in the header menu.

## Verification

- `dotnet test ConverterV2.slnx --no-restore -c Debug`: **453/453 passed**.
- `WorkflowTests` cover feature-aware header Preview/Plan dispatch, disabling
  actions while work is active, available-only feature selection, and retention
  of the full internal migration catalog.
- `SenderMainViewModelTests` cover header upload-only and upload-and-print
  intent dispatch plus the hardware-authority gate that keeps Send and print
  disabled while allowing Send to printer.
- Release build completed with **0 warnings, 0 errors**; the Release test run
  was also required to pass **453/453**.
- Live Release WPF inspection confirmed the upper-right split menus, aligned
  dark popup styling, Convert/CMYK-only selector, Process-left/Feature-right
  Prepare layout, disabled send actions without a planned job/authenticated
  sender, and removal of the duplicate Device send dropdown.
- Interactive checks executed **Preview** and **Plan G-code** directly from the
  dropdown. Preview completed in `0.02 s`, opened Motion Review, and showed the
  projected print time; Plan G-code opened the expected save dialog, which was
  cancelled without writing a file. Actual Send and print was intentionally not
  executed against hardware; its guarded command dispatch is covered in tests.

## Struggles and rejected approaches

- The first live dropdown implementation closed its popup synchronously from
  the menu item's `Click` handler. That detached the popup visual tree before
  WPF completed command dispatch, so selecting Preview closed the menu without
  running the action. Deferring popup closure with `Dispatcher.BeginInvoke`
  fixed both menu commands; live Preview and Plan G-code checks then passed.
- Binding the dropdown directly to only the Convert commands was rejected
  because CMYK uses preview/export commands owned by `CmykWorkspaceViewModel`.
  Feature-aware wrapper commands keep enablement and dispatch testable in
  `MainViewModel` without duplicating CMYK logic.
- Removing the internal migration catalog was rejected because it remains the
  in-repository migration inventory and parity reference. Only its visible UI
  and selector entries were removed.
- Replacing the Device connection and diagnostics panel with the header menu
  was rejected. Only the duplicate send selector/button moved to the header.

## Risks and follow-up

- The header send menu was live-verified only in its disabled state because no
  planned job and authenticated sender were present. Its command routing and
  authority gates pass unit tests, and the pre-existing sender integration path
  is unchanged, but an end-to-end hardware send was not performed in this
  session.
- `MainWindow.xaml` remains a large single view. Extracting the Prepare process
  and feature panels into separate views is worthwhile when those panels next
  need substantial independent work; this change stayed scoped to the layout
  and action controls.

## Files

- `v2/src/ConverterV2.Host/Controls/SplitActionMenu.xaml` and `.xaml.cs`:
  reusable dark split action menu and deferred popup close behavior.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and
  `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: header actions,
  Process/Feature Prepare layout, available-only feature selector, and
  consolidated preview/send entry points.
- `v2/tests/ConverterV2.Tests/WorkflowTests.cs` and
  `v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs`: dispatch and gating
  regressions.
- `software/README.md`, `v2/README.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and session evidence.
