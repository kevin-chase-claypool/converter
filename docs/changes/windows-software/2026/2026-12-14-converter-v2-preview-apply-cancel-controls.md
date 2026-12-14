---
id: WSW-20261214-024
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - preview
  - tests
tags:
  - converter-v2
  - preview
  - cancel
  - single-artwork
  - cmyk
  - wpf
  - usability
  - tests
related:
  - ADR-020
  - ADR-038
  - ADR-068
  - ADR-080
---

# Add Preview and Cancel preview controls to the shared viewport

## Summary

The preview box now has **Preview** and **Cancel preview** controls at its
bottom center for both the single-pen Convert tool and CMYK. Preview applies
the currently open feature, and Cancel preview stops only preview work.

## Reason

Single-pen preview had no explicit apply/cancel action, while CMYK only
cancelled auto-preview implicitly and offered a separate export cancellation.
The operator requested consistent preview controls in the preview box for
either feature.

## Implementation

- Add bottom-center viewport action bars bound to the active feature:
  MainViewModel commands for single-pen and CmykWorkspaceViewModel commands for
  CMYK.
- MainViewModel gains `PreviewArtworkCommand` and
  `CancelArtworkPreviewCommand`. The host rebuilds the current SVG on a worker
  task, checks the cancellation token before publishing, and ignores cancelled
  results.
- CmykWorkspaceViewModel gains `PreviewCommand`, `CancelPreviewCommand`,
  `IsPreviewing`, and separate `CancelPreviewRequested`; the host cancels the
  debounce/generation token used by the shared CMYK preview.
- Keep auto updates and keep **Cancel export** separate from preview
  cancellation.

## Verification

- MainViewModel tests cover initial disabled state, Preview event emission,
  Cancel preview state, and completion.
- CMYK view-model tests cover automatic image preview, explicit Preview,
  Cancel preview, cancellation event emission, and ready state.
- Complete Debug and Release suites pass `346/346`.
- The WPF runtime render probe passes with the XAML action bars loaded.

## Struggles and rejected approaches

- Binding only the CMYK controls was rejected because the single-pen feature
  also needs Preview/Cancel in the same preview box.
- Reusing Cancel export was rejected because preview cancellation must not
  alter export transactions or output files.

## Risks and follow-up

- SVG parsing itself is synchronous inside the worker task; cancel prevents a
  stale result from being published after parsing completes.
- Future preparation tools must provide equivalent preview apply/cancel
  commands when enabled.

## Files

- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: single-artwork preview
  command state and events.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: CMYK Preview
  and Cancel preview commands/state.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: shared viewport action bars.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: cancellable preview handlers.
- `WorkflowTests.cs` and `CmykWorkspaceTests.cs`: command-state regressions.
