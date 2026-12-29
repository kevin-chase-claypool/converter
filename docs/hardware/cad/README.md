# Hardware CAD

This directory contains project CAD references, generated models, and exported
geometry used for fit checks and course documentation.

## Onshape API workflow

Use the Onshape API helper when CAD exports need to be reproducible from the
current cloud model instead of manually downloaded.

Credentials are stored in Windows user environment variables, not in the
repository:

```powershell
powershell -ExecutionPolicy Bypass -File tools\onshape\set_onshape_env.ps1
```

After opening a new terminal, check access:

```powershell
python tools\onshape\onshape_client.py list-documents --limit 5
```

Useful commands:

```powershell
python tools\onshape\onshape_client.py parse-url "https://cad.onshape.com/documents/.../w/.../e/..."
python tools\onshape\onshape_client.py document --url "https://cad.onshape.com/documents/.../w/.../e/..."
python tools\onshape\onshape_client.py elements "https://cad.onshape.com/documents/.../w/..."
python tools\onshape\onshape_client.py export-partstudio-step "https://cad.onshape.com/documents/.../w/.../e/..." "docs\hardware\cad\exports\part-name.step"
```

Record the Onshape document URL, workspace or version ID, exported filename, and
date in the relevant report or lab note when a model snapshot is used as
evidence.

The helper implements Onshape API-key request signing using `ONSHAPE_ACCESS_KEY`,
`ONSHAPE_SECRET_KEY`, and `ONSHAPE_BASE_URL`. It uses only the Python standard
library.

## Camera optical fiducial ring prototype

The first camera-ring prototype is generated under
[`camera-inspection/fiducial-ring/`](../../../camera-inspection/fiducial-ring/README.md)
rather than copied into this reference-CAD directory. The owner widened the
outside rim to match the actual round print-bed diameter and improve the east
index-magnet clearance:

- outer diameter `18.196236 in` = `462.1843944 mm`, outer radius
  `231.0921972 mm`; inner diameter remains `16 in` = `406.4 mm`;
- annular band width `27.8921972 mm` (`1.098118 in`); the revised outside
  radius matches the owner-reported `231.0921972 mm` print-bed radius;
- 20 unique AprilTag `tag36h11` IDs from OpenCV's real dictionary;
- 12 mm coded square (`8 x 8` modules at `1.5 mm`), plus a one-module white
  quiet zone, with tag centers held at the original `215.9 mm` radius and the
  original `18°` angular spacing; the complete 20-tag pattern is tilted `9°`;
- east `6.127 mm` through-hole at `223.675804 mm` center radius, matching the
  documented embedded index-magnet radius with `0.005 in` diametral clearance;
  the hole's outer radial extent is `226.739304 mm`, leaving `4.3528932 mm`
  nominal material to the revised rim; `B00` is `+9°` and `B19` is `-9°`
  (`351°`) around that station;
- `1.2 mm` black base plus `0.2 mm` raised white quiet-zone/data-cell relief
  for one black-to-white filament swap;
- colored STEP assembly, one-manifold-mesh normal-orientation relief 3MF,
  pre-flipped two-material 3MF with co-planar white-in-black first-layer
  inlay for manual mid-layer change without AMS, layout JSON and top-view
  preview.

The model is a printable optical prototype, not a commissioned metrology
reference. The earlier `18.000 in` OD print decoded all 20 IDs with the mounted
IMX477; revised-rim print dimensions/contrast, magnet-hole fit and repeatable
attachment remain open.

The generator runs with Python 3.12 and CadQuery, OpenCV contrib, NumPy and
Pillow:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" `
  tools\cad\generate_fiducial_ring.py
```

`camera-inspection/fiducial-ring/README.md` records the exact OrcaSlicer
layer-change procedure and qualification checks.

### Integrated two-color plotter bed

The approved AprilTags and paper guides are integrated into the actual
Onshape bed rather than requiring a separate ring. The source snapshot,
generator and delivered files are under
[`camera-inspection/fiducial-ring/integrated-bed/`](../../../camera-inspection/fiducial-ring/integrated-bed/README.md).

- Source: Onshape `Part Studio 2`, document `34491f6ad8ba0915baf4e9a2`,
  workspace `7147691261162fb5f44d7cb1`, element
  `cb7aad28f0e6f3e275a3643e`, microversion
  `7dbc71817bcd7d9da8e6af56`, exported 2026-12-29.
- Original bed: one round solid `462.184405 mm` in diameter, `Z=-7.50` to
  `7.77 mm`, overall thickness `15.27 mm`, with one unbroken circular top.
- White inlay: 20 `tag36h11` IDs, a `381.0 mm` diameter paper circle and
  centered portrait/landscape `8.5 x 11 in` paper boxes; every guide stroke is
  `1.5 mm`, matching the tag quiet-zone lines.
- The white geometry occupies a `0.20 mm` deep top-face layer. The black body
  receives complementary cavities; black plus white closes to the original
  Onshape volume within `0.000003 mm³`. Finished thickness stays `15.27 mm`.
- No magnet knockout is added and the source magnet/underside geometry is
  unchanged.
- Output:
  [`plotter-bed-apriltag-two-color.3mf`](../../../camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf),
  pre-flipped as one grouped object with white material 1 and black material
  2. OrcaSlicer reports `manifold = yes`, 89,490 facets and 61 parts (60 white
  components plus one fused black bed shell). The white guides use
  `0.02 mm / 0.10 rad`; each circle boundary has 126 vertices. Smooth rim
  geometry uses `0.02 mm / 0.05 rad` and is Boolean-unioned with the structured
  black core (`0.05 mm / 0.80 rad`) into one connected mesh before output.
  Maximum rim angular gap is 1.4286° with 0.017968 mm chord sag. The complete
  owner-preset two-color headless slice finishes in 33.99 seconds.
  3. Exact-source comparison preserves 720 teeth at 0.5° pitch; the delivered
  tooth radial profile differs by 0.0085 mm RMS / 0.073 mm max. Full results are in
  [`plotter-bed-apriltag-two-color-comparison.json`](../../../camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-comparison.json).
- CAD interchange:
  [`plotter-bed-apriltag-guides-white-inlay.dxf`](../../../camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-guides-white-inlay.dxf)
  is a face-up, bed-centered, 1:1 millimetre AutoCAD R12 DXF containing only
  LINE and CIRCLE entities: 2,408 lines and four exact circles. It provides
  the white-inlay boundaries, separate centerline/reference layers and no
  hatches, points, text, polylines, bulges or magnet knockout. R12 has no unit
  header; import as millimetres explicitly.

### Mounted-camera qualification targets

`tools/cad/generate_camera_targets.py` writes temporary printable SVG targets
under `camera-inspection/camera-calibration/`:

- 10×7-square checkerboard at 20 mm pitch (9×6 inner corners);
- 200 mm ruler with 10 mm ticks;
- all 20 `tag36h11` patterns at 1.5 mm modules for decode-margin testing.

Print at 100% actual size and measure the physical output before calibration.
These paper targets qualify optics/software only and are not the installed
calibration baseline.

## Tecmojo 14130201 sliding shelf

This section documents reference CAD for the Tecmojo 1U adjustable-depth sliding
rack shelf sold as Amazon ASIN `B0BMW9V6MS`.

The product is a shelf for a four-post 19-inch rack, not a complete rack
enclosure.

## Files

- `tecmojo-14130201-350mm.step`: shelf configured at the minimum rack-post
  depth.
- `tecmojo-14130201-500mm.step`: shelf configured at the maximum rack-post
  depth.
- Matching `*-preview.png` files: rendered checks of each STEP configuration.
- `../../../tools/cad/generate_tecmojo_14130201.py`: parametric CadQuery source.

## Published dimensions

| Property | Value |
|---|---:|
| SKU | `14130201` |
| Rack interface | 19 inch, EIA/ECA-310-E |
| Rack height | 1U |
| Overall mounting width | 482.6 mm |
| Shelf body height | 44.45 mm listing image; 44 mm current manual |
| Fixed tray depth | 350 mm |
| Adjustable rack-post depth | 350-500 mm |
| Listed capacity | 110 lb / 50 kg |
| Material | Cold-rolled steel |

The STEP files use 44.45 mm for the shelf body because the dimensioned listing
image gives that more precise value. Optional anti-slip stops rise above the
1U body envelope.

## Accuracy boundary

Tecmojo publishes the overall interface dimensions but not production drawings
for the sheet-metal thickness, bend radii, slide profiles, vent pattern, cable
passage, stop geometry, fastener holes, or component tolerances. Those details
were scaled from the listing images and current manufacturer manual.

Use this model for:

- rack and electronics layout;
- mounting-envelope and cable-clearance planning;
- identifying useful mounting regions on the tray;
- early assembly visualization.

Do not use inferred details to manufacture replacement slides or sheet-metal
parts. Measure the received shelf before drilling a mating plate or relying on
individual vent and fastener locations.

Loose mounting screws, cage nuts, hook-and-loop cable ties, and the instruction
sheet are not included in the installed assembly STEP files.

## Sources

- Amazon listing: https://www.amazon.com/dp/B0BMW9V6MS
- Tecmojo product page:
  https://tecmojo.com/products/tecmojo-1u-adjustable-vented-sliding-server-rack-mount-shelf-110lbs-14-16inch-adjustable-mounting-depth-4-post-universal-tray-for-19inch-av-network-equipment-rack
- Current Tecmojo manual:
  https://cdn.shopify.com/s/files/1/0923/0001/7947/files/14130201_14130203.pdf?v=1756802220
- Tecmojo specification sheet:
  https://cdn.shopify.com/s/files/1/0923/0001/7947/files/141302_1U_Adjustable_Vented_Sliding_Server_Rack_Mount_Shelf.pdf?v=1749275624

## Regeneration

Install CadQuery, then run:

```powershell
python tools\cad\generate_tecmojo_14130201.py
```

Replace the image-derived constants near the top of the generator when
physical measurements become available.
