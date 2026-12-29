# Mechanical frame and moving harness

This page records physical configuration that affects motion quality. It does
not replace measured drawings, photographs, or the wiring authority in
[`WIRING_TABLE.md`](WIRING_TABLE.md).

## Rotating-bed print geometry

Current owner-reported hardware geometry:

- Actual round print-bed diameter: `18.196236 in` (`462.1843944 mm`).
  This owner correction on 2026-12-28 supersedes the earlier nominal 18-inch
  estimate.
- Round paper-stock diameter: `15 in` (`381.0 mm`).
- Tape margin from every stock edge: `0.25 in` (`6.35 mm`).
- Intended drawing diameter: `14.5 in` (`368.3 mm`).
- Converter planning radius: `184.15 mm` (`7.25 in`).

The tape band between the 15-inch stock edge and 14.5-inch drawing circle is
`0.25 in` wide on every side. The converter's current default preview still
draws the earlier nominal 18-inch bed; this hardware correction does not
change converter defaults, motion limits or park geometry without a separate
verified configuration update.

The 14.5-inch drawn disc is an owner-specified geometry, not a completed
physical reach verification. Recheck the current HOME + REGISTER G54 envelope,
the tight +Y soft limit, and the actual taped-stock clearance before running a
full-disc production program. The active profile also reserves its `1.142 mm`
maximum correction inside the `184.15 mm` limit, producing a current nominal
planning radius of `183.008 mm` with a final corrected envelope no larger than
`184.15 mm`.

### Optical fiducial-ring envelope

The prototype ring's **462.1843944 mm (`18.196236 in`) OD** matches the
owner-reported actual print-bed diameter, while its ID remains 406.4 mm
(`16 in`). The annular band is 27.8921972 mm wide. The ring is intended to
seat with its outside edge matching the bed perimeter, with the east
index-magnet hole registering it in place. Twenty `tag36h11` patterns retain
215.9 mm center radius, 12 mm coded squares and the original 18° spacing, with
the complete 20-tag pattern tilted 9°. An east `6.127 mm` through-hole is
centered at the P112-documented `223.675804 mm` center-to-index-magnet radius;
it locates over the already embedded magnet during gluing and leaves about
4.353 mm nominal material to the revised outer rim.
The black base is 1.2 mm thick; raised white geometry continues to
1.4 mm for one filament swap. The modeled white footprint clears the revised
outer edge by about 7.565 mm and the inner edge by about 5.199 mm, and the ring
inner radius is nominally 12.7 mm outside the 15-inch stock edge. A colored
STEP and one-mesh manifold 3MF are available,
plus a pre-flipped two-material variant with a co-planar flush white-in-black
first layer for manual mid-layer change without AMS,
but the earlier 18.000-inch-OD print's successful mounted IMX477 tag decode
does not qualify the revised rim; actual printed bed rim, material shrink,
tape path, fastening repeatability and revised-rim decode still require
first-article measurement. See
[`camera-inspection/fiducial-ring/README.md`](../../camera-inspection/fiducial-ring/README.md).

### Integrated inlaid bed revision

The approved ring and paper guides are also integrated into the actual linked
Onshape bed solid. The generated pre-flipped two-color 3MF retains the source
`462.184405 mm` diameter and `15.27 mm` overall thickness. The white AprilTags,
15-inch paper circle and centered letter-paper boxes replace `0.20 mm` of the
existing top-face material; the black body receives complementary cavities.
No height is added, no magnet knockout is cut and the original underside and
magnet features remain part of the source-derived solid. See the
[`integrated-bed`](../../camera-inspection/fiducial-ring/integrated-bed/README.md)
record for the source snapshot, print orientation and verification. Physical
print, drive-fit and mounted-camera checks remain open.

## Y drag-chain path

Current configuration, reported by the operator on 2026-10-25:

- The Y drag chain follows the 3030 extrusion for the full Y print travel.
- The former northeast rail pillar had a stairstep transition that forced the
  chain to climb as it approached the pillar.
- The installed replacement pillar has a straight face with no stairstep.

This change removed a recurring friction point that varied with Y position and
was consistent with feed-dependent striations. The operator reports that the
XY-only version of the affected print is now visually flawless. Rotating-bed
tracking remains a separate M-06 verification item.

The replacement part's dimensions, material, and model were not recorded. Do
not treat this note as a dimensional inspection. When servicing the frame,
preserve a straight, unobstructed chain path through the complete Y stroke and
check that the chain is not being lifted by a pillar edge, cable bundle, or
fastener.

Evidence:

- [`2026-10-25-m-13-drag-chain-pillar.md`](../report/lab-notes/2026-10-25-m-13-drag-chain-pillar.md)
- [`2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md`](../research/2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md)
