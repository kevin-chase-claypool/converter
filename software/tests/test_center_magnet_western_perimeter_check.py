"""Center-magnet western-perimeter tape-measure program."""

import importlib.util
import math
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]
GENERATOR = (
    ROOT
    / "tools"
    / "make_center_magnet_western_perimeter_check.py"
)


def load_generator():
    spec = importlib.util.spec_from_file_location(
        "make_center_magnet_western_perimeter_check",
        GENERATOR,
    )
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module


class CenterMagnetWesternPerimeterCheckTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.module = load_generator()
        cls.lines, cls.measurements = cls.module.build_program()
        cls.text = "\n".join(cls.lines)

    def test_sixteen_22p5_degree_turns_with_seventeen_measurement_pauses(self):
        self.assertEqual(len(self.measurements), 17)
        self.assertEqual(
            [angle for angle, _motor in self.measurements],
            [22.5 * index for index in range(17)],
        )
        self.assertEqual(
            sum(line.startswith("M0 ") for line in self.lines),
            17,
        )
        for angle, motor in self.measurements:
            self.assertIn("MEASUREMENT", self.text)
            self.assertIn("bed %.1f deg" % angle, self.text)
            self.assertIn("motor A %.4f deg" % motor, self.text)

    def test_theta_ratio_and_final_full_revolution(self):
        a_moves = [
            float(match.group(1))
            for line in self.lines
            if (
                match := re.match(
                    r"^G1 A(-?[\d.]+) F",
                    line,
                )
            )
        ]
        self.assertEqual(len(a_moves), 17)
        self.assertEqual(a_moves[0], 0.0)
        self.assertAlmostEqual(a_moves[-1], 4331.9664, places=4)
        for (angle, motor), measured in zip(
            self.measurements,
            a_moves,
        ):
            self.assertTrue(
                math.isclose(
                    motor,
                    angle * 12.03324,
                    abs_tol=1e-6,
                )
            )
            self.assertAlmostEqual(measured, motor, places=4)

    def test_only_a_moves_after_xy_home_park_and_never_draws(self):
        park_index = next(
            index
            for index, line in enumerate(self.lines)
            if line.startswith("G53 G1 X-10 Y-436")
        )
        after_park = self.lines[park_index + 1 :]
        motion_lines = [
            line
            for line in after_park
            if line.startswith(("G0 ", "G1 ", "G2 ", "G3 "))
        ]
        self.assertEqual(len(motion_lines), 17)
        self.assertTrue(
            all(line.startswith("G1 A") for line in motion_lines)
        )
        self.assertNotIn("M3", self.text)
        self.assertIn("X/Y stay parked", self.text)


if __name__ == "__main__":
    unittest.main()
