---
id: WSW-20261216-004
date: 2026-12-16
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: implemented
components:
  - tools/make_center_magnet_western_perimeter_check.py
  - samples/gcode/center-magnet-western-perimeter-check.gcode
  - software/tests/test_center_magnet_western_perimeter_check.py
tags:
  - center-magnet
  - eccentricity
  - tape-measure
  - a-axis
  - diagnostic
  - western-perimeter
related:
  - docs/report/lab-notes/2026-10-23-m-12-dense-rotation-center-analysis.md
---

# Add fixed-western-perimeter center-magnet tape check

## Summary

Added one stationary tape-measure G-code that leaves the pen clear at the
normal G53 `X-10 Y-436` home park and rotates only A. It pauses at 0 degrees
for a baseline and after every 22.5 degree bed turn through 360 degrees so
the operator can record the embedded center magnet's distance to the fixed
western perimeter.

## Reason

The operator proposed checking whether the embedded center magnet is actually
on the true bed rotation axis. If it is on-axis, the distance from that magnet
to the fixed western perimeter remains constant through a bed revolution. An
off-axis magnet moves around the true axis and produces a once-per-revolution
sinusoidal distance change.

## Implementation

- `tools/make_center_magnet_western_perimeter_check.py` emits
  `samples/gcode/center-magnet-western-perimeter-check.gcode`.
- The preamble clears and fully retracts the toolhead, moves to the normal
  production G53 home park, and never commands X/Y again.
- Seventeen `M0` pauses cover 0, 22.5, ..., 360 degrees. Each is preceded by
  an A-only absolute move in motor degrees using the `12.03324` bed ratio,
  one-second dwell, and an instruction identifying the angle to measure.
- The final 360 degree move commands A `4331.9664` motor degrees for one exact
  bed revolution. The final `M0` collects the return-control reading; one more
  Cycle Start executes M2.
- Realtime Feed Hold (`!`) is a single-byte controller command rather than a
  normal program line. The installed build's verified `M0` program pause is
  used instead: axes remain powered and stationary until the operator presses
  Cycle Start.

## Verification

- Generator reports 17 pauses and A span `4331.9664` motor degrees.
- New `unittest` module passes `3/3`: exact angle/motor map, only-A motion
  after G53 park, and no M3/drawing commands.
- `check_gcode_motion.py --strict` passes.
- Physical tape measurements are pending.

## Struggles and rejected approaches

- A literal `!` line would not act as Feed Hold inside a streamed G-code
  program; M0 is the controller-supported stationary program pause.
- Moving the pen to the western edge was rejected because the request was to
  keep it parked; the measurement is made on the stationary bed perimeter
  while only the magnet/bed rotates.

## Risks and follow-up

Run the file from the normal parked/registered state. At each M0, measure from
the embedded center magnet to the same fixed westernmost perimeter reference
and record the raw millimetre value. Keep X/Y, the sheet, and the tape anchor
unchanged. The 0 and 360 readings are controls. Review the 17 readings for a
constant value versus sinusoidal eccentricity before changing P100 or bed
compensation.

## Files

- `tools/make_center_magnet_western_perimeter_check.py`: generator.
- `samples/gcode/center-magnet-western-perimeter-check.gcode`: ready-to-run.
- `software/tests/test_center_magnet_western_perimeter_check.py`: tests.
- `software/README.md`: diagnostic index entry.
- `docs/project/ENGINEERING_LOG.md`: session record.
