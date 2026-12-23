"""Read-only identity and capture-contract checks for post-print inputs."""

from __future__ import annotations

from dataclasses import dataclass
from typing import Any

from ..bed_compensation import BedCompensationProfile
from .models import (
    INSPECTION_SCHEMA,
    JOB_SCHEMA,
    BedRegistration,
    InspectionPackage,
    JobManifest,
    ObservedStroke,
    PaperRegistration,
    canonical_json,
    sha256_bytes,
)


class PostPrintContractError(ValueError):
    """Input records do not describe the same pinned, post-park inspection."""


def profile_record(profile: BedCompensationProfile) -> dict[str, Any]:
    if not isinstance(profile, BedCompensationProfile):
        raise TypeError("profile must be a BedCompensationProfile")
    data = profile.as_dict()
    return {
        "schema": data["schema"],
        "fingerprint": profile.fingerprint,
        "sha256": sha256_bytes(canonical_json(data).encode("utf-8")),
    }


@dataclass(frozen=True)
class VerifiedInspection:
    job: JobManifest
    inspection: InspectionPackage
    profile: BedCompensationProfile
    manifest_sha256: str
    profile_sha256: str


def build_inspection_package(
    job: JobManifest,
    profile: BedCompensationProfile,
    *,
    inspection_id: str,
    observed_strokes,
    captured_at: str,
    bed_registration: BedRegistration,
    paper_registration: PaperRegistration | None,
    capture_started_after_confirmed_park: bool = True,
) -> InspectionPackage:
    if not isinstance(job, JobManifest):
        raise TypeError("job must be a JobManifest")
    pinned = profile_record(profile)
    return InspectionPackage(
        inspection_id=inspection_id,
        job_id=job.job_id,
        job_manifest_sha256=job.manifest_sha256,
        pinned_profile_schema=pinned["schema"],
        pinned_profile_fingerprint=pinned["fingerprint"],
        pinned_profile_sha256=pinned["sha256"],
        captured_at=captured_at,
        capture_started_after_confirmed_park=capture_started_after_confirmed_park,
        bed_registration=bed_registration,
        paper_registration=paper_registration,
        observed_strokes=tuple(observed_strokes),
    )


def verify_inspection_contract(
    job: JobManifest,
    inspection: InspectionPackage,
    approved_profile: BedCompensationProfile,
) -> VerifiedInspection:
    if not isinstance(job, JobManifest):
        raise PostPrintContractError("job must be a JobManifest")
    if not isinstance(inspection, InspectionPackage):
        raise PostPrintContractError("inspection must be an InspectionPackage")
    if not isinstance(approved_profile, BedCompensationProfile):
        raise PostPrintContractError("approved profile must be a BedCompensationProfile")

    pinned = profile_record(approved_profile)
    _same(job.pinned_profile_schema, pinned["schema"], "profile schema")
    _same(job.pinned_profile_fingerprint, pinned["fingerprint"], "profile fingerprint")
    _same(job.pinned_profile_sha256, pinned["sha256"], "profile SHA-256")

    _same(inspection.pinned_profile_schema, pinned["schema"], "inspection schema")
    _same(
        inspection.pinned_profile_fingerprint,
        pinned["fingerprint"],
        "inspection fingerprint",
    )
    _same(inspection.pinned_profile_sha256, pinned["sha256"], "inspection SHA-256")

    _same(inspection.job_id, job.job_id, "job ID")
    manifest_sha256 = job.manifest_sha256
    _same(
        inspection.job_manifest_sha256,
        manifest_sha256,
        "job manifest SHA-256",
    )
    if not inspection.capture_started_after_confirmed_park:
        raise PostPrintContractError(
            "inspection capture did not start after confirmed pen end-print park"
        )

    _verify_executed_bed_transform(job)
    return VerifiedInspection(
        job=job,
        inspection=inspection,
        profile=approved_profile,
        manifest_sha256=manifest_sha256,
        profile_sha256=pinned["sha256"],
    )


def _same(actual: str, expected: str, label: str) -> None:
    if actual != expected:
        raise PostPrintContractError("%s does not match the approved inspection" % label)


def _verify_executed_bed_transform(job: JobManifest) -> None:
    for stroke in job.strokes:
        for sample in stroke.samples:
            expected = job.planned_paper_to_bed.apply(sample.paper_mm)
            if (
                abs(expected[0] - sample.bed_x_mm) > 1e-6
                or abs(expected[1] - sample.bed_y_mm) > 1e-6
            ):
                raise PostPrintContractError(
                    "executed bed trajectory disagrees with the planned paper transform"
                )
