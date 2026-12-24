"""Synthetic image tests for dark-ink centerline extraction."""

from __future__ import annotations

import math
from pathlib import Path
import sys
import unittest

import numpy as np
from PIL import Image, ImageDraw


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.post_print.ink_extraction import (
    InkExtractionPolicy,
    PixelToPaperTransform,
    extract_dark_stroke_centerlines,
)


class InkExtractionTests(unittest.TestCase):
    def test_two_thick_dark_lines_become_two_paper_frame_centerlines(self):
        image = Image.new("L", (256, 256), 255)
        draw = ImageDraw.Draw(image)
        draw.line((30, 60, 220, 60), fill=20, width=5)
        draw.line((50, 180, 200, 80), fill=30, width=5)
        array = np.asarray(image).copy()
        # Small dark specks must disappear before vectorization.
        array[10, 10] = 0
        array[200, 20] = 0
        transform = PixelToPaperTransform(
            origin_x_mm=-64.0,
            origin_y_mm=64.0,
            millimetres_per_pixel_x=0.5,
            millimetres_per_pixel_y=0.5,
        )

        strokes = extract_dark_stroke_centerlines(
            array,
            transform,
            tile_id="synthetic-tile",
            policy=InkExtractionPolicy(minimum_component_pixels=12),
        )

        self.assertEqual(len(strokes), 2)
        self.assertEqual(
            [stroke.observation_id for stroke in strokes],
            ["synthetic-tile-ink-000", "synthetic-tile-ink-001"],
        )
        lengths = sorted(_length(stroke.points_mm) for stroke in strokes)
        self.assertAlmostEqual(lengths[0], 90.0, delta=2.0)
        self.assertAlmostEqual(lengths[1], 90.5, delta=2.0)
        self.assertTrue(all(stroke.tile_ids == ("synthetic-tile",) for stroke in strokes))
        self.assertTrue(all(stroke.uncertainty_mm == 0.25 for stroke in strokes))

    def test_transform_rotates_paper_coordinates_and_rejects_bad_input(self):
        transform = PixelToPaperTransform(
            origin_x_mm=10.0,
            origin_y_mm=20.0,
            millimetres_per_pixel_x=0.2,
            millimetres_per_pixel_y=0.4,
            rotation_deg=90.0,
        )
        x_mm, y_mm = transform.apply(100.0, 50.0)
        self.assertAlmostEqual(x_mm, 30.0)
        self.assertAlmostEqual(y_mm, 40.0)
        with self.assertRaisesRegex(ValueError, "non-empty"):
            extract_dark_stroke_centerlines(np.array([]), transform)
        with self.assertRaisesRegex(ValueError, "0-255"):
            extract_dark_stroke_centerlines(np.array([[0, 300]]), transform)


def _length(points):
    return sum(
        math.hypot(
            points[index + 1][0] - points[index][0],
            points[index + 1][1] - points[index][1],
        )
        for index in range(len(points) - 1)
    )


if __name__ == "__main__":
    unittest.main()
