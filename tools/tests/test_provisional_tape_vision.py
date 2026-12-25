"""Tests for the provisional handwritten tape-symbol recognizer."""

from __future__ import annotations

from contextlib import redirect_stdout
import importlib.util
import io
import json
import os
from pathlib import Path
import tempfile
import unittest


HAS_VISION_DEPS = all(
    importlib.util.find_spec(name) is not None for name in ("cv2", "numpy")
)

if HAS_VISION_DEPS:
    import cv2
    import numpy as np

    from tools.provisional_tape_vision import (
        DEFAULT_SESSION_EXEMPLAR_FILES,
        SCHEMA,
        analyze_provisional_image,
        classify_label,
        detect_tape_regions,
        extract_ink_signal,
        load_session_exemplars,
        main,
        rectify_tape,
        select_label_region,
    )


SESSION_DIR = (
    Path(os.environ.get("TEMP", tempfile.gettempdir()))
    / "xytheta-marker-recon"
)


@unittest.skipUnless(HAS_VISION_DEPS, "OpenCV/numpy absent")
class ProvisionalTapeVisionTests(unittest.TestCase):
    @staticmethod
    def _synthetic_frame():
        height, width = 480, 640
        rng = np.random.default_rng(7)
        image = np.full((height, width, 3), (32, 35, 38), dtype=np.uint8)
        image = np.clip(
            image.astype(np.int16)
            + rng.normal(0.0, 2.0, size=image.shape),
            0,
            255,
        ).astype(np.uint8)

        tape_base = np.array([185, 130, 105], dtype=np.int16)
        # Long blank strip and square handwritten-label tape.
        for x1, y1, x2, y2 in (
            (30, 60, 130, 430),
            (360, 130, 540, 310),
        ):
            for y in range(y1, y2):
                level = int(18 * (y - y1) / (y2 - y1))
                image[y, x1:x2] = np.clip(tape_base + level, 0, 255)
        cv2.putText(
            image,
            "D",
            (395, 270),
            cv2.FONT_HERSHEY_SIMPLEX,
            2.4,
            (65, 35, 70),
            10,
            cv2.LINE_AA,
        )
        return image

    @staticmethod
    def _synthetic_rectified(character: str, size: int = 192):
        image = np.empty((size, size, 3), dtype=np.uint8)
        for y in range(size):
            image[y, :] = np.array([185, 130, 105]) + int(20 * y / size)
        cv2.putText(
            image,
            character,
            (42, 148),
            cv2.FONT_HERSHEY_SIMPLEX,
            3.3,
            (65, 35, 70),
            16,
            cv2.LINE_AA,
        )
        return image

    def test_segmentation_prefers_square_label_over_long_blank_strip(self):
        regions = detect_tape_regions(self._synthetic_frame())

        self.assertEqual(len(regions), 2)
        candidates = [region for region in regions if region.is_label_candidate]
        self.assertEqual(len(candidates), 1)
        label_region = select_label_region(regions)
        self.assertIs(label_region, candidates[0])
        self.assertAlmostEqual(label_region.center_px[0], 450.0, delta=12.0)
        self.assertAlmostEqual(label_region.center_px[1], 220.0, delta=12.0)
        self.assertLess(label_region.aspect_ratio, 1.1)
        self.assertGreater(label_region.rectangularity, 0.95)

        blank_region = next(
            region for region in regions if not region.is_label_candidate
        )
        self.assertGreater(blank_region.aspect_ratio, 3.0)

    def test_rectification_and_ink_normalization_preserve_dark_strokes(self):
        frame = self._synthetic_frame()
        region = select_label_region(detect_tape_regions(frame))
        self.assertIsNotNone(region)
        rectified = rectify_tape(frame, region, output_size=128)

        self.assertEqual(rectified.image_bgr.shape, (128, 128, 3))
        self.assertEqual(rectified.corners_px.shape, (4, 2))
        self.assertAlmostEqual(rectified.center_px[0], 449.5, delta=2.0)
        self.assertAlmostEqual(rectified.center_px[1], 219.5, delta=2.0)

        clean = self._synthetic_rectified("A")
        brightened = np.clip(
            clean.astype(np.float32) * 0.72 + 38.0, 0, 255
        ).astype(np.uint8)
        clean_signal = extract_ink_signal(clean)
        bright_signal = extract_ink_signal(brightened)
        correlation = float(
            np.corrcoef(clean_signal.ravel(), bright_signal.ravel())[0, 1]
        )
        self.assertGreater(correlation, 0.98)

        ink_pixels = (
            cv2.resize(clean[:, :, 1], (96, 96), interpolation=cv2.INTER_NEAREST)
            < 75
        )
        self.assertGreater(
            float(clean_signal[ink_pixels].mean()),
            5.0 * float(clean_signal[~ink_pixels].mean()),
        )

    def test_rotated_and_scaled_synthetic_label_is_classified(self):
        templates = {
            character: extract_ink_signal(
                self._synthetic_rectified(character)
            )
            for character in "ABCD"
        }
        query = self._synthetic_rectified("C")
        matrix = cv2.getRotationMatrix2D((95.5, 95.5), 73.0, 1.0)
        transformed = cv2.warpAffine(
            query,
            matrix,
            (192, 192),
            flags=cv2.INTER_CUBIC,
            borderMode=cv2.BORDER_REPLICATE,
        )

        result = classify_label(transformed, templates)
        self.assertEqual(result.label, "C")
        self.assertTrue(result.accepted)
        self.assertGreater(result.confidence, 0.9)
        self.assertGreater(result.margin, 0.12)

    @unittest.skipUnless(
        all((SESSION_DIR / name).is_file() for name in DEFAULT_SESSION_EXEMPLAR_FILES.values()),
        "captured averaged reconnaissance frames are not present",
    )
    def test_four_averaged_recon_frames_are_closed_set_exemplars(self):
        templates = load_session_exemplars(SESSION_DIR)
        observed: dict[str, tuple[float, float]] = {}

        for expected, filename in DEFAULT_SESSION_EXEMPLAR_FILES.items():
            image = cv2.imread(str(SESSION_DIR / filename), cv2.IMREAD_COLOR)
            self.assertIsNotNone(image)
            regions = detect_tape_regions(image)
            candidates = [region for region in regions if region.is_label_candidate]
            self.assertEqual(len(regions), 2, expected)
            self.assertEqual(len(candidates), 1, expected)
            self.assertFalse(
                any(
                    region.is_label_candidate
                    for region in regions
                    if region is not candidates[0]
                )
            )

            rectified = rectify_tape(image, candidates[0])
            result = classify_label(rectified.image_bgr, templates)
            self.assertEqual(result.label, expected)
            self.assertTrue(result.accepted)
            self.assertGreaterEqual(result.confidence, 0.999)
            self.assertGreater(result.margin, 0.30)
            observed[expected] = (result.confidence, result.margin)

        self.assertEqual(set(observed), {"A", "B", "C", "D"})

    @unittest.skipUnless(
        all((SESSION_DIR / name).is_file() for name in DEFAULT_SESSION_EXEMPLAR_FILES.values()),
        "captured averaged reconnaissance frames are not present",
    )
    def test_cli_emits_self_describing_provisional_json(self):
        image_path = SESSION_DIR / DEFAULT_SESSION_EXEMPLAR_FILES["A"]
        buffer = io.StringIO()
        with redirect_stdout(buffer):
            status = main(["--image", str(image_path), "--compact"])

        self.assertEqual(status, 0)
        document = json.loads(buffer.getvalue())
        self.assertEqual(document["schema"], SCHEMA)
        self.assertTrue(document["provisional"])
        self.assertFalse(document["fiducial_ring_installed"])
        self.assertFalse(document["angular_truth"])
        self.assertTrue(document["excluded_from_profile_activation"])
        self.assertTrue(document["cannot_update_mesh_or_gcode"])
        self.assertEqual(document["label"], "A")
        self.assertTrue(document["accepted"])
        self.assertEqual(len(document["tape"]["corners_px"]), 4)
        self.assertEqual(len(document["tape"]["center_px"]), 2)
        self.assertIn("orientation_deg", document["tape"])
        self.assertIn("confidence", document)
        self.assertIn("confidence_margin", document)

        # The higher-level analyzer returns the same serializable contract.
        analyzed = analyze_provisional_image(image_path)
        self.assertEqual(analyzed["label"], "A")


if __name__ == "__main__":
    unittest.main()
