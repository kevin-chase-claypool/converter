---
id: WSW-20261203-002
date: 2026-12-03
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/wave_rows.py
  - software/converter_core/cmyk.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_wave_rows_geometry.py
  - software/tests/test_cmyk_tab.py
  - tools/cmyk_wave_fidelity.py
  - samples/gcode/cmyk-variable-depth-wave-coupon.gcode
  - software/README.md
tags:
  - cmyk
  - wave-screen
  - fixed-baselines
  - nested-rows
  - shared-scene-tone
  - antiphase
  - tone-frequency
  - sine
  - clearance
related:
  - WSW-20261127-004
  - WSW-20261127-010
  - ADR-009
---

# Nest fixed-baseline CMYK sinusoids on shared scene tone

## Summary

**Variable-depth Wave - fixed baselines** now renders one nested sinusoidal
lattice for the complete CMYK set. All four inks use the same 0-degree row
family, phase seed, and scene-luminance tone field. Adjacent rows start in
antiphase so a crest approaches the neighbouring trough. Separated channel
coverage remains the draw mask, so color and GCR still decide where each pen
puts ink.

## Reason

The first correction made phase row-local but kept the four traditional CMYK
screen angles and different seeds. The live preview consequently became four
intersecting wave families: horizontal and diagonal lines crossed instead of
nesting into adjacent rows. Per-ink coverage also weakened the tonal drive in
low-coverage plates. The owner's reference shows dense parallel wave rows,
with dark image regions tightening and deepening the same orderly lattice.

## Implementation

- The CMYK tab generates all four `waves_fixed` layers at `0` degrees with the
  same seed.
- The tab passes `tones["depth"]`, the common scene-luminance darkness, as the
  wave-depth field. Each ink's own separated coverage remains the line-present
  mask.
- Adjacent row phases start at `0` and `pi`. Each row then accumulates its
  local period from the shared scene tone using
  `1 + period_variation * (tone - 0.5)`.
- The image-wide frequency modulation remains the common base rhythm.
- Row-local phases can differ, so the requested crest is capped at half of the
  remaining same-column clearance. This leaves room for two rows at opposite
  phases and keeps the existing pen-plus-edge geometry physically meaningful.
- The exact finite-segment clearance loop remains authoritative. It can still
  damp a participating row where slope, fragmentation, or a local pair needs
  more room.
- `waves_fidelity` retains its shared phase carrier, contrast spikes, and
  tone-density row selection.
- The save worker prepares row-lock compensation and validates emitted program
  identities at the same `0`-degree angle for every ink.
- Manifest fields record
  `wave_phase_mode: shared_nested_scene_tone_rows`,
  `wave_row_lattice_mode: shared_nested_scene_tone_rows`, zero-degree
  `screen_angles_deg`, and the fixed-phase amplitude fraction.

## Verification

- `software.tests.test_cmyk_tab.ScreeningTests`: `66 / 66` pass.
- `software.tests.test_wave_rows_geometry`: `21 / 21` pass.
- `software.tests.test_cmyk_wave_fidelity`: `20 / 20` pass.
- A synthetic `0.10-0.90` vertical tone gradient at the live `2.20 mm` pitch
  changes dark-row cycle counts from `0` to `89` in the focused fixture while
  the output retains fixed pitch and exact pen clearance.
- A fixed-baseline integration save now passes the final-coordinate Wave
  checker with all four emitted row angles at `0` degrees.
- The live converter builds the four-color preview without cross-angle
  families. A source run at period `2 x pitch`, variation `100 %`, and depth
  intensity `200 %` visually matches the nested reference structure.
- Complete converter discovery passes `756` tests with one expected OpenGL
  skip.

## Struggles and rejected approaches

- Keeping four screen angles makes nesting visually impossible: even correct
  rows from different inks must intersect.
- Independent sine phases create a fabric-like grid and do not read as one
  coherent wave lattice.
- Keeping period drive on each separated ink plate leaves black and other low
  coverage inks with tiny or flat ripples although the scene tone is strong.
- Independent random row phases distorted the college-ruled lattice and forced
  an unnecessarily large pitch gate.
- Bypassing the clearance check restores large waves but can overlap the pen
  envelope, so it is not production output.

## Risks and follow-up

- At a pitch barely above the pen envelope, shared nested rows intentionally
  use gentler crests. Increasing Dot pitch gives the waveform more usable
  height.
- The source-reference match is visual/software geometry only. Physical ink
  spread, registration, and a nested-wave coupon remain open.
- A long fixed-baseline recipe saved before this change keeps its stored
  period and controls; reopen Preview after restarting the converter to use
  the shared nested lattice.

## Files

- `software/converter_core/wave_rows.py`: antiphase row phases, shared tone
  accumulation, arbitrary-phase amplitude budget, and clearance notes.
- `software/converter_core/cmyk.py`: re-exports the fixed-phase amplitude
  fraction used by the manifest.
- `software/generator_tabs/cmyk_tab.py`: shared angle, seed, scene-depth
  routing, save-worker angle, tooltip, and manifest evidence.
- `software/tests/test_cmyk_tab.py`: shared scene depth/angle/seed, GCR
  presence, integration save, and manifest regressions.
- `software/tests/test_wave_rows_geometry.py`: antiphase nesting,
  vertical-tone cycle-density, and depth-tone fixture regressions.
- `tools/cmyk_wave_fidelity.py`: mirrors the shared scene-depth, seed, and
  zero-degree row family in its production-path screening.
- `samples/gcode/cmyk-variable-depth-wave-coupon.gcode`: regenerated with the
  nested antiphase fixed-baseline geometry.
- `software/README.md`, `docs/decisions/ADR-009-post-registration-bed-compensation.md`,
  `docs/integration/INTERFACES.md`, `docs/testing/TEST_PLAN.md`, and
  `docs/project/ROADMAP.md`: current behavior, audit fields, and acceptance
  checks.
