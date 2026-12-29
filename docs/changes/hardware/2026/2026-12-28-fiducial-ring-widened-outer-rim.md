---
id: HW-20261228-003
date: 2026-12-28
category: hardware
affected_categories:
  - hardware
status: implemented
components:
  - camera-inspection/fiducial-ring
  - tools/cad/generate_fiducial_ring.py
  - tools/tests/test_fiducial_ring.py
tags:
  - camera-inspection
  - fiducial-ring
  - magnet-clearance
  - tolerance
  - step
  - 3mf
related:
  - HW-20261228-002
  - HW-20261223-006
---

# Match the print-bed diameter while widening the fiducial ring rim

## Summary

Corrected the printable fiducial ring's outer diameter from `18.000 in`
(`457.2 mm`) to **`18.196236 in` (`462.1843944 mm`)**. The `16 in`
(`406.4 mm`) inner diameter stays unchanged. The owner reports that this is
the actual round print-bed diameter, so the revised ring outside edge matches
the bed perimeter and is intended to seat near-concentrically with the index
magnet registering it against rotation.

The `6.127 mm` east through-hole also stays at the documented
`223.675804 mm` center-to-index radius. The revised outer rim increases the
nominal material outside that hole from `1.860696 mm` to **`4.3528932 mm`**.
All 20 tag centers retain their existing `215.9 mm` orbit.

## Reason

The owner corrected the outer diameter to the actual print-bed diameter while
accounting for the east embedded index-magnet clearance. The earlier nominal
18-inch outer rim left only `1.861 mm` nominal material beyond the hole's
outer edge and was undersized relative to the actual bed. The revised
`18.196236 in` OD matches the bed perimeter, adds outside-rim material and
lets the index magnet locate the ring, without changing the inner fit, magnet
location or optical tag radius.

The `0.005 in` (`0.127 mm`) magnet allowance remains a **diametral** clearance
added to the nominal `6.000 mm` magnet diameter, producing the existing
`6.127 mm` modeled through-hole.

## Implementation

- The generator now defines the `18.196236 in` outside diameter and `16 in`
  inside diameter independently before converting both to millimetres.
- The resulting outer radius is `231.0921972 mm`, matching the owner-reported
  actual print-bed radius. The inner radius remains `203.2 mm`, and the
  annular band is `27.8921972 mm` (`1.098118 in`) wide.
- `TAG_CENTER_RADIUS_MM` is explicitly fixed at `215.9 mm`. Resizing the rim
  does not move the AprilTags or alter their radial setup.
- Tag family, IDs, 12 mm coded square, 1.5 mm module pitch, quiet zone, 18°
  pitch, 9° pattern tilt, 1.4 mm total thickness and both print variants remain
  unchanged.
- The east hole keeps its `6.127 mm` diameter and `223.675804 mm` center
  radius. Its outer radial extent is `226.739304 mm`, leaving
  `4.3528932 mm` to the revised outside rim.
- Regenerated the colored STEP, normal-relief 3MF, first-layer-inlay 3MF,
  preview PNG and layout JSON. Existing `18in-outer-1in` artifact filenames
  are retained as stable references even though the outer diameter changed.
- The layout JSON now also records both diameters in inches and explicitly
  identifies the `0.005 in` hole tolerance as diametral.

## Verification

- `tools.tests.test_fiducial_ring`: **3/3 passed** with Python 3.12. Checks
  confirm the exact revised OD/ID, the fixed `215.9 mm` tag orbit, the
  `4.3528932 mm` outside-rim clearance, all 20 decoded IDs, volumes, colors,
  archive integrity and artifact hashes.
- OrcaSlicer `--info` on the normal-relief 3MF: exit 0, manifold, one part,
  reported size `462.183655 x 462.184021 x 1.400000 mm`, volume
  `46112.714844 mm^3`.
- OrcaSlicer `--info` on the pre-flipped first-layer-inlay 3MF: exit 0,
  manifold, 59 grouped parts, the same reported envelope, volume
  `53231.281250 mm^3`.
- The generated preview decodes all 20 `tag36h11` IDs and shows the wider
  outside rim with the tags in their original orbit.
- Documentation index generation/check passed.

The small differences between OrcaSlicer's reported XY size and the nominal
`462.1843944 mm` diameter come from its tessellated-mesh reporting. The CAD
and layout use the exact nominal dimension.

## Struggles and rejected approaches

- Changing only the old `457.2 mm` outer constant would have enlarged the inner
  diameter because the generator derived the inner radius by subtracting the
  old 1-inch band width from the outer radius. The inner diameter is now an
  independent constant.
- Recentering the tags at the midpoint of the wider band was rejected. The
  owner requested additional outside-rim material around the magnet hole;
  moving the optical orbit would unnecessarily change the established target
  geometry and nominal commissioning radius.
- The successful 2026-12-28 all-tag decode belongs to the previously printed
  `18.000 in` OD prototype. It is not presented as dimensional or optical
  qualification of the revised rim.

## Risks and follow-up

- The revised rim has not been printed or measured. Verify the
  `462.1843944 mm` nominal OD, `406.4 mm` ID, thickness, flatness, warp,
  magnet-hole fit and printed contrast on the first article.
- The matching `462.1843944 mm` bed/ring diameter is owner-reported and the
  revised print has not been measured. Confirm the physical OD, perimeter
  seating, concentricity and combined bed-plus-index-magnet fit on the first
  article.
- Converter defaults and preview geometry still use the earlier nominal
  `457.2 mm` bed diameter. This record correction does not alter motion limits,
  park geometry or converter settings without a separate verified change.
- The `6.000 mm` magnet diameter remains owner-reported. Measure the installed
  magnet and hole rather than treating the modeled `0.005 in` diametral
  allowance as proof of fit.
- The old taped prototype's tag readability does not qualify permanent
  fastening, orbit covariance or revised-rim decode. Those checks remain open.

## Files

- `tools/cad/generate_fiducial_ring.py`: independent revised OD/ID, fixed tag
  orbit, updated metadata and layout fields.
- `tools/tests/test_fiducial_ring.py`: revised dimensions, tolerance meaning,
  rim clearance and fixed-orbit checks.
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.step`: regenerated
  colored CAD.
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.3mf`: regenerated
  normal-relief print mesh.
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in-first-layer-inlay.3mf`:
  regenerated two-color first-layer-inlay mesh.
- `camera-inspection/fiducial-ring/fiducial-ring-preview.png`: regenerated
  top-view layout proof.
- `camera-inspection/fiducial-ring/fiducial-ring-layout.json`: revised exact
  dimensions, clearances and artifact hashes.
- `camera-inspection/fiducial-ring/README.md`: current geometry, print
  procedures, verification and qualification boundary.
- `CAMERA_CALIBRATION_HANDOFF.md`, `camera-inspection/README.md`,
  `camera-inspection/architecture.md`, `camera-inspection/calibration.md`,
  `camera-inspection/hardware-inventory.md`, `camera-inspection/roadmap.md`:
  current-state camera/ring records.
- `docs/hardware/BOM.md`, `docs/hardware/MECHANICAL_FRAME.md`,
  `docs/hardware/cad/README.md`, `docs/GUIDE.md`: current physical envelope
  and documentation navigation.
- `docs/project/ENGINEERING_LOG.md`: implementation event.
