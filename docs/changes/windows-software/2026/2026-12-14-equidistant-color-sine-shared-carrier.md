---
id: WSW-20261214-030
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
  - equidistant
  - shared-carrier
  - phase-locked
  - striation
  - color-calibration
  - preview
  - tests
related:
  - ADR-085
  - ADR-086
  - WSW-20261031-001
  - WSW-20261204-008
  - WSW-20261214-029
---

# Keep calibrated color sine rows equidistant with a shared carrier

> Updated by `WSW-20261215-001`: the shared carrier and coordinated starting
> phase remain current. The fixed excursion introduced by
> `WSW-20261214-031` was superseded because it erased calibrated detail and
> color coverage; tone-dependent amplitude is restored.

## Summary

The calibrated CMYK sine screen now uses the same proven phase-locked,
phase-modulated shared carrier as the equidistant Wave feature. Every row
starts from one phase and follows a shared carrier lattice; per-row color
response only adds the calibrated tone departure. The UI calls the style
**Wave - equidistant color match**. The static preview now resolves the dense
rows with `64` rotated subpixel samples.

## Reason

The previous dense-pitch fix varied each row's starting phase and added a
row-local phase warp. That scrambled the pattern but did not preserve the
equidistant-row behavior the operator requested and still read as striation in
the rendered preview. An earlier angle-only experiment had merely rotated
horizontal striations into diagonal ones.

Repository history already contains the accepted solution: the production
equidistant Wave screen uses one common carrier with smooth shared frequency
modulation, then lets row tone alter the response from a coordinated start.

## Implementation

- Reuse `CmykWaveScreen.CommonWavePhases` in `CmykWaveColorScreen`, exposing it
  as an internal shared helper rather than duplicating the modulation.
- Remove golden-ratio per-row starting offsets and the row-local phase warp.
  Every row receives the same seeded starting phase and the same delta from
  the shared carrier at each X position; only calibrated tone-frequency
  deviations accumulate per row.
- Keep exact uniform row baselines, production parked angles, dense-pitch
  gain calibration, coverage-curve inversion, sub-row probes, and row gating.
- Rename the operator-facing default to **Wave - equidistant color match**.
- Change the static OpenGL preview from a `4 x 4` grid (`16` samples) to an
  `8 x 8` rotated grid (`64` samples) to avoid adding a coarse quantization
  pattern to dense 3 mm strokes.

## Verification

- Debug and Release suites pass `357/357`.
- The shared-carrier regression verifies exact 3.000000 mm baseline gaps and
  identical starting offsets, exact 3.000000 mm vertical gaps at five X
  positions, and varying crest spacing from the shared frequency modulation.
- The WPF/OpenGL runtime probe passes on the AMD Radeon 880M with `64/64`
  samples, complete framebuffer, and `NoError`.
- The 512 px, 3 mm, Manual 200% Golden Sunset color check renders effective
  C/M/Y/K coverage `0.166 / 0.536 / 0.586 / 0.306` against target
  `0.107 / 0.496 / 0.579 / 0.316`. RGB correlation/MAE is
  `0.816/0.114`, `0.903/0.084`, and `0.935/0.070` at 3/6/12 px blur.
- The Manual 160% export publishes four audited programs with `776` marks /
  `538,514` points, zero configured-reach problems, and maximum ink radii
  K `177.028`, C `176.986`, M `176.950`, and Y `176.875 mm`, all inside
  `177.8 mm`.
- Interactive WPF inspection shows the renamed **Wave - equidistant color
  match** tool, 3 mm pitch, Manual 160%, 14.0-inch guide, subtractive preview,
  and red motion lines off.

## Struggles and rejected approaches

- Staggering channel angles was rejected after preview because it turned
  horizontal striation into diagonal striation.
- Independent golden-ratio row phases and a row-local phase warp were
  rejected because the rows no longer behaved like one equidistant lattice.
- Switching to the Python-compatible `waves_even` recipe was insufficient for
  this photo: its native uncorrected tone response under-covered magenta and
  yellow at 3 mm. The calibrated `waves_color` curves remain necessary.
- Amplitude-only shared rows were tested and rejected because a single
  stroke per 3 mm band could not reach the photo's higher Y/M coverage.

## Risks and follow-up

- Physical four-pen overlay validation on paper remains open.
- The `8 x 8` preview grid increases static settle time; pan and zoom still
  change only the projection uniform.
- The 3 mm setting remains a fine-line screen at physical scale. The previous
  equidistant portrait recipes used tighter paper pitches for denser tonal
  resolution.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: shared-carrier
  phase integration and removal of row-local phase decoration.
- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.cs`: internal reuse of
  `CommonWavePhases`.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: operator-
  facing style label.
- `v2/src/ConverterV2.Preview/Rendering/OpenGlSceneRenderer.cs`: `8 x 8`
  rotated temporal sampling grid.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`,
  `CmykWorkspaceTests.cs`, and `PreviewMachineGeometryTests.cs`: shared
  carrier, label, and 64-sample regressions.
