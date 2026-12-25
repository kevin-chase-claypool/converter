"""Provisional rotary-motion analysis for handwritten bed registration tapes.

The records in this module describe temporary A-D tape targets captured while
the bed is rotated.  They can expose controller tracking error, reversal
hysteresis, repeatability, and optical tape orbits, but they are not absolute
fiducials: no angle is relative to the future B00-B19 ring, no paper frame is
established, and no result may update a mesh or alter G-code.
"""

from __future__ import annotations

from dataclasses import dataclass
from enum import Enum
import math
import statistics
from typing import Any, Iterable


PROVISIONAL_ROTATION_SCHEMA = "xytheta-provisional-rotation-v1"
DEFAULT_MOTOR_DEG_PER_BED_REV = 4331.97
DEFAULT_ORIENTATION_SYMMETRY_DEG = 360.0
SUPPORTED_LABELS = ("A", "B", "C", "D")


class ProvisionalRotationError(ValueError):
    """Provisional rotation evidence is invalid or cannot be fitted safely."""


class RotationDirection(str, Enum):
    FORWARD = "forward"
    REVERSE = "reverse"


def _finite(value: Any, name: str) -> float:
    if isinstance(value, bool):
        raise ProvisionalRotationError("%s must be numeric" % name)
    try:
        parsed = float(value)
    except (TypeError, ValueError) as error:
        raise ProvisionalRotationError("%s must be numeric" % name) from error
    if not math.isfinite(parsed):
        raise ProvisionalRotationError("%s must be finite" % name)
    return 0.0 if parsed == 0.0 else parsed


def _nonempty(value: Any, name: str) -> str:
    if not isinstance(value, str) or not value.strip():
        raise ProvisionalRotationError("%s must be a non-empty string" % name)
    return value.strip()


def _label(value: Any) -> str:
    text = _nonempty(value, "label").upper()
    if text not in SUPPORTED_LABELS:
        raise ProvisionalRotationError(
            "label must be one of %s" % ", ".join(SUPPORTED_LABELS)
        )
    return text


def _direction(value: RotationDirection | str) -> str:
    raw = value.value if isinstance(value, RotationDirection) else value
    text = _nonempty(raw, "direction").lower()
    if text not in {
        RotationDirection.FORWARD.value,
        RotationDirection.REVERSE.value,
    }:
        raise ProvisionalRotationError("direction must be forward or reverse")
    return text


def _positive_period(value: Any, name: str) -> float:
    period = _finite(value, name)
    if period <= 0.0:
        raise ProvisionalRotationError("%s must be positive" % name)
    return period


def _orientation_symmetry(value: Any) -> float:
    symmetry = _finite(value, "orientation symmetry")
    if not 0.0 < symmetry <= 360.0:
        raise ProvisionalRotationError(
            "orientation symmetry must lie in (0, 360] degrees"
        )
    cycles = 360.0 / symmetry
    nearest = round(cycles)
    if (
        nearest < 1
        or abs(cycles - nearest) > 1.0e-9 * max(1.0, abs(cycles))
    ):
        raise ProvisionalRotationError(
            "orientation symmetry must evenly divide 360 degrees"
        )
    return symmetry


def normalize_angle_deg(value: Any, period_deg: Any = 360.0) -> float:
    """Return a finite angle in ``[0, period_deg)``."""

    angle = _finite(value, "angle")
    period = _positive_period(period_deg, "angle period")
    normalized = angle % period
    return 0.0 if normalized == 0.0 or normalized == period else normalized


def signed_angle_difference_deg(
    value: Any,
    reference: Any,
    period_deg: Any = 360.0,
) -> float:
    """Return ``value - reference`` wrapped to ``[-period/2, period/2)``."""

    difference = _finite(value, "angle") - _finite(reference, "reference angle")
    period = _positive_period(period_deg, "angle period")
    wrapped = ((difference + period / 2.0) % period) - period / 2.0
    return 0.0 if wrapped == 0.0 else wrapped


def normalize_orientation_deg(
    orientation_deg: Any,
    symmetry_deg: Any = DEFAULT_ORIENTATION_SYMMETRY_DEG,
) -> float:
    """Fold an optical orientation into its rotation-symmetry period."""

    orientation = _finite(orientation_deg, "image orientation")
    symmetry = _orientation_symmetry(symmetry_deg)
    return normalize_angle_deg(orientation, symmetry)


def controller_work_a_to_bed_angle_deg(
    work_a_deg: Any,
    motor_deg_per_bed_rev: Any = DEFAULT_MOTOR_DEG_PER_BED_REV,
) -> float:
    """Convert an unwrapped controller work-A angle to bed degrees.

    The returned angle is not reduced modulo 360 because accumulated turns are
    useful when checking a sweep.  Use :func:`normalize_angle_deg` when a
    periodic orientation is required.
    """

    work_a = _finite(work_a_deg, "controller work-A angle")
    ratio = _positive_period(
        motor_deg_per_bed_rev, "motor degrees per bed revolution"
    )
    return work_a * 360.0 / ratio


@dataclass(frozen=True)
class ProvisionalRotationObservation:
    """One provisional A-D tape observation during a bed-rotation sweep."""

    label: str
    direction: RotationDirection | str
    pass_id: str
    nominal_bed_angle_deg: float
    controller_work_a_deg: float
    image_xy: tuple[float, float] | None = None
    image_orientation_deg: float | None = None

    def __post_init__(self):
        object.__setattr__(self, "label", _label(self.label))
        object.__setattr__(self, "direction", _direction(self.direction))
        object.__setattr__(self, "pass_id", _nonempty(self.pass_id, "pass ID"))
        object.__setattr__(
            self,
            "nominal_bed_angle_deg",
            normalize_angle_deg(
                _finite(self.nominal_bed_angle_deg, "nominal bed angle")
            ),
        )
        object.__setattr__(
            self,
            "controller_work_a_deg",
            _finite(self.controller_work_a_deg, "controller work-A angle"),
        )
        if self.image_xy is not None:
            if not isinstance(self.image_xy, (list, tuple)) or len(self.image_xy) != 2:
                raise ProvisionalRotationError(
                    "image_xy must contain exactly two coordinates"
                )
            object.__setattr__(
                self,
                "image_xy",
                (
                    _finite(self.image_xy[0], "image X"),
                    _finite(self.image_xy[1], "image Y"),
                ),
            )
        if self.image_orientation_deg is not None:
            object.__setattr__(
                self,
                "image_orientation_deg",
                _finite(self.image_orientation_deg, "image orientation"),
            )

    @property
    def work_a_deg(self) -> float:
        """Alias for the observed controller work-A motor degrees."""

        return self.controller_work_a_deg

    @property
    def image_centroid(self) -> tuple[float, float] | None:
        """Alias for the image-space tape centroid."""

        return self.image_xy

    @property
    def apparent_orientation_deg(self) -> float | None:
        """Alias for the apparent optical tape orientation."""

        return self.image_orientation_deg

    def as_dict(self) -> dict[str, Any]:
        result: dict[str, Any] = {
            "label": self.label,
            "direction": self.direction,
            "pass_id": self.pass_id,
            "nominal_bed_angle_deg": self.nominal_bed_angle_deg,
            "controller_work_a_deg": self.controller_work_a_deg,
        }
        if self.image_xy is not None:
            result["image_xy"] = list(self.image_xy)
        if self.image_orientation_deg is not None:
            result["image_orientation_deg"] = self.image_orientation_deg
        return result


@dataclass(frozen=True)
class ProvisionalRotationPolicy:
    """Conversion and evidence-matching settings for provisional sweeps."""

    motor_deg_per_bed_rev: float = DEFAULT_MOTOR_DEG_PER_BED_REV
    orientation_symmetry_deg: float = DEFAULT_ORIENTATION_SYMMETRY_DEG
    position_match_tolerance_deg: float = 0.01
    minimum_orbit_points: int = 3
    circle_singular_tolerance: float = 1.0e-12

    def __post_init__(self):
        object.__setattr__(
            self,
            "motor_deg_per_bed_rev",
            _positive_period(
                self.motor_deg_per_bed_rev,
                "motor degrees per bed revolution",
            ),
        )
        object.__setattr__(
            self,
            "orientation_symmetry_deg",
            _orientation_symmetry(self.orientation_symmetry_deg),
        )
        tolerance = _finite(
            self.position_match_tolerance_deg,
            "position match tolerance",
        )
        if not 0.0 <= tolerance < 180.0:
            raise ProvisionalRotationError(
                "position match tolerance must lie in [0, 180) degrees"
            )
        object.__setattr__(self, "position_match_tolerance_deg", tolerance)
        minimum_orbit_points = _finite(
            self.minimum_orbit_points, "minimum orbit points"
        )
        if (
            minimum_orbit_points != int(minimum_orbit_points)
            or minimum_orbit_points < 3
        ):
            raise ProvisionalRotationError(
                "minimum orbit points must be an integer of at least three"
            )
        object.__setattr__(
            self,
            "minimum_orbit_points",
            int(minimum_orbit_points),
        )
        singular = _finite(
            self.circle_singular_tolerance,
            "circle singular tolerance",
        )
        if not 0.0 < singular < 1.0:
            raise ProvisionalRotationError(
                "circle singular tolerance must lie in (0, 1)"
            )
        object.__setattr__(self, "circle_singular_tolerance", singular)

    def as_dict(self) -> dict[str, Any]:
        return {
            "motor_deg_per_bed_rev": self.motor_deg_per_bed_rev,
            "orientation_symmetry_deg": self.orientation_symmetry_deg,
            "position_match_tolerance_deg": self.position_match_tolerance_deg,
            "minimum_orbit_points": self.minimum_orbit_points,
            "circle_singular_tolerance": self.circle_singular_tolerance,
        }


@dataclass(frozen=True)
class ProvisionalRotationSample:
    """Controller-derived angular tracking for one tape observation."""

    label: str
    direction: str
    pass_id: str
    nominal_bed_angle_deg: float
    controller_work_a_deg: float
    controller_bed_angle_unwrapped_deg: float
    controller_bed_angle_deg: float
    angular_residual_deg: float
    image_xy: tuple[float, float] | None
    normalized_image_orientation_deg: float | None

    def as_dict(self) -> dict[str, Any]:
        return {
            "label": self.label,
            "direction": self.direction,
            "pass_id": self.pass_id,
            "nominal_bed_angle_deg": self.nominal_bed_angle_deg,
            "controller_work_a_deg": self.controller_work_a_deg,
            "controller_bed_angle_unwrapped_deg": (
                self.controller_bed_angle_unwrapped_deg
            ),
            "controller_bed_angle_deg": self.controller_bed_angle_deg,
            "angular_residual_deg": self.angular_residual_deg,
            "image_xy": (
                list(self.image_xy) if self.image_xy is not None else None
            ),
            "normalized_image_orientation_deg": (
                self.normalized_image_orientation_deg
            ),
        }


@dataclass(frozen=True)
class RotationTrackingSummary:
    """Aggregate wrapped controller-tracking error versus nominal bed angle."""

    sample_count: int
    mean_residual_deg: float
    standard_deviation_deg: float
    rms_residual_deg: float
    minimum_residual_deg: float
    maximum_residual_deg: float
    maximum_absolute_residual_deg: float

    def as_dict(self) -> dict[str, Any]:
        return {
            "sample_count": self.sample_count,
            "mean_residual_deg": self.mean_residual_deg,
            "standard_deviation_deg": self.standard_deviation_deg,
            "rms_residual_deg": self.rms_residual_deg,
            "minimum_residual_deg": self.minimum_residual_deg,
            "maximum_residual_deg": self.maximum_residual_deg,
            "maximum_absolute_residual_deg": self.maximum_absolute_residual_deg,
        }


@dataclass(frozen=True)
class BacklashEstimate:
    """Reverse-minus-forward angular hysteresis for one label and position."""

    label: str
    nominal_bed_angle_deg: float
    forward_count: int
    reverse_count: int
    forward_mean_bed_angle_deg: float
    reverse_mean_bed_angle_deg: float
    backlash_deg: float

    @property
    def hysteresis_deg(self) -> float:
        return self.backlash_deg

    def as_dict(self) -> dict[str, Any]:
        return {
            "label": self.label,
            "nominal_bed_angle_deg": self.nominal_bed_angle_deg,
            "forward_count": self.forward_count,
            "reverse_count": self.reverse_count,
            "forward_mean_bed_angle_deg": self.forward_mean_bed_angle_deg,
            "reverse_mean_bed_angle_deg": self.reverse_mean_bed_angle_deg,
            "backlash_deg": self.backlash_deg,
        }


@dataclass(frozen=True)
class ImageDirectionDifference:
    """Reverse-minus-forward image displacement at one label and bed angle."""

    label: str
    nominal_bed_angle_deg: float
    forward_count: int
    reverse_count: int
    forward_image_xy: tuple[float, float]
    reverse_image_xy: tuple[float, float]
    reverse_minus_forward_x_px: float
    reverse_minus_forward_y_px: float
    center_distance_px: float
    forward_orientation_deg: float | None
    reverse_orientation_deg: float | None
    orientation_delta_deg: float | None

    def as_dict(self) -> dict[str, Any]:
        return {
            "label": self.label,
            "nominal_bed_angle_deg": self.nominal_bed_angle_deg,
            "forward_count": self.forward_count,
            "reverse_count": self.reverse_count,
            "forward_image_xy": list(self.forward_image_xy),
            "reverse_image_xy": list(self.reverse_image_xy),
            "reverse_minus_forward_x_px": self.reverse_minus_forward_x_px,
            "reverse_minus_forward_y_px": self.reverse_minus_forward_y_px,
            "center_distance_px": self.center_distance_px,
            "forward_orientation_deg": self.forward_orientation_deg,
            "reverse_orientation_deg": self.reverse_orientation_deg,
            "orientation_delta_deg": self.orientation_delta_deg,
        }


@dataclass(frozen=True)
class RepeatabilityMetric:
    """Population angular-residual statistics for repeated sweeps."""

    label: str
    nominal_bed_angle_deg: float
    direction: str
    sample_count: int
    mean_residual_deg: float
    standard_deviation_deg: float
    minimum_residual_deg: float
    maximum_residual_deg: float
    range_deg: float

    @property
    def mean_deg(self) -> float:
        return self.mean_residual_deg

    @property
    def min_deg(self) -> float:
        return self.minimum_residual_deg

    @property
    def max_deg(self) -> float:
        return self.maximum_residual_deg

    def as_dict(self) -> dict[str, Any]:
        return {
            "label": self.label,
            "nominal_bed_angle_deg": self.nominal_bed_angle_deg,
            "direction": self.direction,
            "sample_count": self.sample_count,
            "mean_residual_deg": self.mean_residual_deg,
            "standard_deviation_deg": self.standard_deviation_deg,
            "minimum_residual_deg": self.minimum_residual_deg,
            "maximum_residual_deg": self.maximum_residual_deg,
            "range_deg": self.range_deg,
        }


@dataclass(frozen=True)
class ImageOrbitFit:
    """Algebraic Kasa circle fit to repeated image-space tape centroids."""

    label: str
    point_count: int
    center_x: float
    center_y: float
    radius: float
    rms_residual: float
    maximum_residual: float
    residuals: tuple[float, ...]

    @property
    def center(self) -> tuple[float, float]:
        return self.center_x, self.center_y

    def as_dict(self) -> dict[str, Any]:
        return {
            "label": self.label,
            "point_count": self.point_count,
            "center_x": self.center_x,
            "center_y": self.center_y,
            "radius": self.radius,
            "rms_residual": self.rms_residual,
            "maximum_residual": self.maximum_residual,
            "residuals": list(self.residuals),
        }


@dataclass(frozen=True)
class ProvisionalRotationAnalysis:
    """Read-only evidence report; never an activation or motion authority."""

    policy: ProvisionalRotationPolicy
    samples: tuple[ProvisionalRotationSample, ...]
    tracking: RotationTrackingSummary
    backlash: tuple[BacklashEstimate, ...]
    image_direction_differences: tuple[ImageDirectionDifference, ...]
    repeatability: tuple[RepeatabilityMetric, ...]
    image_orbits: tuple[ImageOrbitFit, ...]
    provisional: bool = True
    absolute_angular_truth: bool = False
    fiducial_ring_installed: bool = False
    hardware_or_model_authority: bool = False
    authorizes_mesh_update: bool = False
    changes_gcode: bool = False

    @property
    def observations(self) -> tuple[ProvisionalRotationSample, ...]:
        return self.samples

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": PROVISIONAL_ROTATION_SCHEMA,
            "provisional": self.provisional,
            "absolute_angular_truth": self.absolute_angular_truth,
            "fiducial_ring_installed": self.fiducial_ring_installed,
            "hardware_or_model_authority": self.hardware_or_model_authority,
            "authorizes_mesh_update": self.authorizes_mesh_update,
            "changes_gcode": self.changes_gcode,
            "policy": self.policy.as_dict(),
            "samples": [sample.as_dict() for sample in self.samples],
            "tracking": self.tracking.as_dict(),
            "backlash": [estimate.as_dict() for estimate in self.backlash],
            "image_direction_differences": [
                difference.as_dict()
                for difference in self.image_direction_differences
            ],
            "repeatability": [
                metric.as_dict() for metric in self.repeatability
            ],
            "image_orbits": [orbit.as_dict() for orbit in self.image_orbits],
        }


def _observation_tuple(
    observations: Iterable[ProvisionalRotationObservation],
) -> tuple[ProvisionalRotationObservation, ...]:
    if isinstance(observations, (str, bytes)):
        raise ProvisionalRotationError("observations must be observation records")
    try:
        records = tuple(observations)
    except TypeError as error:
        raise ProvisionalRotationError(
            "observations must be an iterable of observation records"
        ) from error
    if not records:
        raise ProvisionalRotationError("at least one observation is required")
    if not all(
        isinstance(record, ProvisionalRotationObservation) for record in records
    ):
        raise ProvisionalRotationError(
            "observations must contain only ProvisionalRotationObservation records"
        )
    return records


def _validate_pass_coherence(
    observations: tuple[ProvisionalRotationObservation, ...],
    policy: ProvisionalRotationPolicy,
) -> None:
    pass_directions: dict[str, str] = {}
    for observation in observations:
        previous_direction = pass_directions.setdefault(
            observation.pass_id, observation.direction
        )
        if previous_direction != observation.direction:
            raise ProvisionalRotationError(
                "pass %s mixes forward and reverse observations"
                % observation.pass_id
            )
        # A fine sweep traverses several adjacent bed angles while the same
        # physical tape label remains visible, so one pass may contain the
        # same label at several nominal positions.  Direction is the pass
        # invariant; position matching happens later per label and angle.


def _circular_mean_deg(values: Iterable[float], name: str) -> float:
    items = tuple(values)
    if not items:
        raise ProvisionalRotationError("%s needs at least one angle" % name)
    radians = [math.radians(value) for value in items]
    sine = statistics.fmean(math.sin(value) for value in radians)
    cosine = statistics.fmean(math.cos(value) for value in radians)
    if math.hypot(sine, cosine) <= 1.0e-12:
        raise ProvisionalRotationError(
            "%s has no defined circular mean for opposite angles" % name
        )
    return normalize_angle_deg(math.degrees(math.atan2(sine, cosine)))


def _residual_statistics(values: Iterable[float]) -> tuple[
    float, float, float, float, float
]:
    raw = tuple(values)
    if not raw:
        raise ProvisionalRotationError("statistics need at least one value")
    # Circular means normalize into [0, period).  Keep the residual centre in
    # [-period/2, period/2) so small negative residuals do not turn into an
    # apparent ~360 degree mean before unwrapping.
    center = signed_angle_difference_deg(
        _circular_mean_deg(raw, "residual set"), 0.0
    )
    unwrapped = tuple(
        center + signed_angle_difference_deg(value, center) for value in raw
    )
    mean = statistics.fmean(unwrapped)
    deviation = math.sqrt(
        statistics.fmean((value - mean) ** 2 for value in unwrapped)
    )
    return mean, deviation, min(unwrapped), max(unwrapped), max(unwrapped) - min(
        unwrapped
    )


def _position_clusters(
    observations: tuple[ProvisionalRotationObservation, ...],
    policy: ProvisionalRotationPolicy,
) -> tuple[list[dict[str, Any]], dict[int, int]]:
    clusters: list[dict[str, Any]] = []
    membership: dict[int, int] = {}
    ordered = sorted(
        enumerate(observations),
        key=lambda item: (
            item[1].label,
            item[1].nominal_bed_angle_deg,
        ),
    )
    for index, observation in ordered:
        chosen: int | None = None
        chosen_distance = math.inf
        for cluster_index, cluster in enumerate(clusters):
            if cluster["label"] != observation.label:
                continue
            center = _circular_mean_deg(
                cluster["nominal_angles"], "position cluster"
            )
            distance = abs(
                signed_angle_difference_deg(
                    observation.nominal_bed_angle_deg, center
                )
            )
            if (
                distance <= policy.position_match_tolerance_deg
                and distance < chosen_distance
            ):
                chosen = cluster_index
                chosen_distance = distance
        if chosen is None:
            chosen = len(clusters)
            clusters.append(
                {
                    "label": observation.label,
                    "nominal_angles": [],
                    "observation_indices": [],
                }
            )
        cluster = clusters[chosen]
        cluster["nominal_angles"].append(observation.nominal_bed_angle_deg)
        cluster["observation_indices"].append(index)
        membership[index] = chosen
    for cluster in clusters:
        cluster["nominal_bed_angle_deg"] = _circular_mean_deg(
            cluster["nominal_angles"], "position cluster"
        )
    order = sorted(
        range(len(clusters)),
        key=lambda index: (
            clusters[index]["label"],
            clusters[index]["nominal_bed_angle_deg"],
        ),
    )
    old_to_new = {
        old_index: new_index for new_index, old_index in enumerate(order)
    }
    ordered_clusters = [clusters[old_index] for old_index in order]
    renumbered = {
        observation_index: old_to_new[old_cluster_index]
        for observation_index, old_cluster_index in membership.items()
    }
    return ordered_clusters, renumbered


def _solve_three_by_three(
    matrix: list[list[float]],
    rhs: list[float],
    singular_tolerance: float,
) -> tuple[float, float, float]:
    augmented = [
        [matrix[row][column] for column in range(3)] + [rhs[row]]
        for row in range(3)
    ]
    scale = max(abs(value) for row in matrix for value in row)
    if scale <= 0.0:
        raise ProvisionalRotationError("image orbit points are degenerate")
    threshold = singular_tolerance * scale
    for column in range(3):
        pivot_row = max(
            range(column, 3),
            key=lambda row: abs(augmented[row][column]),
        )
        if abs(augmented[pivot_row][column]) <= threshold:
            raise ProvisionalRotationError(
                "image orbit points are collinear or degenerate"
            )
        if pivot_row != column:
            augmented[column], augmented[pivot_row] = (
                augmented[pivot_row],
                augmented[column],
            )
        pivot = augmented[column][column]
        for row in range(column + 1, 3):
            factor = augmented[row][column] / pivot
            for entry in range(column, 4):
                augmented[row][entry] -= factor * augmented[column][entry]
    solution = [0.0, 0.0, 0.0]
    for row in range(2, -1, -1):
        remainder = augmented[row][3] - sum(
            augmented[row][column] * solution[column]
            for column in range(row + 1, 3)
        )
        solution[row] = remainder / augmented[row][row]
    if not all(math.isfinite(value) for value in solution):
        raise ProvisionalRotationError("image orbit fit produced no solution")
    return solution[0], solution[1], solution[2]


def _fit_orbit_points(
    label: str,
    points: tuple[tuple[float, float], ...],
    policy: ProvisionalRotationPolicy,
) -> ImageOrbitFit:
    if len(points) < policy.minimum_orbit_points:
        raise ProvisionalRotationError(
            "label %s needs at least %d image points for an orbit fit"
            % (label, policy.minimum_orbit_points)
        )
    mean_x = statistics.fmean(point[0] for point in points)
    mean_y = statistics.fmean(point[1] for point in points)
    centered = tuple((x - mean_x, y - mean_y) for x, y in points)
    sxx = sum(x * x for x, _y in centered)
    syy = sum(y * y for _x, y in centered)
    sxy = sum(x * y for x, y in centered)
    trace = sxx + syy
    discriminant = math.hypot(sxx - syy, 2.0 * sxy)
    small_eigenvalue = 0.5 * (trace - discriminant)
    large_eigenvalue = 0.5 * (trace + discriminant)
    if (
        large_eigenvalue <= 0.0
        or small_eigenvalue
        <= policy.circle_singular_tolerance * large_eigenvalue
    ):
        raise ProvisionalRotationError(
            "image orbit points are collinear or degenerate"
        )
    sx = sum(x for x, _y in centered)
    sy = sum(y for _x, y in centered)
    count = float(len(centered))
    squared_radius_terms = tuple(x * x + y * y for x, y in centered)
    rhs = [
        sum(x * value for (x, _y), value in zip(centered, squared_radius_terms)),
        sum(y * value for (_x, y), value in zip(centered, squared_radius_terms)),
        sum(squared_radius_terms),
    ]
    matrix = [
        [sxx, sxy, sx],
        [sxy, syy, sy],
        [sx, sy, count],
    ]
    coefficient_x, coefficient_y, constant = _solve_three_by_three(
        matrix,
        rhs,
        policy.circle_singular_tolerance,
    )
    offset_x = coefficient_x / 2.0
    offset_y = coefficient_y / 2.0
    radius_squared = constant + offset_x * offset_x + offset_y * offset_y
    if radius_squared <= 0.0 or not math.isfinite(radius_squared):
        raise ProvisionalRotationError("image orbit has no finite radius")
    radius = math.sqrt(radius_squared)
    center_x = mean_x + offset_x
    center_y = mean_y + offset_y
    residuals = tuple(
        math.hypot(x - center_x, y - center_y) - radius for x, y in points
    )
    return ImageOrbitFit(
        label=label,
        point_count=len(points),
        center_x=center_x,
        center_y=center_y,
        radius=radius,
        rms_residual=math.sqrt(
            statistics.fmean(value * value for value in residuals)
        ),
        maximum_residual=max(abs(value) for value in residuals),
        residuals=residuals,
    )


def fit_image_orbit(
    observations: Iterable[ProvisionalRotationObservation],
    label: str,
    policy: ProvisionalRotationPolicy | None = None,
) -> ImageOrbitFit:
    """Fit one label's image-space centroid orbit with algebraic least squares."""

    policy = ProvisionalRotationPolicy() if policy is None else policy
    if not isinstance(policy, ProvisionalRotationPolicy):
        raise ProvisionalRotationError(
            "policy must be a ProvisionalRotationPolicy"
        )
    records = _observation_tuple(observations)
    _validate_pass_coherence(records, policy)
    normalized_label = _label(label)
    points = tuple(
        observation.image_xy
        for observation in records
        if observation.label == normalized_label
        and observation.image_xy is not None
    )
    if not points:
        raise ProvisionalRotationError(
            "label %s has no image-space centroids" % normalized_label
        )
    return _fit_orbit_points(normalized_label, points, policy)


def analyze_provisional_rotation(
    observations: Iterable[ProvisionalRotationObservation],
    policy: ProvisionalRotationPolicy | None = None,
) -> ProvisionalRotationAnalysis:
    """Analyze only provisional tape evidence from supervised bed rotations."""

    policy = ProvisionalRotationPolicy() if policy is None else policy
    if not isinstance(policy, ProvisionalRotationPolicy):
        raise ProvisionalRotationError(
            "policy must be a ProvisionalRotationPolicy"
        )
    records = _observation_tuple(observations)
    _validate_pass_coherence(records, policy)

    sample_records: list[ProvisionalRotationSample] = []
    for observation in records:
        controller_bed_unwrapped = controller_work_a_to_bed_angle_deg(
            observation.controller_work_a_deg,
            policy.motor_deg_per_bed_rev,
        )
        sample_records.append(
            ProvisionalRotationSample(
                label=observation.label,
                direction=observation.direction,
                pass_id=observation.pass_id,
                nominal_bed_angle_deg=observation.nominal_bed_angle_deg,
                controller_work_a_deg=observation.controller_work_a_deg,
                controller_bed_angle_unwrapped_deg=controller_bed_unwrapped,
                controller_bed_angle_deg=normalize_angle_deg(
                    controller_bed_unwrapped
                ),
                angular_residual_deg=signed_angle_difference_deg(
                    controller_bed_unwrapped,
                    observation.nominal_bed_angle_deg,
                ),
                image_xy=observation.image_xy,
                normalized_image_orientation_deg=(
                    normalize_orientation_deg(
                        observation.image_orientation_deg,
                        policy.orientation_symmetry_deg,
                    )
                    if observation.image_orientation_deg is not None
                    else None
                ),
            )
        )
    samples = tuple(sample_records)
    residual_values = tuple(sample.angular_residual_deg for sample in samples)
    mean, deviation, minimum, maximum, _range = _residual_statistics(
        residual_values
    )
    tracking = RotationTrackingSummary(
        sample_count=len(samples),
        mean_residual_deg=mean,
        standard_deviation_deg=deviation,
        rms_residual_deg=math.sqrt(
            statistics.fmean(value * value for value in residual_values)
        ),
        minimum_residual_deg=minimum,
        maximum_residual_deg=maximum,
        maximum_absolute_residual_deg=max(abs(value) for value in residual_values),
    )

    clusters, membership = _position_clusters(records, policy)
    backlash: list[BacklashEstimate] = []
    image_direction_differences: list[ImageDirectionDifference] = []
    repeatability: list[RepeatabilityMetric] = []
    samples_by_cluster: dict[int, list[ProvisionalRotationSample]] = {
        index: [] for index in range(len(clusters))
    }
    for sample_index, sample in enumerate(samples):
        samples_by_cluster[membership[sample_index]].append(sample)
    for cluster_index, cluster in enumerate(clusters):
        cluster_samples = samples_by_cluster[cluster_index]
        nominal = cluster["nominal_bed_angle_deg"]
        by_direction = {
            direction: [
                sample
                for sample in cluster_samples
                if sample.direction == direction
            ]
            for direction in (
                RotationDirection.FORWARD.value,
                RotationDirection.REVERSE.value,
            )
        }
        forward = by_direction[RotationDirection.FORWARD.value]
        reverse = by_direction[RotationDirection.REVERSE.value]
        if forward and reverse:
            forward_mean = _circular_mean_deg(
                (sample.controller_bed_angle_deg for sample in forward),
                "forward controller angles",
            )
            reverse_mean = _circular_mean_deg(
                (sample.controller_bed_angle_deg for sample in reverse),
                "reverse controller angles",
            )
            backlash.append(
                BacklashEstimate(
                    label=cluster["label"],
                    nominal_bed_angle_deg=nominal,
                    forward_count=len(forward),
                    reverse_count=len(reverse),
                    forward_mean_bed_angle_deg=forward_mean,
                    reverse_mean_bed_angle_deg=reverse_mean,
                    backlash_deg=signed_angle_difference_deg(
                        reverse_mean, forward_mean
                    ),
                )
            )
            forward_points = [
                sample.image_xy
                for sample in forward
                if sample.image_xy is not None
            ]
            reverse_points = [
                sample.image_xy
                for sample in reverse
                if sample.image_xy is not None
            ]
            if forward_points and reverse_points:
                forward_xy = (
                    statistics.fmean(point[0] for point in forward_points),
                    statistics.fmean(point[1] for point in forward_points),
                )
                reverse_xy = (
                    statistics.fmean(point[0] for point in reverse_points),
                    statistics.fmean(point[1] for point in reverse_points),
                )
                forward_orientations = [
                    sample.normalized_image_orientation_deg
                    for sample in forward
                    if sample.normalized_image_orientation_deg is not None
                ]
                reverse_orientations = [
                    sample.normalized_image_orientation_deg
                    for sample in reverse
                    if sample.normalized_image_orientation_deg is not None
                ]
                forward_orientation = (
                    _circular_mean_deg(
                        forward_orientations, "forward image orientations"
                    )
                    if forward_orientations
                    else None
                )
                reverse_orientation = (
                    _circular_mean_deg(
                        reverse_orientations, "reverse image orientations"
                    )
                    if reverse_orientations
                    else None
                )
                orientation_delta = (
                    signed_angle_difference_deg(
                        reverse_orientation, forward_orientation
                    )
                    if forward_orientation is not None
                    and reverse_orientation is not None
                    else None
                )
                dx = reverse_xy[0] - forward_xy[0]
                dy = reverse_xy[1] - forward_xy[1]
                image_direction_differences.append(
                    ImageDirectionDifference(
                        label=cluster["label"],
                        nominal_bed_angle_deg=nominal,
                        forward_count=len(forward_points),
                        reverse_count=len(reverse_points),
                        forward_image_xy=forward_xy,
                        reverse_image_xy=reverse_xy,
                        reverse_minus_forward_x_px=dx,
                        reverse_minus_forward_y_px=dy,
                        center_distance_px=math.hypot(dx, dy),
                        forward_orientation_deg=forward_orientation,
                        reverse_orientation_deg=reverse_orientation,
                        orientation_delta_deg=orientation_delta,
                    )
                )
        for direction in (
            RotationDirection.FORWARD.value,
            RotationDirection.REVERSE.value,
        ):
            group = by_direction[direction]
            if not group:
                continue
            (
                mean_residual,
                standard_deviation,
                minimum_residual,
                maximum_residual,
                range_deg,
            ) = _residual_statistics(
                sample.angular_residual_deg for sample in group
            )
            repeatability.append(
                RepeatabilityMetric(
                    label=cluster["label"],
                    nominal_bed_angle_deg=nominal,
                    direction=direction,
                    sample_count=len(group),
                    mean_residual_deg=mean_residual,
                    standard_deviation_deg=standard_deviation,
                    minimum_residual_deg=minimum_residual,
                    maximum_residual_deg=maximum_residual,
                    range_deg=range_deg,
                )
            )

    image_orbits: list[ImageOrbitFit] = []
    for label in SUPPORTED_LABELS:
        points = tuple(
            observation.image_xy
            for observation in records
            if observation.label == label and observation.image_xy is not None
        )
        if len(points) >= policy.minimum_orbit_points:
            image_orbits.append(_fit_orbit_points(label, points, policy))

    return ProvisionalRotationAnalysis(
        policy=policy,
        samples=samples,
        tracking=tracking,
        backlash=tuple(backlash),
        image_direction_differences=tuple(image_direction_differences),
        repeatability=tuple(repeatability),
        image_orbits=tuple(image_orbits),
    )


__all__ = [
    "BacklashEstimate",
    "DEFAULT_MOTOR_DEG_PER_BED_REV",
    "DEFAULT_ORIENTATION_SYMMETRY_DEG",
    "ImageOrbitFit",
    "ImageDirectionDifference",
    "PROVISIONAL_ROTATION_SCHEMA",
    "ProvisionalRotationAnalysis",
    "ProvisionalRotationError",
    "ProvisionalRotationObservation",
    "ProvisionalRotationPolicy",
    "ProvisionalRotationSample",
    "RepeatabilityMetric",
    "RotationDirection",
    "RotationTrackingSummary",
    "SUPPORTED_LABELS",
    "analyze_provisional_rotation",
    "controller_work_a_to_bed_angle_deg",
    "fit_image_orbit",
    "normalize_angle_deg",
    "normalize_orientation_deg",
    "signed_angle_difference_deg",
]
