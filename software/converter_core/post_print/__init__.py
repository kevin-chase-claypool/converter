"""Offline, read-only post-print inspection and calibration review.

This package deliberately has no connection to the converter planner, a motion
sender, the ESP32 camera endpoint, or the Raspberry Pi calibration store. Its
public interface accepts immutable records and returns analysis or review
records only.
"""

from .contracts import (
    PostPrintContractError,
    VerifiedInspection,
    build_inspection_package,
    profile_record,
    verify_inspection_contract,
)
from .models import (
    JOB_SCHEMA,
    INSPECTION_SCHEMA,
    BedRegistration,
    ExecutedSample,
    ExecutedStroke,
    InspectionPackage,
    JobManifest,
    ObservedStroke,
    PaperRegistration,
    RigidTransform2D,
)
from .residuals import (
    AmbiguityRecord,
    AnalysisPolicy,
    ResidualAnalysis,
    ResidualSample,
    ResidualSummary,
    analyze_residuals,
    summarize_residuals,
)
from .candidate import (
    CandidateProposal,
    FittingPolicy,
    ValidationPolicy,
    ValidationReport,
    fit_candidate,
    validate_candidate,
)
from .review import ApprovalGateError, ReviewRecord, record_review

__all__ = [
    "JOB_SCHEMA",
    "INSPECTION_SCHEMA",
    "BedRegistration",
    "AmbiguityRecord",
    "AnalysisPolicy",
    "ApprovalGateError",
    "CandidateProposal",
    "ExecutedSample",
    "ExecutedStroke",
    "FittingPolicy",
    "InspectionPackage",
    "JobManifest",
    "ObservedStroke",
    "PaperRegistration",
    "PostPrintContractError",
    "RigidTransform2D",
    "ResidualAnalysis",
    "ResidualSample",
    "ResidualSummary",
    "ReviewRecord",
    "ValidationPolicy",
    "ValidationReport",
    "VerifiedInspection",
    "build_inspection_package",
    "analyze_residuals",
    "fit_candidate",
    "profile_record",
    "record_review",
    "summarize_residuals",
    "validate_candidate",
    "verify_inspection_contract",
]
