"""The four-file single-pen fixed-angle inter-file-park diagnostic."""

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
        cls.programs, cls.statistics = cls.module.build_programs()

    def test_emits_four_independent_production_angle_files(self):
        self.assertEqual(
            list(self.programs),
            [
                "01-yellow-22p5.gcode",
                "02-cyan-45.gcode",
                "03-magenta-67p5.gcode",
                "04-black-0.gcode",
            ],
        )
        self.assertEqual(self.statistics["files"], 4.0)
        self.assertEqual(self.statistics["rings"], 4.0)
        self.assertEqual(self.statistics["stations"], 32.0)
        self.assertEqual(self.statistics["strokes"], 32.0)
        self.assertLess(self.statistics["maximum_ink_radius_mm"], 177.8)
        self.assertGreater(
            self.statistics["maximum_ink_radius_mm"],
            171.9,
        )

        expected_angles = {
            "01-yellow-22p5.gcode": (22.5, 270.7479, 169.0),
            "02-cyan-45.gcode": (45.0, 541.4958, 156.0),
            "03-magenta-67p5.gcode": (67.5, 812.2437, 143.0),
            "04-black-0.gcode": (0.0, None, 130.0),
        }
        for filename, (bed, motor, radius) in expected_angles.items():
            with self.subTest(filename=filename):
                text = "\n".join(self.programs[filename])
                self.assertIn(
                    "paper radius %.1f mm" % radius,
                    text,
                )
                self.assertIn(
                    "bed %.1f deg" % bed,
                    text,
                )
                if motor is None:
                    self.assertNotIn(
                        "G1 X0 Y0 A812",
                        text,
                    )
                else:
                    self.assertIn(
                        "G1 X0 Y0 A%s F3000" % motor,
                        text,
                    )

    def test_every_file_uses_exact_production_preamble_and_park_epilogue(self):
        for filename, lines in self.programs.items():
            with self.subTest(filename=filename):
                protocol_start = lines.index("G21")
                self.assertEqual(
                    lines[protocol_start:protocol_start + 8],
                    [
                        "G21",
                        "G90",
                        "G94",
                        "G17",
                        "G54",
                        "G0 F3000",
                        "M5",
                        "G65 P115 Q0 A1 W2",
                    ],
                )
                self.assertEqual(lines.count("M2"), 1)
                self.assertEqual(
                    lines[-6:],
                    [
                        "M65 P0",
                        "G4 P3.0",
                        "G65 P115 Q0 A3 W1",
                        "M64 P0",
                        "G53 G1 X-10 Y-436 F3000 (park home)",
                        "M2",
                    ],
                )

    def test_each_file_has_eight_interleaved_squares_and_no_drawing_rotation(self):
        for filename, lines in self.programs.items():
            with self.subTest(filename=filename):
                protocol = lines[lines.index("(common origin)"):]
                self.assertEqual(protocol.count("M3"), 8)
                self.assertEqual(protocol.count("M5"), 8)
                self.assertEqual(
                    lines.count("G65 P115 Q1 B12 A1 W2"),
                    8,
                )
                self.assertEqual(
                    lines.count("G65 P115 Q1 A1 W2"),
                    8,
                )
                draw_moves = [line for line in lines if "(draw)" in line]
                self.assertEqual(len(draw_moves), 32)
                self.assertTrue(
                    all(" A" not in line for line in draw_moves)
                )
                for station in range(8):
                    angle = 22.5 + station * 45.0
                    self.assertIn(
                        "station %d at %.1f deg"
                        % (station + 1, angle),
                        "\n".join(lines),
                    )

    def test_each_square_is_closed_with_four_millimetre_edges(self):
        for filename, lines in self.programs.items():
            with self.subTest(filename=filename):
                contours = []
                current = None
                travel = None
                for line in lines:
                    if line.startswith("G1 X") and "(travel)" in line:
                        match = re.match(
                            r"^G1 X(-?[\d.]+) Y(-?[\d.]+)",
                            line,
                        )
                        self.assertIsNotNone(match)
                        travel = (
                            float(match.group(1)),
                            float(match.group(2)),
                        )
                    elif line == "M3":
                        self.assertIsNotNone(travel)
                        current = [travel]
                    elif "(draw)" in line:
                        match = re.match(
                            r"^G1 X(-?[\d.]+) Y(-?[\d.]+) F",
                            line,
                        )
                        self.assertIsNotNone(match)
                        current.append(
                            (
                                float(match.group(1)),
                                float(match.group(2)),
                            )
                        )
                    elif line == "M5" and current is not None:
                        self.assertIsNotNone(current)
                        self.assertEqual(len(current), 5)
                        self.assertEqual(current[0], current[-1])
                        contours.append(current)
                        current = None
                self.assertEqual(len(contours), 8)
                for contour in contours:
                    for first, second in zip(contour, contour[1:]):
                        self.assertAlmostEqual(
                            math.hypot(
                                second[0] - first[0],
                                second[1] - first[1],
                            ),
                            4.0,
                            places=3,
                        )


class CmykFixedAngleColorPenCheckTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.module = load_generator()
        cls.programs, cls.statistics = cls.module.build_color_pen_programs()

    def test_emits_four_actual_color_pen_files(self):
        self.assertEqual(
            list(self.programs),
            [
                "01-yellow-22p5.gcode",
                "02-cyan-45.gcode",
                "03-magenta-67p5.gcode",
                "04-black-0.gcode",
            ],
        )
        expected = (
            ("YELLOW", "Y", 22.5, "169.0", "270.7479"),
            ("CYAN", "C", 45.0, "156.0", "541.4958"),
            ("MAGENTA", "M", 67.5, "143.0", "812.2437"),
            ("BLACK", "K", 0.0, "130.0", None),
        )
        for (filename, lines), (pen, ring, bed, radius, motor) in zip(
            self.programs.items(),
            expected,
        ):
            with self.subTest(filename=filename):
                text = "\n".join(lines)
                self.assertIn("actual 0.95 mm %s pen" % pen.capitalize(), text)
                self.assertIn(
                    "ring %s with %s pen: bed %.1f deg"
                    % (ring, pen.capitalize(), bed),
                    text,
                )
                self.assertIn("paper radius %s mm" % radius, text)
                if motor is not None:
                    self.assertIn(
                        "G1 X0 Y0 A%s F3000" % motor,
                        text,
                    )
                self.assertNotIn("G65 P113", text)
        self.assertEqual(self.statistics["files"], 4.0)
        self.assertEqual(self.statistics["rings"], 4.0)
        self.assertEqual(self.statistics["stations"], 32.0)
        self.assertEqual(self.statistics["strokes"], 32.0)
        self.assertLess(self.statistics["maximum_ink_radius_mm"], 177.8)

    def test_every_color_file_has_exact_park_lifecycle_and_interleaved_phase(self):
        expected_epilogue = [
            "M65 P0",
            "G4 P3.0",
            "G65 P115 Q0 A3 W1",
            "M64 P0",
            "G53 G1 X-10 Y-436 F3000 (park home)",
            "M2",
        ]
        for filename, lines in self.programs.items():
            with self.subTest(filename=filename):
                self.assertEqual(lines.index("G21") >= 0, True)
                self.assertEqual(lines[-6:], expected_epilogue)
                self.assertEqual(lines.count("M2"), 1)
                text = "\n".join(lines)
                for station in range(8):
                    angle = 11.25 + station * 45.0
                    self.assertIn(
                        "station %d at %.2f deg"
                        % (station + 1, angle),
                        text,
                    )
                protocol = lines[lines.index("(common origin)"):]
                self.assertEqual(protocol.count("M3"), 8)
                self.assertEqual(protocol.count("M5"), 8)
                self.assertEqual(
                    protocol.count("G65 P115 Q1 B12 A1 W2"),
                    8,
                )
                self.assertEqual(
                    protocol.count("G65 P115 Q1 A1 W2"),
                    8,
                )

    def test_each_marker_is_a_closed_equilateral_triangle(self):
        expected_side = 2.5 * math.sqrt(3.0)
        for filename, lines in self.programs.items():
            with self.subTest(filename=filename):
                contours = []
                current = None
                travel = None
                for line in lines:
                    if line.startswith("G1 X") and "(travel)" in line:
                        match = re.match(
                            r"^G1 X(-?[\d.]+) Y(-?[\d.]+)",
                            line,
                        )
                        self.assertIsNotNone(match)
                        travel = (
                            float(match.group(1)),
                            float(match.group(2)),
                        )
                    elif line == "M3":
                        self.assertIsNotNone(travel)
                        current = [travel]
                    elif "(draw)" in line:
                        self.assertNotIn(" A", line)
                        match = re.match(
                            r"^G1 X(-?[\d.]+) Y(-?[\d.]+) F",
                            line,
                        )
                        self.assertIsNotNone(match)
                        current.append(
                            (
                                float(match.group(1)),
                                float(match.group(2)),
                            )
                        )
                    elif line == "M5" and current is not None:
                        self.assertEqual(len(current), 4)
                        self.assertEqual(current[0], current[-1])
                        contours.append(current)
                        current = None
                self.assertEqual(len(contours), 8)
                for contour in contours:
                    for first, second in zip(contour, contour[1:]):
                        self.assertAlmostEqual(
                            math.hypot(
                                second[0] - first[0],
                                second[1] - first[1],
                            ),
                            expected_side,
                            places=3,
                        )


if __name__ == "__main__":
    unittest.main()
