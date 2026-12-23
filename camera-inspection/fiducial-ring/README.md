# 18-inch optical fiducial ring — print gate

**Status: manufacturing hold. No print-ready CAD, STL or tag sheet is released
by this repository state.**

This gate prevents a provisional concept from becoming hardware whose tag size,
placement or fastening conflicts with the installed bed and the real OV5647
view. It is an enabling deliverable for optical bed registration; it does not
authorize camera-gantry motion or a calibration profile.

## Evidence currently available

| Item | Current evidence | Use |
|---|---|---|
| Rotating bed | Owner-confirmed physical diameter `18 in` = `457.2 mm`, radius `228.6 mm` | Outer envelope |
| Paper stock | Owner-confirmed round stock diameter `15 in` = `381.0 mm`, radius `190.5 mm` | Keep fiducials outside routine paper/tape footprint |
| Drawing envelope | Owner-requested diameter `14.5 in` = `368.3 mm`, radius `184.15 mm` | Existing ink/pen envelope; not a manufacturing clearance measurement |
| Tape margin | `0.25 in` = `6.35 mm` radially between drawing and stock boundaries | Do not place permanent tags in this band |
| Provisional optical baseline | About 20 unique AprilTag-family IDs `B00`-`B19`, nominal `18 deg` spacing, about `12 mm` squares near `218 mm` radius | Candidate for measurement only |
| Camera | Waveshare 5 MP OV5647 captures an `800 x 800`, quality-80 hardware JPEG on the ESP32-P4 | Sensor/capture exists; not optical metrology evidence |

The camera-inspection concept previously used a conservative 14-inch printable
diameter. The owner-confirmed installed geometry above is larger: 15-inch
stock and a 14.5-inch requested drawing envelope. No ring should be printed
against the old 14-inch number without resolving that difference.

## Arithmetic check, not approval

The provisional 12 mm square at a 218 mm center radius has an outer corner
radius of about:

```text
hypot(218 + 6, 6) = 224.08 mm
```

That leaves only about `4.52 mm` to the nominal 228.6 mm bed edge before
accounting for printing tolerance, a quiet zone, a retaining lip, fasteners,
chamfers or the actual bed perimeter. The 20-tag angular pitch at that radius
is ample, so radial and mechanical clearance is the binding issue.

These calculations show why the provisional layout cannot be released as a
print file. They do not establish that 12 mm, 218 mm, five-module tags or a
specific AprilTag family are valid.

## Required evidence before generating CAD or print instructions

1. Measure the actual printed bed outer radius and usable annular surface,
   including rim finish, fasteners, existing magnets, tape path and any latch
   or locating feature.
2. Define how the fiducial ring attaches without removing the bed or exposing
   tags to pen, paper, tape or handling damage. Verify repeatable seating and
   that the attachment cannot shift the optical baseline.
3. Select one real AprilTag family and generator, its exact printed outer
   dimension and quiet-zone rule, then verify IDs `B00`-`B19` decode reliably
   with the actual libcamera/decoder resolution used on the Pi.
4. Mount the actual OV5647 at its intended working height, focus it on the
   paper plane under the intended lighting, and measure pixel scale, distortion,
   usable field of view and detection repeatability at both inner and outer
   radial clearance limits. The current ceiling view and unresolved
   `800 x 1280` versus `800 x 800` mode do not supply those values.
5. Measure the physical tape footprint while the completed drawing remains
   installed. The majority of the outer annulus must remain available for
   tape, and every permanent tag must remain visible.
6. Record material, thickness, printer/process tolerance, mounting orientation,
   center definition for `B00`, and a first-article dimensional check.
7. Generate the tag artwork from the selected family's encoder, not a
   hand-designed code. Only after the measured layout and first article pass
   should a parametric SVG/CAD/STL and manufacturing instructions be released.

## Release acceptance

- Every permanent tag lies outside the verified stock/tape/ink envelope.
- The complete tag including quiet zone and retaining feature lies inside the
  measured usable bed annulus with a stated tolerance and mechanical margin.
- `B00` has one unambiguous east-station optical datum.
- All 20 printed IDs are unique and detected at the planned working distance,
  angle and lighting.
- Rotation through a full revolution demonstrates that no fixture, cable,
  latch or tape hides a required tag.
- The ring remains mechanically fixed through repeated mounting, rotation and
  inspection; the commissioned tag poses are then measured relative to the
  optical center and zero rather than assumed exact.

Until those checks have evidence, the ring remains a blocked hardware
deliverable. See [calibration.md](../calibration.md) and
[ADR-012](../../docs/decisions/ADR-012-bed-stock-and-tape-margin.md).
