"""Main-tab four-file export with stationary per-colour sine angles."""

import dataclasses
import importlib.util
import json
import math
import os
import re
import sys
import tempfile
import unittest
from pathlib import Path


os.environ.setdefault("QT_QPA_PLATFORM", "offscreen")
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

try:
    from PySide6.QtWidgets import QApplication

    HAVE_QT = True
except Exception:  # pragma: no cover - core tests still run
    HAVE_QT = False


def _load_app_module():
    path = Path(__file__).resolve().parents[1] / "qt_svg_to_gcode.pyw"
    spec = importlib.util.spec_from_file_location(
        "qt_svg_to_gcode_layer_set_test",
        path,
    )
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def _write_svg(path, phase):
    rows = []
    for row in range(5):
        y = 40.0 + row * 10.0
        commands = ["M20 0"]
        commands[0] = f"M20 {y:.3f}"
        for index in range(1, 41):
            x = 20.0 + index * 4.0
            wave = 1.2 * math.sin(index * 0.31 + row * 0.2 + phase)
            commands.append(f"L{x:.3f} {y + wave:.3f}")
        rows.append(
            '<path d="%s" fill="none" stroke="#000000"/>'
            % " ".join(commands)
        )
    Path(path).write_text(
        '<svg xmlns="http://www.w3.org/2000/svg" '
        'width="200mm" height="200mm" viewBox="0 0 200 200">'
        "<g>%s</g></svg>" % "".join(rows),
        encoding="utf-8",
    )


@unittest.skipUnless(HAVE_QT, "PySide6 is not installed")
class LayerSetUiTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.app = QApplication.instance() or QApplication([])
        cls.module = _load_app_module()

    def test_shared_page_settings_are_taken_from_the_svg_page(self):
        with tempfile.TemporaryDirectory(prefix="layer-set-pages-") as folder:
            paths = []
            for index in range(4):
                path = Path(folder) / f"pen{index + 1}.svg"
                _write_svg(path, index * 0.2)
                paths.append(str(path))
            other = Path(folder) / "wrong-page.svg"
            other.write_text(
                '<svg xmlns="http://www.w3.org/2000/svg" '
                'width="210mm" height="200mm" viewBox="0 0 210 200"/>',
                encoding="utf-8",
            )

            window = self.module.MainWindow()
            self.addCleanup(window.close)
            window.fields["fit_mode"].setCurrentIndex(
                window.fields["fit_mode"].findData("manual")
            )
            window.fields["scale"].setText("0.95")

            settings = window.shared_layer_set_settings(paths)

            self.assertEqual(settings.frame_center_mm, (95.0, 95.0))
            self.assertEqual(settings.fit_frame_mm, (0.0, 0.0, 200.0, 200.0))
            with self.assertRaisesRegex(ValueError, "same page size"):
                window.shared_layer_set_settings(
                    paths[:3] + [str(other)]
                )

    def test_the_main_tab_exposes_the_layer_set_command(self):
        window = self.module.MainWindow()
        self.addCleanup(window.close)
        self.assertEqual(
            window.layer_set_button.text(),
            "Convert 4-Layer SVG Set...",
        )
        titles = {
            action.text().replace("&", "")
            for action in window.findChildren(self.module.QAction)
        }
        self.assertIn("Convert 4-Layer SVG Set...", titles)

    def test_one_action_writes_four_files_with_fixed_colour_angles(self):
        with tempfile.TemporaryDirectory(prefix="layer-set-save-") as folder:
            paths = []
            for index in range(4):
                path = Path(folder) / f"pen{index + 1}.svg"
                _write_svg(path, index * 0.2)
                paths.append(str(path))

            window = self.module.MainWindow()
            self.addCleanup(window.close)
            window.fields["fit_mode"].setCurrentIndex(
                window.fields["fit_mode"].findData("manual")
            )
            window.fields["scale"].setText("0.95")
            settings = window.shared_layer_set_settings(paths)
            settings = dataclasses.replace(
                settings,
                bed_compensation_path="",
                tolerance=0.05,
                theta_center_hold_diameter_mm=0.0,
                theta_reversal_park_mm=0.0,
            )
            output_stem = str(Path(folder) / "shared-test")
            results = []
            errors = []
            worker = self.module.LayerSetWorker(
                window,
                paths,
                output_stem,
                settings,
            )
            worker.finished.connect(results.append)
            worker.failed.connect(errors.append)

            worker.run()

            self.assertEqual(errors, [])
            self.assertEqual(len(results), 1)
            result = results[0]
            self.assertEqual(set(result["files"]), set("cmyk"))
            identities = {}
            for channel, path in result["files"].items():
                self.assertTrue(Path(path).is_file())
                text = Path(path).read_text(encoding="utf-8")
                self.assertIn("fixed A angle", text)
                angle = self.module.converter.WAVE_FIXED_BED_ANGLES_DEG[
                    channel
                ]
                expected_motor = angle * settings.theta_drive_ratio
                match = re.search(
                    r"fixed bed start .*?= "
                    r"(-?\d+(?:\.\d+)?) motor deg",
                    text,
                )
                self.assertIsNotNone(match)
                self.assertAlmostEqual(
                    float(match.group(1)),
                    expected_motor,
                    places=3,
                )
                identities[channel] = (
                    self.module.converter.gcode_program_identity(text)[
                        "a_schedule_identity"
                    ]
                )
            self.assertEqual(len(set(identities.values())), 4)
            manifest = json.loads(
                Path(result["manifest"]).read_text(encoding="utf-8")
            )
            self.assertEqual(manifest["kind"], "fixed-angle-layer-set")
            self.assertEqual(
                manifest["fixed_bed_angles_deg"],
                self.module.converter.WAVE_FIXED_BED_ANGLES_DEG,
            )


if __name__ == "__main__":
    unittest.main()
