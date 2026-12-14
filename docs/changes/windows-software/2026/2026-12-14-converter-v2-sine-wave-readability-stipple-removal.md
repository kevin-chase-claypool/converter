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
  - usability
  - reach-audit
  - presets
  - tests
related:
  - ADR-078
  - ADR-079
  - WSW-20261214-022
---

# Require full sine wavelengths and remove workspace Stipple

## Summary

The color-matched CMYK sine screen now uses dither cells at least one complete
wavelength wide, so retained paths look like continuous sine bands rather than
stipple. **Stipple dots** was removed from the CMYK workspace; Single-line TSP
remains.

## Reason

The first color-matched implementation used 1.6 mm cells with a 6 mm default
wavelength. Its marks were mathematically sinusoidal but looked like dots or
short dashes at normal scale. The operator rejected that visual result and
also identified Stipple dots as unsuitable for the XY-theta plotter.

## Implementation

- Change `CmykWaveColorScreen` cell width to
  `max(wavelength, prior cell width)`. Default cells are now 6 mm, guaranteeing
  one full sine cycle per retained run.
- Remove Stipple from the workspace feature selector, preset support, dot
  control predicates, preview cap rules, and workspace export validation.
- Keep TSP and the NativePlanning Stipple implementation for Python parity;
  only the desktop CMYK workspace removes Stipple.
- Apply and save the reach-safe Golden Sunset recipe: 252 mm square page,
  6 mm margins, 3 mm spacing, 0.95 mm pen, fixed parked angles, ink weights
  C/M/Y/K `110/110/110/90%`, and ink density gain `98%`.

## Verification

- Focused tests require at least 90% of sampled marks to span a complete sine
  wavelength, preserve channel-tone response, and keep the synthetic-gradient
  comparison below `waves_fidelity` (`0.1223` versus `0.1859` coverage MAE).
- New workspace tests verify Stipple is not offered or accepted while TSP
  remains.
- Complete Debug and Release suites pass `343/343`.
- Interactive inspection confirmed continuous sine bands in the refreshed
  CMYK preview.
- A 260 mm trial failed the reach audit at `(-129.5, -127.0)`; the 252 mm
  recipe published four programs and a manifest with `passed=true` to
  `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie-v2-sine-color-match-*`.
- The configured preset is saved at
  `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie-v2-sine-color-match.cmyk-preset.json`.

## Struggles and rejected approaches

- Keeping the 1.6 mm cells was rejected: improved color resolution came at
  the cost of a stipple-like plot that did not satisfy the sine requirement.
- Removing only the UI label while allowing Stipple through presets was
  rejected; workspace validation now rejects it explicitly.
- The first setup tried 260 mm because it nearly filled the draw circle, but
  the generated registration cross failed the reach audit. The page was
  reduced rather than weakening reach protection.

## Risks and follow-up

- Complete sine cycles coarsen horizontal color resolution relative to the
  rejected short-cell prototype.
- Physical four-pen overlay validation remains open.
- Existing user presets that explicitly save Stipple now reject with a clear
  unsupported-style error.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: full-wavelength
  dither cells.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: Stipple
  removed from screen choices and dot controls.
- `CmykWorkspacePresetService.cs`, `CmykWorkspaceExportService.cs`, and
  `CmykWorkspacePreviewService.cs`: Stipple rejection/removal.
- `CmykWaveColorScreenTests.cs`, `CmykWorkspaceTests.cs`, and
  `CmykWorkspacePresetTests.cs`: full-wave and Stipple-removal regressions.
