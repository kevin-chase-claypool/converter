"""Fiducial observations and relative optical registration for the camera ring.

This module fits only a relative planar registration in a caller-calibrated
observation plane. It does not claim absolute angular truth and it does not
connect to a camera, motion controller or profile store.
"""

from __future__ import annotations

from dataclasses import dataclass
import math
from typing import Iterable, Sequence

from ..geometry_tensors import Covariance2D


LAYOUT_SCHEMA = "xytheta-fiducial-layout-v1"
OBSERVATION_SCHEMA = "xytheta-fiducial-observation-v1"
TAG_COUNT = 20
TAG_PITCH_DEG = 18.0
TAG_ANGLE_OFFSET_DEG = 9.0
TAG_CENTER_RADIUS_MM = 215.9


def _finite(value: float, name: str) -> float:
    parsed = float(value)
    if not math.isfinite(parsed):
        raise ValueError("%s must be finite" % name)
    return 0.0 if parsed == 0.0 else parsed


def _nonempty(value: str, name: str) -> str:
    if not isinstance(value, str) or not value.strip():
        raise ValueError("%s must be a non-empty string" % name)
    return value.strip()


def _angle_delta_deg(value: float) -> float:
    value = float(value) % 360.0
    return 0.0 if value == 0.0 else value


def _signed_angle_deg(value: float) -> float:
    value = ((float(value) + 180.0) % 360.0) - 180.0
    return 0.0 if value == 0.0 else value


@dataclass(frozen=True)
class FiducialTagPose:
    tag_id: str
    nominal_angle_deg: float
    center_radius_mm: float = TAG_CENTER_RADIUS_MM
    commissioned_angle_offset_deg: float = 0.0
    commissioned_radial_offset_mm: float = 0.0

    def __post_init__(self):
        object.__setattr__(self, "tag_id", _nonempty(self.tag_id, "tag ID"))
        object.__setattr__(
            self,
            "nominal_angle_deg",
            _angle_delta_deg(_finite(self.nominal_angle_deg, "nominal angle")),
        )
        radius = _finite(self.center_radius_mm, "center radius")
        if radius <= 0.0:
            raise ValueError("tag center radius must be positive")
        object.__setattr__(self, "center_radius_mm", radius)
        object.__setattr__(
            self,
            "commissioned_angle_offset_deg",
            _finite(self.commissioned_angle_offset_deg, "commissioned angle offset"),
        )
        radial_offset = _finite(
            self.commissioned_radial_offset_mm, "commissioned radial offset"
        )
        if radius + radial_offset <= 0.0:
            raise ValueError("commissioned radial offset removes the tag radius")
        object.__setattr__(
            self, "commissioned_radial_offset_mm", radial_offset
        )

    @property
    def nominal_pose_angle_deg(self) -> float:
        return _angle_delta_deg(
            self.nominal_angle_deg + self.commissioned_angle_offset_deg
        )

    @property
    def pose_radius_mm(self) -> float:
        return self.center_radius_mm + self.commissioned_radial_offset_mm

    @property
    def center_mm(self) -> tuple[float, float]:
        radians = math.radians(self.nominal_pose_angle_deg)
        return (
            self.pose_radius_mm * math.cos(radians),
            self.pose_radius_mm * math.sin(radians),
        )

    def as_dict(self) -> dict:
        return {
            "tag_id": self.tag_id,
            "nominal_angle_deg": self.nominal_angle_deg,
            "center_radius_mm": self.center_radius_mm,
            "commissioned_angle_offset_deg": self.commissioned_angle_offset_deg,
            "commissioned_radial_offset_mm": self.commissioned_radial_offset_mm,
        }


@dataclass(frozen=True)
class FiducialLayout:
    tags: tuple[FiducialTagPose, ...]
    placement_datum: str = "embedded-east-index-magnet"

    def __post_init__(self):
        tags = tuple(self.tags)
        if not tags or not all(isinstance(tag, FiducialTagPose) for tag in tags):
            raise ValueError("fiducial layout needs FiducialTagPose records")
        ids = [tag.tag_id for tag in tags]
        if len(ids) != len(set(ids)):
            raise ValueError("fiducial layout tag IDs must be unique")
        object.__setattr__(self, "tags", tags)
        object.__setattr__(
            self, "placement_datum", _nonempty(self.placement_datum, "placement datum")
        )

    @property
    def tag_ids(self) -> tuple[str, ...]:
        return tuple(tag.tag_id for tag in self.tags)

    def tag(self, tag_id: str) -> FiducialTagPose:
        for tag in self.tags:
            if tag.tag_id == tag_id:
                return tag
        raise KeyError("unknown fiducial tag ID %s" % tag_id)

    def as_dict(self) -> dict:
        return {
            "schema": LAYOUT_SCHEMA,
            "placement_datum": self.placement_datum,
            "tags": [tag.as_dict() for tag in self.tags],
        }


def prototype_fiducial_layout(
    *,
    center_radius_mm: float = TAG_CENTER_RADIUS_MM,
    pitch_deg: float = TAG_PITCH_DEG,
    installation_tilt_deg: float = TAG_ANGLE_OFFSET_DEG,
) -> FiducialLayout:
    """Return the released 20-tag, 18-degree pitch, 9-degree tilted ring."""
    return FiducialLayout(
        tags=tuple(
            FiducialTagPose(
                tag_id="B%02d" % index,
                nominal_angle_deg=installation_tilt_deg + index * pitch_deg,
                center_radius_mm=center_radius_mm,
            )
            for index in range(TAG_COUNT)
        )
    )


@dataclass(frozen=True)
class FiducialObservation:
    """A tag center mapped into one calibrated planar observation frame."""

    observation_id: str
    tag_id: str
    plane_x_mm: float
    plane_y_mm: float
    bed_angle_deg: float
    station_id: str
    uncertainty_mm: float
    quality: float
    gantry_x_mm: float = 0.0
    gantry_y_mm: float = 0.0
    covariance_mm2: Covariance2D | None = None

    def __post_init__(self):
        object.__setattr__(
            self, "observation_id", _nonempty(self.observation_id, "observation ID")
        )
        object.__setattr__(self, "tag_id", _nonempty(self.tag_id, "tag ID"))
        object.__setattr__(
            self, "plane_x_mm", _finite(self.plane_x_mm, "plane X")
        )
        object.__setattr__(
            self, "plane_y_mm", _finite(self.plane_y_mm, "plane Y")
        )
        object.__setattr__(
            self,
            "bed_angle_deg",
            _angle_delta_deg(_finite(self.bed_angle_deg, "bed angle")),
        )
        object.__setattr__(self, "station_id", _nonempty(self.station_id, "station ID"))
        uncertainty = _finite(self.uncertainty_mm, "uncertainty")
        if uncertainty <= 0.0:
            raise ValueError("fiducial uncertainty must be positive")
        object.__setattr__(self, "uncertainty_mm", uncertainty)
        quality = _finite(self.quality, "quality")
        if not 0.0 <= quality <= 1.0:
            raise ValueError("fiducial quality must lie in [0, 1]")
        object.__setattr__(self, "quality", quality)
        object.__setattr__(
            self, "gantry_x_mm", _finite(self.gantry_x_mm, "gantry X")
        )
        object.__setattr__(
            self, "gantry_y_mm", _finite(self.gantry_y_mm, "gantry Y")
        )
        if self.covariance_mm2 is not None and not isinstance(
            self.covariance_mm2, Covariance2D
        ):
            raise ValueError("fiducial covariance must be Covariance2D or None")

    def as_dict(self) -> dict:
        result = {
            "schema": OBSERVATION_SCHEMA,
            "observation_id": self.observation_id,
            "tag_id": self.tag_id,
            "plane_x_mm": self.plane_x_mm,
            "plane_y_mm": self.plane_y_mm,
            "bed_angle_deg": self.bed_angle_deg,
            "station_id": self.station_id,
            "gantry_x_mm": self.gantry_x_mm,
            "gantry_y_mm": self.gantry_y_mm,
            "uncertainty_mm": self.uncertainty_mm,
            "quality": self.quality,
        }
        if self.covariance_mm2 is not None:
            result["covariance_mm2"] = self.covariance_mm2.as_dict()
        return result


@dataclass(frozen=True)
class TagDetection:
    """Pixel-corner detection before calibrated plane/pose conversion."""

    detection_id: str
    tag_id: str
    corners_px: tuple[
        tuple[float, float], tuple[float, float], tuple[float, float], tuple[float, float]
    ]
    quality: float
    detector: str = "tag36h11"

    def __post_init__(self):
        object.__setattr__(
            self, "detection_id", _nonempty(self.detection_id, "detection ID")
        )
        object.__setattr__(self, "tag_id", _nonempty(self.tag_id, "tag ID"))
        corners = tuple(
            (_finite(point[0], "corner U"), _finite(point[1], "corner V"))
            for point in self.corners_px
        )
        if len(corners) != 4:
            raise ValueError("tag detection needs four pixel corners")
        if _polygon_area(corners) <= 1e-9:
            raise ValueError("tag detection corners have zero area")
        object.__setattr__(self, "corners_px", corners)
        quality = _finite(self.quality, "quality")
        if not 0.0 <= quality <= 1.0:
            raise ValueError("detection quality must lie in [0, 1]")
        object.__setattr__(self, "quality", quality)
        object.__setattr__(self, "detector", _nonempty(self.detector, "detector"))

    def as_dict(self) -> dict:
        return {
            "detection_id": self.detection_id,
            "tag_id": self.tag_id,
            "corners_px": [list(point) for point in self.corners_px],
            "quality": self.quality,
            "detector": self.detector,
        }


@dataclass(frozen=True)
class FiducialFitPolicy:
    minimum_observations: int = 6
    minimum_distinct_tags: int = 2
    minimum_distinct_bed_angles: int = 3
    minimum_bed_angle_coverage_deg: float = 180.0
    minimum_quality: float = 0.50
    maximum_uncertainty_mm: float = 0.50
    require_complete_tag_set: bool = True
    maximum_rms_mm: float = 0.75
    maximum_max_error_mm: float = 1.25
    maximum_center_sigma_mm: float = 0.25
    maximum_rotation_sigma_deg: float = 0.10
    coarse_phase_step_deg: float = 1.0
    maximum_iterations: int = 30

    def __post_init__(self):
        for name in (
            "minimum_observations",
            "minimum_distinct_tags",
            "minimum_distinct_bed_angles",
        ):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 1:
                raise ValueError("%s must be a positive integer" % name)
            object.__setattr__(self, name, int(value))
        coverage = _finite(
            self.minimum_bed_angle_coverage_deg, "minimum angle coverage"
        )
        if not 0.0 <= coverage <= 360.0:
            raise ValueError("minimum angle coverage must lie in [0, 360]")
        object.__setattr__(self, "minimum_bed_angle_coverage_deg", coverage)
        quality = _finite(self.minimum_quality, "minimum quality")
        if not 0.0 <= quality <= 1.0:
            raise ValueError("minimum quality must lie in [0, 1]")
        object.__setattr__(self, "minimum_quality", quality)
        uncertainty = _finite(self.maximum_uncertainty_mm, "maximum uncertainty")
        if uncertainty <= 0.0:
            raise ValueError("maximum uncertainty must be positive")
        object.__setattr__(self, "maximum_uncertainty_mm", uncertainty)
        for name in (
            "maximum_rms_mm",
            "maximum_max_error_mm",
            "maximum_center_sigma_mm",
            "maximum_rotation_sigma_deg",
            "coarse_phase_step_deg",
        ):
            value = _finite(getattr(self, name), name)
            if value <= 0.0:
                raise ValueError("%s must be positive" % name)
            object.__setattr__(self, name, value)
        if (
            isinstance(self.maximum_iterations, bool)
            or int(self.maximum_iterations) != self.maximum_iterations
            or int(self.maximum_iterations) < 1
        ):
            raise ValueError("maximum_iterations must be a positive integer")
        object.__setattr__(self, "maximum_iterations", int(self.maximum_iterations))


@dataclass(frozen=True)
class FiducialObservationAudit:
    valid: bool
    reasons: tuple[str, ...]
    delivered_tag_ids: tuple[str, ...]
    missing_required_tag_ids: tuple[str, ...]
    distinct_bed_angles_deg: tuple[float, ...]
    bed_angle_coverage_deg: float
    observation_count: int

    def as_dict(self) -> dict:
        return {
            "valid": self.valid,
            "reasons": list(self.reasons),
            "delivered_tag_ids": list(self.delivered_tag_ids),
            "missing_required_tag_ids": list(self.missing_required_tag_ids),
            "distinct_bed_angles_deg": list(self.distinct_bed_angles_deg),
            "bed_angle_coverage_deg": self.bed_angle_coverage_deg,
            "observation_count": self.observation_count,
        }


class FiducialRegistrationError(ValueError):
    def __init__(self, reasons: Iterable[str]):
        self.reasons = tuple(reasons)
        super().__init__("; ".join(self.reasons))


def _polygon_area(points: Sequence[tuple[float, float]]) -> float:
    return 0.5 * abs(
        sum(
            points[index][0] * points[(index + 1) % len(points)][1]
            - points[(index + 1) % len(points)][0] * points[index][1]
            for index in range(len(points))
        )
    )


def _circular_coverage(angles_deg: Sequence[float]) -> float:
    angles = sorted(set(round(float(value) % 360.0, 9) for value in angles_deg))
    if len(angles) < 2:
        return 0.0
    gaps = [
        angles[index + 1] - angles[index] for index in range(len(angles) - 1)
    ]
    gaps.append(angles[0] + 360.0 - angles[-1])
    return max(0.0, 360.0 - max(gaps))


def audit_fiducial_observations(
    observations: Iterable[FiducialObservation],
    layout: FiducialLayout,
    policy: FiducialFitPolicy | None = None,
) -> FiducialObservationAudit:
    policy = policy or FiducialFitPolicy()
    values = tuple(observations)
    reasons: set[str] = set()
    known = set(layout.tag_ids)
    observed_ids: set[str] = set()
    observation_ids: set[str] = set()
    loci: set[tuple] = set()
    distinct_angles: set[float] = set()
    for observation in values:
        if not isinstance(observation, FiducialObservation):
            raise TypeError("observations must be FiducialObservation records")
        if observation.observation_id in observation_ids:
            reasons.add("duplicate-observation-id")
        observation_ids.add(observation.observation_id)
        if observation.tag_id not in known:
            reasons.add("unknown-tag-id")
        else:
            observed_ids.add(observation.tag_id)
        locus = (
            observation.tag_id,
            observation.station_id,
            round(observation.bed_angle_deg, 6),
            round(observation.gantry_x_mm, 6),
            round(observation.gantry_y_mm, 6),
        )
        if locus in loci:
            reasons.add("duplicate-tag-pose-observation")
        loci.add(locus)
        if observation.quality < policy.minimum_quality:
            reasons.add("quality-below-policy")
        if observation.uncertainty_mm > policy.maximum_uncertainty_mm:
            reasons.add("uncertainty-above-policy")
        distinct_angles.add(round(observation.bed_angle_deg, 9))
    angles = tuple(sorted(distinct_angles))
    coverage = _circular_coverage(angles)
    missing = tuple(tag_id for tag_id in layout.tag_ids if tag_id not in observed_ids)
    if len(values) < policy.minimum_observations:
        reasons.add("insufficient-observations")
    if len(observed_ids) < policy.minimum_distinct_tags:
        reasons.add("insufficient-distinct-tags")
    if len(distinct_angles) < policy.minimum_distinct_bed_angles:
        reasons.add("insufficient-distinct-bed-angles")
    if coverage + 1e-9 < policy.minimum_bed_angle_coverage_deg:
        reasons.add("insufficient-angle-coverage")
    if policy.require_complete_tag_set and missing:
        reasons.add("missing-required-tag-ids")
    ordered = tuple(sorted(reasons))
    return FiducialObservationAudit(
        valid=not ordered,
        reasons=ordered,
        delivered_tag_ids=tuple(sorted(observed_ids)),
        missing_required_tag_ids=missing,
        distinct_bed_angles_deg=angles,
        bed_angle_coverage_deg=coverage,
        observation_count=len(values),
    )


@dataclass(frozen=True)
class FiducialFitResidual:
    observation_id: str
    tag_id: str
    residual_x_mm: float
    residual_y_mm: float
    error_mm: float

    def as_dict(self) -> dict:
        return {
            "observation_id": self.observation_id,
            "tag_id": self.tag_id,
            "residual_x_mm": self.residual_x_mm,
            "residual_y_mm": self.residual_y_mm,
            "error_mm": self.error_mm,
        }


@dataclass(frozen=True)
class FiducialRegistrationFit:
    center_x_mm: float
    center_y_mm: float
    rotation_offset_deg: float
    b00_pose_angle_deg: float
    b00_east_bed_angle_deg: float
    rms_mm: float
    max_error_mm: float
    center_sigma_x_mm: float
    center_sigma_y_mm: float
    rotation_sigma_deg: float
    observation_count: int
    complete_tag_ids: tuple[str, ...]
    distinct_bed_angles_deg: tuple[float, ...]
    bed_angle_coverage_deg: float
    residuals: tuple[FiducialFitResidual, ...]
    full_covariance_observation_count: int = 0
    absolute_angular_truth: bool = False
    frame_note: str = (
        "relative fit in caller-calibrated observation plane; not absolute angular truth"
    )

    def as_dict(self) -> dict:
        return {
            "center_x_mm": self.center_x_mm,
            "center_y_mm": self.center_y_mm,
            "rotation_offset_deg": self.rotation_offset_deg,
            "b00_pose_angle_deg": self.b00_pose_angle_deg,
            "b00_east_bed_angle_deg": self.b00_east_bed_angle_deg,
            "rms_mm": self.rms_mm,
            "max_error_mm": self.max_error_mm,
            "center_sigma_x_mm": self.center_sigma_x_mm,
            "center_sigma_y_mm": self.center_sigma_y_mm,
            "rotation_sigma_deg": self.rotation_sigma_deg,
            "observation_count": self.observation_count,
            "complete_tag_ids": list(self.complete_tag_ids),
            "distinct_bed_angles_deg": list(self.distinct_bed_angles_deg),
            "bed_angle_coverage_deg": self.bed_angle_coverage_deg,
            "residuals": [residual.as_dict() for residual in self.residuals],
            "full_covariance_observation_count": (
                self.full_covariance_observation_count
            ),
            "absolute_angular_truth": self.absolute_angular_truth,
            "frame_note": self.frame_note,
        }


def fit_fiducial_registration(
    observations: Iterable[FiducialObservation],
    layout: FiducialLayout,
    policy: FiducialFitPolicy | None = None,
) -> FiducialRegistrationFit:
    """Fit bed center and relative phase in a calibrated planar observation frame.

    Model: p_obs = C + R(bed_angle + rotation_offset) * p_layout.
    """
    if not isinstance(layout, FiducialLayout):
        raise TypeError("layout must be a FiducialLayout")
    policy = policy or FiducialFitPolicy()
    values = tuple(observations)
    audit = audit_fiducial_observations(values, layout, policy)
    if not audit.valid:
        raise FiducialRegistrationError(
            ["invalid fiducial observations", *audit.reasons]
        )

    prepared = []
    full_covariance_observations = 0
    for observation in values:
        tag = layout.tag(observation.tag_id)
        if observation.covariance_mm2 is None:
            weight = 1.0 / (observation.uncertainty_mm ** 2 + 1e-6)
            information = (weight, 0.0, weight)
        else:
            information = observation.covariance_mm2.information()
            full_covariance_observations += 1
        prepared.append(
            (
                observation,
                tag.center_mm,
                information,
            )
        )

    def center_for_phase(phase_rad: float) -> tuple[float, float]:
        normal_xx = 0.0
        normal_xy = 0.0
        normal_yy = 0.0
        weighted_x = 0.0
        weighted_y = 0.0
        for observation, local, information in prepared:
            wxx, wxy, wyy = information
            angle = math.radians(observation.bed_angle_deg) + phase_rad
            cosine = math.cos(angle)
            sine = math.sin(angle)
            predicted_x = cosine * local[0] - sine * local[1]
            predicted_y = sine * local[0] + cosine * local[1]
            residual_x = observation.plane_x_mm - predicted_x
            residual_y = observation.plane_y_mm - predicted_y
            normal_xx += wxx
            normal_xy += wxy
            normal_yy += wyy
            weighted_x += wxx * residual_x + wxy * residual_y
            weighted_y += wxy * residual_x + wyy * residual_y
        inverse = _invert_two(normal_xx, normal_xy, normal_yy)
        if inverse is None:
            raise FiducialRegistrationError(["unidentifiable-fiducial-geometry"])
        return (
            inverse[0] * weighted_x + inverse[1] * weighted_y,
            inverse[1] * weighted_x + inverse[2] * weighted_y,
        )

    def phase_error(phase_rad: float) -> float:
        center_x, center_y = center_for_phase(phase_rad)
        squared = 0.0
        for observation, local, information in prepared:
            wxx, wxy, wyy = information
            angle = math.radians(observation.bed_angle_deg) + phase_rad
            cosine = math.cos(angle)
            sine = math.sin(angle)
            predicted_x = center_x + cosine * local[0] - sine * local[1]
            predicted_y = center_y + sine * local[0] + cosine * local[1]
            residual_x = observation.plane_x_mm - predicted_x
            residual_y = observation.plane_y_mm - predicted_y
            squared += (
                wxx * residual_x * residual_x
                + 2.0 * wxy * residual_x * residual_y
                + wyy * residual_y * residual_y
            )
        return squared

    steps = max(1, int(round(360.0 / policy.coarse_phase_step_deg)))
    best_phase = min(
        (math.radians(index * 360.0 / steps) for index in range(steps)),
        key=phase_error,
    )
    center_x, center_y = center_for_phase(best_phase)
    phase = best_phase
    normal = None
    for _iteration in range(policy.maximum_iterations):
        normal = [[0.0] * 3 for _ in range(3)]
        rhs = [0.0] * 3
        for observation, local, information in prepared:
            wxx, wxy, wyy = information
            angle = math.radians(observation.bed_angle_deg) + phase
            cosine = math.cos(angle)
            sine = math.sin(angle)
            predicted_x = center_x + cosine * local[0] - sine * local[1]
            predicted_y = center_y + sine * local[0] + cosine * local[1]
            residual_x = observation.plane_x_mm - predicted_x
            residual_y = observation.plane_y_mm - predicted_y
            predict_dx_dphase = -sine * local[0] - cosine * local[1]
            predict_dy_dphase = cosine * local[0] - sine * local[1]
            jacobian_x = (-1.0, 0.0, -predict_dx_dphase)
            jacobian_y = (0.0, -1.0, -predict_dy_dphase)
            for row in range(3):
                weighted_jacobian_x = (
                    wxx * jacobian_x[row] + wxy * jacobian_y[row]
                )
                weighted_jacobian_y = (
                    wxy * jacobian_x[row] + wyy * jacobian_y[row]
                )
                rhs[row] -= (
                    weighted_jacobian_x * residual_x
                    + weighted_jacobian_y * residual_y
                )
                for column in range(3):
                    normal[row][column] += (
                        weighted_jacobian_x * jacobian_x[column]
                        + weighted_jacobian_y * jacobian_y[column]
                    )
        delta = _solve_three(normal, rhs)
        if delta is None:
            raise FiducialRegistrationError(["unidentifiable-fiducial-geometry"])
        center_x += delta[0]
        center_y += delta[1]
        phase += delta[2]
        if max(abs(value) for value in delta) < 1e-13:
            break

    if normal is None:
        raise FiducialRegistrationError(["unidentifiable-fiducial-geometry"])
    inverse = _invert_three(normal)
    if inverse is None:
        raise FiducialRegistrationError(["unidentifiable-fiducial-geometry"])

    residuals = []
    squared_sum = 0.0
    weighted_sse = 0.0
    for observation, local, information in prepared:
        wxx, wxy, wyy = information
        angle = math.radians(observation.bed_angle_deg) + phase
        cosine = math.cos(angle)
        sine = math.sin(angle)
        predicted_x = center_x + cosine * local[0] - sine * local[1]
        predicted_y = center_y + sine * local[0] + cosine * local[1]
        residual_x = observation.plane_x_mm - predicted_x
        residual_y = observation.plane_y_mm - predicted_y
        error = math.hypot(residual_x, residual_y)
        squared_sum += error * error
        weighted_sse += (
            wxx * residual_x * residual_x
            + 2.0 * wxy * residual_x * residual_y
            + wyy * residual_y * residual_y
        )
        residuals.append(
            FiducialFitResidual(
                observation_id=observation.observation_id,
                tag_id=observation.tag_id,
                residual_x_mm=residual_x,
                residual_y_mm=residual_y,
                error_mm=error,
            )
        )
    rms = math.sqrt(squared_sum / len(residuals))
    maximum = max(residual.error_mm for residual in residuals)
    dof = max(1, 2 * len(residuals) - 3)
    sigma_squared = weighted_sse / dof
    center_sigma_x = math.sqrt(max(0.0, sigma_squared * inverse[0][0]))
    center_sigma_y = math.sqrt(max(0.0, sigma_squared * inverse[1][1]))
    rotation_sigma_rad = math.sqrt(max(0.0, sigma_squared * inverse[2][2]))
    rotation_sigma_deg = math.degrees(rotation_sigma_rad)

    reasons = []
    if rms > policy.maximum_rms_mm:
        reasons.append("residual-gate")
    if maximum > policy.maximum_max_error_mm:
        reasons.append("residual-gate")
    if center_sigma_x > policy.maximum_center_sigma_mm or center_sigma_y > policy.maximum_center_sigma_mm:
        reasons.append("center-uncertainty-gate")
    if rotation_sigma_deg > policy.maximum_rotation_sigma_deg:
        reasons.append("rotation-uncertainty-gate")
    if reasons:
        raise FiducialRegistrationError(tuple(dict.fromkeys(reasons)))

    phase_deg = _signed_angle_deg(math.degrees(phase))
    b00 = layout.tag("B00")
    b00_pose = _angle_delta_deg(b00.nominal_pose_angle_deg + phase_deg)
    return FiducialRegistrationFit(
        center_x_mm=center_x,
        center_y_mm=center_y,
        rotation_offset_deg=phase_deg,
        b00_pose_angle_deg=b00_pose,
        b00_east_bed_angle_deg=_angle_delta_deg(-b00_pose),
        rms_mm=rms,
        max_error_mm=maximum,
        center_sigma_x_mm=center_sigma_x,
        center_sigma_y_mm=center_sigma_y,
        rotation_sigma_deg=rotation_sigma_deg,
        observation_count=len(residuals),
        complete_tag_ids=audit.delivered_tag_ids,
        distinct_bed_angles_deg=audit.distinct_bed_angles_deg,
        bed_angle_coverage_deg=audit.bed_angle_coverage_deg,
        residuals=tuple(residuals),
        full_covariance_observation_count=full_covariance_observations,
    )


def _invert_two(xx, xy, yy):
    determinant = xx * yy - xy * xy
    if not math.isfinite(determinant) or determinant <= 1e-18:
        return None
    return yy / determinant, -xy / determinant, xx / determinant


def _solve_three(matrix, rhs):
    inverse = _invert_three(matrix)
    if inverse is None:
        return None
    return tuple(
        sum(inverse[row][column] * rhs[column] for column in range(3))
        for row in range(3)
    )


def _invert_three(matrix):
    a, b, c = matrix[0]
    d, e, f = matrix[1]
    g, h, i = matrix[2]
    determinant = (
        a * (e * i - f * h)
        - b * (d * i - f * g)
        + c * (d * h - e * g)
    )
    if not math.isfinite(determinant) or abs(determinant) < 1e-18:
        return None
    return (
        (
            (e * i - f * h) / determinant,
            (c * h - b * i) / determinant,
            (b * f - c * e) / determinant,
        ),
        (
            (f * g - d * i) / determinant,
            (a * i - c * g) / determinant,
            (c * d - a * f) / determinant,
        ),
        (
            (d * h - e * g) / determinant,
            (b * g - a * h) / determinant,
            (a * e - b * d) / determinant,
        ),
    )


def decode_tag36h11_image(
    image,
    *,
    expected_layout: FiducialLayout | None = None,
) -> tuple[TagDetection, ...]:
    """Optional OpenCV adapter returning tag detections; no calibration implied."""
    try:
        import cv2
    except ImportError as error:
        raise RuntimeError(
            "OpenCV contrib is required for image decoding; use FiducialObservation inputs on this interpreter"
        ) from error
    if image is None:
        raise ValueError("image is required")
    if getattr(image, "ndim", 0) == 3:
        grayscale = cv2.cvtColor(image, cv2.COLOR_BGR2GRAY)
    else:
        grayscale = image
    dictionary = cv2.aruco.getPredefinedDictionary(
        cv2.aruco.DICT_APRILTAG_36h11
    )
    parameters = cv2.aruco.DetectorParameters()
    parameters.cornerRefinementMethod = cv2.aruco.CORNER_REFINE_SUBPIX
    corners, ids, _rejected = cv2.aruco.ArucoDetector(
        dictionary, parameters
    ).detectMarkers(grayscale)
    if ids is None:
        return ()
    expected = (
        set(expected_layout.tag_ids)
        if expected_layout is not None
        else {"B%02d" % index for index in range(TAG_COUNT)}
    )
    detections = []
    for index, numeric in enumerate(ids.ravel().tolist()):
        numeric = int(numeric)
        tag_id = "B%02d" % numeric if numeric < TAG_COUNT else "UNKNOWN-%04d" % numeric
        if expected_layout is not None and tag_id not in expected:
            tag_id = "UNKNOWN-%04d" % numeric
        points = tuple(
            (float(point[0]), float(point[1])) for point in corners[index][0]
        )
        sides = [
            math.hypot(
                points[(side + 1) % 4][0] - points[side][0],
                points[(side + 1) % 4][1] - points[side][1],
            )
            for side in range(4)
        ]
        quality = min(sides) / max(sides) if max(sides) > 0.0 else 0.0
        detections.append(
            TagDetection(
                detection_id="opencv-frame0-%d" % index,
                tag_id=tag_id,
                corners_px=points,
                quality=max(0.0, min(1.0, quality)),
                detector="opencv-aruco-apriltag36h11",
            )
        )
    return tuple(sorted(detections, key=lambda detection: detection.tag_id))
