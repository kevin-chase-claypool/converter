---
id: WSW-20261214-017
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
  - separation
  - preview
  - presets
  - publication
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - ink-profile
  - transmittance
  - subtractive-preview
  - presets
  - manifest
  - tests
related:
  - ADR-053
  - ADR-065
  - ADR-067
  - ADR-073
  - ADR-074
---

# Import measured CMYK ink transmittance profiles

## Summary

The CMYK workspace can now load measured `cmyk-ink-profile` JSON files produced
by `tools/cmyk_calibrate.py` or reset to nominal process inks. Measured RGB
transmittances drive native color separation, the subtractive ink preview,
saved presets, and published manifest evidence.

## Reason

The native separator and subtractive OpenGL scene accepted transmittance
overrides, but the desktop workspace always used nominal values. Operators
could not carry measured pen response from the existing calibration tool into
Converter V2, and presets could not reproduce a measured ink set.

## Implementation

- Added strict `CmykInkProfileService` loading for kind
  `cmyk-ink-profile`, version `1`, with partial `c/m/y/k` RGB entries and
  compatibility metadata ignored.
- Added `CmykWorkspaceInkProfile` and per-channel transmittance records to the
  typed separation settings.
- Mapped measured transmittances into `CmykSeparationOptions`, preview snapshot
  state, and multiply-color scene paths while leaving opaque display colors
  unchanged.
- Added **Load ink profile...** and **Use nominal inks** to the image
  preparation/separation expander. Import validates before mutation, preserves
  the previous valid profile on failure, clears stale results, and refreshes
  preview once; export busy state gates both commands.
- Embedded the selected profile in `*.cmyk-preset.json`; older presets without
  `inkProfile` remain valid and default to nominal.
- Added optional `inkProfile` name and normalized transmittance evidence to
  the published CMYK set manifest.
- Added a calibration-format fixture and coverage for malformed/out-of-range
  data, partial-channel nominal fallback, clamping, UI state, preview colors,
  preset round-trip, and manifest output.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `314/314` passed.
- Tests cover profile loading and validation, mapping into native separation
  and subtractive preview, measured/nominal reset, preset persistence, and
  publication manifest evidence.
- Interactive WPF inspection loaded `cmyk-ink-profile.json`; status changed to
  `Measured: cmyk-ink-profile.json (C/M/Y/K)`, preview marks changed from 46 to
  43 with visibly different overprint colors, and **Use nominal inks** restored
  nominal colors and 46 marks.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Requiring all four channels was rejected because the existing calibration
  tool intentionally emits partial profiles when a dense spot was not sampled;
  missing channels use nominal process values.
- Using only the profile in preview was rejected because V1 used the same
  measured response for separation, and preview/export would otherwise
  disagree.
- Storing only a profile file path in presets was rejected because moving or
  replacing the sidecar file would silently change the saved recipe. The
  normalized transmittances are embedded in the preset.

## Risks and follow-up

- Profiles represent solid-ink RGB transmittance only; paper response, stroke
  coverage, pressure, and ICC transforms remain separate.
- Sharpening, k-only neutral cleanup, ICC color management, and physical
  four-pen overlay validation remain open.

## Files

- `v2/src/ConverterV2.Host/Services/CmykInkProfileService.cs`: calibration
  profile parser and validation.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceImageSettings.cs`: typed
  profile/transmittance settings.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs` and
  `CmykWorkspacePreviewService.cs`: separator, preview, and manifest mapping.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.InkProfileControls.cs`,
  `ImageControls.cs`, `PresetControls.cs`, and `CmykWorkspaceViewModel.cs`:
  workspace import/reset state and persistence.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: profile picker and
  operator status.
- `v2/src/ConverterV2.NativePlanning/CmykSetModels.cs` and
  `CmykSetPublisher.cs`: normalized manifest evidence.
- `v2/tests/ConverterV2.Tests/CmykInkProfileTests.cs`,
  `CmykWorkspaceTests.cs`, `CmykWorkspacePresetTests.cs`, and
  `Fixtures/cmyk-ink-profile.json`.
- `docs/decisions/ADR-074-import-measured-cmyk-ink-transmittance-profiles.md`.
