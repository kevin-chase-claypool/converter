---
id: WSW-20261214-021
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - wpf-host
  - preview
  - presets
  - tests
tags:
  - converter-v2
  - cmyk
  - artwork-placement
  - fit
  - scale
  - crop
  - registration
  - presets
  - tests
related:
  - ADR-053
  - ADR-056
  - ADR-062
  - ADR-063
  - ADR-073
  - ADR-077
  - WSW-20261214-020
---

# Add native CMYK artwork fit, scale, and placement

## Summary

The CMYK workspace now has **Fit inside page**, **Fill page (center crop)**,
and **Manual scale**, plus bounded paper-space X/Y artwork offsets. The live
GPU preview, fixed-angle G-code generator, and shared rotating-A generator use
the same transform and clipping. Artwork scale and movement never change the
shared registration crosses or the separate per-ink pen offsets.

## Reason

The native workspace always centered an aspect-fit image inside the page
margins. Operators could not reproduce the legacy converter's page-filling
crop, enlarge or reduce an artwork, or move it on the paper without changing
the page or all four registration marks.

## Implementation

- Add [`CmykArtworkPlacement`](../../../../v2/src/ConverterV2.NativePlanning/CmykArtworkPlacement.cs)
  to validate fit mode, scale, and offsets; transform screened polylines
  around page center; clip them to the page; preserve singletons; and recompute
  transformed mark statistics.
- Add Inside/Fill preparation to
  [`CmykImagePreparer`](../../../../v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs).
  Fill center-crops the source to the margin aspect; Inside retains the full
  image. Divide path tolerance, sharpening/k-only radii, and Wave clearance by
  effective scale so final physical behavior is unchanged.
- Apply placement after screening in
  [`CmykFixedAngleGCodeGenerator`](../../../../v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs)
  and
  [`CmykSharedAGCodeGenerator`](../../../../v2/src/ConverterV2.NativePlanning/CmykSharedAGCodeGenerator.cs).
  Append registration crosses after placement and keep pen offsets separate.
- Reuse the same transform in
  [`CmykScreenPreviewGenerator`](../../../../v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs)
  and map the typed fields through
  [`CmykWorkspaceExportService`](../../../../v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs).
- Add the **ARTWORK PLACEMENT** controls to
  [`MainWindow.xaml`](../../../../v2/src/ConverterV2.Host/MainWindow.xaml)
  with live hints, scale gating, validation, preview refresh, and preset
  persistence in `CmykWorkspaceViewModel`.
- Keep preset schema version `1`; older presets load with Inside, 100%, and
  `0,0 mm`.

The behavioral and compatibility contract is recorded in
[ADR-077](../../../decisions/ADR-077-native-cmyk-artwork-placement.md).

## Verification

- Debug and Release builds: zero warnings, zero errors.
- Complete Debug and Release xUnit v3/MTP suites: `332/332` passed.
- Tests cover non-square Fill crop, Inside aspect preservation, scaling around
  page center, polyline clipping, singleton marks, offset bounds, control
  enablement/validation, preset round-trip and missing-field defaults, preview
  registration invariance, and fixed/shared-A export propagation. Manual Wave
  downscaling rejects when final row clearance is insufficient.
- The WPF runtime render probe passed on the AMD Radeon 880M / OpenGL 4.6 with
  a complete framebuffer and `NoError`.
- Interactive inspection loaded `Golden Sunset Winter Family Selfie.png` in
  the upright subtractive preview. Fill mode updated its explanation, Manual
  enabled the scale field, 80% visibly contracted artwork around page center,
  and X/Y offsets visibly moved the artwork while registration crosses stayed
  fixed.

## Struggles and rejected approaches

- Resampling the source after every manual scale was rejected because it would
  change tone sampling and break the native screen geometry contract. Manual
  placement transforms screened geometry instead and adjusts source-space
  tolerances/radii so final paper-space values remain meaningful.
- Scaling pen diameter, pen offsets, or registration crosses with the artwork
  was rejected because those are physical registration/tool properties, not
  artwork properties.
- The selected Golden Sunset file is square, so its Fill and Inside crop looked
  identical during interactive inspection. Non-square crop behavior is covered
  directly by the image-preparation unit test rather than inferred from that
  photo.

## Risks and follow-up

- Manual placement clips artwork at the physical page edges and may move it
  outside the default margin rectangle; this is intentional page composition.
- Non-uniform stretch, rotation, and draggable placement handles remain future
  workspace controls.
- Physical four-pen overlay validation after one `G65 P113` registration is
  still required.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykArtworkPlacement.cs`: shared
  validation, transform, clipping, and statistics.
- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`: Inside/Fill
  preparation and effective-scale filter adjustment.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`: fixed
  screen placement and scaled Wave clearance.
- `v2/src/ConverterV2.NativePlanning/CmykSharedAGCodeGenerator.cs`: rotating-A
  placement propagation.
- `v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs`: preview
  placement and registration ordering.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: typed
  workspace mapping and content identity.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs` and
  `CmykWorkspaceViewModel.PresetControls.cs`: UI state, validation, preview,
  and preset handling.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: artwork-placement controls.
- `v2/tests/ConverterV2.Tests/Cmyk*Tests.cs`: placement, crop, preview,
  generator, validation, and preset coverage.
