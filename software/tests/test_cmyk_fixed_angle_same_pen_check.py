"""The single-pen fixed-angle geometry diagnostic."""

import importlib.util
import math
from pathlib import Path
import re
import unittest


ROOT = Path(__file__).resolve().parents[2]
GENERATOR = ROOT / "tools" / "make_cmyk_fixed_angle_same_pen_check.py"


def load_generator():
    spec = importlib.util.spec_from_file_location(
        "make_cmyk_fixed_angle_same_pen_check",
        GENERATOR,
    )
    module = importlib.util.module_from_spec(spec)
    assert spec.loader is not None
    spec.loader.exec_module(module)
    return module


class CmykFixedAngleSamePenCheckTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.module = load_generator()
        cls.lines, cls.statistics = cls.module.build_program()
        cls.text = "\n".join(cls.lines)

    def test_uses_production_fixed_angles_and_stays_in_14_inch_area(self):
        self.assertEqual(self.statistics["rings"], 4.0)
        self.assertEqual(self.statistics["stations"], 32.0)
        self.assertEqual(self.statistics["strokes"], 64.0)
        self.assertAlmostEqual(
            self.statistics["maximum_centerline_radius_mm"],
            171.5,
            places=6,
        )
        self.assertAlmostEqual(
            self.statistics["maximum_ink_radius_mm"],
            171.975,
            places=6,
        )
        self.assertLess(self.statistics["maximum_ink_radius_mm"], 177.8)

        self.assertIn(
            "(ring Y: bed 22.5 deg, motor A 270.7479 deg, paper radius 169.0 mm)",
            self.text,
        )
        self.assertIn(
            "(ring C: bed 45.0 deg, motor A 541.4958 deg, paper radius 156.0 mm)",
            self.text,
        )
        self.assertIn(
            "(ring M: bed 67.5 deg, motor A 812.2437 deg, paper radius 143.0 mm)",
            self.text,
        )
        self.assertIn(
            "(ring K: bed 0.0 deg, motor A 0.0000 deg, paper radius 130.0 mm)",
            self.text,
        )

    def test_a_axis_returns_to_a0_between_rings_and_never_moves_while_drawing(self):
        a_moves = [
            float(match.group(1))
            for line in self.lines
            if (match := re.match(r"^G1 X0 Y0 A(-?[\d.]+) F", line))
        ]
        self.assertEqual(
            a_moves,
            [0.0, 270.7479, 0.0, 541.4958, 0.0, 812.2437, 0.0],
        )

        draw_moves = [line for line in self.lines if "(draw)" in line]
        self.assertEqual(len(draw_moves), 64)
        self.assertTrue(all(" A" not in line for line in draw_moves))
        self.assertTrue(all(" F1000 " in line for line in draw_moves))

    def test_each_station_is_a_five_millimetre_cross(self):
        by_ring = {}
        current_ring = None
        last_travel = None
        checked_arms = 0
        for line in self.lines:
            if line.startswith("(ring ") and "station" not in line:
                current_ring = line.split()[1].rstrip(":")
                by_ring[current_ring] = []
            elif line.startswith("G1 X") and "(travel)" in line:
                match = re.match(r"^G1 X(-?[\d.]+) Y(-?[\d.]+)", line)
                self.assertIsNotNone(match)
                last_travel = (float(match.group(1)), float(match.group(2)))
            elif "(draw)" in line:
                self.assertIsNotNone(last_travel)
                match = re.match(r"^G1 X(-?[\d.]+) Y(-?[\d.]+) F", line)
                self.assertIsNotNone(match)
                end = (float(match.group(1)), float(match.group(2)))
                length = math.hypot(
                    end[0] - last_travel[0],
                    end[1] - last_travel[1],
                )
                self.assertAlmostEqual(length, 5.0, places=3)
                by_ring[current_ring].append(end[0])
                checked_arms += 1
                last_travel = None

        for ring in ("Y", "C", "M", "K"):
            self.assertEqual(len(by_ring[ring]), 16)
        self.assertEqual(checked_arms, 64)


if __name__ == "__main__":
    unittest.main()
