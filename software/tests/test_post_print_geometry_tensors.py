"""Planar covariance-tensor and vector-frame regression tests."""

from __future__ import annotations

import math
from pathlib import Path
import sys
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.geometry_tensors import (  # noqa: E402
    Covariance2D,
    bed_vector_to_machine,
    machine_vector_to_bed,
    predicted_bed_residual,
    required_machine_correction,
)


class CovarianceTensorTests(unittest.TestCase):
    def test_rotation_preserves_trace_determinant_and_round_trips(self):
        covariance = Covariance2D(xx=4.0, xy=1.1, yy=2.0)
        rotated = covariance.rotated(37.0)
        self.assertAlmostEqual(rotated.trace, covariance.trace, places=12)
        self.assertAlmostEqual(
            rotated.determinant, covariance.determinant, places=12
        )
        restored = rotated.rotated(-37.0)
        for actual, expected in zip(restored.as_tuple(), covariance.as_tuple()):
            self.assertAlmostEqual(actual, expected, places=12)

    def test_quarter_turn_swaps_axis_variances_and_preserves_information(self):
        covariance = Covariance2D(xx=4.0, xy=0.0, yy=0.25)
        rotated = covariance.rotated(90.0)
        self.assertAlmostEqual(rotated.xx, 0.25, places=12)
        self.assertAlmostEqual(rotated.xy, 0.0, places=12)
        self.assertAlmostEqual(rotated.yy, 4.0, places=12)
        wxx, wxy, wyy = covariance.information(regularization_mm2=0.0)
        self.assertAlmostEqual(wxx, 0.25, places=12)
        self.assertAlmostEqual(wxy, 0.0, places=12)
        self.assertAlmostEqual(wyy, 4.0, places=12)
        self.assertAlmostEqual(
            covariance.quadratic_form((2.0, 0.0), regularization_mm2=0.0),
            1.0,
            places=12,
        )
        self.assertAlmostEqual(
            covariance.quadratic_form((0.0, 0.5), regularization_mm2=0.0),
            1.0,
            places=12,
        )

    def test_covariance_serialization_and_invalid_values(self):
        covariance = Covariance2D(1.25, -0.2, 0.75)
        self.assertEqual(Covariance2D.from_value(covariance), covariance)
        self.assertEqual(
            Covariance2D.from_value(covariance.as_dict()), covariance
        )
        self.assertEqual(
            Covariance2D.from_value(covariance.as_tuple()), covariance
        )
        with self.assertRaisesRegex(ValueError, "positive definite"):
            Covariance2D(1.0, 1.0, 1.0)
        with self.assertRaisesRegex(ValueError, "positive"):
            Covariance2D.isotropic(0.0)
        with self.assertRaisesRegex(ValueError, "finite"):
            Covariance2D(math.nan, 0.0, 1.0)


class VectorFrameTests(unittest.TestCase):
    def test_bed_machine_vector_round_trip_across_angles(self):
        vector = (3.25, -4.75)
        for angle in (0.0, 9.0, 90.0, 217.5, 351.0):
            with self.subTest(angle=angle):
                machine = bed_vector_to_machine(vector, angle)
                recovered = machine_vector_to_bed(machine, angle)
                self.assertAlmostEqual(recovered[0], vector[0], places=12)
                self.assertAlmostEqual(recovered[1], vector[1], places=12)

    def test_required_machine_correction_is_negative_rotated_residual(self):
        angle = 90.0
        residual = (0.5, -0.2)
        correction = required_machine_correction(residual, angle)
        self.assertAlmostEqual(correction[0], -0.2, places=12)
        self.assertAlmostEqual(correction[1], -0.5, places=12)
        predicted = predicted_bed_residual(correction, angle)
        self.assertAlmostEqual(predicted[0], -residual[0], places=12)
        self.assertAlmostEqual(predicted[1], -residual[1], places=12)


if __name__ == "__main__":
    unittest.main()
