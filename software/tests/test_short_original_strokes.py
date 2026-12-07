"""Original SVG strokes shorter than 1 mm must survive conversion."""

import dataclasses
import sys
import tempfile
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter


class ShortOriginalStrokeTests(unittest.TestCase):
    def test_generated_fill_sliver_still_uses_length_filter(self):
        settings = dataclasses.replace(
            converter.Settings(),
            compensate_pen_width=False,
        )
        contours = [
            converter.ArtworkTrail([(0.0, 0.0), (0.5, 0.0)]),
            converter.FillTrail([(0.0, 1.0), (0.5, 1.0)]),
        ]

        filtered = converter.apply_geometry_settings(contours, settings)

        self.assertEqual(len(filtered), 1)
        self.assertIsInstance(filtered[0], converter.ArtworkTrail)

    def test_short_glyph_crossbar_survives_and_is_emitted(self):
        svg = (
            '<svg xmlns="http://www.w3.org/2000/svg" '
            'width="20mm" height="20mm" viewBox="0 0 20 20">'
            '<path d="M 2,2 L 2,10" fill="none" stroke="#000" '
            'stroke-width="0.15"/>'
            '<path d="M 4,2 L 5.6,2" fill="none" stroke="#000" '
            'stroke-width="0.15"/>'
            '<path d="M 4,6 L 4.9,6" fill="none" stroke="#000" '
            'stroke-width="0.15"/>'
            '<path d="M 4,10 L 5.6,10" fill="none" stroke="#000" '
            'stroke-width="0.15"/>'
            "</svg>"
        )
        settings = dataclasses.replace(
            converter.default_settings(),
            bed_compensation_path="",
            fit_mode="manual",
            scale=1.0,
            theta_mode="fixed",
            theta_offset=0.0,
            toolhead_status_handshake=False,
        )
        with tempfile.TemporaryDirectory(
            prefix="short-strokes-test-"
        ) as temp_dir:
            path = Path(temp_dir) / "short-strokes.svg"
            path.write_text(svg, encoding="utf-8")

            contours = converter.read_svg(path, settings)
            gcode = converter.contours_to_gcode(contours, settings)

        self.assertEqual(
            len(contours),
            4,
            "the 0.9 mm middle crossbar must not be treated as a fill sliver",
        )
        self.assertEqual(
            gcode.splitlines().count("M3"),
            4,
            "each original stroke must receive one pen-down pass",
        )


if __name__ == "__main__":
    unittest.main()
