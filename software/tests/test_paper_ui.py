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

    def test_enabling_keepout_selects_letter_and_updates_fit_labels(self):
        self.window.three_hole_punch_keepout.setChecked(True)
        self.app.processEvents()

        self.assertEqual(
            self.window.fields["paper_preset"].currentData(),
            "letter_portrait",
        )
        self.assertTrue(self.window.three_hole_punch_keepout.isEnabled())
        self.assertEqual(
            self.window.fields["fit_mode"].itemText(0),
            "Fill paper (auto)",
        )
        settings = self.window.settings()
        self.assertTrue(settings.three_hole_punch_keepout)
        self.assertEqual(settings.paper_preset, "letter_portrait")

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


if __name__ == "__main__":
    unittest.main()
