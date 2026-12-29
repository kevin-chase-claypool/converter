# Integrated two-color AprilTag plotter bed

**Status: two-material 3MF generated and structurally verified; no physical
print or camera qualification has been performed.**

This directory integrates the approved fiducial ring and paper-placement
guides into the actual Onshape plotter-bed solid. The delivered
[`plotter-bed-apriltag-two-color.3mf`](plotter-bed-apriltag-two-color.3mf) is
pre-flipped for printing with the original bed top face on the build plate.

> **Roundness and fused-mesh update:** the initial dense mesh stalled Orca at
> Generating walls, 15%. Intermediate releases fixed the white paper circle
> but left the black perimeter faceted; a contained-overlay release produced
> an unacceptable overlap/internal-wall sliver. The current generator
> Boolean-unions the coarse black core and smooth rim geometry into one
> connected closed black shell before writing the 3MF. The outer rim has a
> maximum 1.4286° angular step, the white guide retains 126 segments per
> circle boundary, and the complete slice finishes headlessly.
> Close/restart any Orca session that already opened an older file and
> re-import this replacement; open projects keep their old in-memory mesh.

> **Owner-selected original release:** the first face-down integrated bed 3MF
> from commit `b208072e` is preserved byte-for-byte as
> [`plotter-bed-apriltag-two-color-first-face-down.3mf`](plotter-bed-apriltag-two-color-first-face-down.3mf).
> Later mesh experiments do not modify that archived file.

## Source snapshot

| Property | Value |
|---|---|
| Onshape element | `Part Studio 2` |
| Document / workspace / element | `34491f6ad8ba0915baf4e9a2` / `7147691261162fb5f44d7cb1` / `cb7aad28f0e6f3e275a3643e` |
| Element microversion | `7dbc71817bcd7d9da8e6af56` |
| Export date | 2026-12-29 |
| Local snapshot | [`onshape-part-studio-2-2026-12-29.step`](onshape-part-studio-2-2026-12-29.step) |
| Source SHA-256 | `b1f76e37cf93ad78bf4aa2bba0081d61c23fb182b99f045cadc8df23819db650` |
| Source topology | one valid solid, 5,333 faces |
| Source diameter / Z envelope | `462.184405 mm` / `-7.50 mm` to `7.77 mm` |
| Original overall thickness | `15.27 mm` |

The Onshape source is the authority for the bed mechanism. The generator
checks the source hash and refuses to build from a changed or substituted STEP
snapshot.

## Delivered files

| File | Purpose |
|---|---|
| [`plotter-bed-apriltag-two-color-first-face-down.3mf`](plotter-bed-apriltag-two-color-first-face-down.3mf) | Exact recovered first release (`b208072e`): pre-flipped bed with white AprilTags/guides embedded flush; owner-selected original |
| [`plotter-bed-apriltag-two-color-first-face-down-ccw16.730839.3mf`](plotter-bed-apriltag-two-color-first-face-down-ccw16.730839.3mf) | First dense release regenerated with the complete white pattern rotated +`16.730839°` CCW in the delivered face-down print view; bed and index-magnet geometry fixed |
| [`plotter-bed-apriltag-two-color.3mf`](plotter-bed-apriltag-two-color.3mf) | Pre-flipped grouped two-material print mesh |
| [`plotter-bed-apriltag-two-color-layout.json`](plotter-bed-apriltag-two-color-layout.json) | Exact source, geometry, mesh, orientation and hash record |
| [`integrated-bed-face-preview.png`](integrated-bed-face-preview.png) | Approved face-up layout preview; illustrative only |
| [`plotter-bed-apriltag-guides-white-inlay.dxf`](plotter-bed-apriltag-guides-white-inlay.dxf) | Face-up 1:1 millimetre CAD interchange boundaries and construction references |
| [`plotter-bed-apriltag-two-color-comparison.json`](plotter-bed-apriltag-two-color-comparison.json) | Measured source-versus-mesh teeth, roundness, diameter and precision comparison |
| [`generate_integrated_bed.py`](../../../tools/cad/generate_integrated_bed.py) | Reproducible CadQuery/OpenCascade generator |
| [`generate_integrated_bed_dxf.py`](../../../tools/cad/generate_integrated_bed_dxf.py) | Reproducible DXF boundary/centerline generator |
| [`compare_integrated_bed_mesh.py`](../../../tools/cad/compare_integrated_bed_mesh.py) | Reproducible exact-BRep to delivered-mesh measurement tool |
| [`rotate_first_integrated_bed_inlay.py`](../../../tools/cad/rotate_first_integrated_bed_inlay.py) | Reproducible rotation of all white markings in the original dense first-release construction |

## Integrated white geometry

All white regions are flush cavities in the existing bed top face. They occupy
original `Z=7.57-7.77 mm`, a `0.20 mm` deep layer, and use the same geometry
after the print-orientation flip.

| Feature | Geometry |
|---|---|
| Fiducials | 20 unique OpenCV AprilTag `tag36h11` IDs `B00`-`B19`, 18° pitch, pattern offset +9° |
| Tag centers / size | `215.9 mm` radius; 12 mm coded square, 1.5 mm module, one-module quiet zone, 15 mm total footprint |
| Paper circle | `15.000 in` (`381.0 mm`) centerline diameter; `1.5 mm` white stroke from radius `189.75-191.25 mm` |
| Portrait paper box | centered `8.5 x 11 in` (`215.9 x 279.4 mm`) boundary with the same `1.5 mm` stroke |
| Landscape paper box | centered `11 x 8.5 in` (`279.4 x 215.9 mm`) boundary with the same `1.5 mm` stroke |
| Guide stroke | `1.5 mm`, equal to the white outer quiet-zone line thickness on each tag |
| Magnet knockout | none; the original Onshape magnet geometry remains untouched |

The circle and the overlapping portrait/landscape boxes have one continuous
guide network. The fiducials contribute 58 disjoint white solids, the circle is
one solid, and the paper-box network is one solid: **60 white components plus
one continuous black bed body**.

## No added thickness

The generator cuts each white solid from the original bed and uses the same
solid as the white material volume:

```text
black bed with cavities + white inlay = original Onshape bed
```

Exact BRep checks:

| Quantity | Value |
|---|---:|
| Original bed volume | `1,107,979.401516688 mm³` |
| White inlay volume | `1,435.630462705 mm³` |
| Black body volume | `1,106,543.771051415 mm³` |
| Black + white − original | `-0.000002567 mm³` |
| Original / finished thickness | `15.27 mm` / `15.27 mm` |

No bed material is added above `Z=7.77 mm`. The underside tooth, pocket,
magnet and other modeled features are preserved by Boolean subtraction from
the original solid.

## DXF CAD interchange

The DXF is in the approved **face-up** coordinate system, centered on the bed
axis, with +X toward the east index magnet. It is 1:1 millimetres and contains
no hatches, solid fills or magnet knockout. The current AutoCAD R12 file uses
only native `LINE` and `CIRCLE` entities for Onshape compatibility. R12 has no
unit header, so select millimetres explicitly during import.

| Layer | Use |
|---|---|
| `WHITE_BOUNDARIES` | 2,320 LINE segments for tag regions/holes and the connected paper-frame network/holes, plus two analytic CIRCLE boundaries |
| `BED_OUTER_REFERENCE` | Bed circle radius `231.092202569 mm` |
| `TAG_FOOTPRINT_REFERENCE` | 80 LINE segments forming twenty nominal 15 mm tag footprints |
| `CENTERLINE_CIRCLE` | True circle radius `190.5 mm` |
| `CENTERLINE_PORTRAIT` / `CENTERLINE_LANDSCAPE` | Four LINE segments each for paper-box boundary centerlines |

The circle's outer/inner white boundaries are native CIRCLE entities at
`191.25 mm` and `189.75 mm`, not polylines or chordal polygons. There is no
reference-point or title-text layer in the Onshape-safe file. Convert the
boundary lines/circles and holes to faces/regions in the importing CAD tool
before extruding; do not extrude every loop independently. The authoritative
depth and two-color volumes remain in the 3MF.

## OrcaSlicer setup

The 3MF contains one grouped object with two colored component meshes:

- material 1, `#F5F5F5`: `white_fiducial_and_guide_inlay`;
- material 2, `#141414`: `black_bed_body_with_flush_cavities`.

The mesh is already pre-flipped:

```text
(x, y, z) -> (x, -y, 7.77 - z)
```

The original top face is therefore on the build plate at print `Z=0`.
White and black are complementary at `Z=0.00-0.20 mm`; the original underside
features point upward and finish at `Z=15.27 mm`. After printing, turn the bed
over so the flush inlaid face points upward.

### Two-material print

1. Import the 3MF as one grouped object.
2. Keep material 1 white and material 2 black.
3. Use a `0.20 mm` first layer so layer 1 covers the complete inlay depth.
4. Slice and confirm the white and black regions reproduce the approved face
   preview without mirroring or auto-orientation.

### One-extruder manual swap

The manual pause is not embedded in the geometry or generic 3MF. Verify in
the sliced preview/G-code that:

1. every white layer-1 path prints before any black layer-1 path;
2. one pause/color change occurs at that boundary while still inside layer 1;
3. white changes once to black;
4. black completes layer 1 and prints the rest of the bed.

If the slicer interleaves black paths before all white paths, do not print
until the layer-1 ordering is corrected.

## Verification completed

- Onshape STEP snapshot hash matches the recorded export.
- Source is one valid solid with one unbroken planar circular top face.
- All 60 white solids are valid and lie within the original top disc.
- Black body remains one valid solid after the exact Boolean cut.
- White plus black volume closes to the original within `0.0000026 mm³`.
- White inlay/guide mesh: `0.02 mm` linear / `0.10 rad` angular; 2,200
  vertices, 4,304 triangles; zero boundary, non-manifold, winding or
  degenerate errors.
- Black structured core mesh: `0.05 mm` linear / `0.80 rad` angular; 39,998
  vertices, 79,992 triangles; zero boundary, non-manifold, winding or
  degenerate errors.
- Smooth black rim construction input: `0.02 mm` linear / `0.05 rad` angular;
  2,016 vertices, 4,032 triangles covering exact original top/bottom rim
  ranges. Both are proven subsets of the black body by BRep intersection.
- Final black component after Manifold Boolean union: 42,495 vertices, 85,186
  triangles in **one connected closed oriented shell**. No overlay shell,
  internal core/rim interface or overlap wall remains.
- Actual white circle boundaries: 126 vertices at both `189.75 mm` and
  `191.25 mm` radius; maximum angular step `2.85715°`; estimated chord sag
  `0.059 mm` or less. The earlier all-coarse release had only 16 vertices per
  circle at 22.5° spacing and was visibly polygonal.
- Actual fused black outer rim: 308 boundary vertices with a maximum `1.4286°`
  angular gap, maximum chord sag `0.017968 mm`, and diametral roundness zone
  `0.035917 mm`. The earlier coarse black rim was a 16-gon with `4.4404 mm`
  sag.
- OrcaSlicer isolated CLI `--info`: exit `0`, `manifold = yes`,
  `number_of_facets = 89490`, `number_of_parts = 61`, reported print envelope
  `462.184418 x 462.184418 x 15.270000 mm`.
- Headless Orca slice using copied owner presets (`RatRig V-Core 4 HYBRID 500
  0.4 nozzle - Copy`, `RatRig Generic PETG - Copy` twice, and the selected
  `0.20 mm` ABS-Reg process): exit `0` in **33.99 seconds**, generating a
  `69,852,264`-byte
  `plate_1.gcode`.
- `tools.tests.test_integrated_bed`: **9/9 passed** with Python 3.12,
  including white-guide and outer-rim roundness, saved comparison metrics,
  and native DXF/R12 checks.
- 3MF SHA-256:
  `b3bc04b6d4110656c91490f4818486f3cabd1db44df216ef02242223917d3013`.
- DXF SHA-256:
  `5f24f828ee64f874910bd6dd063770e8ea6ffd60ee8c2d84de63c28f5bf831d3`.

White and smooth-rim input meshes each differ from their exact BRep volumes by
about `-0.010%`. The coarse core alone differs by `+0.207%`; the final fused
black mesh differs by `+0.53248%` because the union resolves the round rim
against the full polygonal core. The exact BRep closure above owns the
zero-thickness/no-material-loss claim. Orca's 61 parts are 60 white components
plus one fused black bed.

The original dense mesh and uncut bed both stalled; the black-only fine mesh
also stalled while the white-only mesh and previous small ring sliced in about
one second. This isolated facet density on the complex bed, not the color
grouping, Boolean cavities or invalid topology. The interim all-coarse body
fixed slicing but faceted both circular silhouettes. Selective per-face meshing
failed manifold closure; quadric decimation and globally smooth meshes were
closed but exceeded 90 seconds in Orca. Touching cut rim shells also exceeded
90 seconds. Simply leaving the smooth rims as overlapping shells was rejected:
Orca displayed overlap/internal-wall slivers and did not slice the GUI job.
The final file contains the Boolean-union result, with no contained shell left
in the delivered black mesh. Complete diagnosis is recorded in
`HW-20261229-006` and `HW-20261229-007`.

## Source comparison

| Property | Exact Onshape BRep | Delivered print mesh |
|---|---:|---:|
| Bed diameter / radius | `462.184405138` / `231.092202569 mm` | `462.184418` / `231.092209 mm` envelope |
| Finished thickness | `15.270000 mm` | `15.270000 mm` |
| Outer-rim roundness | exact circle | 308 fused boundary vertices; max gap `1.4286°`; `0.017968 mm` max sag |
| Drive teeth / pitch | 720 / `0.5°` | 720 / `0.5°` dominant harmonic |
| Tooth-profile error | reference | `0.008525 mm` RMS / `0.073154 mm` max |
| General signed-volume error | reference | white `-0.010%`; fused black mesh `+0.53248%` |

The tooth comparison uses an exact BRep section and delivered core mesh at a
representative mid-tooth height, sampled in 7,200 angular bins. The full
machine-readable result, including radial limits and harmonic dominance, is
in [`plotter-bed-apriltag-two-color-comparison.json`](plotter-bed-apriltag-two-color-comparison.json).

## Still requiring physical evidence

1. Confirm the 500-class printer/profile accepts the `462.185 mm` XY envelope
   and the chosen filament/color process.
2. Inspect the sliced first layer for white continuity, color order and any
   unwanted support, seam or purge placement.
3. Measure printed OD, tooth/drive features, thickness and flushness; confirm
   the finished bed still fits and rotates as the original part did.
4. Decode all `B00`-`B19` with the mounted camera and qualifying lighting.
5. Confirm the 15-inch paper circle and both letter-paper guides by physically
   placing the actual stock pieces.

Do not treat the synthetic preview, Orca load check or exact CAD closure as a
physical print or optical commissioning result.
