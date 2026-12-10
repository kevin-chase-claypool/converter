"""End-to-end coordinate-chain regression for one planned contour."""

import math
import re
import sys
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter


ROOT = Path(__file__).resolve().parents[2]
COMPENSATION_PATH = (
    ROOT
    / "samples"
    / "gcode"
    / "bed-error-compensation-2026-11-01-dense-v3-360mm-reach-extrapolated.json"
)

XY_RE = re.compile(
    r"^G1\s+X(?P<x>-?\d+(?:\.\d+)?)\s+Y(?P<y>-?\d+(?:\.\d+)?)"
)


def _rotate(point, angle_deg):
    angle = math.radians(angle_deg)
    cos_a = math.cos(angle)
    sin_a = math.sin(angle)
    return (
        point[0] * cos_a - point[1] * sin_a,
        point[0] * sin_a + point[1] * cos_a,
    )


def _expected_machine(point, bed_theta_deg, profile):
    rotated = _rotate(point, bed_theta_deg)
    correction = profile.correction(bed_theta_deg, point[0], point[1])
    return (rotated[0] + correction[0], rotated[1] + correction[1])


def _first_contour_motion(gcode):
    block = gcode.split("(contour 1", 1)[1]
    block = block.split("(contour 2", 1)[0]
    lines = block.splitlines()
    travel_index = next(
        index
        for index, line in enumerate(lines)
        if line.startswith("G1 X") and "(travel)" in line
    )
    travel_line = lines[travel_index]
    draw_lines = [
        line
        for line in lines[travel_index + 1 :]
        if XY_RE.match(line)
    ]
    travel_match = XY_RE.match(travel_line)
    return (
        travel_line,
        travel_match,
        draw_lines,
    )


class PlannerCoordinateChainTests(unittest.TestCase):
    def test_source_point_chain_matches_travel_pen_down_and_first_draw(self):
        profile = converter.load_bed_compensation(str(COMPENSATION_PATH))
        self.assertIsNotNone(profile)
        settings = converter.Settings(
            paper_preset="letter_portrait",
            artwork_offset_x_mm=12.5,
            artwork_offset_y_mm=-4.25,
            bed_compensation_path=str(COMPENSATION_PATH),
            theta_mode="optimized",
            theta_center_hold_diameter_mm=0.0,
            contour_order="rows_ascending",
            tolerance=0.01,
            pen_diameter_mm=0.2,
            flip_y=False,
        )
        page_center = (
            converter.LETTER_SHORT_MM / 2.0,
            converter.LETTER_LONG_MM / 2.0,
        )
        source_start = (
            page_center[0] + 25.0,
            page_center[1] - 12.0,
        )
        source_end = (
            source_start[0] + 18.0,
            source_start[1] + 7.0,
        )
        contours = [[source_start, source_end]]

        paper_start = (
            source_start[0] - page_center[0] + settings.artwork_offset_x_mm,
            source_start[1] - page_center[1] + settings.artwork_offset_y_mm,
        )
        paper_end = (
            source_end[0] - page_center[0] + settings.artwork_offset_x_mm,
            source_end[1] - page_center[1] + settings.artwork_offset_y_mm,
        )
        plan = converter.plan_program(contours, settings)
        planned_job = plan.planned_jobs[0]
        planned_start = plan.planned_jobs[0].points[0]
        planned_end = plan.planned_jobs[0].points[-1]
        expected_machine_start = _expected_machine(
            planned_start,
            planned_job.thetas[0],
            profile,
        )
        expected_machine_end = _expected_machine(
            planned_end,
            planned_job.thetas[-1],
            profile,
        )
        start_correction = profile.correction(
            planned_job.thetas[0],
            planned_start[0],
            planned_start[1],
        )
        self.assertGreater(math.hypot(*start_correction), 0.05)
        steps = converter.polar_segment_steps(
            planned_start,
            planned_end,
            plan.center,
            planned_job.thetas[0],
            planned_job.thetas[-1],
            settings.tolerance,
        )
        steps = max(
            steps,
            converter.compensation_step_count(
                planned_start,
                planned_end,
                planned_job.thetas[0],
                planned_job.thetas[-1],
                plan.center,
                profile,
                settings.tolerance,
            ),
        )
        self.assertGreater(steps, 1)
        first_t = 1.0 / steps
        first_bed_point = (
            planned_start[0]
            + first_t * (planned_end[0] - planned_start[0]),
            planned_start[1]
            + first_t * (planned_end[1] - planned_start[1]),
        )
        first_theta = planned_job.thetas[0] + first_t * (
            planned_job.thetas[-1] - planned_job.thetas[0]
        )
        expected_first_draw = _expected_machine(
            first_bed_point,
            first_theta,
            profile,
        )
        gcode = converter.contours_to_gcode(
            contours,
            settings,
            program_plan=plan,
        )
        (
            _travel_line,
            travel_match,
            draw_lines,
        ) = _first_contour_motion(gcode)
        travel_xy = (
            float(travel_match.group("x")),
            float(travel_match.group("y")),
        )
        pen_down_xy = travel_xy
        first_draw_match = XY_RE.match(draw_lines[0])
        last_draw_match = XY_RE.match(draw_lines[-1])
        first_draw_xy = (
            float(first_draw_match.group("x")),
            float(first_draw_match.group("y")),
        )
        last_draw_xy = (
            float(last_draw_match.group("x")),
            float(last_draw_match.group("y")),
        )

        moves = converter.build_preview_moves(
            contours,
            settings,
            program_plan=plan,
        )
        preview_travel = next(move for move in moves if move["type"] == "travel")
        preview_pen_down = next(move for move in moves if move["type"] == "pen_down")
        preview_draws = [
            move
            for move in moves
            if move["type"] == "draw" and move["contour"] == 0
        ]

        tolerance = 1e-4
        checks = (
            ("source -> paper start", paper_start, planned_start),
            ("paper -> planned bed start", paper_start, planned_start),
            (
                "planned bed -> machine start",
                expected_machine_start,
                travel_xy,
            ),
            (
                "travel endpoint -> pen-down start",
                preview_travel["end"],
                preview_pen_down["start"],
            ),
            (
                "pen-down -> G-code travel endpoint",
                pen_down_xy,
                travel_xy,
            ),
            (
                "planned bed -> first subdivided machine point",
                expected_first_draw,
                first_draw_xy,
            ),
            (
                "planned bed -> final machine end",
                expected_machine_end,
                last_draw_xy,
            ),
            (
                "G-code first draw -> preview first draw",
                first_draw_xy,
                preview_draws[0]["end"],
            ),
            (
                "planned bed start -> preview bed start",
                planned_start,
                preview_travel["bed_end"],
            ),
            (
                "planned bed end -> preview bed end",
                planned_end,
                preview_draws[-1]["bed_end"],
            ),
        )
        failures = []
        for label, expected, actual in checks:
            delta = math.hypot(actual[0] - expected[0], actual[1] - expected[1])
            if delta > tolerance:
                failures.append(
                    "%s expected=(%.6f, %.6f) actual=(%.6f, %.6f) "
                    "delta=%.6f mm"
                    % (
                        label,
                        expected[0],
                        expected[1],
                        actual[0],
                        actual[1],
                        delta,
                    )
                )
        self.assertEqual(
            [],
            failures,
            "planner coordinate chain diverged:\n"
            + "\n".join(failures)
            + "\nG-code motion:\n"
            + _travel_line
            + "\n"
            + "\n".join(draw_lines[:3]),
        )


if __name__ == "__main__":
    unittest.main()
