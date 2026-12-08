"""Physical paper presets and lossless three-hole safe-area layout."""

import dataclasses
import sys
import unittest
from pathlib import Path


sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

import converter_core as converter


class PaperFrameTests(unittest.TestCase):
    def test_source_preset_has_no_physical_page_override(self):
        settings = converter.Settings()

        self.assertIsNone(converter.paper_frame_for_settings(settings))
        self.assertEqual(converter.paper_hole_keepouts(settings), ())

    def test_letter_orientations_report_millimetre_dimensions(self):
        portrait = converter.paper_frame_for_preset("letter_portrait")
        landscape = converter.paper_frame_for_preset("letter_landscape")

        self.assertAlmostEqual(portrait.width_mm, 215.9)
        self.assertAlmostEqual(portrait.height_mm, 279.4)
        self.assertAlmostEqual(portrait.center_mm[0], 107.95)
        self.assertAlmostEqual(portrait.center_mm[1], 139.7)
        self.assertAlmostEqual(landscape.width_mm, 279.4)
        self.assertAlmostEqual(landscape.height_mm, 215.9)

    def test_three_hole_layout_uses_standard_letter_spacing(self):
        portrait = converter.paper_frame_for_preset("letter_portrait")
        landscape = converter.paper_frame_for_preset("letter_landscape")

        self.assertEqual(
            portrait.nominal_hole_centers_mm(),
            (
                (12.7, 31.75),
                (12.7, 139.7),
                (12.7, 247.64999999999998),
            ),
        )
        self.assertEqual(
            landscape.nominal_hole_centers_mm(),
            (
                (31.75, 203.2),
                (139.7, 203.2),
                (247.64999999999998, 203.2),
            ),
        )
        self.assertEqual(
            portrait.nominal_hole_centers_mm("mirrored"),
            (
                (203.2, 31.75),
                (203.2, 139.7),
                (203.2, 247.64999999999998),
            ),
        )
        self.assertEqual(
            landscape.nominal_hole_centers_mm("mirrored"),
            (
                (31.75, 12.7),
                (139.7, 12.7),
                (247.64999999999998, 12.7),
            ),
        )

    def test_keepout_adds_clearance_and_pen_radius(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )

        holes = converter.paper_hole_keepouts(settings)

        self.assertEqual(len(holes), 3)
        self.assertAlmostEqual(holes[0][2], 3.175 + 4.0 + 0.1)


class PaperSafeAreaTests(unittest.TestCase):
    def test_portrait_safe_area_reserves_the_entire_hole_band(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )

        bounds = converter.paper_safe_bounds(settings)

        self.assertAlmostEqual(bounds[0], 19.975)
        self.assertAlmostEqual(bounds[1], 0.1)
        self.assertAlmostEqual(bounds[2], 215.8)
        self.assertAlmostEqual(bounds[3], 279.3)

    def test_landscape_safe_area_reserves_the_top_hole_band(self):
        settings = converter.Settings(
            paper_preset="letter_landscape",
            three_hole_punch_keepout=True,
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )

        bounds = converter.paper_safe_bounds(settings)

        self.assertAlmostEqual(bounds[0], 0.1)
        self.assertAlmostEqual(bounds[1], 0.1)
        self.assertAlmostEqual(bounds[2], 279.3)
        self.assertAlmostEqual(bounds[3], 195.925)

    def test_back_side_portrait_safe_area_is_on_the_left(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            three_hole_side="mirrored",
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )

        bounds = converter.paper_safe_bounds(settings)

        self.assertAlmostEqual(bounds[0], 0.1)
        self.assertAlmostEqual(bounds[1], 0.1)
        self.assertAlmostEqual(bounds[2], 195.925)
        self.assertAlmostEqual(bounds[3], 279.3)

    def test_back_side_landscape_safe_area_is_below_the_holes(self):
        settings = converter.Settings(
            paper_preset="letter_landscape",
            three_hole_punch_keepout=True,
            three_hole_side="mirrored",
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )

        bounds = converter.paper_safe_bounds(settings)

        self.assertAlmostEqual(bounds[0], 0.1)
        self.assertAlmostEqual(bounds[1], 19.975)
        self.assertAlmostEqual(bounds[2], 279.3)
        self.assertAlmostEqual(bounds[3], 215.8)

    def test_paper_fit_keeps_all_art_in_the_safe_area(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )
        contour = [
            (0.0, 0.0),
            (215.9, 0.0),
            (215.9, 279.4),
            (0.0, 279.4),
            (0.0, 0.0),
        ]

        fit = converter.paper_fit_for_contours([contour], settings)
        moved = [
            (
                x * fit.scale_factor + fit.offset_x_mm,
                y * fit.scale_factor + fit.offset_y_mm,
            )
            for x, y in contour
        ]

        converter.validate_contours_on_paper([moved], settings)
        self.assertLess(fit.scale_factor, 1.0)
        self.assertGreater(fit.offset_x_mm, 0.0)
        self.assertAlmostEqual(fit.safe_bounds_mm[0], 19.975)


class PaperValidationTests(unittest.TestCase):
    def test_manual_layout_through_a_hole_is_rejected_not_clipped(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )

        with self.assertRaisesRegex(ValueError, "three-hole pen gap"):
            converter.validate_contours_on_paper(
                [[(5.0, 139.7), (20.0, 139.7)]],
                settings,
            )

    def test_artwork_outside_the_paper_is_rejected_not_clipped(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            pen_diameter_mm=0.2,
        )

        with self.assertRaisesRegex(ValueError, "paper boundary"):
            converter.validate_contours_on_paper(
                [[(-5.0, 10.0), (20.0, 10.0)]],
                settings,
            )

    def test_back_side_hole_uses_the_right_edge_keepout(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            three_hole_side="mirrored",
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )

        with self.assertRaisesRegex(ValueError, "three-hole pen gap"):
            converter.validate_contours_on_paper(
                [[(195.0, 139.7), (210.0, 139.7)]],
                settings,
            )


class PaperPlanningTests(unittest.TestCase):
    def test_auto_fit_preserves_aspect_ratio_inside_the_page(self):
        factor = converter.fit_scale_to_paper(
            [[(0.0, 0.0), (215.9, 279.4)]],
            215.9,
            279.4,
        )

        self.assertAlmostEqual(factor, 0.98)

    def test_plan_uses_the_paper_center_not_the_ink_bbox(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            fit_mode="manual",
            scale=1.0,
            bed_compensation_path="",
        )
        plan = converter.plan_program(
            [[(50.0, 50.0), (60.0, 50.0)]],
            settings,
        )

        self.assertAlmostEqual(plan["source_center"][0], 107.95)
        self.assertAlmostEqual(plan["source_center"][1], 139.7)
        self.assertEqual(
            plan["paper_frame"].label,
            "U.S. Letter portrait",
        )

    def test_saved_header_records_paper_and_keepout_geometry(self):
        settings = converter.default_settings()
        settings = dataclasses.replace(
            settings,
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            fit_mode="manual",
            scale=1.0,
        )
        contours = [[(50.0, 50.0), (60.0, 50.0)]]
        plan = converter.plan_program(contours, settings)

        gcode = converter.contours_to_gcode(
            contours,
            settings,
            plan,
            {},
        )

        self.assertIn(
            "3-hole pen gap 7.275 mm radius, "
            "front side left/top, safe content",
            gcode,
        )

    def test_paper_header_uses_one_non_nested_gcode_comment(self):
        for side in ("primary", "mirrored"):
            with self.subTest(side=side):
                settings = converter.Settings(
                    paper_preset="letter_portrait",
                    three_hole_punch_keepout=True,
                    three_hole_side=side,
                    fit_mode="manual",
                    scale=1.0,
                    bed_compensation_path="",
                )
                contours = [[(50.0, 50.0), (60.0, 50.0)]]
                plan = converter.plan_program(contours, settings)
                gcode = converter.contours_to_gcode(
                    contours,
                    settings,
                    plan,
                    {},
                )

                comments = [
                    line
                    for line in gcode.splitlines()
                    if line.startswith("(")
                ]
                for line in comments:
                    self.assertEqual(
                        line.count("("),
                        1,
                        f"nested G-code comment: {line}",
                    )
                    self.assertEqual(
                        line.count(")"),
                        1,
                        f"nested G-code comment: {line}",
                    )

    def test_auto_fit_full_page_art_plans_without_deleting_segments(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            fit_mode="fill",
            bed_compensation_path="",
        )
        page = [
            [
                (0.0, 0.0),
                (215.9, 0.0),
                (215.9, 279.4),
                (0.0, 279.4),
                (0.0, 0.0),
            ]
        ]
        fit = converter.paper_fit_for_contours(page, settings)
        scaled = [
            [
                (
                    x * fit.scale_factor,
                    y * fit.scale_factor,
                )
                for x, y in page[0]
            ]
        ]
        fitted = dataclasses.replace(
            settings,
            scale=fit.scale_factor,
            artwork_offset_x_mm=fit.offset_x_mm,
            artwork_offset_y_mm=fit.offset_y_mm,
        )

        plan = converter.plan_program(scaled, fitted)

        self.assertEqual(len(plan["contours"]), 1)
        self.assertEqual(len(plan["contours"][0]), len(page[0]))


if __name__ == "__main__":
    unittest.main()
