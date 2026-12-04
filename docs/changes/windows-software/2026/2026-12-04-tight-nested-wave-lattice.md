---
id: WSW-20261204-001
date: 2026-12-04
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
  - tight-lattice
  - nested-rows
  - shadow-density
  - clearance
related:
  - WSW-20261203-007
  - WSW-20261203-006
  - ADR-009
  - ADR-015
  - ADR-016
---

# Add a tight nested Wave lattice

## Summary

**Variable-depth Wave - fidelity (tone density)** now supports approximately
`1 mm` row spacing instead of requiring the normal `0.25 mm` visual gap
between neighboring pen envelopes.

The saved recipe is:

| Setting | Value |
|---|---:|
| Style | Variable-depth Wave - fidelity (tone density) |
| Pen width | `0.95 mm` |
| Dot pitch | `0.90 mm` source |
| Artwork scale | `110 %` |
| Effective pitch | `0.99 mm` |
| Fidelity edge allowance | `0.01 mm` |
| Exact clearance target | `0.96 mm` |
| Wave period | `4 x pitch` |
| Period variation | `100 %` |
| Wave density | `300 %` |
| Depth intensity | `200 %` |
| Dot size | `100 %` |
| Black weight | `25 %` |
| Row order | Rows ascending |

## Reason

The owner asked for approximately `1 mm` separation and much stronger
dark-region density. The previous `0.25 mm` Wave edge gap made the smallest
legal spacing about `1.23 mm`, and the tone-density curve increased highlights
and shadows too evenly.

## Implementation

- Add a fidelity-only `0.01 mm` minimum edge allowance. Other Wave styles keep
  the existing `0.25 mm` gap.
- Permit the tight lattice without applying the normal `1.05` pitch scaler or
  analytic envelope reserve. The physical pen width plus `0.01 mm` edge
  allowance produces a `0.96 mm` exact minimum effective pitch for a `0.95 mm`
  pen.
- Keep the integer baseline lattice and use one shared nested phase and
  displacement at every row. This preserves parallel `0.99 mm` separation and
  usable waveform height; the exact finite-segment check remains authoritative.
- Strengthen the density curve above `100 %` with a mid-tone-centred smooth
  expansion. At `300 %`, dark cells reach full retention substantially sooner
  than light and middle cells. Cap high-gain retention at `72 %` so shadows
  retain alternating gaps for the nested carrier.
- Record `wave_lattice_min_edge_gap_mm: 0.01` and
  `wave_tight_lattice: true` in fidelity manifests.
- Update **Match pen** so the smallest detail pitch is rounded upward in
  `0.01 mm` paper-space steps rather than being rejected by the former visual
  edge gap.

## Verification

- The tight-lattice regression emits the `0.99 mm` effective lattice without
  an error, proves visible baselines stay on that grid, and checks adjacent
  finite segments against the `0.96 mm` physical pen-plus-edge envelope.
- Existing compressed-tone and high-density tests confirm dark areas retain
  materially more rows than light areas.
- The saved fidelity recipe is expected to produce a denser shadow field while
  preserving the fixed image frame and stationary K/Y/C/M screen angles.
- The live Qt preview at `0.90 mm` source pitch reports `238,322` moves and an
  estimated `3 h 1 m` controller time.
- The production oracle reports worst-region structure correlation `0.207`,
  edge correlation `0.045`, and median peak-to-peak amplitude `0.348 mm`.
  Structure passes, while edge and the normal `0.50 mm` region-amplitude gate
  still fail. Shared phase recovered most of the height lost by independent
  row scaling, but the `1 mm` lattice remains tighter than the normal gate.
- Focused CMYK coverage passes `221 / 221`. Complete converter discovery
  passes `776` tests in `196.157 s` with one expected OpenGL-context skip.
- A physical coupon remains required to judge ink spread, overprint, and
  whether the sub-pen paper gap remains visible after the pen contacts paper.

## Struggles and rejected approaches

- Keeping the normal `0.25 mm` edge gap cannot produce a `1 mm` lattice with
  the installed `0.95 mm` pen.
- The tight lattice necessarily removes most same-column amplitude headroom
  between adjacent visible rows. Trying to preserve full nested amplitude
  there would cross strokes.
- Density was not increased by lowering the ink floor or allowing overlap;
  shadow fill comes from ordered row retention and the exact clearance pass.

## Risks and follow-up

- The physical stroke may spread into the nominal `0.05 mm` pen-edge gap.
  Verify the dry result before treating the visible row separation as proven.
- Four crossing screen angles may still obscure fine facial detail.
- The tight lattice reduces the available waveform height dramatically. If the
  nested wave appearance matters more than `1 mm` row count, the next step is
  a wider pitch or a finer pen, not removing the clearance guard.
- The current software envelope proves centerline separation, not paper
  absorption or felt-tip bleed.

## Files

- `software/converter_core/wave_rows.py`: tight fidelity pitch rule and
  shadow-biased density response.
- `software/converter_core/cmyk.py` and
  `software/generator_tabs/cmyk_tab.py`: fidelity clearance semantics,
  matching, tooltips, and manifest metadata.
- `software/tests/test_wave_rows_geometry.py`,
  `software/tests/test_cmyk_tab.py`, and
  `software/tests/test_cmyk_wave_fidelity.py`: tight-lattice and density
  regressions.
- `tools/cmyk_wave_fidelity.py`: saved tight recipe and matching oracle
  clearance.
- `software/README.md`, `docs/integration/INTERFACES.md`, ADR-015,
  `docs/testing/TEST_PLAN.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and verification.
