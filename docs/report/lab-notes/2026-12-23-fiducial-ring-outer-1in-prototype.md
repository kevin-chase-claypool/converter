# Lab Note: 2026-12-23 - Generate outer-1-inch fiducial-ring prototype

## Objective

Create a STEP source model and OrcaSlicer-loadable 3MF for a printable
18-inch-bed fiducial ring, following the owner's direction to use the outer
1-inch radial band and one black-to-white filament swap.

## Configuration and exact generation command

- Python: `C:\Users\jacks\AppData\Local\Programs\Python\Python312\python.exe`
- CadQuery: `2.6.1` / OCP `7.8.1.1`
- OpenCV contrib headless: `4.13.0.92`; runtime version reports `4.13.0`
- NumPy: `2.4.6`
- Pillow available in the same Python 3.12 environment
- Generator: `tools/cad/generate_fiducial_ring.py`

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" `
  tools\cad\generate_fiducial_ring.py
```

The script writes into `camera-inspection/fiducial-ring/`.

## Chosen geometry

| Property | Value |
|---|---:|
| Outer diameter / radius | `457.2 / 228.6 mm` |
| Inner diameter / radius | `406.4 / 203.2 mm` |
| Radial width | `25.4 mm` = `1 in` |
| Black base Z | `0-1.20 mm` |
| White-relief Z | `1.20-1.40 mm` |
| Recommended layer height | `0.20 mm` |
| Filament swap Z | `1.20 mm` after six lower layers |
| Tag family | OpenCV `DICT_APRILTAG_36h11` |
| IDs | `B00`-`B19`, numeric `0-19` |
| Coded square | `8 x 8` modules = `12.0 mm`; module `1.5 mm` |
| Quiet zone | one module per side = `1.5 mm` |
| Full tag footprint | `10 x 10` modules = `15.0 mm` square |
| Center radius | `215.9 mm` |
| Angular spacing | `18 deg` |
| Modeled minimum/maximum white radius | about `208.399 / 223.527 mm` |
| Modeled inner/outer edge clearance | about `5.199 / 5.073 mm` |

A `0.001 mm` white-geometry overlap is used only to make OpenCascade Boolean
unions valid.

`B00` is at east / `+X`; its local top points radially outward. Increasing IDs
step counter-clockwise in the ring plane. The generated STEP carries black
`black_background` and white `white_fiducial_relief` assembly colors. The
3MF is one union print mesh because the intended process is one global
filament swap by Z, not two simultaneously printed materials.

## Generated artifacts

| File | Bytes | SHA-256 |
|---|---:|---|
| `fiducial-ring-18in-outer-1in.step` | `3,241,604` | `7bb4ad596e9a66316d3e37aa66819dcd3ccf7b03a0557203a171398242811d04` |
| `fiducial-ring-18in-outer-1in.3mf` | `155,116` | `63c4066f3b40dc22f86b35dc3066afe12e6adce07ebf626bbabe1c25255246cc` |
| `fiducial-ring-18in-outer-1in-first-layer-swap.3mf` | `155,423` | `c9c04a28bfc8fe1a3210faea80fcd724c857ec73688d679d2e44237b18f9d507` |
| `fiducial-ring-preview.png` | `39,099` | `8620e8b238acb399c84d4c219ea82668bf4f592d06a45c6b45c07a3034947978` |
| `fiducial-ring-layout.json` | `13,596` | machine-readable layout and hashes of the other artifacts |

The layout JSON stores all 20 `10 x 10` white/black module rows and the
generated artifact hashes.

## Verification

### Encoded-pattern self-check

The generator obtained all patterns from OpenCV's real 36h11 dictionary.
OpenCV detected all 20 IDs `0-19` from the full generated top-view preview at
roughly five pixels per module. This proves the chosen matrices and placement
handedness are decodable in a noiseless top view. It does not prove physical
decode at the camera's actual pixel scale, through blur, perspective, lighting
or one-layer recess shadows.

### Geometry and artifact checks

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" `
  -m unittest tools.tests.test_fiducial_ring -v
```

Result: **3/3 passed**. The tests check 20 unique masks, annulus/conservative
white bounds, valid solids, base/relief volumes within tolerance, preview
decode, STEP product/unit/color markers, 3MF ZIP/XML/material/mesh integrity
and layout artifact hashes.

Trimesh loads the 3MF as one watertight component with consistent winding.
CadQuery reports the colored white relief solids valid.

### OrcaSlicer load check

Installed executable:

```text
C:\Program Files\OrcaSlicer\orca-slicer.exe
```

An isolated temporary-data-directory CLI check loaded the generated file:

```powershell
& 'C:\Program Files\OrcaSlicer\orca-slicer.exe' `
  --datadir <temporary-empty-directory> `
  --info camera-inspection\fiducial-ring\fiducial-ring-18in-outer-1in.3mf
```

Reported values:

```text
size_x = 457.199280
size_y = 457.199646
size_z = 1.400000
number_of_facets = 13320
manifold = yes
number_of_parts = 1
volume = 41831.503906
```

OrcaSlicer's info view centers Z around zero for reporting; the 3MF source
mesh remains `Z=0-1.40 mm`.

### Manual first-layer-swap variant

At the owner's direction, a second single-manifold 3MF was generated with the
same union mesh rotated 180 degrees about X and translated to start at Z=0.
This produces the print-ready face-down orientation for a single-extruder,
no-AMS manual swap:

```text
Z 0.00-0.20 mm   white fiducial islands only (layer 1)
Z 0.20-1.40 mm   black annular body (layers 2-7)
```

The user starts with white in the only filament slot, prints layer 1 at a
0.20 mm layer height, manually swaps to black before layer 2, and prints the
remaining six layers. The completed ring is then turned over so the printed
fiducial face points outward. This requires no AMS, MMU or second extruder.

OrcaSlicer `--info` on
`fiducial-ring-18in-outer-1in-first-layer-swap.3mf` returned exit 0, the same
`457.199280 x 457.199646 x 1.400000 mm` envelope,
`number_of_facets = 13320`, `manifold = yes`, `number_of_parts = 1` and
volume `41831.445312 mm^3`. The tiny volume difference from the normal
orientation is floating-point/tessellation reporting.

This process leaves the white geometry 0.20 mm proud of black cells when
viewed pattern-side-up; it is a first-layer relief print, not a flush
two-material inlay. Its first layer is disconnected and therefore requires
careful first-layer adhesion. The normal
`fiducial-ring-18in-outer-1in.3mf` fallback remains the more forgiving
orientation.

## Print interpretation

With all layers at `0.20 mm`, the first six layers are the black annulus.
Add one manual filament change before layer 7 at `Z=1.20 mm`, replace black
with white and print the final layer. Only the raised quiet-zone frames and
white tag cells exist above `1.20 mm`; black tag cells remain on the lower
black surface. The result is standard black-on-white tags on a black ring.

No brim, supports, fastening features or material recipe are embedded.

## Outcome

The requested colored STEP and Orca-loadable 3MF prototype were generated and
structurally verified. This supersedes the earlier same-day manufacturing hold
for prototype release only.

## Remaining physical qualification

1. Print a first article in the intended black/white material pair and inspect
   layer-swap contrast and bonding.
2. Measure actual OD, ID, thickness, tag module pitch and flatness.
3. Decode `B00`-`B19` using the real mounted OV5647 at final working distance,
   focus, exposure, resolution and lighting.
4. Define and test repeatable fastening to the rotating bed without masking
   tags or moving the optical baseline.
5. Commission measured tag poses relative to the optical center and zero.

No physical print or camera decode was performed in this session.
