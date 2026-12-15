---
id: WSW-20261215-006
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - image-preparation
  - paper-mask
  - workspace-ui
  - presets
  - tests
tags:
  - converter-v2
  - cmyk
  - white-mask
  - white-threshold
  - brightness
  - presets
  - ui
  - tests
related:
  - ADR-053
  - ADR-075
  - ADR-090
  - ADR-092
  - ADR-093
  - WSW-20261215-005
---

# Make the CMYK Wave white-paper threshold adjustable at 0.98

## Summary

Converter V2 now exposes the final-adjusted paper-white luminance cutoff as an
editable CMYK workspace setting. It defaults to `0.98`, accepts `0.50` through
`1.00`, and is shared by live preview, export, and presets.

## Reason

The previous `0.995` cutoff was fixed and treated the `#FFFFFF` rule as a
strict near-white threshold. The operator clarified that it should not be
strict white and requested an adjustable cutoff with a `0.98` default.

## Implementation

- Add `WhitePaperThreshold` to `CmykImagePreparationOptions` and the typed
  workspace image settings, with default `0.98` and validation from `0.50`
  through `1.00`.
- Compute bare paper from final adjusted RGB luminance after auto levels,
  sharpening, saturation, contrast, and brightness, comparing against the
  configured cutoff.
- Map the setting through `CmykWorkspaceExportService.CreateImageOptions` for
  both preview and export, persist it in presets, and restore older presets
  with the `0.98` default.
- Add **White threshold (0-1)** to the CMYK image-preparation panel; edits
  schedule a new preview through the existing workspace plumbing.

## Verification

- Debug and Release suites pass `366/366`; Release build has zero warnings and
  zero errors.
- Unit coverage verifies the `0.98` default, adjustable threshold crossing,
  invalid range rejection, UI request mapping, preset round-trip, and loading
  older presets without the new property.
- In the rebuilt Release app, the Golden Sunset preset displayed `0.98`.
  Changing it to `0.90` completed a preview (`1,588` marks), and restoring
  `0.98` returned to `1,414` marks.
- Golden Sunset 152% export regenerated at `0.98`: four programs, `1,433` marks
  / `417,452` points, manifest and registration pass, common `X0 Y0 A0`, zero
  later A words, maximum ink `177.023 mm < 177.8 mm`. The preview mask covers
  `63,369 / 262,144` pixels (`24.17%`).

## Struggles and rejected approaches

- Strict exact `#FFFFFF` was rejected by the operator.
- Keeping the fixed `0.995` cutoff was rejected after the operator requested
  an adjustable default of `0.98`.
- The legacy Python converter was left unchanged because this request targets
  the native Converter V2 workspace path.

## Risks and follow-up

- Lower thresholds create more bare-paper gaps and split fixed Wave rows into
  more marks; row baselines and carrier phase remain unchanged.
- Physical four-pen overlay validation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceImageSettings.cs`
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.ImageControls.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs`
- `v2/src/ConverterV2.Host/MainWindow.xaml`
- Related tests, ADR-093, current-state architecture, roadmap, and engineering
  log.
