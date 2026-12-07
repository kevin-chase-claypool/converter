---
id: WSW-20261207-001
date: 2026-12-07
category: windows-software
affected_categories:
  - windows-software
status: superseded
components:
  - software/qt_svg_to_gcode.pyw
  - software/converter_core/paper.py
  - software/converter_core/settings.py
  - software/converter_core/gcode.py
tags:
  - paper
  - letter
  - three-hole-punch
  - keepout
  - clipping
  - auto-fit
  - preview
related:
  - software/README.md
  - software/tests/test_paper.py
  - software/tests/test_paper_ui.py
  - WSW-20261207-002
---

# Add U.S. Letter paper and three-hole keep-outs

## Summary

The Machine group now offers source-page, U.S. Letter portrait, and U.S. Letter
landscape paper presets. Letter presets center the physical page on the bed,
make auto-fit target the page instead of the circular bed envelope, and clip
pen-down paths to the page.

An optional three-hole mode uses the common U.S. Letter filing layout and cuts
drawing contours around three expanded circular keep-outs. The preview draws
the page boundary and keep-out circles so the operator can see the paper frame
before plotting.

## Reason

The installed plotter frequently uses 8.5 x 11 inch paper. The existing Machine
fields describe the 15-inch round stock and gantry reach, so changing them to
paper dimensions would corrupt machine planning. There was also no way to keep
pen-down geometry away from binder holes.

## Implementation

- `software/converter_core/paper.py` owns the Letter dimensions, standard
  three-hole geometry, expanded keep-out circles, rectangular clipping, and
  paper-aware fit scale.
- `Settings` adds `paper_preset`, `three_hole_punch_keepout`, and
  `three_hole_clearance_mm`.
- `plan_program` places a known page center at G54 zero, clips page and punch
  keep-outs before the machine-reach clip, and records paper metadata.
- Auto-fit uses the selected paper rectangle when a Letter preset is active.
- The Qt preview displays the page and hole outlines and updates fit control
  labels from bed terminology to paper terminology.
- G-code headers record the active page and expanded hole radius.

The standard defaults are 215.9 x 279.4 mm Letter stock, 6.35 mm nominal holes,
107.95 mm centre spacing, hole centres 12.7 mm from the long edge, and 4.0 mm
operator clearance. Half the configured pen width is also reserved around each
hole and at the paper boundary.

## Verification

- `py -m unittest discover -s software\tests -p "test_paper.py" -v`:
  `11` tests passed.
- `py -m unittest discover -s software\tests -p "test_paper_ui.py" -v`:
  `3` UI tests passed.
- Existing artwork-placement, fit-to-bed, and background-save suites passed
  after the change.
- Complete converter discovery passed `812` tests with one expected OpenGL
  context skip.
- `py -m py_compile` passed on every edited Python file.

No physical plot was made in this software session.

## Struggles and rejected approaches

None. The feature reuses the existing contour-tagging and planning path rather
than introducing a second converter or moving paper dimensions into the
physical machine fields.

## Risks and follow-up

Punch tools and paper registration vary. The standard filing geometry is fixed
in the preset, while `3-hole clearance mm` is the operator adjustment. A first
physical letter sheet should verify hole position, chosen clearance, page
centering, and registration before production use.

## Files

- `software/converter_core/paper.py`: paper templates and keep-out clipping.
- `software/converter_core/settings.py`: persisted settings, labels, choices,
  and validation.
- `software/converter_core/gcode.py`: page placement, planning clip, metadata,
  and G-code header.
- `software/converter_core/geometry.py`: converter version marker.
- `software/qt_svg_to_gcode.pyw`: Machine controls, paper-aware fit labels,
  automatic Letter selection for the keep-out, and preview guides.
- `software/tests/test_paper.py`: core geometry and planning tests.
- `software/tests/test_paper_ui.py`: Qt option and label tests.
- `software/README.md`: current converter behavior and operating notes.
