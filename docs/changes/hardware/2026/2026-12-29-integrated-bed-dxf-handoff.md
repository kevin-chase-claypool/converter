---
id: HW-20261229-004
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: superseded
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/cad/generate_integrated_bed_dxf.py
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - integrated-bed
  - dxf
  - cad
  - interchange
  - paper-guide
  - apriltag
related:
  - HW-20261229-003
---

# Provide an exact face-up DXF for the integrated bed white inlay

> **Superseded by `HW-20261229-005` for file format:** The geometry and
> coordinate system were correct, but Onshape reported an unrecognized entity
> while importing the R2010 multi-entity DXF. The replacement uses AutoCAD R12
> with only LINE and CIRCLE entities. The format, entity counts, hash and test
> details below describe the superseded file.

## Summary

Added `plotter-bed-apriltag-guides-white-inlay.dxf`, a clean 2D interchange
handoff for the owner to take into Onshape or another CAD tool.

The DXF is **1:1 millimetres**, bed-centered, face-up, with +X toward the east
index magnet. It contains exact white-region boundaries and separate reference
and centerline layers. It does not contain solid fills or hatches, avoiding
duplicate/ambiguous faces during CAD import.

The corresponding editable generator is
`tools/cad/generate_integrated_bed_dxf.py`.

## Reason

The owner asked for a DXF after the iterative 3MF slicing/tessellation work so
they could complete or adjust the integration directly in CAD. The DXF is a
2D construction deliverable; the authoritative 0.20 mm-deep two-material
solids remain the integrated-bed 3MF, exact Onshape-derived layout and source
STEP snapshot.

## DXF contents

### Coordinate system and units

- AutoCAD R2010 (`AC1024`).
- Millimetres (`$INSUNITS = 4`, metric `$MEASUREMENT = 1`).
- Origin at the bed axis.
- Face-up orientation matching the approved preview and original Onshape top
  view, not the pre-flipped print orientation.
- +X points toward the existing east index-magnet location.

### Layers

| Layer | Contents |
|---|---|
| `WHITE_BOUNDARIES` | 149 closed white-region boundary loops: 118 tag polygons plus 23 tag holes, one connected paper-box polygon plus five holes, and outer/inner circular-annulus boundaries |
| `BED_OUTER_REFERENCE` | Exact bed reference circle radius `231.092202569 mm` |
| `TAG_FOOTPRINT_REFERENCE` | Twenty 15 mm tag-footprint rectangles for placement reference only |
| `CENTERLINE_CIRCLE` | Exact true circle radius `190.5 mm` (`15 in` centerline diameter) |
| `CENTERLINE_PORTRAIT` | Centered `215.9 x 279.4 mm` paper-boundary centerline |
| `CENTERLINE_LANDSCAPE` | Centered `279.4 x 215.9 mm` paper-boundary centerline |
| `REFERENCE_POINTS` | Origin, existing east magnet center and non-geometric title text |

The white paper-circle region is bounded by exact true arcs at radii
`191.25 mm` and `189.75 mm` using DXF bulge ±1 semicircles, not a polygon
approximation. The two centerline rectangles use exact 1.5 mm stroke offsets
when converted to white regions.

## Implementation

- OpenCV/Onshape-independent DXF generator reads the committed integrated-bed
  layout and ring tag masks.
- Union of 1,074 nominal white tag-module rectangles produces 118 outer
  polygons and 23 holes in Shapely.
- Portrait and landscape frame regions union into one connected paper-guide
  polygon with five holes.
- The circular annulus is emitted with exact arc bulges rather than
  approximated vertices.
- Reference geometry is separated onto non-white construction layers.
- No magnet knockout is emitted.
- `ezdxf` audits the generated document before saving; no HATCH entities are
  emitted.

The generator requires Python 3.12 with `ezdxf` and `shapely`.

## Verification

- Regenerated:
  `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-guides-white-inlay.dxf`.
- `ezdxf` read/audit: DXF `AC1024`, units millimetres, **0 errors, 0 fixes**.
- Entity counts: 171 `LWPOLYLINE`, two `CIRCLE`, two `POINT`, one `TEXT`,
  zero `HATCH`.
- All 149 `WHITE_BOUNDARIES` entities are closed lightweight polylines.
- Exact circle entities: bed reference radius `231.092202569 mm`; paper
  centerline radius `190.5 mm`.
- Arc-boundary loops: radii `189.75 mm` and `191.25 mm`, both using exact
  semicircle bulges.
- Twenty tag-footprint references and two reference points are present.
- Render check from the saved DXF shows all 20 readable tag patterns, two true
  guide circles, both paper rectangles and the bed outer reference.
- `tools.tests.test_integrated_bed`: **7/7 passed** with Python 3.12,
  including native DXF read/audit, units, layers, arc geometry and absence of
  hatches.
- DXF SHA-256:
  `306baae5546714c4fae6f749d8a85788629efa49f2852a4b1dfa4b0b64b85350`.
- Documentation index generation and link checks passed.

## Risks and follow-up

- DXF is a wire-boundary construction file. Extruding white regions is a CAD
  operation for the owner/importing tool; the DXF does not carry the 0.20 mm
  depth or two-material assignments.
- Shared boundaries and holes must be converted into faces/regions before
  extrusion. Do not extrude all loops independently as solid posts.
- Confirm imported outlines remain at 1:1 scale and face-up orientation.
- The DXF matches the smooth analytic circle; use the latest hybrid 3MF for
  the print-ready mesh.

## Files

- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-guides-white-inlay.dxf`.
- `tools/cad/generate_integrated_bed_dxf.py`.
- `tools/tests/test_integrated_bed.py`: DXF regression.
- `camera-inspection/fiducial-ring/integrated-bed/README.md`: DXF layer and
  import notes.
- Engineering log and generated change indexes.
