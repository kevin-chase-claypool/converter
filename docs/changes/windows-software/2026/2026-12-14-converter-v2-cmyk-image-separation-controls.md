---
id: WSW-20261214-009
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
  - image-preparation
  - separation
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - image-tuning
  - separation
  - opengl-preview
  - physical-validation-pending
related:
  - ADR-053
  - ADR-054
  - ADR-063
  - ADR-064
  - ADR-065
  - WSW-20261214-007
  - WSW-20261214-008
---

# Expose native CMYK image and separation controls

## Summary

The Converter V2 **CMYK** workspace now exposes native image tone and
separation controls. Operators can tune auto levels, saturation, contrast,
brightness, GCR, gamma, ink weights, total ink limit, and solver iterations,
with the four-ink live preview updating from the same preparation path used by
export.

## Reason

The native engine already supported those controls, but the desktop workflow
fixed them at production defaults. That left operators unable to correct tonal
range, adjust color weight, or trade black generation against total ink before
running a four-program export.

## Implementation

- Added `CmykWorkspaceImageSettings` and `CmykWorkspaceSeparationSettings` as
  nested typed settings attached to `CmykWorkspaceSettings`.
- Added bounded, finite validation for auto-level clip, saturation, contrast,
  brightness, GCR, gamma, C/M/Y/K weights, total ink limit, and 1-32 solver
  iterations.
- Mapped the typed controls directly into `CmykImagePreparationOptions` and
  `CmykSeparationOptions` through one export-service helper used by preview
  and export.
- Added a dedicated WPF expander with tone and separation sections. The
  auto-level clip field is disabled when auto levels are unchecked, and every
  edit schedules the existing debounced/cancellable preview refresh.
- Added a focused partial view-model file for image-control state, parsing,
  validation, and change handlers to keep the main workspace module bounded.
- Updated the visible migration catalog and current-state documentation to
  distinguish completed tone/separation controls from still-pending ink
  profiles, sharpening, k-only cleanup, and ICC work.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `287/287` passed.
- Focused tests map all defaults and non-default overrides into typed settings,
  reject invalid gamma and other bounded inputs, and compare non-default
  preview/export screen geometry with native preparation using explicit
  options.
- Interactive WPF inspection with `001-leaf-1.png` confirmed the expanded
  layout, brightness changed the preview from `46` to `48` marks, GCR changed
  it from `83` to `84` rows, and gamma `0.1` returned to the source image with
  the expected validation message.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Extending the flat positional `CmykWorkspaceSettings` constructor with
  thirteen more values would make the contract difficult to read and extend.
  The new controls use nested typed records with native defaults instead.
- Putting the new state and handlers in the already-large workspace view model
  was rejected in favor of a focused partial file.
- Client-side approximation of tone or separation was rejected. Both preview
  and export call the existing native preparation and separator.

## Risks and follow-up

- The controls do not expose custom per-ink transmittance profiles, sharpening,
  k-only neutral cleanup, or ICC management because the native preparation
  path does not yet implement the full legacy coverage.
- Image and separation values remain session state; persisted preset
  round-trip is still open.
- The preview remains capped at 256 pixels, 5,000 screen marks per ink, and
  `0.75 mm` spacing while export uses exact settings.
- Physical four-pen overlay validation after one `G65 P113` registration is
  still pending.

## Files

- `v2/src/ConverterV2.Host/Services/CmykWorkspaceImageSettings.cs`: nested
  native-default image and separation records.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: typed
  validation and native preparation option mapping.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.ImageControls.cs`:
  bounded profile fields, parsing, validation, and live-preview handlers.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: attaches the
  image settings to the common workspace settings.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: image-preparation and separation
  controls.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: visible capability
  status.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`: mapping, validation, and
  preview/export parity coverage.
- `docs/decisions/ADR-065-native-cmyk-image-separation-controls.md`: decision.
- Workflow, separation, roadmap, README, software, test-plan,
  documentation-map, and engineering-log updates.
