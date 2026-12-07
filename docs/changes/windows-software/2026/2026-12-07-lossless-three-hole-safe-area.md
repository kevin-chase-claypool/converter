---
id: WSW-20261207-002
date: 2026-12-07
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/paper.py
  - software/converter_core/gcode.py
  - software/converter_core/settings.py
  - software/qt_svg_to_gcode.pyw
tags:
  - paper
  - three-hole-punch
  - pen-gap
  - safe-area
  - lossless-layout
  - collision-guard
  - preview
related:
  - WSW-20261207-001
  - software/README.md
  - software/tests/test_paper.py
  - software/tests/test_paper_ui.py
---

# Preserve artwork in the three-hole safe area

## Summary

Three-hole mode no longer deletes pen-down segments where they cross a punch
keep-out. Auto-fit scales and translates the complete drawing into a safe paper
area beside the holes. A manual layout that still crosses the paper edge or an
expanded hole keep-out is rejected with a clear planning error.

The preview now distinguishes the physical punched-hole boundary from the
larger pen-gap boundary and draws the complete safe content rectangle.

## Reason

The first three-hole implementation clipped contours at each expanded circle.
The operator's preview showed that this removed text and line information
around the holes. The requirement is to keep the pen away from the physical
hole boundary by a visible gap without silently cropping the drawing.

## Implementation

- `paper_safe_bounds` reserves an entire edge band occupied by the three holes,
  plus the configured pen gap and half the pen width.
- `paper_fit_for_contours` returns the uniform scale and translation that place
  the intact artwork inside that safe rectangle.
- Letter auto-fit applies that transform through `Scale` and `Artwork offset`.
- `validate_contours_on_paper` checks the page boundary and every expanded
  circular keep-out. Planning raises instead of clipping.
- The preview draws nominal holes in orange, expanded pen gaps and the safe-area
  boundary in red, and the physical page in teal.
- The setting label now reads `3-hole pen gap mm` and the checkbox reads
  `Keep artwork clear of 3-hole punch`.

## Verification

- Focused paper/core and Qt tests: `18` passed.
- Complete converter discovery: `816` passed with one expected OpenGL
  context skip.
- Python compilation and scoped whitespace checks passed.

No physical plot was made in this software session.

## Struggles and rejected approaches

Direct path clipping was rejected because it preserved the hole clearance but
lost drawing information. Rerouting individual glyphs or fill strokes around
the circles was also rejected because it changes the artwork and cannot
preserve text or continuous shapes reliably.

## Risks and follow-up

Safe-area auto-fit can reduce the artwork scale more than full-page fit because
it reserves the complete punch band. A manual layout may be rejected until the
operator presses `Fit safe paper` or reduces Scale. The physical punch tool,
paper registration, and chosen gap still need one printed-sheet verification.

## Files

- `software/converter_core/paper.py`: safe bounds, fit transform, and collision
  guard.
- `software/converter_core/gcode.py`: validation before planning.
- `software/converter_core/settings.py`: clearer gap/keep-out labels.
- `software/qt_svg_to_gcode.pyw`: safe-paper fitting and two-boundary preview.
- `software/tests/test_paper.py`: lossless fit and rejection regressions.
- `software/tests/test_paper_ui.py`: Qt labels and preview-boundary regressions.
- `software/README.md`: current operating behavior.
