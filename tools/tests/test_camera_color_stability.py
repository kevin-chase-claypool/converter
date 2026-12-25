"""Tests for the camera brightness/color stability regression check."""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

import numpy as np


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT))

from tools.camera_color_stability import (  # noqa: E402
    evaluate_stability,
    measure_rgb_frame,
    summarize_samples,
)


class CameraColorStabilityTests(unittest.TestCase):
    def test_neutral_bed_pixels_dominate_and_exclude_blue_tape(self):
        image = np.full((120, 160, 3), (110, 108, 104), dtype=np.uint8)
        image[10:60, 20:80] = (30, 110, 230)
        metrics = measure_rgb_frame(image)
        self.assertGreater(metrics["neutral_pixel_count"], 10000)
        self.assertAlmostEqual(metrics["red_green_ratio"], 110 / 108, places=4)
        self.assertAlmostEqual(metrics["blue_green_ratio"], 104 / 108, places=4)
        self.assertAlmostEqual(metrics["neutral_luma"], 107.3333, places=3)

    def test_large_exposure_swing_fails_stability_gate(self):
        rows = [
            {
                "neutral_luma": 98.0,
                "red_green_ratio": 0.990,
                "blue_green_ratio": 0.960,
                "jpeg_bytes": 320000,
            },
            {
                "neutral_luma": 63.0,
                "red_green_ratio": 0.995,
                "blue_green_ratio": 0.925,
                "jpeg_bytes": 180000,
            },
        ]
        summary = summarize_samples(rows)
        verdict = evaluate_stability(
            summary,
            maximum_luma_range=8.0,
            maximum_red_green_range=0.02,
            maximum_blue_green_range=0.025,
        )
        self.assertFalse(verdict["passed"])
        self.assertFalse(verdict["checks"]["neutral_luma_range"])
        self.assertFalse(verdict["checks"]["blue_green_ratio_range"])

    def test_stable_frames_pass_stability_gate(self):
        rows = [
            {
                "neutral_luma": value,
                "red_green_ratio": 0.99 + delta,
                "blue_green_ratio": 0.96 - delta,
                "jpeg_bytes": 300000 + int(delta * 1000),
            }
            for value, delta in ((96.0, 0.002), (97.0, 0.001), (96.5, 0.003))
        ]
        verdict = evaluate_stability(
            summarize_samples(rows),
            maximum_luma_range=8.0,
            maximum_red_green_range=0.02,
            maximum_blue_green_range=0.025,
        )
        self.assertTrue(verdict["passed"])

    def test_stably_dark_frames_fail_absolute_luma_gate(self):
        rows = [
            {
                "neutral_luma": value,
                "red_green_ratio": 1.12,
                "blue_green_ratio": 0.87,
                "jpeg_bytes": 180000,
            }
            for value in (29.0, 29.1, 28.9)
        ]
        verdict = evaluate_stability(
            summarize_samples(rows),
            minimum_neutral_luma=72.0,
            maximum_luma_range=8.0,
            maximum_red_green_range=0.02,
            maximum_blue_green_range=0.025,
        )
        self.assertFalse(verdict["passed"])
        self.assertFalse(verdict["checks"]["minimum_neutral_luma"])


if __name__ == "__main__":
    unittest.main()
