# Lab Note: 2026-12-16 - CMYK color-pen change at parked production angles

## Objective

Measure the actual paper-space effect of changing among the four physical
production pens while reproducing the per-file retract, G53 park, and next-file
G54 return—without retaping, moving, or re-registering the diagnostic sheet.

## Configuration

- Hardware: same mounted 15-inch sheet and registered G54 frame from the
  preceding black-pen diagnostics. Production 0.95 mm yellow, cyan, magenta,
  and black pens were installed in that order.
- Firmware/registration: no new `G65 P113`; the existing black-pen frame was
  retained deliberately so real pen-tip offsets would remain visible.
- Converter/sample: commit `8ca24494`,
  `samples/gcode/cmyk-fixed-angle-color-pen-park-check/`.
- Files and SHA-256:
  - `01-yellow-22p5.gcode` (yellow, Y 22.5 deg, r169 mm),
    `4666b1b8bff95395bba69eed66f4b106fe228cf5d24d786ab2df8eef040e8f42`;
  - `02-cyan-45.gcode` (cyan, C 45 deg, r156 mm),
    `3cae51c5bf05e598dccf859061c79b22775f04a6ed8436d19811abf9f135d5d6`;
  - `03-magenta-67p5.gcode` (magenta, M 67.5 deg, r143 mm),
    `bb89bc2ed8d5499a4c1720934531f59d59962f0e629812a30ec0eb1b784df278`;
  - `04-black-0.gcode` (black, K 0 deg, r130 mm),
    `006926821b63a588c11bdb747142fae6179661e09babee3051fdf78ec4231e78`.
- G-code: identity compensation, theta ratio `12.03324`, F1000 draw, F3000
  travel, P115 B12 M3 handshake and normal M5 proof. Every file ends with
  M65/M64 full-retract request, G53 X-10/Y-436 park, and M2.
- Markers: 32 new hollow equilateral triangles (`2.5 mm` circumradius) at
  station angles `11.25 + 45 k` deg on the existing four radii, interleaved
  between 32 original plus crosses (`0 + 45 k`) and 32 black-pen squares
  (`22.5 + 45 k`). Maximum new ink radius `171.970 mm`, inside the 177.8 mm
  14-inch circle.
- Instrument: Google Pixel 10 Pro overhead photo,
  [`photo.jpg`](assets/2026-12-16-cmyk-color-pen-park-check/photo.jpg),
  `1630 x 2165 px`, SHA-256
  `D2E45D6FA1BEAC3A3F2C4EEBF12D2B22EC68E91DBA3B44AC51C90E83A3A8F549`.

## Code, commands, and configuration used

```text
# Keep the existing sheet taped and the existing black-pen G54 registration.
# Swap only the physical pen while the toolhead is at its production G53 park.
01-yellow-22p5.gcode    # install yellow pen
02-cyan-45.gcode        # install cyan pen after 01 parks / M2
03-magenta-67p5.gcode   # install magenta pen after 02 parks / M2
04-black-0.gcode        # reinstall black pen after 03 parks / M2
```

## Procedure

1. Retain the previously mounted sheet and G54 frame. Do not rerun `G65 P113`.
2. Run the four files in order, changing only the physical pen at each park.
3. Photograph the entire sheet below.
4. Extract all 96 marker centres: 32 old plus crosses, 32 old squares, eight
   black triangles, and eight triangles in each of yellow, cyan, and magenta.
   Colored centres came from connected hue clusters plus local paper-plane
   subtraction; neutral centres used the same local darkness centroid method
   as the earlier tests.
5. Fit one planar homography from the 32 plus, 32 square, and eight black
   triangle reference points. Undo it and fit each eight-point triangle ring
   separately for centre, radius, and rotation.
6. Compare each colored triangle ring with the average of the two black-pen
   rings at the same angle and radius.

## Results

Every expected marker was recovered. The black-reference homography residual
was `1.12 px` RMS / `2.80 px` maximum; at about `3.96 px/mm` that is
`0.28 / 0.71 mm`, so individual tenths are photo estimates rather than
traceable dimensional certification.

Colored triangle ring minus same-angle/radius black-pen reference:

| Pass / pen | Paper delta X,Y mm | Magnitude mm | Radius delta mm | Rotation delta deg |
|---|---:|---:|---:|---:|
| Y / yellow 22.5 deg | +0.241, +0.063 | 0.249 | +0.125 | -0.015 |
| C / cyan 45 deg | +0.174, +0.124 | 0.214 | +0.054 | +0.013 |
| M / magenta 67.5 deg | +0.135, -0.028 | 0.138 | +0.026 | +0.014 |
| K / black reinserted 0 deg | +0.117, +0.175 | 0.210 | +0.027 | +0.016 |

The black triangle ring is itself a same-pen reinsertion/symbol control. Its
`0.210 mm` shift relative to the earlier plus/square average is therefore the
scale of shape/reference and reinsertion uncertainty, not evidence of a
millimetre offset. Every colored pass lies within `0.25 mm` of that same
reference average.

After rotating each measured paper shift into its parked machine frame, the
equivalent A0 machine-frame displacements are:

| Pen | Equivalent machine-frame D X,Y mm |
|---|---:|
| Yellow | +0.199, +0.150 |
| Cyan | +0.036, +0.211 |
| Magenta | +0.077, +0.114 |
| Black | +0.117, +0.175 |

Relative to yellow in that machine frame, cyan is `(-0.163,+0.061) mm`
(`0.174 mm`), magenta `(-0.121,-0.036) mm` (`0.127 mm`), and black
`(-0.082,+0.025) mm` (`0.086 mm`). These are all sub-millimetre. In measured
paper coordinates the C-minus-Y ring-centre difference is `0.101 mm`.

## Difficulties and corrective actions

- One lowest outer plus marker was very faint in paper shadow at the global
  neutral threshold; predicted-position local background subtraction
  recovered it without moving any other centroid.
- Colored markers were segmented as the 24 compact saturated components above
  the artwork band and refined with the same local paper-plane subtraction
  used for neutral markers.

## Interpretation

> **Follow-up correction:** The original full-size `fam5` photograph later
> showed a real few-millimetre cyan displacement despite this short identity-ring
> result. The sub-millimetre conclusion below applies only to the short
> diagnostic, not to the printed portrait. See
> `2026-12-16-fam5-original-photo-audit.md`.

Changing the real yellow, cyan, magenta, and black pens in production order,
with the production per-file full retract, G53 park, and G54 return, changes
registered ring positions by no more than about `0.25 mm` in this photograph.
The relative cyan-versus-yellow paper shift is only `0.10 mm`. The actual pen
changes are therefore also cleared as a 3–4 mm static registration cause.

Across all completed physical diagnostics, the measured static terms are:

- fixed-angle mapping: sub-millimetre;
- inter-file retract/park/G54 return: at most about `0.16 mm`;
- actual colored pen and reinsertion changes: at most about `0.25 mm`;
- nominal row-locked compensation projection difference: about `0.42 mm`
  maximum for cyan minus yellow.

None produced a millimetre error in these short identity-compensated tests.
The remaining explanations are time-dependent drift
during a multi-hour artwork job (not present in these short eight-marker jobs)
or an artwork/appearance difference from the intentionally different per-ink
Wave coverage and screen angles rather than rigid registration.

## Decisions and next action

Do not apply per-pen offsets from this photograph: the measured relative
values are below the image/reference uncertainty and would overfit camera and
symbol-centroid effects. Do not change P100, the fixed-angle transform, or the
park path.

The next direct evidence should use the **actual fam5 registration crosses**,
which are printed after each long artwork pass, or a small black-only
long-duration/drift witness that repeats a known cross at the start and end of
a multi-hour-equivalent motion span. If the real fam5 crosses agree while the
rim artwork looks separated, treat the remaining 3–4 mm appearance as channel
coverage/content rather than registration.

Related records: `WSW-20261216-003`,
`docs/changes/windows-software/2026/2026-12-16-cmyk-color-pen-park-check.md`,
`docs/report/lab-notes/2026-12-16-cmyk-inter-file-park-geometry-check.md`.
