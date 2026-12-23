# 18-inch outer-1-inch optical fiducial ring prototype

**Status: prototype STEP/3MF generated at the owner's direction; optical and
first-article qualification pending.**

The files in this directory allow a physical prototype to be printed and
tested with the installed OV5647. They do not establish that the chosen tag
module size is resolvable at the real camera working distance, that one color
swap yields reliable decode contrast, or that the unfeatured ring stays
registered to the rotating bed. Do not treat a successful print as
commissioning evidence without the checks below.

## Released prototype files

| File | Purpose |
|---|---|
| [`fiducial-ring-18in-outer-1in.step`](fiducial-ring-18in-outer-1in.step) | Colored CadQuery assembly: black annular background and white fiducial relief |
| [`fiducial-ring-18in-outer-1in-first-layer-swap.3mf`](fiducial-ring-18in-outer-1in-first-layer-swap.3mf) | Pre-flipped single manifold mesh for manual white layer 1, then one swap to black for the remaining body |
| [`fiducial-ring-18in-outer-1in.3mf`](fiducial-ring-18in-outer-1in.3mf) | Normal-orientation single manifold fallback: black body first, then one swap to white for the final relief layer |
| [`fiducial-ring-layout.json`](fiducial-ring-layout.json) | Exact family/IDs/module patterns, transforms, dimensions, provenance and artifact hashes |
| [`fiducial-ring-preview.png`](fiducial-ring-preview.png) | Top-view layout proof, not a physical photograph |
| [`generate_fiducial_ring.py`](../../tools/cad/generate_fiducial_ring.py) | Reproducible parametric generator |

## Chosen prototype geometry

The owner directed use of the **outer 1 inch** and a **single color swap** with
black background and white fiducial foreground.

| Property | Value |
|---|---:|
| Ring outer diameter | `18 in` = `457.2 mm` |
| Ring inner diameter | `16 in` = `406.4 mm` |
| Radial band width | `1 in` = `25.4 mm` |
| Black base thickness | `1.20 mm` |
| Raised white relief | `0.20 mm` |
| Total thickness | `1.40 mm` |
| Recommended layer height | `0.20 mm` |
| Swap for first-layer variant | White layer 1, then black through `Z=1.40 mm` |
| Swap for normal fallback | Black through `Z=1.20 mm`, then white final layer |
| Tag family | AprilTag `tag36h11`, OpenCV `DICT_APRILTAG_36h11` |
| Tag count / IDs | 20 unique tags, `B00`-`B19` |
| Coded marker size | `8 x 8` modules = `12.0 mm` square |
| Module pitch | `1.5 mm` |
| White quiet zone | one module = `1.5 mm` on every side |
| Total per-tag footprint | `10 x 10` modules = `15.0 mm` square |
| Tag center radius | `215.9 mm`, mid-band |
| Angular spacing | `18 deg` |
| `B00` datum | east / `+X`; the tag's top points radially outward |

The generated white geometry is slightly overlapped by `0.001 mm` for a valid
OpenCascade Boolean union. This has no practical print-scale effect. The
nominal white footprint spans radius `208.4-223.526 mm`, leaving about
`5.199 mm` to the ring inner edge and `5.073 mm` to the outer rim after the
overlap allowance. This clearance is to the declared ring edges only; the
actual printed bed rim, tape path, fastening and material shrink still require
first-article measurement.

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

## OrcaSlicer procedure — manual first-layer swap, no AMS

Use `fiducial-ring-18in-outer-1in-first-layer-swap.3mf`.

1. The 3MF is already pre-flipped. Its first `0.20 mm` contains only the white
   quiet-zone/data-cell islands; the full annular black body begins at
   `Z=0.20 mm` and continues through `1.40 mm`.
2. Use one extruder and one filament slot. Do not configure AMS, MMU or a
   second extruder.
3. Set every layer including the first to `0.20 mm`. Set the first filament to
   white. Disable generated supports. Avoid a standard brim because white brim
   around the internal data cells would change the fiducial pattern.
4. Print layer 1 only. At `Z=0.20 mm`, manually pause or use the printer's
   filament-change command, replace white with black, and continue.
5. The remaining six layers are black. Remove the print and turn it over so
   the originally bed-facing white/black tag face points outward/up.
6. The visible fiducials remain relief geometry: white surfaces are `0.20 mm`
   proud of the black cells. They are not flush co-planar inlays, and the
   first layer consists of isolated islands. Confirm every quiet-zone frame
   and white cell adhered before using the ring.

This is the owner-selected first-layer-swap process. It is less forgiving than
the normal orientation because the disconnected pattern prints directly on
the build plate and six black layers are deposited above it.

## OrcaSlicer procedure — normal top-relief fallback

1. Load `fiducial-ring-18in-outer-1in.3mf`. It is one manifold object with two
   exposed Z levels: `0-1.20 mm` and `1.20-1.40 mm`.
2. Select the printer/material profile and verify the outer footprint fits the
   selected build plate. The model is a flat `457.2 mm` ring and contains no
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
  `457.199 x 457.200 x 1.400 mm`, `manifold = yes`, `number_of_parts = 1`.
- The installed OrcaSlicer CLI also loaded the pre-flipped first-layer-swap
  3MF with `--info`: exit 0, the same envelope, `manifold = yes`,
  `number_of_parts = 1`.
- `tools.tests.test_fiducial_ring` passes `3/3` with Python 3.12 and checks
  tag decoding, annulus bounds, volumes, colors, ZIP/XML integrity and artifact
  hashes.

## Physical qualification still required

1. Measure printed OD/ID, thickness and tag module pitch with calipers and
   confirm no lift/warp prevents flat seating on the rotating bed.
2. Decode all `B00`-`B19` with the real mounted OV5647 at its actual working
   distance, focus, resolution, exposure and lighting while tags pass through
   the planned station orientations.
3. Verify white/black contrast survives extrusion lines and the one-layer
   0.20 mm recess. Resize the coded square, quiet zone or relief if decode
   repeatability is inadequate.
4. Define and test a repeatable latch/fastening method. This prototype has no
   holes, clips, locating lip or fixture because the actual bed rim and
   available annular hardware have not been measured.
5. Commission actual tag centers/orientations relative to the optically
   estimated center and `B00` zero. Nominal 18-degree spacing is not measured
   angular ground truth.

Only after those checks should the dimensions be frozen and the ring promoted
to a production inspection reference. The open printability gate is now a
prototype qualification gate, not a reason to withhold these generated files.
