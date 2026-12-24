"""End-to-end synthetic acceptance for the operator-calibration workflow."""

from __future__ import annotations

import json
from pathlib import Path
import sys
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.bed_compensation import BedCompensationProfile
from converter_core.post_print import (
    AnalysisPolicy,
    FittingPolicy,
    PrintCompletionEvidence,
    StageOutcome,
    ValidationPolicy,
    WorkflowCoordinator,
    WorkflowState,
    WorkflowStore,
    ValidationOutcome,
    analyze_residuals,
    fit_candidate,
    profile_record,
    validate_candidate,
)
from converter_core.post_print.workflow import AnalysisOutcome
from software.tests import test_post_print_adjustment as fixtures


class _RealSyntheticAnalysisAdapter:
    """Workflow adapter backed by the real residual/fit/validation modules."""

    def __init__(self, baseline_profile: BedCompensationProfile, proposal, report):
        self.baseline_profile = baseline_profile
        self.proposal = proposal
        self.report = report
        self.calls = []

    def scan(self, _snapshot):
        self.calls.append("scan")
        return StageOutcome(True, "synthetic camera package")

    def sync(self, _snapshot):
        self.calls.append("sync")
        return StageOutcome(True, "synthetic Windows transfer")

    def analyze(self, _snapshot):
        self.calls.append("analyze")
        return AnalysisOutcome(
            True,
            self.proposal.fingerprint,
            self.proposal.candidate_sha256,
            self.proposal.profile.to_json(),
            "candidate fitted from synthetic held-out data",
            json.dumps(
                self.proposal.mesh_change.as_dict(), sort_keys=True
            ),
        )

    def validate(self, _snapshot, _analysis):
        self.calls.append("validate")
        self.assert_report_unchanged()
        return ValidationOutcome(
            self.report.passed,
            self.report.reasons,
            json.dumps(self.report.as_dict(), sort_keys=True),
        )

    def assert_report_unchanged(self):
        if not self.report.passed:
            raise AssertionError("synthetic acceptance fixture must validate")


class SyntheticOperatorPipelineTests(unittest.TestCase):
    def test_accept_runs_real_candidate_pipeline_and_promotes_only_future_job(self):
        baseline = fixtures.synthetic_profile()
        residual = fixtures.center_offset_residual(0.8, -0.6)
        training_job = fixtures.make_job(
            "train-job", "train-pattern", residual=residual
        )
        training = analyze_residuals(
            training_job,
            fixtures.build_example_package(
                training_job, baseline, residual=residual
            ),
            baseline,
            AnalysisPolicy(),
        )
        proposal = fit_candidate((training,), baseline, FittingPolicy())

        validation = []
        for pattern_name, offset in (
            ("heldout-east", (4.0, -3.0)),
            ("heldout-west", (-5.0, 2.0)),
        ):
            for repeat_index in range(2):
                job = fixtures.make_job(
                    f"{pattern_name}-{repeat_index}",
                    pattern_name,
                    residual=residual,
                )
                data = job.as_dict()
                data["strokes"] = [
                    stroke.as_dict()
                    for stroke in fixtures.pattern_layout(
                        pattern_name, offset=offset, residual=residual
                    )
                ]
                job = type(job).from_dict(data)
                validation.append(
                    analyze_residuals(
                        job,
                        fixtures.build_example_package(
                            job, baseline, residual=residual
                        ),
                        baseline,
                        AnalysisPolicy(),
                    )
                )
        report = validate_candidate(
            proposal,
            validation,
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

        baseline_record = profile_record(baseline)
        store = WorkflowStore(":memory:")
        self.addCleanup(store.close)
        store.ensure_initial_generation(
            generation=7,
            profile_fingerprint=baseline.fingerprint,
            profile_sha256=baseline_record["sha256"],
            profile_json=baseline.to_json(),
        )
        adapter = _RealSyntheticAnalysisAdapter(baseline, proposal, report)
        coordinator = WorkflowCoordinator(store, adapter)

        coordinator.register_job("train-job")
        offered = coordinator.complete_print(
            "train-job",
            PrintCompletionEvidence(
                normal_program_end=True,
                sender_drained=True,
                controller_idle=True,
                pen_end_print_park_confirmed=True,
            ),
        )
        self.assertEqual(offered.state, WorkflowState.OFFERED)
        self.assertEqual(adapter.calls, [])

        awaiting = coordinator.accept_recalibration("train-job")
        self.assertEqual(awaiting.state, WorkflowState.AWAITING_APPROVAL)
        self.assertIsNotNone(awaiting.candidate_change_json)
        self.assertEqual(store.current_generation().generation, 7)
        active = coordinator.approve_validated_mesh("train-job")
        self.assertEqual(active.state, WorkflowState.ACTIVE_FOR_FUTURE_PRINTS)
        self.assertEqual(active.output_generation, 8)
        self.assertEqual(adapter.calls, ["scan", "sync", "analyze", "validate"])
        self.assertEqual(store.current_generation().generation, 8)
        self.assertEqual(
            store.current_generation().profile_fingerprint,
            proposal.fingerprint,
        )
        self.assertEqual(
            BedCompensationProfile.from_json(
                store.current_generation().profile_json
            ),
            proposal.profile,
        )

        completed = store.get_job("train-job")
        self.assertEqual(completed.generation, 7)
        self.assertTrue(completed.resolved)
        fresh = store.pin_job("fresh-job")
        self.assertEqual(fresh.generation, 8)
        self.assertEqual(fresh.profile_fingerprint, proposal.fingerprint)


if __name__ == "__main__":
    unittest.main()
