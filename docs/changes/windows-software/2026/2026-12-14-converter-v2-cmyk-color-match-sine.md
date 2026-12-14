---
id: WSW-20261214-022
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
  - gcode
  - presets
  - tests
tags:
  - converter-v2
  - cmyk
  - sine
  - wave-screen
  - color-reproduction
  - coverage
  - ordered-dither
  - preview
  - gcode
  - tests
related:
  - ADR-015
  - ADR-053
  - ADR-061
  - ADR-073
  - ADR-078
  - WSW-20261214-005
  - WSW-20261214-021
---

# Add coverage-matched CMYK sine screening

## Summary

The CMYK workspace now opens with **Wave - photo color match**
(`waves_color`), a native sine screen that modulates parallel sinusoidal
tracks from each channel's separated ink coverage. It dramatically reduces
coverage and composite-color error on the Golden Sunset photo while keeping
the artwork in the sine/Wave family. All existing Python-compatible Wave
styles remain selectable and unchanged.

## Reason

The existing `waves_fidelity` screen retained rows mostly from shared scene
tone and capped that response. At the default 3 mm band with 0.95 mm pens,
magenta and yellow were far below their separated coverage and dark regions
became coarse blocks. The result did not reproduce the source photograph's
colors despite the continuous CMYK separation itself being accurate.

## Implementation

- Add
  [`CmykWaveColorScreen`](../../../../v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs)
  and the native `WavesColor`/`waves_color` style.
- Divide each row band into parallel sine tracks based on physical spacing and
  pen clearance. The default 3 mm band and 0.95 mm pen produce three 1 mm
  tracks. All tracks receive one shared scene-depth-driven displacement, so
  selected lines remain parallel and visibly sinusoidal.
- Sample each channel's own separated coverage in local cells and use a
  seeded 8x8 ordered dither to select that fraction of tracks. Calibrate row
  coverage for the round-tip sine arc, with `Ink density gain` available as a
  bounded user adjustment.
- Route the new style through
  [`CmykFixedAngleGCodeGenerator`](../../../../v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs)
  and the existing preview screen path, retaining fixed Wave angles
  C45/M67.5/Y22.5/K0, paper-mask gating, cancellation, row/sample bounds, and
  registration publication.
- Select **Wave - photo color match** as the CMYK workspace default and give
  it a bounded 8,000-mark-per-ink preview budget. Existing schema-version-1
  presets persist `waves_color` without a schema change.

The design and tradeoffs are recorded in
[ADR-078](../../../decisions/ADR-078-color-matched-cmyk-sine-screening.md).

## Verification

- Debug and Release builds: zero warnings, zero errors.
- Complete Debug and Release xUnit v3/MTP suites: `341/341` passed.
- C# measurement on the actual Golden Sunset photo at identical 3 mm spacing
  and default separation:

| Metric | `waves_fidelity` | `waves_color` |
|---|---:|---:|
| Mean ink coverage MAE | `0.2030` | `0.0876` |
| 4-pixel block RGB MAE | `0.2320` | `0.0776` |
| 8-pixel block RGB MAE | `0.1964` | `0.0420` |

- Rendered/target mean coverage with the new screen: C `0.093/0.091`,
  M `0.324/0.304`, Y `0.380/0.365`, K `0.270/0.242`.
- Interactive WPF inspection showed the new style selected by default and a
  recognizable upright subtractive preview much closer to the source photo.
  Export published four programs and a manifest with `passed=true`; draw-move
  counts were C `6,957`, M `26,378`, Y `32,881`, K `20,334`.
- Focused tests cover channel response, sine depth, deterministic seed
  behavior, cancellation, full-color synthetic coverage, strict saved-G-code
  motion, preset round-trip, and preview bounds.

## Struggles and rejected approaches

- Rewriting `waves_fidelity` directly was rejected because its geometry is a
  tested Python-parity contract and users still need the original modes.
- Tuning only GCR, gamma, and ink weights could not overcome the screen's
  shared row-retention response: strong magenta/yellow requests still
  saturated below target while weak cyan/black requests could borrow rows.
- Free variable-density wave rows crossing into neighbors were rejected because
  they violate pen clearance and require destructive flattening. Parallel
  tracks within each band keep both sine shape and spacing.
- A pure area-coverage halftone without sinusoidal displacement was rejected
  because the user specifically requested the CMYK sine feature.

## Risks and follow-up

- The new default creates more marks and pen cycles than the coarse fidelity
  baseline; plot time increases.
- Software rendering does not model felt-tip spread, paper absorbency,
  pressure, or drying. Physical four-pen overlay validation after one
  `G65 P113` registration remains open.
- The style is native-only and does not claim exact Python screen parity.
  Exact color on paper still depends on a suitable measured ink-transmittance
  profile and physical calibration.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: coverage-matched
  parallel sine screen.
- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.cs`: shared Wave option
  validation, clearance, and style wiring.
- `CmykFixedAngleGCodeGenerator.cs`, `CmykScreenAngles.cs`, and
  `CmykSharedAGCodeGenerator.cs`: fixed-angle routing and shared-A rejection.
- `MainWindow.xaml`, `CmykWorkspaceViewModel.cs`,
  `CmykWorkspacePreviewService.cs`, `CmykWorkspaceExportService.cs`, and
  `CmykWorkspacePresetService.cs`: default selection, preview budget, mapping,
  and preset support.
- `CmykWaveColorScreenTests.cs` and existing CMYK workspace/generator tests:
  coverage, geometry, preset, preview, and export regressions.
