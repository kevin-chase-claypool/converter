"""Generate the one-pen fixed-angle geometry diagnostic.

The production Wave jobs park the bed at four fixed angles so that machine Y
carries each sinusoid's rows.  Those different passes cannot be compared
cleanly while the pen changes between passes: a pen-tip offset is itself
rotated into a different paper direction at every parked angle.

This program uses one pen for all four passes.  Run it once after G65 P113 with
one 0.95 mm black pen installed and without re-registering between rings.  It
draws five-millimetre crosses in four concentric rings at the production fixed
angles.  The outermost ink stays inside the 14-inch (355.6 mm diameter)
printable circle.

Usage::

    python tools\\make_cmyk_fixed_angle_same_pen_check.py
"""

from __future__ import annotations

import argparse
import math
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = (
    ROOT
    / "samples"
    / "gcode"
    / "cmyk-fixed-angle-same-pen-check.gcode"
)

THETA_DRIVE_RATIO = 12.03324
PEN_DIAMETER_MM = 0.95
PRINTABLE_RADIUS_MM = 177.8
CROSS_HALF_ARM_MM = 2.5
DRAW_FEED_MM_MIN = 1000.0
TRAVEL_FEED_MM_MIN = 3000.0
STATION_STEP_DEGREES = 45.0
STATION_COUNT = 8

# Outer ring first, matching the operator's Y -> C -> M -> K print order.
# Ring radii are 13 mm apart so the rings remain unambiguous in a photograph.
RINGS = (
    ("Y", 22.5, 169.0),
    ("C", 45.0, 156.0),
    ("M", 67.5, 143.0),
    ("K", 0.0, 130.0),
)


def fmt(value: float) -> str:
    text = "%.4f" % value
    return text.rstrip("0").rstrip(".")


def rotated_point(
    paper_x: float,
    paper_y: float,
    bed_angle_degrees: float,
) -> tuple[float, float]:
    radians = math.radians(bed_angle_degrees)
    cosine = math.cos(radians)
    sine = math.sin(radians)
    return (
        (paper_x * cosine) - (paper_y * sine),
        (paper_x * sine) + (paper_y * cosine),
    )


def machine_point(
    radius_mm: float,
    station_angle_degrees: float,
    bed_angle_degrees: float,
) -> tuple[float, float]:
    radians = math.radians(station_angle_degrees)
    return rotated_point(
        radius_mm * math.cos(radians),
        radius_mm * math.sin(radians),
        bed_angle_degrees,
    )


def build_program() -> tuple[list[str], dict[str, float]]:
    lines = [
        "(CMYK fixed-angle same-pen geometry diagnostic)",
        "(single 0.95 mm black pen; run once after G65 P113 with this pen installed)",
        "(do not re-register between rings; identity compensation is intentional)",
        "(each ring starts from registered A0; no A motion while drawing)",
        "(rings: Y 22.5deg/169 mm, C 45deg/156 mm, M 67.5deg/143 mm, K 0deg/130 mm)",
        "(8 crosses per ring every 45deg; each cross is 5 mm with paper-X/paper-Y arms)",
        "(expected: four concentric rings share one centre; photograph the whole sheet)",
        "(outer ink radius 171.5 + 0.475 mm pen < 177.8 mm 14-inch printable radius)",
        "(theta ratio 12.03324 motor deg per bed deg, registered G54 A0)",
        "G21",
        "G90",
        "G94",
        "G17",
        "G54",
        "G0 F%s" % fmt(TRAVEL_FEED_MM_MIN),
        "M5",
        "G65 P115 Q0 A1 W2",
        "(common registered origin)",
        "G1 X0 Y0 A0 F%s (travel)" % fmt(TRAVEL_FEED_MM_MIN),
    ]
    first_down = True
    drawing_points: list[tuple[float, float]] = []

    def stroke(
        start: tuple[float, float],
        end: tuple[float, float],
    ) -> None:
        nonlocal first_down
        drawing_points.extend((start, end))
        lines.append(
            "G1 X%s Y%s F%s (travel)"
            % (fmt(start[0]), fmt(start[1]), fmt(TRAVEL_FEED_MM_MIN))
        )
        lines.append("M3")
        lines.append(
            "G65 P115 Q1 B12 A1 W2"
            if first_down
            else "G65 P115 Q1 A1 W2"
        )
        first_down = False
        lines.append("G1 F%s" % fmt(DRAW_FEED_MM_MIN))
        lines.append(
            "G1 X%s Y%s F%s (draw)"
            % (fmt(end[0]), fmt(end[1]), fmt(DRAW_FEED_MM_MIN))
        )
        lines.append("M5")
        lines.append("G65 P115 Q1 A1 W2")

    for label, bed_angle, radius in RINGS:
        motor_angle = bed_angle * THETA_DRIVE_RATIO
        lines.append("")
        lines.append(
            "(ring %s: bed %.1f deg, motor A %.4f deg, paper radius %.1f mm)"
            % (label, bed_angle, motor_angle, radius)
        )
        if label != "Y":
            lines.append("(return to common origin)")
            lines.append(
                "G1 X0 Y0 F%s (travel)"
                % fmt(TRAVEL_FEED_MM_MIN)
            )
            lines.append("(return to registered A0)")
            lines.append(
                "G1 X0 Y0 A0 F%s (travel)"
                % fmt(TRAVEL_FEED_MM_MIN)
            )
        if bed_angle != 0.0:
            lines.append("(fixed-angle park from common A0)")
            lines.append(
                "G1 X0 Y0 A%s F%s (travel)"
                % (fmt(motor_angle), fmt(TRAVEL_FEED_MM_MIN))
            )
        else:
            lines.append("(ring K remains at registered A0)")

        for station in range(STATION_COUNT):
            station_angle = station * STATION_STEP_DEGREES
            centre = machine_point(radius, station_angle, bed_angle)
            paper_x_arm = rotated_point(
                CROSS_HALF_ARM_MM,
                0.0,
                bed_angle,
            )
            paper_y_arm = rotated_point(
                0.0,
                CROSS_HALF_ARM_MM,
                bed_angle,
            )
            lines.append(
                "(ring %s station %d at %.1f deg)"
                % (label, station + 1, station_angle)
            )
            stroke(
                (
                    centre[0] - paper_x_arm[0],
                    centre[1] - paper_x_arm[1],
                ),
                (
                    centre[0] + paper_x_arm[0],
                    centre[1] + paper_x_arm[1],
                ),
            )
            stroke(
                (
                    centre[0] - paper_y_arm[0],
                    centre[1] - paper_y_arm[1],
                ),
                (
                    centre[0] + paper_y_arm[0],
                    centre[1] + paper_y_arm[1],
                ),
            )

    lines.extend(
        [
            "",
            "(end of diagnostic; normal full-retract park)",
            "M65 P0",
            "G65 P115 Q0 A3 W1",
            "M64 P0",
            "G53 G1 X-10 Y-436 F3000 (park home)",
            "M2",
        ]
    )
    maximum_centerline_radius = max(
        math.hypot(point[0], point[1])
        for point in drawing_points
    )
    statistics = {
        "rings": float(len(RINGS)),
        "stations": float(len(RINGS) * STATION_COUNT),
        "strokes": float(len(drawing_points) // 2),
        "maximum_centerline_radius_mm": maximum_centerline_radius,
        "maximum_ink_radius_mm": maximum_centerline_radius
        + (PEN_DIAMETER_MM / 2.0),
    }
    return lines, statistics


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", default=str(OUTPUT))
    args = parser.parse_args()
    lines, statistics = build_program()
    if statistics["maximum_ink_radius_mm"] > PRINTABLE_RADIUS_MM:
        raise SystemExit(
            "diagnostic ink radius %.3f mm exceeds %.3f mm"
            % (
                statistics["maximum_ink_radius_mm"],
                PRINTABLE_RADIUS_MM,
            )
        )
    bad_parentheses = [
        index + 1
        for index, line in enumerate(lines)
        if line.count("(") != line.count(")")
    ]
    if bad_parentheses:
        raise SystemExit(
            "unbalanced parentheses on lines: %s" % bad_parentheses
        )
    out = Path(args.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(
        "wrote %s (%d lines, %d rings, %d crosses, %d strokes)"
        % (
            out,
            len(lines),
            int(statistics["rings"]),
            int(statistics["stations"]),
            int(statistics["strokes"]),
        )
    )
    print(
        "maximum centreline radius %.3f mm; maximum ink radius %.3f mm "
        "(14-inch limit %.3f mm)"
        % (
            statistics["maximum_centerline_radius_mm"],
            statistics["maximum_ink_radius_mm"],
            PRINTABLE_RADIUS_MM,
        )
    )


if __name__ == "__main__":
    main()
