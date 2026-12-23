# Lab Note: 2026-12-23 - Restore 20-fiducial 18-degree layout with 9-degree tilt

## Objective

Correct the angular interpretation while preserving the east embedded-index
magnet clearance: keep all 20 fiducials at 18° pitch, rotate the whole set by
9°, and center the east magnet between B19 and B00.

## Layout

| Item | Angle from east/+X |
|---|---:|
| East embedded index magnet hole | `0°` |
| `B00` | `+9°` |
| `B01` | `+27°` |
| `B02` | `+45°` |
| ... | ... |
| `B18` | `+333°` |
| `B19` | `+351°` = `-9°` |

Tag-to-tag pitch remains:

```text
360 / 20 = 18 deg
```

The 20 tags still use 215.9 mm radius, 12 mm coded squares, 1.5 mm modules and
a one-module quiet zone. The magnet through-hole remains 6.127 mm diameter
(`6.000 mm + 0.005 in`) centered at `(223.675804, 0) mm`.

There is no tag exactly at east by design. B19 and B00 flank the east magnet
at equal ±9° angles.

## Regenerated artifacts

| File | Bytes | SHA-256 |
|---|---:|---|
| `fiducial-ring-18in-outer-1in.step` | `3,265,082` | `4a94ef910280ddd5e186c90adfbb1ab3d9424828791bbb94d222883b93ada367` |
| `fiducial-ring-18in-outer-1in.3mf` | `210,737` | `40ab6bd7cc1108b881dace6c07fdf7fae0669f59d72bec5265eef4e97bcc415b` |
| `fiducial-ring-18in-outer-1in-first-layer-inlay.3mf` | `242,002` | `21e79433932dec68cedb7d66841eb637f5d23cb2c6f5c1f3d90b89d8d764e6ef` |
| `fiducial-ring-preview.png` | `41,332` | `5df0828d476d3ad9246f78f9ca276fefc929bc27fb961b0573aa738a772b6f58` |
| `fiducial-ring-layout.json` | `15,092` | machine-readable layout and hashes of the other artifacts |

## Verification

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python312\python.exe" `
  -m unittest tools.tests.test_fiducial_ring -v
```

Result: **3/3 passed**.

- OpenCV detected all IDs `0-19` from the regenerated top-view preview.
- Layout assertions confirmed `angle_pitch_deg = 18`, B00 `+9°`, B19
  `351°`, magnet `0°`, and `B19`/`B00` symmetry around the magnet.
- Geometry stays within the same annulus and hole clearances; only tag angles
  changed.

OrcaSlicer `--info` on the regenerated flush-inlay file returned exit 0:

```text
size_x = 457.199280
size_y = 457.199646
size_z = 1.400000
number_of_facets = 21504
manifold = yes
number_of_parts = 59
volume = 48179.460938
```

## Outcome

All 20 fiducials are restored at 18° pitch. The whole pattern is tilted 9°,
with the east magnet centered between B19 and B00. `HW-20261223-005` is
superseded and its 21-station interpretation is removed.

## Risks and follow-up

- Optical registration no longer has a fiducial at mechanical east; use the
  commissioned ±9° neighboring tags and the established optical-zero method.
- The 1.861 mm nominal outer-rim material beside the magnet hole still requires
  first-article fit and strength testing.
- Physical print decode, color contrast and fastening remain open.
