---
id: WSW-20261215-008
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - color-reproduction
  - wave-screen
  - golden-sunset-recipe
  - tests
tags:
  - converter-v2
  - cmyk
  - sine
  - color-reproduction
  - color-equity
  - cyan
  - yellow
  - wave-lattice
  - preset
  - tests
related:
  - ADR-085
  - ADR-089
  - ADR-090
  - ADR-093
  - ADR-094
  - WSW-20261215-007
---

# Use the all-band cyan lattice and rebalance Golden Sunset CMYK color

## Summary

The CMYK color-match Wave screen now uses one fixed nominal-band lattice for
all four channels. The Golden Sunset 152% recipe was retuned to use more cyan
and less yellow while improving source-image color reproduction.

## Reason

The previous cyan `8 mm` two-band lattice capped rendered cyan near `8%`,
leaving the warm portrait's yellow at about `59%`. The operator asked to rerun
color reproduction with a more equitable distribution. Necessity masking now
prevents unnecessary cyan, so the special sparse cyan lattice was no longer
needed to protect clean highlights.

## Implementation

- Remove the cyan row-stride exception in `CmykWaveColorScreen`; C, M, Y, and
  K each use every fixed paper band (`4 mm` at the default pitch).
- Preserve fixed baselines, constant clearance-capped envelopes, shared
  carrier phase, global phase integration, and the `0.06` necessity floor.
- Retune the external Golden Sunset preset to:
  - `FidelityDensityGain = 0.82`;
  - `WaveDepthIntensity = 1.12`;
  - ink gamma `0.95`;
  - C/M/Y/K weights `100/100/95/90%`;
  - unchanged GCR `100%`, ink limit `3.2`, and white threshold `0.98`.
- Keep all screen angles, pen width, `4 mm` pitch, Manual 152% placement,
  common origin, and fixed-bed-angle motion contract unchanged.

## Verification

- Rendered mean coverage changed from
  `0.078 / 0.505 / 0.589 / 0.406` to `0.136 / 0.460 / 0.514 / 0.378`
  C/M/Y/K. Cyan rises `5.8` points and yellow falls `7.5` points.
- Against the adjusted source image (not merely the old separation target):

  | Blur | Channel corr | Global corr | RGB MAE |
  |---:|---:|---:|---:|
  | 2 px | `0.673 -> 0.700` | `0.762 -> 0.770` | `0.144 -> 0.139` |
  | 3 px | `0.815 -> 0.840` | `0.865 -> 0.884` | `0.102 -> 0.092` |
  | 6 px | `0.918 -> 0.926` | `0.927 -> 0.946` | `0.076 -> 0.061` |
  | 12 px | `0.933 -> 0.937` | `0.937 -> 0.957` | `0.069 -> 0.052` |

- The 512 px preview reports `458` rows / `1,906` marks. The regenerated
  Manual 152% export publishes four audited programs (`1,924` marks /
  `445,346` points), up from `1,350` marks / `417,452` points because cyan now
  occupies every band.
- Manifest and registration audits pass with zero errors. Every program starts
  at common `X0 Y0 A0`, emits zero later A words, and stays within `177.8 mm`
  reach: maximum ink K `177.024`, C `176.989`, M `176.948`, Y `176.875 mm`.
- Debug and Release suites pass `366/366`; Release build has zero warnings and
  zero errors. Updated Wave tests require `4 mm` baseline gaps for every
  channel and verify between-baseline detail response on the denser cyan rows.

## Struggles and rejected approaches

- A more aggressive continuous separation reached cyan/yellow `0.261/0.544`,
  but clearance-limited cyan rendering sat below `0.19` and composite RGB MAE
  worsened. That mix was rejected.
- Raising depth or lowering gain alone could not overcome the cyan `8 mm`
  lattice ceiling without damaging detail or increasing error.
- Yellow reductions beyond the selected mix lowered some correlations and
  increased RGB error; the selected recipe improves every measured metric
  instead.

## Risks and follow-up

- The denser cyan lattice increases mark count, pen cycles, file size, and
  physical ink demand. Software scores do not measure drying, bleeding, or
  overprint saturation.
- The operator stated on 2026-12-15 that they do not plan to test physical
  four-pen overlay or drying behavior. Those checks are waived/deferred rather
  than blocking; no claim is made that they passed, and the residual physical
  risk is accepted by the operator.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`
- External Golden Sunset preset under `C:\Users\jacks\Downloads`
- `docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`
- `docs/decisions/ADR-090-gate-fixed-sine-rows-by-channel-necessity.md`
- `docs/decisions/ADR-094-single-nominal-band-wave-lattice-for-all-cmyk-channels.md`
- `docs/README.md`, `software/README.md`, `v2/README.md`
- `docs/project/ROADMAP.md`, `docs/project/ENGINEERING_LOG.md`, and generated
  change indexes.
