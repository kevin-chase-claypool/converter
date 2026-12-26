"""Shared immutable records and policy for camera/ring commissioning."""

from __future__ import annotations

from collections.abc import Mapping
from dataclasses import asdict, dataclass, field
from datetime import datetime, timezone
import json
from pathlib import Path
import re
from typing import Any

from .color_stability import StabilityThresholds
from .fiducials import FiducialFitPolicy
from .models import (
    canonical_json,
    finite,
    require_sha256,
    require_text,
    sha256_bytes,
    sha256_canonical,
)


BUNDLE_SCHEMA = "xytheta-camera-ring-installation-v1"
GUIDE_VERSION = "1"
TAPE_CHECK_SCHEMA = "xytheta-ring-tape-checkpoints-v1"
BUNDLE_NAME = re.compile(r"^[A-Za-z0-9][A-Za-z0-9_.-]{0,79}$")

STATUS_PASS = "pass"
STATUS_FAIL = "fail"
STATUS_PENDING = "pending"
STEP_STATUSES = (STATUS_PASS, STATUS_FAIL, STATUS_PENDING)

STATE_INCOMPLETE = "incomplete"
STATE_PROVISIONAL = "provisional_no_ring"
STATE_RING_CALIBRATED = "ring_calibrated"
STATE_ACCEPTED = "accepted"
STATE_BLOCKED = "blocked"
BUNDLE_STATES = (
    STATE_INCOMPLETE,
    STATE_PROVISIONAL,
    STATE_RING_CALIBRATED,
    STATE_ACCEPTED,
    STATE_BLOCKED,
)

SUPPORTED_SENSORS = {
    "OV5647": 0x5647,
    "IMX477": 0x0477,
}

AUTHORITY = {
    "motion_commands_issued": False,
    "gcode_changed": False,
    "bed_mesh_changed": False,
    "mesh_update_authority": False,
    "profile_activation_authority": False,
}

POST_PRINT_UPDATE_PATH = (
    "Run each print against the compensation mesh pinned when its job was generated (c_old).",
    "Offer a new mesh only after normal completion, sender drain, controller Idle and confirmed end-print pen park.",
    "Default to Keep current mesh; Analyze explicitly authorizes one inspection and analysis attempt.",
    "Build c_candidate = c_old + delta from camera residuals and validate it on independent evidence.",
    "Only explicit Apply new mesh promotes a validated candidate for future unstarted jobs; failure or ambiguity keeps c_old.",
)


@dataclass(frozen=True)
class GuideStep:
    order: int
    step_id: str
    title: str
    goal: str
    evidence: str
    pass_rule: str
    pending_action: str
    failure_action: str

    def as_dict(self) -> dict[str, Any]:
        return {
            "order": self.order,
            "step_id": self.step_id,
            "title": self.title,
            "goal": self.goal,
            "evidence": self.evidence,
            "pass_rule": self.pass_rule,
            "pending_action": self.pending_action,
            "failure_action": self.failure_action,
        }


GUIDE_STEPS = (
    GuideStep(
        1,
        "camera_detection",
        "Camera detection",
        "Confirm the ESP32-P4 sees the intended sensor and returns a ready live image.",
        "Direct /camera/status JSON with sensor, chip ID, readiness and dimensions.",
        "Sensor is OV5647 (0x5647) or IMX477 (0x0477), chip ID agrees and the camera is ready.",
        "Query the ESP32-P4 camera status after checking power, Ethernet and the FPC cable.",
        "Stop and correct sensor identity, readiness or cable/power state before optical measurements.",
    ),
    GuideStep(
        2,
        "preview_and_framing",
        "Preview and bed framing",
        "Confirm the operator view shows the bed center and can reach the outer ring region.",
        "Checksummed full-resolution still record plus the four-item framing attestation.",
        "The still is fresh, matches camera dimensions, is not a preview stream and all framing answers are yes.",
        "Capture one full-resolution still and inspect center, outer ring band, orientation and lens clearance.",
        "Reposition the camera/mount or lens, remove obstructions and recapture the still.",
    ),
    GuideStep(
        3,
        "brightness_color_stability",
        "Brightness and color stability",
        "Make sure brightness and neutral color remain steady across consecutive stills.",
        "JSON report from tools/camera_color_stability.py.",
        "All four configured luma and neutral R/G/B range gates pass.",
        "Run the stability sampler against the still endpoint and save its JSON report.",
        "Stabilize lighting and exposure; do not treat unstable frames as metrology evidence.",
    ),
    GuideStep(
        4,
        "focus_lens_and_intrinsics",
        "Focus, lens and camera model",
        "Measure a usable lens model and lock focus before using pixel-to-bed geometry.",
        "CameraCalibrationResult JSON from at least the configured number of checkerboard views.",
        "Calibration succeeds with enough views, expected image size and RMS below the bring-up gate.",
        "Capture tilted checkerboard views at the working distance and run camera calibration.",
        "Improve focus/lighting/view coverage or recapture checkerboards; do not substitute guessed intrinsics.",
    ),
    GuideStep(
        5,
        "fiducial_ring",
        "Fiducial ring registration",
        "Prove B00-B19 are readable and fit the ring center and angular phase.",
        "All-tag ring image decode and/or multi-angle FiducialObservation records.",
        "No tag is missing/unexpected and the complete-set orbit fit passes residual and uncertainty gates.",
        "Install the printed ring, capture its tags across bed angles and supply the observations.",
        "Correct tag readability, ID mapping, ring seating or capture geometry; keep angular authority off.",
    ),
    GuideStep(
        6,
        "independent_tape_check",
        "Independent A-D tape check",
        "Re-observe the four tape checkpoints after the ring fit without using them to fit it.",
        "Tape checkpoint JSON with A, B, C and D observed and expected calibrated-plane positions.",
        "All four labels are present exactly once and residual RMS/maximum pass the bring-up gates.",
        "Re-observe A-D after the ring succeeds, map both positions into the same calibrated plane and record residuals.",
        "Inspect ring fit, camera motion, tape movement or plane mapping; never feed the check back into the ring fit.",
    ),
)

GUIDE_BY_ID = {step.step_id: step for step in GUIDE_STEPS}


@dataclass(frozen=True)
class CommissioningPolicy:
    """Configurable bring-up gates, not approved production tolerances."""

    maximum_camera_reprojection_rms_px: float = 1.0
    minimum_checkerboard_views: int = 8
    minimum_checkerboard_columns: int = 4
    minimum_checkerboard_rows: int = 3
    maximum_still_age_seconds: float = 86400.0
    maximum_still_future_skew_seconds: float = 300.0
    minimum_stability_samples: int = 2
    stability: StabilityThresholds = field(default_factory=StabilityThresholds)
    fiducial: FiducialFitPolicy = field(default_factory=FiducialFitPolicy)
    maximum_tape_rms_mm: float = 0.75
    maximum_tape_error_mm: float = 1.25
    required_tape_labels: tuple[str, ...] = ("A", "B", "C", "D")

    def __post_init__(self):
        for name in (
            "maximum_camera_reprojection_rms_px",
            "maximum_still_age_seconds",
            "maximum_still_future_skew_seconds",
            "maximum_tape_rms_mm",
            "maximum_tape_error_mm",
        ):
            value = finite(getattr(self, name), name)
            if value <= 0.0:
                raise ValueError("%s must be positive" % name)
            object.__setattr__(self, name, value)
        for name in (
            "minimum_checkerboard_views",
            "minimum_checkerboard_columns",
            "minimum_checkerboard_rows",
            "minimum_stability_samples",
        ):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 1:
                raise ValueError("%s must be a positive integer" % name)
            object.__setattr__(self, name, int(value))
        if not isinstance(self.stability, StabilityThresholds):
            raise TypeError("stability must be StabilityThresholds")
        if not isinstance(self.fiducial, FiducialFitPolicy):
            raise TypeError("fiducial must be FiducialFitPolicy")
        labels = tuple(str(label).strip().upper() for label in self.required_tape_labels)
        if len(labels) != 4 or len(set(labels)) != 4 or any(
            not label for label in labels
        ):
            raise ValueError("required_tape_labels must contain four unique labels")
        object.__setattr__(self, "required_tape_labels", labels)

    def as_dict(self) -> dict[str, Any]:
        return {
            "scope": "bring-up acceptance gates; not approved production tolerances",
            "camera_reprojection_rms_max_px": self.maximum_camera_reprojection_rms_px,
            "checkerboard_views_min": self.minimum_checkerboard_views,
            "checkerboard_columns_min": self.minimum_checkerboard_columns,
            "checkerboard_rows_min": self.minimum_checkerboard_rows,
            "still_age_max_seconds": self.maximum_still_age_seconds,
            "still_future_skew_max_seconds": self.maximum_still_future_skew_seconds,
            "stability_samples_min": self.minimum_stability_samples,
            "stability": self.stability.as_dict(),
            "fiducial": asdict(self.fiducial),
            "tape_rms_max_mm": self.maximum_tape_rms_mm,
            "tape_error_max_mm": self.maximum_tape_error_mm,
            "required_tape_labels": list(self.required_tape_labels),
        }


@dataclass(frozen=True)
class EvidenceReference:
    kind: str
    source: str
    sha256: str
    byte_count: int | None = None
    canonical: bool = False

    def __post_init__(self):
        object.__setattr__(self, "kind", require_text(self.kind, "evidence kind"))
        object.__setattr__(
            self, "source", require_text(self.source, "evidence source")
        )
        object.__setattr__(
            self, "sha256", require_sha256(self.sha256, "evidence SHA-256")
        )
        if self.byte_count is not None:
            value = self.byte_count
            if isinstance(value, bool) or int(value) != value or int(value) < 0:
                raise ValueError("evidence byte_count must be a non-negative integer")
            object.__setattr__(self, "byte_count", int(value))
        object.__setattr__(self, "canonical", bool(self.canonical))

    def as_dict(self) -> dict[str, Any]:
        result: dict[str, Any] = {
            "kind": self.kind,
            "source": self.source,
            "sha256": self.sha256,
            "canonical": self.canonical,
        }
        if self.byte_count is not None:
            result["byte_count"] = self.byte_count
        return result

    @classmethod
    def from_dict(cls, data: Mapping[str, Any]) -> "EvidenceReference":
        if not isinstance(data, Mapping):
            raise ValueError("evidence reference must be an object")
        try:
            return cls(
                kind=data["kind"],
                source=data["source"],
                sha256=data["sha256"],
                byte_count=data.get("byte_count"),
                canonical=data.get("canonical", False),
            )
        except KeyError as error:
            raise ValueError(
                "evidence reference is missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class CommissioningStepResult:
    step_id: str
    order: int
    title: str
    status: str
    summary: str
    action: str
    evidence_json: str

    def __post_init__(self):
        object.__setattr__(self, "step_id", require_text(self.step_id, "step ID"))
        if self.step_id not in GUIDE_BY_ID:
            raise ValueError("unknown commissioning step ID %s" % self.step_id)
        guide = GUIDE_BY_ID[self.step_id]
        if isinstance(self.order, bool) or int(self.order) != guide.order:
            raise ValueError("step order does not match the guide")
        object.__setattr__(self, "order", guide.order)
        object.__setattr__(self, "title", guide.title)
        if self.status not in STEP_STATUSES:
            raise ValueError("unsupported commissioning step status %s" % self.status)
        object.__setattr__(self, "summary", require_text(self.summary, "step summary"))
        object.__setattr__(self, "action", require_text(self.action, "step action"))
        text = require_text(self.evidence_json, "step evidence JSON")
        parsed = json.loads(text)
        if not isinstance(parsed, Mapping):
            raise ValueError("step evidence must be a JSON object")
        object.__setattr__(self, "evidence_json", canonical_json(parsed))

    @classmethod
    def create(
        cls,
        step_id: str,
        status: str,
        summary: str,
        action: str,
        evidence: Mapping[str, Any],
    ) -> "CommissioningStepResult":
        guide = GUIDE_BY_ID[step_id]
        return cls(
            step_id=step_id,
            order=guide.order,
            title=guide.title,
            status=status,
            summary=summary,
            action=action,
            evidence_json=canonical_json(dict(evidence)),
        )

    @property
    def evidence(self) -> dict[str, Any]:
        return json.loads(self.evidence_json)

    def as_dict(self) -> dict[str, Any]:
        return {
            "order": self.order,
            "step_id": self.step_id,
            "title": self.title,
            "status": self.status,
            "summary": self.summary,
            "action": self.action,
            "evidence": self.evidence,
        }


@dataclass(frozen=True)
class RingImageDecode:
    """Normalized result of decoding one still containing the ring."""

    status: str
    detector: str
    image_width: int = 0
    image_height: int = 0
    detected_tag_ids: tuple[str, ...] = ()
    missing_tag_ids: tuple[str, ...] = ()
    duplicate_tag_ids: tuple[str, ...] = ()
    unexpected_tag_ids: tuple[str, ...] = ()
    minimum_quality: float | None = None
    reason: str = ""

    def __post_init__(self):
        if self.status not in ("decoded", "unavailable", "error"):
            raise ValueError("unsupported ring decode status")
        object.__setattr__(self, "detector", require_text(self.detector, "detector"))
        for name in ("image_width", "image_height"):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 0:
                raise ValueError("%s must be a non-negative integer" % name)
            object.__setattr__(self, name, int(value))
        for name in (
            "detected_tag_ids",
            "missing_tag_ids",
            "duplicate_tag_ids",
            "unexpected_tag_ids",
        ):
            object.__setattr__(
                self,
                name,
                tuple(sorted(str(value) for value in getattr(self, name))),
            )
        if self.minimum_quality is not None:
            quality = finite(self.minimum_quality, "minimum quality")
            if not 0.0 <= quality <= 1.0:
                raise ValueError("minimum quality must lie in [0, 1]")
            object.__setattr__(self, "minimum_quality", quality)
        object.__setattr__(self, "reason", str(self.reason or ""))

    def as_dict(self) -> dict[str, Any]:
        return {
            "status": self.status,
            "detector": self.detector,
            "image_width": self.image_width,
            "image_height": self.image_height,
            "detected_tag_ids": list(self.detected_tag_ids),
            "missing_tag_ids": list(self.missing_tag_ids),
            "duplicate_tag_ids": list(self.duplicate_tag_ids),
            "unexpected_tag_ids": list(self.unexpected_tag_ids),
            "minimum_quality": self.minimum_quality,
            "reason": self.reason,
        }


@dataclass(frozen=True)
class InstallationBundle:
    """Immutable-canonical installation record with a verified content hash."""

    _body_json: str = field(repr=False)
    sha256: str

    @classmethod
    def from_body(cls, body: Mapping[str, Any]) -> "InstallationBundle":
        if not isinstance(body, Mapping):
            raise ValueError("installation bundle body must be an object")
        canonical = canonical_json(dict(body))
        return cls(
            _body_json=canonical,
            sha256=sha256_bytes(canonical.encode("utf-8")),
        )

    @classmethod
    def from_dict(cls, data: Mapping[str, Any]) -> "InstallationBundle":
        if not isinstance(data, Mapping):
            raise ValueError("installation bundle must be a JSON object")
        supplied = require_sha256(data.get("sha256"), "installation bundle SHA-256")
        body = dict(data)
        body.pop("sha256")
        canonical = canonical_json(body)
        computed = sha256_bytes(canonical.encode("utf-8"))
        if supplied != computed:
            raise ValueError("installation bundle SHA-256 does not match its content")
        if body.get("schema") != BUNDLE_SCHEMA:
            raise ValueError("installation bundle has an unsupported schema")
        if body.get("status") not in BUNDLE_STATES:
            raise ValueError("installation bundle has an unsupported status")
        return cls(_body_json=canonical, sha256=computed)

    @property
    def body(self) -> dict[str, Any]:
        return json.loads(self._body_json)

    @property
    def schema(self) -> str:
        return self.body["schema"]

    @property
    def name(self) -> str:
        return self.body["name"]

    @property
    def generated_at(self) -> str:
        return self.body["generated_at"]

    @property
    def status(self) -> str:
        return self.body["status"]

    @property
    def summary(self) -> str:
        return self.body["summary"]

    @property
    def next_action(self) -> str:
        return self.body["next_action"]

    @property
    def steps(self) -> list[dict[str, Any]]:
        return self.body["steps"]

    @property
    def authority(self) -> dict[str, bool]:
        return self.body["authority"]

    def as_dict(self) -> dict[str, Any]:
        result = self.body
        result["sha256"] = self.sha256
        return result

    def to_json(self) -> str:
        return json.dumps(self.as_dict(), indent=2, sort_keys=True) + "\n"


def utc_now() -> str:
    return datetime.now(timezone.utc).isoformat().replace("+00:00", "Z")


def parse_utc(value: Any, name: str) -> datetime:
    text = require_text(value, name)
    try:
        parsed = datetime.fromisoformat(text.replace("Z", "+00:00"))
    except ValueError as error:
        raise ValueError("%s must be an ISO-8601 timestamp" % name) from error
    if parsed.tzinfo is None:
        raise ValueError("%s must include a UTC offset" % name)
    return parsed.astimezone(timezone.utc)


def nonnegative_number(value: Any, name: str) -> float:
    parsed = finite(value, name)
    if parsed < 0.0:
        raise ValueError("%s must not be negative" % name)
    return parsed


def positive_integer(value: Any, name: str) -> int:
    parsed = finite(value, name)
    if int(parsed) != parsed or parsed < 1.0:
        raise ValueError("%s must be a positive integer" % name)
    return int(parsed)


def chip_id(value: Any) -> int | None:
    if value is None or isinstance(value, bool):
        return None
    if isinstance(value, str):
        text = value.strip()
        if not text:
            return None
        try:
            return int(text, 0)
        except ValueError:
            return None
    try:
        parsed = finite(value, "sensor chip ID")
    except ValueError:
        return None
    if int(parsed) != parsed or parsed < 0.0:
        return None
    return int(parsed)


def canonical_reference(kind: str, value: Any) -> EvidenceReference:
    if hasattr(value, "as_dict"):
        value = value.as_dict()
    return EvidenceReference(
        kind=kind,
        source="inline",
        sha256=sha256_canonical(value),
        canonical=True,
    )


def file_evidence_reference(kind: str, path: str | Path) -> EvidenceReference:
    """Hash one evidence file without interpreting or executing it."""

    source = Path(path)
    data = source.read_bytes()
    return EvidenceReference(
        kind=kind,
        source=source.name,
        sha256=sha256_bytes(data),
        byte_count=len(data),
        canonical=False,
    )


def window_detail(value: Any) -> str:
    text = str(value or "").strip().replace("\r", " ").replace("\n", " ")
    return text[:120]


def append_evidence(
    references: list[EvidenceReference],
    kind: str,
    value: Any,
) -> None:
    if value is not None:
        references.append(canonical_reference(kind, value))


__all__ = [
    "AUTHORITY",
    "BUNDLE_NAME",
    "BUNDLE_SCHEMA",
    "BUNDLE_STATES",
    "GUIDE_BY_ID",
    "GUIDE_STEPS",
    "GUIDE_VERSION",
    "POST_PRINT_UPDATE_PATH",
    "STATE_ACCEPTED",
    "STATE_BLOCKED",
    "STATE_INCOMPLETE",
    "STATE_PROVISIONAL",
    "STATE_RING_CALIBRATED",
    "STATUS_FAIL",
    "STATUS_PASS",
    "STATUS_PENDING",
    "SUPPORTED_SENSORS",
    "TAPE_CHECK_SCHEMA",
    "CommissioningPolicy",
    "CommissioningStepResult",
    "EvidenceReference",
    "GuideStep",
    "InstallationBundle",
    "RingImageDecode",
    "append_evidence",
    "canonical_reference",
    "chip_id",
    "file_evidence_reference",
    "nonnegative_number",
    "parse_utc",
    "positive_integer",
    "utc_now",
    "window_detail",
]
