"""Synthetic operator workflow and durable generation-store tests."""

from __future__ import annotations

from dataclasses import replace
import json
from pathlib import Path
import sys
import tempfile
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.post_print.store import (
    WorkflowStore,
    WorkflowStoreConflict,
)
from converter_core.post_print.workflow import (
    PrintCompletionEvidence,
    SyntheticWorkflowAdapter,
    WorkflowCoordinator,
    WorkflowError,
    WorkflowSnapshot,
    WorkflowState,
    analysis_completed,
    approve_validated_mesh,
    choose_create_and_apply,
    print_completed,
    start_workflow,
    validation_completed,
)


FP0 = "000000000000"
FP1 = "111111111111"
SHA0 = "0" * 64
GOOD_COMPLETION = PrintCompletionEvidence(
    normal_program_end=True,
    sender_drained=True,
    controller_idle=True,
    pen_end_print_park_confirmed=True,
)


def new_store(path=":memory:") -> WorkflowStore:
    store = WorkflowStore(path)
    store.ensure_initial_generation(
        generation=0,
        profile_fingerprint=FP0,
        profile_sha256=SHA0,
    )
    return store


def offer(coordinator: WorkflowCoordinator, job_id: str) -> WorkflowSnapshot:
    coordinator.register_job(job_id)
    return coordinator.complete_print(job_id, GOOD_COMPLETION)


class WorkflowStateTests(unittest.TestCase):
    def test_prompt_requires_every_safe_completion_condition(self):
        snapshot = start_workflow(
            transaction_id="tx",
            job_id="job",
            pinned_generation=0,
            pinned_fingerprint=FP0,
            pinned_sha256=SHA0,
        )
        for field in (
            "normal_program_end",
            "sender_drained",
            "controller_idle",
            "pen_end_print_park_confirmed",
        ):
            evidence = replace(GOOD_COMPLETION, **{field: False})
            with self.subTest(field=field):
                with self.assertRaisesRegex(WorkflowError, "safe normal"):
                    print_completed(snapshot, evidence)
        for field in ("controller_alarm", "program_aborted"):
            evidence = replace(GOOD_COMPLETION, **{field: True})
            with self.assertRaises(WorkflowError):
                print_completed(snapshot, evidence)

        offered = print_completed(snapshot, GOOD_COMPLETION)
        self.assertEqual(offered.state, WorkflowState.OFFERED)
        self.assertEqual(offered.revision, 1)

    def test_validation_failure_and_retry_are_deterministic(self):
        snapshot = start_workflow(
            transaction_id="tx",
            job_id="job",
            pinned_generation=0,
            pinned_fingerprint=FP0,
            pinned_sha256=SHA0,
        )
        snapshot = print_completed(snapshot, GOOD_COMPLETION)
        snapshot = choose_create_and_apply(snapshot)
        snapshot = analysis_completed(
            replace(snapshot, state=WorkflowState.ANALYZING),
            ok=True,
            candidate_fingerprint=FP1,
            candidate_sha256="a" * 64,
            candidate_profile_json='{"schema":"theta-bed-compensation-v2"}',
        )
        failed = validation_completed(
            snapshot,
            passed=False,
            reasons=("candidate_rms_gate",),
        )
        self.assertEqual(failed.state, WorkflowState.FAILED)
        self.assertFalse(failed.validation_passed)
        self.assertEqual(failed.validation_reasons, ("candidate_rms_gate",))
        self.assertIsNone(failed.output_generation)


class WorkflowCoordinatorTests(unittest.TestCase):
    def setUp(self):
        self.store = new_store()
        self.addCleanup(self.store.close)

    def test_declining_keeps_current_and_does_not_scan(self):
        adapter = SyntheticWorkflowAdapter(calls=[])
        coordinator = WorkflowCoordinator(self.store, adapter)

        offered = offer(coordinator, "paint-1")
        self.assertEqual(offered.state, WorkflowState.OFFERED)
        self.assertEqual(adapter.calls, [])

        kept = coordinator.keep_current("paint-1")
        self.assertEqual(kept.state, WorkflowState.KEPT_CURRENT)
        self.assertEqual(adapter.calls, [])
        self.assertEqual(self.store.current_generation().generation, 0)
        self.assertEqual(
            [item.generation for item in self.store.approved_generations()],
            [0],
        )
        self.assertTrue(self.store.get_job("paint-1").resolved)
        self.assertEqual(self.store.list_unresolved_jobs(), ())

    def test_accepted_validated_candidate_activates_n_plus_one_for_new_jobs(self):
        adapter = SyntheticWorkflowAdapter(calls=[])
        coordinator = WorkflowCoordinator(self.store, adapter)
        offered = offer(coordinator, "paint-1")

        awaiting = coordinator.accept_recalibration("paint-1")
        self.assertEqual(awaiting.state, WorkflowState.AWAITING_APPROVAL)
        self.assertIsNotNone(awaiting.candidate_change_json)
        self.assertEqual(self.store.current_generation().generation, 0)
        self.assertEqual(adapter.calls, ["scan", "sync", "analyze", "validate"])
        active = coordinator.approve_validated_mesh("paint-1")
        self.assertEqual(active.state, WorkflowState.ACTIVE_FOR_FUTURE_PRINTS)
        self.assertEqual(active.output_generation, 1)
        self.assertEqual(adapter.calls, ["scan", "sync", "analyze", "validate"])
        self.assertEqual(self.store.current_generation().generation, 1)
        self.assertEqual(
            self.store.current_generation().profile_fingerprint,
            adapter.candidate_fingerprint,
        )
        self.assertTrue(active.activation_attempted)
        self.assertTrue(self.store.get_job("paint-1").resolved)

        old = self.store.get_job("paint-1")
        self.assertEqual(old.generation, 0)
        self.assertTrue(
            self.store.verify_job_pin(
                "paint-1",
                generation=1,
                profile_fingerprint=FP1,
                profile_sha256="a" * 64,
            )
            is False
        )
        self.assertTrue(
            self.store.verify_job_pin(
                "paint-1",
                generation=0,
                profile_fingerprint=FP0,
                profile_sha256=SHA0,
            )
        )

        fresh = self.store.pin_job("paint-2")
        self.assertEqual(fresh.generation, 1)
        self.assertEqual(fresh.profile_fingerprint, adapter.candidate_fingerprint)
        self.assertEqual(
            coordinator.register_job("paint-2").pinned_generation,
            1,
        )
        with self.assertRaises(WorkflowStoreConflict):
            self.store.pin_job("paint-1", generation=1)
        self.assertEqual(offered.pinned_generation, 0)

    def test_failed_validation_keeps_old_generation_and_retry_can_promote(self):
        adapter = SyntheticWorkflowAdapter(
            validation_passed=False,
            reasons=("candidate_rms_gate",),
            calls=[],
        )
        coordinator = WorkflowCoordinator(self.store, adapter)
        offer(coordinator, "paint-1")
        failed = coordinator.accept_recalibration("paint-1")

        self.assertEqual(failed.state, WorkflowState.FAILED)
        self.assertEqual(failed.validation_reasons, ("candidate_rms_gate",))
        self.assertEqual(self.store.current_generation().generation, 0)
        self.assertEqual(len(self.store.approved_generations()), 1)
        self.assertFalse(self.store.get_job("paint-1").resolved)

        adapter.validation_passed = True
        adapter.reasons = ()
        awaiting = coordinator.retry("paint-1")
        self.assertEqual(awaiting.state, WorkflowState.AWAITING_APPROVAL)
        promoted = coordinator.approve_validated_mesh("paint-1")
        self.assertEqual(promoted.state, WorkflowState.ACTIVE_FOR_FUTURE_PRINTS)
        self.assertEqual(promoted.retry_count, 1)
        self.assertEqual(self.store.current_generation().generation, 1)
        self.assertEqual(
            adapter.calls,
            ["scan", "sync", "analyze", "validate"]
            + ["scan", "sync", "analyze", "validate"],
        )

    def test_validated_candidate_shows_change_before_explicit_apply_or_keep(self):
        adapter = SyntheticWorkflowAdapter(calls=[])
        coordinator = WorkflowCoordinator(self.store, adapter)
        offer(coordinator, "paint-1")

        awaiting = coordinator.accept_recalibration("paint-1")
        self.assertEqual(awaiting.state, WorkflowState.AWAITING_APPROVAL)
        self.assertIsNotNone(awaiting.candidate_change_json)
        change = json.loads(awaiting.candidate_change_json)
        self.assertGreater(change["mean_delta_mm"], 0.0)
        self.assertGreater(change["max_delta_mm"], 0.0)
        self.assertEqual(self.store.current_generation().generation, 0)

        kept = coordinator.keep_current("paint-1")
        self.assertEqual(kept.state, WorkflowState.KEPT_CURRENT)
        self.assertEqual(self.store.current_generation().generation, 0)
        self.assertTrue(self.store.get_job("paint-1").resolved)

    def test_adapter_exception_is_durable_failure_and_cancel_resolves_job(self):
        adapter = SyntheticWorkflowAdapter(calls=[], raise_on="scan")
        coordinator = WorkflowCoordinator(self.store, adapter)
        offer(coordinator, "paint-1")

        failed = coordinator.accept_recalibration("paint-1")
        self.assertEqual(failed.state, WorkflowState.FAILED)
        self.assertIn("RuntimeError", failed.last_error or "")
        self.assertEqual(self.store.current_generation().generation, 0)
        self.assertEqual(self.store.list_unresolved_jobs()[0].job_id, "paint-1")

        kept = coordinator.cancel_and_keep_current("paint-1")
        self.assertEqual(kept.state, WorkflowState.CANCELED)
        self.assertEqual(kept.output_generation, None)
        self.assertTrue(self.store.get_job("paint-1").resolved)
        self.assertEqual(self.store.current_generation().generation, 0)

    def test_insufficient_analysis_never_increments_generation(self):
        adapter = SyntheticWorkflowAdapter(analysis_ok=False, calls=[])
        coordinator = WorkflowCoordinator(self.store, adapter)
        offer(coordinator, "paint-1")
        failed = coordinator.accept_recalibration("paint-1")
        self.assertEqual(failed.state, WorkflowState.FAILED)
        self.assertIn("insufficient evidence", failed.last_error or "")
        self.assertEqual(adapter.calls, ["scan", "sync", "analyze"])
        self.assertEqual(self.store.current_generation().generation, 0)
        self.assertEqual(len(self.store.approved_generations()), 1)

    def test_restart_during_activation_is_idempotent(self):
        adapter = SyntheticWorkflowAdapter(calls=[])
        coordinator = WorkflowCoordinator(self.store, adapter)
        offer(coordinator, "paint-1")
        base = start_workflow(
            transaction_id="paint-1:post-print",
            job_id="paint-1",
            pinned_generation=0,
            pinned_fingerprint=FP0,
            pinned_sha256=SHA0,
        )
        base = print_completed(base, GOOD_COMPLETION)
        base = choose_create_and_apply(base)
        base = replace(
            base,
            state=WorkflowState.ANALYZING,
            operator_choice="analyze_for_validated_mesh",
        )
        base = analysis_completed(
            base,
            ok=True,
            candidate_fingerprint=FP1,
            candidate_sha256="a" * 64,
            candidate_profile_json='{"candidate":true}',
        )
        base = validation_completed(base, passed=True)
        base = approve_validated_mesh(base)
        self.store.save_transaction(base.as_dict())

        restarted = WorkflowCoordinator(self.store, adapter)
        active = restarted.resume("paint-1")
        self.assertEqual(active.state, WorkflowState.ACTIVE_FOR_FUTURE_PRINTS)
        self.assertEqual(active.output_generation, 1)
        self.assertEqual(adapter.calls, [])

        generation = self.store.activate_validated(
            transaction_id=active.transaction_id,
            job_id="paint-1",
            candidate_fingerprint=FP1,
            candidate_sha256="a" * 64,
            profile_json='{"candidate":true}',
            validation_json="{}",
            baseline_sha256=SHA0,
        )
        self.assertEqual(generation, 1)
        self.assertEqual(restarted.resume("paint-1").output_generation, 1)
        self.assertEqual(len(self.store.approved_generations()), 2)

    def test_stale_snapshot_cannot_overwrite_newer_revision(self):
        offered = offer(WorkflowCoordinator(self.store, SyntheticWorkflowAdapter()), "paint-1")
        newer = self.store.load_transaction(offered.transaction_id)
        stale = dict(newer)
        stale["revision"] = newer["revision"] - 1
        stale["state"] = WorkflowState.WAITING_FOR_COMPLETION.value
        with self.assertRaisesRegex(WorkflowStoreConflict, "stale"):
            self.store.save_transaction(stale)


class GenerationRetentionTests(unittest.TestCase):
    def test_retains_latest_three_and_protects_unresolved_old_job(self):
        store = new_store()
        self.addCleanup(store.close)
        coordinator = WorkflowCoordinator(store, SyntheticWorkflowAdapter())

        for index in range(1, 4):
            job_id = "promote-%d" % index
            offer(coordinator, job_id)
            awaiting = coordinator.accept_recalibration(job_id)
            self.assertEqual(awaiting.state, WorkflowState.AWAITING_APPROVAL)
            active = coordinator.approve_validated_mesh(job_id)
            self.assertEqual(active.output_generation, index)

        self.assertEqual(store.current_generation().generation, 3)
        self.assertEqual(
            [item.generation for item in store.approved_generations()],
            [3, 2, 1],
        )

        protected = store.pin_job("unresolved-old", generation=1)
        self.assertFalse(protected.resolved)
        offer(coordinator, "promote-4")
        coordinator.accept_recalibration("promote-4")
        active = coordinator.approve_validated_mesh("promote-4")
        self.assertEqual(active.output_generation, 4)
        self.assertEqual(
            [item.generation for item in store.approved_generations()],
            [4, 3, 2, 1],
        )

        store.mark_job_resolved("unresolved-old")
        removed = store.prune_generations()
        self.assertEqual(removed, (1,))
        self.assertEqual(
            [item.generation for item in store.approved_generations()],
            [4, 3, 2],
        )
        self.assertEqual(store.current_generation().generation, 4)

    def test_file_store_survives_reopen(self):
        directory = tempfile.TemporaryDirectory(prefix="xytheta-workflow-")
        self.addCleanup(directory.cleanup)
        path = Path(directory.name) / "workflow.sqlite3"
        store = new_store(path)
        coordinator = WorkflowCoordinator(store, SyntheticWorkflowAdapter())
        offer(coordinator, "paint-1")
        coordinator.accept_recalibration("paint-1")
        active = coordinator.approve_validated_mesh("paint-1")
        self.assertEqual(active.output_generation, 1)
        store.close()

        reopened = WorkflowStore(path)
        self.addCleanup(reopened.close)
        self.assertEqual(reopened.current_generation().generation, 1)
        self.assertEqual(reopened.get_job("paint-1").generation, 0)
        self.assertTrue(reopened.get_job("paint-1").resolved)
        self.assertEqual(
            reopened.load_transaction("paint-1:post-print")["state"],
            WorkflowState.ACTIVE_FOR_FUTURE_PRINTS.value,
        )


if __name__ == "__main__":
    unittest.main()
