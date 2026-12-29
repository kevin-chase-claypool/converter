# Lab Note: 2026-12-28 - Mounted 20-tag fiducial readability sweep

## Objective

Determine whether all 20 temporarily mounted ring tags can be read by the
installed IMX477 across a full bed rotation at the final pen-safe camera
height.

## Configuration

- Ring: printed outer-1-inch `tag36h11` B00-B19, temporarily taped.
- Camera: IMX477, firmware `0.2.29`, upright unmirrored `1920x1520` JPEG.
- Detector: OpenCV 4.13 `DICT_APRILTAG_36h11`.
- Sweep: stationary captures at registered bed A0 plus nine +36° bed-angle
  increments (`+433.19664` A motor-degrees), then return to A0.
- Originals stored during test at Pi `/tmp/fiducial-sweep-00.jpg` through
  `-10.jpg` (10 is returned A0).

## Procedure

1. Run guarded `G65 P113`; wait for both Idle reports and registered latch.
2. For each relative-A target, upload a standard-footer job, Validate,
   Preflight, Start, wait Completed/Idle, then fetch direct no-cache camera
   frame.
3. Decode each frame with default AprilTag detector.
4. For any missing ID, retry CLAHE/adaptive-threshold variants before moving.
5. Final job returns work A to `0.000`.

## Results

Default detections by sweep frame:

```text
00  B10
01  B06 B07 B08 B09
02  B04 B06 B07
03  B02 B03 B04 B05
04  B00 B01 B02
05  B00 B01 B18 B19
06  B16 B17 B18 B19
07  B15 B16
08  B12 B13 B14
09  B10 B12 B13
```

Frame 09 also contained `B11`. CLAHE `clipLimit=3.0`, tiles `8x8`,
`adaptiveThreshConstant=12`, `minMarkerPerimeterRate=0.01` decoded:

```text
B10 center(437.2,169.8) side67.6px
B11 center(326.0,557.8) side68.2px
B13 center(476.0,1338.0) side67.3px
```

Default detections ranged about69-71px per complete tag side. Union is all
20 unique IDs:

```text
B00 B01 B02 B03 B04 B05 B06 B07 B08 B09
B10 B11 B12 B13 B14 B15 B16 B17 B18 B19
```

Final controller evidence: Idle/fresh, workA0.000, homed/registered/
penClear/parked true, machine X=-10,Y=-436.

## Difficulties and corrective actions

- Earlier registration attempts did not complete/latch; a later guarded run
  completed normally. A P116 afterward cleared only Sender's registered
  latch, so the successful sweep started directly after P113.
- Sender job-store limit64 stopped an intermediate run after four moves. A
  temporary `/run/systemd/.../override.conf` raised the runtime limit to128.
- One ID needed contrast-normalized thresholding; no physical obstruction or
  print defect prevented decode.

## Interpretation

The currently mounted ring is optically readable for all identities at the
final camera height. This is an identity/decode gate only, not a geometry or
commissioning acceptance.

## Decisions and next action

Proceed to permanent retention and geometry capture. Do not claim ring
commissioning from readability alone.
