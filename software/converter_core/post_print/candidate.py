"""Candidate fitting and independent validation over ``theta-bed-compensation-v2``."""

from __future__ import annotations

from dataclasses import dataclass
import math
import statistics
from typing import Iterable, Sequence

from ..bed_compensation import BedCompensationProfile
from ..geometry_tensors import (
    predicted_bed_residual,
    required_machine_correction,
)
from .contracts import PostPrintContractError, profile_record
from .models import finite, nonnegative, sha256_canonical
from .residuals import ResidualAnalysis, ResidualSample, ResidualSummary, summarize_residuals


@dataclass(frozen=True)
class FittingPolicy:
    """Deterministic spatial and angular binning for the first synthetic slice."""

    angle_bin_width_deg: float = 90.0
    station_spacing_mm: float = 10.0
    minimum_samples_per_angle: int = 3
    minimum_angle_bins: int = 3
    minimum_triangle_area_mm2: float = 1.0

    def __post_init__(self):
        width = finite(self.angle_bin_width_deg, "angle bin width")
        if width <= 0.0 or width > 180.0:
            raise ValueError("angle bin width must lie in (0, 180]")
        bins = 360.0 / width
        if abs(bins - round(bins)) > 1e-9:
            raise ValueError("angle bin width must divide 360 degrees exactly")
        object.__setattr__(self, "angle_bin_width_deg", width)
        spacing = finite(self.station_spacing_mm, "station spacing")
        if spacing <= 0.0:
            raise ValueError("station spacing must be positive")
        object.__setattr__(self, "station_spacing_mm", spacing)
        for name in ("minimum_samples_per_angle", "minimum_angle_bins"):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 1:
                raise ValueError("%s must be a positive integer" % name)
            object.__setattr__(self, name, int(value))
        object.__setattr__(
            self,
            "minimum_triangle_area_mm2",
            nonnegative(self.minimum_triangle_area_mm2, "minimum triangle area"),
        )


@dataclass(frozen=True)
class CandidateProposal:
    """An unapproved compensation profile plus fitting provenance."""

    profile: BedCompensationProfile
    baseline_profile: BedCompensationProfile
    baseline_fingerprint: str
    baseline_sha256: str
    training_job_ids: tuple[str, ...]
    training_pattern_ids: tuple[str, ...]
    station_counts: tuple[tuple[float, int], ...]
    training_residual_rms_mm: float
    candidate_sha256: str
    mesh_change: "MeshChangeSummary | None" = None
    covariance_weighted_sample_count: int = 0

    @property
    def fingerprint(self) -> str:
        return self.profile.fingerprint

    def as_dict(self) -> dict:
        return {
            "status": "candidate_only",
            "activation_performed": False,
            "baseline_fingerprint": self.baseline_fingerprint,
            "baseline_sha256": self.baseline_sha256,
            "candidate_fingerprint": self.fingerprint,
            "candidate_sha256": self.candidate_sha256,
            "training_job_ids": list(self.training_job_ids),
            "training_pattern_ids": list(self.training_pattern_ids),
            "station_counts": [
                {"angle_deg": angle, "count": count}
                for angle, count in self.station_counts
            ],
            "training_residual_rms_mm": self.training_residual_rms_mm,
            "mesh_change": (
                None if self.mesh_change is None else self.mesh_change.as_dict()
            ),
            "covariance_weighted_sample_count": self.covariance_weighted_sample_count,
            "profile": self.profile.as_dict(),
            "baseline_profile": self.baseline_profile.as_dict(),
        }


@dataclass(frozen=True)
class MeshChangeSummary:
    """Magnitude of candidate-minus-current correction at candidate stations."""

    station_count: int
    changed_station_count: int
    mean_delta_mm: float
    rms_delta_mm: float
    p95_delta_mm: float
    max_delta_mm: float

    @property
    def changed_fraction(self) -> float:
        return (
            self.changed_station_count / self.station_count
            if self.station_count
            else 0.0
        )

    def as_dict(self) -> dict:
        return {
            "station_count": self.station_count,
            "changed_station_count": self.changed_station_count,
            "changed_fraction": self.changed_fraction,
            "mean_delta_mm": self.mean_delta_mm,
            "rms_delta_mm": self.rms_delta_mm,
            "p95_delta_mm": self.p95_delta_mm,
            "max_delta_mm": self.max_delta_mm,
        }


@dataclass(frozen=True)
class ValidationPolicy:
    """Explicit gates used only to decide whether a candidate may be reviewed."""

    minimum_independent_patterns: int = 2
    minimum_repeat_groups: int = 1
    minimum_repeat_scans_per_group: int = 2
    maximum_rms_mm: float = 0.25
    maximum_max_error_mm: float = 0.75
    minimum_rms_improvement_fraction: float = 0.20
    maximum_missing_strokes: int = 0
    maximum_extra_strokes: int = 0
    maximum_repeatability_rms_mm: float = 0.15

    def __post_init__(self):
        for name in (
            "minimum_independent_patterns",
            "minimum_repeat_groups",
            "minimum_repeat_scans_per_group",
            "maximum_missing_strokes",
            "maximum_extra_strokes",
        ):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 0:
                raise ValueError("%s must be a non-negative integer" % name)
            object.__setattr__(self, name, int(value))
        for name in (
            "maximum_rms_mm",
            "maximum_max_error_mm",
            "minimum_rms_improvement_fraction",
            "maximum_repeatability_rms_mm",
        ):
            object.__setattr__(self, name, nonnegative(getattr(self, name), name))
        if self.maximum_rms_mm <= 0.0 or self.maximum_max_error_mm <= 0.0:
            raise ValueError("validation error gates must be positive")


@dataclass(frozen=True)
class ValidationReport:
    candidate_fingerprint: str
    candidate_sha256: str
    baseline_fingerprint: str
    passed: bool
    reasons: tuple[str, ...]
    baseline: ResidualSummary
    candidate: ResidualSummary
    improvement_fraction: float
    missing_strokes: int
    extra_strokes: int
    missing_length_mm: float
    extra_length_mm: float
    validation_job_ids: tuple[str, ...]
    independent_pattern_ids: tuple[str, ...]
    repeat_groups: int
    repeatability_rms_mm: float | None

    @property
    def baseline_rms_mm(self) -> float:
        return self.baseline.rms_mm

    @property
    def candidate_rms_mm(self) -> float:
        return self.candidate.rms_mm

    @property
    def candidate_sha256_validated(self) -> str:
        return self.candidate_sha256

    def as_dict(self) -> dict:
        return {
            "candidate_fingerprint": self.candidate_fingerprint,
            "candidate_sha256": self.candidate_sha256,
            "baseline_fingerprint": self.baseline_fingerprint,
            "passed": self.passed,
            "approved": False,
            "activation_performed": False,
            "reasons": list(self.reasons),
            "baseline": self.baseline.as_dict(),
            "candidate": self.candidate.as_dict(),
            "improvement_fraction": self.improvement_fraction,
            "missing_strokes": self.missing_strokes,
            "extra_strokes": self.extra_strokes,
            "missing_length_mm": self.missing_length_mm,
            "extra_length_mm": self.extra_length_mm,
            "validation_job_ids": list(self.validation_job_ids),
            "independent_pattern_ids": list(self.independent_pattern_ids),
            "repeat_groups": self.repeat_groups,
            "repeatability_rms_mm": self.repeatability_rms_mm,
        }


def fit_candidate(
    training_analyses: Iterable[ResidualAnalysis],
    approved_profile: BedCompensationProfile,
    policy: FittingPolicy | None = None,
) -> CandidateProposal:
    """Fit an additive adjustment to the approved profile without promoting it."""
    if not isinstance(approved_profile, BedCompensationProfile):
        raise PostPrintContractError("approved profile must be a BedCompensationProfile")
    policy = policy or FittingPolicy()
    analyses = tuple(training_analyses)
    if not analyses:
        raise ValueError("candidate fitting needs at least one residual analysis")
    baseline = profile_record(approved_profile)
    job_ids = [analysis.job_id for analysis in analyses]
    if len(job_ids) != len(set(job_ids)):
        raise ValueError("candidate fitting cannot reuse a job analysis")

    samples: list[ResidualSample] = []
    for analysis in analyses:
        if analysis.pinned_profile_sha256 != baseline["sha256"]:
            raise PostPrintContractError(
                "training residual analysis used a different approved profile"
            )
        if not analysis.eligible_for_candidate:
            raise ValueError(
                "training analysis %s is not eligible: %s"
                % (analysis.job_id, ", ".join(analysis.blockers) or "no samples")
            )
        if analysis.missing_stroke_ids or analysis.extra_observation_ids:
            raise ValueError(
                "candidate fitting rejects missing or extra ink in training data"
            )
        for sample in analysis.samples:
            if sample.residual_bed_mm is None:
                raise ValueError("training sample has no bed-frame residual")
            samples.append(sample)

    angle_bins = _binned_stations(samples, policy)
    angle_values = []
    sample_grids = []
    correction_grids = []
    station_counts = []
    for target_angle, cells in sorted(angle_bins.items()):
        if len(cells) < policy.minimum_samples_per_angle:
            continue
        points = tuple(cell["point"] for cell in cells)
        if _maximum_triangle_area(points) < policy.minimum_triangle_area_mm2:
            continue
        corrections = []
        for cell in cells:
            point_x, point_y = cell["point"]
            if math.hypot(point_x, point_y) > approved_profile.coverage_radius_mm + 1e-9:
                raise ValueError(
                    "candidate station lies outside approved compensation coverage"
                )
            base_x, base_y = approved_profile.correction(
                target_angle, point_x, point_y
            )
            residual_x, residual_y = cell["residual"]
            adjust_x, adjust_y = required_machine_correction(
                (residual_x, residual_y), target_angle
            )
            corrections.append((base_x + adjust_x, base_y + adjust_y))
        angle_values.append(target_angle)
        sample_grids.append(points)
        correction_grids.append(tuple(corrections))
        station_counts.append((target_angle, len(points)))

    if len(angle_values) < policy.minimum_angle_bins:
        raise ValueError(
            "insufficient non-collinear observations across bed angles for a candidate"
        )
    source = "post-print candidate from %s" % ",".join(sorted(job_ids))
    try:
        candidate_profile = BedCompensationProfile(
            angle_values_deg=tuple(angle_values),
            samples_mm=tuple(sample_grids),
            corrections_mm=tuple(correction_grids),
            coverage_radius_mm=approved_profile.coverage_radius_mm,
            source=source,
        )
    except ValueError as error:
        raise ValueError("candidate exceeds compensation profile constraints: %s" % error) from error

    predicted = [
        _predicted_residual(sample, candidate_profile, approved_profile)
        for sample in samples
    ]
    training_rms = summarize_residuals(predicted).rms_mm
    candidate_record = profile_record(candidate_profile)
    training_patterns = tuple(
        sorted({sample.pattern_id for sample in samples})
    )
    return CandidateProposal(
        profile=candidate_profile,
        baseline_profile=approved_profile,
        baseline_fingerprint=approved_profile.fingerprint,
        baseline_sha256=baseline["sha256"],
        training_job_ids=tuple(sorted(job_ids)),
        training_pattern_ids=training_patterns,
        station_counts=tuple(station_counts),
        training_residual_rms_mm=training_rms,
        candidate_sha256=candidate_record["sha256"],
        mesh_change=summarize_mesh_change(
            candidate_profile, approved_profile
        ),
        covariance_weighted_sample_count=sum(
            sample.residual_covariance_bed_mm2 is not None
            for sample in samples
        ),
    )


def summarize_mesh_change(
    candidate: BedCompensationProfile,
    baseline: BedCompensationProfile,
    *,
    changed_threshold_mm: float = 1e-6,
) -> MeshChangeSummary:
    """Summarize candidate-minus-current correction at candidate stations."""
    if not isinstance(candidate, BedCompensationProfile):
        raise TypeError("candidate must be BedCompensationProfile")
    if not isinstance(baseline, BedCompensationProfile):
        raise TypeError("baseline must be BedCompensationProfile")
    threshold = nonnegative(changed_threshold_mm, "changed threshold")
    magnitudes = []
    for angle, samples in zip(
        candidate.angle_values_deg, candidate.samples_mm
    ):
        for x_mm, y_mm in samples:
            candidate_x, candidate_y = candidate.correction(
                angle, x_mm, y_mm
            )
            baseline_x, baseline_y = baseline.correction(
                angle, x_mm, y_mm
            )
            magnitudes.append(
                math.hypot(
                    candidate_x - baseline_x,
                    candidate_y - baseline_y,
                )
            )
    if not magnitudes:
        return MeshChangeSummary(0, 0, 0.0, 0.0, 0.0, 0.0)
    ordered = sorted(magnitudes)
    p95_index = min(
        len(ordered) - 1,
        int(math.ceil(0.95 * len(ordered))) - 1,
    )
    return MeshChangeSummary(
        station_count=len(magnitudes),
        changed_station_count=sum(value > threshold for value in magnitudes),
        mean_delta_mm=statistics.fmean(magnitudes),
        rms_delta_mm=math.sqrt(
            statistics.fmean(value * value for value in magnitudes)
        ),
        p95_delta_mm=ordered[p95_index],
        max_delta_mm=ordered[-1],
    )


def validate_candidate(
    proposal: CandidateProposal,
    validation_analyses: Iterable[ResidualAnalysis],
    policy: ValidationPolicy | None = None,
) -> ValidationReport:
    """Compare candidate-predicted residuals with the approved baseline on held-out jobs."""
    if not isinstance(proposal, CandidateProposal):
        raise TypeError("proposal must be a CandidateProposal")
    policy = policy or ValidationPolicy()
    analyses = tuple(validation_analyses)
    baseline_record = profile_record(proposal.baseline_profile)
    if (
        baseline_record["sha256"] != proposal.baseline_sha256
        or baseline_record["fingerprint"] != proposal.baseline_fingerprint
    ):
        raise PostPrintContractError("candidate baseline profile does not match proposal")
    candidate_record = profile_record(proposal.profile)
    if candidate_record["sha256"] != proposal.candidate_sha256:
        raise PostPrintContractError("candidate profile content hash does not match proposal")

    reasons: list[str] = []
    baseline_vectors: list[tuple[float, float]] = []
    candidate_vectors: list[tuple[float, float]] = []
    repeat_readings: dict[tuple[str, str, int], list[tuple[str, tuple[float, float]]]] = {}
    validation_jobs = []
    patterns: set[str] = set()
    missing = extra = 0
    missing_length = extra_length = 0.0
    for analysis in analyses:
        validation_jobs.append(analysis.job_id)
        if analysis.job_id in proposal.training_job_ids:
            reasons.append("training_job_reused")
        if analysis.pinned_profile_sha256 != proposal.baseline_sha256:
            raise PostPrintContractError(
                "validation analysis used a profile other than the candidate baseline"
            )
        if not analysis.eligible_for_candidate:
            reasons.append("validation_input_not_eligible")
        patterns.update(analysis.pattern_ids)
        missing += len(analysis.missing_stroke_ids)
        extra += len(analysis.extra_observation_ids)
        missing_length += analysis.missing_length_mm
        extra_length += analysis.extra_length_mm
        for sample in analysis.samples:
            if sample.residual_bed_mm is None:
                reasons.append("validation_input_not_eligible")
                continue
            predicted = _predicted_residual(
                sample, proposal.profile, proposal.baseline_profile
            )
            baseline_vectors.append(sample.residual_bed_mm)
            candidate_vectors.append(predicted)
            key = (sample.pattern_id, sample.stroke_id, sample.sample_index)
            repeat_readings.setdefault(key, []).append((analysis.job_id, predicted))

    if len(validation_jobs) != len(set(validation_jobs)):
        raise ValueError("validation cannot reuse the same job analysis")
    independent_patterns = tuple(
        sorted(patterns - set(proposal.training_pattern_ids))
    )
    if len(independent_patterns) < policy.minimum_independent_patterns:
        reasons.append("insufficient_independent_patterns")
    if not candidate_vectors:
        baseline_summary = ResidualSummary(0, 0.0, 0.0, 0.0, 0.0, 0.0)
        candidate_summary = ResidualSummary(0, 0.0, 0.0, 0.0, 0.0, 0.0)
        repeatability = None
        repeat_groups = 0
    else:
        baseline_summary = summarize_residuals(baseline_vectors)
        candidate_summary = summarize_residuals(candidate_vectors)
        repeatability, repeat_groups = _repeatability(
            repeat_readings, policy.minimum_repeat_scans_per_group
        )

    if missing > policy.maximum_missing_strokes:
        reasons.append("missing_strokes")
    if extra > policy.maximum_extra_strokes:
        reasons.append("extra_ink")
    if candidate_summary.rms_mm > policy.maximum_rms_mm:
        reasons.append("candidate_rms_gate")
    if candidate_summary.max_mm > policy.maximum_max_error_mm:
        reasons.append("candidate_max_gate")
    improvement = (
        1.0 - candidate_summary.rms_mm / baseline_summary.rms_mm
        if baseline_summary.rms_mm > 1e-15
        else 0.0
    )
    if improvement < policy.minimum_rms_improvement_fraction:
        reasons.append("improvement_gate")
    if repeat_groups < policy.minimum_repeat_groups:
        reasons.append("insufficient_repeatability_evidence")
    if (
        repeatability is None
        or repeatability > policy.maximum_repeatability_rms_mm
    ):
        reasons.append("repeatability_gate")

    unique_reasons = tuple(dict.fromkeys(reasons))
    return ValidationReport(
        candidate_fingerprint=proposal.fingerprint,
        candidate_sha256=proposal.candidate_sha256,
        baseline_fingerprint=proposal.baseline_fingerprint,
        passed=not unique_reasons,
        reasons=unique_reasons,
        baseline=baseline_summary,
        candidate=candidate_summary,
        improvement_fraction=improvement,
        missing_strokes=missing,
        extra_strokes=extra,
        missing_length_mm=missing_length,
        extra_length_mm=extra_length,
        validation_job_ids=tuple(sorted(validation_jobs)),
        independent_pattern_ids=independent_patterns,
        repeat_groups=repeat_groups,
        repeatability_rms_mm=repeatability,
    )


def _binned_stations(
    samples: Sequence[ResidualSample], policy: FittingPolicy
) -> dict[float, list[dict]]:
    bin_count = int(round(360.0 / policy.angle_bin_width_deg))
    accumulated: dict[
        tuple[float, int, int], dict[str, float]
    ] = {}
    for sample in samples:
        angle_index = int(
            math.floor(
                (sample.bed_angle_deg % 360.0) / policy.angle_bin_width_deg + 0.5
            )
        ) % bin_count
        target_angle = (angle_index * policy.angle_bin_width_deg) % 360.0
        cell_x = math.floor(sample.bed_x_mm / policy.station_spacing_mm)
        cell_y = math.floor(sample.bed_y_mm / policy.station_spacing_mm)
        key = (target_angle, cell_x, cell_y)
        if sample.residual_covariance_bed_mm2 is None:
            weight = 1.0 / (sample.uncertainty_mm ** 2 + 1e-6)
            wxx, wxy, wyy = weight, 0.0, weight
        else:
            wxx, wxy, wyy = sample.residual_covariance_bed_mm2.information()
            weight = 0.5 * (wxx + wyy)
        record = accumulated.setdefault(
            key,
            {
                "weight": 0.0,
                "x": 0.0,
                "y": 0.0,
                "rx": 0.0,
                "ry": 0.0,
                "wxx": 0.0,
                "wxy": 0.0,
                "wyy": 0.0,
                "brx": 0.0,
                "bry": 0.0,
                "has_covariance": False,
            },
        )
        record["weight"] += weight
        record["x"] += weight * sample.bed_x_mm
        record["y"] += weight * sample.bed_y_mm
        record["rx"] += weight * sample.residual_bed_mm[0]
        record["ry"] += weight * sample.residual_bed_mm[1]
        record["wxx"] += wxx
        record["wxy"] += wxy
        record["wyy"] += wyy
        record["brx"] += (
            wxx * sample.residual_bed_mm[0] + wxy * sample.residual_bed_mm[1]
        )
        record["bry"] += (
            wxy * sample.residual_bed_mm[0] + wyy * sample.residual_bed_mm[1]
        )
        record["has_covariance"] = (
            record["has_covariance"]
            or sample.residual_covariance_bed_mm2 is not None
        )
    result: dict[float, list[dict]] = {}
    for (angle, _cell_x, _cell_y), record in sorted(accumulated.items()):
        weight = record["weight"]
        if record["has_covariance"]:
            determinant = (
                record["wxx"] * record["wyy"] - record["wxy"] ** 2
            )
            if determinant <= 1e-18:
                raise ValueError("station residual information matrix is singular")
            residual_x = (
                record["wyy"] * record["brx"]
                - record["wxy"] * record["bry"]
            ) / determinant
            residual_y = (
                record["wxx"] * record["bry"]
                - record["wxy"] * record["brx"]
            ) / determinant
        else:
            residual_x = record["rx"] / weight
            residual_y = record["ry"] / weight
        result.setdefault(angle, []).append(
            {
                "point": (record["x"] / weight, record["y"] / weight),
                "residual": (residual_x, residual_y),
            }
        )
    return result


def _maximum_triangle_area(points: Sequence[tuple[float, float]]) -> float:
    best = 0.0
    for first in range(len(points) - 2):
        ax, ay = points[first]
        for second in range(first + 1, len(points) - 1):
            bx, by = points[second]
            for third in range(second + 1, len(points)):
                cx, cy = points[third]
                best = max(
                    best,
                    0.5 * abs((bx - ax) * (cy - ay) - (by - ay) * (cx - ax)),
                )
    return best


def _predicted_residual(
    sample: ResidualSample,
    candidate: BedCompensationProfile,
    baseline: BedCompensationProfile,
) -> tuple[float, float]:
    candidate_x, candidate_y = candidate.correction(
        sample.bed_angle_deg, sample.bed_x_mm, sample.bed_y_mm
    )
    baseline_x, baseline_y = baseline.correction(
        sample.bed_angle_deg, sample.bed_x_mm, sample.bed_y_mm
    )
    delta_x = candidate_x - baseline_x
    delta_y = candidate_y - baseline_y
    adjustment_x, adjustment_y = predicted_bed_residual(
        (delta_x, delta_y), sample.bed_angle_deg
    )
    measured_x, measured_y = sample.residual_bed_mm
    return adjustment_x + measured_x, adjustment_y + measured_y


def _repeatability(readings, minimum_scans):
    squared = 0.0
    count = 0
    pattern_groups: set[str] = set()
    for (pattern_id, _stroke_id, _sample_index), values in readings.items():
        by_job: dict[str, tuple[float, float]] = {}
        for job_id, vector in values:
            by_job[job_id] = vector
        if len(by_job) < minimum_scans:
            continue
        vectors = tuple(by_job.values())
        mean_x = statistics.fmean(vector[0] for vector in vectors)
        mean_y = statistics.fmean(vector[1] for vector in vectors)
        squared += sum(
            (vector[0] - mean_x) ** 2 + (vector[1] - mean_y) ** 2
            for vector in vectors
        )
        count += len(vectors)
        pattern_groups.add(pattern_id)
    if count == 0:
        return None, 0
    return math.sqrt(squared / count), len(pattern_groups)
