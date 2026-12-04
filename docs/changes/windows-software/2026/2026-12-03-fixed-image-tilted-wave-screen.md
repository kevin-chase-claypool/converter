---
id: WSW-20261203-005
date: 2026-12-03
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/cmyk.py
  - software/converter_core/gcode_overlay.py
  - software/converter_core/settings.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_check_cmyk_wave_spacing.py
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
  - stationary-a
  - fixed-image
  - tone-density
  - paper-frame
  - gcode
related:
  - WSW-20261203-006
  - WSW-20261203-004
  - WSW-20261203-003
  - ADR-009
  - ADR-016
---

# Keep the image fixed while tilting Wave screens

> Updated by `WSW-20261203-006`: the fixed-image contract remains current, but
> the final fidelity amplitude, antiphase density, and accepted visual recipe
> are superseded by the absolute-tone depth follow-up.

## Summary

Stationary-angle CMYK Wave now keeps every ink's image mask in one fixed paper
frame. Only the sinusoid direction changes:

| Ink | Paper screen angle |
|---|---:|
| Black | `0°` |
| Yellow | `22.5°` |
| Cyan | `45°` |
| Magenta | `67.5°` |

Each paper-frame screen is pre-rotated into the parked bed frame. The bed
angle then restores the common image position while retaining the requested
sinusoid tilt. Each file still makes one startup A move, then draws with X/Y
only.

The same contract now covers **Variable-depth Wave - fidelity (tone density)**.
That mode lets dark image regions retain more visible rows while light regions
skip rows on the fixed safety grid. The owner recipe uses `1.50 mm` source
pitch at `110 %`, or `1.65 mm` effective pitch.

## Reason

The prior implementation achieved angular separation by rotating each entire
ink plate with the bed. The owner clarified that this is wrong: the portrait
must remain stationary, and the stationary bed angle should rotate only the
sinusoid screen.

The owner also observed that exact equidistant rows have uniform visible row
count by definition. Tone-density fidelity is the production mode that varies
row density while retaining a fixed underlying safety lattice.

## Implementation

- Production Wave paper-screen angles are now the prescribed K/Y/C/M angles,
  not zero.
- `parked_a_rotates_xy` is enabled for these modes, pre-rotating each
  paper-frame X/Y program into the bed frame before the parked bed restores the
  paper image.
- The fast preview now renders the paper composition directly, so the image
  stays upright and the sinusoidal families carry the angular difference.
- Manifest, overlay audit, checker, and fidelity oracle semantics now describe
  `shared_paper_frame_bed_rotated_xy`.
- Tone-density fidelity participates in the same fixed-image stationary-angle
  contract.

## Verification

- Focused CMYK tab, fidelity, spacing-checker, and overlay tests pass
  `190 / 190`.
- The live converter preview at `1.65 mm` effective pitch shows an upright
  four-color image with different sinusoid families.
- Isolating the black layer shows the portrait upright while dark regions
  retain more horizontal rows and light regions skip rows.
- The saved image sidecar stores `waves_fidelity`, `1.50 mm` source pitch at
  `110 %`, and **Leave white areas empty**.
- Complete converter discovery passes `767` tests in `182.583 s` with one
  expected OpenGL-context skip. Documentation validation passes for all `585`
  change notes.

## Struggles and rejected approaches

- Rotating the complete plate in preview made the angular families visible but
  violated the owner's fixed-image requirement.
- Keeping zero-degree bed-frame rows and marking A stationary produced a
  correct G-code contract but the wrong visual transform.
- Exact equidistant rows cannot vary visible row count while preserving one
  row at every configured pitch. The tone-density mode is used for that
  requirement.

## Risks and follow-up

- The pre-rotated X/Y geometry differs for each parked-angle file even though
  its reconstructed paper image is common. Checkers must recover paper
  coordinates using the fixed A angle, not compare raw machine X/Y.
- A physical four-pass coupon must confirm image position, row-density
  response, angular spread, registration, and overprint.
- Source-white gating still models pixels, not physical ink bleed.

## Files

- `software/converter_core/cmyk.py`: paper-screen angle map for all stationary
  production Wave styles.
- `software/generator_tabs/cmyk_tab.py`: fixed-image preview, pre-rotated X/Y
  plan, stationary A, manifest, and status contract.
- `software/converter_core/gcode_overlay.py` and
  `software/converter_core/settings.py`: paper-angle audit semantics and
  explicit bed-frame transform documentation.
- `tools/check_cmyk_wave_spacing.py` and `tools/cmyk_wave_fidelity.py`:
  fixed-image checks and paper-frame reconstruction.
- `software/tests/*`: regressions for fixed paper image, tilted screens,
  stationary A, and checker behavior.
- `software/README.md`, interface/test/roadmap/log documents, and ADR-009/016:
  current behavior and pending physical verification.
