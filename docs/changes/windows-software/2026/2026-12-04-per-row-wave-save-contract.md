---
id: WSW-20261204-009
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/motion_check.py
  - software/converter_core/gcode.py
  - software/converter_core/gcode_overlay.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_program_set_identity.py
  - software/tests/test_cmyk_tab.py
  - software/tests/test_gcode_overlay.py
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - wave-even
  - per-row-tone
  - gcode-save
  - fixed-baselines
  - overlay-audit
  - frame-center
  - auto-fit
  - regression
  - physical-validation-pending
related:
  - WSW-20261204-008
  - ADR-010
  - ADR-013
  - ADR-016
---

# Make per-row Wave sets save and audit

## Summary

The fitted per-row-tone CMYK portrait now completes its four-file save,
contains the required fixed-baseline Wave contract, passes the final-coordinate
spacing audit, and passes the post-save software overlay audit.

## Reason

The first save attempt exposed three independent precision or classification
problems:

1. Auto-fit produced a frame center of `124.73363620130698 mm`, while the
   G-code header correctly serialized `124.734 mm`. The identity validator
   compared those values with a `1e-6 mm` tolerance and rejected the set.
2. Per-row-tone equidistant rows tagged their baselines as
   `per_row_tone_baselines`. That tag was not classified as a fixed paper
   baseline, so the G-code omitted the header and row annotations that the
   CMYK save preflight requires.
3. The post-save overlay audit reconstructed its expected center from a
   separately rounded tab settings copy (`124.73 mm`) instead of the final
   analyzed program identity (`124.734 mm`).

## Implementation

- Program-set frame-center validation now accepts the half-step rounding error
  implied by the three-decimal G-code header. Cross-program center equality
  remains strict because every parsed program uses the same serialized value.
- `per_row_tone_baselines` is treated as a fixed paper baseline for the final
  G-code contract. The emitted header and per-row annotations therefore reflect
  the real invariant: uniform baselines with variable instantaneous envelopes.
- The post-save overlay audit receives the first analyzed program's final
  frame center. It no longer compares emitted geometry against an
  independently rounded tab copy.

## Verification

- Complete converter discovery passes `790` tests in `243.577 s` with one
  expected OpenGL-context skip.
- The live fitted preview completes in `6.5 s` with `337,002` moves and an
  estimated controller time of `8 h 42 m 30 s`.
- The generated set
  `Golden Sunset Winter Family Selfie-wave-fitted-cmyk-set.json` contains cyan,
  magenta, yellow, and black programs plus its version-7 manifest.
- `tools/check_cmyk_wave_spacing.py` passes all four inks at final paper pitch
  `1.7837 mm`. Baseline residuals are `0.001417 / 0.001132 / 0.000872 /
  0.000063 mm` for C/M/Y/K.
- The corrected overlay audit passes software registration, program identity,
  machine frame, reach, and pen-offset checks. Physical four-pen registration
  remains pending.

## Struggles and rejected approaches

- Increasing the global frame-center tolerance enough for `124.73` versus
  `124.734` would have hidden a separate reconstruction error instead of using
  the final analyzed value.
- Removing the fixed-baseline header requirement for per-row-tone rows would
  weaken the spacing checker and contradict the manifest's
  `preserve_fixed_row_baselines` contract.
- Reusing the tab's effective settings for the post-save audit was rejected
  because auto-fit finalization can round that copy after the programs are
  analyzed.

## Risks and follow-up

- Physical paper still must verify ink spread, overprint, bed positioning, and
  whether the roughly `8 h 43 m` plot is acceptable.
- Per-row phase divergence leaves variable instantaneous gaps. The software
  clearance and spacing audits pass, but the physical pen-plus-edge separation
  is not yet observed.

## Files

- `software/converter_core/motion_check.py`: accepts the serialized
  three-decimal frame center while retaining strict cross-program identity.
- `software/converter_core/gcode.py`: classifies per-row-tone baselines as the
  fixed-baseline contract.
- `software/converter_core/gcode_overlay.py`: accepts the final analyzed frame
  center for post-save identity auditing.
- `software/generator_tabs/cmyk_tab.py`: passes the final program identity into
  the overlay audit.
- `software/tests/test_program_set_identity.py`,
  `software/tests/test_cmyk_tab.py`, and
  `software/tests/test_gcode_overlay.py`: lock down the three regressions.
- `software/README.md`: records the current save and audit behavior.
- `docs/project/ENGINEERING_LOG.md`: records this milestone and its verification.
