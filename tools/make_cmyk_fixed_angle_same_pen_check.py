"""Generate fixed-angle CMYK diagnostics that reproduce per-file parking.

The production CMYK Wave set consists of four independent G-code jobs. Each
job ends with toolhead full retract, G53 home park, and M2. The next job then
re-enters G54 at X0 Y0 A0 before making its fixed-angle tilt.

The generator emits two reusable-sheet sets:

1. ``cmyk-fixed-angle-same-pen-park-check``
   One registered 0.95 mm black pen for all four files. New 4 mm hollow squares
   sit at station angles 22.5 + 45 k degrees, interleaved between the original
   continuous-job plus crosses at 0 + 45 k degrees.

2. ``cmyk-fixed-angle-color-pen-park-check``
   The four production pens in Y -> C -> M -> K order, changed only while
   parked after each file. New hollow equilateral triangles (2.5 mm
   circumradius) sit at station angles 11.25 + 45 k degrees, halfway between
   the existing plus crosses and squares. No retaping or re-registration is
   needed.

Ring radii in both sets are Y 169 mm, C 156 mm, M 143 mm, and K 130 mm. Every
file uses identity bed compensation and ends with the exact production
M65/M64 full retract, G53 X-10 Y-436 park, and M2.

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
OUTPUT_ROOT = ROOT / "samples" / "gcode"
SAME_PEN_OUTPUT_DIR = OUTPUT_ROOT / "cmyk-fixed-angle-same-pen-park-check"
COLOR_PEN_OUTPUT_DIR = OUTPUT_ROOT / "cmyk-fixed-angle-color-pen-park-check"

THETA_DRIVE_RATIO = 12.03324
PEN_DIAMETER_MM = 0.95
PRINTABLE_RADIUS_MM = 177.8
SQUARE_HALF_SIDE_MM = 2.0
TRIANGLE_CIRCUMRADIUS_MM = 2.5
DRAW_FEED_MM_MIN = 1000.0
TRAVEL_FEED_MM_MIN = 3000.0
STATION_STEP_DEGREES = 45.0
STATION_COUNT = 8
SQUARE_PHASE_DEGREES = 22.5
TRIANGLE_PHASE_DEGREES = 11.25

# Production order: Y -> C -> M -> K. Distinct radii keep all four printed
# rings unambiguous in one photograph after the four independent jobs.
RINGS = (
    ("01-yellow-22p5", "Y", "Yellow", 22.5, 169.0),
    ("02-cyan-45", "C", "Cyan", 45.0, 156.0),
    ("03-magenta-67p5", "M", "Magenta", 67.5, 143.0),
    ("04-black-0", "K", "Black", 0.0, 130.0),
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


def marker_vertices(marker_style: str) -> tuple[tuple[float, float], ...]:
    if marker_style == "square":
        h = SQUARE_HALF_SIDE_MM
        return (
            (-h, -h),
            (h, -h),
            (h, h),
            (-h, h),
            (-h, -h),
        )
    if marker_style == "triangle":
        points = [
            (
                TRIANGLE_CIRCUMRADIUS_MM
                * math.cos(math.radians(angle)),
                TRIANGLE_CIRCUMRADIUS_MM
                * math.sin(math.radians(angle)),
            )
            for angle in (90.0, 210.0, 330.0)
        ]
        return tuple(points + [points[0]])
    raise ValueError("unknown marker style: %s" % marker_style)


def build_header(
    variant: str,
    file_index: int,
    label: str,
    pen_name: str,
    bed_angle_degrees: float,
    motor_angle: float,
    radius_mm: float,
    expected_ink_radius: float,
) -> list[str]:
    if variant == "same-pen-park":
        return [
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
        ]
    if variant == "color-pen-park":
        return [
            "(CMYK fixed-angle color-pen-change diagnostic %d/4: %s pen)"
            % (file_index, pen_name.upper()),
            "(install the actual 0.95 mm %s pen before this file; reuse the same registered sheet)" % pen_name,
            "(do not retape or re-register; swap pens only after the previous file parks and ends)",
            "(each file reproduces the production epilogue: full retract, G53 park, M2)",
            "(new marker: hollow equilateral triangle, 2.5 mm circumradius)",
            "(stations offset +11.25 deg, halfway between existing plus crosses and squares)",
            "(ring %s with %s pen: bed %.1f deg, motor A %.4f deg, paper radius %.1f mm)"
            % (label, pen_name, bed_angle_degrees, motor_angle, radius_mm),
            "(8 triangles every 45deg; compare this color ring with both black-pen rings)",
            "(expected: nonzero color-ring shift relative to same-angle black-pen rings measures actual tip offset)",
            "(outer ink radius %.3f mm < 177.8 mm 14-inch printable radius)"
            % expected_ink_radius,
            "(theta ratio 12.03324 motor deg per bed deg, registered G54 A0)",
        ]
    raise ValueError("unknown variant: %s" % variant)


def build_ring_program(
    file_index: int,
    label: str,
    pen_name: str,
    bed_angle_degrees: float,
    radius_mm: float,
    variant: str,
    marker_style: str,
    station_phase_degrees: float,
) -> tuple[list[str], dict[str, float]]:
    motor_angle = bed_angle_degrees * THETA_DRIVE_RATIO
    local_marker = marker_vertices(marker_style)
    expected_points = []
    for station in range(STATION_COUNT):
        station_angle = math.radians(
            station_phase_degrees + station * STATION_STEP_DEGREES
        )
        centre_x = radius_mm * math.cos(station_angle)
        centre_y = radius_mm * math.sin(station_angle)
        expected_points.extend(
            (centre_x + dx, centre_y + dy)
            for dx, dy in local_marker[:-1]
        )
    expected_ink_radius = (
        max(math.hypot(x, y) for x, y in expected_points)
        + PEN_DIAMETER_MM / 2.0
    )
    lines = build_header(
        variant,
        file_index,
        label,
        pen_name,
        bed_angle_degrees,
        motor_angle,
        radius_mm,
        expected_ink_radius,
    )
    lines.extend(
        [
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
    )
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
            station_phase_degrees + station * STATION_STEP_DEGREES
        )
        centre = machine_point(
            radius_mm,
            station_angle,
            bed_angle_degrees,
        )
        vertices = [
            (
                centre[0] + rotated_point(dx, dy, bed_angle_degrees)[0],
                centre[1] + rotated_point(dx, dy, bed_angle_degrees)[1],
            )
            for dx, dy in local_marker
        ]
        station_text = (
            "%.2f" if marker_style == "triangle" else "%.1f"
        ) % station_angle
        lines.append(
            "(ring %s station %d at %s deg)"
            % (label, station + 1, station_text)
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
            "G4 P3.0",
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
        "strokes": float(len(drawing_points) // len(local_marker)),
        "bed_angle_degrees": bed_angle_degrees,
        "paper_radius_mm": radius_mm,
        "motor_angle_degrees": motor_angle,
        "maximum_centerline_radius_mm": maximum_centerline_radius,
        "maximum_ink_radius_mm": maximum_centerline_radius
        + (PEN_DIAMETER_MM / 2.0),
    }
    return lines, statistics


def build_programs_for(
    variant: str,
    marker_style: str,
    station_phase_degrees: float,
) -> tuple[dict[str, list[str]], dict[str, float]]:
    programs: dict[str, list[str]] = {}
    total = {
        "files": 0.0,
        "rings": 0.0,
        "stations": 0.0,
        "strokes": 0.0,
        "maximum_centerline_radius_mm": 0.0,
        "maximum_ink_radius_mm": 0.0,
    }
    for index, (stem, label, pen_name, bed_angle, radius) in enumerate(
        RINGS,
        start=1,
    ):
        lines, statistics = build_ring_program(
            index,
            label,
            pen_name,
            bed_angle,
            radius,
            variant,
            marker_style,
            station_phase_degrees,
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


def build_programs() -> tuple[dict[str, list[str]], dict[str, float]]:
    """Backward-compatible name for the original same-pen square set."""
    return build_programs_for(
        "same-pen-park",
        "square",
        SQUARE_PHASE_DEGREES,
    )


def build_color_pen_programs() -> tuple[dict[str, list[str]], dict[str, float]]:
    return build_programs_for(
        "color-pen-park",
        "triangle",
        TRIANGLE_PHASE_DEGREES,
    )


def write_program_set(
    out_dir: Path,
    programs: dict[str, list[str]],
    statistics: dict[str, float],
    kind: str,
    manifest_filename: str,
    marker_name: str,
    use_color_pens: bool,
) -> None:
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
            "wrote %s (%d lines, %d %s, %d contours)"
            % (
                path,
                len(lines),
                STATION_COUNT,
                marker_name,
                STATION_COUNT,
            )
        )
    ring_manifest = []
    for stem, label, pen_name, angle, radius in RINGS:
        entry = {
            "file": stem + ".gcode",
            "ink": label,
        }
        if use_color_pens:
            entry["requiredPen"] = pen_name
        entry.update(
            {
                "bedAngleDegrees": angle,
                "paperRadiusMm": radius,
                ("triangleCount" if use_color_pens else "squareCount"): STATION_COUNT,
            }
        )
        ring_manifest.append(entry)
    manifest = {
        "kind": kind,
        "version": 1,
        "runOrder": [item["file"] for item in manifest_files],
        "rings": ring_manifest,
        "files": manifest_files,
        "maximumCenterlineRadiusMm": statistics[
            "maximum_centerline_radius_mm"
        ],
        "maximumInkRadiusMm": statistics["maximum_ink_radius_mm"],
    }
    manifest_path = out_dir / manifest_filename
    manifest_path.write_text(
        json.dumps(manifest, indent=2) + "\n",
        encoding="utf-8",
    )
    print("wrote %s" % manifest_path)
    print(
        "total: %d files, %d rings, %d %s, %d contours; "
        "maximum ink radius %.3f mm (14-inch limit %.3f mm)"
        % (
            int(statistics["files"]),
            int(statistics["rings"]),
            int(statistics["stations"]),
            marker_name,
            int(statistics["strokes"]),
            statistics["maximum_ink_radius_mm"],
            PRINTABLE_RADIUS_MM,
        )
    )


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out-root", default=str(OUTPUT_ROOT))
    args = parser.parse_args()
    out_root = Path(args.out_root)
    same_programs, same_stats = build_programs()
    write_program_set(
        out_root / SAME_PEN_OUTPUT_DIR.name,
        same_programs,
        same_stats,
        "cmyk-fixed-angle-same-pen-inter-file-park-check",
        "cmyk-fixed-angle-same-pen-park-check-set.json",
        "squares",
        False,
    )
    color_programs, color_stats = build_color_pen_programs()
    write_program_set(
        out_root / COLOR_PEN_OUTPUT_DIR.name,
        color_programs,
        color_stats,
        "cmyk-fixed-angle-color-pen-inter-file-park-check",
        "cmyk-fixed-angle-color-pen-park-check-set.json",
        "triangles",
        True,
    )


if __name__ == "__main__":
    main()
