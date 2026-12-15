---
id: WSW-20261215-007
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - color-reproduction
  - golden-sunset-recipe
  - verification
tags:
  - converter-v2
  - cmyk
  - sine
  - color-reproduction
  - color-match
  - fidelity-density-gain
  - wave-depth
  - preset
  - verification
related:
  - ADR-093
  - WSW-20261215-004
  - WSW-20261215-006
---

# Retune Golden Sunset CMYK sine color at the 0.98 white threshold

## Summary

The Golden Sunset 152% CMYK sine preset was retuned against the `0.98`
paper-white threshold. `FidelityDensityGain` is now `84%` and
`WaveDepthIntensity` is `112%`; preview/export geometry and separation
settings are otherwise unchanged.

## Reason

After making the paper-white cutoff adjustable at `0.98`, the operator asked
to rerun color reproduction. The previous `98%` gain / `100%` depth recipe
was optimized before the lattice, necessity-mask, threshold, and origin
changes.

## Implementation

- Evaluate `118` configurations over density gain, wave depth, period,
  frequency and period variation, GCR, C/M/Y/K weights, brightness, contrast,
  saturation, and gamma.
- Keep the final screen-only comparison against one unchanged separation
  target: no changes to tone controls, GCR, C/M/Y/K weights, or white
  threshold.
- Select `FidelityDensityGain = 0.84` and `WaveDepthIntensity = 1.12`, which
  improves channel correlation, global correlation, and composite MAE at
  2, 3, 6, and 12 pixel blur against the prior `0.98 / 1.00` screen.
- Apply those two values to the owner's external Golden Sunset 152% preset;
  repository defaults and the `0.98` white threshold remain unchanged.

## Verification

- Fixed-target comparison, prior recipe to tuned recipe:

  | Blur | Channel corr | Global corr | RGB MAE |
  |---:|---:|---:|---:|
  | 2 px | `0.633 -> 0.669` | `0.748 -> 0.772` | `0.150 -> 0.140` |
  | 3 px | `0.792 -> 0.812` | `0.863 -> 0.876` | `0.104 -> 0.097` |
  | 6 px | `0.903 -> 0.916` | `0.930 -> 0.941` | `0.077 -> 0.067` |
  | 12 px | `0.922 -> 0.934` | `0.942 -> 0.953` | `0.065 -> 0.056` |

- Tuned C/M/Y/K render coverage is `0.078 / 0.505 / 0.589 / 0.406` against
  target `0.132 / 0.507 / 0.589 / 0.366`. Mean coverage L1 changes only
  `0.092 -> 0.095`.
- The 512 px preview reports `1,315` marks. The regenerated export publishes
  four audited programs (`1,350` marks / `417,452` points), with a passing
  manifest/registration audit, common `X0 Y0 A0`, zero later A words, and
  maximum ink K `177.024`, C `176.991`, M `176.948`, Y `176.875 mm` inside
  `177.8 mm`.
- The code baseline remains `9fd09b1c` with Debug/Release `366/366` passing;
  this milestone changes only the external preset and verification records.

## Struggles and rejected approaches

- Changing contrast, saturation, GCR, brightness, or ink weights could produce
  attractive numbers against a new continuous target, but those changes also
  move the target itself. They were rejected for the final recipe because the
  operator asked to rerun color reproduction after the threshold change, not
  to redefine the tone separation.
- Raising black weight to `100%` or saturation to `110%` improved some
  aggregate scores, but neither dominated the fixed-target screen-only
  candidate across all blur scales.
- Raising wave depth without reducing gain increased MAE; lowering gain
  without raising depth softened 2-3 pixel detail.

## Risks and follow-up

- This is a software subtractive-prediction result at `512 px`; paper spread,
  absorbency, pen pressure, and measured ink transmittance still require
  physical four-pen overlay validation.
- The tuned recipe is specific to Golden Sunset at 152%, 4 mm pitch, 0.95 mm
  pen, and the `0.98` threshold.

## Files

- External preset:
  `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie-v2-sine-color-4mm-14in-152pct.cmyk-preset.json`
- `docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`
- `v2/README.md`
- `docs/project/ROADMAP.md`
- `docs/project/ENGINEERING_LOG.md`
- Generated change indexes.
