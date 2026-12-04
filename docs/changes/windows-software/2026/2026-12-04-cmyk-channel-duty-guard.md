---
id: WSW-20261204-002
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/wave_rows.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_wave_rows_geometry.py
  - software/tests/test_cmyk_tab.py
  - software/tests/test_cmyk_wave_fidelity.py
  - tools/cmyk_wave_fidelity.py
  - software/README.md
  - docs/integration/INTERFACES.md
  - docs/decisions/ADR-015-cmyk-fidelity-wave-density.md
  - docs/testing/TEST_PLAN.md
  - docs/project/ROADMAP.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - wave-screen
  - fidelity
  - color-reproduction
  - coverage-bias
  - channel-duty
  - parked-screen-angle
  - physical-validation-pending
related:
  - WSW-20261204-001
  - WSW-20261203-007
  - ADR-015
---

# Guard Fidelity Wave colour quantity

## Summary

Variable-depth Wave fidelity now limits shared scene row duty by each ink's
actual separated quantity. The tighter `0.99 mm` lattice keeps its contrast and
wave geometry, but a weak cyan or black plate can no longer borrow the same
physical row density as a strong magenta or yellow plate.

The saved photo shows a measurable colour improvement but is not yet a full
colour-fidelity pass.

## Reason

The owner reported that the previous work improved contrast while colour
reproduction did not. In the tight fidelity path every plate used the same
scene-tone probability. Ink coverage acted only as an on/off drawing mask.
That admitted nearly the same row duty for all four inks wherever the scene was
dark. The saved portrait consequently overprinted cyan and black and shifted
hue even though its local waveform contrast had improved.

The fidelity oracle also screened Cyan, Magenta, Yellow and Black at zero
degrees. The production CMYK tab uses the prescribed parked-bed angles of
`45`, `67.5`, `22.5`, and `0` degrees, so the old benchmark was scoring a
different composite from the app.

## Implementation

- Preserve shared scene tone as the upper fidelity row-retention probability.
- Compute each plate's raw cell duty from the separated channel coverage
  divided by the estimated row-line coverage.
- When duty is below `30 %` of the scene probability, scale the scene
  probability by `duty / 0.30`. Normal and strong plates retain the scene gate.
- Keep the longer smoothed coverage field as the pen-draw mask. Only the duty
  decision uses raw per-cell coverage, so colour quantity is not averaged away
  with the waveform continuity field.
- Record `wave_density_mode:
  shared_scene_tone_with_channel_duty_guard` and
  `wave_channel_duty_full_ratio: 0.3` in new set manifests.
- Match the oracle's Wave screen angles to the production CMYK tab and align its
  recommended preset with the saved `0.95 mm` pen.

## Verification

The saved sidecar was evaluated at 1024 pixels with the same source image,
measured ink profile, and recipe. Scene-only retention is compared with the
channel-duty guard:

| Metric | Scene only | Duty guard |
|---|---:|---:|
| Structure correlation | `0.799` | `0.805` |
| Edge correlation | `0.179` | `0.188` |
| Luminance MAE | `0.293` | `0.283` |
| RGB MAE | `0.303` | `0.300` |
| Mean hue error | `77.4 deg` | `74.1 deg` |
| Cyan mean-coverage bias | `0.222` | `0.182` |
| Black mean-coverage bias | `0.313` | `0.152` |
| Chroma MAE | `33.3` | `36.3` |
| Mean Delta-E 76 | `50.8` | `52.7` |

- Wave geometry and oracle suites pass `55 / 55`.
- CMYK-tab and saved-program checker suites pass `162 / 162`.
- Complete converter discovery passes `780` tests in `350.101 s` with one
  expected OpenGL-context skip.
- The 1024-pixel oracle remains red for luminance, chroma, Delta-E, depth
  geometry, and local C/M/Y coverage MAE. The change fixes the mean cyan/black
  quantity error, not full photographic colour reproduction.

## Struggles and rejected approaches

- Channel-only duty corrected mean ink quantities but removed scene contrast
  and made the portrait too light.
- Multiplying scene probability by full ink duty underprinted magenta/yellow
  and raised lightness error.
- Per-ink threshold seeds and four-row threshold phases produced rainbow
  speckle and changed the visible row spacing.
- Reducing threshold smoothing did not improve the 512-pixel colour result and
  broke continuity/clearance regressions.
- Keeping the old oracle at zero degrees was rejected because it did not model
  the app's parked screen directions.

## Risks and follow-up

- Binary row presence remains a coarse colour-quantity control at `0.99 mm`
  with a `0.95 mm` pen. Removing hue bias through row duty can increase local
  chroma variance; the current result trades a small RGB/hue gain for a worse
  chroma-MAE and Delta-E score.
- A physical four-pass coupon is still required to judge felt-tip spread,
  overprint, paper absorption, and registration.
- The next colour experiment should target local plate allocation while
  preserving the shared scene gate, or use a finer pen/larger lattice; it must
  not be described as photographic fidelity until the saved-sidecar oracle
  passes all colour and coverage gates.

## Files

- `software/converter_core/wave_rows.py`: adds the channel-duty guard, raw duty
  field, and source-white row masking helper.
- `software/generator_tabs/cmyk_tab.py`: records the new density mode and duty
  ratio in set manifests.
- `software/tests/test_wave_rows_geometry.py`: fixes the weak-plate duty
  regression while retaining the density/contrast checks.
- `software/tests/test_cmyk_tab.py`: verifies the new manifest fields.
- `software/tests/test_cmyk_wave_fidelity.py` and
  `tools/cmyk_wave_fidelity.py`: score production parked angles and the
  `0.95 mm` recommended recipe.
- `software/README.md`, `docs/integration/INTERFACES.md`,
  `docs/decisions/ADR-015-cmyk-fidelity-wave-density.md`,
  `docs/testing/TEST_PLAN.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behaviour, evidence, and remaining
  risks.
