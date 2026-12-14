---
id: WSW-20261214-026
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
  - opengl-preview
  - tests
tags:
  - converter-v2
  - cmyk
  - color-reproduction
  - sine
  - coverage-calibration
  - temporal-antialiasing
  - preview
  - tests
related:
  - ADR-038
  - ADR-069
  - ADR-079
  - ADR-080
  - ADR-081
  - ADR-082
---

# Calibrate CMYK sine coverage and temporal preview color

## Summary

The native **Wave - photo color match** sine screen now derives frequency and
amplitude from measured ink-coverage curves instead of arc-length estimates.
The default Tombow paper pitch is `8 mm`, and the OpenGL preview accumulates 16
stratified subpixel samples so narrow high-frequency ribbons keep their color
coverage at fit-to-bed zoom.

## Reason

Operator review of the 200% Golden Sunset preview showed poor color
reproduction. Raster measurement confirmed two independent causes:

- the old curve mapped light tones to about `22%` coverage and maximum tone
  only to about `75%`, washing out magenta/yellow and overprinting cyan;
- subpixel ribbon triangles were point-sampled on screen, so the GPU dropped
  much of the high-frequency ink coverage visible in the saved geometry.

## Implementation

- Replace the arc-length frequency formula in `CmykWaveColorScreen` with a
  coverage table over normalized pen/pitch and amplitude ratios, then invert
  it for each tone sample.
- Make sine excursion tone-dependent (`0.06..0.44` of pitch), preserving a low
  footprint in highlights and approaching solid coverage in shadows.
- Gate low-mean rows deterministically using `meanTone / penFloor` and boost
  selected rows by the inverse probability. Each emitted row remains
  unbroken; white source pixels, image bounds, and planning clipping are still
  the only permitted breaks.
- Correct pre-placement pen-clearance scaling and sample the maximum waveform
  frequency at six points per cycle.
- Use an `8 mm` default paper pitch for the 0.95 mm Tombow preset surface.
- Add 16-sample `4 x 4` stratified temporal accumulation to
  `OpenGlSceneRenderer`, with an `RGBA16F` accumulation target and opaque
  latest-sample display until convergence.
- Extend the runtime render evidence with the frame and temporal-sample counts.

## Verification

- Golden Sunset at Manual 200% / `8 mm` pitch: blurred preview mean RGB is
  `[0.575, 0.389, 0.283]` against the separated target
  `[0.663, 0.391, 0.280]`. Mean absolute RGB error falls from `0.154` to
  `0.058`; green/blue bias is approximately zero.
- Channel mean coverage is C `0.195` / M `0.446` / Y `0.540` / K `0.328`
  against target C `0.107` / M `0.496` / Y `0.579` / K `0.314`. The remaining
  bias is almost entirely the continuous-row cyan floor in highlights.
- Existing `5 mm` pitch remains usable: mean absolute RGB error improves from
  `0.154` to about `0.071`.
- Four audited Golden Sunset programs publish at `792` marks / `269,968`
  points. Python motion analysis at the configured `184.15 mm` reach reports
  zero problems for all four; maximum ink radius is `183.447 mm`.
- Full Debug and Release suites pass `351/351`.
- Runtime WPF/OpenGL evidence: 16 frames, `16/16` temporal samples, framebuffer
  complete, `NoError`, AMD Radeon 880M / OpenGL 4.6.

## Struggles and rejected approaches

- Keeping arc-length frequency and only increasing frequency was rejected: it
  drove high tones into overlap without addressing the light-tone floor.
- A fixed higher amplitude was rejected: it made light tones darker and
  increased overall error even when mean channel coverage matched.
- Forcing a lower cyan separation weight improved global mean RGB slightly but
  destroyed saturated cyan accents; tone-dependent local shaping preserves
  them.
- Lowering maximum frequency to hide preview moiré was rejected because it
  reduced physical darkness. Temporal subpixel accumulation fixes the preview
  without changing exported geometry.

## Risks and follow-up

- Continuous full-width rows cannot represent arbitrarily low local tone in a
  channel that is strong elsewhere on the same row. Whole-row gating reduces
  this to a residual highlight cyan bias; eliminating it would require local
  row breaks, which the operator rejected.
- The preview accumulation converges after 16 frames. Camera motion and active
  playback intentionally show the latest single sample for responsiveness.
- Physical four-pen color and overlay validation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: coverage
  calibration, tone-dependent amplitude, row gating, and sampling density.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`: paper
  clearance scaling.
- `v2/src/ConverterV2.Preview/Rendering/OpenGlSceneRenderer.cs`: 16-sample
  temporal accumulation.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: full-sample render evidence.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: 8 mm default
  pitch.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`: coverage-range and
  row-continuity regressions.
- `v2/tests/ConverterV2.Tests/PreviewMachineGeometryTests.cs`: temporal sample
  contract.
