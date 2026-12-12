"""Regenerate the bounded Python SVG geometry comparison for Converter V2."""

from __future__ import annotations

import argparse
import json
import sys
from pathlib import Path

REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
SOFTWARE_ROOT = REPOSITORY_ROOT / "software"
if str(SOFTWARE_ROOT) not in sys.path:
    sys.path.insert(0, str(SOFTWARE_ROOT))

from converter_core.geometry import contour_bounds, parse_svg_geometry  # noqa: E402

SETTINGS = {
    "tolerance": 0.05,
    "flipY": False,
    "hatchSpacing": 0.0,
    "expandStrokes": False,
    "scale": 1.0,
    "penDiameter": 0.0,
}

FIXTURES = (
    "sample.svg",
    "curve-roundness-test.svg",
    "kindergarten-house-sun.svg",
)


def build_baseline() -> dict[str, object]:
    fixture_root = (
        REPOSITORY_ROOT / "v2" / "tests" / "ConverterV2.Tests" / "Fixtures"
    )
    fixtures: dict[str, object] = {}
    for fixture_name in FIXTURES:
        contours = parse_svg_geometry(
            fixture_root / fixture_name,
            SETTINGS["tolerance"],
            SETTINGS["flipY"],
            hatch_spacing=SETTINGS["hatchSpacing"],
            expand_strokes=SETTINGS["expandStrokes"],
            scale=SETTINGS["scale"],
            pen_diameter=SETTINGS["penDiameter"],
        )
        fixtures[fixture_name] = {
            "pathCount": len(contours),
            "bounds": list(contour_bounds(contours)),
            "pythonPointCounts": [len(contour) for contour in contours],
        }

    return {
        "generator": "software/converter_core/geometry.py: parse_svg_geometry",
        "recordedDate": "2026-12-11",
        "settings": SETTINGS,
        "boundsTolerance": 0.05,
        "fixtures": fixtures,
        "unsupportedConstructs": [
            "Text, image, foreign-object, clip-path, mask, filter, external "
            "<use>, cyclic <use>, and non-color paint servers are reported as "
            "diagnostics instead of silently rendered as equivalent geometry."
        ],
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--output",
        type=Path,
        help="Write JSON to this path; otherwise print to stdout.",
    )
    args = parser.parse_args()

    payload = json.dumps(build_baseline(), indent=2) + "\n"
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(payload, encoding="utf-8")
    else:
        sys.stdout.write(payload)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
