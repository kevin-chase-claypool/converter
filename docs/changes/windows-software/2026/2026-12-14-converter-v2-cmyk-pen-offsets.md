---
id: WSW-20261214-010
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - native-planner
  - cmyk
  - registration
  - preview
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - pen-offsets
  - registration
  - opengl-preview
  - physical-validation-pending
related:
  - ADR-016
  - ADR-052
  - ADR-056
  - ADR-062
  - ADR-064
  - ADR-065
  - ADR-066
  - WSW-20261214-008
  - WSW-20261214-009
---

# Add native CMYK per-ink pen offsets

## Summary

The Converter V2 **CMYK** workspace now exposes four paper-space XY pen
offsets. Each correction moves that ink's artwork marks and registration
crosses in both the live preview and the published native G-code programs.

## Reason

The native generators and registration auditor already supported absolute
per-ink offsets, but the desktop workspace fixed every offset at zero. An
operator who measured physical misalignment could not enter a correction or
review its effect before exporting the set.

## Implementation

- Added nested `CmykWorkspaceRegistrationSettings` with one
  `CmykWorkspacePenOffset` for each C/M/Y/K ink and a shared +/-20 mm bound.
- Added `CmykWorkspaceRegistrationSettings` to the common workspace settings
  and mapped it into `PenOffsetsMm` for both fixed-angle and shared rotating-A
  generators.
- Centralized finite pair validation and defensive copies in
  `CmykPenOffsets`, reused by both generators and the preview generator.
- Updated `CmykScreenPreviewGenerator` to translate both screened marks and
  registration-cross arms by each channel's configured offset.
- Added a compact four-row WPF expander with X/Y fields, ink colors, and
  paper-space direction guidance. Every edit debounces into a preview refresh;
  out-of-range values restore the source raster with a validation message.
- Kept offsets as operator-entered corrections only. No sender, controller,
  P100 registration, or machine-measurement authority was added.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `288/288` passed.
- Focused tests map all eight offset fields, reject out-of-range values, and
  verify every preview mark and registration-cross point translates by the
  exact per-channel offset.
- Fixed-angle and shared-A export tests confirm the mapped cyan offset appears
  in the emitted registration evidence.
- Interactive WPF inspection with `001-leaf-1.png`: a `+5 mm` cyan X offset
  visibly moved cyan marks and cyan registration crosses relative to the other
  inks; `+21 mm` restored the source image with the expected message.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Applying offsets only in the preview or only in G-code was rejected. It
  would make correction review differ from output and defeat the purpose of
  the overlay preview.
- Duplicating offset validation in fixed and shared generators was avoided by
  extracting `CmykPenOffsets` and reusing it from preview and both generators.
- Automatically deriving corrections from an image or scan was not attempted;
  measured-offset import belongs to a separate calibration workflow.

## Risks and follow-up

- The preview includes paper-space pen offsets and registration crosses, but
  remains a bounded screen-space projection without final bed-rotation or
  compensation transforms.
- Persisted preset round-trip, export progress/cancellation, a measured-offset
  helper, custom ink profiles, sharpening/k-only cleanup, ICC management, and
  physical four-pen overlay validation remain open.
- Offsets are bounded to +/-20 mm and do not replace the native reach checks;
  an otherwise valid offset can still cause generation to reject a point
  outside the configured plan envelope.

## Files

- `v2/src/ConverterV2.Host/Services/CmykWorkspaceRegistrationSettings.cs`:
  typed per-ink offset records and shared bound.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: workspace
  offset validation and mapping into fixed/shared options.
- `v2/src/ConverterV2.NativePlanning/CmykPenOffsets.cs`: shared validation and
  defensive offset resolution.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`,
  `CmykSharedAGCodeGenerator.cs`, and `CmykScreenPreviewGenerator.cs`: consume
  one offset interpretation; preview translates marks and crosses.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.RegistrationControls.cs`:
  offset state, validation, and preview-refresh handlers.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: attaches
  registration settings to the common workspace settings.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: per-ink registration control
  expander.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: visible capability
  status.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`: offset mapping, bounds,
  preview translation, and export propagation coverage.
- `docs/decisions/ADR-066-native-cmyk-per-ink-pen-offsets.md`: decision.
- Workflow, fixed/shared-A, roadmap, README, software, test-plan,
  documentation-map, and engineering-log updates.
