"""Explicit, side-effect-free calibration review records."""

from __future__ import annotations

from dataclasses import dataclass

from ..bed_compensation import BedCompensationProfile
from .candidate import CandidateProposal, ValidationReport
from .contracts import PostPrintContractError
from .models import require_text


class ApprovalGateError(ValueError):
    """An explicit approval was attempted without a passing validation report."""


@dataclass(frozen=True)
class ReviewRecord:
    decision: str
    generation: int | None
    candidate_fingerprint: str
    candidate_sha256: str
    baseline_fingerprint: str
    validation_passed: bool
    reviewer: str
    rationale: str
    profile: BedCompensationProfile | None
    effective_scope: str = "future_prints_only"
    activation_performed: bool = False
    applied_to_completed_job_ids: tuple[str, ...] = ()

    def as_dict(self) -> dict:
        return {
            "decision": self.decision,
            "generation": self.generation,
            "candidate_fingerprint": self.candidate_fingerprint,
            "candidate_sha256": self.candidate_sha256,
            "baseline_fingerprint": self.baseline_fingerprint,
            "validation_passed": self.validation_passed,
            "reviewer": self.reviewer,
            "rationale": self.rationale,
            "effective_scope": self.effective_scope,
            "activation_performed": self.activation_performed,
            "applied_to_completed_job_ids": list(self.applied_to_completed_job_ids),
            "profile": None if self.profile is None else self.profile.as_dict(),
        }


def record_review(
    proposal: CandidateProposal,
    validation: ValidationReport,
    *,
    decision: str,
    reviewer: str,
    rationale: str,
    latest_generation: int,
) -> ReviewRecord:
    """Return an immutable approval/rejection; never write or activate a profile."""
    if not isinstance(proposal, CandidateProposal):
        raise TypeError("proposal must be a CandidateProposal")
    if not isinstance(validation, ValidationReport):
        raise TypeError("validation must be a ValidationReport")
    decision = require_text(decision, "review decision").lower()
    if decision not in {"approved", "rejected"}:
        raise ValueError("review decision must be 'approved' or 'rejected'")
    reviewer = require_text(reviewer, "reviewer")
    rationale = require_text(rationale, "rationale")
    if (
        isinstance(latest_generation, bool)
        or int(latest_generation) != latest_generation
        or int(latest_generation) < 0
    ):
        raise ValueError("latest approved generation must be a non-negative integer")
    latest_generation = int(latest_generation)
    if (
        validation.candidate_sha256 != proposal.candidate_sha256
        or validation.candidate_fingerprint != proposal.fingerprint
    ):
        raise PostPrintContractError(
            "validation report does not belong to this candidate"
        )
    if validation.baseline_fingerprint != proposal.baseline_fingerprint:
        raise PostPrintContractError(
            "validation report does not use this candidate's baseline"
        )

    if decision == "approved":
        if not validation.passed:
            raise ApprovalGateError(
                "candidate cannot be approved until validation gates pass: %s"
                % ", ".join(validation.reasons)
            )
        generation = latest_generation + 1
        profile = proposal.profile
    else:
        generation = None
        profile = None
    return ReviewRecord(
        decision=decision,
        generation=generation,
        candidate_fingerprint=proposal.fingerprint,
        candidate_sha256=proposal.candidate_sha256,
        baseline_fingerprint=proposal.baseline_fingerprint,
        validation_passed=validation.passed,
        reviewer=reviewer,
        rationale=rationale,
        profile=profile,
    )
