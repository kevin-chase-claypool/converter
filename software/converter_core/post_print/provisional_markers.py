"""Session-local provisional observations of handwritten bed tape markers.

This module deliberately models reconnaissance evidence only.  A tape marker
session never becomes a :class:`~.models.BedRegistration`, establishes no
distance to the absent B00-B19 fiducial ring, and carries no path to profile or
compensation-mesh activation.
"""

from __future__ import annotations

from dataclasses import dataclass, field
import json
import math
import statistics
from typing import Any, Iterable

from .models import (
    canonical_json,
    finite,
    require_sha256,
    require_text,
    sha256_canonical,
)


TAPE_OBSERVATION_SCHEMA = "xytheta-provisional-tape-observation-v1"
PROVISIONAL_MARKER_SESSION_SCHEMA = "xytheta-provisional-bed-markers-v1"
CONTROLLER_EVIDENCE_SCHEMA = "xytheta-provisional-controller-evidence-v1"
TAPE_REPEATABILITY_SCHEMA = (
    "xytheta-provisional-bed-marker-repeatability-v1"
)
VALID_LABELS = ("A", "B", "C", "D")
VALID_DIRECTIONS = ("forward", "reverse")
AUTHORITY_NOTE = (
    "Session-local provisional tape observations only. No fiducial ring is "
    "installed and no angular truth, bed registration, paper registration, "
    "profile activation, compensation-mesh update, or G-code change is "
    "established or permitted by this record."
)


def _finite(value: Any, name: str) -> float:
    if isinstance(value, bool):
        raise ValueError("%s must be numeric" % name)
    parsed = finite(value, name)
    return 0.0 if parsed == 0.0 else parsed


def _positive_integer(value: Any, name: str) -> int:
    if isinstance(value, bool) or not isinstance(value, int):
        raise ValueError("%s must be a positive integer" % name)
    if value < 1:
        raise ValueError("%s must be a positive integer" % name)
    return value


def _unit_interval(value: Any, name: str) -> float:
    parsed = _finite(value, name)
    if not 0.0 <= parsed <= 1.0:
        raise ValueError("%s must lie in [0, 1]" % name)
    return parsed


def _nonnegative(value: Any, name: str) -> float:
    parsed = _finite(value, name)
    if parsed < 0.0:
        raise ValueError("%s must not be negative" % name)
    return parsed


def _angle_delta_deg(value: Any, name: str) -> float:
    parsed = _finite(value, name) % 360.0
    return 0.0 if parsed == 0.0 else parsed


def _point(value: Any, name: str) -> tuple[float, float]:
    if not isinstance(value, (list, tuple)) or len(value) != 2:
        raise ValueError("%s must contain exactly two coordinates" % name)
    return _finite(value[0], name + " X"), _finite(value[1], name + " Y")


def _require_bool(value: Any, name: str) -> bool:
    if not isinstance(value, bool):
        raise ValueError("%s must be boolean" % name)
    return value


def _text_tuple(value: Any, name: str) -> tuple[str, ...]:
    if not isinstance(value, (list, tuple)) or not value:
        raise ValueError("%s must be a non-empty list or tuple" % name)
    return tuple(require_text(item, name) for item in value)


def _require_mapping(value: Any, name: str) -> dict[str, Any]:
    if not isinstance(value, dict):
        raise ValueError("%s must be an object" % name)
    return value


def _require_exact_keys(
    data: Any, required: Iterable[str], name: str
) -> dict[str, Any]:
    mapping = _require_mapping(data, name)
    required_set = set(required)
    missing = sorted(required_set - set(mapping), key=str)
    if missing:
        raise ValueError("%s is missing %s" % (name, ", ".join(missing)))
    extra = sorted(set(mapping) - required_set, key=str)
    if extra:
        raise ValueError(
            "%s contains unsupported fields: %s" % (name, ", ".join(extra))
        )
    return mapping


def _check_fixed_authority(
    data: dict[str, Any],
    *,
    name: str,
) -> None:
    expected = {
        "provisional": True,
        "fiducial_ring_installed": False,
        "angular_truth": False,
        "excluded_from_profile_activation": True,
    }
    for key, value in expected.items():
        if key not in data:
            raise ValueError("%s must state %s=%r" % (name, key, value))
        if data[key] is not value:
            raise ValueError(
                "%s cannot change fixed authority field %s" % (name, key)
            )


def _validate_convex_quad(points: tuple[tuple[float, float], ...]) -> None:
    if len(points) != 4:
        raise ValueError("corners_px must contain exactly four points")
    crosses: list[float] = []
    for index in range(4):
        first = points[index]
        second = points[(index + 1) % 4]
        third = points[(index + 2) % 4]
        cross = (
            (second[0] - first[0]) * (third[1] - second[1])
            - (second[1] - first[1]) * (third[0] - second[0])
        )
        if not math.isfinite(cross) or abs(cross) <= 1e-9:
            raise ValueError("corners_px must be a non-degenerate convex quad")
        crosses.append(cross)
    if not (
        all(value > 0.0 for value in crosses)
        or all(value < 0.0 for value in crosses)
    ):
        raise ValueError("corners_px must be ordered around a convex quad")


@dataclass(frozen=True)
class ControllerEvidenceSnapshot:
    """Controller state captured with a stopped marker-observation burst."""

    captured_at: str
    state: str
    work_offset: str
    homed: bool
    registered: bool
    pen_clear: bool
    parked: bool
    pose_stable: bool
    sample_age_seconds: float

    def __post_init__(self):
        object.__setattr__(
            self, "captured_at", require_text(self.captured_at, "capture time")
        )
        object.__setattr__(self, "state", require_text(self.state, "controller state"))
        work_offset = require_text(self.work_offset, "work offset")
        if work_offset != "G54":
            raise ValueError("provisional marker captures require the G54 work offset")
        object.__setattr__(self, "work_offset", work_offset)
        for name in ("homed", "registered", "pen_clear", "parked", "pose_stable"):
            object.__setattr__(
                self, name, _require_bool(getattr(self, name), name.replace("_", " "))
            )
        object.__setattr__(
            self,
            "sample_age_seconds",
            _nonnegative(self.sample_age_seconds, "sample age seconds"),
        )

    @property
    def ready_for_provisional_capture(self) -> bool:
        """Whether the recorded snapshot satisfies the fixed capture posture."""
        return (
            self.state.casefold() == "idle"
            and self.homed
            and self.registered
            and self.pen_clear
            and self.parked
            and self.pose_stable
        )

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": CONTROLLER_EVIDENCE_SCHEMA,
            "captured_at": self.captured_at,
            "state": self.state,
            "work_offset": self.work_offset,
            "homed": self.homed,
            "registered": self.registered,
            "pen_clear": self.pen_clear,
            "parked": self.parked,
            "pose_stable": self.pose_stable,
            "sample_age_seconds": self.sample_age_seconds,
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ControllerEvidenceSnapshot":
        mapping = _require_exact_keys(
            data,
            (
                "schema",
                "captured_at",
                "state",
                "work_offset",
                "homed",
                "registered",
                "pen_clear",
                "parked",
                "pose_stable",
                "sample_age_seconds",
            ),
            "controller evidence",
        )
        if mapping["schema"] != CONTROLLER_EVIDENCE_SCHEMA:
            raise ValueError("controller evidence has an unsupported schema")
        return cls(
            captured_at=mapping["captured_at"],
            state=mapping["state"],
            work_offset=mapping["work_offset"],
            homed=mapping["homed"],
            registered=mapping["registered"],
            pen_clear=mapping["pen_clear"],
            parked=mapping["parked"],
            pose_stable=mapping["pose_stable"],
            sample_age_seconds=mapping["sample_age_seconds"],
        )


@dataclass(frozen=True)
class TapeLabelObservation:
    """One provisional recognition of an A-D tape marker in an image burst."""

    observation_id: str
    session_id: str
    step_id: str
    label: str
    pixel_center: tuple[float, float]
    apparent_orientation_deg: float
    confidence: float
    quality: float
    margin: float
    source_frame_ids: tuple[str, ...]
    source_frame_sha256s: tuple[str, ...]
    commanded_work_a_deg: float
    observed_work_a_deg: float
    observed_machine_a_deg: float
    controller_evidence: ControllerEvidenceSnapshot
    corners_px: tuple[tuple[float, float], ...] = ()
    provisional: bool = field(default=True, init=False)
    fiducial_ring_installed: bool = field(default=False, init=False)
    angular_truth: bool = field(default=False, init=False)
    excluded_from_profile_activation: bool = field(default=True, init=False)

    def __post_init__(self):
        object.__setattr__(
            self,
            "observation_id",
            require_text(self.observation_id, "observation ID"),
        )
        object.__setattr__(
            self, "session_id", require_text(self.session_id, "session ID")
        )
        object.__setattr__(self, "step_id", require_text(self.step_id, "step ID"))
        if self.label not in VALID_LABELS:
            raise ValueError("tape label must be one of A, B, C, D")
        object.__setattr__(
            self, "pixel_center", _point(self.pixel_center, "pixel center")
        )
        object.__setattr__(
            self,
            "apparent_orientation_deg",
            _angle_delta_deg(
                self.apparent_orientation_deg, "apparent orientation"
            ),
        )
        object.__setattr__(
            self, "confidence", _unit_interval(self.confidence, "confidence")
        )
        object.__setattr__(self, "quality", _unit_interval(self.quality, "quality"))
        object.__setattr__(self, "margin", _unit_interval(self.margin, "margin"))

        raw_corners = self.corners_px
        if raw_corners is None:
            corners: tuple[tuple[float, float], ...] = ()
        else:
            if not isinstance(raw_corners, (list, tuple)):
                raise ValueError("corners_px must be a list or tuple of four points")
            corners = tuple(
                _point(point, "pixel corner") for point in raw_corners
            )
            if corners:
                _validate_convex_quad(corners)
        object.__setattr__(self, "corners_px", corners)

        frame_ids = _text_tuple(self.source_frame_ids, "source frame IDs")
        if len(frame_ids) != len(set(frame_ids)):
            raise ValueError("source frame IDs must be unique")
        object.__setattr__(self, "source_frame_ids", frame_ids)
        raw_hashes = self.source_frame_sha256s
        if not isinstance(raw_hashes, (list, tuple)):
            raise ValueError("source frame SHA-256 values must be a list or tuple")
        frame_hashes = tuple(
            require_sha256(value, "source frame SHA-256") for value in raw_hashes
        )
        if len(frame_hashes) != len(frame_ids):
            raise ValueError(
                "source frame IDs and SHA-256 values must have equal length"
            )
        object.__setattr__(self, "source_frame_sha256s", frame_hashes)

        for name in (
            "commanded_work_a_deg",
            "observed_work_a_deg",
            "observed_machine_a_deg",
        ):
            object.__setattr__(self, name, _finite(getattr(self, name), name))
        if not isinstance(self.controller_evidence, ControllerEvidenceSnapshot):
            raise ValueError(
                "controller_evidence must be a ControllerEvidenceSnapshot"
            )

        fixed = {
            "provisional": True,
            "fiducial_ring_installed": False,
            "angular_truth": False,
            "excluded_from_profile_activation": True,
        }
        for name, expected in fixed.items():
            if getattr(self, name) is not expected:
                raise ValueError(
                    "tape observation cannot change fixed authority field %s"
                    % name
                )

    @property
    def source_frame_count(self) -> int:
        return len(self.source_frame_ids)

    @property
    def sha256(self) -> str:
        return sha256_canonical(self.as_dict())

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": TAPE_OBSERVATION_SCHEMA,
            "observation_id": self.observation_id,
            "session_id": self.session_id,
            "step_id": self.step_id,
            "label": self.label,
            "pixel_center_px": list(self.pixel_center),
            "corners_px": [list(point) for point in self.corners_px],
            "apparent_orientation_deg": self.apparent_orientation_deg,
            "confidence": self.confidence,
            "quality": self.quality,
            "margin": self.margin,
            "source_frame_ids": list(self.source_frame_ids),
            "source_frame_sha256s": list(self.source_frame_sha256s),
            "commanded_work_a_deg": self.commanded_work_a_deg,
            "observed_work_a_deg": self.observed_work_a_deg,
            "observed_machine_a_deg": self.observed_machine_a_deg,
            "controller_evidence": self.controller_evidence.as_dict(),
            "provisional": self.provisional,
            "fiducial_ring_installed": self.fiducial_ring_installed,
            "angular_truth": self.angular_truth,
            "excluded_from_profile_activation": (
                self.excluded_from_profile_activation
            ),
        }

    def to_json(self) -> str:
        return json.dumps(
            self.as_dict(), indent=2, sort_keys=True, allow_nan=False
        ) + "\n"

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "TapeLabelObservation":
        mapping = _require_exact_keys(
            data,
            (
                "schema",
                "observation_id",
                "session_id",
                "step_id",
                "label",
                "pixel_center_px",
                "corners_px",
                "apparent_orientation_deg",
                "confidence",
                "quality",
                "margin",
                "source_frame_ids",
                "source_frame_sha256s",
                "commanded_work_a_deg",
                "observed_work_a_deg",
                "observed_machine_a_deg",
                "controller_evidence",
                "provisional",
                "fiducial_ring_installed",
                "angular_truth",
                "excluded_from_profile_activation",
            ),
            "tape observation",
        )
        if mapping["schema"] != TAPE_OBSERVATION_SCHEMA:
            raise ValueError("tape observation has an unsupported schema")
        _check_fixed_authority(mapping, name="tape observation")
        corners_data = mapping["corners_px"]
        if corners_data is None:
            corners: tuple[tuple[float, float], ...] = ()
        elif isinstance(corners_data, (list, tuple)):
            corners = tuple(corners_data)
        else:
            raise ValueError("corners_px must be a list, tuple, or null")
        return cls(
            observation_id=mapping["observation_id"],
            session_id=mapping["session_id"],
            step_id=mapping["step_id"],
            label=mapping["label"],
            pixel_center=mapping["pixel_center_px"],
            corners_px=corners,
            apparent_orientation_deg=mapping["apparent_orientation_deg"],
            confidence=mapping["confidence"],
            quality=mapping["quality"],
            margin=mapping["margin"],
            source_frame_ids=mapping["source_frame_ids"],
            source_frame_sha256s=mapping["source_frame_sha256s"],
            commanded_work_a_deg=mapping["commanded_work_a_deg"],
            observed_work_a_deg=mapping["observed_work_a_deg"],
            observed_machine_a_deg=mapping["observed_machine_a_deg"],
            controller_evidence=ControllerEvidenceSnapshot.from_dict(
                mapping["controller_evidence"]
            ),
        )


@dataclass(frozen=True)
class ProvisionalMarkerStep:
    """One stopped commanded-bed position and the labels recognized there."""

    step_id: str
    direction: str
    commanded_bed_angle_deg: float
    observations: tuple[TapeLabelObservation, ...] = ()

    def __post_init__(self):
        object.__setattr__(self, "step_id", require_text(self.step_id, "step ID"))
        if self.direction not in VALID_DIRECTIONS:
            raise ValueError("step direction must be 'forward' or 'reverse'")
        object.__setattr__(
            self,
            "commanded_bed_angle_deg",
            _angle_delta_deg(
                self.commanded_bed_angle_deg, "commanded bed angle"
            ),
        )
        if not isinstance(self.observations, (list, tuple)):
            raise ValueError("step observations must be a list or tuple")
        observations = tuple(self.observations)
        if not all(
            isinstance(observation, TapeLabelObservation)
            for observation in observations
        ):
            raise ValueError("step observations must be TapeLabelObservation records")
        labels = [observation.label for observation in observations]
        if len(labels) != len(set(labels)):
            raise ValueError("a tape label can appear at most once per step")
        if any(observation.step_id != self.step_id for observation in observations):
            raise ValueError("observation step ID must match its containing step")
        object.__setattr__(self, "observations", observations)

    def as_dict(self) -> dict[str, Any]:
        return {
            "step_id": self.step_id,
            "direction": self.direction,
            "commanded_bed_angle_deg": self.commanded_bed_angle_deg,
            "observations": [
                observation.as_dict() for observation in self.observations
            ],
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ProvisionalMarkerStep":
        mapping = _require_exact_keys(
            data,
            (
                "step_id",
                "direction",
                "commanded_bed_angle_deg",
                "observations",
            ),
            "marker step",
        )
        raw_observations = mapping["observations"]
        if not isinstance(raw_observations, (list, tuple)):
            raise ValueError("marker step observations must be a list or tuple")
        return cls(
            step_id=mapping["step_id"],
            direction=mapping["direction"],
            commanded_bed_angle_deg=mapping["commanded_bed_angle_deg"],
            observations=tuple(
                TapeLabelObservation.from_dict(observation)
                for observation in raw_observations
            ),
        )


@dataclass(frozen=True)
class ProvisionalMarkerSession:
    """An ordered, explicitly non-authoritative tape-marker reconnaissance."""

    session_id: str
    created_at: str
    camera_source: str
    image_width: int
    image_height: int
    raw_orientation_deg: float
    steps: tuple[ProvisionalMarkerStep, ...]
    authority_note: str = field(default=AUTHORITY_NOTE, init=False)
    provisional: bool = field(default=True, init=False)
    fiducial_ring_installed: bool = field(default=False, init=False)
    angular_truth: bool = field(default=False, init=False)
    excluded_from_profile_activation: bool = field(default=True, init=False)

    def __post_init__(self):
        object.__setattr__(
            self, "session_id", require_text(self.session_id, "session ID")
        )
        object.__setattr__(
            self, "created_at", require_text(self.created_at, "creation time")
        )
        object.__setattr__(
            self, "camera_source", require_text(self.camera_source, "camera source")
        )
        object.__setattr__(
            self, "image_width", _positive_integer(self.image_width, "image width")
        )
        object.__setattr__(
            self, "image_height", _positive_integer(self.image_height, "image height")
        )
        object.__setattr__(
            self,
            "raw_orientation_deg",
            _angle_delta_deg(self.raw_orientation_deg, "raw orientation"),
        )
        if not isinstance(self.steps, (list, tuple)):
            raise ValueError("marker session steps must be a list or tuple")
        steps = tuple(self.steps)
        if not steps or not all(
            isinstance(step, ProvisionalMarkerStep) for step in steps
        ):
            raise ValueError("marker session needs at least one marker step")
        step_ids = [step.step_id for step in steps]
        if len(step_ids) != len(set(step_ids)):
            raise ValueError("marker session step IDs must be unique")
        object.__setattr__(self, "steps", steps)

        observations = self.observations
        if not observations:
            raise ValueError(
                "marker session needs at least one tape label observation"
            )
        observation_ids = [item.observation_id for item in observations]
        if len(observation_ids) != len(set(observation_ids)):
            raise ValueError("marker session observation IDs must be unique")
        if any(item.session_id != self.session_id for item in observations):
            raise ValueError("observation session ID must match its session")
        if self.authority_note != AUTHORITY_NOTE:
            raise ValueError("marker session cannot change its authority note")
        fixed = {
            "provisional": True,
            "fiducial_ring_installed": False,
            "angular_truth": False,
            "excluded_from_profile_activation": True,
        }
        for name, expected in fixed.items():
            if getattr(self, name) is not expected:
                raise ValueError(
                    "marker session cannot change fixed authority field %s"
                    % name
                )

    @property
    def observations(self) -> tuple[TapeLabelObservation, ...]:
        return tuple(
            observation
            for step in self.steps
            for observation in step.observations
        )

    @property
    def sha256(self) -> str:
        return sha256_canonical(self.as_dict())

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": PROVISIONAL_MARKER_SESSION_SCHEMA,
            "session_id": self.session_id,
            "created_at": self.created_at,
            "camera_source": self.camera_source,
            "image_width": self.image_width,
            "image_height": self.image_height,
            "raw_orientation_deg": self.raw_orientation_deg,
            "steps": [step.as_dict() for step in self.steps],
            "authority_note": self.authority_note,
            "provisional": self.provisional,
            "fiducial_ring_installed": self.fiducial_ring_installed,
            "angular_truth": self.angular_truth,
            "excluded_from_profile_activation": (
                self.excluded_from_profile_activation
            ),
        }

    def to_json(self) -> str:
        return json.dumps(
            self.as_dict(), indent=2, sort_keys=True, allow_nan=False
        ) + "\n"

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ProvisionalMarkerSession":
        mapping = _require_exact_keys(
            data,
            (
                "schema",
                "session_id",
                "created_at",
                "camera_source",
                "image_width",
                "image_height",
                "raw_orientation_deg",
                "steps",
                "authority_note",
                "provisional",
                "fiducial_ring_installed",
                "angular_truth",
                "excluded_from_profile_activation",
            ),
            "provisional marker session",
        )
        if mapping["schema"] != PROVISIONAL_MARKER_SESSION_SCHEMA:
            raise ValueError("provisional marker session has an unsupported schema")
        _check_fixed_authority(mapping, name="provisional marker session")
        if mapping["authority_note"] != AUTHORITY_NOTE:
            raise ValueError("provisional marker session authority note was changed")
        raw_steps = mapping["steps"]
        if not isinstance(raw_steps, (list, tuple)):
            raise ValueError("marker session steps must be a list or tuple")
        return cls(
            session_id=mapping["session_id"],
            created_at=mapping["created_at"],
            camera_source=mapping["camera_source"],
            image_width=mapping["image_width"],
            image_height=mapping["image_height"],
            raw_orientation_deg=mapping["raw_orientation_deg"],
            steps=tuple(
                ProvisionalMarkerStep.from_dict(step) for step in raw_steps
            ),
        )


@dataclass(frozen=True)
class TapeLabelRepeatability:
    """Descriptive, unweighted repeated-view statistics for one tape label."""

    label: str
    observation_count: int
    mean_pixel_x: float
    std_pixel_x: float
    mean_pixel_y: float
    std_pixel_y: float
    orientation_circular_mean_deg: float
    orientation_circular_std_deg: float
    orientation_resultant_length: float
    mean_observed_work_a_deg: float
    std_observed_work_a_deg: float
    observed_work_a_range_deg: float
    mean_confidence: float

    def __post_init__(self):
        if self.label not in VALID_LABELS:
            raise ValueError("repeatability label must be one of A, B, C, D")
        object.__setattr__(
            self,
            "observation_count",
            _positive_integer(self.observation_count, "observation count"),
        )
        for name in (
            "mean_pixel_x",
            "mean_pixel_y",
            "mean_observed_work_a_deg",
        ):
            object.__setattr__(self, name, _finite(getattr(self, name), name))
        for name in (
            "std_pixel_x",
            "std_pixel_y",
            "orientation_circular_std_deg",
            "std_observed_work_a_deg",
            "observed_work_a_range_deg",
        ):
            object.__setattr__(self, name, _nonnegative(getattr(self, name), name))
        object.__setattr__(
            self,
            "orientation_circular_mean_deg",
            _angle_delta_deg(
                self.orientation_circular_mean_deg,
                "orientation circular mean",
            ),
        )
        object.__setattr__(
            self,
            "orientation_resultant_length",
            _unit_interval(
                self.orientation_resultant_length, "orientation resultant length"
            ),
        )
        object.__setattr__(
            self,
            "mean_confidence",
            _unit_interval(self.mean_confidence, "mean confidence"),
        )

    def as_dict(self) -> dict[str, Any]:
        return {
            "label": self.label,
            "observation_count": self.observation_count,
            "mean_pixel_x": self.mean_pixel_x,
            "std_pixel_x": self.std_pixel_x,
            "mean_pixel_y": self.mean_pixel_y,
            "std_pixel_y": self.std_pixel_y,
            "orientation_circular_mean_deg": (
                self.orientation_circular_mean_deg
            ),
            "orientation_circular_std_deg": self.orientation_circular_std_deg,
            "orientation_resultant_length": self.orientation_resultant_length,
            "mean_observed_work_a_deg": self.mean_observed_work_a_deg,
            "std_observed_work_a_deg": self.std_observed_work_a_deg,
            "observed_work_a_range_deg": self.observed_work_a_range_deg,
            "mean_confidence": self.mean_confidence,
        }


@dataclass(frozen=True)
class TapeRepeatabilitySummary:
    """Per-label descriptive statistics with the same fixed provisional authority."""

    session_id: str
    observation_count: int
    labels: tuple[TapeLabelRepeatability, ...]
    provisional: bool = field(default=True, init=False)
    fiducial_ring_installed: bool = field(default=False, init=False)
    angular_truth: bool = field(default=False, init=False)
    excluded_from_profile_activation: bool = field(default=True, init=False)

    def __post_init__(self):
        object.__setattr__(
            self, "session_id", require_text(self.session_id, "session ID")
        )
        object.__setattr__(
            self,
            "observation_count",
            _positive_integer(self.observation_count, "observation count"),
        )
        labels = tuple(self.labels)
        if not labels or not all(
            isinstance(item, TapeLabelRepeatability) for item in labels
        ):
            raise ValueError(
                "repeatability summary needs TapeLabelRepeatability records"
            )
        names = [item.label for item in labels]
        if len(names) != len(set(names)):
            raise ValueError("repeatability summary labels must be unique")
        if sum(item.observation_count for item in labels) != self.observation_count:
            raise ValueError("repeatability label counts do not match the total")
        object.__setattr__(self, "labels", labels)

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": TAPE_REPEATABILITY_SCHEMA,
            "session_id": self.session_id,
            "observation_count": self.observation_count,
            "labels": [label.as_dict() for label in self.labels],
            "provisional": self.provisional,
            "fiducial_ring_installed": self.fiducial_ring_installed,
            "angular_truth": self.angular_truth,
            "excluded_from_profile_activation": (
                self.excluded_from_profile_activation
            ),
        }

    def to_json(self) -> str:
        return json.dumps(
            self.as_dict(), indent=2, sort_keys=True, allow_nan=False
        ) + "\n"


def _population_std(values: list[float]) -> float:
    if len(values) < 2:
        return 0.0
    return float(statistics.pstdev(values))


def _circular_statistics(angles_deg: list[float]) -> tuple[float, float, float]:
    radians = [math.radians(value) for value in angles_deg]
    cosine = math.fsum(math.cos(value) for value in radians) / len(radians)
    sine = math.fsum(math.sin(value) for value in radians) / len(radians)
    resultant = min(1.0, math.hypot(cosine, sine))
    mean = _angle_delta_deg(math.degrees(math.atan2(sine, cosine)), "circular mean")
    if resultant >= 1.0 - 1e-15:
        circular_std = 0.0
    else:
        # Clamp at the antipodal maximum so the descriptive result stays in
        # degrees of arc rather than diverging for a nearly uniform sample.
        effective_resultant = max(
            resultant, math.exp(-(math.pi ** 2) / 2.0)
        )
        circular_std = math.degrees(
            math.sqrt(max(0.0, -2.0 * math.log(effective_resultant)))
        )
    return mean, circular_std, resultant


def summarize_tape_repeatability(
    session: ProvisionalMarkerSession,
) -> TapeRepeatabilitySummary:
    """Return unweighted per-label descriptive statistics for one tape session.

    Pixel and work-A statistics use population standard deviation because a
    single visit is valid and the result is a descriptive session summary, not
    an uncertainty estimate.  Orientation uses a circular mean and Mardia's
    circular standard deviation; it claims no absolute angular truth.
    """
    if not isinstance(session, ProvisionalMarkerSession):
        raise TypeError("session must be a ProvisionalMarkerSession")

    grouped: dict[str, list[TapeLabelObservation]] = {}
    for observation in session.observations:
        grouped.setdefault(observation.label, []).append(observation)

    summaries = []
    for label in sorted(grouped):
        observations = grouped[label]
        pixel_x = [item.pixel_center[0] for item in observations]
        pixel_y = [item.pixel_center[1] for item in observations]
        orientations = [
            item.apparent_orientation_deg for item in observations
        ]
        observed_work_a = [
            item.observed_work_a_deg for item in observations
        ]
        circular_mean, circular_std, resultant = _circular_statistics(
            orientations
        )
        summaries.append(
            TapeLabelRepeatability(
                label=label,
                observation_count=len(observations),
                mean_pixel_x=float(statistics.fmean(pixel_x)),
                std_pixel_x=_population_std(pixel_x),
                mean_pixel_y=float(statistics.fmean(pixel_y)),
                std_pixel_y=_population_std(pixel_y),
                orientation_circular_mean_deg=circular_mean,
                orientation_circular_std_deg=circular_std,
                orientation_resultant_length=resultant,
                mean_observed_work_a_deg=float(
                    statistics.fmean(observed_work_a)
                ),
                std_observed_work_a_deg=_population_std(observed_work_a),
                observed_work_a_range_deg=max(observed_work_a)
                - min(observed_work_a),
                mean_confidence=float(
                    statistics.fmean(
                        [item.confidence for item in observations]
                    )
                ),
            )
        )
    return TapeRepeatabilitySummary(
        session_id=session.session_id,
        observation_count=len(session.observations),
        labels=tuple(summaries),
    )


__all__ = [
    "AUTHORITY_NOTE",
    "CONTROLLER_EVIDENCE_SCHEMA",
    "PROVISIONAL_MARKER_SESSION_SCHEMA",
    "TAPE_OBSERVATION_SCHEMA",
    "TAPE_REPEATABILITY_SCHEMA",
    "ControllerEvidenceSnapshot",
    "ProvisionalMarkerSession",
    "ProvisionalMarkerStep",
    "TapeLabelObservation",
    "TapeLabelRepeatability",
    "TapeRepeatabilitySummary",
    "summarize_tape_repeatability",
]
