"""Deterministic stroke correspondence and residual quantification."""

from __future__ import annotations

from dataclasses import dataclass
import math
import statistics
from typing import Callable, Iterable, Sequence

from ..bed_compensation import BedCompensationProfile
from ..geometry_tensors import Covariance2D
from .contracts import verify_inspection_contract
from .models import ExecutedStroke, ObservedStroke, finite, nonnegative


Point = tuple[float, float]


@dataclass(frozen=True)
class AnalysisPolicy:
    """Fixture-oriented geometry gates; these are not production tolerances."""

    match_distance_mm: float = 2.0
    ambiguity_margin_mm: float = 0.5
    overlap_distance_mm: float = 1.0
    overlap_fraction: float = 0.45
    length_ratio_tolerance: float = 0.25
    sample_spacing_mm: float = 5.0
    minimum_bed_registration_observations: int = 4
    maximum_bed_registration_rms_mm: float = 0.25
    maximum_bed_registration_max_mm: float = 0.75
    maximum_paper_registration_rms_mm: float = 0.25
    maximum_paper_registration_max_mm: float = 0.75
    maximum_paper_transform_delta_mm: float = 0.25

    def __post_init__(self):
        for name in (
            "match_distance_mm",
            "ambiguity_margin_mm",
            "overlap_distance_mm",
            "length_ratio_tolerance",
            "sample_spacing_mm",
            "maximum_bed_registration_rms_mm",
            "maximum_bed_registration_max_mm",
            "maximum_paper_registration_rms_mm",
            "maximum_paper_registration_max_mm",
            "maximum_paper_transform_delta_mm",
        ):
            value = nonnegative(getattr(self, name), name)
            object.__setattr__(self, name, value)
        if self.match_distance_mm <= 0.0 or self.sample_spacing_mm <= 0.0:
            raise ValueError("matching and sampling distances must be positive")
        if self.maximum_bed_registration_rms_mm <= 0.0:
            raise ValueError("bed registration RMS gate must be positive")
        if self.maximum_paper_registration_rms_mm <= 0.0:
            raise ValueError("paper registration RMS gate must be positive")
        fraction = finite(self.overlap_fraction, "overlap fraction")
        if not 0.0 < fraction <= 1.0:
            raise ValueError("overlap fraction must lie in (0, 1]")
        object.__setattr__(self, "overlap_fraction", fraction)
        if (
            isinstance(self.minimum_bed_registration_observations, bool)
            or int(self.minimum_bed_registration_observations)
            != self.minimum_bed_registration_observations
            or int(self.minimum_bed_registration_observations) < 1
        ):
            raise ValueError("bed registration sample gate must be a positive integer")
        object.__setattr__(
            self,
            "minimum_bed_registration_observations",
            int(self.minimum_bed_registration_observations),
        )


@dataclass(frozen=True)
class ResidualSummary:
    count: int
    rms_mm: float
    p95_mm: float
    max_mm: float
    mean_x_mm: float
    mean_y_mm: float

    def as_dict(self) -> dict:
        return {
            "count": self.count,
            "rms_mm": self.rms_mm,
            "p95_mm": self.p95_mm,
            "max_mm": self.max_mm,
            "mean_x_mm": self.mean_x_mm,
            "mean_y_mm": self.mean_y_mm,
        }


def summarize_residuals(vectors: Iterable[Point]) -> ResidualSummary:
    values = tuple(vectors)
    if not values:
        return ResidualSummary(0, 0.0, 0.0, 0.0, 0.0, 0.0)
    magnitudes = sorted(math.hypot(dx, dy) for dx, dy in values)
    p95_index = min(len(magnitudes) - 1, int(math.ceil(0.95 * len(values))) - 1)
    return ResidualSummary(
        count=len(values),
        rms_mm=math.sqrt(
            statistics.fmean(dx * dx + dy * dy for dx, dy in values)
        ),
        p95_mm=magnitudes[p95_index],
        max_mm=magnitudes[-1],
        mean_x_mm=statistics.fmean(dx for dx, _dy in values),
        mean_y_mm=statistics.fmean(dy for _dx, dy in values),
    )


@dataclass(frozen=True)
class ResidualSample:
    stroke_id: str
    observation_id: str
    pattern_id: str
    repeat_group: str
    sample_index: int
    bed_angle_deg: float
    bed_x_mm: float
    bed_y_mm: float
    expected_paper_mm: Point
    observed_paper_mm: Point
    residual_paper_mm: Point
    residual_bed_mm: Point | None
    uncertainty_mm: float
    residual_covariance_bed_mm2: Covariance2D | None = None


@dataclass(frozen=True)
class AmbiguityRecord:
    observation_id: str
    candidate_stroke_ids: tuple[str, ...]
    reason: str
    scores_mm: tuple[tuple[str, float], ...]

    def as_dict(self) -> dict:
        return {
            "observation_id": self.observation_id,
            "candidate_stroke_ids": list(self.candidate_stroke_ids),
            "reason": self.reason,
            "scores_mm": [
                {"stroke_id": stroke_id, "score_mm": score}
                for stroke_id, score in self.scores_mm
            ],
        }


@dataclass(frozen=True)
class ResidualAnalysis:
    job_id: str
    inspection_id: str
    manifest_sha256: str
    pinned_profile_fingerprint: str
    pinned_profile_sha256: str
    samples: tuple[ResidualSample, ...]
    matched_strokes: tuple[tuple[str, str], ...]
    missing_stroke_ids: tuple[str, ...]
    extra_observation_ids: tuple[str, ...]
    ambiguous_observations: tuple[AmbiguityRecord, ...]
    ambiguous_reference_ids: tuple[str, ...]
    missing_length_mm: float
    extra_length_mm: float
    paper_registration_changed: bool
    paper_transform_delta_max_mm: float
    paper_rotation_delta_deg: float
    blockers: tuple[str, ...]

    @property
    def summary(self) -> ResidualSummary:
        return summarize_residuals(
            sample.residual_paper_mm for sample in self.samples
        )

    @property
    def eligible_for_candidate(self) -> bool:
        return (
            bool(self.samples)
            and not self.blockers
            and not self.missing_stroke_ids
            and not self.extra_observation_ids
        )

    @property
    def pattern_ids(self) -> tuple[str, ...]:
        return tuple(sorted({sample.pattern_id for sample in self.samples}))

    def as_dict(self) -> dict:
        return {
            "job_id": self.job_id,
            "inspection_id": self.inspection_id,
            "manifest_sha256": self.manifest_sha256,
            "pinned_profile_fingerprint": self.pinned_profile_fingerprint,
            "pinned_profile_sha256": self.pinned_profile_sha256,
            "summary": self.summary.as_dict(),
            "matched_strokes": [
                {"stroke_id": stroke_id, "observation_id": observation_id}
                for stroke_id, observation_id in self.matched_strokes
            ],
            "missing_stroke_ids": list(self.missing_stroke_ids),
            "extra_observation_ids": list(self.extra_observation_ids),
            "ambiguous_observations": [
                record.as_dict() for record in self.ambiguous_observations
            ],
            "ambiguous_reference_ids": list(self.ambiguous_reference_ids),
            "missing_length_mm": self.missing_length_mm,
            "extra_length_mm": self.extra_length_mm,
            "paper_registration_changed": self.paper_registration_changed,
            "paper_transform_delta_max_mm": self.paper_transform_delta_max_mm,
            "paper_rotation_delta_deg": self.paper_rotation_delta_deg,
            "blockers": list(self.blockers),
            "samples": [_sample_dict(sample) for sample in self.samples],
        }


def analyze_residuals(
    job,
    inspection,
    approved_profile: BedCompensationProfile,
    policy: AnalysisPolicy | None = None,
) -> ResidualAnalysis:
    """Match registered ink centerlines to executed strokes without side effects."""
    policy = policy or AnalysisPolicy()
    verified = verify_inspection_contract(job, inspection, approved_profile)
    job = verified.job
    inspection = verified.inspection

    blockers: list[str] = []
    bed = inspection.bed_registration
    if (
        not bed.optical_center_established_before_zero
        or bed.observation_count < policy.minimum_bed_registration_observations
        or bed.rms_error_mm > policy.maximum_bed_registration_rms_mm
        or bed.max_error_mm > policy.maximum_bed_registration_max_mm
    ):
        blockers.append("bed_registration_gate")

    paper = inspection.paper_registration
    if paper is None:
        blockers.append("paper_registration_missing")
    elif (
        paper.rms_error_mm > policy.maximum_paper_registration_rms_mm
        or paper.max_error_mm > policy.maximum_paper_registration_max_mm
    ):
        blockers.append("paper_registration_gate")

    (
        paper_changed,
        paper_delta_mm,
        paper_rotation_delta_deg,
    ) = _paper_transform_change(job, paper, policy)
    if paper_changed:
        blockers.append("paper_registration_changed")

    references = {stroke.stroke_id: stroke for stroke in job.strokes}
    overlaps = _overlapping_references(job.strokes, policy)
    overlap_reference_ids = set(overlaps)

    candidates: dict[str, tuple[tuple[float, str], ...]] = {}
    oriented_observations: dict[str, tuple[Point, ...]] = {}
    extra_ids: list[str] = []
    ambiguous: list[AmbiguityRecord] = []
    for observation in inspection.observed_strokes:
        scores: list[tuple[float, str]] = []
        for stroke in job.strokes:
            reference_points = tuple(sample.paper_mm for sample in stroke.samples)
            oriented = _orient_observation(
                reference_points, observation.points_mm
            )
            if _length_mismatch(
                reference_points, oriented
            ) > policy.length_ratio_tolerance + 1e-12:
                continue
            score = _symmetric_rms(reference_points, oriented, policy.sample_spacing_mm)
            if score <= policy.match_distance_mm + 1e-12:
                scores.append((score, stroke.stroke_id))
                oriented_observations[(observation.observation_id, stroke.stroke_id)] = oriented
        scores.sort()
        candidates[observation.observation_id] = tuple(scores)
        if not scores:
            extra_ids.append(observation.observation_id)
            continue
        best_score, best_id = scores[0]
        if best_id in overlaps:
            candidate_ids = tuple(sorted({best_id, *overlaps[best_id]}))
            ambiguous.append(
                AmbiguityRecord(
                    observation.observation_id,
                    candidate_ids,
                    "overlapping_reference_strokes",
                    tuple(
                        (stroke_id, score)
                        for score, stroke_id in scores
                        if stroke_id in candidate_ids
                    ),
                )
            )
            continue
        if len(scores) > 1 and scores[1][0] <= best_score + policy.ambiguity_margin_mm:
            ambiguous.append(
                AmbiguityRecord(
                    observation.observation_id,
                    tuple(stroke_id for _score, stroke_id in scores),
                    "multiple_reference_candidates",
                    tuple((stroke_id, score) for score, stroke_id in scores),
                )
            )

    ambiguous_observation_ids = {
        record.observation_id for record in ambiguous
    }
    tentative: dict[str, list[str]] = {}
    for observation in inspection.observed_strokes:
        if observation.observation_id in extra_ids:
            continue
        if observation.observation_id in ambiguous_observation_ids:
            continue
        scores = candidates[observation.observation_id]
        if not scores:
            continue
        best_id = scores[0][1]
        tentative.setdefault(best_id, []).append(observation.observation_id)

    duplicate_observation_ids: set[str] = set()
    for stroke_id, observation_ids in tentative.items():
        if len(observation_ids) < 2:
            continue
        duplicate_observation_ids.update(observation_ids)
        for observation_id in observation_ids:
            scores = candidates[observation_id]
            ambiguous.append(
                AmbiguityRecord(
                    observation_id,
                    (stroke_id,),
                    "multiple_observations_for_reference",
                    tuple((candidate, score) for score, candidate in scores),
                )
            )

    observations_by_id = {
        observation.observation_id: observation
        for observation in inspection.observed_strokes
    }
    matched: list[tuple[str, str]] = []
    samples: list[ResidualSample] = []
    among_matched_references = set()
    for stroke in job.strokes:
        observation_ids = tentative.get(stroke.stroke_id, [])
        if len(observation_ids) != 1:
            continue
        observation_id = observation_ids[0]
        if observation_id in duplicate_observation_ids:
            continue
        among_matched_references.add(stroke.stroke_id)
        matched.append((stroke.stroke_id, observation_id))
        observation = observations_by_id[observation_id]
        observed = oriented_observations[(observation_id, stroke.stroke_id)]
        reference_points = tuple(sample.paper_mm for sample in stroke.samples)
        fractions = _arc_fractions(reference_points)
        sampled_observed = _interpolate_polyline(observed, fractions)
        for sample_index, (sample, expected, actual, _fraction) in enumerate(
            zip(stroke.samples, reference_points, sampled_observed, fractions)
        ):
            residual_paper = actual[0] - expected[0], actual[1] - expected[1]
            residual_bed = (
                None
                if paper is None
                else paper.paper_to_bed.rotate_vector(residual_paper)
            )
            residual_covariance_bed = (
                None
                if paper is None or observation.covariance_mm2 is None
                else observation.covariance_mm2.rotated(
                    paper.paper_to_bed.rotation_deg
                )
            )
            samples.append(
                ResidualSample(
                    stroke_id=stroke.stroke_id,
                    observation_id=observation_id,
                    pattern_id=stroke.pattern_id,
                    repeat_group=stroke.repeat_group,
                    sample_index=sample_index,
                    bed_angle_deg=sample.bed_angle_deg,
                    bed_x_mm=sample.bed_x_mm,
                    bed_y_mm=sample.bed_y_mm,
                    expected_paper_mm=expected,
                    observed_paper_mm=actual,
                    residual_paper_mm=residual_paper,
                    residual_bed_mm=residual_bed,
                    uncertainty_mm=observation.uncertainty_mm,
                    residual_covariance_bed_mm2=residual_covariance_bed,
                )
            )

    ambiguous_reference_ids = set(overlap_reference_ids)
    for record in ambiguous:
        ambiguous_reference_ids.update(record.candidate_stroke_ids)
    missing = tuple(
        stroke.stroke_id
        for stroke in job.strokes
        if stroke.stroke_id not in among_matched_references
        and stroke.stroke_id not in ambiguous_reference_ids
    )
    extra = tuple(extra_ids)
    missing_length = sum(
        _polyline_length(tuple(sample.paper_mm for sample in references[stroke_id].samples))
        for stroke_id in missing
    )
    extra_length = sum(
        _polyline_length(observations_by_id[observation_id].points_mm)
        for observation_id in extra
    )
    return ResidualAnalysis(
        job_id=job.job_id,
        inspection_id=inspection.inspection_id,
        manifest_sha256=verified.manifest_sha256,
        pinned_profile_fingerprint=approved_profile.fingerprint,
        pinned_profile_sha256=verified.profile_sha256,
        samples=tuple(samples),
        matched_strokes=tuple(matched),
        missing_stroke_ids=missing,
        extra_observation_ids=extra,
        ambiguous_observations=tuple(
            sorted(ambiguous, key=lambda record: record.observation_id)
        ),
        ambiguous_reference_ids=tuple(sorted(ambiguous_reference_ids)),
        missing_length_mm=missing_length,
        extra_length_mm=extra_length,
        paper_registration_changed=paper_changed,
        paper_transform_delta_max_mm=paper_delta_mm,
        paper_rotation_delta_deg=paper_rotation_delta_deg,
        blockers=tuple(blockers),
    )


def _sample_dict(sample: ResidualSample) -> dict:
    result = {
        "stroke_id": sample.stroke_id,
        "observation_id": sample.observation_id,
        "pattern_id": sample.pattern_id,
        "repeat_group": sample.repeat_group,
        "sample_index": sample.sample_index,
        "bed_angle_deg": sample.bed_angle_deg,
        "bed_mm": [sample.bed_x_mm, sample.bed_y_mm],
        "expected_paper_mm": list(sample.expected_paper_mm),
        "observed_paper_mm": list(sample.observed_paper_mm),
        "residual_paper_mm": list(sample.residual_paper_mm),
        "residual_bed_mm": (
            None
            if sample.residual_bed_mm is None
            else list(sample.residual_bed_mm)
        ),
        "uncertainty_mm": sample.uncertainty_mm,
    }
    if sample.residual_covariance_bed_mm2 is not None:
        result["residual_covariance_bed_mm2"] = (
            sample.residual_covariance_bed_mm2.as_dict()
        )
    return result


def _paper_transform_change(job, paper, policy: AnalysisPolicy):
    if paper is None:
        return False, 0.0, 0.0
    measured = paper.paper_to_bed
    planned = job.planned_paper_to_bed
    delta_max = 0.0
    for stroke in job.strokes:
        for sample in stroke.samples:
            moved = measured.apply(sample.paper_mm)
            delta_max = max(
                delta_max,
                math.hypot(moved[0] - sample.bed_x_mm, moved[1] - sample.bed_y_mm),
            )
    rotation_delta = ((measured.rotation_deg - planned.rotation_deg + 180.0) % 360.0) - 180.0
    return (
        delta_max > policy.maximum_paper_transform_delta_mm,
        delta_max,
        rotation_delta,
    )


def _polyline_length(points: Sequence[Point]) -> float:
    return sum(
        math.hypot(points[index + 1][0] - points[index][0], points[index + 1][1] - points[index][1])
        for index in range(len(points) - 1)
    )


def _cumulative_lengths(points: Sequence[Point]) -> tuple[float, ...]:
    cumulative = [0.0]
    for index in range(len(points) - 1):
        cumulative.append(
            cumulative[-1]
            + math.hypot(
                points[index + 1][0] - points[index][0],
                points[index + 1][1] - points[index][1],
            )
        )
    return tuple(cumulative)


def _arc_fractions(points: Sequence[Point]) -> tuple[float, ...]:
    cumulative = _cumulative_lengths(points)
    total = cumulative[-1]
    if total <= 1e-12:
        raise ValueError("executed stroke has zero paper length")
    return tuple(value / total for value in cumulative)


def _interpolate_polyline(
    points: Sequence[Point], fractions: Sequence[float]
) -> tuple[Point, ...]:
    cumulative = _cumulative_lengths(points)
    total = cumulative[-1]
    if total <= 1e-12:
        raise ValueError("observed stroke has zero length")
    result = []
    segment = 0
    for fraction in fractions:
        target = min(max(float(fraction), 0.0), 1.0) * total
        while segment < len(points) - 2 and cumulative[segment + 1] < target:
            segment += 1
        span = cumulative[segment + 1] - cumulative[segment]
        if span <= 1e-15:
            result.append(points[segment])
            continue
        t = (target - cumulative[segment]) / span
        result.append(
            (
                points[segment][0] + t * (points[segment + 1][0] - points[segment][0]),
                points[segment][1] + t * (points[segment + 1][1] - points[segment][1]),
            )
        )
    return tuple(result)


def _sample_polyline(
    points: Sequence[Point], spacing_mm: float
) -> tuple[Point, ...]:
    total = _polyline_length(points)
    if total <= 1e-12:
        return (points[0],)
    count = max(8, min(257, int(math.ceil(total / spacing_mm)) + 1))
    fractions = tuple(index / (count - 1) for index in range(count))
    return _interpolate_polyline(points, fractions)


def _point_to_polyline_distance(point: Point, polyline: Sequence[Point]) -> float:
    best_squared = float("inf")
    px_mm, py_mm = point
    for index in range(len(polyline) - 1):
        ax_mm, ay_mm = polyline[index]
        bx_mm, by_mm = polyline[index + 1]
        dx = bx_mm - ax_mm
        dy = by_mm - ay_mm
        denominator = dx * dx + dy * dy
        if denominator <= 1e-18:
            t = 0.0
        else:
            t = ((px_mm - ax_mm) * dx + (py_mm - ay_mm) * dy) / denominator
            t = min(1.0, max(0.0, t))
        qx = ax_mm + t * dx
        qy = ay_mm + t * dy
        best_squared = min(best_squared, (px_mm - qx) ** 2 + (py_mm - qy) ** 2)
    return math.sqrt(best_squared)


def _directed_rms(
    from_points: Sequence[Point], to_polyline: Sequence[Point]
) -> float:
    return math.sqrt(
        sum(_point_to_polyline_distance(point, to_polyline) ** 2 for point in from_points)
        / len(from_points)
    )


def _symmetric_rms(
    first: Sequence[Point], second: Sequence[Point], spacing_mm: float
) -> float:
    a_samples = _sample_polyline(first, spacing_mm)
    b_samples = _sample_polyline(second, spacing_mm)
    return math.sqrt(
        0.5
        * (
            _directed_rms(a_samples, second) ** 2
            + _directed_rms(b_samples, first) ** 2
        )
    )


def _length_mismatch(first: Sequence[Point], second: Sequence[Point]) -> float:
    first_length = _polyline_length(first)
    second_length = _polyline_length(second)
    if max(first_length, second_length) <= 1e-12:
        return 0.0
    return abs(first_length - second_length) / max(first_length, second_length)


def _orient_observation(
    reference: Sequence[Point], observed: Sequence[Point]
) -> tuple[Point, ...]:
    direct = (
        math.hypot(observed[0][0] - reference[0][0], observed[0][1] - reference[0][1])
        + math.hypot(observed[-1][0] - reference[-1][0], observed[-1][1] - reference[-1][1])
    )
    reversed_observed = tuple(reversed(observed))
    reversed_score = (
        math.hypot(
            reversed_observed[0][0] - reference[0][0],
            reversed_observed[0][1] - reference[0][1],
        )
        + math.hypot(
            reversed_observed[-1][0] - reference[-1][0],
            reversed_observed[-1][1] - reference[-1][1],
        )
    )
    return reversed_observed if reversed_score + 1e-12 < direct else tuple(observed)


def _overlapping_references(
    strokes: Sequence[ExecutedStroke], policy: AnalysisPolicy
) -> dict[str, set[str]]:
    overlaps: dict[str, set[str]] = {}
    prepared = [
        (stroke.stroke_id, tuple(sample.paper_mm for sample in stroke.samples))
        for stroke in strokes
    ]
    for first_index, (first_id, first_points) in enumerate(prepared):
        for second_id, second_points in prepared[first_index + 1 :]:
            if _length_mismatch(first_points, second_points) > policy.length_ratio_tolerance:
                continue
            first_samples = _sample_polyline(first_points, policy.sample_spacing_mm)
            second_samples = _sample_polyline(second_points, policy.sample_spacing_mm)
            first_fraction = sum(
                _point_to_polyline_distance(point, second_points)
                <= policy.overlap_distance_mm
                for point in first_samples
            ) / len(first_samples)
            second_fraction = sum(
                _point_to_polyline_distance(point, first_points)
                <= policy.overlap_distance_mm
                for point in second_samples
            ) / len(second_samples)
            if min(first_fraction, second_fraction) >= policy.overlap_fraction:
                overlaps.setdefault(first_id, set()).add(second_id)
                overlaps.setdefault(second_id, set()).add(first_id)
    return overlaps
