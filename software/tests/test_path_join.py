"""Conservative endpoint joining for ordinary SVG contours."""

import sys
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter


class PathJoinTests(unittest.TestCase):
    def test_intersection_router_combines_a_t_junction(self):
        contours = [
            converter.ArtworkTrail([(0.0, 0.0), (10.0, 0.0)]),
            converter.ArtworkTrail([(5.0, 0.0), (5.0, 10.0)]),
        ]

        routed, stats = converter.route_intersecting_contours(
            contours,
            tolerance_mm=0.0,
        )

        self.assertEqual(len(routed), 1)
        self.assertIsInstance(routed[0], converter.ArtworkTrail)
        self.assertEqual(stats["before"], 2)
        self.assertEqual(stats["after"], 1)
        self.assertEqual(stats["components"], 1)
        self.assertEqual(stats["junctions"], 1)
        self.assertAlmostEqual(stats["source_length_mm"], 20.0)
        self.assertAlmostEqual(stats["route_length_mm"], 25.0)
        self.assertAlmostEqual(stats["retraced_length_mm"], 5.0)

    def test_intersection_router_combines_crossing_strokes(self):
        routed, stats = converter.route_intersecting_contours(
            [
                [(0.0, 0.0), (10.0, 10.0)],
                [(0.0, 10.0), (10.0, 0.0)],
            ],
            tolerance_mm=0.0,
        )

        self.assertEqual(len(routed), 1)
        self.assertEqual(stats["components"], 1)
        self.assertEqual(stats["junctions"], 1)
        self.assertAlmostEqual(stats["source_length_mm"], 2.0 * 200.0**0.5)
        self.assertAlmostEqual(
            stats["retraced_length_mm"],
            2.0 * 50.0**0.5,
        )

    def test_intersection_router_snaps_a_hairline_t_junction(self):
        routed, stats = converter.route_intersecting_contours(
            [
                [(0.0, 0.0), (10.0, 0.0)],
                [(5.0, 0.01), (5.0, 10.0)],
            ],
            tolerance_mm=0.02,
        )

        self.assertEqual(len(routed), 1)
        self.assertEqual(stats["components"], 1)
        self.assertEqual(stats["junctions"], 1)
        self.assertAlmostEqual(stats["connector_length_mm"], 0.01)

    def test_intersection_router_does_not_bridge_a_visible_gap(self):
        routed, stats = converter.route_intersecting_contours(
            [
                [(0.0, 0.0), (10.0, 0.0)],
                [(0.0, 0.03), (10.0, 0.03)],
            ],
            tolerance_mm=0.02,
        )

        self.assertEqual(len(routed), 2)
        self.assertEqual(stats["components"], 2)
        self.assertEqual(stats["connector_length_mm"], 0.0)

    def test_touching_contours_join_without_adding_a_gap(self):
        joined, stats = converter.join_touching_contours(
            [
                [(0.0, 0.0), (10.0, 0.0)],
                [(10.0, 0.0), (10.0, 10.0)],
                [(10.0, 10.0), (0.0, 10.0)],
            ],
            tolerance_mm=0.0,
        )

        self.assertEqual(len(joined), 1)
        self.assertEqual(
            joined[0],
            [(0.0, 0.0), (10.0, 0.0), (10.0, 10.0), (0.0, 10.0)],
        )
        self.assertEqual(stats["joined"], 2)

    def test_reversed_endpoint_is_joined(self):
        joined, _stats = converter.join_touching_contours(
            [
                [(0.0, 0.0), (10.0, 0.0)],
                [(20.0, 0.0), (10.0, 0.0)],
            ],
            tolerance_mm=0.0,
        )

        self.assertEqual(len(joined), 1)
        self.assertEqual(joined[0][-1], (20.0, 0.0))

    def test_gap_larger_than_tolerance_forces_a_pen_lift(self):
        joined, stats = converter.join_touching_contours(
            [
                [(0.0, 0.0), (10.0, 0.0)],
                [(10.1, 0.0), (20.0, 0.0)],
            ],
            tolerance_mm=0.05,
        )

        self.assertEqual(len(joined), 2)
        self.assertEqual(stats["joined"], 0)

    def test_small_gap_inside_tolerance_is_joined(self):
        joined, stats = converter.join_touching_contours(
            [
                [(0.0, 0.0), (10.0, 0.0)],
                [(10.01, 0.0), (20.0, 0.0)],
            ],
            tolerance_mm=0.02,
        )

        self.assertEqual(len(joined), 1)
        self.assertEqual(stats["joined"], 1)

    def test_closed_contours_stay_separate(self):
        closed = [(0.0, 0.0), (10.0, 0.0), (0.0, 10.0), (0.0, 0.0)]
        joined, stats = converter.join_touching_contours(
            [closed, [(0.0, 0.0), (-10.0, 0.0)]],
            tolerance_mm=0.01,
        )

        self.assertEqual(len(joined), 2)
        self.assertEqual(stats["joined"], 0)

    def test_tagged_wave_rows_are_left_to_their_specialized_planner(self):
        rows = [
            converter.WaveTrail([(0.0, 0.0), (10.0, 0.0)], wave_row_index=0),
            converter.WaveTrail([(10.0, 0.0), (20.0, 0.0)], wave_row_index=0),
        ]
        joined, stats = converter.join_touching_contours(rows)

        self.assertEqual(joined, rows)
        self.assertFalse(stats["enabled"])
        self.assertEqual(stats["reason"], "tagged contours")

    def test_ink_tagged_contours_join_and_preserve_their_channel(self):
        contours = [
            converter.InkTrail([(0.0, 0.0), (10.0, 0.0)], ink="c"),
            converter.InkTrail([(10.0, 0.0), (10.0, 10.0)], ink="c"),
        ]

        joined, stats = converter.join_touching_contours(
            contours,
            tolerance_mm=0.0,
        )

        self.assertEqual(len(joined), 1)
        self.assertIsInstance(joined[0], converter.InkTrail)
        self.assertEqual(joined[0].ink, "c")
        self.assertEqual(stats["joined"], 1)

    def test_original_artwork_trails_join_but_keep_their_tag(self):
        contours = [
            converter.ArtworkTrail([(0.0, 0.0), (10.0, 0.0)]),
            converter.ArtworkTrail([(10.0, 0.0), (10.0, 10.0)]),
        ]

        joined, stats = converter.join_touching_contours(
            contours,
            tolerance_mm=0.0,
        )

        self.assertEqual(len(joined), 1)
        self.assertIsInstance(joined[0], converter.ArtworkTrail)
        self.assertEqual(stats["joined"], 1)

    def test_ink_tagged_contours_still_reduce_gcode_pen_cycles(self):
        contours = [
            converter.InkTrail([(0.0, 0.0), (10.0, 0.0)], ink="k"),
            converter.InkTrail([(10.0, 0.0), (10.0, 10.0)], ink="k"),
        ]
        settings = converter.Settings(
            theta_mode="fixed",
            bed_compensation_path="",
            flip_y=False,
            join_touching_contours=True,
            path_join_tolerance_mm=0.0,
        )

        plan = converter.plan_program(contours, settings)
        gcode = converter.contours_to_gcode(contours, settings, plan)

        self.assertEqual(len(plan["contours"]), 1)
        self.assertEqual(gcode.count("\nM3\n"), 1)
        self.assertIsInstance(plan["contours"][0], converter.InkTrail)
        self.assertEqual(plan["contours"][0].ink, "k")

    def test_mixed_ink_tags_join_within_each_ink(self):
        contours = [
            converter.InkTrail([(0.0, 0.0), (10.0, 0.0)], ink="c"),
            converter.InkTrail([(10.0, 0.0), (10.0, 10.0)], ink="c"),
            converter.InkTrail([(20.0, 0.0), (30.0, 0.0)], ink="m"),
            converter.InkTrail([(30.0, 0.0), (30.0, 10.0)], ink="m"),
        ]

        joined, stats = converter.join_touching_contours(
            contours,
            tolerance_mm=0.0,
        )

        self.assertEqual(len(joined), 2)
        self.assertEqual(
            [contour.ink for contour in joined],
            ["c", "m"],
        )
        self.assertTrue(stats["enabled"])
        self.assertEqual(stats["joined"], 2)
        self.assertEqual(stats["ink_groups"], 2)

    def test_planned_mixed_inks_keep_every_layer_after_joining(self):
        contours = [
            converter.InkTrail([(0.0, 0.0), (10.0, 0.0)], ink="c"),
            converter.InkTrail([(10.0, 0.0), (10.0, 10.0)], ink="c"),
            converter.InkTrail([(20.0, 0.0), (30.0, 0.0)], ink="k"),
            converter.InkTrail([(30.0, 0.0), (30.0, 10.0)], ink="k"),
        ]
        settings = converter.Settings(
            theta_mode="fixed",
            bed_compensation_path="",
            flip_y=False,
            join_touching_contours=True,
            path_join_tolerance_mm=0.0,
        )

        plan = converter.plan_program(contours, settings)
        gcode = converter.contours_to_gcode(contours, settings, plan)

        self.assertEqual(
            [contour.ink for contour in plan["contours"]],
            ["c", "k"],
        )
        self.assertEqual(gcode.count("\nM3\n"), 2)

    def test_gcode_has_one_pen_cycle_for_a_joined_chain(self):
        contours = [
            [(0.0, 0.0), (10.0, 0.0)],
            [(10.0, 0.0), (10.0, 10.0)],
            [(20.0, 0.0), (30.0, 0.0)],
        ]
        settings = converter.Settings(
            theta_mode="fixed",
            bed_compensation_path="",
            flip_y=False,
            join_touching_contours=True,
            path_join_tolerance_mm=0.0,
        )
        plan = converter.plan_program(contours, settings)
        gcode = converter.contours_to_gcode(contours, settings, plan)

        self.assertEqual(len(plan["contours"]), 2)
        self.assertEqual(gcode.count("\nM3\n"), 2)
        self.assertIn("(contour join 3 -> 2 contours", gcode)

    def test_intersection_router_is_opt_in_and_emits_one_pen_cycle(self):
        contours = [
            [(0.0, 0.0), (10.0, 0.0)],
            [(5.0, 0.0), (5.0, 10.0)],
        ]
        disabled = converter.Settings(
            theta_mode="fixed",
            bed_compensation_path="",
            flip_y=False,
            route_intersecting_contours=False,
        )
        disabled_plan = converter.plan_program(contours, disabled)
        disabled_gcode = converter.contours_to_gcode(
            contours,
            disabled,
            disabled_plan,
        )
        self.assertEqual(disabled_gcode.count("\nM3\n"), 2)

        enabled = converter.Settings(
            theta_mode="fixed",
            bed_compensation_path="",
            flip_y=False,
            route_intersecting_contours=True,
            path_join_tolerance_mm=0.0,
        )
        enabled_plan = converter.plan_program(contours, enabled)
        enabled_gcode = converter.contours_to_gcode(
            contours,
            enabled,
            enabled_plan,
        )

        self.assertEqual(len(enabled_plan["contours"]), 1)
        self.assertEqual(enabled_gcode.count("\nM3\n"), 1)
        self.assertIn("(intersection router 2 -> 1", enabled_gcode)

    def test_intersection_router_preserves_ink_groups(self):
        routed, stats = converter.route_intersecting_contours(
            [
                converter.InkTrail(
                    [(0.0, 0.0), (10.0, 0.0)],
                    ink="c",
                ),
                converter.InkTrail(
                    [(5.0, 0.0), (5.0, 10.0)],
                    ink="c",
                ),
                converter.InkTrail(
                    [(20.0, 0.0), (30.0, 0.0)],
                    ink="m",
                ),
            ],
            tolerance_mm=0.0,
        )

        self.assertEqual(len(routed), 2)
        self.assertEqual(
            sorted(contour.ink for contour in routed),
            ["c", "m"],
        )
        self.assertEqual(stats["ink_groups"], 2)
        self.assertEqual(stats["components"], 2)

    def test_intersection_router_leaves_semantic_trails_untouched(self):
        contours = [
            converter.WaveTrail(
                [(0.0, 0.0), (10.0, 0.0)],
                wave_row_index=0,
            ),
            converter.WaveTrail(
                [(5.0, 0.0), (5.0, 10.0)],
                wave_row_index=1,
            ),
        ]

        routed, stats = converter.route_intersecting_contours(contours)

        self.assertEqual(routed, contours)
        self.assertFalse(stats["enabled"])
        self.assertEqual(stats["reason"], "tagged contours")

    def test_join_tolerance_is_bounded(self):
        with self.assertRaisesRegex(ValueError, "path join tolerance"):
            converter.validate_settings(
                converter.Settings(path_join_tolerance_mm=5.1)
            )
        with self.assertRaisesRegex(ValueError, "physical pen width"):
            converter.validate_settings(
                converter.Settings(
                    join_touching_contours=True,
                    pen_diameter_mm=0.2,
                    path_join_tolerance_mm=0.21,
                )
            )
        with self.assertRaisesRegex(ValueError, "physical pen width"):
            converter.validate_settings(
                converter.Settings(
                    route_intersecting_contours=True,
                    pen_diameter_mm=0.2,
                    path_join_tolerance_mm=0.21,
                )
            )

    def test_setting_is_available_in_the_convert_sidebar(self):
        self.assertIn(
            ("Geometry", "join_touching_contours", "Join touching contours (keep pen down)", False),
            converter.CHECKBOX_FIELDS,
        )
        self.assertIn(
            (
                "Geometry",
                "route_intersecting_contours",
                "Route intersecting strokes (keep pen down)",
                False,
            ),
            converter.CHECKBOX_FIELDS,
        )
        geometry_fields = dict(
            (key, default)
            for group, fields in converter.TEXT_FIELD_GROUPS
            if group == "Geometry"
            for _label, key, default in fields
        )
        self.assertEqual(geometry_fields["path_join_tolerance_mm"], "0.02")


if __name__ == "__main__":
    unittest.main()
