"""Synthetic registration tests for the camera fiducial ring."""

from __future__ import annotations

import math
from pathlib import Path
import sys
import unittest
from dataclasses import replace
import importlib.util


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))
HAS_OPENCV = bool(importlib.util.find_spec("cv2"))


def posed_observation(layout, tag_id, bed_angle_deg, *, center=(5.0, -3.0), phase=2.25, noise=None, uncertainty=0.02, quality=0.95):
    from converter_core.post_print.fiducials import FiducialObservation

    tag = layout.tag(tag_id)
    local_x, local_y = tag.center_mm
    angle = math.radians(bed_angle_deg + phase)
    x = center[0] + math.cos(angle) * local_x - math.sin(angle) * local_y
    y = center[1] + math.sin(angle) * local_x + math.cos(angle) * local_y
    if noise:
        x += noise(tag_id, bed_angle_deg)[0]
        y += noise(tag_id, bed_angle_deg)[1]
    return FiducialObservation(
        observation_id=f"{tag_id}-at-{bed_angle_deg:.3f}",
        tag_id=tag_id,
        plane_x_mm=x,
        plane_y_mm=y,
        bed_angle_deg=bed_angle_deg,
        station_id="east-station",
        gantry_x_mm=200.0,
        gantry_y_mm=-40.0,
        uncertainty_mm=uncertainty,
        quality=quality,
    )


def full_turn_observations(layout, **kwargs):
    return tuple(
        posed_observation(layout, tag_id, angle, **kwargs)
        for angle in (0.0, 90.0, 180.0, 270.0)
        for tag_id in layout.tag_ids
    )


class FiducialRegistrationTests(unittest.TestCase):
    def test_prototype_layout_keeps_twenty_tags_at_eighteen_degrees_tilted_nine(self):
        from converter_core.post_print.fiducials import prototype_fiducial_layout

        layout = prototype_fiducial_layout()
        self.assertEqual(len(layout.tags), 20)
        self.assertEqual(layout.tag("B00").nominal_angle_deg, 9.0)
        self.assertEqual(layout.tag("B01").nominal_angle_deg, 27.0)
        self.assertEqual(layout.tag("B19").nominal_angle_deg, 351.0)
        self.assertEqual(layout.tag("B00").center_radius_mm, 215.9)

    def test_exact_multi_angle_orbit_recovers_center_phase_and_zero(self):
        from converter_core.post_print.fiducials import (
            FiducialFitPolicy,
            fit_fiducial_registration,
            prototype_fiducial_layout,
        )

        layout = prototype_fiducial_layout()
        observations = full_turn_observations(
            layout, center=(5.0, -3.0), phase=2.25
        )
        fit = fit_fiducial_registration(
            observations,
            layout,
            FiducialFitPolicy(require_complete_tag_set=True),
        )

        self.assertAlmostEqual(fit.center_x_mm, 5.0, places=8)
        self.assertAlmostEqual(fit.center_y_mm, -3.0, places=8)
        self.assertAlmostEqual(fit.rotation_offset_deg, 2.25, places=8)
        self.assertAlmostEqual(fit.rms_mm, 0.0, places=9)
        self.assertAlmostEqual(fit.max_error_mm, 0.0, places=9)
        self.assertEqual(fit.observation_count, 80)
        self.assertEqual(fit.complete_tag_ids, layout.tag_ids)
        self.assertAlmostEqual(fit.b00_pose_angle_deg, 11.25, places=8)
        self.assertAlmostEqual(fit.b00_east_bed_angle_deg, 348.75, places=8)
        self.assertFalse(fit.absolute_angular_truth)

    def test_noise_produces_bounded_rms_and_uncertainty(self):
        from converter_core.post_print.fiducials import (
            FiducialFitPolicy,
            fit_fiducial_registration,
            prototype_fiducial_layout,
        )

        layout = prototype_fiducial_layout()
        observations = full_turn_observations(
            layout,
            center=(4.5, 2.0),
            phase=-1.5,
            uncertainty=0.03,
            noise=lambda tag, angle: (
                0.02 * math.sin((int(tag[1:]) + int(angle)) * 0.7),
                -0.02 * math.cos((int(tag[1:]) * 3 + int(angle)) * 0.4),
            ),
        )
        fit = fit_fiducial_registration(
            observations, layout, FiducialFitPolicy()
        )

        self.assertAlmostEqual(fit.center_x_mm, 4.5, delta=0.05)
        self.assertAlmostEqual(fit.center_y_mm, 2.0, delta=0.05)
        self.assertAlmostEqual(fit.rotation_offset_deg, -1.5, delta=0.03)
        self.assertGreater(fit.rms_mm, 0.0)
        self.assertLess(fit.rms_mm, 0.04)
        self.assertGreater(fit.center_sigma_x_mm, 0.0)
        self.assertGreater(fit.rotation_sigma_deg, 0.0)
        self.assertEqual(len(fit.residuals), len(observations))

    def test_full_covariance_downweights_a_directional_bad_observation(self):
        from converter_core.geometry_tensors import Covariance2D
        from converter_core.post_print import (
            FiducialFitPolicy,
            fit_fiducial_registration,
            prototype_fiducial_layout,
        )

        layout = prototype_fiducial_layout()
        exact = full_turn_observations(
            layout, center=(0.0, 0.0), phase=0.0, uncertainty=0.01
        )
        perturbed = list(exact)
        target_index = next(
            index
            for index, observation in enumerate(perturbed)
            if observation.tag_id == "B00"
            and observation.bed_angle_deg == 0.0
        )
        bad = perturbed[target_index]
        perturbed[target_index] = replace(
            bad,
            plane_x_mm=bad.plane_x_mm + 1.0,
        )
        scalar_fit = fit_fiducial_registration(
            tuple(perturbed),
            layout,
            FiducialFitPolicy(require_complete_tag_set=True),
        )
        covariance_observations = []
        for index, observation in enumerate(perturbed):
            covariance = (
                Covariance2D(100.0, 0.0, 1.0)
                if index == target_index
                else Covariance2D.isotropic(0.0001)
            )
            covariance_observations.append(
                replace(observation, covariance_mm2=covariance)
            )
        covariance_fit = fit_fiducial_registration(
            tuple(covariance_observations),
            layout,
            FiducialFitPolicy(require_complete_tag_set=True),
        )

        scalar_center_error = math.hypot(
            scalar_fit.center_x_mm, scalar_fit.center_y_mm
        )
        covariance_center_error = math.hypot(
            covariance_fit.center_x_mm, covariance_fit.center_y_mm
        )
        self.assertLess(covariance_center_error, scalar_center_error * 1e-3)
        self.assertEqual(scalar_fit.full_covariance_observation_count, 0)
        self.assertEqual(
            covariance_fit.full_covariance_observation_count, 80
        )

    def test_observation_serialization_includes_optional_covariance(self):
        from converter_core.geometry_tensors import Covariance2D
        from converter_core.post_print import prototype_fiducial_layout

        observation = posed_observation(
            prototype_fiducial_layout(), "B00", 0.0
        )
        legacy = observation.as_dict()
        self.assertNotIn("covariance_mm2", legacy)
        covariance = Covariance2D(0.04, 0.01, 0.09)
        enhanced = replace(observation, covariance_mm2=covariance).as_dict()
        self.assertEqual(
            enhanced["covariance_mm2"], covariance.as_dict()
        )

    def test_unknown_missing_duplicate_and_low_quality_evidence_are_rejected(self):
        from converter_core.post_print.fiducials import (
            FiducialFitPolicy,
            FiducialRegistrationError,
            FiducialObservation,
            audit_fiducial_observations,
            fit_fiducial_registration,
            prototype_fiducial_layout,
        )

        layout = prototype_fiducial_layout()
        observations = list(full_turn_observations(layout))
        observations[0] = replace(
            observations[0], tag_id="B99", quality=0.1
        )
        observations[1] = replace(
            observations[1],
            observation_id=observations[2].observation_id,
        )
        observations = observations[:3] + observations[4:10]
        audit = audit_fiducial_observations(
            observations, layout, FiducialFitPolicy()
        )
        self.assertFalse(audit.valid)
        self.assertIn("unknown-tag-id", audit.reasons)
        self.assertIn("duplicate-observation-id", audit.reasons)
        self.assertIn("quality-below-policy", audit.reasons)
        self.assertIn("missing-required-tag-ids", audit.reasons)
        with self.assertRaisesRegex(
            FiducialRegistrationError, "invalid fiducial observations"
        ):
            fit_fiducial_registration(observations, layout, FiducialFitPolicy())

    def test_insufficient_angle_coverage_is_not_identifiable(self):
        from converter_core.post_print.fiducials import (
            FiducialFitPolicy,
            FiducialRegistrationError,
            fit_fiducial_registration,
            prototype_fiducial_layout,
        )

        layout = prototype_fiducial_layout()
        observations = tuple(
            posed_observation(layout, tag_id, angle)
            for angle in (0.0, 10.0, 20.0)
            for tag_id in layout.tag_ids
        )
        policy = FiducialFitPolicy(
            minimum_bed_angle_coverage_deg=180.0,
            require_complete_tag_set=True,
        )
        with self.assertRaisesRegex(
            FiducialRegistrationError, "insufficient-angle-coverage"
        ):
            fit_fiducial_registration(observations, layout, policy)

    def test_reversed_phase_handedness_does_not_impersonate_nominal_layout(self):
        from converter_core.post_print.fiducials import (
            FiducialFitPolicy,
            FiducialObservation,
            FiducialRegistrationError,
            fit_fiducial_registration,
            prototype_fiducial_layout,
        )

        layout = prototype_fiducial_layout()
        observations = []
        for angle in (0.0, 90.0, 180.0, 270.0):
            for tag_id in layout.tag_ids:
                tag = layout.tag(tag_id)
                local_x, local_y = tag.center_mm
                mirrored_angle = math.radians(-angle)
                observations.append(
                    FiducialObservation(
                        observation_id=f"mirror-{tag_id}-{angle}",
                        tag_id=tag_id,
                        plane_x_mm=math.cos(mirrored_angle) * local_x
                        - math.sin(mirrored_angle) * local_y,
                        plane_y_mm=math.sin(mirrored_angle) * local_x
                        + math.cos(mirrored_angle) * local_y,
                        bed_angle_deg=angle,
                        station_id="east-station",
                        uncertainty_mm=0.02,
                        quality=0.95,
                    )
                )
        with self.assertRaisesRegex(
            FiducialRegistrationError, "residual-gate"
        ):
            fit_fiducial_registration(
                observations, layout, FiducialFitPolicy()
            )

    @unittest.skipUnless(HAS_OPENCV, "optional OpenCV decoder unavailable")
    def test_optional_opencv_adapter_decodes_generated_ring_preview(self):
        import cv2
        from converter_core.post_print.fiducials import (
            decode_tag36h11_image,
            prototype_fiducial_layout,
        )

        image_path = (
            ROOT
            / "camera-inspection"
            / "fiducial-ring"
            / "fiducial-ring-preview.png"
        )
        image = cv2.imread(str(image_path))
        self.assertIsNotNone(image)
        detections = decode_tag36h11_image(
            image, expected_layout=prototype_fiducial_layout()
        )
        self.assertEqual(
            [detection.tag_id for detection in detections],
            ["B%02d" % index for index in range(20)],
        )
        self.assertTrue(all(detection.quality > 0.5 for detection in detections))


if __name__ == "__main__":
    unittest.main()
