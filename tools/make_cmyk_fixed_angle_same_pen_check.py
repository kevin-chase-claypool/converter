"""Generate the four-file one-pen fixed-angle inter-file-park diagnostic.

The production CMYK Wave set consists of four independent G-code jobs. Each
job ends with toolhead full retract, G53 home park, and M2. The next job then
re-enters G54 at X0 Y0 A0 before making its fixed-angle tilt.

A single continuous file cannot exercise that lifecycle. This generator emits
four small files that reproduce it with one 0.95 mm black pen. Run them in
numeric order after one G65 P113 with that pen installed, without re-registering
or moving the sheet between files.

Run order and rings:
  1. Y 22.5 degrees, r169 mm
  2. C 45 degrees,   r156 mm
  3. M 67.5 degrees, r143 mm
  4. K 0 degrees,    r130 mm

Every file prints eight 4 mm hollow squares, ends with the exact production
epilogue including G53 X-10 Y-436 (park home), and starts the next file from
common G54 X0 Y0 A0. Identity bed compensation is intentional so the raw
mapping and inter-job return are isolated.

The sheet from the continuous single-file check can stay mounted: the old
plus crosses are at station angles 0, 45, ..., 315 degrees, while these new
squares are interleaved at 22.5, 67.5, ..., 337.5 degrees on the same radii.

Usage::

    python tools\\make_cmyk_fixed_angle_same_pen_check.py
"""

from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
OUTPUT_DIR = (
    ROOT
    / "samples"
    / "gcode"
    / "cmyk-fixed-angle-same-pen-park-check"
)

THETA_DRIVE_RATIO = 12.03324
PEN_DIAMETER_MM = 0.95
PRINTABLE_RADIUS_MM = 177.8
SQUARE_HALF_SIDE_MM = 2.0
DRAW_FEED_MM_MIN = 1000.0
TRAVEL_FEED_MM_MIN = 3000.0
STATION_STEP_DEGREES = 45.0
STATION_PHASE_DEGREES = 22.5
STATION_COUNT = 8

# Production order: Y -> C -> M -> K. Distinct radii keep all four printed
# rings unambiguous in one photograph after the four independent jobs.
RINGS = (
    ("01-yellow-22p5", "Y", 22.5, 169.0),
    ("02-cyan-45", "C", 45.0, 156.0),
    ("03-magenta-67p5", "M", 67.5, 143.0),
    ("04-black-0", "K", 0.0, 130.0),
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


def build_ring_program(
    file_index: int,
    label: str,
    bed_angle_degrees: float,
    radius_mm: float,
) -> tuple[list[str], dict[str, float]]:
    motor_angle = bed_angle_degrees * THETA_DRIVE_RATIO
    expected_points = []
    for station in range(STATION_COUNT):
        station_angle = math.radians(
            STATION_PHASE_DEGREES + station * STATION_STEP_DEGREES
        )
        centre_x = radius_mm * math.cos(station_angle)
        centre_y = radius_mm * math.sin(station_angle)
        expected_points.extend(
            [
                (
                    centre_x + SQUARE_HALF_SIDE_MM,
                    centre_y + SQUARE_HALF_SIDE_MM,
                ),
                (
                    centre_x + SQUARE_HALF_SIDE_MM,
                    centre_y - SQUARE_HALF_SIDE_MM,
                ),
                (
                    centre_x - SQUARE_HALF_SIDE_MM,
                    centre_y + SQUARE_HALF_SIDE_MM,
                ),
                (
                    centre_x - SQUARE_HALF_SIDE_MM,
                    centre_y - SQUARE_HALF_SIDE_MM,
                ),
            ]
        )
    expected_ink_radius = (
        max(math.hypot(x, y) for x, y in expected_points)
        + PEN_DIAMETER_MM / 2.0
    )
    lines = [
        "(CMYK fixed-angle inter-file-park geometry diagnostic %d/4)"
        % file_index,
        "(single 0.95 mm black pen; run four files in numeric order after one G65 P113)",
        "(do not re-register between files; identity bed compensation is intentional)",
        "(each file reproduces the production epilogue: full retract, G53 park, M2)",
        "(new marker: 4 mm hollow square, distinct from the existing plus crosses)",
        "(stations offset +22.5 deg from the old plus-cross rays; reuse same sheet)",
        "(ring %s: bed %.1f deg, motor A %.4f deg, paper radius %.1f mm)"
        % (label, bed_angle_degrees, motor_angle, radius_mm),
        "(8 squares every 45deg; each square is 4 mm in the paper frame)",
        "(expected: all four separately printed rings share one centre in one photo)",
        "(outer ink radius %.3f mm < 177.8 mm 14-inch printable radius)"
        % expected_ink_radius,
        "(theta ratio 12.03324 motor deg per bed deg, registered G54 A0)",
        "G21",
        "G90",
        "G94",
        "G17",
        "G54",
        "G0 F%s" % fmt(TRAVEL_FEED_MM_MIN),
        "M5",
        "G65 P115 Q0 A1 W2",
        "(common origin)",
        "G1 X0 Y0 A0 F%s (travel)" % fmt(TRAVEL_FEED_MM_MIN),
    ]
    if abs(motor_angle) > 1e-9:
        lines.extend(
            [
                "(initial tilt)",
                "G1 X0 Y0 A%s F%s (travel)"
                % (fmt(motor_angle), fmt(TRAVEL_FEED_MM_MIN)),
            ]
        )

    drawing_points: list[tuple[float, float]] = []
    for station in range(STATION_COUNT):
        station_angle = (
            STATION_PHASE_DEGREES + station * STATION_STEP_DEGREES
        )
        centre = machine_point(
            radius_mm,
            station_angle,
            bed_angle_degrees,
        )
        paper_vertices = (
            (-SQUARE_HALF_SIDE_MM, -SQUARE_HALF_SIDE_MM),
            (SQUARE_HALF_SIDE_MM, -SQUARE_HALF_SIDE_MM),
            (SQUARE_HALF_SIDE_MM, SQUARE_HALF_SIDE_MM),
            (-SQUARE_HALF_SIDE_MM, SQUARE_HALF_SIDE_MM),
            (-SQUARE_HALF_SIDE_MM, -SQUARE_HALF_SIDE_MM),
        )
        vertices = [
            (
                centre[0]
                + rotated_point(dx, dy, bed_angle_degrees)[0],
                centre[1]
                + rotated_point(dx, dy, bed_angle_degrees)[1],
            )
            for dx, dy in paper_vertices
        ]
        lines.append(
            "(ring %s station %d at %.1f deg)"
            % (label, station + 1, station_angle)
        )
        drawing_points.extend(vertices)
        lines.extend(
            [
                "G1 X%s Y%s F%s (travel)"
                % (
                    fmt(vertices[0][0]),
                    fmt(vertices[0][1]),
                    fmt(TRAVEL_FEED_MM_MIN),
                ),
                "M3",
                "G65 P115 Q1 B12 A1 W2",
                "G1 F%s" % fmt(DRAW_FEED_MM_MIN),
            ]
        )
        for vertex in vertices[1:]:
            lines.append(
                "G1 X%s Y%s F%s (draw)"
                % (fmt(vertex[0]), fmt(vertex[1]), fmt(DRAW_FEED_MM_MIN))
            )
        lines.extend(["M5", "G65 P115 Q1 A1 W2"])

    # Exact production end-of-file lifecycle: normal release proof, full GP2
    # retract request, then G53 machine-home park while A remains parked.
    lines.extend(
        [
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
        "rings": 1.0,
        "stations": float(STATION_COUNT),
        "strokes": float(len(drawing_points) // 5),
        "bed_angle_degrees": bed_angle_degrees,
        "paper_radius_mm": radius_mm,
        "motor_angle_degrees": motor_angle,
        "maximum_centerline_radius_mm": maximum_centerline_radius,
        "maximum_ink_radius_mm": maximum_centerline_radius
        + (PEN_DIAMETER_MM / 2.0),
    }
    return lines, statistics


def build_programs() -> tuple[dict[str, list[str]], dict[str, float]]:
    programs: dict[str, list[str]] = {}
    total = {
        "files": 0.0,
        "rings": 0.0,
        "stations": 0.0,
        "strokes": 0.0,
        "maximum_centerline_radius_mm": 0.0,
        "maximum_ink_radius_mm": 0.0,
    }
    for index, (stem, label, bed_angle, radius) in enumerate(
        RINGS,
        start=1,
    ):
        lines, statistics = build_ring_program(
            index,
            label,
            bed_angle,
            radius,
        )
        programs[stem + ".gcode"] = lines
        total["files"] += 1.0
        total["rings"] += statistics["rings"]
        total["stations"] += statistics["stations"]
        total["strokes"] += statistics["strokes"]
        total["maximum_centerline_radius_mm"] = max(
            total["maximum_centerline_radius_mm"],
            statistics["maximum_centerline_radius_mm"],
        )
        total["maximum_ink_radius_mm"] = max(
            total["maximum_ink_radius_mm"],
            statistics["maximum_ink_radius_mm"],
        )
    return programs, total


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out-dir", default=str(OUTPUT_DIR))
    args = parser.parse_args()
    programs, statistics = build_programs()
    if statistics["maximum_ink_radius_mm"] > PRINTABLE_RADIUS_MM:
        raise SystemExit(
            "diagnostic ink radius %.3f mm exceeds %.3f mm"
            % (
                statistics["maximum_ink_radius_mm"],
                PRINTABLE_RADIUS_MM,
            )
        )
    for filename, lines in programs.items():
        bad_parentheses = [
            index + 1
            for index, line in enumerate(lines)
            if line.count("(") != line.count(")")
        ]
        if bad_parentheses:
            raise SystemExit(
                "%s has unbalanced parentheses on lines: %s"
                % (filename, bad_parentheses)
            )

    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    manifest_files = []
    for filename, lines in programs.items():
        data = ("\n".join(lines) + "\n").encode("utf-8")
        path = out_dir / filename
        path.write_bytes(data)
        manifest_files.append(
            {
                "file": filename,
                "bytes": len(data),
                "sha256": hashlib.sha256(data).hexdigest(),
            }
        )
        print(
            "wrote %s (%d lines, %d squares, %d contours)"
            % (
                path,
                len(lines),
                STATION_COUNT,
                STATION_COUNT,
            )
        )

    manifest = {
        "kind": "cmyk-fixed-angle-same-pen-inter-file-park-check",
        "version": 1,
        "runOrder": [item["file"] for item in manifest_files],
        "rings": [
            {
                "file": stem + ".gcode",
                "ink": label,
                "bedAngleDegrees": angle,
                "paperRadiusMm": radius,
                "squareCount": STATION_COUNT,
            }
            for stem, label, angle, radius in RINGS
        ],
        "files": manifest_files,
        "maximumCenterlineRadiusMm": statistics[
            "maximum_centerline_radius_mm"
        ],
        "maximumInkRadiusMm": statistics["maximum_ink_radius_mm"],
    }
    manifest_path = (
        out_dir
        / "cmyk-fixed-angle-same-pen-park-check-set.json"
    )
    manifest_path.write_text(
        json.dumps(manifest, indent=2) + "\n",
        encoding="utf-8",
    )
    print("wrote %s" % manifest_path)
    print(
        "total: %d files, %d rings, %d squares, %d contours; "
        "maximum ink radius %.3f mm (14-inch limit %.3f mm)"
        % (
            int(statistics["files"]),
            int(statistics["rings"]),
            int(statistics["stations"]),
            int(statistics["strokes"]),
            statistics["maximum_ink_radius_mm"],
            PRINTABLE_RADIUS_MM,
        )
    )


if __name__ == "__main__":
    main()
