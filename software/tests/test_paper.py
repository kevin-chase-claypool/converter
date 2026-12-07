"""Physical paper presets and three-hole pen keep-out clipping."""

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


class PaperClippingTests(unittest.TestCase):
    def test_page_boundary_insets_the_pen_centerline(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            pen_diameter_mm=0.2,
        )
        clipped = converter.clip_contours_to_paper(
            [[(-10.0, 100.0), (230.0, 100.0)]],
            settings,
        )

        self.assertEqual(len(clipped), 1)
        self.assertAlmostEqual(clipped[0][0][0], 0.1)
        self.assertAlmostEqual(clipped[0][-1][0], 215.8)

    def test_center_hole_splits_a_crossing_line(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            three_hole_clearance_mm=4.0,
            pen_diameter_mm=0.2,
        )
        clipped = converter.clip_contours_to_paper(
            [[(0.0, 139.7), (30.0, 139.7)]],
            settings,
        )

        self.assertEqual(len(clipped), 2)
        self.assertAlmostEqual(clipped[0][0][0], 0.1)
        self.assertAlmostEqual(clipped[0][-1][0], 12.7 - 7.275)
        self.assertAlmostEqual(clipped[1][0][0], 12.7 + 7.275)
        self.assertAlmostEqual(clipped[1][-1][0], 30.0)

    def test_a_stroke_entirely_inside_the_keepout_is_removed(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            three_hole_punch_keepout=True,
            pen_diameter_mm=0.2,
        )

        self.assertEqual(
            converter.clip_contours_to_paper(
                [[(10.0, 138.0), (15.0, 141.0)]],
                settings,
            ),
            [],
        )

    def test_clipping_preserves_a_fill_trail_tag(self):
        settings = converter.Settings(
            paper_preset="letter_portrait",
            pen_diameter_mm=0.2,
        )
        clipped = converter.clip_contours_to_paper(
            [converter.FillTrail([(-5.0, 10.0), (20.0, 10.0)])],
            settings,
        )

        self.assertEqual(len(clipped), 1)
        self.assertIsInstance(clipped[0], converter.FillTrail)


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
            "(paper U.S. Letter portrait 215.9 x 279.4 mm, "
            "3-hole keep-out 7.275 mm radius)",
            gcode,
        )


if __name__ == "__main__":
    unittest.main()
