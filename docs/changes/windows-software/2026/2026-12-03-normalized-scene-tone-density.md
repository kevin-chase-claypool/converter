---
id: WSW-20261203-007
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
  - tone-density
  - scene-tone
  - detail
  - percentile-normalization
  - clearance
related:
  - WSW-20261203-006
  - WSW-20261203-005
  - ADR-009
  - ADR-015
  - ADR-016
---

# Make fidelity Wave density follow normalized scene tone

> Updated by `WSW-20261204-001`: the shared scene-density contract remains
> current, but the saved `1.50 mm` / `3.5 x` recipe is superseded by the tighter
> `0.99 mm` nested lattice and `300 %` shadow-biased density.

## Summary

**Variable-depth Wave - fidelity (tone density)** now visibly changes row
retention with the shared image darkness instead of saturating on each ink's
coverage. The saved detail recipe is:

| Setting | Value |
|---|---:|
| Dot pitch | `1.50 mm` source |
| Artwork scale | `110 %` |
| Effective pitch | `1.65 mm` |
| Wave period | `3.5 x pitch` |
| Period variation | `65 %` |
| Wave density | `200 %` |
| Depth intensity | `200 %` |
| Dot size | `100 %` |
| Black weight | `25 %` |
| Row order | Rows ascending |
| White paper | Leave white areas empty |

At this screen scale the output shows portrait-scale tonal structure, not
photographic facial detail. Four crossing screens with a `0.95 mm` pen remain
the limiting factor.

## Reason

The live recipe used `300 %` Wave density, but the previous gate divided a
per-ink coverage threshold by that gain. Most nonzero cells then fell below the
global ink floor, making nearly every row visible. The four CMYK layers
combined into a uniform dark mesh, and changing Wave density no longer
produced a useful dark/light response.

The source's visible scene darkness occupied only about `0.28-0.91` after
auto-levels. That compressed the shared density signal into nearly the same
mid-tone across faces and clothing.

## Implementation

- Normalize the visibly inked scene-darkness samples between their 5th and
  95th percentiles before row gating.
- Use shared scene darkness for cell retention and keep per-ink smoothed
  coverage as the independent draw mask.
- Apply `tone ** (1 / sqrt(density_gain))`; `100 %` is linear, `200 %` lifts
  light and middle tones while preserving their ordering against shadows, and
  lower values open the screen deliberately.
- Reduce density cells to `0.75 x` the row pitch, clamped to `0.8-1.6 mm`.
  Keep the ordered-cell smoothing at eight cells so detail uses complete short
  strokes rather than per-sample dashes.
- Record `wave_density_mode: shared_scene_tone_ordered_cells` in manifests.
- Update the fidelity oracle's recommended recipe to the saved detail values.
- Preserve the fixed baseline lattice, antiphase carrier, exact
  pen-plus-edge clearance, source-white gate, and stationary per-ink screen
  angles.

## Verification

- Fidelity density/geometry coverage passes `19 / 19`, including a compressed
  `0.44-0.56` scene whose dark half retains more than twice the light-half
  samples at `200 %` density.
- The production raster oracle retains family portrait structure correlation
  `0.283` and edge correlation `0.116` at `2.5 x`; the saved `3.5 x` period
  raises them to `0.320` and `0.122`.
- The saved detail recipe reports `108,377` preview moves and an estimated
  `1 h 39 m` controller time.
- Focused CMYK coverage passes `219 / 219`. Complete converter discovery
  passes `774` tests in `195.849 s` with one expected OpenGL-context skip.
- The exact baseline and pen-plus-edge contracts remain active.

## Struggles and rejected approaches

- The previous per-ink density threshold saturated toward the ink floor at
  high gain and erased local tone contrast.
- Adding local contrast directly to row retention increased adjacent-row
  occupancy and failed the exact clearance regressions.
- Increasing black separation or using overdraw increased density but did not
  restore portrait detail and doubled pen cycles.
- Four crossing screen angles remain visibly mesh-like at this pen width and
  page scale.

## Risks and follow-up

- Luminance, color, and photographic facial-detail gates still fail in the
  software oracle. This mode must not be described as photographic fidelity.
- A physical four-pass coupon remains required for registration, overprint,
  bleed, row separation, and paper-level readability.
- A finer pen, larger page, or continuous-tone comparison is the appropriate
  next path when facial detail has priority over the sinusoidal screen.

## Files

- `software/converter_core/wave_rows.py`: normalized shared scene density,
  bounded density response, and fine ordered cells.
- `software/converter_core/cmyk.py` and
  `software/generator_tabs/cmyk_tab.py`: current semantics, tooltip, and
  manifest metadata.
- `software/tests/test_wave_rows_geometry.py`,
  `software/tests/test_cmyk_tab.py`, and
  `software/tests/test_cmyk_wave_fidelity.py`: density-response, manifest, and
  recipe regressions.
- `tools/cmyk_wave_fidelity.py`: detail-oriented recommended recipe.
- `software/README.md`, `docs/integration/INTERFACES.md`, ADR-015,
  `docs/testing/TEST_PLAN.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and verification.
