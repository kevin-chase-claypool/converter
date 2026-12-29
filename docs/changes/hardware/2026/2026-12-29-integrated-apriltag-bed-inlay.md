---
id: HW-20261229-001
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: superseded
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/cad/generate_integrated_bed.py
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - fiducial-ring
  - integrated-bed
  - apriltag
  - paper-guide
  - onshape
  - two-material
  - flush-inlay
  - 3mf
related:
  - HW-20261228-003
  - HW-20261228-002
---

# Integrate AprilTags and paper guides into the Onshape plotter bed

> **Superseded by `HW-20261229-002` for the delivered mesh only:** The source,
> exact geometry and zero-thickness design remain valid. Orca stalled while
> generating walls from the initial 369,546-facet tessellation. The replacement
> uses the same exact BRep and a slicer-safe mixed deflection that completes a
> full two-color slice. The artifact hash and mesh counts below describe the
> superseded first mesh, not the current file.

## Summary

Generated
`plotter-bed-apriltag-two-color.3mf`, a pre-flipped two-material print mesh
that integrates the approved white fiducials and paper-placement guides into
the actual linked Onshape bed.

The white geometry is flush with the original bed face. It occupies a
`0.20 mm` deep top layer and uses the original material volume rather than
adding relief. The finished bed remains **15.27 mm thick**, exactly the
Onshape source thickness.

Per owner correction, the integrated design has **no magnet knockout**. The
source bed's magnet and underside features remain intact.

## Reason

The standalone fiducial ring required separate placement. The owner supplied
the actual Onshape `Part Studio 2` bed and requested one integrated bed 3MF so
the AprilTags and paper guides could print in two colors after flipping the
bed model upside down in Orca.

The approved face layout adds:

- the 20 `tag36h11` fiducials on their existing 215.9 mm orbit;
- a 15.000-inch centerline-diameter white circle for placing the circular
  white paper;
- centered portrait `8.5 x 11 in` and landscape `11 x 8.5 in` paper boxes.

The owner corrected the guide strokes to `1.5 mm`, matching each tag's white
outer quiet-zone line, rather than the 15 mm overall tag footprint. The owner
also confirmed that the standalone ring's magnet clearance is unnecessary
when the pattern is integrated into the source bed itself.

## Implementation

### Source snapshot

- Onshape document `34491f6ad8ba0915baf4e9a2`, workspace
  `7147691261162fb5f44d7cb1`, element `cb7aad28f0e6f3e275a3643e`
  (`Part Studio 2`), element microversion `7dbc71817bcd7d9da8e6af56`.
- Exported the element to STEP on 2026-12-29 through the signed Onshape API
  and committed the 6,039,896-byte snapshot with SHA-256
  `b1f76e37cf93ad78bf4aa2bba0081d61c23fb182b99f045cadc8df23819db650`.
- The generator verifies that hash before reading the source.
- The source is one valid solid, diameter `462.184405 mm`, overall
  `Z=-7.50` to `7.77 mm`, thickness `15.27 mm`, with one unbroken circular
  planar top face.

### Flush two-color split

- White regions occupy original `Z=7.57-7.77 mm`, a `0.20 mm` deep top slab.
- Each white solid is subtracted from the exact source bed to create the
  complementary black body.
- The same white solids become material 1; the cut bed remains material 2.
- The generator checks that black volume plus white volume equals the source
  bed volume. The observed closure error is `-0.000002567 mm³`.
- No material is added above the original top face. Original and finished
  thickness are both `15.27 mm`.
- The generator subtracts no magnet pocket, hole or clearance. Magnet and
  underside geometry come only from the unmodified source solid.

### Integrated white geometry

- Twenty unique OpenCV `DICT_APRILTAG_36h11` IDs `B00`-`B19`, 12 mm coded
  squares, 1.5 mm modules and one-module white quiet zones, at 215.9 mm
  radius, 18° pitch and +9° pattern offset.
- The fiducial geometry forms 58 disjoint white solids.
- The paper circle is a `381.0 mm` (`15.000 in`) centerline-diameter annulus
  with a `1.5 mm` radial stroke, spanning radii 189.75-191.25 mm.
- Portrait `8.5 x 11 in` (`215.9 x 279.4 mm`) and landscape
  `11 x 8.5 in` (`279.4 x 215.9 mm`) paper boundaries are centered on the bed
  axis and use the same `1.5 mm` stroke.
- The intersecting portrait/landscape strokes union into one connected white
  solid. Total white geometry is 60 components; black is one continuous body.

### Pre-flipped print mesh

- The 3MF applies `(x, y, z) -> (x, -y, 7.77 - z)`, a 180° rotation about X
  followed by translation of the original top face to print `Z=0`.
- White and black are complementary at print `Z=0.00-0.20 mm`.
- The original underside features extend upward and finish at `Z=15.27 mm`.
- The 3MF contains one grouped object with two colored component meshes:
  white material 1 and black material 2.
- For manual single-extruder printing, the sliced toolpath must emit all white
  layer-1 paths first, pause inside layer 1, swap once to black and then
  finish the bed. The generic 3MF does not execute that pause automatically.
- After printing, the owner turns the bed over so the flush face points up.

## Verification

- `tools.tests.test_integrated_bed`: **5/5 passed**.
- Source snapshot hash matches.
- Source and post-cut black surfaces are valid; black remains one solid.
- All 60 white solids are valid and lie inside the unbroken source top disc.
- Exact volume check: source `1,107,979.401516688 mm³`; white
  `1,435.630462705 mm³`; black `1,106,543.771051415 mm³`; closure delta
  `-0.000002567 mm³`.
- Mesh settings: `0.02 mm` linear deflection and `0.10 rad` angular
  deflection.
- White mesh: 2,200 vertices, 4,304 triangles; zero boundary, non-manifold,
  winding or degenerate errors.
- Black mesh: 182,623 vertices, 365,242 triangles; zero boundary,
  non-manifold, winding or degenerate errors.
- Isolated OrcaSlicer `--info` load: exit 0, `manifold = yes`,
  `number_of_facets = 369546`, `number_of_parts = 61`, envelope
  `462.184418 x 462.152832 x 15.270000 mm`, volume `1,107,840 mm³`.
- The 61 Orca parts are 60 white inlay components plus one black bed body.
- 3MF SHA-256:
  `67d48df3b9acf803c7848436ddf0442514bf836031d7e4e52c27cf04d5d9e1d5`.
- Documentation index generation and link checks passed.

No physical print, filament-order slice, drive-fit measurement, rotation test
or mounted-camera decode has been performed.

## Struggles and rejected approaches

- Raising the ring geometry would increase bed thickness or obscure the
  original face, so the design uses an exact complementary volume split
  instead of overlaying raised solids.
- Applying the 15 mm overall tag footprint as a guide-line width was rejected
  after owner correction. The delivered stroke is 1.5 mm, matching the tag's
  white outer line.
- Cutting the standalone ring's `6.127 mm` magnet clearance into the bed
  would destroy existing source geometry. It is omitted.
- A conservative bounding-box-inside-circle check falsely rejected rotated
  tag boxes because their axis-aligned box corners exceed the actual vertex
  envelope. The generator now checks the actual BRep vertices.
- Directly importing the 6 MB analytic Onshape STEP takes about 93 seconds in
  CadQuery on this host. The generator accepts a temporary BREP cache for
  repeat work while continuing to hash-check the committed STEP as the
  authority.

## Risks and follow-up

- This is a generated, structurally verified print file, not physical
  evidence. Print and measure the full bed before replacing or powering the
  installed bed.
- Confirm the printer/profile accepts the 462.185 mm envelope and inspect
  support needs created by the original underside features pointing upward
  in the pre-flipped print orientation.
- Verify white layer-1 paths are continuous and ordered before black for the
  chosen two-extruder or manual-swap workflow.
- Measure drive teeth, diameter, flatness, thickness and flushness; confirm
  rotation, runout, bed-seating and any original magnet fit still behave like
  the source part.
- The approved preview is synthetic. Decode all `B00`-`B19` under mounted
  camera optics/lighting and place actual 15-inch, portrait and landscape
  paper pieces to qualify the guides.
- Converter defaults/rendering still use the earlier nominal 457.2 mm bed
  diameter. This hardware print file does not change machine settings or
  motion envelopes.

## Files

- `camera-inspection/fiducial-ring/integrated-bed/onshape-part-studio-2-2026-12-29.step`:
  exact linked Onshape source snapshot.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf`:
  primary pre-flipped two-material print deliverable.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-layout.json`:
  source, dimensions, volume closure, mesh topology and artifact hash.
- `camera-inspection/fiducial-ring/integrated-bed/integrated-bed-face-preview.png`:
  owner-approved face-up layout preview.
- `camera-inspection/fiducial-ring/integrated-bed/README.md`: source,
  geometry, Orca setup and qualification boundary.
- `tools/cad/generate_integrated_bed.py`: reproducible exact-Boolean generator
  and 3MF writer.
- `tools/tests/test_integrated_bed.py`: source, dimensions, no-thickness,
  no-knockout, topology, 3MF grouping and hash checks.
- Camera, hardware CAD, mechanical-frame, BOM and engineering-log current-state
  records.
