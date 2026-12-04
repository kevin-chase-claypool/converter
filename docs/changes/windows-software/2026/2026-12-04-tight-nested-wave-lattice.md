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
  - software/tests/test_check_cmyk_wave_spacing.py
  - tools/check_cmyk_wave_spacing.py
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
| Fidelity edge allowance | `0.00 mm` |
| Centerline contact policy | Tangent allowed; crossing forbidden |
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

- Add a fidelity-only centerline-nonintersection mode. Other Wave styles keep
  the existing `0.25 mm` pen-plus-edge envelope.
- Permit the tight lattice without applying the normal `1.05` pitch scaler or
  pen-envelope reserve. A zero-reserve centerline contract allows a lower crest
  to touch the trough above it while rejecting every order reversal.
- Keep the integer baseline lattice and give every fidelity row its own local
  period from the scene tone on that row. Adjacent rows start in antiphase;
  dark areas tighten and light areas stretch independently. The noncrossing
  search retains the largest common waveform scale that keeps all visible rows
  ordered.
- Check every visible row pair whose bounds can interact, rather than only
  consecutive visible entries. Density gating can remove the row between two
  fragments that still overlap in X, and that skipped row previously hid a
  crossing from the checker.
- Strengthen the density curve above `100 %` with a mid-tone-centred smooth
  expansion. At `300 %`, dark cells reach full retention substantially sooner
  than light and middle cells. Cap high-gain retention at `72 %` so shadows
  retain alternating gaps for the nested carrier.
- Record `wave_lattice_min_edge_gap_mm: 0.0`,
  `wave_clearance_mode: centerline_nonintersection`, and
  `centerline_contact_policy: tangent_allowed_crossing_forbidden`, plus
  `wave_tight_lattice: true` in fidelity manifests. The phase mode records
  `per_row_scene_tone_variable_period_noncrossing_density`.
- Update **Match pen** so the smallest detail pitch is rounded upward in
  `0.01 mm` paper-space steps rather than being rejected by the former visual
  edge gap.

## Verification

- The tight-lattice regression emits the `0.99 mm` effective lattice without
  an error, proves adjacent baselines remain one pitch apart, and checks
  noncrossing order. A direct tangent/contact regression allows a lower crest
  to meet an upper trough and rejects a crest that passes through it.
- A tight tone-gradient regression proves dark rows produce materially more
  zero crossings than light rows, so periods actually vary with local tone.
- A saved-program checker regression proves tangent contact passes and an
  actual crossing fails under the zero-reserve manifest contract.
- Existing compressed-tone and high-density tests confirm dark areas retain
  materially more rows than light areas.
- The saved fidelity recipe is expected to produce a denser shadow field while
  preserving the fixed image frame and stationary K/Y/C/M screen angles.
- A headless fixed-bed witness generates `332,940` drawing moves across the
  four inks. The exact live Qt move/time estimate must be re-read after the app
  restarts because the prior `238,322` estimate belonged to the shared-carrier
  implementation.
- At 1024-pixel software comparison, the production oracle reports structure
  correlation `0.730` and edge correlation `0.145`. Both detail gates pass, but
  luminance/color/coverage gates and one regional cycle gate remain open. The
  all-row aggregate amplitude metric is not used here because fixed-bed screen
  angles other than K are measured in the wrong local frame; the K witness
  reports `0.875 mm` median peak-to-peak and `18` median cycles.
- Focused CMYK and saved-program coverage passes `216 / 216`. Complete
  converter discovery passes `779` tests in `234.018 s` with one expected
  OpenGL-context skip.
- Generated documentation indexes validate all `588` change notes.
- A physical coupon remains required to judge ink spread, overprint, and
  whether the sub-pen paper gap remains visible after the pen contacts paper.

## Struggles and rejected approaches

- Keeping the normal `0.25 mm` edge gap cannot produce a `1 mm` lattice with
  the installed `0.95 mm` pen.
- Preserving the full pen-footprint gap at this pitch flattened the shared
  carrier, so tight fidelity now guarantees noncrossing centerlines rather
  than nonoverlapping physical ink footprints.
- Density was not increased by lowering the ink floor or allowing overlap;
  shadow fill comes from ordered row retention and the exact clearance pass.

## Risks and follow-up

- Physical ink footprints can overlap even while centerlines only touch or
  remain separate. At `0.95 mm` pen width and `0.99 mm` pitch, the straight
  baseline already leaves only `0.04 mm` nominal centre gap; wave movement and
  felt-tip spread can close it. Verify the dry result before accepting the mode
  as a physical screen.
- Four crossing screen angles may still obscure fine facial detail.
- A noncrossing family cannot retain unlimited height while rows stay tangent
  at one-millimetre spacing. If peak-to-trough height matters more than row
  count, widen the pitch or use a finer pen; do not allow crossings.
- The current software envelope proves nonintersection, not physical pen
  footprint separation, paper absorption, or felt-tip bleed.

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
- `software/tests/test_check_cmyk_wave_spacing.py` and
  `tools/check_cmyk_wave_spacing.py`: independent saved-program ordering audit.
- `tools/cmyk_wave_fidelity.py`: saved tight recipe and matching oracle
  clearance.
- `software/README.md`, `docs/integration/INTERFACES.md`, ADR-015,
  `docs/testing/TEST_PLAN.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and verification.
