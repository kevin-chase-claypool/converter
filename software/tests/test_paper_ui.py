"""Qt exposure of the Letter paper and three-hole keep-out options."""

import importlib.util
import os
import sys
import unittest
from pathlib import Path


os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

try:
    from PySide6.QtWidgets import QApplication

    HAVE_QT = True
except Exception:  # pragma: no cover - core tests still run without PySide6
    HAVE_QT = False


def _load_app_module():
    path = Path(__file__).resolve().parents[1] / "qt_svg_to_gcode.pyw"
    spec = importlib.util.spec_from_file_location(
        "qt_svg_to_gcode_paper_test",
        path,
    )
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


@unittest.skipUnless(HAVE_QT, "PySide6 is not installed")
class PaperUiTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app = QApplication.instance() or QApplication([])
        cls.module = _load_app_module()

    def setUp(self):
        self.window = self.module.MainWindow()

    def tearDown(self):
        self.window.close()
        self.app.processEvents()

    def test_machine_group_exposes_letter_and_three_hole_options(self):
        paper = self.window.fields["paper_preset"]
        choices = [
            paper.itemData(index) for index in range(paper.count())
        ]
        self.assertEqual(
            choices,
            ["source", "letter_portrait", "letter_landscape"],
        )
        self.assertIn(
            "8.5 x 11 in",
            paper.itemText(paper.findData("letter_portrait")),
        )
        self.assertFalse(self.window.three_hole_punch_keepout.isEnabled())
        side = self.window.fields["three_hole_side"]
        self.assertEqual(
            [side.itemData(index) for index in range(side.count())],
            ["primary", "mirrored"],
        )
        self.assertFalse(side.isEnabled())

    def test_enabling_keepout_selects_letter_and_updates_fit_labels(self):
        self.window.three_hole_punch_keepout.setChecked(True)
        self.app.processEvents()

        self.assertEqual(
            self.window.fields["paper_preset"].currentData(),
            "letter_portrait",
        )
        self.assertTrue(self.window.three_hole_punch_keepout.isEnabled())
        self.assertTrue(
            self.window.fields["three_hole_side"].isEnabled()
        )
        self.assertEqual(
            self.window.fields["fit_mode"].itemText(0),
            "Fill safe paper (auto)",
        )
        self.assertEqual(
            self.window.fill_bed_button.text(),
            "Fill safe paper",
        )
        settings = self.window.settings()
        self.assertTrue(settings.three_hole_punch_keepout)
        self.assertEqual(settings.paper_preset, "letter_portrait")
        self.assertEqual(settings.three_hole_side, "primary")

    def test_returning_to_source_page_clears_keepout(self):
        self.window.three_hole_punch_keepout.setChecked(True)
        source_index = self.window.fields["paper_preset"].findData("source")
        self.window.fields["paper_preset"].setCurrentIndex(source_index)
        self.app.processEvents()

        self.assertFalse(self.window.three_hole_punch_keepout.isChecked())
        self.assertFalse(self.window.three_hole_punch_keepout.isEnabled())
        self.assertEqual(
            self.window.fields["fit_mode"].itemText(0),
            "Fill bed (auto)",
        )

    def test_safe_paper_fit_scales_and_offsets_the_whole_page(self):
        self.window.three_hole_punch_keepout.setChecked(True)
        settings = self.window.settings()
        page = [
            [
                (0.0, 0.0),
                (215.9, 0.0),
                (215.9, 279.4),
                (0.0, 279.4),
                (0.0, 0.0),
            ]
        ]

        fitted = self.window.fitted_settings(settings, page)

        self.assertLess(fitted.scale, settings.scale)
        self.assertGreater(fitted.artwork_offset_x_mm, 0.0)
        self.assertNotEqual(
            (fitted.artwork_offset_x_mm, fitted.artwork_offset_y_mm),
            (settings.artwork_offset_x_mm, settings.artwork_offset_y_mm),
        )

    def test_preview_draws_physical_holes_and_expanded_pen_gaps(self):
        self.window.three_hole_punch_keepout.setChecked(True)
        side = self.window.fields["three_hole_side"]
        side.setCurrentIndex(side.findData("mirrored"))
        settings = self.window.settings()
        preview = self.window.gl_preview
        preview.settings = settings
        preview.contours = [[(20.0, 20.0), (30.0, 20.0)]]
        preview.moves = []
        preview.override_center = (0.0, 0.0)

        preview.rebuild_cache()

        self.assertEqual(preview.vertex_counts["paper_safe_outline"], 8)
        self.assertEqual(preview.vertex_counts["paper_holes"], 3 * 144)
        self.assertEqual(preview.vertex_counts["paper_keepouts"], 3 * 144)
        hole_x = preview.vertex_arrays["paper_holes"][0::2]
        self.assertTrue(all(value > 90.0 for value in hole_x))


if __name__ == "__main__":
    unittest.main()
