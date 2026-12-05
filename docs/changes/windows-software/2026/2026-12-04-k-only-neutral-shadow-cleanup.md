---
id: WSW-20261204-013
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/cmyk.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_cmyk_tab.py
  - software/README.md
tags:
  - cmyk
  - moire
  - shadow
  - gcr
  - screen-cleanup
related:
  - WSW-20261204-012
  - WSW-20261204-010
---

# Replace neutral shadow color overlap with K

## Summary

CMYK image options now include **Use black-only neutral shadows**. In dark,
locally neutral regions, C/M/Y overlap is moved into the K plate before
screening. The default starts at `70 %` smoothed darkness, accepts up to
`12 %` smoothed RGB chroma, and uses a pen-radius blend.

## Reason

Crosshatch levels give each ink several angle families. In the dark cloak, all
four inks overlap at the same small pen pitch, producing periodic coloured
fringes that look like rainbow striping. The owner requested a K-only shadow
path to remove the chromatic interference without changing the image's tonal
controls.

## Implementation

- Add `apply_k_only_neutral_shadows` after composite CMYK separation and
  channel weighting.
- Smooth darkness, RGB chroma, and common C/M/Y coverage over approximately
  half the on-paper pen width.
- Use soft shadow, neutrality, and common-coverage gates so saturated darks
  and light neutrals remain unchanged.
- Calculate the K coverage needed to preserve the original composite
  luminance; K-only shadow coverage is allowed beyond the normal black weight
  when required.
- Add CMYK controls for the shadow start and color tolerance, persist them in
  the artwork layout, and record the enabled thresholds and radius in the set
  manifest.

## Verification

- Neutral-dark, saturated-dark, and light-neutral core regressions pass.
- The synthetic dark neutral case removes nearly all C/M/Y and raises K while
  preserving composite luminance within `0.002`.
- On the saved `Golden Sunset Winter Family Selfie` recipe at its current
  `1.10 mm` source pitch, the joined contour count falls from `12,741` to
  `10,794`, a reduction of `1,947` M3/M5 cycles. Cyan falls from `2,032` to
  `960`; Black rises from `3,238` to `3,331`.
- A headless software composite using the new additive bed-angle screen map
  visually removed the cloak's chromatic fringes while retaining the warm
  facial tones and white-paper areas.
- The complete CMYK tab module passes `154` tests.
- Complete converter discovery passes `797` tests with one expected
  OpenGL-context skip.

## Struggles and rejected approaches

- Replacing based only on stroke geometry would create irregular islands,
  cannot erase already-printed ink, and would leave colored halos around the
  mask.
- Raising GCR alone does not remove chromatic ink from saturated dark regions.

## Risks and follow-up

- The operation intentionally desaturates dark neutrals. Thresholds that are
  too permissive can flatten dark blue, green, or brown material.
- A physical coupon remains necessary to verify rainbow reduction, shadow
  grain, and the transition around the cloak without halo artifacts.

## Files

- `software/converter_core/cmyk.py`: local luminance-preserving K replacement.
- `software/generator_tabs/cmyk_tab.py`: controls, recipe persistence, and
  manifest metadata.
- `software/tests/test_cmyk_tab.py`: core and UI regressions.
- `software/README.md`: current behavior and measured contour reduction.
