---
id: WSW-20261214-029
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - waves-color
  - preview
  - tests
tags:
  - converter-v2
  - cmyk
  - sine
  - 3mm
  - dense-pitch
  - drawable-area
  - 14-inch
  - color-calibration
  - striation
  - tests
related:
  - ADR-081
  - ADR-084
  - ADR-085
  - WSW-20261214-028
---

# Set the drawable area to 14 inches and calibrate 3 mm CMYK sine color

> Updated by `WSW-20261215-001`: the 14-inch envelope remains current. The
> extra dense-pitch density gain and 3 mm acceptance were superseded; 4 mm is
> now the default and minimum accepted pitch for the Tombow Golden Sunset
> recipe.

## Summary

Converter V2 now shows and enforces a 14.0-inch (`355.6 mm`) drawable
boundary instead of 14.5 inches. Color-matched CMYK sine screening also
calibrates its effective density for dense paper pitches, so the approved
Golden Sunset 98% recipe remains balanced at 3 mm rather than applying the
5 mm ink response unchanged.

## Reason

The operator updated the printable/drawable area to 14 inches. The earlier
14.5-inch value affected the preview guides, paper disc, legend, and CMYK
planning reach.

The color calibration was originally optimized at a 5 mm sine pitch. At 3 mm,
a 0.95 mm Tombow stroke covers a larger fraction of each pitch. A direct
3 mm comparison against the separated Golden Sunset target showed excess ink
and worse blurred color error before the density correction.

## Implementation

- Change the shared `PlotterMachineGeometry.DrawAreaDiameterInches` constant
  to `14.0`. The preview legend now reads `14.0 in / 355.6 mm`.
- Keep the 368 mm compensation profile for its measured/extrapolated field,
  but resolve the workspace reach to `177.8 mm`. The profile reserve
  (`1.141625 mm`) and Tombow pen radius (`0.475 mm`) produce a shared
  `176.183 mm` planning radius.
- In `CmykWaveColorScreen`, apply a dense-pitch density reduction above the
  0.19 reference pen ratio. At the 3 mm Tombow ratio this maps the configured
  98% gain to about 80% effective density while leaving the 5 mm calibration
  unchanged.
- Use effective density for low-tone row gating and return neutral coverage
  gain at or below the single-stroke floor instead of clamping density to 10%.
- Decorrelate adjacent sine-row phases with golden-ratio offsets, apply the
  offsets to carrier-frequency variation, and raise the minimum calibrated
  amplitude ratio to `0.16` so dense rows remain visibly sinusoidal.
- Add a bounded per-row carrier phase warp driven by `WaveFrequencyVariation`.
  Each row uses a different warp cycle count, phase, and zero-at-edge envelope,
  so adjacent sinusoids bend independently without breaking a row or moving
  its baseline.
- Keep the established C45/M67.5/Y22.5/K0 Wave angle map.
- Add geometry, planning-radius, 3 mm coverage, row-phase, low-tone excursion,
  and mid-row phase-warp regressions.

## Verification

- Debug and Release suites pass `357/357`.
- The WPF/OpenGL runtime probe passes on the AMD Radeon 880M with
  `16/16` accumulated temporal samples and `NoError`.
- The 512 px, 3 mm, Manual 200% Golden Sunset color check renders effective
  coverage C/M/Y/K `0.166 / 0.535 / 0.585 / 0.305` against separated target
  `0.107 / 0.496 / 0.579 / 0.316`. RGB correlations are
  `0.814 / 0.902 / 0.933` with MAE `0.115 / 0.085 / 0.070` at
  3 / 6 / 12 px blur.
- The fresh Manual 160% export
  `Golden Sunset Winter Family Selfie-v2-sine-color-3mm-14in-160pct-cmyk-*.gcode`
  publishes four programs with 777 marks / 538,599 points. The manifest passes;
  configured-reach motion analysis reports zero problems. Maximum ink radii
  are K `177.028`, C `176.990`, M `176.950`, and Y `176.875 mm`, all inside
  `177.8 mm`.
- Interactive WPF inspection loads the new preset with 3 mm pitch, Manual 160%,
  512 px preview, 643 rows / 805 preview marks, subtractive simulation on,
  red motion lines off, and the 14.0-inch legend visible.

## Struggles and rejected approaches

- Simply lowering the workspace default pitch did not preserve the approved
  5 mm recipe; the problem is effective stroke coverage at dense pitch.
- Leaving the 5 mm density formula unchanged produced excess ink at 3 mm.
  Scaling the configured recipe by measured pen/pitch ratio keeps one preset
  usable across pitches without changing the nominal 5 mm optimum.
- Keeping identical per-row starting phases made the dense 3 mm rows read as
  horizontal striations. Staggering the channel angles was rejected after
  operator review because it only produced diagonal striations. Preserving
  the production angle map while bending each row's carrier phase
  independently breaks alignment without changing row baselines or chopping a
  row.
- Shrinking the compensation profile itself was unnecessary. The existing
  profile remains valid as the correction field; the planning reach and
  artwork clip enforce the new drawable boundary.

## Risks and follow-up

- Physical four-pen overlay validation on paper remains open.
- The 3 mm calibration is validated in software against the separated target;
  ink spread and paper absorption may require a small physical adjustment.
- The standalone Python motion-preflight wrapper still defaults to its legacy
  envelope and needs an explicit configured reach capability.

## Files

- `v2/src/ConverterV2.Domain/Primitives/PlotterMachineGeometry.cs`: 14-inch
  shared drawable geometry.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: updated legend.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: generic
  missing-profile message for the resolved drawable area.
- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: dense-pitch
  density correction, low-floor gating fix, row-phase decorrelation, and
  minimum sine excursion plus per-row phase warp.
- `v2/tests/ConverterV2.Tests/PreviewMachineGeometryTests.cs`,
  `CmykWorkspaceTests.cs`, and `CmykWaveColorScreenTests.cs`: geometry,
  planning-radius, and 3 mm calibration regressions.
