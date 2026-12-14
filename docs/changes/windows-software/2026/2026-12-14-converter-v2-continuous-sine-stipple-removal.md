---
id: WSW-20261214-023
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
  - stipple-removal
  - reach-audit
  - presets
  - tests
related:
  - ADR-078
  - ADR-079
  - WSW-20261214-022
---

# Restore continuous CMYK sine rows and remove workspace Stipple

## Summary

The color-match CMYK screen now emits continuous tone-modulated sine rows.
Each row runs across the non-white artwork, and only white source pixels or
the image boundary break it. **Stipple dots** was removed from the CMYK
workspace; Single-line TSP remains.

## Reason

The previous ordered-dither implementation switched finite sections of rows
on and off. Even full-wavelength cells looked chopped to the operator. The
operator also rejected Stipple dots as unsuitable for the plotter.

## Implementation

- Replace occupancy dithering in `CmykWaveColorScreen` with one row per band,
  gated only by the prepared image rectangle and source paper mask.
- Convert local separated channel coverage into local angular frequency and
  integrate it along each row. Darker regions tighten the wave and increase
  drawn length; lighter regions relax toward the base period without breaking
  the stroke.
- Preserve deterministic phase offset, fixed Wave angles, cancellation,
  row/sample limits, registration, and G-code audit.
- Remove Stipple from workspace choices, preset support, preview rules, and
  workspace validation. Native parity tests keep the underlying screen.
- Save the reach-safe Golden Sunset recipe with `252 x 252 mm`, 6 mm margin,
  5 mm row spacing, 0.95 mm pen, weights `110/110/110/90%`, and density `98%`.

## Verification

- Tests verify every non-white row spans the prepared artwork, a white source
  stripe produces exactly two runs per row, tone increases wave length, seeded
  phase is deterministic, and synthetic coverage still beats `waves_fidelity`
  (`0.1403` versus `0.1859` MAE).
- Workspace tests verify Stipple is hidden and rejected while TSP remains.
- Complete Debug and Release suites pass `346/346`.
- Interactive inspection confirmed continuous sinusoidal rows across the
  circular Golden Sunset silhouette.
- The 260 mm trial failed reach audit at `(-129.5, -127.0)`. The 252 mm
  continuous-sine recipe published four programs and manifest with
  `passed=true`.
- Saved external preset:
  `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie-v2-sine-color-match.cmyk-preset.json`.

## Struggles and rejected approaches

- Ordered coverage dithering improved small-scale color metrics but violated
  the required continuous-line appearance.
- Full-wavelength cells were still chopped because entire wave sections turned
  on and off.
- Keeping Stipple hidden only in the selector was rejected; presets/export now
  reject it explicitly.
- The 260 mm page nearly filled the draw circle visually but violated reach at
  its registration cross, so protection was retained.

## Risks and follow-up

- Continuous rows impose a nonzero base ink pattern in non-white highlights;
  tone is expressed through wave tightening rather than dot density.
- Physical four-pen overlay validation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: continuous
  frequency-modulated sine rows.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: Stipple
  removed.
- `CmykWorkspacePresetService.cs`, `CmykWorkspaceExportService.cs`, and
  `CmykWorkspacePreviewService.cs`: workspace Stipple rejection.
- `CmykWaveColorScreenTests.cs`, `CmykWorkspaceTests.cs`, and
  `CmykWorkspacePresetTests.cs`: continuity and removal coverage.
