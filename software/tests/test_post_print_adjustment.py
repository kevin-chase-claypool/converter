"""Offline post-print residual analysis and candidate-review tests."""

from __future__ import annotations

import json
import math
import sys
import unittest
from dataclasses import replace
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.bed_calibration import machine_frame_correction
from converter_core.bed_compensation import BedCompensationProfile
from converter_core.rotation_calibration import center_error


class PostPrintContractTests(unittest.TestCase):
    def test_wrong_pinned_profile_and_mismatched_manifest_are_rejected(self):
        from converter_core.post_print import (
            PostPrintContractError,
            build_inspection_package,
            verify_inspection_contract,
        )

        profile = synthetic_profile()
        job = make_job("contract-job", "contract-pattern", residual=lambda _a, _p: (0.0, 0.0))
        package = build_inspection_package(
            job,
            profile,
            inspection_id="contract-inspection",
            observed_strokes=observed_for(
                job.strokes,
                residual=lambda _a, _p: (0.0, 0.0),
                prefix="contract-observation",
            ),
            captured_at="2026-12-23T15:00:00Z",
            bed_registration=example_bed_registration(),
            paper_registration=example_paper_registration(),
        )

        verified = verify_inspection_contract(job, package, profile)
        self.assertEqual(verified.job.job_id, "contract-job")

        wrong_profile = synthetic_profile(source="different approved profile")
        with self.assertRaisesRegex(PostPrintContractError, "profile"):
            verify_inspection_contract(job, package, wrong_profile)

        other_job = make_job(
            "other-job",
            "other-pattern",
            residual=lambda _a, _p: (0.0, 0.0),
        )
        mismatched = replace(
            package,
            job_manifest_sha256=other_job.manifest_sha256,
        )
        with self.assertRaisesRegex(PostPrintContractError, "manifest"):
            verify_inspection_contract(job, mismatched, profile)

        tampered = job.as_dict()
        tampered["pinned_profile_fingerprint"] = "000000000000"
        altered_job = type(job).from_dict(tampered)
        with self.assertRaisesRegex(PostPrintContractError, "fingerprint"):
            verify_inspection_contract(altered_job, package, profile)

        before_park = replace(
            package,
            capture_started_after_confirmed_park=False,
        )
        with self.assertRaisesRegex(PostPrintContractError, "confirmed pen end-print park"):
            verify_inspection_contract(job, before_park, profile)


class ResidualAnalysisTests(unittest.TestCase):
    def test_translation_rotation_and_center_offset_residuals_are_recovered(self):
        from converter_core.post_print import AnalysisPolicy, analyze_residuals

        profile = synthetic_profile()
        policy = AnalysisPolicy()
        cases = (
            ("translation", lambda _angle, _point: (0.45, -0.30)),
            ("rotation", rotate_residual(0.08)),
            ("center-offset", center_offset_residual(0.8, -0.6)),
        )
        for name, residual in cases:
            with self.subTest(name=name):
                job = make_job(f"{name}-job", f"{name}-pattern", residual=residual)
                package = build_example_package(job, profile, residual=residual)
                analysis = analyze_residuals(job, package, profile, policy)

                self.assertEqual(analysis.missing_stroke_ids, ())
                self.assertEqual(analysis.extra_observation_ids, ())
                self.assertEqual(analysis.ambiguous_observations, ())
                self.assertEqual(len(analysis.matched_strokes), len(job.strokes))
                self.assertEqual(len(analysis.samples), len(job.strokes) * 5)

                expected = []
                for stroke in job.strokes:
                    for sample in stroke.samples:
                        expected.append(
                            residual(sample.bed_angle_deg, sample.paper_mm)
                        )
                mean_x = sum(value[0] for value in expected) / len(expected)
                mean_y = sum(value[1] for value in expected) / len(expected)
                self.assertAlmostEqual(analysis.summary.mean_x_mm, mean_x, places=9)
                self.assertAlmostEqual(analysis.summary.mean_y_mm, mean_y, places=9)
                expected_rms = math.sqrt(
                    sum(dx * dx + dy * dy for dx, dy in expected) / len(expected)
                )
                self.assertAlmostEqual(analysis.summary.rms_mm, expected_rms, places=9)
                self.assertAlmostEqual(
                    analysis.summary.max_mm,
                    max(math.hypot(dx, dy) for dx, dy in expected),
                    places=9,
                )
                self.assertTrue(analysis.eligible_for_candidate)

    def test_overlapping_strokes_are_flagged_instead_of_matched(self):
        from converter_core.post_print import AnalysisPolicy, analyze_residuals

        profile = synthetic_profile()
        residual = lambda _angle, _point: (0.25, -0.15)
        base = make_job("ambiguous-job", "ambiguous-pattern", residual=residual)
        strokes = list(base.strokes)
        strokes[1] = replace(strokes[1], stroke_id="duplicate-of-first")
        strokes[1] = replace(
            strokes[1],
            samples=strokes[0].samples,
            pattern_id=strokes[0].pattern_id,
            repeat_group=strokes[0].repeat_group,
        )
        data = base.as_dict()
        data["strokes"] = [stroke.as_dict() for stroke in strokes]
        job = type(base).from_dict(data)
        package = build_example_package(job, profile, residual=residual)

        analysis = analyze_residuals(
            job,
            package,
            profile,
            AnalysisPolicy(),
        )

        self.assertEqual(
            set(analysis.ambiguous_reference_ids),
            {strokes[0].stroke_id, strokes[1].stroke_id},
        )
        self.assertEqual(len(analysis.ambiguous_observations), 2)
        for record in analysis.ambiguous_observations:
            self.assertEqual(record.reason, "overlapping_reference_strokes")
            self.assertEqual(
                set(record.candidate_stroke_ids),
                {strokes[0].stroke_id, strokes[1].stroke_id},
            )
        matched_ids = {stroke_id for stroke_id, _observation_id in analysis.matched_strokes}
        self.assertNotIn(strokes[0].stroke_id, matched_ids)
        self.assertNotIn(strokes[1].stroke_id, matched_ids)
        self.assertEqual(len(analysis.samples), (len(strokes) - 2) * 5)
        self.assertEqual(analysis.missing_stroke_ids, ())
        self.assertEqual(analysis.extra_observation_ids, ())
        self.assertEqual(analysis.as_dict()["ambiguous_reference_ids"], sorted(
            [strokes[0].stroke_id, strokes[1].stroke_id]
        ))

    def test_measured_paper_shift_is_separated_from_permanent_machine_error(self):
        from converter_core.post_print import (
            AnalysisPolicy,
            RigidTransform2D,
            analyze_residuals,
        )

        profile = synthetic_profile()
        residual = lambda _angle, _point: (0.0, 0.0)
        job = make_job("paper-shift-job", "paper-shift-pattern", residual=residual)
        package = build_example_package(
            job,
            profile,
            residual=residual,
            paper_registration=example_paper_registration(
                RigidTransform2D(
                    rotation_deg=1.5,
                    translation_x_mm=3.0,
                    translation_y_mm=-2.0,
                )
            ),
        )

        analysis = analyze_residuals(job, package, profile, AnalysisPolicy())

        self.assertTrue(analysis.paper_registration_changed)
        self.assertGreater(analysis.paper_transform_delta_max_mm, 3.0)
        self.assertIn("paper_registration_changed", analysis.blockers)
        self.assertFalse(analysis.eligible_for_candidate)
        self.assertLess(analysis.summary.max_mm, 1e-9)

    def test_missing_and_extra_ink_are_reported_separately(self):
        from converter_core.post_print import (
            AnalysisPolicy,
            ObservedStroke,
            analyze_residuals,
        )

        profile = synthetic_profile()
        residual = lambda _angle, _point: (0.10, -0.05)
        job = make_job("missing-extra-job", "missing-extra-pattern", residual=residual)
        observations = list(
            observed_for(
                job.strokes,
                residual=residual,
                prefix="missing-extra-observation",
            )
        )
        observations.pop(0)
        observations.append(
            ObservedStroke(
                observation_id="extra-mark",
                points_mm=((100.0, -95.0), (108.0, -95.0)),
                uncertainty_mm=0.02,
                tile_ids=("tile-extra",),
            )
        )
        package = build_example_package(job, profile, residual=residual)
        package = replace(package, observed_strokes=tuple(observations))

        analysis = analyze_residuals(job, package, profile, AnalysisPolicy())

        self.assertEqual(analysis.missing_stroke_ids, (job.strokes[0].stroke_id,))
        self.assertEqual(analysis.extra_observation_ids, ("extra-mark",))
        self.assertGreater(analysis.missing_length_mm, 0.0)
        self.assertGreater(analysis.extra_length_mm, 0.0)
        self.assertFalse(analysis.eligible_for_candidate)

    def test_observed_covariance_rotates_with_paper_to_bed_transform(self):
        from converter_core.geometry_tensors import Covariance2D
        from converter_core.post_print import (
            AnalysisPolicy,
            RigidTransform2D,
            analyze_residuals,
        )

        profile = synthetic_profile()
        residual = lambda _angle, _point: (0.10, -0.05)
        job = make_job(
            "covariance-job", "covariance-pattern", residual=residual
        )
        observations = list(
            observed_for(
                job.strokes,
                residual=residual,
                prefix="covariance-observation",
            )
        )
        covariance = Covariance2D(xx=4.0, xy=0.8, yy=1.25)
        observations[0] = replace(
            observations[0], covariance_mm2=covariance
        )
        package = replace(
            build_example_package(job, profile, residual=residual),
            observed_strokes=tuple(observations),
            paper_registration=example_paper_registration(
                RigidTransform2D(rotation_deg=90.0)
            ),
        )

        analysis = analyze_residuals(
            job, package, profile, AnalysisPolicy()
        )
        sample = next(
            sample
            for sample in analysis.samples
            if sample.observation_id == observations[0].observation_id
        )
        self.assertIsNotNone(sample.residual_covariance_bed_mm2)
        expected = covariance.rotated(90.0)
        for actual, target in zip(
            sample.residual_covariance_bed_mm2.as_tuple(),
            expected.as_tuple(),
        ):
            self.assertAlmostEqual(actual, target, places=12)
        exported = analysis.as_dict()["samples"][0]
        self.assertIn("residual_covariance_bed_mm2", exported)


class CandidateWorkflowTests(unittest.TestCase):
    def test_covariance_weighted_station_uses_full_information_matrix(self):
        from converter_core.geometry_tensors import Covariance2D
        from converter_core.post_print import (
            FittingPolicy,
            ResidualSample,
        )
        from converter_core.post_print.candidate import _binned_stations

        def sample(
            sample_id,
            residual,
            covariance,
            *,
            uncertainty_mm=0.5,
        ):
            return ResidualSample(
                stroke_id="stroke-1",
                observation_id=sample_id,
                pattern_id="pattern-1",
                repeat_group="repeat-1",
                sample_index=0,
                bed_angle_deg=0.0,
                bed_x_mm=1.0,
                bed_y_mm=1.0,
                expected_paper_mm=(0.0, 0.0),
                observed_paper_mm=(0.0, 0.0),
                residual_paper_mm=residual,
                residual_bed_mm=residual,
                uncertainty_mm=uncertainty_mm,
                residual_covariance_bed_mm2=covariance,
            )

        weighted = tuple(
            (
                sample(
                    "low-x-variance",
                    (1.0, 0.0),
                    Covariance2D(0.01, 0.0, 1.0),
                ),
                sample(
                    "high-x-variance",
                    (-1.0, 0.0),
                    Covariance2D(1.0, 0.0, 0.01),
                ),
            )
        )
        cells = _binned_stations(weighted, FittingPolicy())
        self.assertEqual(len(cells[0.0]), 1)
        w_low_x = Covariance2D(0.01, 0.0, 1.0).information()[0]
        w_high_x = Covariance2D(1.0, 0.0, 0.01).information()[0]
        self.assertAlmostEqual(
            cells[0.0][0]["residual"][0],
            (w_low_x - w_high_x) / (w_low_x + w_high_x),
            places=12,
        )
        # Equal scalar weights would average +1 and -1 to zero.
        scalar_cells = _binned_stations(
            tuple(
                replace(
                    item,
                    uncertainty_mm=0.5,
                    residual_covariance_bed_mm2=None,
                )
                for item in weighted
            ),
            FittingPolicy(),
        )
        self.assertAlmostEqual(scalar_cells[0.0][0]["residual"][0], 0.0, places=12)

    def test_observed_stroke_covariance_reaches_candidate_weighting_evidence(self):
        from converter_core.geometry_tensors import Covariance2D
        from converter_core.post_print import (
            AnalysisPolicy,
            FittingPolicy,
            ObservedStroke,
            analyze_residuals,
            fit_candidate,
        )

        profile = synthetic_profile()
        residual = lambda _angle, _point: (0.15, -0.08)
        job = make_job(
            "covariance-training-job",
            "covariance-training-pattern",
            residual=residual,
        )
        observations = tuple(
            replace(
                observation,
                covariance_mm2=Covariance2D(0.0004, 0.00005, 0.0009),
            )
            for observation in observed_for(
                job.strokes,
                residual=residual,
                prefix="covariance-training-observation",
            )
        )
        obs_record = observations[0].as_dict()
        self.assertIn("covariance_mm2", obs_record)
        self.assertEqual(
            ObservedStroke.from_dict(obs_record),
            observations[0],
        )
        package = replace(
            build_example_package(job, profile, residual=residual),
            observed_strokes=observations,
        )
        analysis = analyze_residuals(
            job, package, profile, AnalysisPolicy()
        )
        proposal = fit_candidate((analysis,), profile, FittingPolicy())

        self.assertEqual(
            proposal.covariance_weighted_sample_count,
            len(analysis.samples),
        )
        self.assertEqual(
            proposal.as_dict()["covariance_weighted_sample_count"],
            len(analysis.samples),
        )

    def test_center_offset_candidate_validates_and_requires_explicit_future_review(self):
        from converter_core.post_print import (
            AnalysisPolicy,
            FittingPolicy,
            ValidationPolicy,
            analyze_residuals,
            fit_candidate,
            record_review,
            validate_candidate,
        )

        profile = synthetic_profile()
        before = profile.to_json()
        residual = center_offset_residual(0.8, -0.6)
        training_job = make_job(
            "training-job",
            "training-pattern",
            residual=residual,
        )
        training = analyze_residuals(
            training_job,
            build_example_package(training_job, profile, residual=residual),
            profile,
            AnalysisPolicy(),
        )

        candidate = fit_candidate(
            (training,),
            profile,
            FittingPolicy(),
        )
        self.assertNotEqual(candidate.profile.fingerprint, profile.fingerprint)
        self.assertLess(candidate.training_residual_rms_mm, 0.02)
        self.assertIsNotNone(candidate.mesh_change)
        self.assertGreater(candidate.mesh_change.changed_station_count, 0)
        self.assertGreater(candidate.mesh_change.max_delta_mm, 1.0)

        validation = []
        for pattern_name, offset in (
            ("heldout-east", (4.0, -3.0)),
            ("heldout-west", (-5.0, 2.0)),
        ):
            for repeat_index in range(2):
                job = make_job(
                    f"{pattern_name}-repeat-{repeat_index}",
                    pattern_name,
                    residual=residual,
                )
                data = job.as_dict()
                strokes = pattern_layout(
                    pattern_name,
                    offset=offset,
                    residual=residual,
                )
                data["strokes"] = [stroke.as_dict() for stroke in strokes]
                job = type(job).from_dict(data)
                validation.append(
                    analyze_residuals(
                        job,
                        build_example_package(job, profile, residual=residual),
                        profile,
                        AnalysisPolicy(),
                    )
                )

        report = validate_candidate(
            candidate,
            tuple(validation),
            ValidationPolicy(
                minimum_independent_patterns=2,
                minimum_repeat_groups=2,
                maximum_rms_mm=0.05,
                maximum_max_error_mm=0.10,
                minimum_rms_improvement_fraction=0.90,
                maximum_repeatability_rms_mm=0.02,
            ),
        )

        self.assertTrue(report.passed, report.reasons)
        self.assertLess(report.candidate_rms_mm, 0.02)
        self.assertGreater(report.improvement_fraction, 0.95)
        self.assertEqual(report.missing_strokes, 0)
        self.assertEqual(report.extra_strokes, 0)
        self.assertAlmostEqual(report.repeatability_rms_mm, 0.0, places=12)

        review = record_review(
            candidate,
            report,
            decision="approved",
            reviewer="synthetic-reviewer",
            rationale="Held-out synthetic patterns improved without missing or extra ink.",
            latest_generation=7,
        )
        self.assertEqual(review.decision, "approved")
        self.assertEqual(review.generation, 8)
        self.assertEqual(review.effective_scope, "future_prints_only")
        self.assertFalse(review.activation_performed)
        self.assertEqual(review.applied_to_completed_job_ids, ())
        self.assertEqual(profile.to_json(), before)
        self.assertEqual(candidate.profile.fingerprint, review.profile.fingerprint)

        rejected = record_review(
            candidate,
            report,
            decision="rejected",
            reviewer="synthetic-reviewer",
            rationale="Owner deferred promotion for a repeat print.",
            latest_generation=8,
        )
        self.assertEqual(rejected.decision, "rejected")
        self.assertIsNone(rejected.generation)
        self.assertIsNone(rejected.profile)

    def test_translation_and_rotation_candidates_recover_within_synthetic_tolerances(self):
        from converter_core.post_print import (
            AnalysisPolicy,
            FittingPolicy,
            ValidationPolicy,
            analyze_residuals,
            fit_candidate,
            validate_candidate,
        )

        profile = synthetic_profile()
        cases = (
            ("translation", lambda _angle, _point: (0.45, -0.30)),
            ("rotation", rotate_residual(0.08)),
        )
        for name, residual in cases:
            with self.subTest(name=name):
                training_job = make_job(
                    f"{name}-training",
                    f"{name}-training-pattern",
                    residual=residual,
                )
                training = analyze_residuals(
                    training_job,
                    build_example_package(
                        training_job, profile, residual=residual
                    ),
                    profile,
                    AnalysisPolicy(),
                )
                proposal = fit_candidate((training,), profile, FittingPolicy())
                validation = []
                for pattern_name, offset in (
                    ("heldout-east", (4.0, -3.0)),
                    ("heldout-west", (-5.0, 2.0)),
                ):
                    for repeat_index in range(2):
                        job = make_job(
                            f"{name}-{pattern_name}-{repeat_index}",
                            pattern_name,
                            residual=residual,
                        )
                        data = job.as_dict()
                        data["strokes"] = [
                            stroke.as_dict()
                            for stroke in pattern_layout(
                                pattern_name,
                                offset=offset,
                                residual=residual,
                            )
                        ]
                        job = type(job).from_dict(data)
                        validation.append(
                            analyze_residuals(
                                job,
                                build_example_package(
                                    job, profile, residual=residual
                                ),
                                profile,
                                AnalysisPolicy(),
                            )
                        )
                report = validate_candidate(
                    proposal,
                    validation,
                    ValidationPolicy(
                        minimum_independent_patterns=2,
                        minimum_repeat_groups=2,
                        maximum_rms_mm=0.02,
                        maximum_max_error_mm=0.05,
                        minimum_rms_improvement_fraction=0.98,
                        maximum_repeatability_rms_mm=0.01,
                    ),
                )
                self.assertTrue(report.passed, report.reasons)
                self.assertLessEqual(report.candidate_rms_mm, 0.02)
                self.assertLessEqual(report.candidate.max_mm, 0.05)

    def test_failed_validation_blocks_approval_but_allows_explicit_rejection(self):
        from converter_core.post_print import (
            AnalysisPolicy,
            ApprovalGateError,
            FittingPolicy,
            ValidationPolicy,
            analyze_residuals,
            fit_candidate,
            record_review,
            validate_candidate,
        )

        profile = synthetic_profile()
        residual = lambda _angle, _point: (0.20, -0.10)
        training_job = make_job("train-only", "train-pattern", residual=residual)
        training = analyze_residuals(
            training_job,
            build_example_package(training_job, profile, residual=residual),
            profile,
            AnalysisPolicy(),
        )
        proposal = fit_candidate((training,), profile, FittingPolicy())
        validation_job = make_job(
            "validation-once", "only-validation-pattern", residual=residual
        )
        validation_analysis = analyze_residuals(
            validation_job,
            build_example_package(validation_job, profile, residual=residual),
            profile,
            AnalysisPolicy(),
        )
        report = validate_candidate(
            proposal,
            (validation_analysis,),
            ValidationPolicy(),
        )

        self.assertFalse(report.passed)
        self.assertIn("insufficient_independent_patterns", report.reasons)
        self.assertIn("insufficient_repeatability_evidence", report.reasons)
        with self.assertRaises(ApprovalGateError):
            record_review(
                proposal,
                report,
                decision="approved",
                reviewer="reviewer",
                rationale="Do not permit an unvalidated promotion.",
                latest_generation=3,
            )
        rejected = record_review(
            proposal,
            report,
            decision="rejected",
            reviewer="reviewer",
            rationale="Validation evidence is incomplete.",
            latest_generation=3,
        )
        self.assertEqual(rejected.decision, "rejected")
        self.assertIsNone(rejected.generation)
        self.assertIsNone(rejected.profile)


def synthetic_profile(*, source: str = "post-print synthetic baseline") -> BedCompensationProfile:
    angles = (0.0, 90.0, 180.0, 270.0)
    samples = (
        (-80.0, -80.0),
        (80.0, -80.0),
        (80.0, 80.0),
        (-80.0, 80.0),
        (0.0, 0.0),
    )
    corrections = []
    for angle in angles:
        corrections.append(
            tuple(
                machine_frame_correction(angle, (0.04, -0.03))
                for _point in samples
            )
        )
    return BedCompensationProfile(
        angle_values_deg=angles,
        samples_mm=(samples,) * len(angles),
        corrections_mm=tuple(corrections),
        coverage_radius_mm=120.0,
        source=source,
    )


def example_bed_registration():
    from converter_core.post_print import BedRegistration

    return BedRegistration(
        center_x_mm=0.12,
        center_y_mm=-0.08,
        theta_zero_deg=0.02,
        rms_error_mm=0.03,
        max_error_mm=0.08,
        observation_count=20,
        optical_center_established_before_zero=True,
    )


def example_paper_registration(transform=None):
    from converter_core.post_print import PaperRegistration, RigidTransform2D

    return PaperRegistration(
        paper_to_bed=transform or RigidTransform2D(),
        rms_error_mm=0.02,
        max_error_mm=0.06,
        fiducial_count=4,
        fiducial_ids=("P0", "P1", "P2", "P3"),
    )


def build_example_package(job, profile, *, residual, paper_registration=None):
    from converter_core.post_print import build_inspection_package

    return build_inspection_package(
        job,
        profile,
        inspection_id=f"{job.job_id}-inspection",
        observed_strokes=observed_for(
            job.strokes,
            residual=residual,
            prefix=f"{job.job_id}-observation",
        ),
        captured_at="2026-12-23T15:00:00Z",
        bed_registration=example_bed_registration(),
        paper_registration=paper_registration or example_paper_registration(),
    )


def rotate_residual(angle_deg: float):
    radians = math.radians(angle_deg)
    cosine = math.cos(radians)
    sine = math.sin(radians)

    def residual(_angle, point):
        x_mm, y_mm = point
        return (
            cosine * x_mm - sine * y_mm - x_mm,
            sine * x_mm + cosine * y_mm - y_mm,
        )

    return residual


def center_offset_residual(center_x_mm: float, center_y_mm: float):
    def residual(angle_deg, _point):
        shift_x, shift_y = center_error(angle_deg, center_x_mm, center_y_mm)
        radians = math.radians(-angle_deg)
        cosine = math.cos(radians)
        sine = math.sin(radians)
        return (
            cosine * shift_x - sine * shift_y,
            sine * shift_x + cosine * shift_y,
        )

    return residual


def pattern_layout(pattern_id: str, *, offset=(0.0, 0.0), residual=None, angle_groups=None):
    from converter_core.post_print import ExecutedSample, ExecutedStroke

    residual = residual or (lambda _angle, _point: (0.0, 0.0))
    dx, dy = offset
    groups = angle_groups or {
        0.0: ((-45.0, -45.0), (-15.0, -45.0), (15.0, -15.0)),
        90.0: ((45.0, -45.0), (45.0, -15.0), (15.0, 15.0)),
        180.0: ((45.0, 45.0), (15.0, 45.0), (-15.0, 15.0)),
        270.0: ((-45.0, 45.0), (-45.0, 15.0), (-15.0, -15.0)),
    }
    strokes = []
    for angle, centers in groups.items():
        for group_index, (cx, cy) in enumerate(centers):
            cx += dx
            cy += dy
            samples = []
            for sample_index in range(5):
                along = -6.0 + 3.0 * sample_index
                paper = (cx + along, cy + 0.15 * along)
                bed = paper
                samples.append(
                    ExecutedSample(
                        paper_x_mm=paper[0],
                        paper_y_mm=paper[1],
                        bed_x_mm=bed[0],
                        bed_y_mm=bed[1],
                        bed_angle_deg=angle,
                        controller_a_deg=angle * (4331.97 / 360.0),
                    )
                )
            strokes.append(
                ExecutedStroke(
                    stroke_id=f"{pattern_id}-a{int(angle):03d}-p{group_index}",
                    pattern_id=pattern_id,
                    repeat_group=pattern_id,
                    samples=tuple(samples),
                )
            )
    return tuple(strokes)


def observed_for(strokes, *, residual, prefix: str):
    from converter_core.post_print import ObservedStroke

    observations = []
    for stroke in strokes:
        points = []
        for sample in stroke.samples:
            point = (sample.paper_x_mm, sample.paper_y_mm)
            rx, ry = residual(sample.bed_angle_deg, point)
            points.append((point[0] + rx, point[1] + ry))
        observations.append(
            ObservedStroke(
                observation_id=f"{prefix}-{stroke.stroke_id}",
                points_mm=tuple(points),
                uncertainty_mm=0.01,
                tile_ids=("tile-0",),
            )
        )
    return tuple(observations)


def make_job(job_id: str, pattern_id: str, *, residual):
    from converter_core.post_print import JobManifest, RigidTransform2D

    profile = synthetic_profile()
    strokes = pattern_layout(pattern_id, residual=residual)
    payload = {
        "schema": "xytheta-post-print-job-v1",
        "job_id": job_id,
        "svg_sha256": "1" * 64,
        "gcode_sha256": "2" * 64,
        "converter_version": "test-converter-1",
        "settings_version": "test-settings-1",
        "pinned_profile_schema": profile_schema(),
        "pinned_profile_fingerprint": profile.fingerprint,
        "pinned_profile_sha256": profile_full_sha256(profile),
        "planned_paper_to_bed": RigidTransform2D().as_dict(),
        "strokes": [stroke.as_dict() for stroke in strokes],
    }
    return JobManifest.from_dict(payload)


def profile_schema():
    from converter_core.post_print import profile_record

    return profile_record(synthetic_profile())["schema"]


def profile_full_sha256(profile):
    from converter_core.post_print import profile_record

    return profile_record(profile)["sha256"]


if __name__ == "__main__":
    unittest.main()
