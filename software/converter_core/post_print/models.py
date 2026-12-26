"""Immutable records crossing the offline post-print analysis interface."""

from __future__ import annotations

from dataclasses import dataclass
import hashlib
import json
import math
import re
from typing import Any

from ..geometry_tensors import Covariance2D


JOB_SCHEMA = "xytheta-post-print-job-v1"
INSPECTION_SCHEMA = "xytheta-post-print-inspection-v1"
SHA256_RE = re.compile(r"^[0-9a-f]{64}$")
FINGERPRINT_RE = re.compile(r"^[0-9a-f]{12}$")


def canonical_json(value: Any) -> str:
    """Return the repository-stable compact JSON used for content hashes."""
    return json.dumps(
        value,
        sort_keys=True,
        separators=(",", ":"),
        ensure_ascii=False,
        allow_nan=False,
    )


def sha256_bytes(value: bytes) -> str:
    return hashlib.sha256(value).hexdigest()


def sha256_canonical(value: Any) -> str:
    return sha256_bytes(canonical_json(value).encode("utf-8"))


def require_text(value: Any, name: str) -> str:
    if not isinstance(value, str) or not value.strip():
        raise ValueError("%s must be a non-empty string" % name)
    return value.strip()


def require_sha256(value: Any, name: str) -> str:
    text = require_text(value, name)
    if not SHA256_RE.fullmatch(text):
        raise ValueError("%s must be a lowercase SHA-256 hex digest" % name)
    return text


def require_fingerprint(value: Any, name: str) -> str:
    text = require_text(value, name)
    if not FINGERPRINT_RE.fullmatch(text):
        raise ValueError("%s must be a lowercase 12-hex fingerprint" % name)
    return text


def finite(value: Any, name: str) -> float:
    try:
        parsed = float(value)
    except (TypeError, ValueError) as error:
        raise ValueError("%s must be numeric" % name) from error
    if not math.isfinite(parsed):
        raise ValueError("%s must be finite" % name)
    return 0.0 if parsed == 0.0 else parsed


def nonnegative(value: Any, name: str) -> float:
    parsed = finite(value, name)
    if parsed < 0.0:
        raise ValueError("%s must not be negative" % name)
    return parsed


def point_pair(value: Any, name: str) -> tuple[float, float]:
    if not isinstance(value, (list, tuple)) or len(value) != 2:
        raise ValueError("%s must contain exactly two coordinates" % name)
    return finite(value[0], name + " X"), finite(value[1], name + " Y")


@dataclass(frozen=True)
class RigidTransform2D:
    """Planar rigid transform from paper coordinates into bed coordinates."""

    rotation_deg: float = 0.0
    translation_x_mm: float = 0.0
    translation_y_mm: float = 0.0

    def __post_init__(self):
        rotation = finite(self.rotation_deg, "rotation")
        rotation = ((rotation + 180.0) % 360.0) - 180.0
        object.__setattr__(self, "rotation_deg", 0.0 if rotation == 0.0 else rotation)
        object.__setattr__(
            self, "translation_x_mm", finite(self.translation_x_mm, "translation X")
        )
        object.__setattr__(
            self, "translation_y_mm", finite(self.translation_y_mm, "translation Y")
        )

    def apply(self, point: tuple[float, float]) -> tuple[float, float]:
        x_mm, y_mm = point_pair(point, "paper point")
        radians = math.radians(self.rotation_deg)
        cosine = math.cos(radians)
        sine = math.sin(radians)
        return (
            cosine * x_mm - sine * y_mm + self.translation_x_mm,
            sine * x_mm + cosine * y_mm + self.translation_y_mm,
        )

    def rotate_vector(self, vector: tuple[float, float]) -> tuple[float, float]:
        x_mm, y_mm = point_pair(vector, "paper vector")
        radians = math.radians(self.rotation_deg)
        cosine = math.cos(radians)
        sine = math.sin(radians)
        return cosine * x_mm - sine * y_mm, sine * x_mm + cosine * y_mm

    def as_dict(self) -> dict[str, Any]:
        return {
            "rotation_deg": self.rotation_deg,
            "translation_x_mm": self.translation_x_mm,
            "translation_y_mm": self.translation_y_mm,
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "RigidTransform2D":
        try:
            return cls(
                rotation_deg=data["rotation_deg"],
                translation_x_mm=data["translation_x_mm"],
                translation_y_mm=data["translation_y_mm"],
            )
        except (KeyError, TypeError) as error:
            raise ValueError("rigid transform is incomplete") from error


@dataclass(frozen=True)
class ExecutedSample:
    paper_x_mm: float
    paper_y_mm: float
    bed_x_mm: float
    bed_y_mm: float
    bed_angle_deg: float
    controller_a_deg: float | None = None

    def __post_init__(self):
        for name in (
            "paper_x_mm",
            "paper_y_mm",
            "bed_x_mm",
            "bed_y_mm",
            "bed_angle_deg",
        ):
            object.__setattr__(self, name, finite(getattr(self, name), name))
        if self.controller_a_deg is not None:
            object.__setattr__(
                self,
                "controller_a_deg",
                finite(self.controller_a_deg, "controller A"),
            )

    @property
    def paper_mm(self) -> tuple[float, float]:
        return self.paper_x_mm, self.paper_y_mm

    @property
    def bed_mm(self) -> tuple[float, float]:
        return self.bed_x_mm, self.bed_y_mm

    def as_dict(self) -> dict[str, Any]:
        result: dict[str, Any] = {
            "paper_mm": [self.paper_x_mm, self.paper_y_mm],
            "bed_mm": [self.bed_x_mm, self.bed_y_mm],
            "bed_angle_deg": self.bed_angle_deg,
        }
        if self.controller_a_deg is not None:
            result["controller_a_deg"] = self.controller_a_deg
        return result

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ExecutedSample":
        try:
            paper = point_pair(data["paper_mm"], "executed paper point")
            bed = point_pair(data["bed_mm"], "executed bed point")
            return cls(
                paper_x_mm=paper[0],
                paper_y_mm=paper[1],
                bed_x_mm=bed[0],
                bed_y_mm=bed[1],
                bed_angle_deg=data["bed_angle_deg"],
                controller_a_deg=data.get("controller_a_deg"),
            )
        except KeyError as error:
            raise ValueError(
                "executed sample is missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class ExecutedStroke:
    stroke_id: str
    pattern_id: str
    repeat_group: str
    samples: tuple[ExecutedSample, ...]

    def __post_init__(self):
        object.__setattr__(self, "stroke_id", require_text(self.stroke_id, "stroke ID"))
        object.__setattr__(
            self, "pattern_id", require_text(self.pattern_id, "pattern ID")
        )
        object.__setattr__(
            self, "repeat_group", require_text(self.repeat_group, "repeat group")
        )
        samples = tuple(self.samples)
        if len(samples) < 2:
            raise ValueError("executed stroke needs at least two samples")
        if not all(isinstance(sample, ExecutedSample) for sample in samples):
            raise ValueError("executed stroke samples must be ExecutedSample records")
        object.__setattr__(self, "samples", samples)

    def as_dict(self) -> dict[str, Any]:
        return {
            "stroke_id": self.stroke_id,
            "pattern_id": self.pattern_id,
            "repeat_group": self.repeat_group,
            "samples": [sample.as_dict() for sample in self.samples],
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ExecutedStroke":
        try:
            return cls(
                stroke_id=data["stroke_id"],
                pattern_id=data["pattern_id"],
                repeat_group=data["repeat_group"],
                samples=tuple(
                    ExecutedSample.from_dict(sample) for sample in data["samples"]
                ),
            )
        except KeyError as error:
            raise ValueError(
                "executed stroke is missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class JobManifest:
    job_id: str
    svg_sha256: str
    gcode_sha256: str
    converter_version: str
    settings_version: str
    pinned_profile_schema: str
    pinned_profile_fingerprint: str
    pinned_profile_sha256: str
    planned_paper_to_bed: RigidTransform2D
    strokes: tuple[ExecutedStroke, ...]

    def __post_init__(self):
        object.__setattr__(self, "job_id", require_text(self.job_id, "job ID"))
        object.__setattr__(self, "svg_sha256", require_sha256(self.svg_sha256, "SVG"))
        object.__setattr__(
            self, "gcode_sha256", require_sha256(self.gcode_sha256, "G-code")
        )
        object.__setattr__(
            self, "converter_version", require_text(self.converter_version, "converter version")
        )
        object.__setattr__(
            self, "settings_version", require_text(self.settings_version, "settings version")
        )
        object.__setattr__(
            self,
            "pinned_profile_schema",
            require_text(self.pinned_profile_schema, "pinned profile schema"),
        )
        object.__setattr__(
            self,
            "pinned_profile_fingerprint",
            require_fingerprint(
                self.pinned_profile_fingerprint, "pinned profile fingerprint"
            ),
        )
        object.__setattr__(
            self,
            "pinned_profile_sha256",
            require_sha256(self.pinned_profile_sha256, "pinned profile"),
        )
        if not isinstance(self.planned_paper_to_bed, RigidTransform2D):
            raise ValueError("planned paper transform must be a RigidTransform2D")
        strokes = tuple(self.strokes)
        if not strokes or not all(isinstance(stroke, ExecutedStroke) for stroke in strokes):
            raise ValueError("job manifest needs executed strokes")
        ids = [stroke.stroke_id for stroke in strokes]
        if len(ids) != len(set(ids)):
            raise ValueError("executed stroke IDs must be unique")
        object.__setattr__(self, "strokes", strokes)

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": JOB_SCHEMA,
            "job_id": self.job_id,
            "svg_sha256": self.svg_sha256,
            "gcode_sha256": self.gcode_sha256,
            "converter_version": self.converter_version,
            "settings_version": self.settings_version,
            "pinned_profile_schema": self.pinned_profile_schema,
            "pinned_profile_fingerprint": self.pinned_profile_fingerprint,
            "pinned_profile_sha256": self.pinned_profile_sha256,
            "planned_paper_to_bed": self.planned_paper_to_bed.as_dict(),
            "strokes": [stroke.as_dict() for stroke in self.strokes],
        }

    @property
    def manifest_sha256(self) -> str:
        return sha256_canonical(self.as_dict())

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "JobManifest":
        if not isinstance(data, dict) or data.get("schema") != JOB_SCHEMA:
            raise ValueError("job manifest has an unsupported schema")
        try:
            return cls(
                job_id=data["job_id"],
                svg_sha256=data["svg_sha256"],
                gcode_sha256=data["gcode_sha256"],
                converter_version=data["converter_version"],
                settings_version=data["settings_version"],
                pinned_profile_schema=data["pinned_profile_schema"],
                pinned_profile_fingerprint=data["pinned_profile_fingerprint"],
                pinned_profile_sha256=data["pinned_profile_sha256"],
                planned_paper_to_bed=RigidTransform2D.from_dict(
                    data["planned_paper_to_bed"]
                ),
                strokes=tuple(
                    ExecutedStroke.from_dict(stroke) for stroke in data["strokes"]
                ),
            )
        except KeyError as error:
            raise ValueError(
                "job manifest is missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class BedRegistration:
    center_x_mm: float
    center_y_mm: float
    theta_zero_deg: float
    rms_error_mm: float
    max_error_mm: float
    observation_count: int
    optical_center_established_before_zero: bool

    def __post_init__(self):
        for name in ("center_x_mm", "center_y_mm", "theta_zero_deg"):
            object.__setattr__(self, name, finite(getattr(self, name), name))
        rms = nonnegative(self.rms_error_mm, "bed registration RMS")
        maximum = nonnegative(self.max_error_mm, "bed registration maximum")
        if rms > maximum + 1e-12:
            raise ValueError("bed registration RMS cannot exceed its maximum")
        object.__setattr__(self, "rms_error_mm", rms)
        object.__setattr__(self, "max_error_mm", maximum)
        if isinstance(self.observation_count, bool) or int(self.observation_count) != self.observation_count:
            raise ValueError("bed registration observation count must be an integer")
        count = int(self.observation_count)
        if count < 1:
            raise ValueError("bed registration needs at least one observation")
        object.__setattr__(self, "observation_count", count)
        if not isinstance(self.optical_center_established_before_zero, bool):
            raise ValueError("optical center-first status must be boolean")

    def as_dict(self) -> dict[str, Any]:
        return {
            "center_x_mm": self.center_x_mm,
            "center_y_mm": self.center_y_mm,
            "theta_zero_deg": self.theta_zero_deg,
            "rms_error_mm": self.rms_error_mm,
            "max_error_mm": self.max_error_mm,
            "observation_count": self.observation_count,
            "optical_center_established_before_zero": (
                self.optical_center_established_before_zero
            ),
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "BedRegistration":
        try:
            return cls(
                center_x_mm=data["center_x_mm"],
                center_y_mm=data["center_y_mm"],
                theta_zero_deg=data["theta_zero_deg"],
                rms_error_mm=data["rms_error_mm"],
                max_error_mm=data["max_error_mm"],
                observation_count=data["observation_count"],
                optical_center_established_before_zero=data[
                    "optical_center_established_before_zero"
                ],
            )
        except KeyError as error:
            raise ValueError(
                "bed registration is missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class PaperRegistration:
    paper_to_bed: RigidTransform2D
    rms_error_mm: float
    max_error_mm: float
    fiducial_count: int
    fiducial_ids: tuple[str, ...] = ()

    def __post_init__(self):
        if not isinstance(self.paper_to_bed, RigidTransform2D):
            raise ValueError("paper registration transform must be RigidTransform2D")
        rms = nonnegative(self.rms_error_mm, "paper registration RMS")
        maximum = nonnegative(self.max_error_mm, "paper registration maximum")
        if rms > maximum + 1e-12:
            raise ValueError("paper registration RMS cannot exceed its maximum")
        object.__setattr__(self, "rms_error_mm", rms)
        object.__setattr__(self, "max_error_mm", maximum)
        if isinstance(self.fiducial_count, bool) or int(self.fiducial_count) != self.fiducial_count:
            raise ValueError("paper fiducial count must be an integer")
        count = int(self.fiducial_count)
        if count < 1:
            raise ValueError("paper registration needs at least one fiducial")
        object.__setattr__(self, "fiducial_count", count)
        ids = tuple(require_text(value, "paper fiducial ID") for value in self.fiducial_ids)
        if ids and len(ids) != count:
            raise ValueError("paper fiducial count and IDs disagree")
        if len(ids) != len(set(ids)):
            raise ValueError("paper fiducial IDs must be unique")
        object.__setattr__(self, "fiducial_ids", ids)

    def as_dict(self) -> dict[str, Any]:
        return {
            "paper_to_bed": self.paper_to_bed.as_dict(),
            "rms_error_mm": self.rms_error_mm,
            "max_error_mm": self.max_error_mm,
            "fiducial_count": self.fiducial_count,
            "fiducial_ids": list(self.fiducial_ids),
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "PaperRegistration":
        try:
            return cls(
                paper_to_bed=RigidTransform2D.from_dict(data["paper_to_bed"]),
                rms_error_mm=data["rms_error_mm"],
                max_error_mm=data["max_error_mm"],
                fiducial_count=data["fiducial_count"],
                fiducial_ids=tuple(data.get("fiducial_ids", ())),
            )
        except KeyError as error:
            raise ValueError(
                "paper registration is missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class ObservedStroke:
    observation_id: str
    points_mm: tuple[tuple[float, float], ...]
    uncertainty_mm: float
    tile_ids: tuple[str, ...] = ()
    covariance_mm2: Covariance2D | None = None

    def __post_init__(self):
        object.__setattr__(
            self, "observation_id", require_text(self.observation_id, "observation ID")
        )
        points = tuple(point_pair(point, "observed point") for point in self.points_mm)
        if len(points) < 2:
            raise ValueError("observed stroke needs at least two points")
        object.__setattr__(self, "points_mm", points)
        object.__setattr__(
            self, "uncertainty_mm", nonnegative(self.uncertainty_mm, "uncertainty")
        )
        tiles = tuple(require_text(tile, "tile ID") for tile in self.tile_ids)
        if len(tiles) != len(set(tiles)):
            raise ValueError("observed stroke tile IDs must be unique")
        object.__setattr__(self, "tile_ids", tiles)
        if self.covariance_mm2 is not None and not isinstance(
            self.covariance_mm2, Covariance2D
        ):
            raise ValueError("observed stroke covariance must be Covariance2D or None")

    def as_dict(self) -> dict[str, Any]:
        result: dict[str, Any] = {
            "observation_id": self.observation_id,
            "points_mm": [[x_mm, y_mm] for x_mm, y_mm in self.points_mm],
            "uncertainty_mm": self.uncertainty_mm,
            "tile_ids": list(self.tile_ids),
        }
        if self.covariance_mm2 is not None:
            result["covariance_mm2"] = self.covariance_mm2.as_dict()
        return result

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ObservedStroke":
        try:
            raw_covariance = data.get("covariance_mm2")
            return cls(
                observation_id=data["observation_id"],
                points_mm=tuple(tuple(point) for point in data["points_mm"]),
                uncertainty_mm=data["uncertainty_mm"],
                tile_ids=tuple(data.get("tile_ids", ())),
                covariance_mm2=(
                    None
                    if raw_covariance is None
                    else Covariance2D.from_value(raw_covariance)
                ),
            )
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError("observed stroke is incomplete") from error


@dataclass(frozen=True)
class InspectionPackage:
    inspection_id: str
    job_id: str
    job_manifest_sha256: str
    pinned_profile_schema: str
    pinned_profile_fingerprint: str
    pinned_profile_sha256: str
    captured_at: str
    capture_started_after_confirmed_park: bool
    bed_registration: BedRegistration
    paper_registration: PaperRegistration | None
    observed_strokes: tuple[ObservedStroke, ...]

    def __post_init__(self):
        object.__setattr__(
            self, "inspection_id", require_text(self.inspection_id, "inspection ID")
        )
        object.__setattr__(self, "job_id", require_text(self.job_id, "job ID"))
        object.__setattr__(
            self,
            "job_manifest_sha256",
            require_sha256(self.job_manifest_sha256, "job manifest"),
        )
        object.__setattr__(
            self,
            "pinned_profile_schema",
            require_text(self.pinned_profile_schema, "pinned profile schema"),
        )
        object.__setattr__(
            self,
            "pinned_profile_fingerprint",
            require_fingerprint(
                self.pinned_profile_fingerprint, "pinned profile fingerprint"
            ),
        )
        object.__setattr__(
            self,
            "pinned_profile_sha256",
            require_sha256(self.pinned_profile_sha256, "pinned profile"),
        )
        object.__setattr__(self, "captured_at", require_text(self.captured_at, "capture time"))
        if not isinstance(self.capture_started_after_confirmed_park, bool):
            raise ValueError("confirmed-park capture status must be boolean")
        if not isinstance(self.bed_registration, BedRegistration):
            raise ValueError("inspection needs a BedRegistration record")
        if self.paper_registration is not None and not isinstance(
            self.paper_registration, PaperRegistration
        ):
            raise ValueError("paper registration must be PaperRegistration or None")
        observed = tuple(self.observed_strokes)
        if not all(isinstance(stroke, ObservedStroke) for stroke in observed):
            raise ValueError("inspection observed strokes must be ObservedStroke records")
        ids = [stroke.observation_id for stroke in observed]
        if len(ids) != len(set(ids)):
            raise ValueError("observation IDs must be unique")
        object.__setattr__(self, "observed_strokes", observed)

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": INSPECTION_SCHEMA,
            "inspection_id": self.inspection_id,
            "job_id": self.job_id,
            "job_manifest_sha256": self.job_manifest_sha256,
            "pinned_profile_schema": self.pinned_profile_schema,
            "pinned_profile_fingerprint": self.pinned_profile_fingerprint,
            "pinned_profile_sha256": self.pinned_profile_sha256,
            "captured_at": self.captured_at,
            "capture_started_after_confirmed_park": (
                self.capture_started_after_confirmed_park
            ),
            "bed_registration": self.bed_registration.as_dict(),
            "paper_registration": (
                None
                if self.paper_registration is None
                else self.paper_registration.as_dict()
            ),
            "observed_strokes": [stroke.as_dict() for stroke in self.observed_strokes],
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "InspectionPackage":
        if not isinstance(data, dict) or data.get("schema") != INSPECTION_SCHEMA:
            raise ValueError("inspection package has an unsupported schema")
        try:
            paper_data = data.get("paper_registration")
            return cls(
                inspection_id=data["inspection_id"],
                job_id=data["job_id"],
                job_manifest_sha256=data["job_manifest_sha256"],
                pinned_profile_schema=data["pinned_profile_schema"],
                pinned_profile_fingerprint=data["pinned_profile_fingerprint"],
                pinned_profile_sha256=data["pinned_profile_sha256"],
                captured_at=data["captured_at"],
                capture_started_after_confirmed_park=data[
                    "capture_started_after_confirmed_park"
                ],
                bed_registration=BedRegistration.from_dict(data["bed_registration"]),
                paper_registration=(
                    None
                    if paper_data is None
                    else PaperRegistration.from_dict(paper_data)
                ),
                observed_strokes=tuple(
                    ObservedStroke.from_dict(stroke)
                    for stroke in data["observed_strokes"]
                ),
            )
        except KeyError as error:
            raise ValueError(
                "inspection package is missing %s" % error.args[0]
            ) from error
