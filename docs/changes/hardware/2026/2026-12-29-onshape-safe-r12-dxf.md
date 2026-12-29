---
id: HW-20261229-005
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: verified
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/cad/generate_integrated_bed_dxf.py
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - integrated-bed
  - dxf
  - onshape
  - r12
  - cad
  - interchange
related:
  - HW-20261229-004
---

# Replace the bed inlay DXF with an Onshape-safe R12 LINE/CIRCLE subset

## Summary

Replaced the integrated-bed DXF with an AutoCAD R12 (`AC1009`) file whose only
entities are **LINE and CIRCLE**. The geometry, layers, dimensions and
face-up coordinate system are unchanged.

The owner attempted to import `HW-20261229-004` into Onshape and received:

```text
The DXF/DWG imported with the following error:
- Could not import unrecognized entity.
```

The new file removes the incompatible entity classes while preserving exact
circle geometry and all white-region boundaries.

## Reason

The prior R2010 file mixed `LWPOLYLINE`, bulge arcs, `POINT`, `TEXT`, `CIRCLE`
and layer metadata. Onshape's generic import error did not identify which
entity caused rejection. Rather than depend on which optional entity types a
given Onshape build recognizes, the handoff now emits only the most
conservative 2D primitives:

- straight boundary segments as individual `LINE` entities;
- exact bed, guide and centerline circles as analytic `CIRCLE` entities.

No polyline, arc-bulge, point, text, hatch, image, spline, block or external
reference entity remains.

R12 cannot serialize `$INSUNITS`. Coordinates are still true millimetres;
choose **millimetres explicitly** in Onshape's import dialog.

## Implementation

- Changed DXF version from R2010 to R12 (`AC1009`).
- Replaced every closed polylines/bulge loop with plain `LINE` segments or
  native `CIRCLE` entities.
- Removed the `REFERENCE_POINTS` layer and its POINT/TEXT entities.
- Removed hatch entities (also absent from the immediately prior revision).
- Extended white boundaries:
  - 2,320 LINE segments for tag regions, tag holes and the paper-frame
    network/holes;
  - two native CIRCLE entities at radii `191.25 mm` and `189.75 mm` for the
    paper-guide white boundaries.
- Reference geometry:
  - one bed CIRCLE radius `231.092202569 mm`;
  - 80 LINE entities forming twenty 15 mm tag footprints;
  - one paper-guide centerline CIRCLE radius `190.5 mm`;
  - four LINE entities each for portrait and landscape centerline rectangles.
- No magnet knockout or reference-point entity is present.
- The editable generator continues to emit the stable DXF filename.

## Verification

- `ezdxf` read/audit of the saved file:
  - version `AC1009`;
  - 0 errors, 0 fixes;
  - entity types exactly `{"LINE", "CIRCLE"}`;
  - 2,408 LINE and 4 CIRCLE entities total;
  - zero LWPOLYLINE, POINT, TEXT, HATCH, ARC, SPLINE or INSERT entities.
- Layer entity counts:
  - `WHITE_BOUNDARIES`: 2,320 LINE + 2 CIRCLE;
  - `TAG_FOOTPRINT_REFERENCE`: 80 LINE;
  - `BED_OUTER_REFERENCE`: 1 CIRCLE;
  - `CENTERLINE_CIRCLE`: 1 CIRCLE;
  - `CENTERLINE_PORTRAIT`: 4 LINE;
  - `CENTERLINE_LANDSCAPE`: 4 LINE.
- Analytic circles:
  - bed reference `231.092202569 mm`;
  - white guide boundaries `189.75 mm`, `191.25 mm`;
  - guide centerline `190.5 mm`.
- `tools.tests.test_integrated_bed`: **7/7 passed** with Python 3.12,
  including the R12 entity whitelist, entity counts, layer counts, analytic
  circle radii and native read/audit.
- DXF SHA-256:
  `5f24f828ee64f874910bd6dd063770e8ea6ffd60ee8c2d84de63c28f5bf831d3`.
- Documentation index generation and link checks passed.

The replacement has not been round-tripped through the owner's Onshape session
at authoring time; its entity set is deliberately limited to the native R12
LINE/CIRCLE primitives.

## Risks and follow-up

- Onshape import must be set to **millimetres** because R12 has no unit header.
- Lines meet at endpoints rather than forming closed polyline entities. If an
  importer leaves coincident endpoints separate, use Onshape's coincident/
  merge/region tools or import the centerline circles as construction
  reference.
- As before, `WHITE_BOUNDARIES` contains outer and hole loops. Convert them to
  faces/regions before extruding; do not extrude every independent loop as a
  solid post.
- An actual Onshape import is the remaining external compatibility check. If
  its dialog reports errors on specific layers, report the first named entity
  or layer so it can be isolated.

## Files

- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-guides-white-inlay.dxf`.
- `tools/cad/generate_integrated_bed_dxf.py`.
- `tools/tests/test_integrated_bed.py`.
- `camera-inspection/fiducial-ring/integrated-bed/README.md`.
- `docs/hardware/cad/README.md`.
- Engineering log and generated change indexes.
