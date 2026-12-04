---
id: WSW-20261203-004
date: 2026-12-03
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/cmyk.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_cmyk_tab.py
  - software/tests/test_cmyk_wave_fidelity.py
  - tools/check_cmyk_wave_spacing.py
  - tools/cmyk_wave_fidelity.py
  - software/README.md
  - docs/integration/INTERFACES.md
  - docs/testing/TEST_PLAN.md
  - docs/project/ROADMAP.md
  - docs/project/ENGINEERING_LOG.md
  - docs/decisions/ADR-009-post-registration-bed-compensation.md
  - docs/decisions/ADR-016-shared-a-trajectory-layer-sets.md
tags:
  - cmyk
  - wave-screen
  - equidistant-rows
  - stationary-a
  - angular-spread
  - white-paper
  - gcode
  - visual-tuning
related:
  - WSW-20261203-003
  - WSW-20261203-002
  - ADR-009
  - ADR-016
---

# Spread equidistant Wave plates with parked bed angles

## Summary

**Wave screen - equidistant rows** now uses the same stationary CMYK angle
spread as **Variable-depth Wave - fixed baselines**:

| Ink | Bed angle |
|---|---:|
| Black | `0°` |
| Yellow | `22.5°` |
| Cyan | `45°` |
| Magenta | `67.5°` |

Each G-code file makes one startup A move and then draws with X/Y only. All
four inks share one 0-degree machine-frame row family and phase seed. The
stationary bed angle spreads those otherwise shared sinusoids across four
paper directions.

The owner image recipe now uses `2.50 mm` source pitch at `110 %` artwork
scale, or `2.75 mm` effective pitch on paper, with **Leave white areas empty**
enabled. This opens enough space for the shifted wave families to remain
readable at the selected image size.

## Reason

The equidistant style still planned a shared rotating-bed trajectory and used
the ordinary per-ink screen configuration. The stale live preview consequently
packed the four inks into one dense texture instead of giving the requested
angular separation.

The requested contract is explicitly X/Y geometry with a stationary A start:
Black `0`, Yellow `22.5`, Cyan `45`, and Magenta `67.5` bed degrees. The
source-white requirement also applies to this sinusoidal style; white source
pixels must produce no marks.

## Implementation

- `WAVE_BED_SPREAD_STYLES` centralizes the two production Wave styles that use
  stationary per-ink A angles.
- `waves_even` now shares the 0-degree machine-frame screen angle and seed,
  forces fixed A, disables parked-A X/Y rotation, and emits one startup A
  command followed by X/Y-only motion.
- The fast CMYK preview rotates each paper-frame plate by `-A`, while saved
  layer files and G-code remain in the shared machine frame.
- Save preflight, set manifests, row-pitch status, the Wave spacing checker,
  and the fidelity oracle accept both `waves_even` and `waves_fixed` fixed-bed
  families.
- The saved image sidecar selects `waves_even`, `2.50 mm` source pitch at
  `110 %`, and **Leave white areas empty**.

## Verification

- A source-production pitch sweep rendered the saved recipe at effective
  pitches `1.76`, `2.20`, and `2.75 mm`. Mean composite intensity rose from
  `0.5185` to `0.5957` to `0.6665`, matching the intended reduction from a
  packed texture to separated sinusoid families.
- The current Qt converter loaded the new code, previewed `waves_even` at
  `2.75 mm` effective pitch, and reported the shared 0-degree family plus
  parked K/Y/C/M angles as passing.
- The four-ink preview showed horizontal, oblique, and near-vertical families.
  A black-only isolation pass retained the tone-varying horizontal sinusoids
  and blank source-white areas.
- Focused CMYK tab coverage passed `148 / 148`. Complete converter discovery
  passed `767` tests in `234.505 s` with one expected OpenGL-context skip.
  `tools\docs_index.py --check` validated all `584` change notes.

## Struggles and rejected approaches

- The old converter process was loaded before the `waves_even` change. Its
  preview looked like one dense texture even after changing controls, so the
  running GUI was closed and relaunched to load the current implementation.
- An initial multi-process pitch sweep launched from standard input failed on
  Windows because worker processes could not import the main module. The final
  sweep uses a file with a main guard and `jobs=1`.
- Keeping `1.76 mm` effective pitch preserved more coverage but made the four
  angular families merge into a darker decorative field. The `2.75 mm`
  effective pitch was selected after visual comparison.
- Rotating only the preview or repeating A on every move would not satisfy the
  requested one-startup-angle, X/Y-only machine contract.

## Risks and follow-up

- This mode intentionally rotates each entire ink image, including its tone
  mask. It improves angular spreading but does not preserve pointwise color
  registration.
- A physical four-pass coupon must confirm bare-paper behavior, overprint,
  registration-cross alignment, and the selected pitch.
- The white-paper gate models source pixels; it does not model felt-tip bleed
  or paper absorption.

## Files

- `software/converter_core/cmyk.py`: identifies both stationary-angle Wave
  styles.
- `software/generator_tabs/cmyk_tab.py`: applies fixed per-ink angles,
  preview rotation, manifest fields, status text, and preflight checks.
- `software/tests/test_cmyk_tab.py` and
  `software/tests/test_cmyk_wave_fidelity.py`: cover `waves_even` stationary-A
  behavior and paper-frame preview rotation.
- `tools/check_cmyk_wave_spacing.py` and `tools/cmyk_wave_fidelity.py`: accept
  both stationary Wave styles.
- `software/README.md`, `docs/integration/INTERFACES.md`,
  `docs/testing/TEST_PLAN.md`, `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`, and ADR-009/ADR-016: document the current
  machine contract, verification, and physical-print follow-up.
