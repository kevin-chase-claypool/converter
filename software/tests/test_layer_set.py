"""Shared page and A-trajectory planning for separate multi-pass programs."""

import dataclasses
import math
import re
import sys
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter


def _wave_layer(row_gap, amplitude, phase):
    layers = []
    for row in range(7):
        y = -12.0 + row * row_gap
        points = []
        for index in range(81):
            x = -90.0 + index * 2.25
            points.append(
                (
                    x,
                    y
                    + amplitude
                    * math.sin(index * 0.23 + row * 0.31 + phase),
                )
            )
        layers.append(points)
    return layers


def _settings(**overrides):
    values = dict(
        scale=1.0,
        tolerance=0.05,
        feed_rate=700.0,
        travel_rate=3000.0,
        theta_mode="optimized",
        theta_center_hold_diameter_mm=0.0,
        theta_reversal_park_mm=0.0,
        bed_compensation_path="",
        frame_center_mm=(0.0, 0.0),
        machine_reach_radius_mm=180.0,
    )
    values.update(overrides)
    return dataclasses.replace(converter.Settings(), **values)


def _emitted_drawing_a_values(gcode):
    values = []
    pattern = re.compile(r"(?<!\S)A(-?\d+(?:\.\d+)?)(?=\s|$)")
    for line in gcode.splitlines():
        if not line.startswith("G1 "):
            continue
        match = pattern.search(line)
        if match is not None:
            values.append(float(match.group(1)))
    return values


class SharedLayerTrajectoryTests(unittest.TestCase):
    def test_every_ink_samples_the_same_a_trajectory(self):
        layers = {
            "c": _wave_layer(4.0, 0.25, 0.0),
            "m": _wave_layer(4.0, 1.8, 0.7),
            "y": _wave_layer(4.0, 0.9, 1.4),
            "k": _wave_layer(4.0, 0.4, 2.1),
        }

        result = converter.plan_layer_set(layers, _settings())
        schedule = result["schedule"]

        self.assertIsNotNone(schedule)
        self.assertEqual(
            {
                program["settings"].a_schedule_identity
                for program in result["programs"].values()
            },
            {"shared-a-" + schedule["fingerprint"]},
        )

        for program in result["programs"].values():
            for _planned, points, thetas, strategies in program[
                "plan"
            ]["planned_jobs"]:
                expected = converter.wave_row_thetas(points, schedule)
                self.assertEqual(len(thetas), len(points))
                for actual, wanted in zip(thetas, expected):
                    self.assertAlmostEqual(actual, wanted, places=9)
                self.assertEqual(len(strategies), max(0, len(points) - 1))

    def test_every_program_obeys_the_common_machine_boundary(self):
        layers = {
            "c": _wave_layer(4.0, 0.25, 0.0),
            "m": _wave_layer(4.0, 1.8, 0.7),
            "y": _wave_layer(4.0, 0.9, 1.4),
            "k": _wave_layer(4.0, 0.4, 2.1),
        }
        settings = _settings(machine_reach_radius_mm=60.0)

        result = converter.plan_layer_set(layers, settings)

        identities = {
            channel: converter.gcode_program_identity(program["gcode"])
            for channel, program in result["programs"].items()
        }
        self.assertEqual(
            {identity["frame_center_mm"] for identity in identities.values()},
            {(0.0, 0.0)},
        )
        for program in result["programs"].values():
            metrics = converter.analyse_gcode(
                program["gcode"],
                program["settings"],
            )
            self.assertLessEqual(metrics["max_xy_radius_mm"], 60.0 + 1e-6)
            self.assertEqual(converter.preflight_problems(metrics), [])

    def test_layer_set_requires_a_shared_page_anchor(self):
        layers = {
            "c": _wave_layer(4.0, 0.25, 0.0),
            "m": _wave_layer(4.0, 1.8, 0.7),
        }
        with self.assertRaisesRegex(ValueError, "shared page frame"):
            converter.plan_layer_set(
                layers,
                _settings(frame_center_mm=None),
            )

    def test_page_offset_does_not_stationarize_emitted_a_motion(self):
        center = (200.0, 300.0)
        layers = {}
        for channel, (row_gap, amplitude, phase) in {
            "c": (4.0, 0.25, 0.0),
            "m": (4.0, 1.8, 0.7),
            "y": (4.0, 0.9, 1.4),
            "k": (4.0, 0.4, 2.1),
        }.items():
            layers[channel] = [
                [
                    (x + center[0], y + center[1])
                    for x, y in path
                ]
                for path in _wave_layer(row_gap, amplitude, phase)
            ]

        result = converter.plan_layer_set(
            layers,
            _settings(frame_center_mm=center),
        )

        for program in result["programs"].values():
            a_values = _emitted_drawing_a_values(program["gcode"])
            self.assertTrue(a_values)
            self.assertGreater(max(a_values) - min(a_values), 0.1)

    def test_fixed_angles_keep_one_stationary_picture(self):
        base = _wave_layer(4.0, 0.8, 0.3)
        layers = {
            channel: [list(path) for path in base]
            for channel in converter.CHANNELS
        }
        angles = dict(converter.WAVE_FIXED_BED_ANGLES_DEG)
        settings = _settings(frame_center_mm=(0.0, 0.0))

        result = converter.plan_fixed_angle_layer_set(
            layers,
            settings,
            angles,
        )

        centres = {}
        identities = set()
        for channel, program in result["programs"].items():
            gcode = program["gcode"]
            a_values = _emitted_drawing_a_values(gcode)
            self.assertEqual(len(a_values), 1)
            self.assertAlmostEqual(
                a_values[0],
                angles[channel] * settings.theta_drive_ratio,
                places=3,
            )
            identity = converter.gcode_program_identity(gcode)
            identities.add(identity["a_schedule_identity"])
            self.assertTrue(
                identity["a_schedule_identity"].startswith(
                    "fixed-bed-angle-"
                )
            )

            points = [
                (float(x), float(y))
                for x, y in re.findall(
                    r"^G1 X(-?\d+(?:\.\d+)?) "
                    r"Y(-?\d+(?:\.\d+)?)",
                    gcode,
                    flags=re.MULTILINE,
                )
            ]
            angle = math.radians(angles[channel])
            ca, sa = math.cos(angle), math.sin(angle)
            paper = [
                (x * ca - y * sa, x * sa + y * ca)
                for x, y in points
            ]
            centres[channel] = (
                sum(x for x, _y in paper) / len(paper),
                sum(y for _x, y in paper) / len(paper),
            )

        self.assertEqual(len(identities), len(converter.CHANNELS))
        first_channel = converter.CHANNELS[0]
        for channel in converter.CHANNELS[1:]:
            self.assertAlmostEqual(
                centres[channel][0],
                centres[first_channel][0],
                delta=0.01,
            )
            self.assertAlmostEqual(
                centres[channel][1],
                centres[first_channel][1],
                delta=0.01,
            )


if __name__ == "__main__":
    unittest.main()
