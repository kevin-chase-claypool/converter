---
id: WSW-20261207-003
date: 2026-12-07
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/geometry.py
  - software/tests/test_short_original_strokes.py
tags:
  - svg
  - text
  - short-strokes
  - glyph
  - fill-filter
  - gcode
  - print-accuracy
related:
  - software/README.md
---

# Preserve short original artwork strokes

## Summary

Original SVG paths shorter than the 1 mm fill-sliver threshold are now tagged
as `ArtworkTrail` and always survive the geometry filter. Generated fill and
raster fragments retain the existing length cleanup.

This restores the middle bars of uppercase E, lower bars of F, punctuation,
and the horizontal crossbars in cursive lowercase t.

## Reason

The ENGR4176 Front and Back SVGs are built from thousands of independent
Hershey-font strokes. Many legitimate glyph details are 0.49-0.99 mm long after
the 0.9398 artwork scale.

The converter previously applied `MIN_FILL_SEGMENT_LENGTH = 1.0` to every
contour. Front therefore emitted only 4,422 pen-down paths from 5,291 SVG
paths. A focused 0.9 mm crossbar repro failed at the geometry stage.

## Implementation

- `parse_svg_geometry` tags untagged SVG artwork contours as `ArtworkTrail`.
- `retag_contour` preserves that type through transforms and Y flipping.
- `apply_geometry_settings` exempts `ArtworkTrail` from the 1 mm cleanup.
- Generated `FillTrail` and untagged raster/fill fragments keep the existing
  filter.

## Verification

- Red-first regression:
  `py -m unittest discover -s software\tests -p "test_short_original_strokes.py" -v`
  failed at `3 != 4` before the fix and passes afterward.
- Front: 5,291 source paths now produce 5,291 `M3` pen-down paths.
- Back: 4,895 source paths now produce 4,895 `M3` pen-down paths.
- Complete converter discovery: `818` passed with one expected OpenGL context
  skip.
- Corrected Front and Back G-code pass
  `tools\check_gcode_motion.py --strict`.
- Rendered source/G-code overlays show coverage of the restored crossbars.

No physical plot was made in this software session.

## Struggles and rejected approaches

Lowering the global threshold was rejected because it would also preserve tiny
clipped fill slivers and trace noise. Removing the filter entirely had the same
drawback. The correct distinction is provenance: original artwork versus
generated fill.

## Risks and follow-up

Restoring short strokes increases pen cycles and print time. That cost is
accepted for complete text and symbol geometry. The corrected files should
still be checked on paper for the actual 0.15 mm pen line width and glyph
legibility.

## Files

- `software/converter_core/geometry.py`: artwork tagging and selective filter.
- `software/tests/test_short_original_strokes.py`: red-first crossbar and
  generated-fill regressions.
- `software/README.md`: current filtering behavior.
- `samples/gcode/Cheatsheet/ENGR4176_Final_Front-corrected.gcode`: full front
  output with all 5,291 source paths.
- `samples/gcode/Cheatsheet/ENGR4176_Final_Back-corrected.gcode`: full back
  output with all 4,895 source paths.
