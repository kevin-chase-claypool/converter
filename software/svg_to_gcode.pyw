import argparse
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
from converter_core import *


def _main(argv=None):
    parser = argparse.ArgumentParser(
        description="Convert one SVG to G-code with the authoritative converter core."
    )
    parser.add_argument("input_svg", nargs="?")
    parser.add_argument("output_gcode", nargs="?")
    parser.add_argument(
        "--settings-file",
        help="Optional flat JSON settings object merged over production defaults.",
    )
    args = parser.parse_args(argv)

    if args.input_svg and args.output_gcode:
        settings = (
            settings_from_json_file(args.settings_file)
            if args.settings_file
            else default_settings()
        )
        contours, lines = convert_file(
            args.input_svg,
            args.output_gcode,
            settings,
        )
        print(
            f"Converted {contours} contours to {lines} G-code lines: "
            f"{args.output_gcode}"
        )
        return 0

    parser.print_help()
    print(
        "\nThis is the converter engine shim. Run qt_svg_to_gcode.pyw for the "
        "desktop app, or pass: input.svg output.gcode"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(_main())

