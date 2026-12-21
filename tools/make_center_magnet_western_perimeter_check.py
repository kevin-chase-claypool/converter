"""Generate the center-magnet western-perimeter tape-measure check.

The pen is first left at the normal production G53 home park with the toolhead
clear/retracted. Every following motion changes only A, so X/Y remain fixed.
The program pauses with M0 at 0 degrees and after every 22.5 degree bed turn
through 360 degrees. At each pause, tape-measure from the embedded center
magnet to the fixed western perimeter of the circular bed/paper and record the
raw millimetre reading.

If the embedded magnet lies on the true rotation axis, the western distance is
constant for every heading. An off-axis magnet produces a once-per-revolution
sinusoidal variation in the measured distance.

The installed grblHAL build has verified M0 program pauses and Cycle Start
resume. Realtime Feed Hold (`!`) is a single-byte controller command, not a
normal G-code program line; M0 is the file-controlled stationary pause used
here.

Usage::

    python tools\\make_center_magnet_western_perimeter_check.py
"""

from __future__ import annotations

import argparse
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = (
    ROOT
    / "samples"
    / "gcode"
    / "center-magnet-western-perimeter-check.gcode"
)

THETA_DRIVE_RATIO = 12.03324
BED_STEP_DEGREES = 22.5
TURN_COUNT = 16
ROTATE_FEED_MOTOR_DEG_MIN = 3000.0
SETTLE_SECONDS = 1.0


def fmt(value: float) -> str:
    text = "%.4f" % value
    return text.rstrip("0").rstrip(".")


def build_program() -> tuple[list[str], list[tuple[float, float]]]:
    lines = [
        "(center-magnet eccentricity check - fixed western perimeter tape measurement)",
        "(keep pen clear/full-retracted at the normal G53 home park for the whole test)",
        "(do not change X/Y or move/retape the sheet between measurements)",
        "(at every M0: tape-measure magnet to the fixed WESTERN bed/paper perimeter in mm)",
        "(record raw reading, then press Cycle Start to make the next 22.5 degree turn)",
        "(M0 is the controller's verified program pause; axes stay powered and stationary)",
        "(0.0 deg baseline, then 22.5 deg steps through 360.0 deg; final M0 takes 360 reading)",
        "(constant distance = magnet centered; sinusoidal variation = embedded magnet off-axis)",
        "(theta ratio 12.03324 motor deg per bed deg; A moves only; no drawing)",
        "G21",
        "G90",
        "G94",
        "G17",
        "G54",
        "G0 F%s" % fmt(ROTATE_FEED_MOTOR_DEG_MIN),
        "M5",
        "G65 P115 Q0 A1 W2",
        "(full retract before parking; remains retracted through the complete measurement series)",
        "M65 P0",
        "G4 P3.0",
        "G65 P115 Q0 A3 W1",
        "M64 P0",
        "(normal production park; XY now remain fixed for every A turn)",
        "G53 G1 X-10 Y-436 F%s (park home)" % fmt(ROTATE_FEED_MOTOR_DEG_MIN),
        "G4 P%s" % fmt(SETTLE_SECONDS),
    ]
    measurements: list[tuple[float, float]] = []

    for index in range(TURN_COUNT + 1):
        angle_degrees = BED_STEP_DEGREES * index
        motor_degrees = angle_degrees * THETA_DRIVE_RATIO
        measurements.append((angle_degrees, motor_degrees))
        lines.append("")
        lines.append(
            "(MEASUREMENT %02d/17: bed %.1f deg = motor A %.4f deg)"
            % (index + 1, angle_degrees, motor_degrees)
        )
        if index == 0:
            lines.append("(return only A to registered zero before baseline)")
        lines.append("(A-only rotation; X/Y stay parked)")
        lines.append(
            "G1 A%s F%s (travel)"
            % (fmt(motor_degrees), fmt(ROTATE_FEED_MOTOR_DEG_MIN))
        )
        lines.append("G4 P%s" % fmt(SETTLE_SECONDS))
        if index == TURN_COUNT:
            instruction = (
                "MEASURE 360.0 deg return control: magnet to WEST perimeter mm; "
                "Cycle Start finishes"
            )
        else:
            instruction = (
                "MEASURE %.1f deg: magnet to WEST perimeter mm; Cycle Start next"
                % angle_degrees
            )
        lines.append("M0 (%s)" % instruction)

    lines.extend(
        [
            "",
            "(measurement complete; pen stayed parked and clear throughout)",
            "M5",
            "G65 P115 Q0 A1 W2",
            "G4 P%s" % fmt(SETTLE_SECONDS),
            "M2",
        ]
    )
    return lines, measurements


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", default=str(OUTPUT))
    args = parser.parse_args()
    lines, measurements = build_program()
    bad_parentheses = [
        index + 1
        for index, line in enumerate(lines)
        if line.count("(") != line.count(")")
    ]
    if bad_parentheses:
        raise SystemExit(
            "unbalanced parentheses on lines: %s" % bad_parentheses
        )
    if len(measurements) != 17:
        raise SystemExit("expected 17 measurements including 0 and 360")
    if abs(measurements[-1][0] - 360.0) > 1e-9:
        raise SystemExit("final measurement is not 360 degrees")
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print("wrote %s (%d lines, %d M0 pauses)" % (out, len(lines), len(measurements)))
    print(
        "bed angles: 0 to 360 in 22.5 degree steps; "
        "motor A span %.4f deg" % measurements[-1][1]
    )


if __name__ == "__main__":
    main()
