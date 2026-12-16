# Lab Note: 2026-12-16 - CMYK fixed-angle same-pen continuous-job geometry check

> **Scope correction:** This was one continuous job. It returned to the origin
> and unwound A0 between rings but did **not** execute the production
> per-file full retract and `G53 X-10 Y-436 (park home)`. The operator
> identified that omission. The measurements below remain valid for the
> continuous job, but they do not reproduce `fam5`'s multi-file lifecycle and
> therefore do not clear the park-and-return path.

## Objective

Measure the raw production fixed-angle mapping with one pen, without a full
portrait pass or per-pen tip differences, and determine whether bed/gantry
mechanics can explain the reported `3-4 mm` cyan-versus-yellow rim gap in
`fam5`.

## Configuration

- Hardware: XY gantry plus rotating A bed; operator-installed 0.95 mm black
  nib pen and 15-inch sheet.
- Firmware/registration: one operator-run `G65 P113` with the same black pen
  installed. The workstation copy of `P100.macro` carries axis-centre
  corrections X `2.10`, Y `1.01`; the controller setting was not read back
  during photo analysis.
- Converter/sample:
  `samples/gcode/cmyk-fixed-angle-same-pen-check.gcode`, commit `a7c3773c`,
  SHA-256 `D50255B496EDB235374377333B1C3466CD669A670417FD0537450BD986A9625C`.
- G-code configuration: G54 common A0 between rings, theta ratio `12.03324`
  motor degrees per bed degree, identity bed compensation, 0.95 mm pen,
  `F1000` draw, `F3000` travel, M3/M5 plus P115 handshakes.
- Test geometry: four eight-station rings of 5 mm crosses:
  Y `22.5 deg / r169 mm`, C `45 deg / r156 mm`, M `67.5 deg / r143 mm`,
  K `0 deg / r130 mm`. Maximum centreline radius `171.5 mm`; maximum ink
  radius `171.975 mm`, inside the `177.8 mm` radius of the 14-inch circle.
- Instrument: Google Pixel 10 Pro photograph,
  [`photo.jpg`](assets/2026-12-16-cmyk-fixed-angle-same-pen-check/photo.jpg),
  `1614 x 2144 px`, SHA-256
  `323C0C93FDAECF37ABE57C3A78AA3505696EEF477E2AFB015B8FD2D09B6361DB`.

## Code, commands, and configuration used

```text
G65 P113
# Load samples/gcode/cmyk-fixed-angle-same-pen-check.gcode unchanged.
# Cycle Start once; no re-registration or sheet movement between rings.
```

## Procedure

1. Install the 0.95 mm black pen and mount the 15-inch sheet.
2. Run `G65 P113` once with that pen installed.
3. Run the single diagnostic file unchanged. It returns to registered A0
   between rings and never moves A while drawing.
4. Photograph the whole sheet from above. All 32 cross centres were extracted
   from the photograph as local darkness-weighted centroids after thresholding
   neutral ink components.
5. Fit one planar homography from the 32 commanded ideal paper coordinates to
   the 32 observed pixel centres, undo it, and fit each eight-point ring for
   centre, radius, rotation, and residual.

## Results

All 32 expected crosses were found. The raw fixed-angle geometry is
sub-millimetre:

| Ring | Commanded r mm | Fitted r mm | Radius error mm | Rotation deg | Centre relative common fit X,Y mm |
|---|---:|---:|---:|---:|---:|
| Y 22.5 deg | 169 | 169.033 | +0.033 | -0.004 | -0.045, -0.055 |
| C 45 deg | 156 | 156.001 | +0.001 | +0.035 | +0.074, -0.016 |
| M 67.5 deg | 143 | 142.967 | -0.033 | +0.011 | +0.238, -0.051 |
| K 0 deg return | 130 | 129.991 | -0.009 | -0.057 | -0.319, +0.178 |

Pairwise ring-centre separations after rectification:

| Pair | Centre difference mm |
|---|---:|
| Y - C | 0.125 |
| Y - M | 0.283 |
| Y - K | 0.359 |
| C - M | 0.168 |
| C - K | 0.438 |
| M - K | 0.602 |

Per-ring full centre/radius/rotation residual RMS and maximum:

| Ring | RMS mm | Maximum mm |
|---|---:|---:|
| Y | 0.106 | 0.168 |
| C | 0.120 | 0.173 |
| M | 0.149 | 0.238 |
| K | 0.197 | 0.392 |

The largest pairwise rotation difference is `0.093 deg` between C and K
(`0.24 mm` tangential displacement at r150 mm). The global homography fit
residual is `1.03 px` RMS / `2.33 px` maximum; at the approximately
`3.89 px/mm` pattern scale this is `0.26 / 0.60 mm`. These figures are a
single-photo estimate, not an independently traceable dimensional
calibration, but they are an order of magnitude below `3-4 mm`.

## Difficulties and corrective actions

- The earlier `fam5` NE/SE close-ups contained no fiducials and showed
  intentionally different per-ink Wave coverage. They could not distinguish
  rigid registration from channel artwork differences. The new fiducial-only
  same-pen file removes both ambiguities.
- The photograph has mild perspective and lens/pixel-centroid effects. A
  common planar homography plus per-ring circle fits removed the dominant
  perspective term; no hardware correction was applied.

## Interpretation

Within one continuous job, the raw fixed-angle mapping is sub-millimetre. Y
and C agree in centre within about `0.13 mm`, radius within about `0.03 mm`,
and rotation within about `0.04 deg`. Even the largest pairwise ring-centre
difference (M versus K) is about `0.60 mm`.

This does **not** establish the production multi-file result. The production
CMYK set executes a full retract and machine-home G53 park at the end of every
file, then re-enters G54 from park in the next file. Those park/return motions
were absent here and can move or stress X/Y/A differently.

The diagnostic also used identity compensation and one pen. It must be
superseded by the four-file check that preserves the exact per-file park
before eliminating pen offsets, row-lock projection, or channel coverage.

## Decisions and next action

Do not change P100 or converter geometry from this continuous-job evidence.
The next test is the four-file inter-file-park diagnostic on the same mounted
sheet. Its new 4 mm hollow squares are interleaved at 22.5, 67.5, ..., 337.5
degrees, leaving the existing plus crosses untouched and avoiding retaping.

Related records: `WSW-20261216-001`,
`docs/changes/windows-software/2026/2026-12-16-cmyk-fixed-angle-same-pen-check.md`,
`docs/project/ENGINEERING_LOG.md`.
