"""Emit post-print job manifests without changing converter G-code.

The manifest is a sidecar derived from the typed ``ProgramPlan`` that produced
the program. It preserves plan order and source-contour geometry rather than
attempting to infer stroke identity later from unrelated G-code blocks.
"""

from __future__ import annotations

import dataclasses
import hashlib
import json
import math
from pathlib import Path
from typing import Any

from . import gcode as gcode_module
from .bed_compensation import BedCompensationProfile
from .post_print import (
    ExecutedSample,
    ExecutedStroke,
    JobManifest,
    RigidTransform2D,
    profile_record,
)
from .post_print.models import canonical_json, sha256_bytes, sha256_canonical
from .program_plan import ProgramPlan
from .settings import Settings


CONVERTER_VERSION = "converter_core"


@dataclasses.dataclass(frozen=True)
class ConversionSidecar:
    """One emitted G-code string and its independently hash-pinned manifest."""

    program: str
    manifest: JobManifest

    @property
    def gcode_sha256(self) -> str:
        return sha256_bytes(self.program.encode("utf-8"))


def settings_version(settings: Settings) -> str:
    """Return a deterministic settings digest for pinning."""
    if not dataclasses.is_dataclass(settings):
        raise TypeError("settings must be a dataclass Settings instance")
    payload = {
        field.name: _canonical_value(getattr(settings, field.name))
        for field in dataclasses.fields(settings)
        if not field.name.startswith("_")
    }
    return "sha256:" + sha256_canonical(payload)


def build_conversion_sidecar(
    contours,
    settings: Settings,
    *,
    job_id: str,
    svg_sha256: str,
    planned_paper_to_bed: RigidTransform2D | None = None,
    approved_profile: BedCompensationProfile | None = None,
    converter_version: str = CONVERTER_VERSION,
) -> ConversionSidecar:
    """Plan once, emit unchanged G-code and return its manifest."""
    gcode_module.validate_settings(settings)
    plan = gcode_module.plan_program(contours, settings)
    program = gcode_module.contours_to_gcode(contours, settings, plan)
    manifest = job_manifest_from_plan(
        plan,
        settings,
        program,
        job_id=job_id,
        svg_sha256=svg_sha256,
        planned_paper_to_bed=planned_paper_to_bed,
        approved_profile=approved_profile,
        converter_version=converter_version,
    )
    return ConversionSidecar(program=program, manifest=manifest)


def job_manifest_from_plan(
    program_plan: ProgramPlan,
    settings: Settings,
    program: str,
    *,
    job_id: str,
    svg_sha256: str,
    planned_paper_to_bed: RigidTransform2D | None = None,
    approved_profile: BedCompensationProfile | None = None,
    converter_version: str = CONVERTER_VERSION,
) -> JobManifest:
    """Build the versioned executed-stroke record from one real plan."""
    plan = ProgramPlan.coerce(program_plan)
    if not isinstance(program, str):
        raise TypeError("program must be emitted G-code text")
    if planned_paper_to_bed is None:
        planned_paper_to_bed = RigidTransform2D(
            rotation_deg=0.0,
            translation_x_mm=float(
                getattr(settings, "artwork_offset_x_mm", 0.0)
            ),
            translation_y_mm=float(
                getattr(settings, "artwork_offset_y_mm", 0.0)
            ),
        )
    if not isinstance(planned_paper_to_bed, RigidTransform2D):
        raise TypeError("planned_paper_to_bed must be a RigidTransform2D")
    profile = _pinned_profile(plan, approved_profile)
    pinned = profile_record(profile)
    strokes = []
    for position, planned_job in enumerate(plan.planned_jobs):
        points = tuple(planned_job.points)
        thetas = tuple(planned_job.thetas)
        if len(points) < 2:
            raise ValueError("planned stroke needs at least two points")
        if len(thetas) != len(points):
            raise ValueError(
                "planned stroke point and theta schedules disagree at position %d"
                % position
            )
        geometry_digest = sha256_canonical(
            [[float(x_mm), float(y_mm)] for x_mm, y_mm in points]
        )[:8]
        contour_index = planned_job.contour.get("index", position)
        samples = []
        for point, theta_deg in zip(points, thetas):
            bed_x, bed_y = float(point[0]), float(point[1])
            theta = float(theta_deg)
            paper_x, paper_y = _inverse_transform(
                planned_paper_to_bed, (bed_x, bed_y)
            )
            samples.append(
                ExecutedSample(
                    paper_x_mm=paper_x,
                    paper_y_mm=paper_y,
                    bed_x_mm=bed_x,
                    bed_y_mm=bed_y,
                    bed_angle_deg=theta,
                    controller_a_deg=theta * float(settings.theta_drive_ratio),
                )
            )
        strokes.append(
            ExecutedStroke(
                stroke_id="stroke-%04d-%s"
                % (int(contour_index), geometry_digest),
                pattern_id=job_id,
                repeat_group=job_id,
                samples=tuple(samples),
            )
        )
    return JobManifest(
        job_id=job_id,
        svg_sha256=svg_sha256,
        gcode_sha256=sha256_bytes(program.encode("utf-8")),
        converter_version=converter_version,
        settings_version=settings_version(settings),
        pinned_profile_schema=pinned["schema"],
        pinned_profile_fingerprint=pinned["fingerprint"],
        pinned_profile_sha256=pinned["sha256"],
        planned_paper_to_bed=planned_paper_to_bed,
        strokes=tuple(strokes),
    )


def manifest_path_for(gcode_path: str | Path) -> Path:
    path = Path(gcode_path)
    return path.with_suffix(".job.json")


def write_job_manifest(path: str | Path, manifest: JobManifest) -> Path:
    """Atomically write a canonical manifest sidecar."""
    if not isinstance(manifest, JobManifest):
        raise TypeError("manifest must be a JobManifest")
    path = Path(path)
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + ".tmp")
    text = json.dumps(manifest.as_dict(), indent=2, sort_keys=True) + "\n"
    temporary.write_text(text, encoding="utf-8", newline="\n")
    temporary.replace(path)
    return path


def emit_manifest_sidecar(
    gcode_path: str | Path,
    manifest: JobManifest,
) -> Path:
    return write_job_manifest(manifest_path_for(gcode_path), manifest)


def _pinned_profile(plan: ProgramPlan, approved_profile):
    if approved_profile is not None:
        if not isinstance(approved_profile, BedCompensationProfile):
            raise TypeError("approved_profile must be BedCompensationProfile")
        return approved_profile
    profile = plan.bed_compensation
    if isinstance(profile, BedCompensationProfile):
        return profile
    nested = getattr(profile, "profile", None)
    if isinstance(nested, BedCompensationProfile):
        return nested
    if profile is None:
        return _identity_profile(plan)
    raise ValueError(
        "planned compensation must expose the complete approved "
        "theta-bed-compensation-v2 profile"
    )


def _identity_profile(plan: ProgramPlan) -> BedCompensationProfile:
    coverage = max(float(plan.machine_reach_radius_mm), 1.0)
    samples = ((-1.0, 0.0), (0.0, 1.0), (1.0, 0.0))
    return BedCompensationProfile(
        angle_values_deg=(0.0,),
        samples_mm=(samples,),
        corrections_mm=(((0.0, 0.0),) * 3,),
        coverage_radius_mm=coverage,
        source="uncompensated identity profile for job manifest",
    )


def _inverse_transform(
    transform: RigidTransform2D, point: tuple[float, float]
) -> tuple[float, float]:
    x_mm = point[0] - transform.translation_x_mm
    y_mm = point[1] - transform.translation_y_mm
    radians = math.radians(-transform.rotation_deg)
    cosine = math.cos(radians)
    sine = math.sin(radians)
    return cosine * x_mm - sine * y_mm, sine * x_mm + cosine * y_mm


def _canonical_value(value: Any) -> Any:
    if value is None or isinstance(value, (bool, int, str)):
        return value
    if isinstance(value, float):
        if not math.isfinite(value):
            return repr(value)
        return value
    if dataclasses.is_dataclass(value):
        return {
            field.name: _canonical_value(getattr(value, field.name))
            for field in dataclasses.fields(value)
            if not field.name.startswith("_")
        }
    if isinstance(value, dict):
        return {
            str(key): _canonical_value(item)
            for key, item in sorted(value.items(), key=lambda pair: str(pair[0]))
        }
    if isinstance(value, (list, tuple)):
        return [_canonical_value(item) for item in value]
    if isinstance(value, set):
        return sorted((_canonical_value(item) for item in value), key=canonical_json)
    return {"python_type": type(value).__name__, "repr": repr(value)}


__all__ = [
    "CONVERTER_VERSION",
    "ConversionSidecar",
    "build_conversion_sidecar",
    "emit_manifest_sidecar",
    "job_manifest_from_plan",
    "manifest_path_for",
    "settings_version",
    "write_job_manifest",
]
