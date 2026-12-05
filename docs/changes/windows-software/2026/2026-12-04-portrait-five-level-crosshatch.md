---
id: WSW-20261204-018
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: superseded
components:
  - Golden Sunset Winter Family Selfie.png.theta-layout.json
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - portrait
  - crosshatch
  - pen-cycles
  - runtime
  - saved-sidecar
  - physical-validation-pending
related:
  - WSW-20261204-016
  - WSW-20261204-017
  - WSW-20261204-014
---

# Reduce the portrait to five Crosshatch levels (rejected)

## Summary

An attempt to reduce the portrait from eight Crosshatch levels to five cut total
pen-down cycles from `6,001` to `3,609`, but the owner rejected the resulting
visual quality and requested a full revert. The saved recipe and live preview
are back at eight levels.

## Reason

The optimized eight-level Crosshatch preserved the portrait but still required
Black `4,029` cycles out of `6,001` total. With toolhead engage/lift overhead
dominating runtime, lowering the number of independent hatch families is the
only way to remove substantial cycles without adding travel-line ink between
image regions.

## Implementation

The external sidecar temporarily changed only:

- Crosshatch levels: `8` to `5`.
- Crosshatch families: `7` to `4`.

The `1.10 mm` pitch, `12 mm` margin, `110 %` scale, K-only `60 % / 20 %`,
fixed per-ink bed offsets, and registration crosses remained unchanged. After
the visual rejection, the sidecar was restored to eight levels.

## Verification

Live previews were compared at four, five, and six levels:

| Levels | C | M | Y | K | Total | Controller estimate |
|---:|---:|---:|---:|---:|---:|---:|
| 4 | 26 | 233 | 369 | 1,598 | 2,226 | `2h 20m 07s` |
| **5** | **36** | **545** | **555** | **2,473** | **3,609** | **`3h 46m 40s`** |
| 6 | 79 | 529 | 564 | 3,107 | 4,279 | `4h 29m 36s` |
| 8 | 173 | 854 | 945 | 4,029 | 6,001 | `6h 17m 51s` |

Five levels reduces total cycles by `2,392` (`39.9 %`) and Black by `1,556`
(`38.6 %`) relative to eight levels, and the five-level preview completed in
`2.1 s`. The owner rejected that preview visually. The restored eight-level
preview reports C/M/Y/K `173/854/945/4029`, `6,001` total cycles, the original
`6h 17m 51s` estimate, and a `3.8 s` build time. The sidecar was read back after
saving and reports `style: crosshatch`, `levels: 8`, `1.10 mm` pitch, fixed ink
offsets, and registration crosses enabled.

## Struggles and rejected approaches

- Five levels was rejected immediately because the portrait no longer looked
  acceptable. It was not retained as a production recipe.
- Four levels reached `2,226` cycles and `2h 20m 07s`, but the faces became
  visibly too sparse and broken.
- Six levels preserved more density but left Black at `3,107`, only a limited
  improvement over eight.
- The single-family Line-screen experiment was rejected in
  `WSW-20261204-017`.

## Risks and follow-up

- The restored eight-level recipe still requires `6,001` pen cycles and an
  estimated `6h 17m 51s`. Further runtime work must preserve its facial tone.
- A physical coupon must verify overprint, row spacing after bed compensation,
  pen-offset registration, and any future lower-level Crosshatch candidate.

## Files

- `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie.png.theta-layout.json`:
  rejected five-level experiment; current file restored to eight levels.
- `software/README.md`: current recipe and measured comparison.
- `docs/project/ENGINEERING_LOG.md`: runtime decision and visual tradeoff.
