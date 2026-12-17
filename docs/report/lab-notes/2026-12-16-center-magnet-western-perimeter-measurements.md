# Lab Note: 2026-12-16 - Center-magnet western-perimeter tape measurements

## Objective

Determine whether the embedded center magnet is sufficiently far from the bed
perimeter center to explain millimetre-scale CMYK registration drift. The
operator tape-measured from the magnet to the fixed western perimeter at every
22.5 degree bed heading using
`samples/gcode/center-magnet-western-perimeter-check.gcode`.

## Configuration

- Hardware: installed rotating bed, physical 18-inch-class outer rim; reported
  radius about `23.2 cm` (`232 mm`).
- Controller: parked pen, A-only turns using theta ratio `12.03324`; 17 M0
  stationary pauses from 0 through 360 degrees.
- Instrument: hand tape measure, read to `0.05 cm` (`0.5 mm`) where stated.
  No fixture or independent metrology reference was used.
- G-code commit: `3627ffc5`.

## Measurements

| Bed heading deg | Western distance cm | mm |
|---:|---:|---:|
| 0.0 | 23.30 | 233.0 |
| 22.5 | 23.30 | 233.0 |
| 45.0 | 23.20 | 232.0 |
| 67.5 | 23.20 | 232.0 |
| 90.0 | 23.10 | 231.0 |
| 112.5 | 23.00 | 230.0 |
| 135.0 | 23.10 | 231.0 |
| 157.5 | 23.10 | 231.0 |
| 180.0 | 23.20 | 232.0 |
| 202.5 | 23.25 | 232.5 |
| 225.0 | 23.25 | 232.5 |
| 247.5 | 23.20 | 232.0 |
| 270.0 | 23.10 | 231.0 |
| 292.5 | 23.10 | 231.0 |
| 315.0 | 23.05 | 230.5 |
| 337.5 | 23.15 | 231.5 |
| 360.0 | 23.20 | 232.0 |

## Results

- Mean: `231.6 mm`.
- Range: `230.0-233.0 mm`, peak-to-peak `3.0 mm`.
- Repeatability control: 0 degrees read `233.0 mm`; 360 degrees read
  `232.0 mm`, a `1.0 mm` difference at the same physical heading.
- First-harmonic fit `d(theta)=c+A cos(theta)+B sin(theta)`:
  - amplitude / apparent center offset: `0.18 mm` after averaging the 0/360
    repeat, or `0.25 mm` using all 17 readings;
  - residual RMS after that fit: `0.80-0.82 mm`, essentially unchanged from
    the raw `0.84-0.86 mm` standard deviation.
- Including a second harmonic reduces residual RMS to `0.27-0.31 mm`. Its
  amplitude is about `1.08-1.09 mm`, far larger than the first-harmonic
  center-offset term.

## Interpretation

A magnet offset from the rim center relative to the rotation axis produces one
high and one low per revolution—the first harmonic. The measured first
harmonic is only about `0.2 mm`, so a `3-4 mm` off-center magnet is strongly
unsupported. The dominant variation repeats about twice per revolution and is
therefore more consistent with rim/stock out-of-roundness, rim/tape reference
changes, or measurement technique. The 0/360 difference shows at least
`1.0 mm` practical repeatability in this tape series.

This was a hand measurement of the outer rim, not a direct dial-indicator
measurement of the embedded magnet relative to the true rotation axis. It
does not prove the magnet is within `0.2 mm`; it does bound a simple
once-per-revolution eccentricity to below about a millimetre and rules out the
proposed several-millimetre center offset as the dominant signal.

## Decisions and next action

Do not change P100 from these rim readings. If center eccentricity needs a
precision verdict, measure the magnet directly against a fixed gantry witness
or take paired western and eastern perimeter readings at each heading: simple
center eccentricity adds to one side and subtracts from the opposite side,
whereas common-mode tape/rim error cancels.

Related records: `WSW-20261216-004`,
`docs/changes/windows-software/2026/2026-12-16-center-magnet-western-perimeter-check.md`.
