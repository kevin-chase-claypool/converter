---
id: WSW-20261207-004
date: 2026-12-07
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/paper.py
  - software/converter_core/settings.py
  - software/qt_svg_to_gcode.pyw
  - samples/gcode/Cheatsheet/ENGR4176_Procedural_Back.gcode
tags:
  - paper
  - letter
  - three-hole-punch
  - two-sided
  - book-flip
  - safe-area
  - preview
related:
  - WSW-20261207-002
  - software/README.md
  - software/tests/test_paper.py
  - software/tests/test_paper_ui.py
---

# Add back-side three-hole dodge

## Summary

Three-hole mode now has a `3-hole side` choice:

- `Left / top (front side)` keeps the original portrait-left and
  landscape-top layout.
- `Right / bottom (back side)` mirrors the punch edge for the reverse side of a
  sheet flipped like a book.

The hole boundaries, expanded pen gaps, safe content rectangle, auto-fit
translation, collision guard, preview, and G-code header all follow the chosen
side.

## Reason

The same physical sheet can carry a Front SVG on one side and a Back SVG on the
reverse. When the sheet is flipped like a book, a portrait punch edge on the
left appears on the right from the reverse-side frame.

Without a side choice, the back-side safe area remained on the left and would
overlap or defeat the actual three-hole dodge.

## Implementation

- Added `three_hole_side` with validated `primary` and `mirrored` values.
- Portrait `mirrored` holes use `width - 12.7 mm`; landscape `mirrored` holes
  use `y = 12.7 mm`.
- Safe-area filtering mirrors from left to right in portrait and top to bottom
  in landscape.
- The Qt combo is enabled only when Letter three-hole mode is active.
- The preview and G-code header report the selected side.

## Verification

- Focused paper/UI tests cover both orientations, mirrored hole centers,
  mirrored safe bounds, right-edge collision detection, UI enabling, preview
  positions, and the G-code header.
- Complete converter discovery: `821` passed with one expected OpenGL context
  skip.
- A generated Back file for the current two-sided sheet contains all 4,895
  source paths, uses the right-edge dodge, and passes
  `tools\check_gcode_motion.py --strict`.
- No physical two-sided alignment plot was made in this software session.

## Struggles and rejected approaches

Keeping the holes on the left and moving the back artwork around them was
rejected because it does not match the physical sheet after a book-style flip.
Relying on a negative artwork offset was rejected because the safe rectangle
and collision guard would still describe the wrong edge.

## Risks and follow-up

Physical duplex registration still needs verification. The back sheet must be
placed on the bed with the intended page orientation, and paper/printer scale
error can shift the holes relative to the safe area.

## Files

- `software/converter_core/settings.py`: side setting, labels, and validation.
- `software/converter_core/paper.py`: mirrored hole centers and safe bounds.
- `software/qt_svg_to_gcode.pyw`: side control and mirrored preview.
- `software/tests/test_paper.py`: mirrored geometry and guard tests.
- `software/tests/test_paper_ui.py`: Qt option and preview tests.
- `samples/gcode/Cheatsheet/ENGR4176_Procedural_Back.gcode`: back-side output
  with the holes mirrored to the right.
- `software/README.md`: current two-sided operating behavior.
