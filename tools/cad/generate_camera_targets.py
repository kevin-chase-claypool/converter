"""Generate temporary printable targets for mounted-camera qualification."""

from __future__ import annotations

import hashlib
import json
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "camera-inspection" / "camera-calibration"
RING_LAYOUT = (
    ROOT / "camera-inspection" / "fiducial-ring" / "fiducial-ring-layout.json"
)
SCHEMA = "xytheta-camera-qualification-targets-v1"


def write_text(path: Path, text: str) -> None:
    path.write_text(text, encoding="utf-8", newline="\n")


def checkerboard_svg() -> str:
    columns, rows = 10, 7
    square_mm = 20.0
    margin_mm = 10.0
    width = columns * square_mm + 2 * margin_mm
    height = rows * square_mm + 2 * margin_mm
    rects = []
    for row in range(rows):
        for column in range(columns):
            if (row + column) % 2:
                continue
            x = margin_mm + column * square_mm
            y = margin_mm + row * square_mm
            rects.append(
                f'  <rect x="{x:g}" y="{y:g}" width="{square_mm:g}" '
                f'height="{square_mm:g}" fill="#000"/>'
            )
    return (
        '<?xml version="1.0" encoding="UTF-8"?>\n'
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{width:g}mm" '
        f'height="{height:g}mm" viewBox="0 0 {width:g} {height:g}">\n'
        "  <title>XYtheta temporary camera checkerboard</title>\n"
        f'  <rect width="{width:g}" height="{height:g}" fill="#fff"/>\n'
        + "\n".join(rects)
        + "\n</svg>\n"
    )


def ruler_svg() -> str:
    length_mm = 200
    width_mm = 220
    height_mm = 32
    origin_x = 10
    baseline_y = 12
    elements = [
        f'  <line x1="{origin_x}" y1="{baseline_y}" '
        f'x2="{origin_x + length_mm}" y2="{baseline_y}" '
        'stroke="#000" stroke-width="0.35"/>'
    ]
    for value in range(0, length_mm + 1, 10):
        x = origin_x + value
        tick = 6 if value % 50 == 0 else 4 if value % 20 == 0 else 3
        elements.append(
            f'  <line x1="{x}" y1="{baseline_y}" x2="{x}" '
            f'y2="{baseline_y + tick:g}" stroke="#000" stroke-width="0.3"/>'
        )
        if value % 20 == 0:
            elements.append(
                f'  <text x="{x}" y="{baseline_y + 12}" font-size="3.2" '
                f'font-family="Arial, sans-serif" text-anchor="middle">{value}</text>'
            )
    return (
        '<?xml version="1.0" encoding="UTF-8"?>\n'
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{width_mm}mm" '
        f'height="{height_mm}mm" viewBox="0 0 {width_mm} {height_mm}">\n'
        "  <title>XYtheta 200 mm camera scale ruler</title>\n"
        f'  <rect width="{width_mm}" height="{height_mm}" fill="#fff"/>\n'
        + "\n".join(elements)
        + "\n</svg>\n"
    )


def tag_sheet_svg(layout: dict) -> str:
    tags = layout["fiducials"]["tags"]
    module_mm = float(layout["fiducials"]["module_mm"])
    columns = 4
    rows = 5
    page_width = 210.0
    page_height = 190.0
    gap_x = 20.0
    gap_y = 20.0
    total_width = columns * 15.0 + (columns - 1) * gap_x
    total_height = rows * 15.0 + (rows - 1) * gap_y
    start_x = (page_width - total_width) / 2.0
    start_y = 14.0
    elements = []
    for index, tag in enumerate(tags):
        row = index // columns
        column = index % columns
        origin_x = start_x + column * (15.0 + gap_x)
        origin_y = start_y + row * (15.0 + gap_y)
        for grid_row, line in enumerate(tag["rows"]):
            for grid_column, value in enumerate(line):
                if value != "B":
                    continue
                x = origin_x + grid_column * module_mm
                y = origin_y + grid_row * module_mm
                elements.append(
                    f'  <rect x="{x:.4f}" y="{y:.4f}" width="{module_mm:g}" '
                    f'height="{module_mm:g}" fill="#000"/>'
                )
        elements.append(
            f'  <text x="{origin_x + 7.5:.4f}" y="{origin_y + 19.0:.4f}" '
            f'font-size="3.2" font-family="Arial, sans-serif" '
            f'text-anchor="middle">{tag["id"]}</text>'
        )
    return (
        '<?xml version="1.0" encoding="UTF-8"?>\n'
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{page_width:g}mm" '
        f'height="{page_height:g}mm" viewBox="0 0 {page_width:g} {page_height:g}">\n'
        "  <title>XYtheta temporary tag36h11 camera qualification sheet</title>\n"
        f'  <rect width="{page_width:g}" height="{page_height:g}" fill="#fff"/>\n'
        + "\n".join(elements)
        + "\n</svg>\n"
    )


def main() -> None:
    OUTPUT.mkdir(parents=True, exist_ok=True)
    layout = json.loads(RING_LAYOUT.read_text(encoding="utf-8"))
    outputs = {
        "temporary-checkerboard-10x7-20mm.svg": checkerboard_svg(),
        "temporary-scale-ruler-200mm.svg": ruler_svg(),
        "temporary-tags-B00-B19-1p5mm-modules.svg": tag_sheet_svg(layout),
    }
    manifest_files = {}
    for name, text in outputs.items():
        path = OUTPUT / name
        write_text(path, text)
        manifest_files[name] = {
            "bytes": path.stat().st_size,
            "sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
        }
    manifest = {
        "schema": SCHEMA,
        "print_scale": "100% / actual size; disable fit-to-page",
        "temporary_only": True,
        "checkerboard": {
            "squares_x": 10,
            "squares_y": 7,
            "inner_corners_x": 9,
            "inner_corners_y": 6,
            "square_mm": 20.0,
        },
        "ruler": {"calibrated_length_mm": 200.0, "minor_tick_mm": 10.0},
        "tags": {
            "family": layout["fiducials"]["family"],
            "ids": layout["fiducials"]["ids"],
            "coded_mm": layout["fiducials"]["coded_side_mm"],
            "module_mm": layout["fiducials"]["module_mm"],
            "quiet_zone_modules": layout["fiducials"]["quiet_zone_modules"],
            "source_layout_schema": layout["schema"],
        },
        "files": manifest_files,
    }
    write_text(
        OUTPUT / "targets.json",
        json.dumps(manifest, indent=2, sort_keys=True) + "\n",
    )
    print("Generated camera qualification targets in", OUTPUT)


if __name__ == "__main__":
    main()
