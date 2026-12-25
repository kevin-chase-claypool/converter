"""Synthetic tests for provisional A-D tape rotary-motion analysis."""

from __future__ import annotations

import json
import math
from pathlib import Path
import sys
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.post_print.provisional_rotation import (
    DEFAULT_MOTOR_DEG_PER_BED_REV,
    PROVISIONAL_ROTATION_SCHEMA,
    ProvisionalRotationError,
    ProvisionalRotationObservation,
    ProvisionalRotationPolicy,
    RotationDirection,
    analyze_provisional_rotation,
    controller_work_a_to_bed_angle_deg,
    fit_image_orbit,
    normalize_orientation_deg,
    signed_angle_difference_deg,
)


def work_a_for(angle_deg, ratio=DEFAULT_MOTOR_DEG_PER_BED_REV):
    return float(angle_deg) * ratio / 360.0


def observation(
    label="A",
    *,
    direction=RotationDirection.FORWARD,
    pass_id="forward-1",
    nominal=30.0,
    actual=None,
    work_a=None,
    image=None,
    orientation=None,
):
    if work_a is None:
        work_a = work_a_for(nominal if actual is None else actual)
    return ProvisionalRotationObservation(
        label=label,
        direction=direction,
        pass_id=pass_id,
        nominal_bed_angle_deg=nominal,
        controller_work_a_deg=work_a,
        image_xy=image,
        image_orientation_deg=orientation,
    )


class ConversionAndAngularMathTests(unittest.TestCase):
    def test_controller_work_a_converts_to_unwrapped_bed_angle(self):
        self.assertAlmostEqual(
            controller_work_a_to_bed_angle_deg(DEFAULT_MOTOR_DEG_PER_BED_REV),
            360.0,
            places=12,
        )
        self.assertAlmostEqual(
            controller_work_a_to_bed_angle_deg(900.0, 1800.0),
            180.0,
            places=12,
        )
        analysis = analyze_provisional_rotation(
            (
                observation(
                    nominal=180.0,
                    work_a=900.0,
                    pass_id="custom-ratio",
                ),
            ),
            ProvisionalRotationPolicy(motor_deg_per_bed_rev=1800.0),
        )
        self.assertAlmostEqual(
            analysis.samples[0].controller_bed_angle_deg,
            180.0,
            places=12,
        )
        self.assertEqual(analysis.samples[0].angular_residual_deg, 0.0)

    def test_signed_residual_wraps_across_zero(self):
        self.assertAlmostEqual(
            signed_angle_difference_deg(0.1, 359.9),
            0.2,
            places=12,
        )
        self.assertAlmostEqual(
            signed_angle_difference_deg(359.9, 0.1),
            -0.2,
            places=12,
        )
        self.assertAlmostEqual(
            signed_angle_difference_deg(359.8, 0.0),
            -0.2,
            places=12,
        )

    def test_optical_orientation_folds_modulo_full_turn_or_square_symmetry(self):
        self.assertAlmostEqual(normalize_orientation_deg(-1.0), 359.0)
        for value in (-90.0, 0.0, 90.0, 180.0, 270.0, 450.0):
            with self.subTest(value=value):
                self.assertEqual(normalize_orientation_deg(value, 90.0), 0.0)
        self.assertAlmostEqual(normalize_orientation_deg(93.5, 90.0), 3.5)

    def test_analysis_records_controller_tracking_residual_and_orientation(self):
        records = (
            observation(
                nominal=359.95,
                actual=0.05,
                orientation=363.0,
            ),
        )
        analysis = analyze_provisional_rotation(
            records,
            ProvisionalRotationPolicy(orientation_symmetry_deg=90.0),
        )
        sample = analysis.samples[0]
        self.assertAlmostEqual(sample.angular_residual_deg, 0.1, places=9)
        self.assertAlmostEqual(sample.controller_bed_angle_deg, 0.05, places=9)
        self.assertAlmostEqual(
            sample.normalized_image_orientation_deg, 3.0, places=9
        )
        self.assertAlmostEqual(analysis.tracking.mean_residual_deg, 0.1, places=9)
        self.assertAlmostEqual(
            analysis.tracking.maximum_absolute_residual_deg,
            0.1,
            places=9,
        )


class HysteresisAndRepeatabilityTests(unittest.TestCase):
    def test_reverse_minus_forward_backlash_is_signed_and_matched(self):
        records = (
            observation(
                label="B",
                nominal=120.0,
                actual=120.08,
                direction="forward",
                pass_id="forward-1",
            ),
            observation(
                label="B",
                nominal=120.0,
                actual=119.98,
                direction="reverse",
                pass_id="reverse-1",
            ),
        )
        analysis = analyze_provisional_rotation(records)
        self.assertEqual(len(analysis.backlash), 1)
        estimate = analysis.backlash[0]
        self.assertEqual(estimate.label, "B")
        self.assertAlmostEqual(estimate.backlash_deg, -0.1, places=9)
        self.assertAlmostEqual(estimate.hysteresis_deg, -0.1, places=9)
        self.assertEqual(estimate.forward_count, 1)
        self.assertEqual(estimate.reverse_count, 1)

    def test_backlash_matches_positions_across_the_zero_wrap(self):
        records = (
            observation(
                label="C",
                nominal=-0.005,
                actual=-0.005,
                direction="forward",
                pass_id="forward-1",
            ),
            observation(
                label="C",
                nominal=359.995,
                actual=0.025,
                direction="reverse",
                pass_id="reverse-1",
            ),
        )
        analysis = analyze_provisional_rotation(records)
        self.assertEqual(len(analysis.backlash), 1)
        self.assertLess(
            abs(
                signed_angle_difference_deg(
                    analysis.backlash[0].nominal_bed_angle_deg,
                    0.0,
                )
            ),
            0.02,
        )
        self.assertAlmostEqual(analysis.backlash[0].backlash_deg, 0.03, places=9)

    def test_repeatability_reports_population_mean_std_min_max_and_range(self):
        residuals = (0.10, 0.20, 0.30)
        records = tuple(
            observation(
                label="A",
                nominal=30.0,
                actual=30.0 + residual,
                direction="forward",
                pass_id="forward-%d" % index,
            )
            for index, residual in enumerate(residuals, start=1)
        )
        analysis = analyze_provisional_rotation(records)
        self.assertEqual(len(analysis.repeatability), 1)
        metric = analysis.repeatability[0]
        self.assertEqual(metric.sample_count, 3)
        self.assertAlmostEqual(metric.mean_residual_deg, 0.20, places=9)
        self.assertAlmostEqual(
            metric.standard_deviation_deg,
            math.sqrt(((0.1 - 0.2) ** 2 + 0.0 + (0.3 - 0.2) ** 2) / 3.0),
            places=9,
        )
        self.assertAlmostEqual(metric.minimum_residual_deg, 0.10, places=9)
        self.assertAlmostEqual(metric.maximum_residual_deg, 0.30, places=9)
        self.assertAlmostEqual(metric.range_deg, 0.20, places=9)

    def test_forward_and_reverse_repeatability_are_kept_separate(self):
        records = (
            observation(
                direction="forward",
                pass_id="forward-1",
                actual=30.1,
            ),
            observation(
                direction="forward",
                pass_id="forward-2",
                actual=30.2,
            ),
            observation(
                direction="reverse",
                pass_id="reverse-1",
                actual=29.9,
            ),
        )
        analysis = analyze_provisional_rotation(records)
        self.assertEqual(
            [
                (metric.direction, metric.sample_count)
                for metric in analysis.repeatability
            ],
            [("forward", 2), ("reverse", 1)],
        )

    def test_reverse_minus_forward_image_difference_is_kept_with_pose(self):
        records = (
            observation(
                direction="forward",
                pass_id="f1",
                nominal=30.0,
                actual=30.0,
                image=(10.0, 20.0),
                orientation=10.0,
            ),
            observation(
                direction="reverse",
                pass_id="r1",
                nominal=30.0,
                actual=30.0,
                image=(13.0, 24.0),
                orientation=12.5,
            ),
        )
        analysis = analyze_provisional_rotation(records)
        self.assertEqual(len(analysis.image_direction_differences), 1)
        difference = analysis.image_direction_differences[0]
        self.assertEqual(difference.forward_count, 1)
        self.assertEqual(difference.reverse_count, 1)
        self.assertEqual(difference.reverse_minus_forward_x_px, 3.0)
        self.assertEqual(difference.reverse_minus_forward_y_px, 4.0)
        self.assertEqual(difference.center_distance_px, 5.0)
        self.assertEqual(difference.orientation_delta_deg, 2.5)

    def test_small_negative_residuals_do_not_wrap_to_360_degrees(self):
        records = (
            observation(
                pass_id="forward-1",
                nominal=10.0,
                actual=369.99,
            ),
            observation(
                pass_id="forward-1",
                nominal=20.0,
                actual=379.98,
            ),
        )
        analysis = analyze_provisional_rotation(records)
        self.assertAlmostEqual(
            analysis.tracking.mean_residual_deg,
            -0.015,
            places=9,
        )
        self.assertLess(
            analysis.tracking.maximum_absolute_residual_deg,
            0.03,
        )


class ImageOrbitTests(unittest.TestCase):
    def test_kasa_fit_recovers_exact_circle_center_radius_and_zero_rms(self):
        center_x, center_y, radius = 320.5, 238.25, 47.75
        records = tuple(
            observation(
                label="D",
                pass_id="forward-%d" % index,
                image=(
                    center_x + radius * math.cos(angle),
                    center_y + radius * math.sin(angle),
                ),
            )
            for index, angle in enumerate(
                (0.0, 0.8, 1.9, 3.3, 4.7, 5.8),
                start=1,
            )
        )
        orbit = fit_image_orbit(records, "D")
        self.assertEqual(orbit.point_count, 6)
        self.assertAlmostEqual(orbit.center_x, center_x, places=9)
        self.assertAlmostEqual(orbit.center_y, center_y, places=9)
        self.assertAlmostEqual(orbit.radius, radius, places=9)
        self.assertLess(orbit.rms_residual, 1.0e-9)
        self.assertLess(orbit.maximum_residual, 1.0e-9)

    def test_noisy_orbit_reports_nonzero_bounded_rms(self):
        radius = 40.0
        records = []
        for index, angle in enumerate(
            (0.0, 1.0, 2.0, 3.0, 4.0, 5.0),
            start=1,
        ):
            perturbed_radius = radius + (0.2 if index % 2 else -0.2)
            records.append(
                observation(
                    label="A",
                    pass_id="forward-%d" % index,
                    image=(
                        200.0 + perturbed_radius * math.cos(angle),
                        -50.0 + perturbed_radius * math.sin(angle),
                    ),
                )
            )
        orbit = fit_image_orbit(records, "A")
        self.assertAlmostEqual(orbit.center_x, 200.0, delta=0.05)
        self.assertAlmostEqual(orbit.center_y, -50.0, delta=0.05)
        self.assertAlmostEqual(orbit.radius, radius, delta=0.05)
        self.assertGreater(orbit.rms_residual, 0.0)
        self.assertLess(orbit.rms_residual, 0.25)

    def test_analysis_fits_orbit_only_for_labels_with_enough_centroids(self):
        records = tuple(
            observation(
                label="B",
                pass_id="forward-%d" % index,
                image=(
                    100.0 + 20.0 * math.cos(angle),
                    75.0 + 20.0 * math.sin(angle),
                ),
            )
            for index, angle in enumerate((0.0, 2.0, 4.0), start=1)
        ) + (observation(label="C", image=(1.0, 2.0)),)
        analysis = analyze_provisional_rotation(records)
        self.assertEqual([orbit.label for orbit in analysis.image_orbits], ["B"])
        self.assertAlmostEqual(analysis.image_orbits[0].radius, 20.0, places=9)

    def test_collinear_duplicate_and_short_orbits_are_rejected(self):
        collinear = tuple(
            observation(
                label="A",
                pass_id="forward-%d" % index,
                image=(float(index), 2.0 * index + 1.0),
            )
            for index in (1, 2, 3, 4)
        )
        with self.assertRaisesRegex(ProvisionalRotationError, "collinear|degenerate"):
            fit_image_orbit(collinear, "A")
        duplicate = tuple(
            observation(
                label="A",
                pass_id="forward-%d" % index,
                image=(10.0, 10.0),
            )
            for index in (1, 2, 3)
        )
        with self.assertRaisesRegex(ProvisionalRotationError, "collinear|degenerate"):
            fit_image_orbit(duplicate, "A")
        short = collinear[:2]
        with self.assertRaisesRegex(ProvisionalRotationError, "at least 3"):
            fit_image_orbit(short, "A")


class ValidationAndAuthorityTests(unittest.TestCase):
    def test_nonfinite_inputs_and_invalid_policy_are_rejected(self):
        with self.assertRaisesRegex(ProvisionalRotationError, "finite"):
            ProvisionalRotationObservation(
                label="A",
                direction="forward",
                pass_id="p1",
                nominal_bed_angle_deg=math.nan,
                controller_work_a_deg=0.0,
            )
        with self.assertRaisesRegex(ProvisionalRotationError, "finite"):
            observation(work_a=math.inf)
        with self.assertRaisesRegex(ProvisionalRotationError, "finite"):
            observation(image=(0.0, math.nan))
        with self.assertRaisesRegex(ProvisionalRotationError, "finite"):
            observation(orientation=math.inf)
        with self.assertRaisesRegex(ProvisionalRotationError, "positive"):
            ProvisionalRotationPolicy(motor_deg_per_bed_rev=0.0)
        with self.assertRaisesRegex(ProvisionalRotationError, "evenly divide"):
            ProvisionalRotationPolicy(orientation_symmetry_deg=70.0)
        with self.assertRaisesRegex(ProvisionalRotationError, "lie in"):
            ProvisionalRotationPolicy(orientation_symmetry_deg=720.0)

    def test_invalid_label_direction_pass_and_observation_types_are_rejected(self):
        with self.assertRaisesRegex(ProvisionalRotationError, "label"):
            observation(label="E")
        with self.assertRaisesRegex(ProvisionalRotationError, "direction"):
            ProvisionalRotationObservation(
                label="A",
                direction="sideways",
                pass_id="p1",
                nominal_bed_angle_deg=0.0,
                controller_work_a_deg=0.0,
            )
        with self.assertRaisesRegex(ProvisionalRotationError, "pass ID"):
            observation(pass_id=" ")
        with self.assertRaisesRegex(ProvisionalRotationError, "at least one"):
            analyze_provisional_rotation(())
        with self.assertRaisesRegex(ProvisionalRotationError, "records"):
            analyze_provisional_rotation([object()])

    def test_mixed_direction_is_rejected_but_multiple_positions_per_label_are_valid(self):
        mixed_direction = (
            observation(direction="forward", pass_id="shared"),
            observation(
                label="B",
                direction="reverse",
                pass_id="shared",
                nominal=120.0,
            ),
        )
        with self.assertRaisesRegex(ProvisionalRotationError, "mixes"):
            analyze_provisional_rotation(mixed_direction)
        fine_sweep = (
            observation(pass_id="forward-1", nominal=30.0),
            observation(pass_id="forward-1", nominal=31.0),
        )
        analysis = analyze_provisional_rotation(fine_sweep)
        self.assertEqual(len(analysis.samples), 2)
        self.assertEqual(
            [sample.nominal_bed_angle_deg for sample in analysis.samples],
            [30.0, 31.0],
        )

    def test_output_is_explicitly_provisional_serializable_and_no_authority(self):
        analysis = analyze_provisional_rotation(
            (observation(image=(10.0, 20.0), orientation=-1.0),)
        )
        self.assertTrue(analysis.provisional)
        self.assertFalse(analysis.absolute_angular_truth)
        self.assertFalse(analysis.fiducial_ring_installed)
        self.assertFalse(analysis.hardware_or_model_authority)
        self.assertFalse(analysis.authorizes_mesh_update)
        self.assertFalse(analysis.changes_gcode)
        data = analysis.as_dict()
        self.assertEqual(data["schema"], PROVISIONAL_ROTATION_SCHEMA)
        self.assertTrue(data["provisional"])
        self.assertFalse(data["hardware_or_model_authority"])
        self.assertEqual(data["samples"][0]["normalized_image_orientation_deg"], 359.0)
        json.dumps(data, allow_nan=False)


if __name__ == "__main__":
    unittest.main()
