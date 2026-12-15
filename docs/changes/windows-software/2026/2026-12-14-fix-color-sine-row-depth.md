---
id: WSW-20261214-031
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: superseded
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
  - stationary
  - amplitude
  - striation
  - color-calibration
  - tests
related:
  - ADR-086
  - ADR-087
  - WSW-20261214-030
---

# Keep calibrated sine row amplitude fixed across image tone

> Superseded by `WSW-20261215-001` and ADR-088: keeping the shared carrier
> while restoring tone-dependent calibrated amplitude recovered facial/color
> detail. The fixed excursion described below is no longer the active screen.

## Summary

Color-matched sine rows no longer deepen toward dark regions. Every row keeps
one fixed calibrated excursion, while tone controls calibrated frequency and
row gating. This removes the remaining dark-region pull from the equidistant
screen.

## Reason

The shared-carrier implementation kept baselines uniformly spaced, but the
coverage-calibrated tone shape still increased amplitude in darker pixels.
That meant a row could swing much farther from its baseline in shadow than in
highlight, making the lines visually non-stationary and producing stripes at
3 mm.

## Implementation

- Replace the tone-dependent amplitude curve with one fixed excursion:
  `0.30 * pitch * DotScale * WaveDepthIntensity`, capped at `0.48 * pitch`.
- Keep tone in `CalibratedToneShape` frequency selection and deterministic
  whole-row gating.
- Preserve the shared phase-modulated carrier, uniform baselines, coverage
  curves, dense-pitch gain, detail probes, parked angles, and
  **Wave - equidistant color match** workspace label.
- Replace excursion-amplification tests with regressions proving equal
  excursion across tone, frequency changes from detail contrast, phase changes
  from between-baseline probes, and uniform baseline gaps.

## Verification

- Debug and Release suites pass `358/358`.
- The WPF/OpenGL runtime probe passes with `64/64` samples, complete
  framebuffer, and `NoError`.
- Golden Sunset at Manual 200% / 3 mm / 512 px renders effective C/M/Y/K
  coverage `0.159 / 0.526 / 0.556 / 0.328` versus target
  `0.107 / 0.496 / 0.579 / 0.316`; RGB correlation/MAE is
  `0.760/0.133`, `0.874/0.103`, and `0.912/0.089` at 3/6/12 px blur.
- The fresh Manual 160% set publishes four programs with `727` marks /
  `538,358` points, manifest pass, zero configured-reach problems, and maximum
  ink radii K `177.027`, C `176.990`, M `176.950`, and Y `176.875 mm`, all
  inside `177.8 mm`.
- Interactive preview inspection at 3 mm / Manual 160% shows uniform row
  excursions rather than rows pulled deeper into dark areas.

## Struggles and rejected approaches

- The shared carrier alone was not enough because row amplitude still followed
  tone.
- A constant-amplitude experiment with the old amplitude `.44` over-inked
  magenta/yellow and looked busy; `.30` preserved coverage while keeping the
  waves readable.
- Letting one shared amplitude field represent all tones could not reach the
  photo's higher M/Y coverage with one stroke per 3 mm band.
- Staggering angles or randomizing row phases only changed the direction or
  irregularity of the striations.

## Risks and follow-up

- The fixed `.30` excursion narrows the top-end coverage range compared with
  the older tone-dependent-depth version.
- The 3 mm line texture is still visible at close range because it is the
  actual continuous-stroke screen, not a preview-only effect.
- Physical four-pen overlay validation on paper remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: fixed excursion
  with tone-driven frequency and row gating.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`: stationary-depth,
  detail-frequency, phase-probe, shared-carrier, and color regressions.
