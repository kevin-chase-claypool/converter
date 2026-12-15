# ADR-087: Fix calibrated CMYK sine excursion so tone cannot pull rows

> Superseded by ADR-088 and `WSW-20261215-001`: the fixed excursion removed
> calibrated tone response and unacceptable facial/color detail. The shared
> carrier remains, while tone-dependent calibrated amplitude is restored.

- Status: superseded
- Date: 2026-12-14
- Superseded by: ADR-088
- Amends: ADR-086
- Related: ADR-078, ADR-079, ADR-082, ADR-084

## Context

The shared-carrier fix left one source of apparent striation: the calibrated
tone shape still increased a row's amplitude in darker image regions. Rows
therefore bent farther from their baselines wherever the image was dark and
flattened where it was light. The nominal baselines remained 3 mm apart, but
the drawn curves were not stationary relative to those baselines.

At a 3 mm paper pitch, variable row depth is also visually the dominant
pattern. The operator correctly identified the dark-region pull as the cause.

## Decision

- Give every `waves_color` row the same calibrated excursion:
  `0.30 * pitch * DotScale * WaveDepthIntensity`, still bounded to `0.48` of
  pitch. Tone no longer changes vertical amplitude.
- Keep image tone in the calibrated carrier frequency and deterministic
  whole-row gating. Darker regions receive different winding density without
  moving farther above or below the baseline.
- Retain the shared phase-modulated carrier, uniform 3 mm baselines,
  production parked angles, coverage calibration, dense-pitch gain, sub-row
  probes, and **Wave - equidistant color match** label.
- Keep the `8 x 8` rotated-grid (`64` sample) preview from ADR-086.

## Consequences

- Every row has the same bounded vertical excursion. Dark image regions no
  longer pull nearby rows farther away from their baselines.
- The continuous row reward is paid in winding density and row selection,
  not variable wave height.
- The extreme-tone coverage range narrows slightly versus the old
  tone-dependent-depth formula, while the Golden Sunset 3 mm color coverage
  remains close to the separated target.
- Physical four-pen overlay validation remains open.

## Verification

- The new amplitude regression uses half-light/half-dark rows and verifies
  that row RMS excursion stays within `0.06 mm` across tones.
- Horizontal-detail and between-baseline-probe regressions now verify
  frequency/phase response with equal left/right excursion rather than depth
  amplification.
- Complete Debug and Release suites pass `358/358`.
- The WPF/OpenGL runtime probe passes with `64/64` samples, complete
  framebuffer, and `NoError`.
- Golden Sunset at Manual 200%, 3 mm pitch, and 512 px renders effective
  C/M/Y/K coverage `0.159 / 0.526 / 0.556 / 0.328` against target
  `0.107 / 0.496 / 0.579 / 0.316`. RGB correlation/MAE is
  `0.760/0.133`, `0.874/0.103`, and `0.912/0.089` at 3/6/12 px blur.
- The Manual 160% export publishes four programs with 727 marks / 538,358
  points, zero configured-reach problems, and maximum ink radii K `177.027`,
  C `176.990`, M `176.950`, and Y `176.875 mm`, all inside `177.8 mm`.
