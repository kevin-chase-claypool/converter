---
id: WSW-20261214-007
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - cmyk
  - export
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - export
  - shared-a
  - physical-validation-pending
related:
  - ADR-016
  - ADR-020
  - ADR-056
  - ADR-061
  - ADR-062
  - ADR-063
---

# Add native CMYK export to the Converter V2 GUI

## Summary

Converter V2 now has a dedicated **CMYK** desktop stage. An operator can choose
an image, preview it, select a native screen and motion mode, edit the core
page and screen controls, publish four audited G-code programs plus the set
manifest, and open the output folder.

## Reason

The completed native CMYK backend was reachable only through tests and code
APIs. That prevented an operator from producing the exact four-file set needed
for the pending physical overlay validation.

## Implementation

- Added `WorkflowStage.Cmyk` and a four-stage navigation order:
  Prepare, CMYK, Preview, Device.
- Added `CmykWorkspaceViewModel` with source selection, eleven production
  screen choices, shared rotating-A/fixed-angle selection, row-locked
  compensation gating, page/margin/spacing/pen/resolution/seed fields, command
  gating, and publication state.
- Production Wave styles automatically force fixed parked angles and restore
  shared rotating-A when an ordinary screen is selected again.
- Added `CmykWorkspaceExportService` to prepare the image, derive the manual
  shared-page profile, run the fixed-angle or shared-A native generator,
  publish through `CmykSetPublisher`, and return manifest/program identities.
- Added an in-memory source-image preview, background export, validation and
  failure dialogs, cancellation on window close, and output-folder navigation
  in the WPF host.
- Updated stale host copy from “Python authoritative” to the actual hybrid
  native/Python-fallback behavior and corrected the preview-stage playback
  description.
- Registered the workspace in the visible migration catalog.

## Verification

- Debug build: zero warnings and zero errors.
- Release build: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `279/279` passed.
- Workspace tests cover stage navigation, Wave fixed-angle enforcement,
  numeric validation, command gating, shared-A publication, fixed-angle Wave
  publication, cancellation, and manifest/output files.
- WPF runtime render self-test passed on AMD Radeon 880M, OpenGL 4.6, complete
  framebuffer, RGBA `31,199,235,255`, and `NoError`.
- Documentation indexes validate `676` change notes.

## Struggles and rejected approaches

- Showing a misleading four-ink stroke preview by reusing the single-colour
  SVG viewport was rejected. The first slice shows the source image and
  reports audited output; a real multi-ink screen preview needs its own GPU
  scene contract.
- Exposing every Python CMYK control immediately was rejected because the
  native backend does not yet preserve sharpening, k-only cleanup, advanced
  overdraw/solid controls, or per-ink tuning through this workspace. Hidden
  Python round-tripping would make the UI look more complete than it is.
- Running preparation and planning on the UI thread was rejected because tone
  preparation and four-channel planning are CPU-heavy.

## Risks and follow-up

- Advanced image preparation, separation, Wave parameters, dot/overdraw,
  crosshatch levels, per-ink offsets, and a live four-ink screen preview remain
  to be exposed.
- Export progress is a busy state rather than per-stage progress/cancellation.
- No export has yet been run on the physical plotter. One `G65 P113` and four
  un-registered passes on an unchanged sheet are still required.

## Files

- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: desktop
  export orchestration.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: editable
  workspace state, validation, and commands.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: CMYK stage layout,
  preview, dialogs, background export, and output-folder action.
- `v2/src/ConverterV2.Host/App.xaml`: dark field styles.
- `v2/src/ConverterV2.Workflow/WorkflowStage.cs` and
  `FeatureMigrationCatalog.cs`: stage/catalog updates.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`: view-model and export
  tests.
- `docs/decisions/ADR-063-native-cmyk-desktop-export-stage.md`: decision.
- Workflow, shared-A, test-plan, roadmap, software, V2, and engineering-log
  documentation.
