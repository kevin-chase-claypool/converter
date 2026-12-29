# Optical fiducial ring prototype — 18.196236-inch outer diameter

**Status: revised STEP/3MF generated; this resized revision is not yet printed
or optically qualified.**

The files in this directory allow a physical prototype to be printed and
tested with the installed IMX477. They do not establish that the chosen tag
module size is resolvable at the real camera working distance, that one color
swap yields reliable decode contrast, or that the unfeatured ring stays
registered to the rotating bed. Do not treat a successful print as
commissioning evidence without the checks below.

The earlier `18.000 in` OD prototype was printed, temporarily taped to the bed
and decoded at all 20 IDs with the final IMX477 optics. That readability result
belongs to the earlier outside rim. The repository geometry now uses the
owner-corrected outer diameter below; its added material has not been printed,
fit or optically requalified.

## Released prototype files

| File | Purpose |
|---|---|
| [`fiducial-ring-18in-outer-1in.step`](fiducial-ring-18in-outer-1in.step) | Colored CadQuery assembly: black annular background and white fiducial relief |
| [`fiducial-ring-18in-outer-1in-first-layer-inlay.3mf`](fiducial-ring-18in-outer-1in-first-layer-inlay.3mf) | Pre-flipped two-material grouped mesh; white fiducials and complementary black background are co-planar on layer 1, with a continuous black body above and no overhang |
| [`fiducial-ring-18in-outer-1in.3mf`](fiducial-ring-18in-outer-1in.3mf) | Normal-orientation single manifold fallback: black body first, then one swap to white for the final relief layer |
| [`fiducial-ring-layout.json`](fiducial-ring-layout.json) | Exact family/IDs/module patterns, transforms, dimensions, provenance and artifact hashes |
| [`fiducial-ring-preview.png`](fiducial-ring-preview.png) | Top-view layout proof, not a physical photograph |
| [`generate_fiducial_ring.py`](../../tools/cad/generate_fiducial_ring.py) | Reproducible parametric generator |

The `18in-outer-1in` artifact filenames are retained from the original release
as stable references; the file contents now use the dimensions below.

## Integrated two-color bed deliverable

The approved fiducials and paper-placement guides are now integrated directly
into the linked Onshape plotter-bed solid. The generated
[`plotter-bed-apriltag-two-color.3mf`](integrated-bed/plotter-bed-apriltag-two-color.3mf)
is pre-flipped for printing with the original bed top face on the build plate.
It preserves the source `15.27 mm` thickness, cuts no magnet knockout and adds
no material above the original top face. See the
[`integrated-bed`](integrated-bed/README.md) record for the Onshape snapshot,
geometry, print setup and verification.

## Chosen prototype geometry

The owner initially directed the outer 1-inch band and a single color swap
with black background and white fiducial foreground. The owner subsequently
corrected the ring's outer diameter to **18.196236 in** to match the actual
round print-bed diameter and give the east embedded-index-magnet clearance
more outside-rim material. Matching the bed perimeter is intended to seat the
ring near-concentrically, with the magnet hole registering it against
rotation. The inner bore, magnet-hole allowance and tag orbit remain
unchanged.

| Property | Value |
|---|---:|
| Ring outer diameter | `18.196236 in` = `462.1843944 mm` |
| Ring outer radius | `231.0921972 mm` |
| Ring inner diameter | `16 in` = `406.4 mm` |
| Ring inner radius | `203.2 mm` |
| Annular band width | `1.098118 in` = `27.8921972 mm` |
| Black base thickness | `1.20 mm` |
| Normal top-relief white height | `0.20 mm` above black |
| First-layer inlay | Flush white and black complements, both at `Z=0.00-0.20 mm` |
| Total thickness | `1.40 mm` |
| Recommended layer height | `0.20 mm` |
| Swap for first-layer inlay | During layer 1: white paths first, manual change to black before any black layer-1 path |
| Swap for normal fallback | Black through `Z=1.20 mm`, then white final layer |
| Tag family | AprilTag `tag36h11`, OpenCV `DICT_APRILTAG_36h11` |
| Tag count / IDs | 20 unique tags, `B00`-`B19`, plus the east magnet clearance at the half-pitch point |
| Coded marker size | `8 x 8` modules = `12.0 mm` square |
| Module pitch | `1.5 mm` |
| White quiet zone | one module = `1.5 mm` on every side |
| Total per-tag footprint | `10 x 10` modules = `15.0 mm` square |
| Tag center radius | `215.9 mm`, held fixed at the original orbit |
| Tag angular pitch | `360 / 20` = `18 deg` |
| Pattern installation tilt | `9 deg`, half the fiducial pitch |
| `B00` datum | `+9 deg` counter-clockwise from the east magnet; the tag's top points radially outward |
| `B19` position | `-9 deg` (`351 deg`) |

The generated white geometry is slightly overlapped by `0.001 mm` for a valid
OpenCascade Boolean union. This has no practical print-scale effect. The
nominal white footprint spans radius `208.4-223.526 mm`, leaving about
`5.199 mm` to the ring inner edge and `7.565 mm` to the revised outer rim after
the overlap allowance. This clearance is to the declared ring edges only; the
actual printed bed rim, tape path, fastening and material shrink still require
first-article measurement.

## East embedded-index-magnet clearance

The ring does **not** contain or encapsulate a magnet. It has a through-hole
that locates over the already embedded outer perimeter index magnet in the
rotating bed.

| Property | Value |
|---|---:|
| Authoritative center-to-index radius | `223.675804 mm` |
| Hole center | east / `+X`, `(223.675804, 0) mm` |
| Nominal magnet diameter | `6.000 mm` |
| Diametral hole allowance, already included | `0.005 in` = `0.127 mm` |
| Through-hole diameter: `6.000 mm + 0.127 mm` | `6.127 mm` |
| Hole outer radial extent | `226.739304 mm` |
| Remaining nominal material to revised `231.0921972 mm` rim | `4.3528932 mm` |
| Hole inner radial extent | `220.612304 mm` |
| Source | `firmware/grblhal/macros/P112.macro` measured radius |

The hole passes through the full `1.40 mm` ring thickness, so it does not
depend on magnet thickness. The `223.675804 mm` value is the center-to-index
radius used by P112; the P112 sensor path stops about 2 mm inboard for machine
travel clearance and is not the magnet center radius.

The hole center remains **223.675804 mm** (`8.805347 in`) from bed center. The
outer rim grew from the earlier nominal `228.6 mm` radius to `231.0921972 mm`,
matching the owner-reported actual print-bed radius while leaving all fiducial
centers at their original `215.9 mm` radius. The matching perimeter and index
magnet are intended to provide mechanical rough seating; optical commissioning
still establishes measured centers, angles and residuals.

All 20 tags remain present at the original 18° spacing. The complete tag
pattern is rotated 9°, so the east magnet center is exactly halfway between
`B19` at `-9 deg` and `B00` at `+9 deg`. There is no tag exactly at east, but
the two adjacent tags are only 9° away on each side. The embedded east magnet
is the placement datum; commission all actual tag poses relative to the
optically established reference rather than treating nominal angles as truth.

The installed drawing/stock geometry remains larger than the earlier 14-inch
camera-planning baseline: 14.5-inch requested drawing circle (`184.15 mm`
radius) and 15-inch stock (`190.5 mm` radius). The new ring inner radius is
`203.2 mm`, leaving `12.7 mm` nominally outside the stock edge.

## Why the geometry has two heights

The base annulus runs from `Z=0` through `Z=1.20 mm`. Only the white-module
geometry continues from `Z=1.20` through `Z=1.40 mm`:

- the one-module white quiet-zone frame around each tag is raised;
- the white data cells from the encoded `tag36h11` pattern are raised;
- the black border and black data cells remain at the `1.20 mm` black base
  surface, recessed by `0.20 mm` relative to white.

This produces standard dark-on-light fiducials inside white quiet zones while
the surrounding ring remains black.

## OrcaSlicer procedure — flush first-layer inlay

Use `fiducial-ring-18in-outer-1in-first-layer-inlay.3mf`.

The 3MF is pre-flipped and grouped as one object with two colored parts:

- `white_fiducial_inlay` contains every white quiet-zone/data region from
  `Z=0.00-0.20 mm`;
- `black_body_with_flush_cavities` contains the complementary black regions on
  `Z=0.00-0.20 mm` plus the full annular body from `Z=0.20-1.40 mm`.

On layer 1, every point across the annulus is either white or black at the
same Z. Layer 2 has a continuous black annulus supported by both colors below
it. There is no first-layer island beneath an otherwise full overhanging
ring, and no support material is needed.

### Manual single-extruder sequence

1. Import the 3MF as one grouped object. Preserve the white part as material 1
   and the black body as material 2.
2. Set all layers, including the first, to `0.20 mm`; disable supports.
3. Slice so Orca emits **all white layer-1 paths before any black path**.
4. At the end of the white layer-1 paths and still within layer 1, manually
   pause and swap the single spool from white to black.
5. Resume. Black prints the complementary gap-filling background on layer 1,
   then the full annulus through `Z=1.40 mm`.
6. Remove the ring and turn it over so the flush, originally bed-facing
   white/black face points outward/up.

This 3MF encodes the two colors and their geometry, but generic 3MF does not
execute a toolpath pause by itself. No-AMS printing therefore requires either:

- Orca/manual-change configuration that assigns the two colored parts to the
  same physical extruder and inserts the swap only after all white layer-1
  paths; or
- post-slicing insertion of one manual pause/M600 at the material boundary in
  layer 1.

Verify from the sliced preview/G-code that white layer-1 paths are contiguous
and no black layer-1 extrusion occurs before the pause. If a single-filament
slicer alternates or prints black before white, it cannot produce the inlay
with only one manual swap.

## OrcaSlicer procedure — normal top-relief fallback

1. Load `fiducial-ring-18in-outer-1in.3mf`. It is one manifold object with two
   exposed Z levels: `0-1.20 mm` and `1.20-1.40 mm`.
2. Select the printer/material profile and verify the outer footprint fits the
   selected build plate. The model is a flat `462.1843944 mm` ring and contains no
   generated brim, supports or attachment features.
3. Set a `0.20 mm` layer height, including the first layer if possible, so the
   six lower layers end exactly at `1.20 mm`.
4. Load black for the first filament.
5. Add **one color change / filament swap** at the next layer after `Z=1.20 mm`
   (layer 7 when layers are numbered from 1). Change to white.
6. Slice and preview. The six lower layers should be black. The final layer
   should contain only the raised quiet-zone frames and white data cells.
7. Do not assign a second extruder to the model. The 3MF is intentionally a
   single mesh because the print process is one global filament change by Z.

No material, nozzle, temperature, speed or bed-adhesion recipe is asserted.
The chosen filament pair must maintain contrast and bond at the swap layer.

## Verification already completed

- The generator encoded all 20 patterns with OpenCV's real
  `DICT_APRILTAG_36h11` dictionary rather than hand-authored patterns.
- OpenCV detected all IDs `0-19` from the full generated top-view preview at
  approximately five pixels per module. The preview has no perspective blur,
  camera noise, lighting gradient or physical recess shadow.
- Each white relief Boolean result is a valid CadQuery solid. The print union
  tessellates as one watertight component in Trimesh.
- The installed OrcaSlicer CLI loaded the 3MF with `--info`: exit 0,
  `462.184 x 462.184 x 1.400 mm`, `manifold = yes`, `number_of_parts = 1`,
  volume `46112.714844 mm^3` including the east through-hole.
- The installed OrcaSlicer CLI loaded the pre-flipped first-layer-inlay 3MF
  with `--info`: exit 0, the same envelope, `manifold = yes`,
  `number_of_parts = 59` (one continuous black body plus 58 white inlay
  volumes grouped under one colored object), volume `53231.281250 mm^3`.
- `tools.tests.test_fiducial_ring` passes `3/3` with Python 3.12 and checks
  the fixed tag orbit, revised annulus bounds, volumes, colors, ZIP/XML
  integrity, artifact hashes and all 20 decoded tag IDs.

## Physical qualification still required

The 2026-12-28 IMX477 sweep on the earlier `18.000 in` OD prototype decoded
all 20 IDs. It does not establish dimensional fit or decode for the revised
rim. For the resized revision:

1. Measure printed OD/ID, thickness and tag module pitch with calipers and
   confirm no lift/warp prevents flat seating on the rotating bed.
2. Decode all `B00`-`B19` with the real mounted IMX477 at its actual working
   distance, focus, resolution, exposure and lighting while tags pass through
   the planned station orientations.
3. Verify white/black contrast for both the flush inlay and normal relief
   options. Resize the coded square, quiet zone or relief if decode
   repeatability is inadequate.
4. Test fit and repeatable seating of the `6.127 mm` through-hole over the
   existing `223.675804 mm` radius east magnet. The hole is a clearance
   locating feature, not a latch or structural fastener; no clips or locking
   feature are modeled.
5. Commission actual tag centers/orientations relative to the optically
   estimated center and east magnet station. `B00` is nominally `+9 deg` from
   east and the overall fiducial pitch remains `18 deg`; nominal angles are
   not measured angular truth.

Only after those checks should the dimensions be frozen and the ring promoted
to a production inspection reference. The open printability gate is now a
prototype qualification gate, not a reason to withhold these generated files.
