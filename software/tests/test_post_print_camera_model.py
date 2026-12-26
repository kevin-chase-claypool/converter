"""Synthetic camera intrinsics, distortion and planar-registration tests."""

from __future__ import annotations

import math
from pathlib import Path
import sys
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.post_print.camera_model import (
    CameraIntrinsics,
    apply_homography,
    distort_pixel,
    fit_planar_homography,
    invert_homography,
    normalized_ray,
    pixel_to_plane,
    project_plane_point,
    undistort_pixel,
)
from converter_core.geometry_tensors import Covariance2D  # noqa: E402


def example_intrinsics():
    return CameraIntrinsics(
        image_width=800,
        image_height=800,
        fx=620.0,
        fy=625.0,
        cx=398.0,
        cy=407.0,
        k1=-0.12,
        k2=0.025,
        p1=0.0012,
        p2=-0.0007,
        k3=-0.002,
        calibrated_at="2026-12-24T12:00:00Z",
        source="synthetic camera model",
    )


def example_homography():
    plane = ((-60.0, -60.0), (60.0, -60.0), (60.0, 60.0), (-60.0, 60.0))
    image = ((120.0, 110.0), (690.0, 130.0), (665.0, 690.0), (105.0, 675.0))
    return fit_planar_homography(image, plane)


class CameraModelTests(unittest.TestCase):
    def test_distorted_pixel_round_trips_through_undistortion_and_plane(self):
        intrinsics = example_intrinsics()
        homography = example_homography()
        for plane_point in (
            (-45.0, -30.0),
            (0.0, 0.0),
            (28.5, 17.25),
            (50.0, 42.0),
        ):
            with self.subTest(point=plane_point):
                pixel = project_plane_point(
                    intrinsics, homography, plane_point
                )
                recovered = pixel_to_plane(intrinsics, homography, pixel)
                self.assertAlmostEqual(recovered[0], plane_point[0], places=7)
                self.assertAlmostEqual(recovered[1], plane_point[1], places=7)
                ideal_pixel = apply_homography(
                    invert_homography(homography), plane_point
                )
                distorted_back = distort_pixel(intrinsics, ideal_pixel)
                self.assertAlmostEqual(distorted_back[0], pixel[0], places=9)
                self.assertAlmostEqual(distorted_back[1], pixel[1], places=9)

    def test_distortion_changes_pixels_and_inverse_homography_round_trips(self):
        intrinsics = example_intrinsics()
        ideal = (650.0, 180.0)
        distorted = distort_pixel(intrinsics, ideal)
        self.assertGreater(math.hypot(distorted[0] - ideal[0], distorted[1] - ideal[1]), 5.0)
        recovered = undistort_pixel(intrinsics, distorted)
        self.assertAlmostEqual(recovered[0], ideal[0], places=7)
        self.assertAlmostEqual(recovered[1], ideal[1], places=7)

        homography = example_homography()
        point = (31.0, -22.0)
        self.assertEqual(len(invert_homography(homography)), 9)
        round_trip = apply_homography(
            homography,
            apply_homography(invert_homography(homography), point),
        )
        self.assertAlmostEqual(round_trip[0], point[0], places=8)
        self.assertAlmostEqual(round_trip[1], point[1], places=8)
        ray = normalized_ray(intrinsics, distort_pixel(intrinsics, (400.0, 407.0)))
        self.assertAlmostEqual(ray[0], (400.0 - intrinsics.cx) / intrinsics.fx, places=7)
        self.assertAlmostEqual(ray[1], 0.0, places=7)
        self.assertEqual(ray[2], 1.0)

    def test_intrinsics_serialization_hash_and_validation(self):
        intrinsics = example_intrinsics()
        restored = CameraIntrinsics.from_dict(intrinsics.as_dict())
        self.assertEqual(restored, intrinsics)
        self.assertEqual(restored.sha256, intrinsics.sha256)
        self.assertRegex(intrinsics.sha256, r"^[0-9a-f]{64}$")
        with self.assertRaisesRegex(ValueError, "positive"):
            CameraIntrinsics(800, 800, 0.0, 600.0, 400.0, 400.0)
        with self.assertRaisesRegex(ValueError, "unsupported"):
            CameraIntrinsics.from_dict({"schema": "wrong"})

    def test_pixel_covariance_propagates_through_planar_homography(self):
        from converter_core.post_print.camera_model import (
            propagate_pixel_covariance_to_plane,
        )

        intrinsics = CameraIntrinsics(
            image_width=100,
            image_height=100,
            fx=1.0,
            fy=1.0,
            cx=0.0,
            cy=0.0,
        )
        pixels = ((0.0, 0.0), (10.0, 0.0), (10.0, 10.0), (0.0, 10.0))
        plane = tuple(
            (2.0 * x + 0.5 * y + 10.0, -0.25 * x + 1.5 * y - 3.0)
            for x, y in pixels
        )
        homography = fit_planar_homography(pixels, plane)
        pixel_covariance = Covariance2D(4.0, 1.0, 2.0)
        plane_covariance = propagate_pixel_covariance_to_plane(
            intrinsics,
            homography,
            (4.0, 6.0),
            pixel_covariance,
        )
        a, b, c, d = 2.0, 0.5, -0.25, 1.5
        expected = (
            a * a * 4.0 + 2.0 * a * b * 1.0 + b * b * 2.0,
            a * c * 4.0 + (a * d + b * c) * 1.0 + b * d * 2.0,
            c * c * 4.0 + 2.0 * c * d * 1.0 + d * d * 2.0,
        )
        for actual, target in zip(plane_covariance.as_tuple(), expected):
            self.assertAlmostEqual(actual, target, places=8)


if __name__ == "__main__":
    unittest.main()
