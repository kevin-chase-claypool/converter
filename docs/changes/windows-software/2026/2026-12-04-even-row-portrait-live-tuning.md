---
id: WSW-20261204-007
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: superseded
components:
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
  - Golden Sunset Winter Family Selfie.png.theta-layout.json
tags:
  - cmyk
  - portrait
  - wave-even
  - sinusoids
  - live-preview
  - facial-shading
  - color-reproduction
  - saved-sidecar
  - runtime-tradeoff
  - physical-validation-pending
related:
  - WSW-20261204-008
  - WSW-20261204-006
  - WSW-20261204-005
  - WSW-20261204-004
---

# Tune the portrait on continuous even-row sinusoids (superseded)

Superseded by `WSW-20261204-008`. The even-row choice remains, but the shared
wave carrier now follows image tone in both period and amplitude.

## Summary

After running the fixed-baseline portrait in the live Qt preview, the saved
recipe now uses **Wave screen - equidistant rows**. The continuous sine screen
preserves face structure and colour better than the taller but locally variable
fixed-baseline carrier.

## Reason

The fixed-baseline implementation produced visible dark waves, but the complete
four-ink preview still read as a dense orange-red field across the faces.
Channel-isolated renders showed magenta and yellow painting nearly the entire
portrait circle. The fixed-baseline carrier could change wave height and period,
but it could not recover the missing paper and facial shading caused by that
plate coverage.

## Implementation

- The saved portrait style is now `waves_even` at `1.30 mm` source pitch.
- Wave period is `2.0 x pitch`, period variation is `0 %`, and depth intensity
  is `100 %`.
- Dot size remains `100 %`; image controls remain brightness `105 %`, contrast
  `110 %`, ink gamma `0.75`, GCR `65 %`, and C/M/Y/K weights
  `100/80/80/25 %`.
- At the saved `110 %` artwork scale, the paper pitch is `1.43 mm` and the
  displayed sine period is `2.86 mm`.
- The external image sidecar was saved from the running Converter UI:
  `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie.png.theta-layout.json`.

## Verification

- The live preview completed in `4.5 s` with `221,455` moves and
  `C/M/Y/K` pen-down cycles `2099/1302/969/1927`.
- The calibrated controller estimate is `8h 1m 54s`; pen-down cycles dominate
  the increase from the fixed recipe's approximately four-hour estimate.
- A 512-pixel production-screen composite reports RGB MAE `0.222`, lightness
  MAE `17.65`, hue error `45.51 degrees`, structure correlation `0.846`, and
  edge correlation `0.479` over the full portrait region.
- Relative to the previous saved fixed-baseline recipe at the same benchmark,
  RGB MAE falls `0.248 -> 0.222`, hue error `55.16 -> 45.51 degrees`, structure
  rises `0.797 -> 0.846`, and edge correlation rises `0.086 -> 0.479`.
- Face luminance MAE is child `0.236`, left face `0.235`, and right face
  `0.231`.
- The saved sidecar was inspected after saving and contains `waves_even`,
  `1.30 mm` pitch, `2.0 x` period, `0 %` variation, and `100 %` depth.

## Struggles and rejected approaches

- Increasing the fixed-baseline amplitude and reducing magenta/yellow weights
  produced taller waves and sharper outlines, but the faces still collapsed
  into red-orange regions with low edge correlation.
- Raising pitch to `1.6-2.4 mm` reduced total ink coverage but removed facial
  detail and worsened colour and structure metrics.
- Fidelity tone-density rows were also rejected: they reduced some coverage,
  but reduced structure correlation and increased colour error at this pitch.
- CMYK channel isolation showed that the fixed carrier itself was not the only
  limit; magenta and yellow were nearly full-coverage masks.

## Risks and follow-up

- The chosen even-row screen deliberately has one common period everywhere.
  This trades image-driven period variation for facial structure and colour.
- The `8h 1m 54s` controller estimate is a substantial plotting-time increase.
  A physical coupon or partial-height test should determine whether the
  continuous sine screen justifies the duration before committing to the full
  portrait.
- Software composite metrics do not model felt-tip spread, paper absorption,
  overprint, or pen pressure. Physical four-ink validation remains required.

## Files

- `software/README.md`: records the tuned portrait recipe and measured tradeoff.
- `docs/project/ENGINEERING_LOG.md`: records the live comparison and rejection
  of the fixed-baseline variants.
- `Golden Sunset Winter Family Selfie.png.theta-layout.json`: external saved
  sidecar now selecting the even-row recipe.
