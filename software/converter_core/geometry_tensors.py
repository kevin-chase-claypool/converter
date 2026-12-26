"""Minimal planar covariance tensors and physical-vector frame transforms.

These helpers cover only the geometry needed by camera calibration and the
post-print correction field:

- symmetric positive-definite 2x2 covariance tensors in millimetres squared;
- rotating vectors between bed and machine XY frames;
- rotating covariance as ``R * C * R^T``.

They are ordinary standard-library math, not a general tensor framework and
not a machine-learning dependency.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from dataclasses import dataclass
import math
from typing import Any


Point = tuple[float, float]


def _finite(value: Any, name: str) -> float:
    try:
        parsed = float(value)
    except (TypeError, ValueError) as error:
        raise ValueError("%s must be numeric" % name) from error
    if not math.isfinite(parsed):
        raise ValueError("%s must be finite" % name)
    return 0.0 if parsed == 0.0 else parsed


def _vector(vector: Any, name: str) -> Point:
    if not isinstance(vector, Sequence) or isinstance(vector, (str, bytes, bytearray)):
        raise ValueError("%s must contain two coordinates" % name)
    if len(vector) != 2:
        raise ValueError("%s must contain two coordinates" % name)
    return _finite(vector[0], name + " X"), _finite(vector[1], name + " Y")


def rotate_vector_by_deg(vector: Any, angle_deg: float) -> Point:
    """Rotate one physical XY vector counter-clockwise by ``angle_deg``."""

    x_mm, y_mm = _vector(vector, "vector")
    radians = math.radians(_finite(angle_deg, "rotation angle"))
    cosine = math.cos(radians)
    sine = math.sin(radians)
    return (
        cosine * x_mm - sine * y_mm,
        sine * x_mm + cosine * y_mm,
    )


def bed_vector_to_machine(vector_bed: Any, bed_angle_deg: float) -> Point:
    """Express a physical bed-frame vector in machine XY at ``bed_angle_deg``."""

    return rotate_vector_by_deg(vector_bed, bed_angle_deg)


def machine_vector_to_bed(vector_machine: Any, bed_angle_deg: float) -> Point:
    """Express a physical machine-frame vector in bed XY at ``bed_angle_deg``."""

    return rotate_vector_by_deg(vector_machine, -float(bed_angle_deg))


def required_machine_correction(
    residual_bed: Any, bed_angle_deg: float
) -> Point:
    """Return the machine-XY correction that cancels one bed-frame residual.

    The compensated machine point is ``R(theta) * bed + correction``. A
    measured residual ``r_bed = observed - expected`` therefore requires the
    additive machine correction ``R(theta) * (-r_bed)``.
    """

    residual_x, residual_y = _vector(residual_bed, "bed residual")
    return bed_vector_to_machine((-residual_x, -residual_y), bed_angle_deg)


def predicted_bed_residual(
    machine_correction_delta: Any, bed_angle_deg: float
) -> Point:
    """Predict the remaining bed residual from a machine correction change."""

    return machine_vector_to_bed(machine_correction_delta, bed_angle_deg)


@dataclass(frozen=True)
class Covariance2D:
    """Symmetric positive-definite 2x2 covariance in a named physical frame.

    Units are millimetres squared. Callers must state/transform the frame:
    a paper covariance uses paper XY, while a residual-bed covariance uses
    bed XY and is rotated with the rigid paper-to-bed transform.
    """

    xx: float
    xy: float
    yy: float

    def __post_init__(self):
        xx = _finite(self.xx, "covariance XX")
        xy = _finite(self.xy, "covariance XY")
        yy = _finite(self.yy, "covariance YY")
        determinant = xx * yy - xy * xy
        if xx <= 0.0 or yy <= 0.0 or determinant <= 0.0:
            raise ValueError("covariance must be symmetric positive definite")
        object.__setattr__(self, "xx", xx)
        object.__setattr__(self, "xy", xy)
        object.__setattr__(self, "yy", yy)

    @classmethod
    def isotropic(cls, variance_mm2: float) -> "Covariance2D":
        variance = _finite(variance_mm2, "isotropic variance")
        if variance <= 0.0:
            raise ValueError("isotropic variance must be positive")
        return cls(variance, 0.0, variance)

    @classmethod
    def from_value(cls, value: Any) -> "Covariance2D":
        if isinstance(value, cls):
            return value
        if isinstance(value, Mapping):
            try:
                return cls(value["xx"], value["xy"], value["yy"])
            except KeyError as error:
                raise ValueError(
                    "covariance object needs xx, xy and yy"
                ) from error
        if isinstance(value, Sequence) and not isinstance(
            value, (str, bytes, bytearray)
        ):
            if len(value) != 3:
                raise ValueError("covariance sequence must be [xx, xy, yy]")
            return cls(value[0], value[1], value[2])
        raise ValueError("covariance must be an object or [xx, xy, yy]")

    @property
    def determinant(self) -> float:
        return self.xx * self.yy - self.xy * self.xy

    @property
    def trace(self) -> float:
        return self.xx + self.yy

    def as_dict(self) -> dict[str, float]:
        return {"xx": self.xx, "xy": self.xy, "yy": self.yy}

    def as_tuple(self) -> tuple[float, float, float]:
        return self.xx, self.xy, self.yy

    def rotated(self, angle_deg: float) -> "Covariance2D":
        """Rotate covariance into a frame counter-clockwise by ``angle_deg``."""

        radians = math.radians(_finite(angle_deg, "rotation angle"))
        cosine = math.cos(radians)
        sine = math.sin(radians)
        cosine_sq = cosine * cosine
        sine_sq = sine * sine
        cross = cosine * sine
        return Covariance2D(
            cosine_sq * self.xx
            - 2.0 * cross * self.xy
            + sine_sq * self.yy,
            cross * self.xx
            + (cosine_sq - sine_sq) * self.xy
            - cross * self.yy,
            sine_sq * self.xx
            + 2.0 * cross * self.xy
            + cosine_sq * self.yy,
        )

    def information(
        self, *, regularization_mm2: float = 0.0
    ) -> tuple[float, float, float]:
        """Return inverse covariance ``[wxx, wxy, wyy]`` in 1/mm^2."""

        regularization = _finite(regularization_mm2, "covariance regularization")
        if regularization < 0.0:
            raise ValueError("covariance regularization must not be negative")
        xx = self.xx + regularization
        yy = self.yy + regularization
        determinant = xx * yy - self.xy * self.xy
        if determinant <= 0.0:
            raise ValueError("regularized covariance is not positive definite")
        return yy / determinant, -self.xy / determinant, xx / determinant

    def quadratic_form(
        self, vector: Any, *, regularization_mm2: float = 0.0
    ) -> float:
        """Return ``vector^T * inverse(C) * vector``."""

        x_mm, y_mm = _vector(vector, "covariance residual")
        wxx, wxy, wyy = self.information(
            regularization_mm2=regularization_mm2
        )
        return (
            wxx * x_mm * x_mm
            + 2.0 * wxy * x_mm * y_mm
            + wyy * y_mm * y_mm
        )


__all__ = [
    "Covariance2D",
    "Point",
    "bed_vector_to_machine",
    "machine_vector_to_bed",
    "predicted_bed_residual",
    "required_machine_correction",
    "rotate_vector_by_deg",
]
