---
id: HW-20261223-006
date: 2026-12-23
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
  - angular-layout
  - magnet-clearance
  - p112
  - step
  - 3mf
related:
  - HW-20261223-005
---

# Restore 20 fiducials at 18-degree pitch with a 9-degree tilt

## Summary

Corrected the angular layout while retaining the east index-magnet clearance.
All 20 fiducials remain present at the original **18° pitch**; the complete
pattern is rotated **9°** so the east magnet at `0°` is centered between the
last and first fiducials:

```text
B19 = -9° = 351°
east magnet = 0°
B00 = +9°
B01 = +27°
...
```

The `6.127 mm` through-hole remains at `(223.675804, 0) mm` over the embedded
perimeter index magnet.

## Reason

`HW-20261223-005` interpreted the request as 21 equal angular stations and
removed the eastern fiducial, changing pitch to `17.142857°`. The owner
clarified that all 20 tags must remain at 18° pitch and only the whole pattern
needs the half-pitch 9° tilt so the magnet lies halfway between B19 and B00.

## Implementation

- `TAG_ANGLE_PITCH_DEG = 360 / 20 = 18°`.
- `TAG_ANGLE_OFFSET_DEG = 18 / 2 = 9°`.
- Tag ID `n` uses `9° + n * 18°`.
- B00 is `+9°`; B19 is `351°` (`-9°`) with the east magnet midway between.
- No fiducial is placed exactly at `0°`; the two neighboring fiducials are
  symmetric at ±9° around the magnet.
- Tag size, 215.9 mm center radius, 12 mm code, 1.5 mm quiet zone and all
  print-color/magnet-hole geometry remain unchanged.
- Regenerated STEP, normal relief 3MF, flush first-layer inlay 3MF, preview
  and layout JSON.

## Verification

- `tools.tests.test_fiducial_ring`: **3/3 passed** with Python 3.12.
- OpenCV decodes all 20 IDs from the regenerated preview.
- Layout checks confirm 18° pitch, B00=+9°, B19=351° and the magnet centered
  between them.
- OrcaSlicer `--info` loaded the regenerated flush-inlay 3MF: exit 0,
  `457.199280 x 457.199646 x 1.400000 mm`, `number_of_facets = 21504`,
  `manifold = yes`, `number_of_parts = 59`, volume `48179.460938 mm^3`.

No physical print was performed.

## Struggles and rejected approaches

- Removing the east fiducial and spreading 20 tags over 21 equal stations was
  rejected. It was not what the owner requested and unnecessarily changed the
  established 18° layout.
- A single tag at east cannot coexist with a magnet centered between first and
  last at the same radius; rotating all tags by 9° keeps all 20 tags and places
  the magnet at the midpoint.

## Risks and follow-up

- The installed pattern has no tag exactly on the east axis. Commissioning must
  use the actual B00/B19 offsets and not retain the old B00-at-east assumption.
- The magnet hole remains only 1.861 mm from the outer rim nominally and must
  be first-article fit/strength checked.
- Physical print decode, color contrast and fastening remain open.

## Files

- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.step`
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.3mf`
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in-first-layer-inlay.3mf`
- `camera-inspection/fiducial-ring/fiducial-ring-preview.png`
- `camera-inspection/fiducial-ring/fiducial-ring-layout.json`
- `tools/cad/generate_fiducial_ring.py`
- `tools/tests/test_fiducial_ring.py`
- camera-inspection current-state docs, hardware CAD/mechanics docs,
  engineering log and lab notes
