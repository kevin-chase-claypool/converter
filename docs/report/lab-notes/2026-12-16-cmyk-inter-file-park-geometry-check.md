# Lab Note: 2026-12-16 - CMYK fixed-angle inter-file park geometry check

## Objective

Reproduce the real multi-file CMYK lifecycle—including full retract and
machine-home G53 park after every angle—on the same mounted sheet, and test
whether that lifecycle explains the reported `3-4 mm` rim drift.

## Configuration

- Hardware: same XY/A machine, already-mounted 15-inch sheet, and same
  0.95 mm black pen from the continuous-job control. No retaping or
  re-registration between the two tests.
- Firmware/registration: existing registered G54 frame from the preceding
  same-pen test. Workstation `P100.macro` carries axis-centre corrections
  X `2.10`, Y `1.01`.
- Converter/sample: commit `6b7efd68`,
  `samples/gcode/cmyk-fixed-angle-same-pen-park-check/`.
- Run order and hashes:
  - `01-yellow-22p5.gcode`, Y 22.5 deg/r169 mm,
    SHA-256 `399008da1f5d6eaef1a29bed113e33cd88acba0cc3ae26967edba364733dbb05`;
  - `02-cyan-45.gcode`, C 45 deg/r156 mm,
    SHA-256 `bab49932436a20e5de0a52c2e03f845e0099bb173d4cb29dd3b9fbcd3336054d`;
  - `03-magenta-67p5.gcode`, M 67.5 deg/r143 mm,
    SHA-256 `f0d364052c2f034295751dbac770769d2e85c5da8bd552669797f5b54c24be1d`;
  - `04-black-0.gcode`, K 0 deg/r130 mm,
    SHA-256 `80c8ce2bd4b222fd15ff0f1e589cd9357577a0f3cc1f97146a93c458c1713935`.
- G-code identity compensation, theta ratio `12.03324`, `F1000` draw,
  `F3000` travel, G65 P115 M3/M5 handshakes. Every file ends with the exact
  production `M65 P0` / `G65 P115 Q0 A3 W1` / `M64 P0` /
  `G53 G1 X-10 Y-436 F3000 (park home)` / `M2` sequence.
- Markers: new 4 mm hollow squares at station angles
  `22.5, 67.5, ..., 337.5` deg, interleaved between the original plus crosses
  at `0, 45, ..., 315` deg on the same radii. Maximum new ink radius
  `172.092 mm`, inside the 14-inch radius `177.8 mm`.
- Instrument: Google Pixel 10 Pro overhead photo,
  [`photo.jpg`](assets/2026-12-16-cmyk-inter-file-park-check/photo.jpg),
  `1761 x 2338 px`, SHA-256
  `19486835C73106118733445E11795BA608EEF9E71B78F1072AA7275BA3B2893D`.

## Code, commands, and configuration used

```text
# Same mounted sheet and black pen as 2026-12-16 continuous control.
# Do not retape or re-register.
# Load and Cycle Start in order, waiting for IDLE after each M2:
samples/gcode/cmyk-fixed-angle-same-pen-park-check/01-yellow-22p5.gcode
samples/gcode/cmyk-fixed-angle-same-pen-park-check/02-cyan-45.gcode
samples/gcode/cmyk-fixed-angle-same-pen-park-check/03-magenta-67p5.gcode
samples/gcode/cmyk-fixed-angle-same-pen-park-check/04-black-0.gcode
```

## Procedure

1. Leave the sheet taped in place and keep the registered black pen installed.
2. Run files `01` through `04` in numeric order. Each file executes normal
   full retract, G53 park, and M2; the next file re-enters through G54.
3. Photograph the complete sheet overhead.
4. Resolve all 32 old plus centres and all 32 new hollow-square centres from
   neutral dark components. Refine centres using background-plane-subtracted
   darkness.
5. Fit one planar homography across all 64 ideal-to-observed points, undo it,
   and fit each eight-point ring for centre, radius, rotation, and residual.
6. Compare each new separately parked ring with the old continuous-job ring at
   the same angle/radius, then compare the four new rings with one another.

## Results

All 64 markers—32 old plus crosses and 32 new squares—were resolved. The
global homography residual was `1.20 px` RMS / `2.93 px` maximum; at roughly
`4.34 px/mm` that is `0.28 / 0.68 mm`, so individual tenths are photo
estimates, while the absence of a millimetre-scale shift is unambiguous.

New separately parked rings minus old continuous rings:

| Pass | Centre delta X,Y mm | Centre shift mm | Radius delta mm | Rotation delta deg | Tangential at ring mm |
|---|---:|---:|---:|---:|---:|
| Y 22.5 deg | +0.082, -0.008 | 0.082 | +0.028 | +0.012 | 0.035 |
| C 45 deg | +0.128, +0.002 | 0.128 | +0.036 | +0.006 | 0.016 |
| M 67.5 deg | +0.101, -0.063 | 0.119 | +0.032 | +0.015 | 0.039 |
| K 0 deg return | +0.164, -0.003 | 0.164 | +0.004 | +0.041 | 0.093 |

Absolute fitted radii:

| Set | Y mm | C mm | M mm | K mm |
|---|---:|---:|---:|---:|
| Commanded | 169 | 156 | 143 | 130 |
| Old continuous plus | 168.974 | 155.985 | 142.980 | 130.013 |
| New parked squares | 169.002 | 156.021 | 143.012 | 130.017 |

New separately parked ring centres relative to new Y were C `0.172 mm`,
M `0.327 mm`, and K `0.245 mm`. The old continuous set had the analogous
offsets C `0.127 mm`, M `0.291 mm`, and K `0.315 mm`. The largest pairwise
new-ring centre separation was M versus K at about `0.57 mm`, matching the
position-dependent geometry already present in the continuous set; it did not
accumulate with the four park cycles.

## Difficulties and corrective actions

- In the re-photograph, the lowest outer plus marker merged with the paper
  shadow at the global neutral-dark threshold. Local background-plane
  subtraction recovered its centre cleanly without changing the other 63
  component centres.
- The first continuous-only test did not reproduce M65/M64 retract or G53
  park between passes. This rerun corrected that lifecycle omission on the
  same sheet.

## Interpretation

The per-file retract/park/G54-return lifecycle adds less than about
`0.16 mm` to ring-centre placement and less than `0.10 mm` tangential effect
in this photo estimate. There is no cumulative `3-4 mm` drift and no
millimetre-scale difference between continuous and separately parked rings.
The park path is not the explanation for the colored `fam5` failure.

All fixed-angle mechanical checks now pass at sub-millimetre scale both
without and with the production park lifecycle. The remaining physical term
that changes between the real color files is the **colored pen tip**: the pen
is physically changed between parked files, and the `fam5` manifest records
zeros for every per-pen offset. Row-lock compensation also varies by about
`0.42 mm` maximum relative for cyan versus yellow, and intentional channel
coverage differs, but neither can reach `3-4 mm`.

## Decisions and next action

Do not modify P100, the fixed-angle transform, or the end park based on these
tests. Measure the four actual colored pen tips with the small A0
`cmyk-pen-alignment.gcode` coupon, using yellow as the reference and without
re-registering between pens. Import the resulting yellow-reference offsets,
confirm they appear in regenerated G-code, and only then print the portrait
again.

Related records: `WSW-20261216-002`,
`docs/changes/windows-software/2026/2026-12-16-cmyk-inter-file-park-geometry-check.md`,
`docs/report/lab-notes/2026-12-16-cmyk-fixed-angle-same-pen-check.md`.
