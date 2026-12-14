---
id: WSW-20261214-011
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
  - settings
  - persistence
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - presets
  - settings-round-trip
  - physical-validation-pending
related:
  - ADR-036
  - ADR-063
  - ADR-064
  - ADR-065
  - ADR-066
  - ADR-067
  - WSW-20261214-009
  - WSW-20261214-010
---

# Add versioned CMYK workspace presets

## Summary

The Converter V2 **CMYK** workspace can now save and load complete recipes as
strict, versioned JSON presets. A preset captures page, screen, motion,
image-preparation, separation, and registration settings without binding to
the current source image.

## Reason

All workspace tuning previously vanished on restart, and switching images
required re-entering the full CMYK recipe. The generic planner profile does
not own CMYK-specific controls, so using it would split configuration across
two incompatible formats.

## Implementation

- Added `CmykWorkspacePreset` schema version `1` and
  `CmykWorkspacePresetService` with camel-case JSON, snake-case enums,
  unknown-member rejection, a 1 MiB load bound, full settings validation, and
  sibling temporary-file replacement on save.
- Restricted loaded presets to the eleven desktop screen styles and validated
  all nested image, separation, registration, media, and offset bounds before
  any UI state changes.
- Added a focused preset partial to `CmykWorkspaceViewModel`: no-image
  capture, one-pass apply, preview-request suppression during bulk updates,
  single final preview refresh when an image is present, stale-result clearing,
  and busy-state command gating.
- Added **Load preset...** and **Save preset...** commands to the CMYK source
  card with file-dialog filters for `*.cmyk-preset.json`.
- Kept source image/path, source/screened toggle, ink visibility toggles, and
  any controller or sender authority outside the preset contract.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `292/292` passed.
- Tests round-trip the full typed workspace record, verify schema/name/enum
  serialization, and reject future versions, legacy screen styles, invalid
  offsets, and malformed JSON.
- View-model tests capture a preset without an image, apply it to another
  workspace with one preview regeneration while preserving the image, clear a
  stale export result, and verify busy-state command gating.
- Interactive WPF inspection saved page width `180 mm` and screen spacing
  `2.4 mm` with no image selected, changed both controls, then loaded the
  preset and confirmed both values and the loaded-preset status were restored.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Flattening CMYK state into the generic planner profile was rejected because
  those fields have different ownership, defaults, and desktop-only
  availability rules.
- Applying a JSON document directly into the view model was rejected. A
  malformed or out-of-range preset would partially mutate controls; validation
  now completes before any state changes.
- Saving the source path or image bytes was rejected. Presets are reusable
  recipes, not artwork packages.

## Risks and follow-up

- Schema versioning currently supports version `1` only; future field changes
  must add an explicit migration path.
- Preview visibility toggles remain session preferences and are intentionally
  not persisted.
- Measured-offset import, export progress/cancellation, custom ink profiles,
  sharpening/k-only cleanup, ICC management, and physical four-pen overlay
  validation remain open.

## Files

- `v2/src/ConverterV2.Host/Services/CmykWorkspacePresetService.cs`: schema,
  strict JSON validation, atomic save, and load.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs`:
  no-image capture, complete apply, status, and preset commands.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: reusable
  settings-construction core, preview suppression hook, and command state.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: load/save buttons,
  dialogs, validation handling, and status updates.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: visible capability
  status.
- `v2/tests/ConverterV2.Tests/CmykWorkspacePresetTests.cs`: round-trip,
  validation, apply, no-image, and gating coverage.
- `docs/decisions/ADR-067-versioned-cmyk-workspace-presets.md`: decision.
- Workflow, roadmap, README, software, test-plan, documentation-map, and
  engineering-log updates.
