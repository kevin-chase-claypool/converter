---
id: WSW-20261214-018
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - native-planning
  - cmyk
  - image-preparation
  - preview
  - presets
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - native-planning
  - cmyk
  - sharpening
  - unsharp-mask
  - k-only
  - neutral-shadows
  - presets
  - tests
related:
  - ADR-053
  - ADR-065
  - ADR-074
  - ADR-075
---

# Port native CMYK sharpening and k-only neutral cleanup

## Summary

The native CMYK image pipeline now supports luminance-only unsharp masking and
post-separation black-only neutral-shadow cleanup. Both are exposed in the
workspace, persisted in presets, and remain off by default.

## Reason

Converter V1 used these filters to preserve small facial/edge detail before
screening and to move dark neutral CMY overlap into K. Converter V2 lacked both
operations, so those recipes could not be reproduced natively.

## Implementation

- Added a native sharpening step after auto-levels and before depth,
  saturation, contrast, brightness, and separation.
- Ported Pillow's 8-bit luminance quantization and three-pass fixed-point box
  Gaussian approximation, then added the signed luminance detail equally to
  all RGB channels before clamping.
- Added `CmykImageFilters.ApplyKOnlyNeutralShadows`, which composites the
  actual separated tones using nominal or measured transmittances, derives
  equivalent black coverage from rendered luminance, smooths darkness,
  chroma, and common CMY over the pen radius, applies soft shadow/neutrality/
  overlap gates, and transfers coverage from C/M/Y to K.
- Added workspace controls for sharpen enable, amount and radius, plus
  k-only enable, shadow start and color tolerance. Dependent fields disable
  when unchecked; k-only radius follows half the configured pen width.
- Added typed validation and mapping through `CmykWorkspaceExportService` to
  native preparation options.
- Added all fields to the image-preparation preset record with backward-
  compatible off defaults.
- Added Python-oracle tests for sharpening and k-only tone/depth parity,
  focused control/range/mapping coverage, and preset round-trip.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `317/317` passed twice.
- Sharpening and k-only tone arrays each match Python `prepare_image_tones`
  within `5e-5`, and scene depth matches within `2e-6`.
- Disabling either filter changes the resulting tones, proving both controls
  affect the pipeline.
- Interactive WPF inspection verified disabled defaults; enabling sharpening
  changed the preview from 83 rows / 46 marks to 87 rows / 46 marks, and
  enabling k-only cleanup changed it to 84 rows / 44 mostly black marks.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- A floating-point Gaussian kernel was rejected because the Python oracle uses
  Pillow's fixed-point three-pass box approximation and can differ at 8-bit
  luminance boundaries.
- Applying sharpening equally before auto-levels was rejected; the legacy
  order stretches tonal range first and then sharpens the resulting luminance.
- Replacing neutral shadows before separation was rejected because luminance
  preservation must use the actual plate coverage and measured transmittance
  model.

## Risks and follow-up

- The blur is an 8-bit approximation inherited from Pillow, not a
  high-bit-depth color-managed filter.
- ICC color management and physical four-pen overlay validation remain open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykImageFilters.cs`: sharpening and
  k-only neutral-shadow model.
- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`: pipeline order,
  options, validation, and mapping.
- `v2/src/ConverterV2.NativePlanning/CmykColorSeparation.cs`: shared effective
  transmittance matrix for cleanup.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceImageSettings.cs` and
  `CmykWorkspaceExportService.cs`: typed workspace controls and native mapping.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.ImageControls.cs`
  and `PresetControls.cs`: validation, preset state, and preview refresh.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: sharpening and neutral-cleanup
  controls.
- `v2/tests/ConverterV2.Tests/CmykImagePreparationTests.cs`,
  `CmykWorkspaceTests.cs`, and `CmykWorkspacePresetTests.cs`.
- `docs/decisions/ADR-075-native-cmyk-sharpening-and-k-only-cleanup.md`.
