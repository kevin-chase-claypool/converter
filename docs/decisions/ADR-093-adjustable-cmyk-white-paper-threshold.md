# ADR-093: Make the CMYK Wave white-paper threshold adjustable at 0.98

- Status: accepted
- Date: 2026-12-15
- Amends: ADR-092
- Related: ADR-053, ADR-075, ADR-090, ADR-091

## Context

ADR-092 moved the native paper mask after all tone controls but retained a
fixed `0.995` luminance cutoff. The operator clarified that the intended
`#FFFFFF` rule is not strict pure white and requested an adjustable cutoff
with a `0.98` default.

## Decision

- Add `WhitePaperThreshold` to `CmykImagePreparationOptions` and the typed
  CMYK workspace image settings.
- Default the cutoff to `0.98`; accept finite values from `0.50` through
  `1.00`. Preserve `CmykImagePreparer.WhitePaperThreshold` as a compatibility
  constant equal to the `0.98` default.
- Compare the final adjusted RGB luminance after auto levels, sharpening,
  saturation, contrast, and brightness against the configured cutoff. Pixels
  at or above it are bare paper for Wave screening in every channel.
- Expose **White threshold (0-1)** in the CMYK image-preparation panel. Preview
  and export map the same typed value, and workspace presets persist it.
- Existing preset JSON without `whitePaperThreshold` loads with the `0.98`
  default. The legacy Python converter remains on its existing behavior.

## Consequences

- Lowering the threshold creates more bare-paper cutouts and can split fixed
  Wave rows into additional shorter marks without moving their baselines.
- Raising the threshold toward `1.00` preserves more near-white ink, with
  `1.00` approximating strict white paper.
- Values below `0.50` or above `1.00` are rejected in both the UI and typed
  settings validation.

## Verification

- Regressions cover the `0.98` default, adjustable threshold behavior,
  out-of-range rejection, UI parsing and mapping, preset round-trip, and
  compatibility with older presets.
- Debug and Release suites pass `366/366`; Release build has zero warnings and
  errors.
- In the rebuilt Release app, the Golden Sunset 152% preset loaded with `0.98`;
  editing to `0.90` completed a preview and restoring `0.98` returned the
  default preview.
- The Golden Sunset 152% export regenerated at `0.98` with four programs,
  `1,433` marks / `417,452` points, passing manifest/registration checks and
  shared `X0 Y0 A0` origins.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceImageSettings.cs`
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.ImageControls.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs`
- `v2/src/ConverterV2.Host/MainWindow.xaml`
- Related tests and current-state preparation documentation.
