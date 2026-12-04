---
id: WSW-20261203-006
date: 2026-12-03
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/cmyk.py
  - software/converter_core/wave_rows.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_cmyk_tab.py
  - software/tests/test_wave_rows_geometry.py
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
  - tone-density
  - wave-depth
  - antiphase
  - local-contrast
  - clearance
related:
  - WSW-20261203-005
  - WSW-20261127-010
  - ADR-009
  - ADR-015
---

# Restore visible tone-driven depth in fidelity Wave rows

## Summary

**Variable-depth Wave - fidelity (tone density)** now keeps visibly large,
nested sinusoids inside dark scene regions. Absolute smoothed image darkness
drives the broad wave height, immediate adjacent contrast adds sharp local
spikes, and each row uses its local tone to tighten cycles in shadows and
stretch them through highlights. Adjacent rows remain in antiphase.

The accepted owner recipe is:

| Setting | Value |
|---|---:|
| Style | Variable-depth Wave - fidelity (tone density) |
| Dot pitch | `2.50 mm` source |
| Artwork scale | `110 %` |
| Effective pitch | `2.75 mm` |
| Wave period | `2.5 x pitch` |
| Period variation | `65 %` |
| Wave density | `200 %` |
| Depth intensity | `200 %` |
| Dot size | `100 %` |
| Row order | Rows ascending |
| White paper | Leave white areas empty |

## Reason

The prior fidelity amplitude followed only immediate adjacent contrast.
Uniformly dark face and clothing therefore had almost no waveform height even
though those regions occupied many dark image pixels. A separate live case
used `1.32 mm` effective pitch with a `0.66 mm` wave period; the steep carrier
left the pen-plus-edge limiter almost no vertical budget and appeared as tiny
ripples.

The same implementation also retained one shared frequency for every row.
Absolute tone could change row presence and height, but the visible wave
cycles did not become denser in dark areas or longer in light areas. The owner
asked for both broad dark-region depth and local density variation.

## Implementation

- Preserve the smoothed absolute scene-tone field before the centered
  Depth-intensity curve is applied.
- In fidelity mode, use a monotone absolute-tone response for the base
  amplitude. `Depth intensity` above `100 %` applies a bounded power curve;
  immediate adjacent contrast remains an additive spike above that base.
- Keep source white at zero amplitude. There is no fixed nonzero floor in
  light areas.
- Give every row its own tone-driven phase progression in fixed-baseline and
  fidelity modes. Even rows and odd rows start one half-cycle apart, producing
  crest-to-trough nesting instead of parallel translated curves.
- Use the row's local scene tone to shorten the period in dark areas and
  lengthen it in light areas. Fidelity's ordered cell gates still decide where
  light ink coverage is omitted.
- Keep the exact finite-segment clearance pass authoritative. Short density
  fragments that would otherwise disappear entirely after endpoint trimming
  remain in the clearance audit.
- Add a direct **Wave density** control that scales candidate-row retention.
  It fills or opens the waveform field without moving row baselines, changing
  pitch, or forcing Period variation and Depth intensity to their extremes.
- Record `wave_amplitude_mode:
  absolute_scene_tone_with_local_contrast_spikes` and
  `wave_phase_mode: per_row_scene_tone_antiphase_with_density` in the CMYK set
  manifest.
- Update the fidelity tool's recommended recipe to the accepted `2.50 mm`,
  `2.5 x`, `65 %`, `200 %`, `100 %` settings.

## Verification

- Wave-row geometry tests pass `25 / 25`. The uniform-`0.80` dark field keeps
  more than `1.0 mm` median peak-to-peak after antiphase clearance; the dark
  quarter of a vertical tone gradient produces `55` median crossings per row
  versus `29` in the light quarter.
- At a fixed sparse tone, Wave density `200 %` retains more than three times
  the candidate-row samples of `100 %`; the saved sidecar round trip preserves
  the setting.
- The short-fragment clearance regression proves that a run which cannot leave
  interior segments after normal endpoint trimming is still checked in full.
- Reloaded Qt preview at the accepted recipe reports `59,427` preview moves.
  Isolating black shows an upright portrait, visibly tall nested waves across
  dark face and clothing, denser dark-region cycles, longer/sparser cycles
  through lighter regions, and blank source white.
- Focused CMYK tab, fidelity, spacing-checker, and overlay coverage passes
  `191 / 191`.
- Complete converter discovery passes `772` tests in `183.128 s` with one
  expected OpenGL-context skip.
- `tools/cmyk_wave_fidelity.py --recipe fidelity-recommended` uses the same
  final visual settings as the live recipe.
- A physical four-pass coupon remains required for bleed, overprint,
  registration, and paper-level density judgement.

## Struggles and rejected approaches

- Contrast-only amplitude made uniform dark regions mathematically flat.
- Adding absolute tone while retaining one shared phase restored dark height
  but left cycle density visually uniform across rows.
- Increasing contrast gain alone could not overcome the clearance limit at a
  short period and dense pitch.
- Longer pitch with a very short period still produced cramped ripples; the
  accepted result opens both the row pitch and the base period.

## Risks and follow-up

- Antiphase nesting and exact clearance reduce peak-to-peak height relative to
  parallel translated rows. The recommended `2.75 mm` effective pitch is
  intentional; a tighter pitch can make the result smaller again.
- Tone-density gating remains an artistic screen rather than a proof of
  process-color fidelity. It can add visible blank cells in highlights.
- Root, gap, pen force, paper absorption, felt-tip bleed, and four-pass
  registration still require physical evidence.

## Files

- `software/converter_core/wave_rows.py`: absolute-tone amplitude, per-row
  tone-driven antiphase winding, and short-fragment clearance coverage.
- `software/converter_core/cmyk.py` and
  `software/generator_tabs/cmyk_tab.py`: production semantics, tooltip, status,
  and manifest metadata.
- `software/tests/test_wave_rows_geometry.py` and
  `software/tests/test_cmyk_tab.py`: depth, frequency, density, clearance, and
  manifest regressions.
- `tools/cmyk_wave_fidelity.py`: accepted recommended recipe.
- `software/README.md`, interface/test/roadmap/log documents, and ADR-015:
  current behavior, verification, and the pending physical gate.
