# Lab Note: 2026-12-23 - Fiducial-ring printability hold

## Objective

Determine whether the repository contains enough measured evidence to release
a printable 18-inch optical fiducial ring for the camera inspection station.

## Evidence reviewed

- `camera-inspection/calibration.md`: provisional 20-tag AprilTag-family ring,
  about 12 mm squares near 218 mm center radius.
- `docs/decisions/ADR-012-bed-stock-and-tape-margin.md` and
  `docs/hardware/MECHANICAL_FRAME.md`: owner-confirmed rotating bed `18 in`,
  stock `15 in`, requested drawing circle `14.5 in`, and `0.25 in` stock-edge
  tape margin.
- `docs/report/lab-notes/2026-12-23-esp32p4-camera-probe.md`: OV5647 delivers
  an `800 x 800` quality-80 still at about `300 mm` planned height, but the
  frame was aimed at the ceiling and does not establish mounted focus, pixel
  scale, distortion or usable FOV.
- `camera-inspection/hardware-inventory.md`: the camera gantry/mount, exact tag
  material/fastening and metrology calibration remain uncommissioned.

## Geometric check

| Boundary | Radius |
|---|---:|
| Requested 14.5-inch drawing circle | `184.15 mm` |
| 15-inch stock edge | `190.50 mm` |
| Nominal 18-inch bed edge | `228.60 mm` |

The older camera plan's 14-inch printable circle has radius `177.80 mm`, but
the owner-confirmed installed geometry extends farther. A permanent ring must
clear the actual tape and ink envelopes, not just the older planning circle.

For a provisional 12 mm square centered at radius 218 mm, the farthest corner
is at:

```text
sqrt((218 + 6)^2 + 6^2) = 224.079 mm
```

The nominal radial remainder is therefore:

```text
228.6 - 224.079 = 4.521 mm
```

That remainder excludes any quiet zone outside the stated square, print
tolerance, retaining feature, rim chamfer, fastener head or handling
clearance. It is insufficient evidence to call the layout printable. The
angular pitch at 218 mm is about `68.49 mm`, so circumference is not limiting;
radial and mechanical clearance are.

## Missing acceptance evidence

1. Actual bed outer-radius and usable-annulus measurement.
2. Fastening/latching method and demonstrated repeatable seating.
3. Selected AprilTag family, exact outer dimension and quiet zone.
4. Real OV5647 mounted working distance, focused pixel scale, distortion and
   usable field of view.
5. Decode repeatability of all 20 printed IDs under final lighting and angle.
6. Actual tape footprint while the completed drawing remains installed.
7. Material/process tolerance and first-article dimensional inspection.

## Outcome

**Blocked for manufacture.** No CAD, STL, AprilTag artwork or print
instructions are released because required optical and mechanical inputs are
missing. This is a deliberate printability gate, not a failure of the offline
software work.

The release checklist is
[`camera-inspection/fiducial-ring/README.md`](../../../camera-inspection/fiducial-ring/README.md).
The post-print software milestone is recorded in `WSW-20261223-001`.

**Later update:** The owner subsequently directed an outer-1-inch prototype
and one black-to-white filament swap. This note remains the record of why the
earlier provisional 12 mm / 218 mm layout was not silently released. Prototype
generation, OrcaSlicer validation and the remaining first-article checks are
recorded in
[`2026-12-23-fiducial-ring-outer-1in-prototype.md`](2026-12-23-fiducial-ring-outer-1in-prototype.md).
