# Lab Note: 2026-12-23 - Add east index-magnet clearance to fiducial ring

> **Historical angular-layout snapshot:** The magnet hole and measured radius
> in this note remain correct, but the 21-station/17.142857° tag layout was
> superseded. Current artifacts keep all 20 tags at 18° pitch with a 9° tilt;
> see
> [`2026-12-23-fiducial-ring-nine-degree-tilt.md`](2026-12-23-fiducial-ring-nine-degree-tilt.md).

## Objective

Use the existing embedded outer perimeter index magnet as a repeatable
placement datum for the glued-on fiducial ring, add the requested clearance
hole and re-index the fiducials around that east station.

## Authoritative radius evidence

`firmware/grblhal/macros/P112.macro` defines:

```text
#<measured_center_to_index_radius> = 223.675804
```

`firmware/grblhal/macros/README.md` states that P112 moves the TMAG to G53
X `-10.5 mm`, about 2.2 mm inboard of that measured radius, to remain inside
the X home pull-off limit. The approximately 221.638 mm physical scan line
from the center to G53 X `-10.5` is therefore not the magnet center radius.
The model uses **223.675804 mm**.

## Magnet clearance feature

- Magnet nominal diameter supplied by owner: 6.000 mm.
- Requested freedom: 0.005 in.
- Conversion: `0.005 * 25.4 = 0.127 mm`.
- Diametral through-hole: `6.000 + 0.127 = 6.127 mm`.
- Hole radius: `3.0635 mm`.
- Hole center: east/+X `(223.675804, 0) mm`.
- Full through-hole, not a blind pocket; ring thickness is irrelevant and the
  ring does not contain or encapsulate a magnet.
- Hole inner radial extent: `220.612304 mm`.
- Hole outer radial extent: `226.739304 mm`.
- Material remaining to outer rim: `228.600000 - 226.739304 = 1.860696 mm`.

The ring locates over the owner-confirmed embedded perimeter index magnet for
gluing. This does not make the camera assume the magnet is visible or replace
optical center/zero registration.

## Angular re-index

The 20 tags plus the east magnet occupy 21 equal stations:

```text
pitch = 360 / 21 = 17.142857142857... deg
magnet = 0 deg east
B00 = +1 pitch = +17.142857 deg
B01 = +2 pitch = +34.285714 deg
...
B19 = +20 pitch = +342.857143 deg = -17.142857 deg
```

The magnet is centered between B19 and B00. All tags keep 215.9 mm center
radius, 12 mm coded size, 1.5 mm module and one-module quiet zone. B00 remains
the unique tag brought to the calibrated east optical station when optical
Theta zero is established; mechanical ring installation starts with B00 one
pitch counter-clockwise from the embedded magnet.

## Regenerated artifacts

| File | Bytes | SHA-256 |
|---|---:|---|
| `fiducial-ring-18in-outer-1in.step` | `3,264,857` | `06b27cb8cc77b70bba045eda238557ce99b2b3af6bc4a58080dda83a35466f91` |
| `fiducial-ring-18in-outer-1in.3mf` | `216,736` | `db1869e6abd9912094ef1da0dfb2f951e92478e18333f1f4ec4a8f60949488ef` |
| `fiducial-ring-18in-outer-1in-first-layer-inlay.3mf` | `249,815` | `0c7e6536cc0130c242805fbc7fe178d7bf4796b6e7da7fb6e0ae50cc189d2659` |
| `fiducial-ring-preview.png` | `42,847` | `ae8e2b569da5c5a8f8bd333d72d5e996f60bb14cdbc197b8741f672f34c2d78b` |
| `fiducial-ring-layout.json` | `15,371` | machine-readable layout and hashes of the other artifacts |

## Verification

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" `
  -m unittest tools.tests.test_fiducial_ring -v
```

Result: **3/3 passed**.

- OpenCV detected all IDs `0-19` from the regenerated top-view preview.
- The base annulus volume includes subtraction of the 6.127 mm cylindrical
  through-hole over the 1.20 mm base thickness.
- The flush inlay white volume plus black body volume equals the ring volume
  minus the magnet hole.
- Layout checks confirm 17.142857° pitch, B00 at +17.142857°, B19 at
  -17.142857°, hole position and positive rim material.

### OrcaSlicer load checks

Normal top-relief 3MF:

```text
size_x = 457.199280
size_y = 457.199646
size_z = 1.400000
number_of_facets = 18352
manifold = yes
number_of_parts = 1
volume = 41794.484375
```

Flush first-layer inlay 3MF:

```text
size_x = 457.199280
size_y = 457.199646
size_z = 1.400000
number_of_facets = 21504
manifold = yes
number_of_parts = 59
volume = 48179.710938
```

Both CLI `--info` commands returned exit 0.

## Outcome

The east embedded bed magnet is now the ring placement datum. The requested
6.127 mm through-hole and 21-station angular layout are implemented in the
STEP, both 3MFs, preview and layout JSON.

## Risks and follow-up

- The hole leaves only about 1.861 mm nominal material to the outer rim.
  First-article fit and strength are important; print shrink or layer
  weakness could crack the outer wall.
- The nominal 6 mm magnet diameter and its visible clearance requirement are
  owner-reported. Confirm actual fit before production use.
- This is only a placement feature. Glue and a separate clamping method still
  need qualification.
- Actual printed dimensions, camera decode, flush/relief contrast and
  commissioned tag poses remain open.
