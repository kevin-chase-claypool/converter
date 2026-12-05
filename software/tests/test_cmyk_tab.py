"""CMYK separation, screening, layer SVGs, and per-ink cost analysis."""

import hashlib
import dataclasses
import json
import math
import os
import re
import sys
import tempfile
import unittest
import xml.etree.ElementTree as ET
from pathlib import Path
from unittest import mock


os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter


try:
    from PySide6.QtWidgets import QApplication

    HAVE_QT = True
except Exception:  # pragma: no cover - the core tests do not need Qt
    HAVE_QT = False


def svg_groups(root):
    """Return the data-ink groups (the SVG root also ends in 'g')."""
    return [
        element.get("data-ink")
        for element in root.iter()
        if element.tag.split("}")[-1] == "g"
    ]


class SeparationTests(unittest.TestCase):
    def test_white_needs_no_ink(self):
        import numpy as np

        tones = converter.rgb_to_cmyk_tone(np.ones((2, 2, 3), dtype="float32"))
        for channel in converter.CHANNELS:
            self.assertLess(float(tones[channel].max()), 1e-6)

    def test_black_moves_into_k_with_gcr(self):
        import numpy as np

        tones = converter.rgb_to_cmyk_tone(
            np.zeros((1, 1, 3), dtype="float32"), weights=(1, 1, 1, 1)
        )
        self.assertAlmostEqual(float(tones["k"][0, 0]), 1.0, places=5)
        for channel in ("c", "m", "y"):
            self.assertAlmostEqual(float(tones[channel][0, 0]), 0.0, places=5)

    def test_pure_cyan_stays_in_c(self):
        import numpy as np

        pixel = np.array([[[0.0, 1.0, 1.0]]], dtype="float32")
        tones = converter.rgb_to_cmyk_tone(pixel)
        self.assertAlmostEqual(float(tones["c"][0, 0]), 1.0, places=5)
        self.assertAlmostEqual(float(tones["k"][0, 0]), 0.0, places=5)

    def test_gcr_zero_keeps_the_gray_in_cmy(self):
        import numpy as np

        gray = np.full((1, 1, 3), 0.5, dtype="float32")
        tones = converter.rgb_to_cmyk_tone(gray, gcr=0.0, weights=(1, 1, 1, 1))
        self.assertAlmostEqual(float(tones["k"][0, 0]), 0.0, places=5)
        for channel in ("c", "m", "y"):
            self.assertAlmostEqual(float(tones[channel][0, 0]), 0.5, places=5)

    def test_weights_and_gamma_shape_the_ink(self):
        import numpy as np

        gray = np.full((1, 1, 3), 0.5, dtype="float32")
        tones = converter.rgb_to_cmyk_tone(
            gray, gcr=0.0, weights=(0.0, 1.0, 1.0, 1.0), gamma=2.0
        )
        self.assertAlmostEqual(float(tones["c"][0, 0]), 0.0, places=6)
        self.assertAlmostEqual(float(tones["m"][0, 0]), 0.25, places=5)

    def test_k_only_cleanup_replaces_dark_neutral_cmy(self):
        import numpy as np

        rgb = np.array([[[0.08, 0.08, 0.08]]], dtype=np.float32)
        tones = converter.separate_cmyk_composite(
            rgb,
            gcr=0.9,
            weights={"c": 1.15, "m": 0.5, "y": 0.5, "k": 0.55},
            gamma=0.75,
        )
        cleaned = converter.apply_k_only_neutral_shadows(
            rgb,
            tones,
            shadow_threshold=0.70,
            color_tolerance=0.12,
            radius_mm=0.01,
            mm_per_pixel=1.0,
        )

        self.assertLess(float(cleaned["c"].max()), 0.01)
        self.assertLess(float(cleaned["m"].max()), 0.01)
        self.assertLess(float(cleaned["y"].max()), 0.01)
        self.assertGreater(float(cleaned["k"].max()), float(tones["k"].max()))
        luminance_weights = np.array([0.299, 0.587, 0.114])
        original_luminance = (
            converter.multiply_composite_rgb(tones) @ luminance_weights
        ).item()
        cleaned_luminance = (
            converter.multiply_composite_rgb(cleaned) @ luminance_weights
        ).item()
        self.assertLess(
            abs(cleaned_luminance - original_luminance),
            0.002,
        )

    def test_k_only_cleanup_preserves_saturated_dark_and_light_neutral(self):
        import numpy as np

        rgb = np.array(
            [
                [[0.18, 0.03, 0.02]],
                [[0.70, 0.70, 0.70]],
            ],
            dtype=np.float32,
        )
        tones = converter.separate_cmyk_composite(
            rgb,
            gcr=0.9,
            weights={"c": 1.15, "m": 0.5, "y": 0.5, "k": 0.55},
            gamma=0.75,
        )
        cleaned = converter.apply_k_only_neutral_shadows(
            rgb,
            tones,
            shadow_threshold=0.70,
            color_tolerance=0.12,
            radius_mm=0.01,
            mm_per_pixel=1.0,
        )

        self.assertGreater(
            float(cleaned["m"][0, 0]),
            float(tones["m"][0, 0]) * 0.70,
        )
        for channel in converter.CHANNELS:
            self.assertLess(
                abs(
                    float(cleaned[channel][1, 0])
                    - float(tones[channel][1, 0])
                ),
                0.001,
            )


class ScreeningTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        import numpy as np

        cls.np = np

    def geometry(self, width=100.0, height=100.0):
        return {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": width,
            "height_mm": height,
            "pixels_w": 32,
            "pixels_h": 32,
        }

    def test_halftone_marks_follow_tone(self):
        white = self.np.zeros((32, 32), dtype="float32")
        self.assertEqual(
            converter.screen_channel(white, self.geometry(), spacing_mm=4.0), []
        )
        gray = self.np.full((32, 32), 0.6, dtype="float32")
        marks = converter.screen_channel(
            gray, self.geometry(), spacing_mm=4.0, solid=False
        )
        self.assertGreater(len(marks), 100)
        self.assertEqual(len(marks[0]), 9)  # closed 8-step circle
        solid = converter.screen_channel(gray, self.geometry(), spacing_mm=4.0)
        self.assertEqual(len(solid), len(marks))
        self.assertEqual(len(solid[0]), 15)  # 14-step spiral reads as a dot

    def test_auto_levels_stretch_a_low_key_image(self):
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-levels-")
        self.addCleanup(lambda: __import__("shutil").rmtree(folder, ignore_errors=True))
        path = str(Path(folder) / "lowkey.png")
        image = Image.new("L", (32, 32))
        for x in range(32):
            for y in range(32):
                image.putpixel((x, y), 90 + (x * 40) // 31)
        image.save(path)
        plain, _ = converter.prepare_image_tones(
            path, 80, 80, margin_mm=4, resolution_px=64, auto_levels=False
        )
        stretched, _ = converter.prepare_image_tones(
            path, 80, 80, margin_mm=4, resolution_px=64, auto_levels=True
        )
        plain_range = float(plain["k"].max() - plain["k"].min())
        stretched_range = float(stretched["k"].max() - stretched["k"].min())
        self.assertGreater(stretched_range, plain_range + 0.3)

    def test_depth_field_uses_scene_luminance_not_ink_coverage(self):
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-depth-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = str(Path(folder) / "colour.png")
        image = Image.new("RGB", (16, 16))
        for x in range(16):
            red = round(255 * x / 15)
            for y in range(16):
                image.putpixel((x, y), (red, 128, 0))
        image.save(path)
        tones, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=32,
            auto_levels=False,
            gcr=0.0,
            weights=(1, 1, 1, 1),
        )
        import numpy as np

        # Composite-aware separation couples the magenta plate to the cyan
        # needed to darken red, so the green ink no longer stays perfectly
        # flat for a red ramp. The depth field must still be a separate
        # scene-luminance field, not an alias of an ink plate.
        self.assertFalse(np.allclose(tones["depth"], tones["m"], atol=1e-5))
        self.assertGreater(
            float(tones["depth"].max() - tones["depth"].min()),
            0.25,
        )

    def test_contrast_200_does_not_clip_tone_endpoints(self):
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-contrast-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = str(Path(folder) / "ramp.png")
        image = Image.new("L", (16, 16))
        for x in range(16):
            value = int(64 + x * 127 / 15)
            for y in range(16):
                image.putpixel((x, y), value)
        image.save(path)
        tones, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=64,
            auto_levels=False,
            contrast=2.0,
            gcr=1.0,
            weights=(1, 1, 1, 1),
        )
        k = tones["k"]
        # The old hard-clip contrast mapped 0.25/0.75 to pure white/black.
        self.assertGreater(float(k.min()), 0.05)
        self.assertLess(float(k.max()), 0.95)

    def test_brightness_lifts_mid_tone_ink(self):
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-brightness-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = str(Path(folder) / "gray.png")
        image = Image.new("RGB", (16, 16), (77, 77, 77))
        image.save(path)
        base, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=32,
            auto_levels=False,
            gcr=1.0,
            weights=(1, 1, 1, 1),
        )
        lifted, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=32,
            auto_levels=False,
            gcr=1.0,
            weights=(1, 1, 1, 1),
            brightness=130.0,
        )
        # 130 % brightness keeps the black point but lays less ink.
        self.assertLess(float(lifted["k"].mean()), float(base["k"].mean()) - 0.05)

    def test_sharpening_restores_a_soft_edge_without_shifting_the_mean(self):
        import numpy as np
        from PIL import Image, ImageFilter

        folder = tempfile.mkdtemp(prefix="cmyk-sharpen-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = str(Path(folder) / "soft-edge.png")
        values = np.zeros((64, 64), dtype=np.uint8)
        values[:, 32:] = 180
        soft = np.asarray(
            Image.fromarray(values).filter(ImageFilter.GaussianBlur(2.0))
        )
        Image.fromarray(np.stack([soft] * 3, axis=2)).save(path)
        plain, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=64,
            auto_levels=False,
            gcr=0.0,
            weights=(1, 1, 1, 1),
        )
        sharpened, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=64,
            auto_levels=False,
            gcr=0.0,
            weights=(1, 1, 1, 1),
            sharpen_pct=100.0,
            sharpen_radius_mm=2.0,
        )
        def composite_luminance(tones):
            rendered = converter.multiply_composite_rgb(
                {channel: tones[channel] for channel in converter.CHANNELS}
            )
            return rendered.mean(axis=2)

        plain_luminance = composite_luminance(plain)
        sharpened_luminance = composite_luminance(sharpened)
        plain_gradient = float(np.abs(np.diff(plain_luminance, axis=1)).max())
        sharp_gradient = float(
            np.abs(np.diff(sharpened_luminance, axis=1)).max()
        )
        self.assertGreater(sharp_gradient, plain_gradient * 1.2)
        self.assertLess(
            abs(
                float(sharpened_luminance.mean())
                - float(plain_luminance.mean())
            ),
            0.01,
        )

    def test_ink_processing_does_not_flatten_wave_depth(self):
        import numpy as np
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-depth-processing-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = str(Path(folder) / "gradient.png")
        ramp = np.tile(np.linspace(20, 235, 64, dtype="uint8"), (64, 1))
        Image.fromarray(np.stack([ramp] * 3, axis=2)).save(path)
        neutral, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=64,
            auto_levels=False,
            gcr=1.0,
            weights=(1, 1, 1, 1),
        )
        processed, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=64,
            auto_levels=False,
            saturation=1.25,
            contrast=2.5,
            brightness=40.0,
            gcr=0.99,
            weights=(1, 1, 1, 1),
            gamma=3.0,
        )
        np.testing.assert_allclose(
            processed["depth"],
            neutral["depth"],
            atol=1e-6,
            err_msg="ink density controls must not saturate scene depth",
        )

    def test_auto_photo_settings_fit_dark_and_bright_images(self):
        import numpy as np
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-auto-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        rng = np.random.default_rng(7)

        def save(name, values):
            path = str(Path(folder) / name)
            Image.fromarray(np.stack([values] * 3, axis=2)).save(path)
            return path

        dark_values = (12 + rng.random((64, 64)) * 22).astype("uint8")
        dark_values[10:22, 10:22] = 190
        dark_values[40:55, 35:50] = 150
        bright_values = (150 + rng.random((64, 64)) * 70).astype("uint8")
        dark = converter.auto_photo_settings(save("dark.png", dark_values))
        bright = converter.auto_photo_settings(
            save("bright.png", bright_values)
        )
        self.assertTrue(dark["auto_levels"])
        # A dark scene still needs the full lift so its structure sits in the
        # visible mid tones; the tone term trades a little gamma away to keep
        # the print's mean inside the printable window. A bright image needs
        # no lift and prints at its own tone.
        self.assertGreaterEqual(dark["brightness"], 160)
        self.assertGreaterEqual(dark["gamma"], 1.4)
        self.assertLessEqual(bright["brightness"], 140)
        self.assertLessEqual(bright["gamma"], 1.05)
        self.assertEqual(
            dark, converter.auto_photo_settings(save("dark2.png", dark_values))
        )

    def test_auto_photo_settings_match_the_printed_tone_to_the_photo(self):
        import numpy as np
        from PIL import Image
        from converter_core import cmyk as cmyk_module

        folder = tempfile.mkdtemp(prefix="cmyk-auto-tone-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        rng = np.random.default_rng(11)
        # A bright, low-contrast field with soft structure - a stand-in for a
        # portrait, where the detail-only search used to lift the print a stop
        # lighter than the photo and wash the skin out.
        values = (150 + rng.random((64, 64)) * 70).astype("uint8")
        path = str(Path(folder) / "portrait.png")
        Image.fromarray(np.stack([values] * 3, axis=2)).save(path)
        chosen = converter.auto_photo_settings(path)

        rgb = np.asarray(Image.open(path).convert("RGB"), dtype="float32") / 255.0
        luminance = rgb @ np.array([0.299, 0.587, 0.114], dtype="float32")
        low, high = np.percentile(luminance, [1.0, 99.0])
        stretched = np.clip(
            (luminance - low) / max(high - low, 1e-3), 0.0, 1.0
        )
        contrasted = cmyk_module._soft_contrast(
            stretched, chosen["contrast"] / 100.0
        )
        lifted = np.power(
            contrasted, 100.0 / max(1.0, chosen["brightness"])
        )
        printed = 1.0 - np.power(1.0 - lifted, chosen["gamma"])
        # The search now aims the print's mean tone at the photo's instead of
        # chasing detail energy wherever it leads.
        self.assertLess(
            abs(float(printed.mean()) - float(stretched.mean())), 0.03
        )

    def test_auto_photo_settings_compensate_a_sparse_screen(self):
        import numpy as np
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-auto-screen-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        rng = np.random.default_rng(11)
        values = (150 + rng.random((64, 64)) * 70).astype("uint8")
        path = str(Path(folder) / "portrait.png")
        Image.fromarray(np.stack([values] * 3, axis=2)).save(path)
        plain = converter.auto_photo_settings(path)
        sparse = converter.auto_photo_settings(
            path, pen_width_mm=0.30, effective_pitch_mm=0.31
        )
        fine = converter.auto_photo_settings(
            path, pen_width_mm=0.30, effective_pitch_mm=0.10
        )
        # Rows one pen width apart only ink about a fifth of a light tone, so
        # the search has to ask for a darker chain than the tone model alone.
        self.assertLess(sparse["gamma"], plain["gamma"])
        self.assertLessEqual(sparse["brightness"], plain["brightness"])
        # A screen finer than the pen over-inks the same tone and needs less.
        self.assertGreater(fine["gamma"], sparse["gamma"])
        self.assertGreaterEqual(fine["brightness"], sparse["brightness"])

    def test_auto_photo_settings_add_contrast_when_it_helps_detail(self):
        import numpy as np
        from PIL import Image, ImageFilter

        folder = tempfile.mkdtemp(prefix="cmyk-auto-mid-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        rng = np.random.default_rng(3)
        values = (96 + rng.random((64, 64)) * 64).astype("uint8")
        values = np.asarray(
            Image.fromarray(values).filter(ImageFilter.GaussianBlur(1.5))
        )
        path = str(Path(folder) / "mid.png")
        Image.fromarray(np.stack([values] * 3, axis=2)).save(path)
        mid = converter.auto_photo_settings(path)
        # A mid-key texture has its detail energy where the soft S-curve
        # steepens, so the search chooses real contrast there.
        self.assertGreaterEqual(mid["contrast"], 180)

    def test_wave_auto_preserves_a_normal_photo_exposure(self):
        import numpy as np
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-wave-auto-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        yy, xx = np.mgrid[0:96, 0:128]
        image = np.empty((96, 128, 3), dtype="float32")
        image[:55] = (0.62, 0.73, 0.82)
        image[:55, 55:100] = (0.92, 0.75, 0.52)
        image[55:] = (0.20, 0.28, 0.16)
        image[55:, 18:45] = (0.62, 0.18, 0.12)
        image[55:, 82:115] = (0.48, 0.12, 0.09)
        image += (xx[..., None] / 127.0 - 0.5) * 0.06
        image = np.clip(image * 255.0, 0.0, 255.0).astype("uint8")
        path = str(Path(folder) / "landscape.png")
        Image.fromarray(image).save(path)

        values = converter.auto_photo_settings(
            path,
            pen_width_mm=0.8,
            effective_pitch_mm=1.92,
            style="waves_even",
            dot_pitch_mm=0.8,
        )

        self.assertTrue(values["auto_levels"])
        self.assertGreaterEqual(values["brightness"], 100)
        self.assertLessEqual(values["brightness"], 160)
        self.assertGreaterEqual(values["contrast"], 100)
        self.assertLessEqual(values["contrast"], 160)
        self.assertGreaterEqual(values["saturation"], 90)
        self.assertLessEqual(values["saturation"], 110)
        self.assertGreaterEqual(values["gcr"], 0)
        self.assertLessEqual(values["gcr"], 70)
        self.assertGreaterEqual(values["gamma"], 0.85)
        self.assertLessEqual(values["gamma"], 1.40)
        self.assertEqual(values["sharpen_pct"], 100.0)
        self.assertEqual(values["sharpen_radius_mm"], 1.5)
        self.assertGreater(values["dot_pitch_mm"], 0.8)

    def test_auto_photo_settings_keep_colour_on_vivid_images(self):
        import numpy as np
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-auto-colour-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        # Vivid purple/green vertical stripes against a vivid background.
        vivid = np.zeros((64, 64, 3), dtype="uint8")
        vivid[:, :, :] = (130, 110, 200)
        vivid[:, ::8, :] = (60, 170, 70)
        vivid_path = str(Path(folder) / "vivid.png")
        Image.fromarray(vivid).save(vivid_path)
        gray_path = str(Path(folder) / "gray.png")
        Image.new("RGB", (64, 64), (128, 128, 128)).save(gray_path)
        vivid_values = converter.auto_photo_settings(vivid_path)
        gray_values = converter.auto_photo_settings(gray_path)
        # Colourful subjects get more CMY retention (lower GCR) and a lower
        # saturation boost than neutral ones.
        self.assertLess(vivid_values["gcr"], gray_values["gcr"])
        self.assertLessEqual(
            vivid_values["saturation"], gray_values["saturation"]
        )
        self.assertGreaterEqual(vivid_values["saturation"], 110)

    def test_contrast_300_keeps_smooth_shoulders(self):
        from PIL import Image

        folder = tempfile.mkdtemp(prefix="cmyk-contrast300-")
        self.addCleanup(
            lambda: __import__("shutil").rmtree(folder, ignore_errors=True)
        )
        path = str(Path(folder) / "ramp.png")
        image = Image.new("L", (16, 16))
        for x in range(16):
            value = int(64 + x * 127 / 15)
            for y in range(16):
                image.putpixel((x, y), value)
        image.save(path)
        tones, _ = converter.prepare_image_tones(
            path,
            80,
            80,
            margin_mm=4,
            resolution_px=64,
            auto_levels=False,
            contrast=3.0,
            gcr=1.0,
            weights=(1, 1, 1, 1),
        )
        k = tones["k"]
        # Contrast 300 steepens the soft curve past the old 200 % ceiling
        # (a wider spread than contrast 2.0) yet keeps the shoulders finite.
        self.assertGreater(float(k.max()) - float(k.min()), 0.85)
        self.assertLess(float(k.max()), 0.99)
        self.assertGreater(float(k.min()), 0.01)

    def test_mark_cap_grows_the_pitch(self):
        dark = self.np.full((32, 32), 0.9, dtype="float32")
        marks = converter.screen_channel(
            dark, self.geometry(), spacing_mm=1.0, max_marks=300
        )
        self.assertLessEqual(len(marks), 360)
        self.assertGreater(len(marks), 100)

    def test_stipple_style_drops_marks_on_paper(self):
        half = self.np.full((32, 32), 0.5, dtype="float32")
        stipple = converter.screen_channel(
            half, self.geometry(), style="stipple", spacing_mm=5.0, seed=3
        )
        blank = converter.screen_channel(
            self.np.zeros((32, 32), dtype="float32"),
            self.geometry(),
            style="stipple",
            spacing_mm=5.0,
            seed=3,
        )
        self.assertEqual(blank, [])
        self.assertGreater(len(stipple), 20)

    def test_line_screen_breaks_in_white(self):
        dark = self.np.full((32, 32), 0.7, dtype="float32")
        lines = converter.screen_channel(
            dark, self.geometry(), style="lines", spacing_mm=4.0
        )
        self.assertGreater(len(lines), 5)
        self.assertTrue(all(len(line) > 2 for line in lines))
        self.assertEqual(
            converter.screen_channel(
                self.np.zeros((32, 32), dtype="float32"),
                self.geometry(),
                style="lines",
                spacing_mm=4.0,
            ),
            [],
        )

    def test_rectilinear_joins_rows_and_breaks_over_blank(self):
        dark = self.np.full((32, 32), 0.8, dtype="float32")
        lines = converter.screen_channel(
            dark, self.geometry(), style="lines", spacing_mm=4.0
        )
        joined = converter.screen_channel(
            dark, self.geometry(), style="rectilinear", spacing_mm=4.0
        )
        self.assertEqual(len(joined), 1)
        self.assertGreater(len(joined[0]), len(lines[0]))
        self.assertLess(len(joined), len(lines))
        band = self.np.full((32, 32), 0.8, dtype="float32")
        band[12:20, :] = 0.0
        split = converter.screen_channel(
            band, self.geometry(), style="rectilinear", spacing_mm=4.0
        )
        self.assertGreaterEqual(len(split), 2)

    def test_rectilinear_chains_photo_like_tone(self):
        yy, xx = self.np.mgrid[0:64, 0:64]
        tone = (
            0.15
            + 0.6
            * (self.np.sin(xx / 7.0) * self.np.cos(yy / 9.0) * 0.5 + 0.5)
        ).astype("float32")
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 100.0,
            "height_mm": 100.0,
            "pixels_w": 64,
            "pixels_h": 64,
        }
        lines = converter.screen_channel(
            tone, geometry, style="lines", spacing_mm=2.0
        )
        chains = converter.screen_channel(
            tone, geometry, style="rectilinear", spacing_mm=2.0
        )
        self.assertLess(len(chains), len(lines) * 0.5)
        self.assertGreater(
            max(len(chain) for chain in chains),
            max(len(line) for line in lines) * 5,
        )

    def test_rectilinear_stretches_light_tone_spacing(self):
        light = self.np.full((32, 32), 0.2, dtype="float32")
        lines = converter.screen_channel(
            light, self.geometry(), style="lines", spacing_mm=4.0
        )
        rect = converter.screen_channel(
            light, self.geometry(), style="rectilinear", spacing_mm=4.0
        )
        # The rectilinear screen opens the pitch much further in light tones
        # (6x vs 2x), so a 20% field keeps open paper instead of hatching it.
        self.assertLess(len(rect), len(lines) * 0.7)

    def test_rectilinear_eases_the_row_pitch_across_a_tone_edge(self):
        from converter_core import cmyk as cmyk_module

        # Paper above 60 mm, a 0.35 tone below it. The first inked row used to
        # drop the pitch in one step, which reads as banding where the subject
        # meets the background.
        def darkness(_x, y):
            return 0.0 if y < 60.0 else 0.35

        runs = cmyk_module._line_runs(
            darkness,
            (0.0, 0.0, 120.0, 120.0),
            0.0,
            1.0,
            cmyk_module.INK_FLOOR,
            adaptive=True,
            connect=True,
            light_stretch=6.0,
        )
        rows = sorted({round(point[1], 3) for run in runs for point in run})
        gaps = [
            second - first
            for first, second in zip(rows, rows[1:])
            if second - first > 0.01
        ]
        jumps = [
            max(first, second) / max(min(first, second), 1e-6)
            for first, second in zip(gaps, gaps[1:])
        ]
        self.assertGreaterEqual(len(gaps), 5)
        self.assertLess(max(jumps), 1.25)

    def test_crosshatch_levels_and_overdraw(self):
        dark = self.np.full((32, 32), 0.8, dtype="float32")
        two = converter.screen_channel(
            dark, self.geometry(), style="crosshatch", spacing_mm=4.0, levels=2
        )
        four = converter.screen_channel(
            dark, self.geometry(), style="crosshatch", spacing_mm=4.0, levels=4
        )
        self.assertGreater(len(four), len(two))
        doubled = converter.screen_channel(
            dark,
            self.geometry(),
            style="crosshatch",
            spacing_mm=4.0,
            levels=4,
            overdraw=2,
        )
        self.assertEqual(len(doubled), 2 * len(four))

    def test_crosshatch_connects_rows_with_bounded_bridges(self):
        dark = self.np.full((32, 32), 0.9, dtype="float32")
        four = converter.screen_channel(
            dark,
            self.geometry(),
            style="crosshatch",
            spacing_mm=1.2,
            levels=4,
        )

        # Four levels produce three hatch families. In a continuous dark
        # region, each family is one serpentine pen-down chain.
        self.assertEqual(len(four), 3)

        marks = converter.screen_channel(
            dark,
            self.geometry(),
            style="crosshatch",
            spacing_mm=1.2,
            levels=8,
        )
        self.assertLess(len(marks), 200)
        longest = max(
            math.hypot(x1 - x0, y1 - y0)
            for mark in marks
            for (x0, y0), (x1, y1) in zip(mark, mark[1:])
        )
        self.assertLessEqual(longest, 2.4 + 1e-6)

    def test_crosshatch_supports_more_than_four_families(self):
        dark = self.np.full((32, 32), 0.9, dtype="float32")
        six = converter.screen_channel(
            dark, self.geometry(), style="crosshatch", spacing_mm=4.0, levels=6
        )
        nine = converter.screen_channel(
            dark, self.geometry(), style="crosshatch", spacing_mm=4.0, levels=9
        )
        self.assertGreater(len(nine), len(six))

    def test_wave_gyroid_and_tsp_styles(self):
        dark = self.np.full((32, 32), 0.6, dtype="float32")
        waves = converter.screen_channel(
            dark,
            self.geometry(),
            style="waves",
            spacing_mm=4.0,
            allow_variable_wave_spacing=True,
        )
        self.assertGreater(len(waves), 3)
        gyroid = converter.screen_channel(
            dark, self.geometry(), style="gyroid", spacing_mm=4.0
        )
        self.assertGreater(len(gyroid), 3)
        tsp = converter.screen_channel(
            dark, self.geometry(), style="tsp", spacing_mm=4.0, seed=1
        )
        self.assertEqual(len(tsp), 1)
        self.assertGreater(len(tsp[0]), 10)

    def test_wave_rows_keep_bounded_spacing_across_row_tone_changes(self):
        spacing = 4.0
        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        page_mm = 64
        pixels_per_mm = 4
        pixel_count = page_mm * pixels_per_mm
        yy, xx = self.np.mgrid[0:pixel_count, 0:pixel_count]
        yy_mm = yy / pixels_per_mm
        xx_mm = xx / pixels_per_mm
        for angle_deg in converter.SCREEN_ANGLES_DEG.values():
            with self.subTest(angle_deg=angle_deg):
                radians = math.radians(angle_deg)
                local_normal = (
                    xx_mm * math.sin(radians) + yy_mm * math.cos(radians)
                )
                tone = (
                    0.7
                    + 0.3
                    * self.np.sin(
                        2.0 * self.np.pi * local_normal / (2.0 * spacing)
                    )
                ).astype("float32")
                waves = converter.screen_channel(
                    tone,
                    {
                        "off_x": 0.0,
                        "off_y": 0.0,
                        "width_mm": float(page_mm),
                        "height_mm": float(page_mm),
                        "pixels_w": pixel_count,
                        "pixels_h": pixel_count,
                    },
                    style="waves",
                    allow_variable_wave_spacing=True,
                    spacing_mm=spacing,
                    angle_deg=angle_deg,
                )
                local_rows = []
                for points in waves:
                    local_rows.append(
                        [
                            (
                                x * math.cos(radians) + y * math.sin(radians),
                                -x * math.sin(radians) + y * math.cos(radians),
                            )
                            for x, y in points
                        ]
                    )

                x_min = min(
                    point[0] for points in local_rows for point in points
                )
                sample_xs = [
                    x_min + spacing / 2.0 + index * 2.0 * spacing
                    for index in range(8)
                ]
                sample_x = max(
                    sample_xs,
                    key=lambda candidate: sum(
                        min(point[0] for point in row)
                        <= candidate
                        <= max(point[0] for point in row)
                        for row in local_rows
                    ),
                )
                # One quarter wavelength is where tone-driven amplitude has
                # its strongest effect on the visible gap between rows.
                ys = sorted(
                    value
                    for points in local_rows
                    if (value := value_at_x(points, sample_x)) is not None
                )
                # End rows have a one-sided tone window; guard the field.
                ys = ys[2:-2]
                gaps = [
                    second - first
                    for first, second in zip(ys, ys[1:])
                    if 0.1 <= second - first <= 2.0 * spacing
                ]
                self.assertGreaterEqual(len(gaps), 10)
                self.assertGreater(min(gaps), 0.85 * spacing)
                self.assertLess(max(gaps), 1.15 * spacing)
                self.assertLess(max(gaps) - min(gaps), 0.3 * spacing)

    def test_wave_rows_vary_depth_but_stay_bounded_on_a_vertical_gradient(self):
        spacing = 4.0
        yy, _xx = self.np.mgrid[0:64, 0:64]
        tone = (0.2 + 0.6 * yy / 63.0).astype("float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
        )

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        amplitudes = []
        for points in waves:
            baseline = value_at_x(points, 0.0)
            crest = value_at_x(points, spacing / 2.0)
            if baseline is not None and crest is not None:
                amplitudes.append((baseline, crest - baseline))
        amplitudes.sort()
        self.assertGreaterEqual(len(amplitudes), 10)
        wave_amplitudes = [amplitude for _baseline, amplitude in amplitudes]
        self.assertGreater(
            max(wave_amplitudes) - min(wave_amplitudes),
            spacing * 0.12,
            "vertical tone must create visible depth",
        )
        self.assertLess(
            max(wave_amplitudes) - min(wave_amplitudes),
            spacing * 0.35,
            "depth variation must stay within the bounded row envelope",
        )

    def test_wave_rows_restore_vertical_tone_depth_without_crossing(self):
        spacing = 4.0
        yy, _xx = self.np.mgrid[0:64, 0:64]
        tone = (0.1 + 0.8 * yy / 63.0).astype("float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
        )

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        amplitudes = []
        crest_y = []
        for points in waves:
            baseline = value_at_x(points, 0.0)
            crest = value_at_x(points, spacing / 2.0)
            if baseline is not None and crest is not None:
                amplitudes.append(abs(crest - baseline))
                crest_y.append(crest)

        self.assertGreaterEqual(len(amplitudes), 12)
        self.assertGreater(
            max(amplitudes) - min(amplitudes),
            spacing * 0.2,
            "vertical image tone must still create visible wave depth",
        )
        gaps = sorted(
            second - first for first, second in zip(crest_y, crest_y[1:])
        )
        self.assertGreater(min(gaps), 0.75 * spacing)
        self.assertLess(max(gaps), 1.25 * spacing)

    def test_wave_depth_can_follow_a_separate_luminance_field(self):
        spacing = 4.0
        yy, _xx = self.np.mgrid[0:64, 0:64]
        ink_mask = self.np.ones((64, 64), dtype="float32")
        depth_tone = (0.1 + 0.8 * yy / 63.0).astype("float32")
        waves = converter.screen_channel(
            ink_mask,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
            depth_tone=depth_tone,
        )

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        amplitudes = []
        for points in waves:
            baseline = value_at_x(points, 0.0)
            crest = value_at_x(points, spacing / 2.0)
            if baseline is not None and crest is not None:
                amplitudes.append(abs(crest - baseline))
        self.assertGreaterEqual(len(amplitudes), 12)
        self.assertGreater(
            max(amplitudes) - min(amplitudes),
            spacing * 0.2,
            "wave depth should follow scene luminance even where one ink "
            "channel is uniformly saturated",
        )

    def test_depth_wave_keeps_near_full_pitch_amplitude_at_full_tone(self):
        spacing = 4.0
        tone = self.np.ones((128, 128), dtype="float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 128,
                "pixels_h": 128,
            },
            style="waves_zero",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
            pen_diameter_mm=0.8,
            depth_tone=tone,
        )
        ranges = [
            max(y for _x, y in points) - min(y for _x, y in points)
            for points in waves
            if len(points) > 100
        ]
        self.assertGreater(min(ranges), spacing * 0.95)

    def test_depth_wave_shares_phase_while_amplitude_follows_tone(self):
        spacing = 4.0
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 64.0,
            "height_mm": 64.0,
            "pixels_w": 64,
            "pixels_h": 64,
        }
        tone = self.np.ones((64, 64), dtype="float32")
        yy, _xx = self.np.mgrid[0:64, 0:64]
        depth = (0.25 + 0.7 * yy / 63.0).astype("float32")
        rows = converter.screen_channel(
            tone,
            geometry,
            style="waves_zero",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
            pen_diameter_mm=0.8,
            depth_tone=depth,
        )
        rows = [points for points in rows if len(points) > 100]
        peaks = []
        ranges = []
        for points in rows:
            ys = [y for _x, y in points]
            ranges.append(max(ys) - min(ys))
            first_half = [point for point in points if point[0] <= spacing]
            peaks.append(max(first_half, key=lambda point: point[1])[0])
        self.assertLess(max(peaks) - min(peaks), 0.2)
        self.assertGreater(max(ranges), min(ranges) * 1.8)

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        ys = sorted(
            value
            for points in rows
            if (value := value_at_x(points, spacing * 0.5)) is not None
        )
        gaps = [second - first for first, second in zip(ys, ys[1:])]
        self.assertGreater(
            max(gaps) - min(gaps),
            spacing * 0.02,
            "phase-locked depth keeps crest phase, not exact row pitch",
        )

    def test_depth_wave_scales_amplitude_not_frequency_across_pitches(self):
        size = 128
        yy, _xx = self.np.mgrid[0:size, 0:size]
        tone = self.np.ones((size, size), dtype="float32")
        depth = self.np.where(
            yy < size * 0.42,
            0.12,
            0.92,
        ).astype("float32")
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": float(size),
            "height_mm": float(size),
            "pixels_w": size,
            "pixels_h": size,
        }

        def crossings(points):
            baseline = points[0][1]
            signs = [1 if y > baseline else -1 for _x, y in points]
            return sum(
                first != second for first, second in zip(signs, signs[1:])
            )

        for spacing in (2.80, 3.36, 4.20):
            with self.subTest(spacing=spacing):
                waves = converter.screen_channel(
                    tone,
                    geometry,
                    style="waves_zero",
                    allow_variable_wave_spacing=True,
                    spacing_mm=spacing,
                    pen_diameter_mm=0.8,
                    depth_tone=depth,
                )
                rows = sorted(
                    (points for points in waves if len(points) > 100),
                    key=lambda points: sum(y for _x, y in points)
                    / len(points),
                )
                self.assertGreaterEqual(len(rows), 20)
                light_count = crossings(rows[1])
                dark_count = crossings(rows[-2])
                self.assertLessEqual(
                    abs(dark_count - light_count),
                    1,
                    "depth must change amplitude without changing row frequency",
                )
                light_range = max(y for _x, y in rows[1]) - min(
                    y for _x, y in rows[1]
                )
                dark_range = max(y for _x, y in rows[-2]) - min(
                    y for _x, y in rows[-2]
                )
                self.assertGreater(
                    dark_range,
                    light_range * 2.0,
                    "darker scene areas must retain visibly deeper waves",
                )

    def test_phase_locked_depth_clearance_scales_at_all_angles_and_pitches(
        self,
    ):
        import converter_core.cmyk as cmyk_core

        page_mm = 64.0
        pixels_per_mm = 4
        pixel_count = int(page_mm * pixels_per_mm)
        yy, xx = self.np.mgrid[0:pixel_count, 0:pixel_count]
        yy_mm = yy / pixels_per_mm
        xx_mm = xx / pixels_per_mm
        tone = self.np.ones((pixel_count, pixel_count), dtype="float32")
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": page_mm,
            "height_mm": page_mm,
            "pixels_w": pixel_count,
            "pixels_h": pixel_count,
        }

        def value_at_x(points, x_value):
            lo, hi = 0, len(points) - 1
            while lo < hi:
                middle = (lo + hi) // 2
                if points[middle][0] < x_value:
                    lo = middle + 1
                else:
                    hi = middle
            if lo == 0:
                return points[0][1] if points[0][0] == x_value else None
            first, second = points[lo - 1], points[lo]
            if first[0] <= x_value <= second[0]:
                fraction = (x_value - first[0]) / max(
                    second[0] - first[0], 1e-9
                )
                return first[1] + fraction * (second[1] - first[1])
            return None

        minimum_clearance = 0.8 + converter.WAVE_MIN_EDGE_GAP_MM
        for spacing in (2.80, 3.36, 4.20):
            for angle_deg in converter.SCREEN_ANGLES_DEG.values():
                with self.subTest(spacing=spacing, angle_deg=angle_deg):
                    radians = math.radians(angle_deg)
                    local_normal = (
                        xx_mm * math.sin(radians)
                        + yy_mm * math.cos(radians)
                    )
                    depth = (
                        0.08
                        + 0.84
                        * (
                            0.5
                            + 0.5
                            * self.np.sin(
                                2.0
                                * self.np.pi
                                * local_normal
                                / (3.0 * spacing)
                            )
                        )
                    ).astype("float32")
                    waves = converter.screen_channel(
                        tone,
                        geometry,
                        style="waves_zero",
                        allow_variable_wave_spacing=True,
                        spacing_mm=spacing,
                        angle_deg=angle_deg,
                        pen_diameter_mm=0.8,
                        depth_tone=depth,
                    )
                    local_rows = [
                        [
                            (
                                x * math.cos(radians)
                                + y * math.sin(radians),
                                -x * math.sin(radians)
                                + y * math.cos(radians),
                            )
                            for x, y in points
                        ]
                        for points in waves
                    ]
                    local_rows.sort(
                        key=lambda points: sum(y for _x, y in points)
                        / len(points)
                    )
                    self.assertGreaterEqual(len(local_rows), 12)
                    for first, second in zip(
                        local_rows,
                        local_rows[1:],
                    ):
                        self.assertTrue(
                            cmyk_core._polyline_pair_is_clear(
                                cmyk_core._polyline_segments(first),
                                cmyk_core._polyline_segments(second),
                                minimum_clearance,
                            )
                        )

    def test_phase_locked_pitch_below_pen_envelope_fails_explicitly(self):
        tone = self.np.ones((64, 64), dtype="float32")
        with self.assertRaisesRegex(
            ValueError,
            "effective pitch is smaller than the pen width plus edge gap",
        ):
            converter.screen_channel(
                tone,
                {
                    "off_x": 0.0,
                    "off_y": 0.0,
                    "width_mm": 64.0,
                    "height_mm": 64.0,
                    "pixels_w": 64,
                    "pixels_h": 64,
                },
                style="waves_zero",
                allow_variable_wave_spacing=True,
                spacing_mm=0.8,
                pen_diameter_mm=0.8,
            )

    def test_depth_wave_keeps_row_variation_within_exact_clearance(self):
        spacing = 4.0
        yy, xx = self.np.mgrid[0:64, 0:64]
        tone = self.np.full((64, 64), 0.82, dtype="float32")
        depth = (
            0.1
            + 0.8 * yy / 63.0
            + 0.1 * self.np.sin(2.0 * self.np.pi * xx / 19.0)
        ).astype("float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves_zero",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
            depth_tone=depth,
        )

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        for sample_x in (2.0, 10.0, 18.0, 26.0, 34.0, 42.0):
            with self.subTest(sample_x=sample_x):
                ys = sorted(
                    value
                    for points in waves
                    if (value := value_at_x(points, sample_x)) is not None
                )
                gaps = [
                    second - first
                    for first, second in zip(ys, ys[1:])
                    if 2.0 < second - first < 6.0
                ]
                self.assertGreaterEqual(len(gaps), 10)
                self.assertGreaterEqual(
                    min(gaps),
                    converter.WAVE_MIN_EDGE_GAP_MM
                    + 0.8
                    - 1e-6,
                )
                self.assertGreater(
                    max(gaps) - min(gaps),
                    0.05,
                    "row-specific waveform depth must survive the clearance "
                    "envelope",
                )

    def test_phase_locked_depth_preserves_untouched_rows(self):
        size = 128
        spacing = 2.8
        tone = self.np.ones((size, size), dtype="float32")
        depth = self.np.full((size, size), 0.80, dtype="float32")
        disturbed = depth.copy()
        # One short, steep tonal patch must not flatten unrelated rows across
        # the page. The old global safety scale reacted to this patch as if
        # every row contained the same maximum slope.
        disturbed[40:52, 60:64] = 0.10
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 64.0,
            "height_mm": 64.0,
            "pixels_w": size,
            "pixels_h": size,
        }

        def vertical_ranges(depth_tone):
            waves = converter.screen_channel(
                tone,
                geometry,
                style="waves_zero",
                allow_variable_wave_spacing=True,
                spacing_mm=spacing,
                pen_diameter_mm=0.8,
                depth_tone=depth_tone,
            )
            rows = sorted(
                waves,
                key=lambda points: sum(y for _x, y in points)
                / len(points),
            )
            return [
                max(y for _x, y in points)
                - min(y for _x, y in points)
                for points in rows
            ]

        uniform_ranges = vertical_ranges(depth)
        disturbed_ranges = vertical_ranges(disturbed)
        self.assertGreaterEqual(len(uniform_ranges), 20)
        self.assertGreaterEqual(len(disturbed_ranges), 20)
        typical = sorted(uniform_ranges)[len(uniform_ranges) // 2]
        untouched = sorted(disturbed_ranges[:5])[2]
        self.assertGreater(
            untouched,
            typical * 0.9,
            "a local high-slope patch must not reduce amplitude of distant rows",
        )

    def test_phase_locked_blank_depth_changes_do_not_limit_inked_rows(self):
        size = 128
        spacing = 2.8
        ink_mask = self.np.zeros((size, size), dtype="float32")
        ink_mask[:, :64] = 1.0
        depth = self.np.full((size, size), 0.80, dtype="float32")
        changed_blank = depth.copy()
        changed_blank[:, 70:] = 0.10
        changed_blank[40:80, 90:94] = 1.0
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 64.0,
            "height_mm": 64.0,
            "pixels_w": size,
            "pixels_h": size,
        }

        def visible_ranges(depth_tone):
            waves = converter.screen_channel(
                ink_mask,
                geometry,
                style="waves_zero",
                allow_variable_wave_spacing=True,
                spacing_mm=spacing,
                pen_diameter_mm=0.8,
                depth_tone=depth_tone,
            )
            ranges = []
            for points in waves:
                if len(points) <= 20:
                    continue
                ys = [y for _x, y in points]
                ranges.append(max(ys) - min(ys))
            return ranges

        uniform = sorted(visible_ranges(depth))
        changed = sorted(visible_ranges(changed_blank))
        self.assertGreaterEqual(len(uniform), 10)
        self.assertGreaterEqual(len(changed), 10)
        self.assertGreater(
            changed[len(changed) // 2],
            uniform[len(uniform) // 2] * 0.9,
            "depth changes over blank paper must not reduce ink-wave amplitude",
        )

    def test_phase_locked_clearance_checks_segment_distance(self):
        import converter_core.cmyk as cmyk_core

        positions = [
            [(0.0, 0.0), (1.0, 2.75), (2.0, 0.0)],
            [(0.0, 3.0), (1.0, 5.75), (2.0, 3.0)],
        ]
        self.assertFalse(
            cmyk_core._wave_clearance_ok(
                positions,
                4.0,
                minimum_clearance_mm=1.05,
            ),
            "the rows are three millimetres apart at every sampled column, "
            "but the steep segments come closer than a 1.05 mm pen envelope",
        )

    def test_clearance_does_not_impose_a_fixed_band_floor(self):
        import converter_core.cmyk as cmyk_core

        positions = [
            [(0.0, 1.0), (1.0, 1.0)],
            [(0.0, 3.4), (1.0, 3.4)],
        ]
        self.assertTrue(
            cmyk_core._wave_clearance_ok(
                positions,
                4.0,
                minimum_clearance_mm=1.05,
            ),
            "2.4 mm between rows is legal when the pen envelope is clear",
        )

    def test_phase_locked_wave_chords_stay_within_path_tolerance(self):
        spacing = 4.0
        tone = self.np.ones((64, 64), dtype="float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves_zero",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
        )
        row = next(points for points in waves if len(points) > 100)
        baseline = row[0][1]
        amplitude = spacing * 0.5
        phase_rate = math.pi / spacing
        errors = []
        for first, second in zip(row, row[1:]):
            midpoint_x = (first[0] + second[0]) / 2.0
            chord_y = (first[1] + second[1]) / 2.0
            sine_y = baseline + amplitude * math.sin(
                phase_rate * midpoint_x
            )
            errors.append(abs(chord_y - sine_y))
        self.assertLess(max(errors), 0.05)

    def test_equidistant_wave_rows_keep_constant_spacing(self):
        spacing = 4.0
        yy, xx = self.np.mgrid[0:64, 0:64]
        tone = (
            0.2
            + 0.55 * xx / 63.0
            + 0.1 * self.np.sin(2.0 * self.np.pi * yy / (2.0 * spacing))
        ).astype("float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves_even",
            spacing_mm=spacing,
            wave_period_variation=0.0,
        )

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        crest_values = []
        for sample_x in (2.0, 18.0, 34.0, 50.0):
            ys = sorted(
                value
                for points in waves
                if (value := value_at_x(points, sample_x)) is not None
            )
            gaps = [
                second - first
                for first, second in zip(ys, ys[1:])
                if abs((second - first) - spacing) < 0.1
            ]
            self.assertGreaterEqual(len(gaps), 10)
            self.assertLess(max(gaps) - min(gaps), 1e-5)
            crest_values.append((sample_x, ys))

        # The common waveform still changes size across the page even though
        # every row moves by exactly the same vertical offset.
        first_offsets = [
            value_at_x(points, 2.0) - points[0][1]
            for points in waves
            if value_at_x(points, 2.0) is not None
            and abs(points[0][0]) < 0.1
        ]
        later_offsets = [
            value_at_x(points, 18.0) - points[0][1]
            for points in waves
            if value_at_x(points, 18.0) is not None
            and abs(points[0][0]) < 0.1
        ]
        self.assertGreater(
            abs(sum(later_offsets) / len(later_offsets)
                - sum(first_offsets) / len(first_offsets)),
            0.2,
        )

    def test_dark_tone_changes_depth_without_dragging_row_baselines(self):
        spacing = 4.0
        _yy, xx = self.np.mgrid[0:64, 0:64]
        tone = self.np.where(xx < 32, 1.0, 0.15).astype("float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves_even",
            spacing_mm=spacing,
            depth_tone=tone,
            wave_period_variation=0.0,
        )

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        # Ten and forty-two millimetres are one or more full wavelengths
        # apart. They sample dark and light tone at the same sine phase.
        dark_x = 10.0
        light_x = 42.0
        rows = sorted(waves, key=lambda points: points[0][1])
        dark_values = sorted(
            value
            for row in rows
            if (value := value_at_x(row, dark_x)) is not None
        )
        light_values = sorted(
            value
            for row in rows
            if (value := value_at_x(row, light_x)) is not None
        )
        dark_offsets = [
            value_at_x(row, dark_x) - row[0][1]
            for row in rows
        ]
        light_offsets = [
            value_at_x(row, light_x) - row[0][1]
            for row in rows
        ]

        for values in (dark_values, light_values):
            gaps = [
                second - first
                for first, second in zip(values, values[1:])
            ]
            self.assertEqual(len(gaps), 15)
            self.assertLess(max(gaps) - min(gaps), 1e-9)
            self.assertAlmostEqual(sum(gaps) / len(gaps), spacing, places=9)

        self.assertLess(max(dark_offsets) - min(dark_offsets), 1e-9)
        self.assertLess(max(light_offsets) - min(light_offsets), 1e-9)
        self.assertGreater(
            abs(sum(dark_offsets)) / len(dark_offsets),
            abs(sum(light_offsets)) / len(light_offsets) + 1.0,
            "full tone must deepen the wave without changing row baselines",
        )

    def test_phase_locked_variable_frequency_preserves_row_pitch(self):
        spacing = 4.0
        tone = self.np.ones((64, 64), dtype="float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves_even",
            spacing_mm=spacing,
            seed=7,
            wave_frequency_variation=converter.WAVE_FREQUENCY_VARIATION,
        )

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        for x_value in (8.0, 20.0, 32.0, 44.0, 56.0):
            values = sorted(
                value
                for row in waves
                if (value := value_at_x(row, x_value)) is not None
            )
            gaps = [
                second - first
                for first, second in zip(values, values[1:])
            ]
            self.assertGreaterEqual(len(gaps), 10)
            self.assertLess(max(gaps) - min(gaps), 1e-9)
            self.assertAlmostEqual(sum(gaps) / len(gaps), spacing, places=9)

        row = max(waves, key=len)
        peak_x = [
            x_value
            for index, (x_value, y_value) in enumerate(row[1:-1], start=1)
            if y_value >= row[index - 1][1]
            and y_value >= row[index + 1][1]
        ]
        peak_spacing = [
            second - first
            for first, second in zip(peak_x, peak_x[1:])
        ]
        self.assertGreaterEqual(len(peak_spacing), 4)
        self.assertGreater(
            max(peak_spacing) - min(peak_spacing),
            0.1,
            "the shared carrier must no longer repeat at one fixed frequency",
        )

    def test_equidistant_wave_rows_work_at_all_screen_angles(self):
        spacing = 4.0
        page_mm = 64.0
        pixels_per_mm = 4
        pixel_count = int(page_mm * pixels_per_mm)
        yy, xx = self.np.mgrid[0:pixel_count, 0:pixel_count]
        xx_mm = xx / pixels_per_mm
        yy_mm = yy / pixels_per_mm

        def value_at_x(points, x_value):
            ordered = sorted(points)
            for first, second in zip(ordered, ordered[1:]):
                if first[0] <= x_value <= second[0]:
                    fraction = (x_value - first[0]) / max(
                        second[0] - first[0], 1e-9
                    )
                    return first[1] + fraction * (second[1] - first[1])
            return None

        for angle_deg in converter.SCREEN_ANGLES_DEG.values():
            with self.subTest(angle_deg=angle_deg):
                radians = math.radians(angle_deg)
                local_u = xx_mm * math.cos(radians) + yy_mm * math.sin(radians)
                local_v = -xx_mm * math.sin(radians) + yy_mm * math.cos(radians)
                tone = (
                    0.35
                    + 0.25 * (local_u - local_u.min()) / self.np.ptp(local_u)
                    + 0.1
                    * self.np.sin(
                        2.0 * self.np.pi * local_v / (2.0 * spacing)
                    )
                ).astype("float32")
                waves = converter.screen_channel(
                    tone,
                    {
                        "off_x": 0.0,
                        "off_y": 0.0,
                        "width_mm": page_mm,
                        "height_mm": page_mm,
                        "pixels_w": pixel_count,
                        "pixels_h": pixel_count,
                    },
                    style="waves_even",
                    spacing_mm=spacing,
                    angle_deg=angle_deg,
                    wave_period_variation=0.0,
                )
                local_rows = [
                    [
                        (
                            x * math.cos(radians) + y * math.sin(radians),
                            -x * math.sin(radians) + y * math.cos(radians),
                        )
                        for x, y in points
                    ]
                    for points in waves
                ]
                min_u = min(point[0] for row in local_rows for point in row)
                max_u = max(point[0] for row in local_rows for point in row)
                for fraction in (0.2, 0.4, 0.6, 0.8):
                    sample_u = min_u + fraction * (max_u - min_u)
                    ys = sorted(
                        value
                        for row in local_rows
                        if (value := value_at_x(row, sample_u)) is not None
                    )
                    gaps = [
                        second - first
                        for first, second in zip(ys, ys[1:])
                        if abs((second - first) - spacing) < 0.1
                    ]
                    self.assertGreaterEqual(len(gaps), 6)
                    self.assertLess(max(gaps) - min(gaps), 1e-5)

    def test_legacy_wave_styles_default_to_equidistant_rows(self):
        spacing = 4.0
        tone = self.np.ones((64, 64), dtype="float32")
        yy, _xx = self.np.mgrid[0:64, 0:64]
        depth = (0.2 + 0.7 * yy / 63.0).astype("float32")
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 64.0,
            "height_mm": 64.0,
            "pixels_w": 64,
            "pixels_h": 64,
        }
        for angle_deg in converter.SCREEN_ANGLES_DEG.values():
            expected = converter.screen_channel(
                tone,
                geometry,
                style="waves_even",
                spacing_mm=spacing,
                angle_deg=angle_deg,
                depth_tone=depth,
            )
            for legacy_style in ("waves", "waves_zero"):
                with self.subTest(
                    style=legacy_style,
                    angle_deg=angle_deg,
                ):
                    actual = converter.screen_channel(
                        tone,
                        geometry,
                        style=legacy_style,
                        spacing_mm=spacing,
                        angle_deg=angle_deg,
                        depth_tone=depth,
                    )
                    self.assertEqual(actual, expected)

    def test_fixed_baseline_wave_rows_collapse_to_straight_equal_rows(self):
        spacing = 4.0
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        depth = self.np.zeros((size, size), dtype="float32")
        rows = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": size,
                "pixels_h": size,
            },
            style="waves_fixed",
            spacing_mm=spacing,
            pen_diameter_mm=0.8,
            depth_tone=depth,
            seed=11,
            wave_frequency_variation=converter.WAVE_FREQUENCY_VARIATION,
        )
        ordered = sorted(rows, key=lambda row: row.wave_row_index)
        self.assertGreaterEqual(len(ordered), 12)
        baselines = []
        for row in ordered:
            baseline = row.wave_baseline_mm[1]
            baselines.append(baseline)
            self.assertLess(
                max(abs(y_value - baseline) for _x, y_value in row),
                1e-9,
                "zero depth must flatten the row onto its fixed baseline",
            )
        gaps = [
            second - first
            for first, second in zip(baselines, baselines[1:])
        ]
        self.assertTrue(
            all(abs(gap - spacing) < 1e-9 for gap in gaps)
        )

    def test_fixed_baseline_depth_drives_amplitude_and_local_period(
        self,
    ):
        spacing = 4.0
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        _yy, xx = self.np.mgrid[0:size, 0:size]
        depth = self.np.where(
            xx < size // 2,
            0.90,
            0.10,
        ).astype("float32")
        rows = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": size,
                "pixels_h": size,
            },
            style="waves_fixed",
            spacing_mm=spacing,
            pen_diameter_mm=0.8,
            depth_tone=depth,
            seed=7,
            wave_frequency_variation=converter.WAVE_FREQUENCY_VARIATION,
        )
        ordered = sorted(rows, key=lambda row: row.wave_row_index)

        def region_metrics(row, minimum_x, maximum_x):
            points = [
                (x_value, y_value)
                for x_value, y_value in row
                if minimum_x <= x_value <= maximum_x
            ]
            if len(points) < 8:
                return 0.0, 0.0
            baseline = row.wave_baseline_mm[1]
            signs = [
                1 if y_value >= baseline else -1
                for _x, y_value in points
            ]
            return (
                max(y_value for _x, y_value in points)
                - min(y_value for _x, y_value in points),
                sum(
                    first != second
                    for first, second in zip(signs, signs[1:])
                ),
            )

        dark_metrics = [
            region_metrics(row, 0.0, 32.0)
            for row in ordered
        ]
        light_metrics = [
            region_metrics(row, 32.0, 64.0)
            for row in ordered
        ]
        dark_amplitude = sum(value for value, _cycles in dark_metrics) / len(
            dark_metrics
        )
        light_amplitude = sum(
            value for value, _cycles in light_metrics
        ) / len(light_metrics)
        dark_cycles = sum(
            cycles for _value, cycles in dark_metrics
        ) / len(dark_metrics)
        light_cycles = sum(
            cycles for _value, cycles in light_metrics
        ) / len(light_metrics)
        self.assertGreater(
            dark_amplitude,
            light_amplitude * 2.0,
            "scene depth must create visibly different row amplitudes",
        )
        self.assertGreater(
            dark_cycles,
            light_cycles + 1.0,
            "dark columns must use a shorter local period than light "
            "columns",
        )

    def test_fixed_baseline_rejects_period_that_cannot_fit_clearance(self):
        import time

        spacing = 1.21
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        yy, _xx = self.np.mgrid[0:size, 0:size]
        depth = (0.12 + 0.80 * yy / (size - 1)).astype("float32")
        required = converter.fixed_wave_minimum_pitch_mm(
            1.15,
            period_pitches=converter.DEFAULT_WAVE_PERIOD_PITCHES,
            period_variation=converter.DEFAULT_WAVE_PERIOD_VARIATION,
            frequency_variation=converter.WAVE_FREQUENCY_VARIATION,
        )
        self.assertGreater(required, spacing)
        started = time.perf_counter()
        with self.assertRaisesRegex(
            ValueError,
            "needs a larger effective pitch",
        ):
            converter.screen_channel(
                tone,
                {
                    "off_x": 0.0,
                    "off_y": 0.0,
                    "width_mm": 64.0,
                    "height_mm": 64.0,
                    "pixels_w": size,
                    "pixels_h": size,
                },
                style="waves_fixed",
                spacing_mm=spacing,
                pen_diameter_mm=0.90,
                row_clearance_mm=1.15,
                depth_tone=depth,
                seed=7,
                wave_frequency_variation=(
                    converter.WAVE_FREQUENCY_VARIATION
                ),
            )
        self.assertLess(
            time.perf_counter() - started,
            0.5,
            "unsafe Wave geometry must fail before the expensive row pass",
        )

    def test_fixed_baseline_period_control_changes_cycle_width(self):
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 64.0,
            "height_mm": 64.0,
            "pixels_w": size,
            "pixels_h": size,
        }

        def crossing_counts(period_pitches):
            rows = converter.screen_channel(
                tone,
                geometry,
                style="waves_fixed",
                spacing_mm=3.36,
                pen_diameter_mm=0.8,
                row_clearance_mm=1.05,
                depth_tone=tone,
                seed=7,
                wave_period_pitches=period_pitches,
                wave_period_variation=0.0,
            )
            counts = []
            for row in rows:
                if len(row) <= 100:
                    continue
                baseline = row.wave_baseline_mm[1]
                signs = [
                    1 if y_value >= baseline else -1
                    for _x, y_value in row
                ]
                counts.append(
                    sum(
                        first != second
                        for first, second in zip(signs, signs[1:])
                    )
                )
            counts.sort()
            return counts[len(counts) // 2]

        short_period = crossing_counts(1.5)
        long_period = crossing_counts(3.0)
        self.assertGreater(
            short_period,
            long_period + 2,
            "smaller Wave period must produce more visible cycles",
        )

    def test_wave_depth_intensity_expands_amplitude_contrast(self):
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        yy, _xx = self.np.mgrid[0:size, 0:size]
        depth = (0.12 + 0.80 * yy / (size - 1)).astype("float32")
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 64.0,
            "height_mm": 64.0,
            "pixels_w": size,
            "pixels_h": size,
        }

        def contrast(intensity):
            rows = converter.screen_channel(
                tone,
                geometry,
                style="waves_fixed",
                spacing_mm=3.36,
                pen_diameter_mm=0.8,
                row_clearance_mm=1.05,
                depth_tone=depth,
                seed=7,
                wave_period_pitches=2.0,
                wave_period_variation=0.35,
                wave_depth_intensity=intensity,
            )
            rows = sorted(
                (row for row in rows if len(row) > 100),
                key=lambda row: row.wave_row_index,
            )
            quarter = max(1, len(rows) // 4)
            amplitudes = [
                max(y for _x, y in row) - min(y for _x, y in row)
                for row in rows[:quarter] + rows[-quarter:]
            ]
            return max(amplitudes) - min(amplitudes)

        soft = contrast(0.4)
        strong = contrast(2.0)
        self.assertGreater(
            strong,
            soft * 1.5,
            "Depth intensity must expand light-to-dark amplitude contrast",
        )

    def test_fixed_wave_depth_does_not_create_texture_inside_each_wave(self):
        size = 384
        tone = self.np.ones((size, size), dtype="float32")
        _yy, xx = self.np.mgrid[0:size, 0:size]
        broad_depth = 0.55 + 0.22 * self.np.sin(
            2.0 * self.np.pi * xx / (size * 0.28)
        )
        image_texture = 0.30 * ((xx // 1) % 2)
        depth = self.np.clip(
            broad_depth + image_texture,
            0.0,
            1.0,
        ).astype("float32")
        rows = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 96.0,
                "height_mm": 48.0,
                "pixels_w": size,
                "pixels_h": size,
            },
            style="waves_fixed",
            spacing_mm=2.2,
            pen_diameter_mm=0.9,
            row_clearance_mm=1.15,
            depth_tone=depth,
            seed=7,
            wave_period_pitches=4.0,
            wave_period_variation=0.40,
            wave_depth_intensity=3.0,
            path_tolerance_mm=0.05,
        )
        row = max(rows, key=len)
        low = min(x for x, _y in row)
        high = max(x for x, _y in row)

        def sample(x_value):
            for (x0, y0), (x1, y1) in zip(row, row[1:]):
                if (
                    min(x0, x1) - 1e-9
                    <= x_value
                    <= max(x0, x1) + 1e-9
                ):
                    if abs(x1 - x0) <= 1e-12:
                        return y0
                    return y0 + (y1 - y0) * (
                        x_value - x0
                    ) / (x1 - x0)
            return None

        x_values = self.np.arange(low, high, 0.10)
        y_values = self.np.asarray(
            [sample(value) for value in x_values],
            dtype="float32",
        )
        high_frequency = [
            abs(
                y_values[index]
                - self.np.mean(y_values[index - 2:index + 3])
            )
            for index in range(2, len(y_values) - 2)
        ]
        self.assertLess(
            float(self.np.max(high_frequency)),
            0.10,
            "per-pixel ink texture must not add a second high-frequency "
            "wave inside the designed Wave carrier",
        )

    def test_fixed_wave_coverage_texture_does_not_chop_the_carrier(self):
        size = 384
        _yy, xx = self.np.mgrid[0:size, 0:size]
        coverage_texture = self.np.where(
            (xx + _yy) % 2,
            0.78,
            0.02,
        ).astype("float32")
        broad_depth = 0.62 + 0.12 * self.np.sin(
            2.0 * self.np.pi * xx / (size * 0.34)
        )
        rows = converter.screen_channel(
            coverage_texture,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 96.0,
                "height_mm": 48.0,
                "pixels_w": size,
                "pixels_h": size,
            },
            style="waves_fixed",
            spacing_mm=2.2,
            pen_diameter_mm=0.9,
            row_clearance_mm=1.15,
            depth_tone=broad_depth.astype("float32"),
            seed=7,
            wave_period_pitches=4.0,
            wave_period_variation=0.40,
            wave_depth_intensity=3.0,
            path_tolerance_mm=0.05,
        )
        self.assertTrue(
            rows,
            "smoothed coverage must keep a continuous dark region inked",
        )
        longest_span = max(
            max(x for x, _y in row) - min(x for x, _y in row)
            for row in rows
        )
        self.assertGreater(
            longest_span,
            80.0,
            "pixel-scale coverage texture must not chop the designed Wave "
            "carrier into repeated miniature waveforms",
        )
        self.assertLess(
            len(rows),
            40,
            "a solid image region should produce one carrier per screen row, "
            "not repeated fragments at every coverage-texture edge",
        )

    def test_depth_intensity_makes_narrow_tone_differences_decisive(self):
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        depth = self.np.empty((size, size), dtype="float32")
        depth[:, : size // 2] = 0.42
        depth[:, size // 2 :] = 0.58
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": 128.0,
            "height_mm": 64.0,
            "pixels_w": size,
            "pixels_h": size,
        }

        def amplitude_contrast(intensity):
            rows = converter.screen_channel(
                tone,
                geometry,
                style="waves_fixed",
                spacing_mm=2.2,
                pen_diameter_mm=0.9,
                row_clearance_mm=1.15,
                depth_tone=depth,
                seed=7,
                wave_period_pitches=4.0,
                wave_period_variation=0.40,
                wave_depth_intensity=intensity,
                path_tolerance_mm=0.05,
            )
            light = []
            dark = []
            for row in rows:
                if len(row) < 50:
                    continue
                light_values = [y for x, y in row if x < 50.0]
                dark_values = [y for x, y in row if x > 78.0]
                if len(light_values) > 10:
                    light.append(max(light_values) - min(light_values))
                if len(dark_values) > 10:
                    dark.append(max(dark_values) - min(dark_values))
            light_amplitude = float(self.np.median(light))
            dark_amplitude = float(self.np.median(dark))
            return dark_amplitude - light_amplitude

        normal = amplitude_contrast(1.0)
        strong = amplitude_contrast(3.0)
        self.assertGreater(
            strong,
            normal * 2.5,
            "maximum Depth intensity must turn a narrow 16 % tonal "
            "difference into an obvious waveform contrast",
        )

    def test_depth_intensity_does_not_flatten_a_low_coverage_ink(self):
        """A dark ink (low median coverage, e.g. black after GCR) keeps its
        designed waveform when Depth intensity rises above 100 %.

        The original curve was anchored at a fixed 0.5, so every below-mid
        value collapsed toward zero as intensity increased and black rows
        became straight lines. The curve must instead center on the ink's own
        visible mid-tone and amplify its light/dark spread.
        """
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        _yy, xx = self.np.mgrid[0:size, 0:size]
        depth = (0.01 + 0.14 * xx / (size - 1)).astype("float32")

        def median_amplitude(intensity):
            rows = converter.screen_channel(
                tone,
                {
                    "off_x": 0.0,
                    "off_y": 0.0,
                    "width_mm": 64.0,
                    "height_mm": 64.0,
                    "pixels_w": size,
                    "pixels_h": size,
                },
                style="waves_fixed",
                spacing_mm=2.2,
                pen_diameter_mm=0.9,
                row_clearance_mm=1.15,
                depth_tone=depth,
                seed=7,
                wave_period_pitches=4.0,
                wave_period_variation=0.40,
                wave_depth_intensity=intensity,
                path_tolerance_mm=0.05,
            )
            amplitudes = [
                max(y for _x, y in row) - min(y for _x, y in row)
                for row in rows
                if len(row) >= 50
            ]
            return float(self.np.median(amplitudes)) if amplitudes else 0.0

        neutral = median_amplitude(1.0)
        high = median_amplitude(3.0)
        self.assertGreater(
            neutral,
            0.05,
            "a low-coverage ink must still wave at neutral Depth intensity",
        )
        self.assertGreaterEqual(
            high,
            neutral * 0.8,
            "raising Depth intensity must not flatten a low-coverage ink "
            "onto a straight baseline",
        )

    def test_fixed_baseline_period_follows_local_channel_depth(self):
        size = 512
        tone = self.np.ones((size, size), dtype="float32")
        _yy, xx = self.np.mgrid[0:size, 0:size]
        depth = (0.12 + 0.80 * xx / (size - 1)).astype("float32")
        rows = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 128.0,
                "height_mm": 64.0,
                "pixels_w": size,
                "pixels_h": size,
            },
            style="waves_fixed",
            spacing_mm=3.36,
            pen_diameter_mm=0.8,
            row_clearance_mm=1.05,
            depth_tone=depth,
            seed=7,
            wave_period_pitches=1.0,
            wave_period_variation=0.60,
        )
        row = max(rows, key=len)
        baseline = row.wave_baseline_mm[1]
        signs = [
            (x_value, 1 if y_value >= baseline else -1)
            for x_value, y_value in row
        ]
        crossings = [
            (first[0] + second[0]) / 2.0
            for first, second in zip(signs, signs[1:])
            if first[1] != second[1]
        ]
        midpoint = (
            min(x for x, _y in row)
            + max(x for x, _y in row)
        ) / 2.0
        light_crossings = sum(
            x_value < midpoint for x_value in crossings
        )
        dark_crossings = sum(
            x_value >= midpoint for x_value in crossings
        )
        self.assertGreater(
            dark_crossings,
            light_crossings + 2,
            "darker channel columns must use a shorter period",
        )

    def test_fixed_baseline_wave_rows_nest_at_moderate_pitch(self):
        import converter_core.cmyk as cmyk_core

        spacing = 1.87
        size = 128
        tone = self.np.ones((size, size), dtype="float32")
        yy, _xx = self.np.mgrid[0:size, 0:size]
        depth = (0.12 + 0.80 * yy / (size - 1)).astype("float32")
        rows = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": size,
                "pixels_h": size,
            },
            style="waves_fixed",
            spacing_mm=spacing,
            pen_diameter_mm=0.90,
            row_clearance_mm=1.15,
            depth_tone=depth,
            seed=7,
            wave_period_pitches=2.0,
            wave_period_variation=converter.DEFAULT_WAVE_PERIOD_VARIATION,
        )
        rows = sorted(
            (row for row in rows if len(row) > 100),
            key=lambda row: row.wave_row_index,
        )
        self.assertGreaterEqual(len(rows), 20)
        baselines = [
            row.wave_baseline_mm[1]
            for row in rows
        ]
        self.assertTrue(
            all(
                abs(second - first - spacing) < 1e-9
                for first, second in zip(baselines, baselines[1:])
            )
        )
        ranges = [
            max(y for _x, y in row) - min(y for _x, y in row)
            for row in rows
        ]
        self.assertGreater(
            ranges[-1],
            ranges[0] * 2.0,
            "dark and light rows must retain different wave amplitude",
        )
        for first, second in zip(rows, rows[1:]):
            self.assertTrue(
                cmyk_core._polyline_pair_is_clear(
                    cmyk_core._polyline_segments(first),
                    cmyk_core._polyline_segments(second),
                    1.15,
                )
            )

    def test_fixed_baseline_wave_clearance_scales_at_all_angles_and_pitches(
        self,
    ):
        import converter_core.cmyk as cmyk_core

        page_mm = 64.0
        pixels_per_mm = 4
        pixel_count = int(page_mm * pixels_per_mm)
        yy, xx = self.np.mgrid[0:pixel_count, 0:pixel_count]
        yy_mm = yy / pixels_per_mm
        xx_mm = xx / pixels_per_mm
        tone = self.np.ones(
            (pixel_count, pixel_count),
            dtype="float32",
        )
        geometry = {
            "off_x": 0.0,
            "off_y": 0.0,
            "width_mm": page_mm,
            "height_mm": page_mm,
            "pixels_w": pixel_count,
            "pixels_h": pixel_count,
        }
        minimum_clearance = 0.8 + converter.WAVE_MIN_EDGE_GAP_MM
        for spacing in (2.80, 3.36, 4.20):
            for angle_deg in converter.SCREEN_ANGLES_DEG.values():
                with self.subTest(
                    spacing=spacing,
                    angle_deg=angle_deg,
                ):
                    radians = math.radians(angle_deg)
                    local_normal = (
                        xx_mm * math.sin(radians)
                        + yy_mm * math.cos(radians)
                    )
                    depth = (
                        0.08
                        + 0.84
                        * (
                            0.5
                            + 0.5
                            * self.np.sin(
                                2.0
                                * self.np.pi
                                * local_normal
                                / (3.0 * spacing)
                            )
                        )
                    ).astype("float32")
                    rows = converter.screen_channel(
                        tone,
                        geometry,
                        style="waves_fixed",
                        spacing_mm=spacing,
                        angle_deg=angle_deg,
                        pen_diameter_mm=0.8,
                        depth_tone=depth,
                        seed=5,
                        wave_frequency_variation=(
                            converter.WAVE_FREQUENCY_VARIATION
                        ),
                    )
                    local_rows = [
                        [
                            (
                                x * math.cos(radians)
                                + y * math.sin(radians),
                                -x * math.sin(radians)
                                + y * math.cos(radians),
                            )
                            for x, y in row
                        ]
                        for row in rows
                    ]
                    local_rows.sort(
                        key=lambda row: sum(y for _x, y in row)
                        / len(row)
                    )
                    for first, second in zip(
                        local_rows,
                        local_rows[1:],
                    ):
                        self.assertTrue(
                            cmyk_core._polyline_pair_is_clear(
                                cmyk_core._polyline_segments(first),
                                cmyk_core._polyline_segments(second),
                                minimum_clearance,
                            )
                        )

    def test_fixed_baseline_live_pitch_preserves_rows_and_local_period(
        self,
    ):
        import converter_core.cmyk as cmyk_core

        spacing = 1.26
        clearance = 1.17
        size = 128
        width_mm = 64.0
        height_mm = 32.0
        _yy, xx = self.np.mgrid[0:size, 0:size]
        x_mm = xx / (size - 1) * width_mm
        depth = self.np.where(
            x_mm < width_mm / 2.0,
            0.10,
            0.90,
        ).astype("float32")
        rows = converter.screen_channel(
            self.np.ones((size, size), dtype="float32"),
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": width_mm,
                "height_mm": height_mm,
                "pixels_w": size,
                "pixels_h": size,
            },
            style="waves_fixed",
            spacing_mm=spacing,
            pen_diameter_mm=0.90,
            row_clearance_mm=clearance,
            depth_tone=depth,
            seed=7,
            wave_period_pitches=4.0,
            wave_period_variation=1.0,
            wave_depth_intensity=1.5,
            path_tolerance_mm=0.05,
            wave_frequency_variation=converter.WAVE_FREQUENCY_VARIATION,
        )
        ordered = sorted(rows, key=lambda row: row.wave_row_index)
        self.assertGreaterEqual(len(ordered), 20)
        def local_metrics(row, minimum_x, maximum_x):
            points = [
                (x_value, y_value)
                for x_value, y_value in row
                if minimum_x <= x_value <= maximum_x
            ]
            baseline = row.wave_baseline_mm[1]
            amplitude = (
                max(y_value for _x, y_value in points)
                - min(y_value for _x, y_value in points)
            )
            signs = [
                1 if y_value >= baseline else -1
                for _x, y_value in points
            ]
            crossings = sum(
                first != second
                for first, second in zip(signs, signs[1:])
            )
            return amplitude, crossings

        dark_metrics = [
            local_metrics(row, width_mm / 2.0, width_mm)
            for row in ordered
        ]
        light_metrics = [
            local_metrics(row, 0.0, width_mm / 2.0)
            for row in ordered
        ]
        amplitudes = [amplitude for amplitude, _cycles in dark_metrics]
        interior = amplitudes[2:-2]
        self.assertGreaterEqual(
            sum(amplitude >= 0.03 for amplitude in interior),
            len(interior),
            "the live 1.26/1.17 envelope must retain a measurable waveform",
        )
        dark_cycles = sum(
            cycles for _amplitude, cycles in dark_metrics
        )
        light_cycles = sum(
            cycles for _amplitude, cycles in light_metrics
        )
        self.assertGreater(
            dark_cycles,
            light_cycles + len(ordered) * 2.0,
            "the dark half must use a materially shorter local period",
        )
        baselines = [row.wave_baseline_mm[1] for row in ordered]
        self.assertTrue(
            all(
                abs(second - first - spacing) < 1e-9
                for first, second in zip(baselines, baselines[1:])
            )
        )
        for first, second in zip(ordered, ordered[1:]):
            self.assertTrue(
                cmyk_core._polyline_pair_is_clear(
                    cmyk_core._polyline_segments(first),
                    cmyk_core._polyline_segments(second),
                    clearance,
                )
            )

    def test_fixed_baseline_live_pitch_depth_intensity_is_not_damped(
        self,
    ):
        size = 128
        width_mm = 64.0
        height_mm = 32.0
        _yy, xx = self.np.mgrid[0:size, 0:size]
        x_mm = xx / (size - 1) * width_mm
        depth = self.np.where(
            x_mm < width_mm / 2.0,
            0.10,
            0.90,
        ).astype("float32")

        def median_amplitude(intensity):
            rows = converter.screen_channel(
                self.np.ones((size, size), dtype="float32"),
                {
                    "off_x": 0.0,
                    "off_y": 0.0,
                    "width_mm": width_mm,
                    "height_mm": height_mm,
                    "pixels_w": size,
                    "pixels_h": size,
                },
                style="waves_fixed",
                spacing_mm=1.26,
                pen_diameter_mm=0.90,
                row_clearance_mm=1.17,
                depth_tone=depth,
                seed=7,
                wave_period_pitches=4.0,
                wave_period_variation=1.0,
                wave_depth_intensity=intensity,
                path_tolerance_mm=0.05,
                wave_frequency_variation=(
                    converter.WAVE_FREQUENCY_VARIATION
                ),
            )
            amplitudes = [
                max(y for _x, y in row) - min(y for _x, y in row)
                for row in rows
            ]
            return float(self.np.median(amplitudes))

        neutral = median_amplitude(1.0)
        high = median_amplitude(1.5)
        self.assertGreaterEqual(
            high,
            neutral,
            "raising Depth intensity must not damp the visible waveform",
        )
        self.assertGreaterEqual(
            high,
            0.05,
            "the live pitch must retain a measurable local waveform",
        )

    def test_fixed_baseline_wave_rejects_a_pitch_inside_the_pen_envelope(
        self,
    ):
        tone = self.np.ones((64, 64), dtype="float32")
        with self.assertRaisesRegex(
            ValueError,
            "needs a larger effective pitch",
        ):
            converter.screen_channel(
                tone,
                self.geometry(),
                style="waves_fixed",
                spacing_mm=0.8,
                pen_diameter_mm=0.8,
            )

    def test_wave_rows_approximate_the_sinusoid_within_path_tolerance(self):
        spacing = 4.0
        tone = self.np.ones((64, 64), dtype="float32")
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves",
            allow_variable_wave_spacing=True,
            spacing_mm=spacing,
        )

        row = next(points for points in waves if len(points) > 20)
        baseline = row[0][1]
        amplitude = spacing * 0.5
        errors = []
        for first, second in zip(row, row[1:]):
            midpoint_x = (first[0] + second[0]) / 2.0
            chord_y = (first[1] + second[1]) / 2.0
            sine_y = baseline + amplitude * math.sin(
                2.0 * math.pi * midpoint_x / (2.0 * spacing)
            )
            errors.append(abs(chord_y - sine_y))

        self.assertLess(
            max(errors),
            0.05,
            "wave chords must not turn the intended sine into visible facets",
        )

    def test_wave_rows_still_break_over_blank_image_regions(self):
        tone = self.np.ones((64, 64), dtype="float32")
        tone[:, 28:36] = 0.0
        waves = converter.screen_channel(
            tone,
            {
                "off_x": 0.0,
                "off_y": 0.0,
                "width_mm": 64.0,
                "height_mm": 64.0,
                "pixels_w": 64,
                "pixels_h": 64,
            },
            style="waves",
            allow_variable_wave_spacing=True,
            spacing_mm=4.0,
        )
        self.assertGreater(len(waves), 4)
        centers = [
            (min(point[0] for point in row) + max(point[0] for point in row))
            / 2.0
            for row in waves
            if max(point[0] for point in row) - min(point[0] for point in row) > 5
        ]
        self.assertTrue(
            all(
                center < 28.0 or center > 36.0
                for center in centers
            ),
            "a blank image band must split the wave instead of drawing through it",
        )

    def test_contours_need_a_gradient(self):
        ramp = self.np.tile(
            self.np.linspace(0.0, 1.0, 32, dtype="float32"), (32, 1)
        )
        contours = converter.screen_channel(
            ramp, self.geometry(), style="contours", spacing_mm=4.0
        )
        self.assertGreater(len(contours), 3)
        flat = self.np.full((32, 32), 0.8, dtype="float32")
        self.assertEqual(
            converter.screen_channel(
                flat, self.geometry(), style="contours", spacing_mm=4.0
            ),
            [],
        )

    def test_svg_document_groups_and_order(self):
        polyline = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0)]
        document = converter.svg_document(
            {"c": [polyline], "k": [polyline]}, 50.0, 50.0, order=["c", "k"]
        )
        root = ET.fromstring(document)
        groups = [
            element
            for element in root.iter()
            if element.tag.split("}")[-1] == "g"
        ]
        self.assertEqual([group.get("data-ink") for group in groups], ["c", "k"])
        self.assertEqual(
            [group.get("stroke") for group in groups],
            [converter.CHANNEL_COLORS["c"], converter.CHANNEL_COLORS["k"]],
        )
        # Layer groups blend multiplicatively so external SVG viewers show
        # overprint the way the ink simulation does.
        self.assertTrue(
            all(
                "mix-blend-mode" in (group.get("style") or "")
                for group in groups
            )
        )

    def test_ink_tags_survive_the_geometry_pipeline(self):
        tagged = converter.tag_ink(
            [[(0.0, 0.0), (10.0, 0.0), (10.0, 10.0)]], "c"
        )
        moved = converter.apply_geometry_settings(tagged, converter.Settings())
        self.assertEqual(getattr(moved[0], "ink", None), "c")
        clipped = converter.clip_contours_to_bed(moved, (10.0, 0.0), 3.0)
        self.assertTrue(clipped)
        self.assertTrue(all(getattr(c, "ink", None) == "c" for c in clipped))

    def test_cost_summary_names_both_strategies(self):
        from generator_tabs.cmyk_tab import format_cost_summary, format_seconds

        rows = {
            "c": {
                "marks": 10,
                "moves": 42,
                "x_count": 30,
                "y_count": 12,
                "draw_mm": 100.0,
                "seconds": 61.0,
            }
        }
        summary = format_cost_summary(rows)
        self.assertIn("x30/y12", summary)
        self.assertIn("C ", summary)
        self.assertIn("1m01s", summary)
        self.assertEqual(format_seconds(61.0), "1m01s")
        self.assertEqual(format_seconds(3600.0), "1h00m")

    def test_cost_summary_names_xy_only(self):
        from generator_tabs.cmyk_tab import format_cost_summary

        rows = {
            "k": {
                "marks": 4,
                "moves": 9,
                "x_count": 0,
                "y_count": 0,
                "draw_mm": 12.0,
                "seconds": 5.0,
            }
        }
        summary = format_cost_summary(rows)
        self.assertIn("XY only", summary)
        self.assertIn("5s", summary)


@unittest.skipUnless(HAVE_QT, "PySide6 is not installed")
class CmykTabTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        from generator_tabs.cmyk_tab import CmykTab

        cls.CmykTab = CmykTab
        cls.app = QApplication.instance() or QApplication([])
        folder = tempfile.mkdtemp(prefix="cmyk-tab-")
        cls.folder = folder
        from PIL import Image

        image = Image.new("RGB", (48, 48), (255, 255, 255))
        for x in range(12, 36):
            for y in range(12, 36):
                image.putpixel((x, y), (0, 0, 0))
        cls.image_path = str(Path(folder) / "art.png")
        image.save(cls.image_path)
        # A full-ink, asymmetric image: every channel carries marks in a
        # different region, so per-ink bounding boxes differ strongly.
        colour = Image.new("RGB", (96, 96), (255, 255, 255))
        for x in range(96):
            for y in range(96):
                if x < 48 and y < 48:
                    colour.putpixel((x, y), (0, 200, 220))
                elif x >= 48 and y < 48:
                    colour.putpixel((x, y), (220, 0, 150))
                elif x < 48:
                    colour.putpixel((x, y), (240, 220, 0))
                else:
                    colour.putpixel((x, y), (40, 40, 40))
        cls.colour_path = str(Path(folder) / "colour.png")
        colour.save(cls.colour_path)

    def make_tab(self, host=None):
        host = host or FakeHost(self.image_path)
        tab = self.CmykTab(host)
        self.addCleanup(tab.deleteLater)
        tab.page_w.setValue(60)
        tab.page_h.setValue(60)
        tab.margin.setValue(4)
        tab.pitch.setValue(4.0)
        tab.max_marks.setValue(400)
        return tab

    @staticmethod
    def clean_checks():
        return {
            "drawing": 1,
            "travel": 0,
            "hold": 0,
            "strategies": {},
            "step": 0.0,
            "step_line": 0,
            "rate": 0.0,
            "rate_line": 0,
            "deviation": (0.0, 0.0, 0, ""),
            "tolerance": 0.05,
            "over_tolerance": 0,
            "rapids_with_rotation": 0,
            "fed_rotations": 0,
            "unwinds": 0,
            "cap": 15.0,
            "rate_cap": 500.0,
        }

    def registered_gcode(self, tab, channel):
        settings = tab._effective_settings()
        if tab.style.currentData() in converter.WAVE_BED_SPREAD_STYLES:
            settings = dataclasses.replace(
                settings,
                theta_offset=converter.WAVE_FIXED_BED_ANGLES_DEG[channel],
            )
        center = tuple(settings.frame_center_mm or (0.0, 0.0))
        dx, dy = tab._pen_offsets()[channel]
        contours = [
            [
                (center[0] - 8.0, center[1]),
                (center[0] + 8.0, center[1]),
            ]
        ]
        contours.extend(
            tab._registration_crosses(
                channel,
                tab._pen_offsets()[channel],
            )
        )
        return converter.contours_to_gcode(
            tab._translate_marks(contours, dx, dy),
            settings,
        )

    def test_build_svg_writes_every_layer_for_the_planner(self):
        tab = self.make_tab()
        path = tab.build_svg()
        root = ET.parse(path).getroot()
        self.assertEqual(svg_groups(root), list(converter.CHANNELS))
        tab.preview_boxes["k"].setChecked(False)
        path = tab.build_svg()
        root = ET.parse(path).getroot()
        self.assertEqual(svg_groups(root), list(converter.CHANNELS))
        self.assertEqual(tab.preview_visible_inks(), ["c", "m", "y"])

    def test_preview_can_hide_every_layer(self):
        tab = self.make_tab()
        for box in tab.preview_boxes.values():
            box.setChecked(False)
        path = tab.build_svg()
        self.assertTrue(Path(path).exists())
        self.assertEqual(tab.preview_visible_inks(), [])

    def test_every_screen_style_builds_all_four_layers(self):
        tab = self.make_tab()
        tab.levels.setValue(3)
        tab.overdraw.setValue(2)
        for style in (
            "halftone",
            "stipple",
            "lines",
            "rectilinear",
            "crosshatch",
            "waves_even",
            "waves_fixed",
            "waves_fidelity",
            "waves_zero",
            "gyroid",
            "tsp",
            "contours",
        ):
            tab.style.setCurrentIndex(tab.style.findData(style))
            root = ET.parse(tab.build_svg()).getroot()
            self.assertEqual(svg_groups(root), list(converter.CHANNELS), style)

    def test_analysis_worker_reports_strategy_split(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab._ensure_layers()
        results = {}
        worker = ProgramAnalysisWorker(
            host,
            converter.Settings(),
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [("k", tab._layer_files["k"])],
        )
        worker.finished.connect(results.update)
        worker.run()
        record = results["k"]
        self.assertEqual(record["x_count"], 2)
        self.assertEqual(record["y_count"], 1)
        self.assertEqual(record["marks"], 2)
        self.assertGreater(record["seconds"], 0.0)

    def test_analysis_worker_passes_each_inks_screen_angle(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab._ensure_layers()
        seen = {}
        analyze = host.analyze_program

        def recording_analyze(path, settings, cancel_check=None):
            seen[settings.row_lock_screen_angle_deg] = path
            return analyze(path, settings, cancel_check)

        host.analyze_program = recording_analyze
        worker = ProgramAnalysisWorker(
            host,
            converter.Settings(row_locked_compensation=True),
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [
                (channel, tab._layer_files[channel])
                for channel in converter.CHANNELS
            ],
        )
        results = {}
        worker.finished.connect(results.update)

        worker.run()

        self.assertEqual(
            set(seen),
            set(converter.SCREEN_ANGLES_DEG.values()),
        )
        self.assertEqual(set(results), set(converter.CHANNELS))

    def test_analysis_worker_prepares_the_row_lock_set_once(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab._ensure_layers()
        seen = []
        analyze = host.analyze_program

        def recording_analyze(path, settings, cancel_check=None):
            seen.append(
                (
                    settings.row_lock_screen_angle_deg,
                    settings.row_lock_projection.fingerprint,
                )
            )
            return analyze(path, settings, cancel_check)

        host.analyze_program = recording_analyze
        defaults = converter.default_settings()
        settings = converter.Settings(
            row_locked_compensation=True,
            bed_compensation_path=defaults.bed_compensation_path,
        )
        worker = ProgramAnalysisWorker(
            host,
            settings,
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [
                (channel, tab._layer_files[channel])
                for channel in converter.CHANNELS
            ],
        )
        results = {}
        worker.finished.connect(results.update)

        with mock.patch.object(
            converter,
            "row_locked_bed_compensation_set",
            wraps=converter.row_locked_bed_compensation_set,
        ) as prepare:
            worker.run()

        prepare.assert_called_once()
        self.assertEqual(set(results), set(converter.CHANNELS))
        self.assertEqual(
            {angle for angle, _fingerprint in seen},
            set(converter.SCREEN_ANGLES_DEG.values()),
        )
        self.assertEqual(
            len({fingerprint for _angle, fingerprint in seen}),
            len(converter.CHANNELS),
        )

    def test_analysis_worker_shares_one_a_schedule_across_cmyk_layers(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        settings = dataclasses.replace(
            converter.Settings(),
            fit_mode="manual",
            scale=1.0,
            frame_center_mm=(50.0, 50.0),
            tolerance=0.2,
            feed_rate=1000.0,
            travel_rate=3000.0,
            theta_mode="optimized",
            theta_center_hold_diameter_mm=0.0,
            theta_reversal_park_mm=0.0,
            bed_compensation_path="",
            machine_reach_radius_mm=180.0,
        )
        host = SharedProgramHost(self.image_path)
        entries = []
        with tempfile.TemporaryDirectory(prefix="cmyk-shared-a-") as folder:
            for index, channel in enumerate(converter.CHANNELS):
                points = ["M20 %.3f" % (20.0 + index * 8.0)]
                for step in range(1, 33):
                    x = 20.0 + step * 2.0
                    y = (
                        20.0
                        + index * 8.0
                        + (2.0 + index) * math.sin(step * 0.35 + index)
                    )
                    points.append("L%.3f %.3f" % (x, y))
                path = Path(folder) / f"layer-{channel}.svg"
                path.write_text(
                    '<svg xmlns="http://www.w3.org/2000/svg" '
                    'width="100mm" height="100mm" viewBox="0 0 100 100">'
                    '<path d="%s" fill="none" stroke="#000" '
                    'stroke-width="0.3"/></svg>' % " ".join(points),
                    encoding="utf-8",
                )
                entries.append((channel, str(path)))

            worker = ProgramAnalysisWorker(
                host,
                settings,
                converter.DEFAULT_MOTION_ESTIMATE_SCALE,
                entries,
            )
            results = {}
            failures = []
            captured = {}
            worker.finished.connect(results.update)
            worker.failed.connect(failures.append)

            original_plan = converter.plan_shared_a_trajectory

            def capture_shared(*args, **kwargs):
                result = original_plan(*args, **kwargs)
                captured.update(result)
                return result

            with mock.patch.object(
                converter,
                "plan_shared_a_trajectory",
                side_effect=capture_shared,
            ):
                worker.run()

        self.assertEqual(failures, [])
        self.assertEqual(set(results), set(converter.CHANNELS))
        self.assertIn("schedule", captured)
        identities = {
            record["a_schedule_identity"]
            for record in results.values()
        }
        self.assertEqual(len(identities), 1)
        self.assertTrue(next(iter(identities)).startswith("shared-a-"))
        for record in results.values():
            self.assertIn("shared A trajectory", record["gcode"])
            self.assertIn(
                "A schedule " + next(iter(identities)),
                record["gcode"],
            )

        schedule = captured["schedule"]
        self.assertGreater(schedule["peak_deg"], 0.0)
        sampled = [
            converter.wave_row_thetas(
                [(50.0, 20.0 + index * 8.0)],
                schedule,
            )[0]
            for index in range(len(converter.CHANNELS))
        ]
        self.assertLess(
            max(sampled) - min(sampled),
            1e-12,
        )

    def test_analysis_worker_rejects_a_mismatched_set_frame(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab._ensure_layers()
        original = host.analyze_program
        calls = 0

        def mismatched(path, settings, cancel_check=None):
            nonlocal calls
            data = original(path, settings, cancel_check)
            calls += 1
            if calls == 2:
                data["gcode"] = data["gcode"].replace(
                    "(frame center 0.000,0.000 mm",
                    "(frame center 0.500,0.000 mm",
                    1,
                )
            return data

        host.analyze_program = mismatched
        settings = dataclasses.replace(
            converter.default_settings(),
            frame_center_mm=(0.0, 0.0),
        )
        worker = ProgramAnalysisWorker(
            host,
            settings,
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [
                (channel, tab._layer_files[channel])
                for channel in converter.CHANNELS
            ],
        )
        results = {}
        failures = []
        worker.finished.connect(results.update)
        worker.failed.connect(failures.append)

        worker.run()

        self.assertFalse(results)
        self.assertEqual(len(failures), 1)
        self.assertIn("frame center", failures[0])

    def test_kinematics_bullets_override_the_settings(self):
        from generator_tabs.cmyk_tab import PARKED_OFFSET_THETA_MODE

        tab = self.make_tab()
        self.assertEqual(
            [button.property("choice_value") for button in tab.theta_mode._buttons],
            ["optimized", "fixed", PARKED_OFFSET_THETA_MODE],
            "the CMYK tab offers rotating, parked, and parked-offset modes",
        )
        settings = tab.apply_tab_settings(converter.Settings())
        self.assertEqual(settings.theta_mode, "optimized")
        self.assertEqual(settings.theta_center_hold_diameter_mm, 60.0)
        tab.theta_mode.set_value("fixed")
        tab.center_hold.setValue(70.0)
        settings = tab.apply_tab_settings(converter.Settings())
        self.assertEqual(settings.theta_mode, "fixed")
        self.assertEqual(settings.theta_center_hold_diameter_mm, 70.0)
        self.assertEqual(tab._effective_settings().theta_mode, "fixed")
        tab.theta_mode.set_value(PARKED_OFFSET_THETA_MODE)
        settings = tab.apply_tab_settings(converter.Settings())
        self.assertEqual(settings.theta_mode, "fixed")
        self.assertEqual(settings.theta_offset, 0.0)
        self.assertEqual(
            tab._screen_angles(),
            converter.CMYK_PARKED_OFFSET_ANGLES_DEG,
        )
        self.assertIn("additive ink offsets", tab._bed_motion_label())

    def test_additive_offset_mode_parks_each_ink_and_saves_its_map(self):
        from generator_tabs.cmyk_tab import (
            PARKED_OFFSET_THETA_MODE,
            ProgramAnalysisWorker,
        )

        host = SharedProgramHost(self.colour_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("crosshatch"))
        tab.levels.setValue(2)
        tab.theta_mode.set_value(PARKED_OFFSET_THETA_MODE)
        tab.k_only_shadows.setChecked(True)
        tab._ensure_layers()
        settings = tab._effective_settings()
        worker = ProgramAnalysisWorker(
            host,
            settings,
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [
                (channel, tab._layer_files[channel])
                for channel in converter.CHANNELS
            ],
            wave_style="crosshatch",
            fixed_ink_offsets=True,
        )
        results = {}
        failures = []
        worker.finished.connect(results.update)
        worker.failed.connect(failures.append)
        worker.run()

        self.assertFalse(failures)
        self.assertEqual(set(results), set(converter.CHANNELS))
        ratio = settings.theta_drive_ratio
        for channel, record in results.items():
            text = record["gcode"]
            a_values = [
                round(float(value), 4)
                for value in re.findall(
                    r"^\s*G[01]\b[^\n(]*\bA(-?\d+(?:\.\d+)?)\b",
                    text,
                    flags=re.MULTILINE,
                )
            ]
            self.assertEqual(
                a_values,
                [
                    round(
                        converter.CMYK_PARKED_OFFSET_ANGLES_DEG[channel]
                        * ratio,
                        4,
                    )
                ],
                f"{channel} must park once at its additive bed angle",
            )
            self.assertIn("bed motion XY only, fixed A angle", text)

        audit = tab._registration_preflight(results)
        self.assertTrue(
            audit["passed"],
            {
                channel: {
                    "translation_mm": values.get("translation_mm"),
                    "rotation_deg": values.get("rotation_deg"),
                    "rms_residual_mm": values.get("rms_residual_mm"),
                    "max_residual_mm": values.get("max_residual_mm"),
                }
                for channel, values in audit.get("registration", {})
                .get("inks", {})
                .items()
            },
        )
        tab._write_files(results)
        self.assertTrue(
            host.saved_paths,
            "CMYK additive-offset save was blocked: %s" % tab.status.text(),
        )
        manifest = Path(host.saved_paths["cyan"]).with_name(
            "art-cmyk-set.json"
        )
        data = json.loads(manifest.read_text(encoding="utf-8"))
        self.assertEqual(data["bed_motion_mode"], PARKED_OFFSET_THETA_MODE)
        self.assertEqual(
            data["fixed_bed_angles_deg"],
            converter.CMYK_PARKED_OFFSET_ANGLES_DEG,
        )
        self.assertEqual(
            data["a_trajectory_mode"],
            "fixed_per_ink_bed_angles",
        )
        self.assertEqual(
            data["xy_geometry_mode"],
            "shared_paper_frame_bed_rotated_xy",
        )
        self.assertEqual(
            data["screen"]["screen_angles_deg"],
            converter.CMYK_PARKED_OFFSET_ANGLES_DEG,
        )
        self.assertEqual(
            data["screen"]["crosshatch_connector_max_pitches"],
            converter.CROSSHATCH_CONNECT_MAX_PITCHES,
        )
        self.assertEqual(
            data["screen"]["crosshatch_connector_min_savings_pct"],
            converter.CROSSHATCH_CONNECT_MIN_REDUCTION * 100.0,
        )
        self.assertTrue(
            data["overlay_audit"]["passed"],
            data["overlay_audit"]["errors"],
        )
        self.assertFalse(
            any(
                "row angle identity" in error
                for error in data["overlay_audit"]["errors"]
            )
        )
        self.assertTrue(
            data["ink_processing"]["k_only_shadows"]["enabled"]
        )
        self.assertEqual(
            data["ink_processing"]["k_only_shadows"][
                "shadow_threshold_pct"
            ],
            70.0,
        )
        self.assertEqual(
            data["ink_processing"]["k_only_shadows"][
                "color_tolerance_pct"
            ],
            12.0,
        )
        state = tab.artwork_layout_state()
        self.assertTrue(
            state["image_options"]["k_only_shadows"]["enabled"]
        )
        tab.k_only_shadows.setChecked(False)
        self.assertTrue(tab.restore_artwork_layout_state(state))
        self.assertTrue(tab.k_only_shadows.isChecked())
        self.assertEqual(tab.k_only_shadow_threshold.value(), 70.0)
        self.assertEqual(tab.k_only_color_tolerance.value(), 12.0)

    def test_wave_row_order_selector_overrides_planner_optimization(self):
        tab = self.make_tab()
        values = [
            tab.contour_order.itemData(index)
            for index in range(tab.contour_order.count())
        ]
        self.assertEqual(
            values,
            ["optimized", "rows_ascending", "rows_descending"],
        )
        self.assertFalse(tab.contour_order.isEnabled())

        tab.style.setCurrentIndex(tab.style.findData("waves_even"))
        self.assertTrue(tab.contour_order.isEnabled())
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        self.assertEqual(
            tab.apply_tab_settings(converter.Settings()).contour_order,
            "rows_ascending",
        )

        tab.style.setCurrentIndex(tab.style.findData("rectilinear"))
        self.assertFalse(tab.contour_order.isEnabled())
        self.assertEqual(
            tab.apply_tab_settings(converter.Settings()).contour_order,
            "optimized",
        )

    def test_even_wave_exposes_shared_tone_period_controls(self):
        tab = self.make_tab()
        tab.style.setCurrentIndex(tab.style.findData("waves_even"))
        self.assertTrue(tab.wave_period.isEnabled())
        self.assertTrue(tab.wave_period_variation.isEnabled())
        self.assertTrue(tab.wave_depth_intensity.isEnabled())
        tab.wave_period.setValue(2.0)
        tab.wave_period_variation.setValue(100.0)
        tab.wave_depth_intensity.setValue(150.0)
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )
        status = tab.row_pitch_status.text().lower()
        self.assertIn("shared scene tone", status)
        self.assertIn("each row's own local frequency", status)
        self.assertIn("tone variation 100 %", status)

        tab.style.setCurrentIndex(tab.style.findData("rectilinear"))
        self.assertFalse(tab.wave_period.isEnabled())
        self.assertFalse(tab.wave_period_variation.isEnabled())
        self.assertFalse(tab.wave_depth_intensity.isEnabled())

    def test_cmyk_wave_selector_separates_production_and_legacy_modes(self):
        tab = self.make_tab()
        self.assertEqual(tab.style.findData("waves"), -1)
        exact = tab.style.findData("waves_even")
        fixed = tab.style.findData("waves_fixed")
        fidelity = tab.style.findData("waves_fidelity")
        legacy = tab.style.findData("waves_zero")
        self.assertGreaterEqual(exact, 0)
        self.assertGreaterEqual(fixed, 0)
        self.assertGreaterEqual(fidelity, 0)
        self.assertGreaterEqual(legacy, 0)
        self.assertEqual(
            tab.style.itemText(exact),
            "Wave screen - equidistant rows",
        )
        self.assertEqual(
            tab.style.itemText(fixed),
            "Variable-depth Wave - fixed baselines",
        )
        self.assertEqual(
            tab.style.itemText(fidelity),
            "Variable-depth Wave - fidelity (tone density)",
        )
        self.assertEqual(
            tab.style.itemText(legacy),
            "Wave screen - legacy phase-locked depth (diagnostic)",
        )
        tooltip = tab.style.toolTip().lower()
        self.assertIn("equally spaced", tooltip)
        self.assertIn("visible gaps vary by design", tooltip)
        self.assertIn("tone-density", tooltip)
        self.assertIn("absolute scene darkness", tooltip)
        self.assertIn("immediate contrast", tooltip)
        self.assertIn("alternating rows", tooltip)
        self.assertIn("legacy diagnostic", tooltip)

    def test_fidelity_wave_is_a_valid_production_wave_mode(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_fidelity"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )

        self.assertEqual(
            tab.style.currentText(),
            "Variable-depth Wave - fidelity (tone density)",
        )
        self.assertTrue(tab._wave_spacing_guard_active())
        self.assertTrue(tab._wave_row_order_active())
        self.assertTrue(tab.wave_period.isEnabled())
        self.assertTrue(tab.wave_period_variation.isEnabled())
        self.assertTrue(tab.wave_depth_intensity.isEnabled())
        self.assertFalse(tab._effective_settings().compensate_pen_width)
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )
        self.assertIn(
            "fixed, equally spaced baselines",
            tab.row_pitch_status.text().lower(),
        )
        with mock.patch.object(
            converter,
            "screen_channel",
            wraps=converter.screen_channel,
        ) as screen_channel:
            tab._ensure_layers()
        calls = screen_channel.call_args_list
        self.assertTrue(calls)
        for call in calls:
            self.assertEqual(call.kwargs["style"], "waves_fidelity")
            self.assertIsNotNone(call.kwargs["depth_tone"])

        checks = self.clean_checks()
        settings = tab._effective_settings()
        results = {}
        for channel in converter.CHANNELS:
            startup_a = (
                converter.WAVE_FIXED_BED_ANGLES_DEG[channel]
                * settings.theta_drive_ratio
            )
            gcode = (
                "(Wave fixed baselines: pitch 1.2650 mm, "
                "origin 0.0000 mm, rows 10, screen angle 0.000 deg, "
                "row-local depth, visible gaps vary by design)\n"
                "(bed compensation test, row-locked projection)\n"
                "(program scale 1.000000000, "
                "A schedule fixed-bed-angle-test)\n"
                "(frame center 100.000,100.000 mm, "
                "bed motion XY only, fixed A angle)\n"
                f"G1 A{startup_a:.4f} F700.0 "
                "(fixed bed angle; A remains parked)\n"
                "M5\nM3\nG1 X0 Y0\nG1 X1 Y1\nM5\n"
            )
            results[channel] = {
                "gcode": gcode,
                "lines": len(gcode.splitlines()),
                "checks": dict(checks),
            }
        self.assertEqual(tab._wave_output_preflight_errors(results), [])

    def test_fidelity_checker_accepts_skipped_rows_on_fixed_grid(self):
        import importlib.util

        tab_host = FakeHost(self.image_path)
        checker_path = (
            Path(__file__).resolve().parents[2]
            / "tools"
            / "check_cmyk_wave_spacing.py"
        )
        spec = importlib.util.spec_from_file_location(
            "check_cmyk_fidelity_spacing",
            checker_path,
        )
        checker = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(checker)

        manifest_path = Path(tab_host._folder) / "fidelity-set.json"
        manifest_path.write_text(
            json.dumps(
                {
                    "kind": "cmyk-print-set",
                    "version": 6,
                    "bed_motion": "XY only",
                    "row_theta_lock": False,
                    "bed_compensation_path": "",
                    "screen": {
                        "style": "waves_fidelity",
                        "preserve_fixed_row_baselines": True,
                    },
                    "wave_baseline_grid": {
                        "mode": "fixed_baselines",
                        "pitch_mm": 1.265,
                        "instantaneous_gap_semantics": (
                            "varies_by_design_with_tone_density"
                        ),
                    },
                }
            ),
            encoding="utf-8",
        )
        self.assertEqual(
            checker.load_manifest(manifest_path)["screen"]["style"],
            "waves_fidelity",
        )

        gcode_path = Path(tab_host._folder) / "fidelity.gcode"
        blocks = []
        for row_index, baseline in ((0, 0.0), (2, 2.53), (5, 6.325)):
            blocks.extend(
                [
                    f"(wave row {row_index} baseline {baseline:.3f} mm)",
                    "M3",
                    f"G1 X0 Y{baseline:.3f}",
                    f"G1 X10 Y{baseline:.3f}",
                    "M5",
                ]
            )
        gcode_path.write_text(
            "\n".join(
                [
                    "(Wave fixed baselines: pitch 1.2650 mm, "
                    "origin 0.0000 mm, rows 3, screen angle 0.000 deg, "
                    "row-local depth, visible gaps vary by design)",
                    *blocks,
                    "",
                ]
            ),
            encoding="utf-8",
        )
        audit = checker.audit_fixed_baseline_program(
            gcode_path,
            0.0,
            1.265,
            0.0,
        )
        self.assertEqual(audit["rows"], 3)
        self.assertAlmostEqual(audit["pitch_mm"], 1.265)
        self.assertLessEqual(audit["baseline_residual_mm"], 1e-9)

    def test_legacy_wave_diagnostic_keeps_selected_dense_v3_mesh(self):
        host = FakeHost(self.colour_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_zero"))

        settings = tab._effective_settings()
        self.assertEqual(
            Path(settings.bed_compensation_path).name,
            "bed-error-compensation-2026-11-01-dense-v3-360mm-reach-extrapolated.json",
        )
        self.assertFalse(settings.row_locked_compensation)
        self.assertFalse(tab._wave_spacing_guard_active())
        self.assertFalse(tab._variable_wave_frequency_active())
        self.assertTrue(tab._legacy_wave_screen_active())
        self.assertFalse(tab.preserve_wave_pitch.isEnabled())
        self.assertFalse(tab.vary_wave_frequency.isEnabled())
        self.assertIn(
            "raw selected profile",
            tab._summary_text().lower(),
        )

        with mock.patch.object(
            converter,
            "screen_channel",
            wraps=converter.screen_channel,
        ) as screen_channel:
            tab._ensure_layers()
        calls = screen_channel.call_args_list
        self.assertTrue(calls)
        for call in calls:
            self.assertEqual(call.kwargs["style"], "waves_zero")
            self.assertTrue(call.kwargs["allow_variable_wave_spacing"])
            self.assertEqual(call.kwargs["wave_frequency_variation"], 0.0)

        contours = converter.read_svg(
            str(tab._layer_files["y"]), settings
        )
        plan = converter.plan_program(contours, settings)
        compensation = plan["bed_compensation"]
        self.assertEqual(compensation.fingerprint, "f85ec410dbac")
        self.assertFalse(getattr(compensation, "row_locked", False))

    def test_legacy_wave_blocks_save_and_exposes_a_row_pitch_warning(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_zero"))

        status = tab.row_pitch_status
        self.assertEqual(status.property("feedback_state"), "blocked")
        self.assertIn("WAVE BASELINE INVALID", status.text())
        self.assertIn("spacing guard", status.text().lower())
        self.assertFalse(tab.allow_nonuniform_wave_output.isHidden())
        self.assertFalse(tab.allow_nonuniform_wave_output.isChecked())

        checks = self.clean_checks()
        results = {
            channel: {
                "gcode": (
                    f"; {channel}\nM5\nM3\nG1 X0 Y0\n"
                    "G1 X1 Y1\nM5\n"
                ),
                "lines": 6,
                "checks": dict(checks),
            }
            for channel in converter.CHANNELS
        }
        tab._write_files(results)

        self.assertEqual(host.saved_labels, [])
        self.assertIn("row pitch", tab.status.text().lower())
        self.assertIn("blocked", tab.status.text().lower())
        with mock.patch.object(tab, "start_analysis") as start_analysis:
            tab.save_all()
        start_analysis.assert_not_called()
        self.assertIn("row pitch", tab.status.text().lower())

    def test_explicit_diagnostic_override_allows_nonuniform_wave_save(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_zero"))
        tab.allow_nonuniform_wave_output.setChecked(True)

        status = tab.row_pitch_status
        self.assertEqual(status.property("feedback_state"), "warning")
        self.assertIn("DIAGNOSTIC OVERRIDE", status.text())
        self.assertIn(
            "diagnostic override",
            tab._summary_text({"c": {"checks": self.clean_checks()}}).lower(),
        )

    def test_equidistant_wave_status_requires_guard_and_shared_row_order(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_even"))

        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )
        self.assertIn(
            "K 0 / Y 22.5 / C 45 / M 67.5",
            tab.row_pitch_status.text(),
        )

        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )
        self.assertIn("PASS", tab.row_pitch_status.text())
        self.assertIn("equidistant", tab.row_pitch_status.text().lower())

        tab.preserve_wave_pitch.setChecked(False)
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "blocked",
        )
        self.assertIn("SPACING GUARD", tab.row_pitch_status.text().upper())

    def test_fixed_baseline_wave_is_a_valid_production_wave_mode(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )

        self.assertIn("fixed row baselines", tab.preserve_wave_pitch.text())
        self.assertTrue(tab.preserve_wave_pitch.isEnabled())
        self.assertTrue(tab._wave_spacing_guard_active())
        self.assertTrue(tab._wave_row_order_active())
        self.assertTrue(tab.wave_period.isEnabled())
        self.assertTrue(tab.wave_period_variation.isEnabled())
        self.assertFalse(
            tab._effective_settings().compensate_pen_width,
            "the self-screened fixed-baseline grid must not be shrunk by "
            "the imported-outline pen compensation",
        )
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )
        self.assertIn(
            "visible wavy gaps vary by design",
            tab.row_pitch_status.text().lower(),
        )
        self.assertIn("base period", tab.row_pitch_status.text().lower())
        self.assertTrue(tab.allow_nonuniform_wave_output.isHidden())

        tab.preserve_wave_pitch.setChecked(False)
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "blocked",
        )
        self.assertIn("row baselines", tab.row_pitch_status.text().lower())

        tab.preserve_wave_pitch.setChecked(True)
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("optimized")
        )
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )
        self.assertIn(
            "K 0 / Y 22.5 / C 45 / M 67.5",
            tab.row_pitch_status.text(),
        )

    def test_fixed_baseline_period_controls_round_trip_in_recipe(self):
        tab = self.make_tab()
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))
        tab.wave_period.setValue(3.5)
        tab.wave_period_variation.setValue(85)
        tab.wave_row_density.setValue(200)
        tab.wave_depth_intensity.setValue(175)
        tab.leave_white_empty.setChecked(False)

        state = tab.artwork_layout_state()
        self.assertEqual(
            state["screen"]["wave_period_pitches"],
            3.5,
        )
        self.assertEqual(
            state["screen"]["wave_period_variation_pct"],
            85.0,
        )
        self.assertEqual(
            state["screen"]["wave_row_density_pct"],
            200.0,
        )
        self.assertEqual(
            state["screen"]["wave_depth_intensity_pct"],
            175.0,
        )
        self.assertFalse(state["screen"]["leave_white_empty"])
        self.assertIn(
            "period",
            tab.effective_pitch_label.text().lower(),
        )

        tab.wave_period.setValue(1.0)
        tab.wave_period_variation.setValue(0)
        tab.wave_row_density.setValue(100)
        tab.wave_depth_intensity.setValue(50)
        tab.leave_white_empty.setChecked(True)
        self.assertTrue(tab.restore_artwork_layout_state(state))
        self.assertEqual(tab.wave_period.value(), 3.5)
        self.assertEqual(tab.wave_period_variation.value(), 85.0)
        self.assertEqual(tab.wave_row_density.value(), 200.0)
        self.assertEqual(tab.wave_depth_intensity.value(), 175.0)
        self.assertFalse(tab.leave_white_empty.isChecked())

    def test_match_pen_sets_a_wave_safe_pitch_and_unblocks_status(self):
        tab = self.make_tab()
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        tab.pen_width.setValue(0.90)
        tab.scale_pct.setValue(110)
        tab.pitch.setValue(1.10)
        tab.wave_period.setValue(2.0)
        tab.wave_period_variation.setValue(60)

        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "blocked",
        )
        suggested = tab.pen_pitch_mm()
        self.assertGreater(suggested * 1.1, 1.2)

        tab.match_pen_pitch()

        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )
        effective = (
            tab.pitch.value() * tab.scale_pct.value() / 100.0
        )
        self.assertGreaterEqual(effective + 1e-9, (
            converter.fixed_wave_minimum_pitch_mm(
                tab.pen_clearance_mm(),
                tight_lattice=False,
                period_pitches=tab.wave_period.value(),
                period_variation=(
                    tab.wave_period_variation.value() / 100.0
                ),
                frequency_variation=converter.WAVE_FREQUENCY_VARIATION,
                amplitude_scale=tab.dot_size.value() / 100.0,
            )
        ))

    def test_fixed_baseline_preflight_requires_its_machine_header(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        checks = self.clean_checks()
        results = {
            channel: {
                "gcode": self.registered_gcode(tab, channel),
                "lines": 3,
                "checks": dict(checks),
            }
            for channel in converter.CHANNELS
        }

        tab._write_files(results)
        self.assertEqual(host.saved_labels, [])
        self.assertIn("fixed-baseline", tab.status.text().lower())

        for record in results.values():
            record["gcode"] = record["gcode"].replace(
                "(Generated by svg_to_gcode.pyw)",
                "(Generated by svg_to_gcode.pyw)\n"
                "(Wave fixed baselines: pitch 4.0000 mm, origin 0.0000 mm, "
                "rows 10, screen angle 0.000 deg, row-local depth, "
                "visible gaps vary by design)",
            )
        tab._write_files(results)
        self.assertEqual(
            sorted(host.saved_labels),
            ["black", "cyan", "magenta", "yellow"],
        )

    def test_fixed_baseline_real_pipeline_save_records_final_scale(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        host = SharedProgramHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )

        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        tab._ensure_layers()
        worker = ProgramAnalysisWorker(
            host,
            tab._effective_settings(),
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [
                (channel, tab._layer_files[channel])
                for channel in converter.CHANNELS
            ],
            wave_style="waves_fixed",
        )
        results = {}
        failures = []
        seen_projections = {}
        analyze = host.analyze_program

        def recording_analyze(path, settings, cancel_check=None):
            channel = next(
                value
                for value in converter.CHANNELS
                if Path(path) == Path(tab._layer_files[value])
            )
            seen_projections[channel] = settings.row_lock_projection
            return analyze(path, settings, cancel_check)

        host.analyze_program = recording_analyze
        worker.finished.connect(results.update)
        worker.failed.connect(failures.append)

        worker.run()

        self.assertFalse(failures)
        self.assertEqual(set(results), set(converter.CHANNELS))
        self.assertEqual(tab._preflight_errors(results), [])
        ratio = tab._effective_settings().theta_drive_ratio
        for channel in converter.CHANNELS:
            projection = seen_projections[channel]
            self.assertEqual(
                projection.screen_angle_deg,
                converter.WAVE_FIXED_BED_ANGLES_DEG[channel],
            )
            self.assertEqual(
                projection.angle_values_deg,
                (converter.WAVE_FIXED_BED_ANGLES_DEG[channel],),
            )
        for record in results.values():
            text = record["gcode"]
            self.assertIn("Wave fixed baselines", text)
            self.assertIn("base period 2.00 x pitch", text)
            self.assertIn("period variation 35 %", text)
            self.assertIn("depth intensity 100 %", text)
            self.assertIn("row-locked projection", text)
            self.assertIn("fixed A angle", text)
            self.assertIn("A remains parked", text)
            self.assertGreater(
                record["wave_baseline_grid"]["pitch_mm"],
                0.0,
            )
            self.assertAlmostEqual(
                record["wave_baseline_grid"]["wave_period_pitches"],
                2.0,
            )
            self.assertAlmostEqual(
                record["wave_baseline_grid"]["wave_depth_intensity"],
                1.0,
            )
        for channel, record in results.items():
            text = record["gcode"]
            a_values = [
                round(float(value), 4)
                for value in re.findall(
                    r"^\s*G[01]\b[^\n(]*\bA(-?\d+(?:\.\d+)?)\b",
                    text,
                    flags=re.MULTILINE,
                )
            ]
            expected = round(
                converter.WAVE_FIXED_BED_ANGLES_DEG[channel] * ratio,
                4,
            )
            self.assertEqual(
                a_values,
                [expected],
                f"{channel} bed angle must be set once and stay fixed",
            )
            self.assertTrue(
                record["a_schedule_identity"].startswith(
                    "fixed-bed-angle-"
                )
            )

        tab._write_files(results)
        manifest = Path(host.saved_paths["cyan"]).with_name(
            "art-cmyk-set.json"
        )
        data = json.loads(manifest.read_text(encoding="utf-8"))
        self.assertEqual(data["screen"]["style"], "waves_fixed")
        self.assertTrue(data["screen"]["leave_white_empty"])
        self.assertEqual(
            data["a_trajectory_mode"],
            "fixed_per_ink_bed_angles",
        )
        self.assertEqual(
            data["xy_geometry_mode"],
            "shared_paper_frame_bed_rotated_xy",
        )
        self.assertTrue(data["parked_a_rotates_xy"])
        self.assertIsNone(data["shared_a_trajectory"])
        self.assertEqual(
            data["fixed_bed_angles_deg"],
            converter.WAVE_FIXED_BED_ANGLES_DEG,
        )
        self.assertTrue(data["screen"]["preserve_fixed_row_baselines"])
        self.assertFalse(data["screen"]["preserve_exact_row_pitch"])
        self.assertEqual(
            data["wave_baseline_grid"]["instantaneous_gap_semantics"],
            "varies_by_design",
        )
        self.assertGreater(
            data["screen"]["final_baseline_pitch_mm"],
            0.0,
        )
        self.assertEqual(
            set(data["wave_baseline_grid"]["per_channel"]),
            set(converter.CHANNELS),
        )
        import contextlib
        import importlib.util
        import io

        checker_path = (
            Path(__file__).resolve().parents[2]
            / "tools"
            / "check_cmyk_wave_spacing.py"
        )
        spec = importlib.util.spec_from_file_location(
            "check_cmyk_wave_spacing_integration",
            checker_path,
        )
        checker = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(checker)
        with contextlib.redirect_stdout(io.StringIO()):
            checker_result = checker.main(
                [
                    str(manifest),
                    "--sample-columns",
                    "31",
                ]
            )
        self.assertEqual(
            checker_result,
            0,
            "the saved fixed-baseline set must pass the final-coordinate "
            "checker",
        )

    def test_per_row_even_tone_real_pipeline_emits_fixed_baseline_contract(
        self,
    ):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        host = SharedProgramHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_even"))
        tab.wave_period_variation.setValue(125.0)
        tab.wave_depth_intensity.setValue(175.0)
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        tab._ensure_layers()
        worker = ProgramAnalysisWorker(
            host,
            tab._effective_settings(),
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [
                (channel, tab._layer_files[channel])
                for channel in converter.CHANNELS
            ],
            wave_style="waves_even",
        )
        results = {}
        failures = []
        worker.finished.connect(results.update)
        worker.failed.connect(failures.append)

        worker.run()

        self.assertFalse(failures)
        self.assertEqual(tab._preflight_errors(results), [])
        for record in results.values():
            self.assertIn("Wave fixed baselines", record["gcode"])
            self.assertEqual(
                record["wave_baseline_grid"]["mode"],
                "fixed_baselines",
            )

    def test_wave_preflight_rejects_missing_row_locked_gcode(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_even"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        checks = self.clean_checks()
        results = {
            channel: {
                "gcode": (
                    f"; {channel}\nM5\nM3\nG1 X0 Y0\n"
                    "G1 X1 Y1\nM5\n"
                ),
                "lines": 6,
                "checks": dict(checks),
            }
            for channel in converter.CHANNELS
        }

        tab._write_files(results)

        self.assertEqual(host.saved_labels, [])
        self.assertIn("row-locked projection", tab.status.text().lower())

    def test_wave_spacing_guard_row_locks_bed_compensation(self):
        tab = self.make_tab()
        tab.host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab.style.setCurrentIndex(tab.style.findData("waves_even"))

        guarded = tab._effective_settings()
        self.assertEqual(
            guarded.bed_compensation_path,
            converter.default_settings().bed_compensation_path,
        )
        self.assertTrue(guarded.row_locked_compensation)
        self.assertTrue(tab._wave_spacing_guard_active())
        self.assertTrue(tab._variable_wave_frequency_active())
        self.assertTrue(tab.vary_wave_frequency.isEnabled())

        tab.preserve_wave_pitch.setChecked(False)
        unguarded = tab._effective_settings()
        self.assertEqual(
            unguarded.bed_compensation_path,
            converter.default_settings().bed_compensation_path,
        )
        self.assertFalse(unguarded.row_locked_compensation)
        self.assertIn(
            "raw compensation may alter the row baselines",
            tab._summary_text().lower(),
        )

        tab.style.setCurrentIndex(tab.style.findData("rectilinear"))
        self.assertEqual(
            tab._effective_settings().bed_compensation_path,
            converter.default_settings().bed_compensation_path,
        )
        self.assertFalse(
            tab._effective_settings().row_locked_compensation
        )
        self.assertFalse(tab.preserve_wave_pitch.isEnabled())
        self.assertFalse(tab.vary_wave_frequency.isEnabled())
        self.assertFalse(tab._variable_wave_frequency_active())

        tab.style.setCurrentIndex(tab.style.findData("waves_even"))
        tab.calibration_mode.setChecked(True)
        self.assertFalse(tab._wave_spacing_guard_active())
        self.assertFalse(tab.preserve_wave_pitch.isEnabled())
        self.assertFalse(tab.vary_wave_frequency.isEnabled())
        self.assertFalse(tab._variable_wave_frequency_active())
        self.assertIn("not applicable", tab._summary_text().lower())
        self.assertEqual(
            tab._effective_settings().bed_compensation_path,
            converter.default_settings().bed_compensation_path,
        )

    def test_xy_only_layer_program_holds_the_bed(self):
        tab = self.make_tab()
        tab._ensure_layers()
        tab.theta_mode.set_value("fixed")
        settings = tab._effective_settings()
        contours = converter.read_svg(str(tab._layer_files["k"]), settings)
        plan = converter.plan_program(contours, settings)
        text = converter.contours_to_gcode(contours, settings, plan)
        self.assertIsNone(plan["wave_row_schedule"])
        self.assertIn(
            "(frame center 30.000,30.000 mm, bed motion XY only, "
            "fixed A angle)",
            text,
        )
        angles = set()
        a_commands = []
        for line in text.splitlines():
            if line.startswith(("G0 ", "G1 ", "G53 ")):
                values = re.findall(r"A(-?\d+\.?\d*)", line)
                angles.update(float(value) for value in values)
                if values:
                    a_commands.append(line)
        self.assertEqual(angles, {0.0}, "XY only must never rotate the bed")
        self.assertEqual(len(a_commands), 1, "A must move once, then stay parked")
        strategies = set()
        for _planned, _points, _thetas, labels in plan["planned_jobs"]:
            strategies.update(label for label in labels if label)
        self.assertEqual(strategies, {"fixed"})

    def test_fixed_wave_keeps_the_image_on_paper_while_a_tilts_the_screen(self):
        contours = [
            [(90.0, 100.0), (110.0, 100.0), (110.0, 105.0)]
        ]
        programs = {}
        paper_paths = {}
        machine_paths = {}
        ratio = converter.Settings().theta_drive_ratio
        for channel, bed_angle in (
            converter.WAVE_FIXED_BED_ANGLES_DEG.items()
        ):
            settings = converter.Settings(
                theta_mode="fixed",
                theta_offset=bed_angle,
                parked_a_rotates_xy=True,
                a_schedule_identity="fixed-bed-angle-test",
                frame_center_mm=(100.0, 100.0),
            )
            programs[channel] = converter.contours_to_gcode(
                contours,
                settings,
            )
            preview = converter.build_preview_moves(
                contours,
                settings,
            )
            draw = next(
                move
                for move in preview
                if move.get("type") == "draw"
            )
            paper_paths[channel] = (
                draw["bed_start"],
                draw["bed_end"],
            )
            machine_paths[channel] = (
                draw["start"],
                draw["end"],
            )
            self.assertTrue(
                all(
                    not re.search(r"\bA-?\d", move.get("gcode", ""))
                    for move in preview
                    if move.get("type") == "draw"
                )
            )

        coordinates = {}
        for channel, text in programs.items():
            coordinates[channel] = re.findall(
                r"\bX(-?\d+(?:\.\d+)?) Y(-?\d+(?:\.\d+)?)",
                text,
            )
            a_values = [
                float(value)
                for value in re.findall(
                    r"^\s*G[01]\b[^\n(]*\bA(-?\d+(?:\.\d+)?)\b",
                    text,
                    flags=re.MULTILINE,
                )
            ]
            self.assertEqual(
                a_values,
                [
                    round(
                        converter.WAVE_FIXED_BED_ANGLES_DEG[channel]
                        * ratio,
                        4,
                    )
                ],
            )

        self.assertTrue(coordinates["k"])
        self.assertEqual(
            len({paper_paths[channel] for channel in converter.CHANNELS}),
            1,
            "the image path must remain identical on paper",
        )
        self.assertGreater(
            len({machine_paths[channel] for channel in converter.CHANNELS}),
            1,
            "the parked bed angle must rotate the machine X/Y frame",
        )

    def test_stationary_bed_wave_styles_use_their_prescribed_angles(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        for style in converter.WAVE_BED_SPREAD_STYLES:
            with self.subTest(style=style):
                host = SharedProgramHost(self.image_path)
                host.settings_for_source = mock.Mock(
                    return_value=converter.default_settings()
                )
                tab = self.make_tab(host)
                tab.style.setCurrentIndex(tab.style.findData(style))
                if style == "waves_even":
                    tab.wave_period_variation.setValue(0.0)
                tab.contour_order.setCurrentIndex(
                    tab.contour_order.findData("rows_ascending")
                )
                tab._ensure_layers()
                worker = ProgramAnalysisWorker(
                    host,
                    tab._effective_settings(),
                    converter.DEFAULT_MOTION_ESTIMATE_SCALE,
                    [
                        (channel, tab._layer_files[channel])
                        for channel in converter.CHANNELS
                    ],
                    wave_style=style,
                )
                results = {}
                failures = []
                worker.finished.connect(results.update)
                worker.failed.connect(failures.append)
                worker.run()

                self.assertFalse(failures)
                self.assertEqual(tab._preflight_errors(results), [])
                ratio = tab._effective_settings().theta_drive_ratio
                for channel, record in results.items():
                    text = record["gcode"]
                    actual_a = [
                        float(value)
                        for value in re.findall(
                            r"^\s*G[01]\b[^\n(]*\bA(-?\d+(?:\.\d+)?)\b",
                            text,
                            flags=re.MULTILINE,
                        )
                    ]
                    self.assertEqual(
                        actual_a,
                        [
                            round(
                                converter.WAVE_FIXED_BED_ANGLES_DEG[channel]
                                * ratio,
                                4,
                            )
                        ],
                    )
                    self.assertTrue(
                        record["a_schedule_identity"].startswith(
                            "fixed-bed-angle-"
                        )
                    )
                    self.assertEqual(
                        record["wave_baseline_grid"]["mode"],
                        "constant_baselines"
                        if style == "waves_even"
                        else "fixed_baselines",
                    )

    def test_pen_offsets_shift_only_the_selected_ink(self):
        tab = self.make_tab()
        tab.registration_marks.setChecked(False)
        tab._ensure_layers()
        before = {
            channel: [list(line) for line in tab._layers[channel]]
            for channel in converter.CHANNELS
        }
        tab.offset_spins["m"][0].setValue(1.25)
        tab.offset_spins["m"][1].setValue(-0.50)
        tab._ensure_layers()
        for channel in converter.CHANNELS:
            dx, dy = (1.25, -0.50) if channel == "m" else (0.0, 0.0)
            after = tab._layers[channel]
            self.assertEqual(len(before[channel]), len(after), channel)
            for line_before, line_after in zip(before[channel], after):
                self.assertEqual(len(line_before), len(line_after), channel)
                for (x0, y0), (x1, y1) in zip(line_before, line_after):
                    self.assertAlmostEqual(x1, x0 + dx, places=6)
                    self.assertAlmostEqual(y1, y0 + dy, places=6)

    def test_pen_offset_preserves_wave_row_tags(self):
        tab = self.make_tab()
        tab.style.setCurrentIndex(tab.style.findData("waves_even"))
        tab._ensure_layers()
        before = [
            getattr(line, "wave_row_index", None)
            for line in tab._layers["m"]
        ]
        before_baselines = [
            getattr(line, "wave_baseline_mm", None)
            for line in tab._layers["m"]
        ]
        self.assertTrue(any(value is not None for value in before))
        self.assertTrue(
            any(value is not None for value in before_baselines)
        )

        tab.offset_spins["m"][0].setValue(0.75)
        tab._ensure_layers()

        after = [
            getattr(line, "wave_row_index", None)
            for line in tab._layers["m"]
        ]
        after_baselines = [
            getattr(line, "wave_baseline_mm", None)
            for line in tab._layers["m"]
        ]
        self.assertEqual(after, before)
        for baseline_before, baseline_after in zip(
            before_baselines,
            after_baselines,
        ):
            if baseline_before is None:
                self.assertIsNone(baseline_after)
                continue
            self.assertAlmostEqual(
                baseline_after[0],
                baseline_before[0] + 0.75,
                places=6,
            )
            self.assertAlmostEqual(
                baseline_after[1],
                baseline_before[1],
                places=6,
            )

    def test_measured_alignment_sets_opposite_corrections(self):
        tab = self.make_tab()
        tab.measured_spins["y"][0].setValue(1.20)
        tab.measured_spins["y"][1].setValue(-0.40)
        tab.measured_spins["c"][0].setValue(9.0)
        tab._apply_measured_offsets()
        self.assertAlmostEqual(
            tab.offset_spins["y"][0].value(), -1.20, places=2
        )
        self.assertAlmostEqual(
            tab.offset_spins["y"][1].value(), 0.40, places=2
        )
        self.assertEqual(tab.offset_spins["c"][0].value(), 0.0)

    def test_every_ink_inherits_the_centered_dense_compensation(self):
        host = FakeHost(self.colour_path)
        host.settings_for_source = lambda _tab: converter.default_settings()
        tab = self.make_tab(host)
        tab._ensure_layers()
        settings = tab._effective_settings()

        self.assertEqual(
            Path(settings.bed_compensation_path).name,
            "bed-error-compensation-2026-11-01-dense-v3-360mm-reach-extrapolated.json",
        )
        for channel in converter.CHANNELS:
            contours = converter.read_svg(
                str(tab._layer_files[channel]), settings
            )
            plan = converter.plan_program(contours, settings)
            self.assertEqual(
                plan["bed_compensation"].fingerprint,
                "f85ec410dbac",
                channel,
            )

    def test_fixed_baseline_uses_per_ink_tone_carriers_with_shared_angles(
        self,
    ):
        import numpy as np

        tab = self.make_tab(FakeHost(self.colour_path))
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        self.assertEqual(tab.theta_mode.value(), "fixed")
        self.assertFalse(tab.theta_mode.isEnabled())
        self.assertEqual(tab._effective_settings().theta_mode, "fixed")
        with mock.patch.object(
            converter,
            "screen_channel",
            return_value=[],
        ) as screen_channel:
            tab._ensure_layers()
        calls = {
            channel: call
            for channel, call in zip(
                converter.CHANNELS,
                screen_channel.call_args_list,
            )
        }
        depths = {
            channel: call.kwargs["depth_tone"]
            for channel, call in calls.items()
        }
        angles = {
            channel: call.kwargs["angle_deg"]
            for channel, call in calls.items()
        }
        seeds = {
            channel: call.kwargs["seed"]
            for channel, call in calls.items()
        }
        self.assertTrue(
            all(
                call.kwargs["style"] == "waves_fixed"
                for call in calls.values()
            )
        )
        self.assertEqual(
            angles,
            converter.WAVE_FIXED_BED_ANGLES_DEG,
        )
        for channel in converter.CHANNELS:
            self.assertTrue(
                np.array_equal(
                    calls[channel].args[0],
                    depths[channel],
                ),
                "fixed-baseline amplitude and period must follow that "
                "channel's own tone",
            )
        self.assertFalse(
            all(
                np.array_equal(depths["c"], depths[channel])
                for channel in ("m", "y", "k")
            ),
            "CMYK channels must not share one flattened depth field",
        )
        for channel in ("m", "y", "k"):
            self.assertEqual(seeds[channel], seeds["c"])

    def test_leave_white_empty_gates_every_ink_channel(self):
        import numpy as np

        tab = self.make_tab(FakeHost(self.image_path))
        tones = {
            channel: np.full((2, 3), 0.4, dtype=np.float32)
            for channel in converter.CHANNELS
        }
        tones["paper_mask"] = np.array(
            [
                [True, False, True],
                [False, True, False],
            ],
            dtype=bool,
        )
        self.assertTrue(tab.leave_white_empty.isChecked())
        gated = tab._apply_white_paper_gate(tones)
        for channel in converter.CHANNELS:
            self.assertTrue(
                np.array_equal(
                    gated[channel],
                    np.where(
                        tones["paper_mask"],
                        0.0,
                        tones[channel],
                    ),
                )
            )
        tab.leave_white_empty.setChecked(False)
        ungated = tab._apply_white_paper_gate(tones)
        for channel in converter.CHANNELS:
            self.assertIs(ungated[channel], tones[channel])

    def test_fixed_wave_preview_keeps_the_image_stationary(self):
        tab = self.make_tab()
        for style in converter.WAVE_BED_SPREAD_STYLES:
            tab.style.setCurrentIndex(tab.style.findData(style))
            base = converter.WaveTrail(
                [(30.0, 30.0), (50.0, 30.0)],
                wave_row_index=0,
            )
            tab._layers = {
                channel: [base]
                for channel in converter.CHANNELS
            }
            preview = tab._paper_preview_layers()
            for channel in converter.CHANNELS:
                self.assertIs(preview[channel], tab._layers[channel])
                start, end = preview[channel][0]
                self.assertEqual(
                    (start, end),
                    ((30.0, 30.0), (50.0, 30.0)),
                )

    def test_prepare_tones_marks_source_white_before_auto_levels(self):
        import numpy as np

        tones, _geometry = converter.prepare_image_tones(
            self.image_path,
            60.0,
            60.0,
            margin_mm=4.0,
            resolution_px=48,
            auto_levels=True,
        )
        mask = np.asarray(tones["paper_mask"], dtype=bool)
        self.assertTrue(bool(mask[0, 0]))
        self.assertFalse(bool(mask[24, 24]))

    def test_fidelity_wave_uses_shared_scene_contrast_depth(self):
        import numpy as np

        tab = self.make_tab(FakeHost(self.colour_path))
        tab.style.setCurrentIndex(tab.style.findData("waves_fidelity"))
        with mock.patch.object(
            converter,
            "screen_channel",
            return_value=[],
        ) as screen_channel:
            tab._ensure_layers()
        depths = [
            call.kwargs["depth_tone"]
            for call in screen_channel.call_args_list
        ]
        self.assertEqual(len(depths), len(converter.CHANNELS))
        for depth in depths[1:]:
            self.assertTrue(np.array_equal(depths[0], depth))

    def test_gcr_redistributes_fixed_baseline_ink_presence(self):
        import numpy as np

        tab = self.make_tab(FakeHost(self.colour_path))
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))

        def channel_tones(gcr):
            tab.gcr.setValue(gcr)
            with mock.patch.object(
                converter,
                "screen_channel",
                return_value=[],
            ) as screen_channel:
                tab._ensure_layers()
            return {
                channel: call.args[0]
                for channel, call in zip(
                    converter.CHANNELS,
                    screen_channel.call_args_list,
                )
            }

        no_gcr = channel_tones(0)
        full_gcr = channel_tones(100)
        self.assertGreater(
            float(np.mean(full_gcr["k"])),
            float(np.mean(no_gcr["k"])),
            "higher GCR must move ink presence into black",
        )
        self.assertGreater(
            float(np.mean(no_gcr["c"])),
            float(np.mean(full_gcr["c"])),
            "higher GCR must remove ink presence from cyan",
        )

    def test_wave_depth_intensity_is_forwarded_per_ink(self):
        tab = self.make_tab(FakeHost(self.colour_path))
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))

        def intensities(value):
            tab.wave_depth_intensity.setValue(value)
            with mock.patch.object(
                converter,
                "screen_channel",
                return_value=[],
            ) as screen_channel:
                tab._ensure_layers()
            return [
                call.kwargs["wave_depth_intensity"]
                for call in screen_channel.call_args_list
            ]

        self.assertEqual(intensities(40), [0.4] * 4)
        self.assertEqual(intensities(200), [2.0] * 4)

    def test_wave_panel_contains_long_diagnostics_without_expanding_rows(self):
        from PySide6.QtWidgets import QSizePolicy

        tab = self.make_tab()
        self.assertTrue(tab.effective_pitch_label.wordWrap())
        self.assertEqual(
            tab.effective_pitch_label.sizePolicy().horizontalPolicy(),
            QSizePolicy.Policy.Ignored,
        )
        self.assertTrue(tab.row_pitch_status.wordWrap())
        self.assertEqual(
            tab.row_pitch_status.sizePolicy().horizontalPolicy(),
            QSizePolicy.Policy.Ignored,
        )

    def test_pen_offsets_keep_the_shared_page_frame(self):
        tab = self.make_tab(FakeHost(self.colour_path))
        tab.scale_pct.setValue(280)
        tab.offset_spins["y"][0].setValue(3.0)
        tab.offset_spins["y"][1].setValue(-2.0)
        tab._ensure_layers()
        settings = tab._effective_settings()
        expected = (tab.page_w.value() / 2.0, tab.page_h.value() / 2.0)
        for channel in converter.CHANNELS:
            contours = converter.read_svg(
                str(tab._layer_files[channel]), settings
            )
            plan = converter.plan_program(contours, settings)
            self.assertAlmostEqual(
                plan["source_center"][0], expected[0], places=6, msg=channel
            )
            self.assertAlmostEqual(
                plan["source_center"][1], expected[1], places=6, msg=channel
            )

    def test_calibration_sheet_ignores_pen_offsets(self):
        tab = self.make_tab()
        tab.calibration_mode.setChecked(True)
        tab.page_w.setValue(200)
        tab.page_h.setValue(200)
        tab.pitch.setValue(2.0)
        tab._ensure_layers()
        before = {
            channel: [list(line) for line in tab._layers[channel]]
            for channel in converter.CHANNELS
        }
        tab.offset_spins["m"][0].setValue(2.0)
        tab._ensure_layers()
        for channel in converter.CHANNELS:
            self.assertEqual(tab._layers[channel], before[channel], channel)

    def test_pass_summary_reports_offsets_and_preflight(self):
        tab = self.make_tab()
        tab.offset_spins["m"][0].setValue(0.50)
        text = tab._summary_text()
        self.assertIn("pen offsets", text)
        self.assertIn("M +0.50", text)
        clean = {"c": {"checks": self.clean_checks()}}
        self.assertIn("preflight OK", tab._summary_text(clean))
        broken = self.clean_checks()
        broken["step"] = 20.0
        self.assertIn(
            "preflight BLOCKED",
            tab._summary_text({"c": {"checks": broken}}),
        )

    def test_hard_preflight_violation_blocks_save(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        broken = self.clean_checks()
        broken["rate"] = 600.0
        results = {
            channel: {
                "gcode": f"; {channel}\nG1 X0 Y0\n",
                "lines": 2,
                "checks": dict(broken),
            }
            for channel in converter.CHANNELS
        }
        tab._write_files(results)
        self.assertEqual(host.saved_labels, [])
        self.assertIn("preflight blocked", tab.status.text().lower())

    def test_artwork_save_writes_a_set_manifest(self):
        from generator_tabs.cmyk_tab import ProgramAnalysisWorker

        host = SharedProgramHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_fidelity"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        tab.offset_spins["m"][0].setValue(0.75)
        tab._ensure_layers()
        worker = ProgramAnalysisWorker(
            host,
            tab._effective_settings(),
            converter.DEFAULT_MOTION_ESTIMATE_SCALE,
            [
                (channel, tab._layer_files[channel])
                for channel in converter.CHANNELS
            ],
            wave_style="waves_fidelity",
        )
        results = {}
        failures = []
        worker.finished.connect(results.update)
        worker.failed.connect(failures.append)
        worker.run()
        self.assertFalse(failures)
        tab._write_files(results)
        manifest = Path(host.saved_paths["cyan"]).with_name("art-cmyk-set.json")
        self.assertTrue(manifest.exists())
        data = json.loads(manifest.read_text(encoding="utf-8"))
        self.assertEqual(data["kind"], "cmyk-print-set")
        self.assertEqual(data["version"], 7)
        self.assertTrue(
            data["a_schedule_identity"].startswith(
                "fixed-bed-angle-"
            )
        )
        self.assertIsNone(data["shared_a_trajectory"])
        self.assertEqual(
            data["a_trajectory_mode"],
            "fixed_per_ink_bed_angles",
        )
        self.assertEqual(
            data["xy_geometry_mode"],
            "shared_paper_frame_bed_rotated_xy",
        )
        self.assertTrue(data["parked_a_rotates_xy"])
        self.assertEqual(
            data["screen"]["fixed_bed_angles_deg"],
            converter.WAVE_FIXED_BED_ANGLES_DEG,
        )
        self.assertEqual(
            data["screen"]["screen_angles_deg"],
            converter.WAVE_FIXED_BED_ANGLES_DEG,
        )
        self.assertAlmostEqual(data["pen_offsets_mm"]["m"][0], 0.75)
        self.assertEqual(set(data["preflight"]), set(converter.CHANNELS))
        self.assertEqual(
            data["source"]["sha256"],
            hashlib.sha256(Path(self.image_path).read_bytes()).hexdigest(),
        )
        self.assertEqual(
            data["screen"]["style"],
            tab.style.currentData(),
        )
        self.assertEqual(
            data["screen"]["wave_phase_mode"],
            "per_row_scene_tone_variable_period_noncrossing_density",
        )
        self.assertEqual(
            data["screen"]["contour_order"],
            "rows_ascending",
        )
        self.assertFalse(data["row_theta_lock"])
        self.assertNotIn(
            "wave_frequency_tone_gain",
            data["screen"],
        )
        self.assertAlmostEqual(
            data["screen"]["effective_pitch_mm"],
            data["screen"]["final_baseline_pitch_mm"],
        )
        self.assertEqual(
            data["wave_baseline_grid"]["mode"],
            "fixed_baselines",
        )
        self.assertEqual(
            set(data["wave_baseline_grid"]["per_channel"]),
            set(converter.CHANNELS),
        )
        self.assertEqual(
            data["screen"]["tab_effective_pitch_before_fit_mm"],
            tab.pitch.value() * tab.scale_pct.value() / 100.0,
        )
        self.assertEqual(data["ink_processing"]["weights"]["y"], 1.0)
        self.assertEqual(
            data["bed_compensation_path"],
            converter.default_settings().bed_compensation_path,
        )
        self.assertFalse(data["screen"]["preserve_exact_row_pitch"])
        self.assertTrue(data["screen"]["preserve_fixed_row_baselines"])
        self.assertEqual(
            data["screen"]["wave_frequency_mode"],
            "row_phase_scene_tone",
        )
        self.assertAlmostEqual(
            data["screen"]["wave_frequency_variation_pct"],
            converter.WAVE_FREQUENCY_VARIATION * 100.0,
        )
        self.assertEqual(
            data["screen"]["wave_amplitude_mode"],
            "absolute_scene_tone_with_local_contrast_spikes",
        )
        self.assertEqual(
            data["screen"]["wave_row_density_pct"],
            converter.DEFAULT_WAVE_FIDELITY_DENSITY_GAIN * 100.0,
        )
        self.assertEqual(
            data["screen"]["wave_density_mode"],
            "shared_scene_tone_with_channel_duty_guard",
        )
        self.assertEqual(
            data["screen"]["wave_channel_duty_full_ratio"],
            converter.WAVE_FIDELITY_CHANNEL_DUTY_FULL_RATIO,
        )
        self.assertEqual(
            data["screen"]["wave_lattice_min_edge_gap_mm"],
            converter.WAVE_FIDELITY_MIN_EDGE_GAP_MM,
        )
        self.assertTrue(data["screen"]["wave_tight_lattice"])
        self.assertAlmostEqual(
            data["screen"]["minimum_centerline_clearance_mm"],
            converter.WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM,
        )
        self.assertEqual(
            data["screen"]["wave_clearance_mode"],
            "centerline_nonintersection",
        )
        self.assertEqual(
            data["screen"]["centerline_contact_policy"],
            "tangent_allowed_crossing_forbidden",
        )
        self.assertEqual(
            data["screen"]["wave_contrast_spike_gain"],
            converter.WAVE_FIDELITY_CONTRAST_GAIN,
        )
        self.assertEqual(
            data["screen"]["wave_amplitude_at_source_white"],
            0.0,
        )
        self.assertEqual(
            data["bed_compensation"]["mode"],
            "row_locked_projection",
        )
        self.assertEqual(
            data["bed_compensation"]["profile_fingerprint"],
            "f85ec410dbac",
        )
        normalization = data["bed_compensation"][
            "translation_normalization"
        ]
        self.assertEqual(normalization["mode"], "shared_zero_mean")
        self.assertEqual(normalization["domain"], "compensation_coverage_disk")
        self.assertEqual(normalization["common_mean_mm"], [0.0, 0.0])
        self.assertEqual(
            set(
                data["bed_compensation"][
                    "per_channel_raw_translation_means_mm"
                ]
            ),
            set(converter.CHANNELS),
        )
        self.assertEqual(
            set(data["bed_compensation"]["screen_angles_deg"]),
            set(converter.CHANNELS),
        )
        self.assertEqual(
            set(data["program_identity"]),
            set(converter.CHANNELS),
        )
        self.assertEqual(
            {
                tuple(identity["frame_center_mm"])
                for identity in data["program_identity"].values()
            },
            {
                (
                    tab.page_w.value() / 2.0,
                    tab.page_h.value() / 2.0,
                )
            },
        )
        self.assertEqual(
            {
                identity["profile_fingerprint"]
                for identity in data["program_identity"].values()
            },
            {"f85ec410dbac"},
        )
        self.assertTrue(
            data["overlay_audit"]["passed"],
            data["overlay_audit"],
        )
        self.assertEqual(
            data["overlay_audit"]["scope"],
            [
                "software_registration",
                "program_identity",
                "machine_frame",
                "machine_reach",
                "emitted_machine_geometry",
                "registration_marks",
                "compensation_inversion",
                "pen_offset_single_application",
                "translation_rotation_scale",
            ],
        )
        self.assertTrue(data["software_registration_passed"])
        self.assertEqual(
            data["physical_overlay"],
            "pending physical four-pen test",
        )
        self.assertEqual(
            set(data["registration_audit"]["inks"]),
            set(converter.CHANNELS),
        )
        for channel in converter.CHANNELS:
            ink = data["registration_audit"]["inks"][channel]
            self.assertEqual(ink["matched_mark_count"], 4)
            self.assertLessEqual(ink["max_residual_mm"], 0.10)
        self.assertEqual(
            data["row_pitch_preflight"]["status"],
            "enforced",
        )
        self.assertEqual(
            set(data["overlay_audit"]["inks"]),
            set(converter.CHANNELS),
        )
        self.assertTrue(
            Path(data["overlay_audit"]["overlay_png"]).is_file()
        )
        self.assertTrue(
            Path(data["overlay_audit"]["overlay_json"]).is_file()
        )
        self.assertEqual(
            data["ink_processing"]["sharpening"],
            {
                "enabled": True,
                "amount_pct": 70.0,
                "radius_mm": 1.5,
            },
        )
        self.assertIn("bed_compensation_path", data)
        for channel in converter.CHANNELS:
            saved = Path(
                host.saved_paths[converter.CHANNEL_LABELS[channel].lower()]
            )
            self.assertEqual(
                data["file_sha256"][channel],
                hashlib.sha256(saved.read_bytes()).hexdigest(),
            )
        self.assertIn("Set manifest", tab.status.text())
        self.assertIn("Software registration PASS", tab.status.text())
        self.assertIn("physical overlay test pending", tab.status.text())

    def test_fixed_baseline_manifest_records_the_final_fitted_pitch(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_fixed"))
        tab.contour_order.setCurrentIndex(
            tab.contour_order.findData("rows_ascending")
        )
        tab.pitch.setValue(1.21)
        tab.scale_pct.setValue(100)
        tab.wave_period.setValue(3.5)
        tab.wave_period_variation.setValue(80)
        tab.wave_depth_intensity.setValue(180)
        grid = {
            "mode": "fixed_baselines",
            "pitch_mm": 2.129,
            "signed_pitch_mm": -2.129,
            "origin_mm": 50.0,
            "rows": 48,
            "first_row": 0,
            "last_row": 47,
            "maximum_residual_mm": 0.00445,
            "screen_angle_deg": -15.0,
            "minimum_clearance_scale": 1.0,
        }
        checks = self.clean_checks()
        identity = "fixed-bed-angle-0123456789ab"
        results = {}
        for channel in converter.CHANNELS:
            gcode = (
                "(Wave fixed baselines: pitch 2.1290 mm, origin 50.0000 mm, "
                "rows 48, screen angle -15.000 deg, row-local depth, "
                "visible gaps vary by design)\n"
                "(program scale 1.759500000, A schedule "
                f"{identity})\n"
                "(frame center 71.500,101.800 mm, bed motion XY only, "
                "fixed A angle)\n"
                "M5\nM3\nG1 X0 Y0\nG1 X1 Y1\nM5\n"
            )
            results[channel] = {
                "gcode": gcode,
                "lines": len(gcode.splitlines()),
                "checks": dict(checks),
                "final_scale": 1.7595,
                "frame_center_mm": (71.5, 101.8),
                "a_schedule_identity": identity,
                "wave_baseline_grid": dict(grid),
            }
        written = []
        for channel in converter.CHANNELS:
            path = (
                Path(host._folder)
                / f"fitted-cmyk-{converter.CHANNEL_LABELS[channel].lower()}.gcode"
            )
            path.write_text(
                results[channel]["gcode"],
                encoding="utf-8",
            )
            written.append(str(path))
        manifest = tab._write_set_manifest(written, results)
        data = json.loads(manifest.read_text(encoding="utf-8"))

        self.assertEqual(data["version"], 7)
        self.assertEqual(data["a_schedule_identity"], identity)
        self.assertEqual(
            data["a_trajectory_mode"],
            "fixed_per_ink_bed_angles",
        )
        self.assertIsNone(data["shared_a_trajectory"])
        self.assertEqual(
            data["fixed_bed_angles_deg"],
            converter.WAVE_FIXED_BED_ANGLES_DEG,
        )
        self.assertEqual(data["screen"]["style"], "waves_fixed")
        self.assertAlmostEqual(
            data["screen"]["tab_effective_pitch_before_fit_mm"],
            1.21,
        )
        self.assertAlmostEqual(
            data["screen"]["effective_pitch_mm"],
            2.129,
        )
        self.assertAlmostEqual(
            data["screen"]["final_baseline_pitch_mm"],
            2.129,
        )
        self.assertAlmostEqual(data["screen"]["final_fit_scale"], 1.7595)
        self.assertEqual(data["screen"]["wave_period_pitches"], 3.5)
        self.assertEqual(
            data["screen"]["wave_period_variation_pct"],
            80.0,
        )
        self.assertEqual(
            data["screen"]["wave_depth_intensity_pct"],
            180.0,
        )
        self.assertAlmostEqual(
            data["screen"]["base_wave_period_mm"],
            2.129 * 3.5,
        )
        self.assertEqual(
            data["screen"]["row_layout"],
            "fixed_baselines_variable_instantaneous_gaps",
        )
        self.assertEqual(
            data["screen"]["wave_phase_mode"],
            "darkest_row_carrier_with_bounded_per_row_warp",
        )
        self.assertEqual(
            data["screen"]["wave_frequency_mode"],
            "darkest_row_carrier_with_bounded_row_warp",
        )
        self.assertEqual(
            data["screen"]["wave_row_lattice_mode"],
            "paper_frame_per_ink_tone_rows_rotated_by_parked_a",
        )
        self.assertEqual(
            data["screen"]["screen_angles_deg"],
            converter.WAVE_FIXED_BED_ANGLES_DEG,
        )
        self.assertEqual(
            data["screen"]["fixed_bed_angles_deg"],
            converter.WAVE_FIXED_BED_ANGLES_DEG,
        )
        self.assertEqual(
            data["screen"]["wave_amplitude_mode"],
            "per_ink_tone_depth_with_bounded_phase",
        )
        self.assertEqual(
            data["screen"]["wave_fixed_phase_window_wavelengths"],
            converter.WAVE_FIXED_ROW_PHASE_WINDOW_WAVELENGTHS,
        )
        self.assertEqual(
            data["screen"]["wave_fixed_phase_limit_rad"],
            converter.WAVE_FIXED_ROW_PHASE_LIMIT_RAD,
        )
        self.assertEqual(
            data["screen"]["wave_clearance_damping"],
            "localized_offset_aware_column_scaling",
        )
        self.assertTrue(data["screen"]["preserve_fixed_row_baselines"])
        self.assertFalse(data["screen"]["preserve_exact_row_pitch"])
        self.assertEqual(
            data["wave_baseline_grid"]["instantaneous_gap_semantics"],
            "varies_by_design",
        )
        self.assertEqual(
            set(data["wave_baseline_grid"]["per_channel"]),
            set(converter.CHANNELS),
        )
        self.assertEqual(
            list(data["frame_center_mm"]),
            [71.5, 101.8],
        )

        tab.style.setCurrentIndex(tab.style.findData("waves_fidelity"))
        fidelity_manifest = tab._write_set_manifest(written, results)
        fidelity_data = json.loads(
            fidelity_manifest.read_text(encoding="utf-8")
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_amplitude_mode"],
            "absolute_scene_tone_with_local_contrast_spikes",
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_row_density_pct"],
            converter.DEFAULT_WAVE_FIDELITY_DENSITY_GAIN * 100.0,
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_density_mode"],
            "shared_scene_tone_with_channel_duty_guard",
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_channel_duty_full_ratio"],
            converter.WAVE_FIDELITY_CHANNEL_DUTY_FULL_RATIO,
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_lattice_min_edge_gap_mm"],
            converter.WAVE_FIDELITY_MIN_EDGE_GAP_MM,
        )
        self.assertTrue(fidelity_data["screen"]["wave_tight_lattice"])
        self.assertAlmostEqual(
            fidelity_data["screen"]["minimum_centerline_clearance_mm"],
            converter.WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM,
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_clearance_mode"],
            "centerline_nonintersection",
        )
        self.assertEqual(
            fidelity_data["screen"]["centerline_contact_policy"],
            "tangent_allowed_crossing_forbidden",
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_contrast_spike_gain"],
            converter.WAVE_FIDELITY_CONTRAST_GAIN,
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_amplitude_at_source_white"],
            0.0,
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_contrast_row_stride"],
            2,
        )
        self.assertEqual(
            fidelity_data["screen"][
                "wave_contrast_row_thinning_threshold"
            ],
            converter.WAVE_FIDELITY_CONTRAST_CONTINUITY_THRESHOLD,
        )
        self.assertEqual(
            fidelity_data["screen"]["wave_fidelity_carrier_scale"],
            converter.WAVE_FIDELITY_CARRIER_SCALE,
        )

    def test_legacy_wave_manifest_records_current_mesh_raw_mode(self):
        host = FakeHost(self.image_path)
        host.settings_for_source = mock.Mock(
            return_value=converter.default_settings()
        )
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_zero"))
        tab.allow_nonuniform_wave_output.setChecked(True)
        checks = self.clean_checks()
        results = {
            channel: {
                "gcode": self.registered_gcode(tab, channel),
                "lines": 3,
                "checks": dict(checks),
            }
            for channel in converter.CHANNELS
        }

        tab._write_files(results)

        manifest = Path(host.saved_paths["cyan"]).with_name(
            "art-cmyk-set.json"
        )
        data = json.loads(manifest.read_text(encoding="utf-8"))
        self.assertEqual(data["screen"]["style"], "waves_zero")
        self.assertEqual(
            data["screen"]["wave_phase_mode"],
            "shared_zero_anchored",
        )
        self.assertFalse(data["screen"]["preserve_exact_row_pitch"])
        self.assertEqual(
            data["screen"]["wave_frequency_mode"],
            "constant",
        )
        self.assertEqual(
            data["bed_compensation"]["mode"],
            "raw_unconstrained",
        )
        self.assertEqual(
            data["bed_compensation"]["profile_fingerprint"],
            "f85ec410dbac",
        )
        self.assertEqual(
            Path(data["bed_compensation_path"]).name,
            "bed-error-compensation-2026-11-01-dense-v3-360mm-reach-extrapolated.json",
        )
        self.assertEqual(
            data["row_pitch_preflight"]["status"],
            "diagnostic_override",
        )

    def test_scaled_ink_layers_share_the_page_frame(self):
        tab = self.make_tab(FakeHost(self.colour_path))
        tab.scale_pct.setValue(280)
        tab.registration_marks.setChecked(False)
        tab._ensure_layers()
        settings = tab._effective_settings()
        expected = (tab.page_w.value() / 2.0, tab.page_h.value() / 2.0)
        scaled_radii = {}
        for channel in converter.CHANNELS:
            contours = converter.read_svg(
                str(tab._layer_files[channel]), settings
            )
            plan = converter.plan_program(contours, settings)
            anchor = plan["source_center"]
            self.assertAlmostEqual(anchor[0], expected[0], places=6, msg=channel)
            self.assertAlmostEqual(anchor[1], expected[1], places=6, msg=channel)
            scaled_radii[channel] = max(
                math.hypot(x, y)
                for contour in plan["contours"]
                for x, y in contour
            )

        # The Artwork scale control still sizes the print: 280 % must draw
        # appreciably larger than 100 % while both stay in one frame.
        tab.scale_pct.setValue(100)
        tab._ensure_layers()
        settings = tab._effective_settings()
        plain_radii = []
        for channel in converter.CHANNELS:
            contours = converter.read_svg(
                str(tab._layer_files[channel]), settings
            )
            plan = converter.plan_program(contours, settings)
            plain_radii.append(
                max(
                    math.hypot(x, y)
                    for contour in plan["contours"]
                    for x, y in contour
                )
            )
        self.assertGreater(max(scaled_radii.values()), 2.0 * max(plain_radii))

    def test_save_writes_one_file_per_ink(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab._ensure_layers()
        results = {
            channel: {
                "marks": 9,
                "moves": 3,
                "gcode": self.registered_gcode(tab, channel),
                "lines": 3,
                "x_count": 1,
                "y_count": 0,
                "x_mm": 1.0,
                "y_mm": 0.0,
                "draw_mm": 1.0,
                "seconds": 1.0,
                "checks": self.clean_checks(),
            }
            for channel in converter.CHANNELS
        }
        tab._analysis = results
        tab._analysis_key = tab._control_key()
        tab._write_files(results)
        self.assertEqual(host.saved_labels, ["cyan", "magenta", "yellow", "black"])
        for channel in converter.CHANNELS:
            self.assertTrue(
                Path(host.saved_paths[converter.CHANNEL_LABELS[channel].lower()]).exists()
            )

    def test_registration_gate_blocks_before_files_are_written(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        settings = tab._effective_settings()
        results = {
            channel: {
                "gcode": converter.contours_to_gcode(
                    [[(-5.0, 0.0), (5.0, 0.0)]],
                    settings,
                ),
                "lines": 2,
                "checks": self.clean_checks(),
            }
            for channel in converter.CHANNELS
        }

        tab._write_files(results)

        self.assertEqual(host.saved_labels, [])
        self.assertIn(
            "software registration/identity blocked before write",
            tab.status.text().lower(),
        )
        self.assertIn(
            "identified registration marks",
            tab.status.text().lower(),
        )

    def test_post_write_registration_recheck_blocks_success_status(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        results = {
            channel: {
                "gcode": self.registered_gcode(tab, channel),
                "lines": 3,
                "checks": self.clean_checks(),
            }
            for channel in converter.CHANNELS
        }
        original_export = host.export_program_set

        def corrupt_after_export(entries, base_path=None, default_base=""):
            written = original_export(entries, base_path, default_base)
            cyan_path = Path(written[0])
            cyan_path.write_text(
                cyan_path.read_text(encoding="utf-8").replace(
                    "id=CORNER-NW",
                    "id=CORNER-BROKEN",
                    1,
                ),
                encoding="utf-8",
            )
            return written

        host.export_program_set = corrupt_after_export

        tab._write_files(results)

        self.assertEqual(len(host.saved_labels), 4)
        self.assertIn("Save verification FAILED", tab.status.text())
        manifest = Path(host.saved_paths["cyan"]).with_name(
            "art-cmyk-set.json"
        )
        data = json.loads(manifest.read_text(encoding="utf-8"))
        self.assertFalse(data["overlay_audit"]["passed"])
        self.assertFalse(data["software_registration_passed"])
        self.assertFalse(data["registration_audit"]["passed"])

    def test_preview_loads_every_layer_and_filters_live(self):
        tab = self.make_tab()
        tab.build_svg()
        # Every layer is loaded; the checkboxes only drive the live filter.
        self.assertEqual(
            [ink for ink, _path in tab.preview_layers()], list(converter.CHANNELS)
        )
        tab.preview_boxes["m"].setChecked(False)
        tab.build_svg()
        self.assertEqual(
            [ink for ink, _path in tab.preview_layers()], list(converter.CHANNELS)
        )
        self.assertEqual(tab.preview_visible_inks(), ["c", "y", "k"])

    def test_preview_toggle_notifies_the_host_live(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab.preview_boxes["m"].setChecked(False)
        self.assertEqual(host.visibility_updates, 1)
        tab.preview_boxes["m"].setChecked(True)
        self.assertEqual(host.visibility_updates, 2)

    def test_shipped_defaults_suit_a_photo(self):
        tab = self.CmykTab(FakeHost(self.image_path))
        self.addCleanup(tab.deleteLater)
        self.assertTrue(tab.auto_levels.isChecked())
        self.assertFalse(tab.solid_dots.isChecked())
        self.assertEqual(tab.style.currentData(), "rectilinear")
        self.assertEqual(tab.levels.value(), 8)
        self.assertAlmostEqual(tab.pitch.value(), 0.1, places=3)
        self.assertAlmostEqual(tab.gcr.value(), 95.0, places=3)
        self.assertAlmostEqual(tab.saturation.value(), 115.0, places=3)
        self.assertAlmostEqual(tab.contrast.value(), 285.0, places=3)
        self.assertAlmostEqual(tab.brightness.value(), 170.0, places=3)
        self.assertTrue(tab.sharpen.isChecked())
        self.assertAlmostEqual(tab.sharpen_amount.value(), 70.0, places=3)
        self.assertAlmostEqual(tab.sharpen_radius.value(), 1.5, places=3)
        self.assertAlmostEqual(tab.gamma.value(), 1.40, places=2)
        self.assertAlmostEqual(tab.dot_size.value(), 100.0, places=3)
        self.assertEqual(tab.max_marks.value(), 40000)
        self.assertEqual(tab.resolution.value(), 10000)
        self.assertAlmostEqual(tab.scale_pct.value(), 280.0, places=3)
        self.assertAlmostEqual(tab.weight_c.value(), 100.0, places=3)
        self.assertAlmostEqual(tab.weight_m.value(), 100.0, places=3)
        self.assertAlmostEqual(tab.weight_y.value(), 100.0, places=3)
        self.assertAlmostEqual(tab.weight_k.value(), 100.0, places=3)

    def test_sharpening_settings_reach_preparation_and_invalidate_layers(self):
        tab = self.make_tab()
        tab.scale_pct.setValue(200)
        captured = []
        prepare = converter.prepare_image_tones

        def capture_prepare(*args, **kwargs):
            captured.append(dict(kwargs))
            return prepare(*args, **kwargs)

        before = tab._control_key()
        tab.sharpen_amount.setValue(95)
        tab.sharpen_radius.setValue(2.2)
        self.assertNotEqual(before, tab._control_key())
        with (
            mock.patch.object(
                converter,
                "prepare_image_tones",
                side_effect=capture_prepare,
            ),
            mock.patch.object(converter, "screen_channel", return_value=[]),
        ):
            tab._ensure_layers()
            tab.sharpen.setChecked(False)
            tab._ensure_layers()

        self.assertEqual(captured[0]["sharpen_pct"], 95.0)
        self.assertAlmostEqual(
            captured[0]["sharpen_radius_mm"],
            2.2 / 2.0,
            places=6,
        )
        self.assertEqual(captured[1]["sharpen_pct"], 0.0)
        self.assertFalse(tab.sharpen_amount.isEnabled())
        self.assertFalse(tab.sharpen_radius.isEnabled())
        tab.sharpen.setChecked(True)
        self.assertTrue(tab.sharpen_amount.isEnabled())
        self.assertTrue(tab.sharpen_radius.isEnabled())

    def test_measured_ink_profile_reaches_separation_and_invalidates_layers(
        self,
    ):
        tab = self.make_tab()
        tab._layers = {"c": [object()]}
        before = tab._control_key()
        profile = {
            "c": (0.01, 0.60, 0.85),
            "m": (0.90, 0.02, 0.50),
            "y": (0.95, 0.90, 0.01),
            "k": (0.20, 0.18, 0.17),
        }
        tab.set_ink_transmittances(profile)

        self.assertEqual(tab._ink_transmittances, profile)
        self.assertEqual(tab._layers, {})
        self.assertIsNone(tab._layers_key)
        self.assertNotEqual(before, tab._control_key())

        captured = []
        prepare = converter.prepare_image_tones

        def capture_prepare(*args, **kwargs):
            captured.append(dict(kwargs))
            return prepare(*args, **kwargs)

        with (
            mock.patch.object(
                converter,
                "prepare_image_tones",
                side_effect=capture_prepare,
            ),
            mock.patch.object(converter, "screen_channel", return_value=[]),
        ):
            tab._ensure_layers()

        self.assertEqual(captured[0]["transmittances"], profile)

    def test_resolution_is_not_capped_at_2000(self):
        tab = self.make_tab()
        tab.resolution.setValue(8192)
        self.assertEqual(tab.resolution.value(), 8192)

    def test_artwork_scale_scales_the_screened_marks(self):
        tab = self.make_tab()
        tab.scale_pct.setValue(100)
        tab._ensure_layers()
        full = [
            point
            for channel in converter.CHANNELS
            for line in tab._layers[channel]
            if getattr(line, "registration_mark_id", None) is None
            for point in line
        ]
        tab.scale_pct.setValue(50)
        tab._ensure_layers()
        half = [
            point
            for channel in converter.CHANNELS
            for line in tab._layers[channel]
            if getattr(line, "registration_mark_id", None) is None
            for point in line
        ]

        def bounds(points):
            xs = [point[0] for point in points]
            ys = [point[1] for point in points]
            return min(xs), min(ys), max(xs), max(ys)

        full_box = bounds(full)
        half_box = bounds(half)
        self.assertAlmostEqual(
            half_box[2] - half_box[0],
            0.5 * (full_box[2] - full_box[0]),
            delta=0.05,
        )
        self.assertAlmostEqual(
            half_box[3] - half_box[1],
            0.5 * (full_box[3] - full_box[1]),
            delta=0.05,
        )
        self.assertAlmostEqual(
            (half_box[0] + half_box[2]) / 2.0,
            (full_box[0] + full_box[2]) / 2.0,
            delta=1.0,
        )

    def test_artwork_scale_keeps_wave_tolerance_in_paper_space(self):
        tab = self.make_tab(FakeHost(self.colour_path))
        tab.scale_pct.setValue(280)
        tab.path_tolerance.setValue(0.05)
        captured = []
        captured_depth = []
        screen_channel = converter.screen_channel

        def capture_tolerance(*args, **kwargs):
            captured.append(kwargs.get("path_tolerance_mm"))
            captured_depth.append(kwargs.get("depth_tone"))
            return screen_channel(*args, **kwargs)

        with mock.patch.object(
            converter, "screen_channel", side_effect=capture_tolerance
        ):
            tab._ensure_layers()

        self.assertEqual(len(captured), len(converter.CHANNELS))
        for tolerance in captured:
            self.assertAlmostEqual(tolerance, 0.05 / 2.8)
        self.assertTrue(all(depth is not None for depth in captured_depth))

    def test_artwork_scale_keeps_wave_clearance_in_paper_space(self):
        tab = self.make_tab(FakeHost(self.colour_path))
        tab.style.setCurrentIndex(tab.style.findData("waves_fidelity"))
        tab.scale_pct.setValue(280)
        tab.pen_width.setValue(0.8)
        captured = []
        screen_channel = converter.screen_channel

        def capture_clearance(*args, **kwargs):
            captured.append(kwargs.get("row_clearance_mm"))
            return screen_channel(*args, **kwargs)

        with mock.patch.object(
            converter, "screen_channel", side_effect=capture_clearance
        ):
            tab._ensure_layers()

        self.assertEqual(len(captured), len(converter.CHANNELS))
        edge_gap = (
            converter.WAVE_FIDELITY_MIN_EDGE_GAP_MM
            if tab.style.currentData() == "waves_fidelity"
            else converter.WAVE_MIN_EDGE_GAP_MM
        )
        expected = (tab.pen_width.value() + edge_gap) / 2.8
        for clearance in captured:
            self.assertAlmostEqual(clearance, expected)

    def test_hatch_levels_allow_more_families(self):
        tab = self.make_tab()
        tab.levels.setValue(9)
        self.assertEqual(tab.levels.value(), 9)

    def test_pitch_allows_solid_fill_spacing(self):
        tab = self.make_tab()
        tab.pitch.setValue(0.2)
        self.assertEqual(tab.pitch.value(), 0.2)

    def test_auto_button_applies_photo_settings(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab.saturation.setValue(100)
        tab.contrast.setValue(100)
        tab.brightness.setValue(100)
        tab.gamma.setValue(1.0)
        tab.gcr.setValue(100)
        tab.scale_pct.setValue(150)
        pitch_before = tab.pitch.value()
        tab.auto_button.click()
        values = converter.auto_photo_settings(
            self.image_path,
            pen_width_mm=tab.pen_width.value(),
            effective_pitch_mm=(
                tab.pitch.value() * tab.scale_pct.value() / 100.0
            ),
        )
        self.assertEqual(tab.saturation.value(), values["saturation"])
        self.assertEqual(tab.contrast.value(), values["contrast"])
        self.assertEqual(tab.brightness.value(), values["brightness"])
        self.assertEqual(tab.gcr.value(), values["gcr"])
        self.assertAlmostEqual(tab.gamma.value(), values["gamma"], places=2)
        self.assertTrue(tab.auto_levels.isChecked())
        # Auto no longer touches Dot pitch: the operator's spacing choice
        # stands; the status line suggests what Match pen would set instead.
        self.assertAlmostEqual(tab.pitch.value(), pitch_before, places=3)
        self.assertIn("Auto:", tab.status.text())
        self.assertIn("Dot pitch", tab.status.text())
        self.assertIn("Match pen would suggest", tab.status.text())

    def test_auto_button_applies_wave_photo_fidelity_settings(self):
        host = FakeHost(self.colour_path)
        tab = self.make_tab(host)
        tab.style.setCurrentIndex(tab.style.findData("waves_even"))
        tab.sharpen.setChecked(False)
        tab.sharpen_amount.setValue(70)
        tab.sharpen_radius.setValue(1.0)
        values = converter.auto_photo_settings(
            self.colour_path,
            pen_width_mm=tab.pen_width.value(),
            effective_pitch_mm=(
                tab.pitch.value() * tab.scale_pct.value() / 100.0
            ),
            style="waves_even",
            dot_pitch_mm=tab.pitch.value(),
        )

        tab.auto_button.click()

        self.assertEqual(tab.saturation.value(), values["saturation"])
        self.assertEqual(tab.contrast.value(), values["contrast"])
        self.assertEqual(tab.brightness.value(), values["brightness"])
        self.assertEqual(tab.gcr.value(), values["gcr"])
        self.assertAlmostEqual(tab.gamma.value(), values["gamma"], places=2)
        self.assertTrue(tab.sharpen.isChecked())
        self.assertEqual(tab.sharpen_amount.value(), values["sharpen_pct"])
        self.assertEqual(
            tab.sharpen_radius.value(),
            values["sharpen_radius_mm"],
        )
        self.assertAlmostEqual(tab.pitch.value(), values["dot_pitch_mm"])

    def test_match_pen_pitch_uses_the_effective_scale(self):
        tab = self.make_tab()
        tab.scale_pct.setValue(200)
        tab.pen_width.setValue(0.3)
        tab.match_pen_pitch()
        self.assertAlmostEqual(tab.pitch.value(), 0.15, places=2)
        self.assertIn("clearance", tab.status.text())

    def test_fidelity_match_pen_allows_a_one_millimeter_nested_lattice(self):
        tab = self.make_tab()
        tab.style.setCurrentIndex(tab.style.findData("waves_fidelity"))
        tab.scale_pct.setValue(110)
        tab.pen_width.setValue(0.95)
        tab.match_pen_pitch()
        effective = tab.pitch.value() * tab.scale_pct.value() / 100.0
        self.assertAlmostEqual(tab.pen_clearance_mm(), 0.95)
        self.assertGreaterEqual(
            effective + 1e-9,
            converter.fixed_wave_minimum_pitch_mm(
                tab.pen_clearance_mm(),
                tight_lattice=True,
            ),
        )
        self.assertLessEqual(effective, 1.0)
        self.assertEqual(
            tab.row_pitch_status.property("feedback_state"),
            "pass",
        )

    def test_match_pen_pitch_reserves_wave_edge_clearance(self):
        tab = self.make_tab()
        tab.style.setCurrentIndex(tab.style.findData("waves_zero"))
        tab.scale_pct.setValue(80)
        tab.pen_width.setValue(0.9)
        tab.match_pen_pitch()
        effective = tab.pitch.value() * tab.scale_pct.value() / 100.0
        self.assertAlmostEqual(
            effective,
            tab.pen_width.value() + converter.WAVE_MIN_EDGE_GAP_MM,
            places=2,
        )
        self.assertIn("on-paper clearance", tab.status.text())

    def test_matched_wave_pitch_builds_the_preview(self):
        tab = self.make_tab()
        tab.style.setCurrentIndex(tab.style.findData("waves_zero"))
        tab.scale_pct.setValue(80)
        tab.pen_width.setValue(0.9)
        tab.match_pen_pitch()

        path = tab.build_svg()

        self.assertTrue(Path(path).is_file())

    def test_registration_crosses_are_identical_on_every_ink(self):
        tab = self.make_tab()
        tab.registration_marks.setChecked(True)
        tab._ensure_layers()
        crosses = tab._registration_crosses()
        self.assertEqual(len(crosses), 8)
        for channel in converter.CHANNELS:
            self.assertEqual(tab._layers[channel][-8:], crosses, channel)
        tab.registration_marks.setChecked(False)
        tab._ensure_layers()
        for channel in converter.CHANNELS:
            self.assertNotEqual(tab._layers[channel][-8:], crosses, channel)

    def test_max_marks_is_not_capped_at_40000(self):
        tab = self.make_tab()
        tab.max_marks.setValue(80000)
        self.assertEqual(tab.max_marks.value(), 80000)

    def test_preview_defers_exact_planning_until_save(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        self.assertFalse(hasattr(tab, "analyze_button"))
        calls = []
        tab.start_analysis = lambda: calls.append("plan")
        tab.on_preview_finished()
        self.assertEqual(calls, [])
        self.assertIn("when you save", tab.cost_label.text())
        self.assertIn("when you save", host.status[-1])

    def test_save_starts_deferred_exact_planning(self):
        tab = self.make_tab()
        tab._write_channels = lambda: ["k"]
        calls = []
        tab.start_analysis = lambda: calls.append("plan")
        tab.save_all()
        self.assertEqual(calls, ["plan"])
        self.assertTrue(tab._pending_save)
        self.assertIn("before save", tab.status.text())

    def test_planning_state_reaches_the_shared_cancel_control(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab._set_planning_state(True)
        self.assertTrue(tab.cancel_button.isEnabled())
        self.assertFalse(tab.save_button.isEnabled())
        self.assertEqual(host.planning_states[-1], (tab, True))

        tab._set_planning_state(False)
        self.assertFalse(tab.cancel_button.isEnabled())
        self.assertTrue(tab.save_button.isEnabled())
        self.assertEqual(host.planning_states[-1], (tab, False))

    def test_calibration_sheet_mode_builds_and_saves_manifest(self):
        host = FakeHost(self.image_path)
        tab = self.make_tab(host)
        tab.calibration_mode.setChecked(True)
        tab.page_w.setValue(200)
        tab.page_h.setValue(200)
        tab.pitch.setValue(2.0)
        path = tab.build_svg()
        root = ET.parse(path).getroot()
        self.assertEqual(svg_groups(root), list(converter.CHANNELS))
        self.assertIsNotNone(tab._layers_manifest)
        self.assertGreater(len(tab._layers_manifest["patches"]), 80)
        results = {
            channel: {
                "marks": 1,
                "moves": 3,
                "gcode": f"; {channel}\nG1 X0 Y0\n",
                "lines": 2,
                "x_count": 1,
                "y_count": 0,
                "x_mm": 1.0,
                "y_mm": 0.0,
                "draw_mm": 1.0,
                "seconds": 1.0,
            }
            for channel in converter.CHANNELS
        }
        tab._analysis = results
        tab._analysis_key = tab._control_key()
        tab._write_files(results)
        manifest_path = Path(host.saved_paths["cyan"]).with_name(
            "art-cmyk-calibration.json"
        )
        self.assertTrue(manifest_path.exists())
        data = json.loads(manifest_path.read_text(encoding="utf-8"))
        self.assertEqual(data["kind"], "cmyk-calibration-sheet")
        self.assertIn("Calibration manifest", tab.status.text())

    def test_calibration_sheet_mode_needs_no_artwork(self):
        tab = self.make_tab(FakeHost(""))
        tab.calibration_mode.setChecked(True)
        tab.page_w.setValue(200)
        tab.page_h.setValue(200)
        tab.pitch.setValue(2.0)
        path = tab.build_svg()
        self.assertTrue(Path(path).exists())

    def test_calibration_mode_changes_the_layer_key(self):
        tab = self.make_tab()
        before = tab._control_key()
        tab.calibration_mode.setChecked(True)
        self.assertNotEqual(before, tab._control_key())

    def test_calibration_sheet_reports_small_pages(self):
        tab = self.make_tab()
        tab.calibration_mode.setChecked(True)
        with self.assertRaises(ValueError):
            tab.build_svg()

    def test_calibration_sheet_follows_the_line_screen(self):
        tab = self.make_tab()
        tab.page_w.setValue(200)
        tab.page_h.setValue(200)
        tab.pitch.setValue(2.0)
        self.assertEqual(tab.calibration_screen.currentData(), "match")
        tab.style.setCurrentIndex(tab.style.findData("lines"))
        tab.calibration_mode.setChecked(True)
        tab.build_svg()
        self.assertEqual(
            tab._layers_manifest["sheet_settings"]["style"], "lines"
        )
        tab.calibration_screen.setCurrentIndex(
            tab.calibration_screen.findData("halftone")
        )
        tab.build_svg()
        self.assertEqual(
            tab._layers_manifest["sheet_settings"]["style"], "halftone"
        )

    def test_calibration_sheet_follows_the_rectilinear_fill(self):
        tab = self.make_tab()
        tab.page_w.setValue(200)
        tab.page_h.setValue(200)
        tab.pitch.setValue(2.0)
        tab.style.setCurrentIndex(tab.style.findData("rectilinear"))
        tab.calibration_mode.setChecked(True)
        tab.build_svg()
        self.assertEqual(
            tab._layers_manifest["sheet_settings"]["style"], "rectilinear"
        )


class FakeHost:
    """Minimal host: analysis is synthetic, saving writes real temp files."""

    def __init__(self, artwork):
        self._artwork = artwork
        self.status = []
        self.log = []
        self.saved_labels = []
        self.saved_paths = {}
        self.visibility_updates = 0
        self.planning_states = []
        self._folder = tempfile.mkdtemp(prefix="cmyk-save-")

    def artwork_path(self):
        return self._artwork

    def generator_status(self, message):
        self.status.append(message)

    def generator_planning_changed(self, tab, running):
        self.planning_states.append((tab, running))

    def update_preview_visibility(self):
        self.visibility_updates += 1

    def settings_for_source(self, _tab):
        return converter.Settings()

    def motion_estimate_scale(self):
        return converter.DEFAULT_MOTION_ESTIMATE_SCALE

    def analyze_program(self, _path, _settings, cancel_check=None):
        del cancel_check
        moves = [
            {
                "type": "draw",
                "strategy": "x_theta",
                "motion_length": 2.0,
                "duration_ms": 1000.0,
            },
            {
                "type": "draw",
                "strategy": "x_theta",
                "motion_length": 2.0,
                "duration_ms": 1000.0,
            },
            {
                "type": "draw",
                "strategy": "y_theta",
                "motion_length": 1.0,
                "duration_ms": 500.0,
            },
            {"type": "pen_down", "duration_ms": 600.0},
        ]
        gcode_settings = dataclasses.replace(
            _settings,
            frame_center_mm=(
                tuple(_settings.frame_center_mm)
                if _settings.frame_center_mm is not None
                else (0.0, 0.0)
            ),
        )
        channel = next(
            (
                value
                for value in converter.CHANNELS
                if Path(_path).stem.lower().endswith("-" + value)
            ),
            "c",
        )
        frame_center = tuple(gcode_settings.frame_center_mm)
        offset = tuple(
            getattr(
                gcode_settings,
                "registration_pen_offsets_mm",
                {},
            ).get(channel, (0.0, 0.0))
        )
        contours = [
            [
                (frame_center[0] - 8.0, frame_center[1]),
                (frame_center[0] + 8.0, frame_center[1]),
            ]
        ]
        for mark_name, dx, dy in (
            ("CORNER-NW", -15.0, 10.0),
            ("CORNER-NE", 15.0, 10.0),
            ("CORNER-SW", -15.0, -10.0),
            ("CORNER-SE", 15.0, -10.0),
        ):
            center = (frame_center[0] + dx, frame_center[1] + dy)
            for arm, points in (
                (
                    "horizontal",
                    [
                        (center[0] - 1.0 + offset[0], center[1] + offset[1]),
                        (center[0] + 1.0 + offset[0], center[1] + offset[1]),
                    ],
                ),
                (
                    "vertical",
                    [
                        (center[0] + offset[0], center[1] - 1.0 + offset[1]),
                        (center[0] + offset[0], center[1] + 1.0 + offset[1]),
                    ],
                ),
            ):
                contours.append(
                    converter.RegistrationMarkTrail(
                        points,
                        registration_mark_id=mark_name,
                        registration_mark_arm=arm,
                        registration_mark_center_mm=center,
                        registration_mark_pen_offset_mm=offset,
                    )
                )
        gcode = converter.contours_to_gcode(
            contours,
            gcode_settings,
        )
        return {
            "contours": [[(0.0, 0.0), (1.0, 1.0)], [(1.0, 1.0), (2.0, 2.0)]],
            "moves": moves,
            "gcode": gcode,
            "stats": {},
        }

    def export_program_set(self, entries, base_path=None, default_base=""):
        del base_path, default_base
        written = []
        for label, gcode in entries:
            path = str(Path(self._folder) / f"art-cmyk-{label}.gcode")
            Path(path).write_text(gcode, encoding="utf-8")
            self.saved_labels.append(label)
            self.saved_paths[label] = path
            written.append(path)
        return written


class SharedProgramHost(FakeHost):
    """Exercise the parse-once shared-A worker path without Qt planning."""

    def fit_frame_contours(self, _settings):
        return []

    def fitted_settings(self, settings, _contours):
        return settings

    def load_contours(
        self,
        svg_path,
        settings,
        cancel_check=None,
        notice=None,
        fill=True,
    ):
        del cancel_check, notice, fill
        return converter.read_svg(svg_path, settings)

    def analyze_program(self, svg_path, settings, cancel_check=None):
        contours = converter.read_svg(svg_path, settings)
        plan = converter.plan_program(
            contours,
            settings,
            cancel_check,
        )
        gcode = converter.contours_to_gcode(
            contours,
            settings,
            plan,
            {},
        )
        return {
            "settings": settings,
            "contours": plan["contours"],
            "moves": [],
            "gcode": gcode,
            "stats": {},
            "bed_compensation": plan["bed_compensation"],
            "wave_baseline_grid": plan["wave_baseline_grid"],
        }


if __name__ == "__main__":
    unittest.main()
