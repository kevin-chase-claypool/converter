"""Synthetic tests for controller-reported execution-trace alignment."""

from __future__ import annotations

from datetime import datetime, timedelta, timezone
import json
import math
from pathlib import Path
import sys
import unittest


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.post_print.execution_trace import (  # noqa: E402
    CONTROLLER_TRACE_SCHEMA,
    EXECUTED_TRAJECTORY_SCHEMA,
    ControllerExecutionTrace,
    ControllerPoseSample,
    ExecutionAlignmentPolicy,
    ExecutionTraceError,
    align_execution_trace,
)
from converter_core.post_print.models import (  # noqa: E402
    ExecutedSample,
    ExecutedStroke,
    JobManifest,
    RigidTransform2D,
)


RATIO = 4331.97
HASH_A = "a" * 64
HASH_B = "b" * 64
BASE = datetime(2026, 12, 25, 20, 0, 0, tzinfo=timezone.utc)


def stamp(seconds: float) -> str:
    return (BASE + timedelta(seconds=seconds)).isoformat().replace("+00:00", "Z")


def make_job(
    angle_groups: list[list[float]],
    *,
    job_id: str = "execution-job",
    planned_controller_a: bool = True,
) -> JobManifest:
    strokes = []
    for stroke_index, angles in enumerate(angle_groups):
        samples = []
        for sample_index, angle in enumerate(angles):
            samples.append(
                ExecutedSample(
                    paper_x_mm=float(sample_index),
                    paper_y_mm=float(stroke_index),
                    bed_x_mm=float(sample_index),
                    bed_y_mm=float(stroke_index),
                    bed_angle_deg=angle,
                    controller_a_deg=(
                        angle * RATIO / 360.0 if planned_controller_a else None
                    ),
                )
            )
        strokes.append(
            ExecutedStroke(
                stroke_id="stroke-%04d" % stroke_index,
                pattern_id="pattern-1",
                repeat_group="group-1",
                samples=tuple(samples),
            )
        )
    return JobManifest(
        job_id=job_id,
        svg_sha256=HASH_A,
        gcode_sha256=HASH_B,
        converter_version="converter-test",
        settings_version="settings-test",
        pinned_profile_schema="theta-bed-compensation-v2",
        pinned_profile_fingerprint="0123456789ab",
        pinned_profile_sha256="c" * 64,
        planned_paper_to_bed=RigidTransform2D(),
        strokes=tuple(strokes),
    )


def make_trace(
    job: JobManifest,
    angles: list[float],
    *,
    times: list[float] | None = None,
    states: list[str] | None = None,
    progress: list[tuple[int, int]] | None = None,
    trace_id: str = "trace-1",
    job_id: str | None = None,
    manifest_sha256: str | None = None,
    gcode_sha256: str | None = None,
    final_job_state: str = "Completed",
    final_controller_state: str = "Idle",
    include_work: bool = True,
    machine_a_offset: float = 1000.0,
) -> ControllerExecutionTrace:
    if times is None:
        times = [float(index) for index in range(len(angles))]
    if states is None:
        states = ["Run"] * max(0, len(angles) - 1) + ["Idle"]
    if progress is None:
        progress = [None] * len(angles)  # type: ignore[list-item]
    samples = []
    for index, angle in enumerate(angles):
        work_a = angle * RATIO / 360.0
        completed, total = (
            (None, None) if progress[index] is None else progress[index]
        )
        samples.append(
            ControllerPoseSample(
                sequence=100 + index,
                captured_at_utc=stamp(times[index]),
                controller_state=states[index],
                machine_x_mm=float(index),
                machine_y_mm=20.0,
                machine_a_deg=work_a + machine_a_offset,
                work_x_mm=float(index) if include_work else None,
                work_y_mm=20.0 if include_work else None,
                work_a_deg=work_a if include_work else None,
                acknowledged_command_index=completed,
                acknowledged_command_count=completed,
                total_command_count=total,
            )
        )
    return ControllerExecutionTrace(
        trace_id=trace_id,
        job_id=job.job_id if job_id is None else job_id,
        job_manifest_sha256=(
            job.manifest_sha256 if manifest_sha256 is None else manifest_sha256
        ),
        job_gcode_sha256=job.gcode_sha256 if gcode_sha256 is None else gcode_sha256,
        started_at_utc=stamp(0),
        ended_at_utc=stamp((times[-1] if times else 0) + 1.0),
        source="synthetic-sender",
        source_version="test-1",
        final_job_state=final_job_state,
        final_controller_state=final_controller_state,
        samples=tuple(samples),
    )


class ControllerTraceRecordTests(unittest.TestCase):
    def test_trace_round_trip_is_deterministic_and_hash_stable(self):
        job = make_job([[0.0, 12.5, 25.0]])
        trace = make_trace(job, [0.0, 12.5, 25.0])
        restored = ControllerExecutionTrace.from_json(trace.to_json())
        self.assertEqual(restored, trace)
        self.assertEqual(restored.sha256, trace.sha256)
        self.assertEqual(trace.as_dict()["schema"], CONTROLLER_TRACE_SCHEMA)
        self.assertEqual(trace.samples[0].timestamp, BASE)
        self.assertAlmostEqual(trace.duration_seconds, 2.0)

    def test_sender_camel_case_artifact_adapts_without_manifest_hash(self):
        job = make_job([[0.0, 15.0]])
        artifact = {
            "schema": "converter-v2-job-execution-trace-v1",
            "jobId": job.job_id,
            "programSha256": job.gcode_sha256,
            "profileId": "profile-test",
            "jobRevisionAtStart": 1,
            "jobRevisionAtFinish": 1,
            "startedAt": stamp(0),
            "finishedAt": stamp(3),
            "finalJobState": "Completed",
            "sourceMode": "sender-controller-probe",
            "recorderPollIntervalMs": 50,
            "controllerProbePollIntervalMs": 100,
            "maximumSamples": 100,
            "truncated": False,
            "droppedSamples": 0,
            "finalized": True,
            "authority": {},
            "samples": [
                {
                    "sequence": 1,
                    "capturedAt": stamp(0),
                    "controllerState": "Run",
                    "machinePosition": {
                        "x": 0.0,
                        "y": 0.0,
                        "a": 0.0,
                    },
                    "workPosition": {"x": 0.0, "y": 0.0, "a": 0.0},
                    "acknowledgedCommandCount": 1,
                    "acknowledgedCommandIndex": 1,
                    "totalCommands": 2,
                },
                {
                    "sequence": 2,
                    "capturedAt": stamp(2),
                    "controllerState": "Idle",
                    "machinePosition": {
                        "x": 1.0,
                        "y": 0.0,
                        "a": RATIO / 24.0,
                    },
                    "workPosition": {
                        "x": 1.0,
                        "y": 0.0,
                        "a": RATIO / 24.0,
                    },
                    "acknowledgedCommandCount": 2,
                    "acknowledgedCommandIndex": 2,
                    "totalCommands": 2,
                },
            ],
        }
        digest = "b" * 64
        trace = ControllerExecutionTrace.from_sender_artifact(
            {"artifact": artifact, "sha256": digest}
        )
        self.assertIsNone(trace.job_manifest_sha256)
        self.assertEqual(trace.source_artifact_sha256, digest)
        self.assertEqual(trace.job_revision_at_start, 1)
        self.assertEqual(trace.job_revision_at_finish, 1)
        self.assertEqual(trace.final_controller_state, "Idle")
        self.assertEqual(
            trace.samples[1].acknowledged_command_count,
            2,
        )
        trajectory = align_execution_trace(job, trace)
        self.assertEqual(trajectory.job_manifest_sha256, job.manifest_sha256)

    def test_nonmonotonic_timestamp_and_duplicate_sequence_are_rejected(self):
        job = make_job([[0.0, 10.0]])
        with self.assertRaisesRegex(ExecutionTraceError, "nondecreasing"):
            make_trace(job, [0.0, 10.0], times=[0.0, -0.1])
        trace = make_trace(job, [0.0, 10.0])
        data = trace.as_dict()
        data["samples"][1]["sequence"] = data["samples"][0]["sequence"]
        with self.assertRaisesRegex(ExecutionTraceError, "strictly increasing"):
            ControllerExecutionTrace.from_dict(data)

    def test_sample_rejects_bad_progress_and_timezone(self):
        with self.assertRaisesRegex(ExecutionTraceError, "timezone"):
            ControllerPoseSample(
                sequence=1,
                captured_at_utc="2026-12-25T20:00:00",
                controller_state="Run",
                machine_x_mm=0,
                machine_y_mm=0,
                machine_a_deg=0,
            )
        with self.assertRaisesRegex(ExecutionTraceError, "exceed"):
            ControllerPoseSample(
                sequence=1,
                captured_at_utc=stamp(0),
                controller_state="Run",
                machine_x_mm=0,
                machine_y_mm=0,
                machine_a_deg=0,
                acknowledged_command_count=11,
                total_command_count=10,
            )


class ExecutionAlignmentTests(unittest.TestCase):
    def test_exact_monotonic_trace_aligns_and_keeps_authority_boundaries(self):
        angles = [0.0, 15.0, 30.0, 45.0, 60.0, 45.0, 30.0, 15.0, 0.0]
        job = make_job([angles])
        trace = make_trace(job, angles)
        trajectory = align_execution_trace(job, trace)
        self.assertEqual(len(trajectory.samples), len(angles))
        self.assertEqual(trajectory.summary.unique_trace_samples_used, len(angles))
        self.assertEqual(trajectory.summary.ambiguous_sample_count, 0)
        self.assertTrue(trajectory.summary.usable_for_angle_attribution)
        self.assertAlmostEqual(trajectory.summary.maximum_absolute_angle_delta_deg, 0.0)
        self.assertEqual(
            [sample.controller_trace_sequence for sample in trajectory.samples],
            [sample.sequence for sample in trace.samples],
        )
        self.assertTrue(trajectory.controller_reported_only)
        self.assertFalse(trajectory.physical_angle_truth)
        self.assertFalse(trajectory.independent_measurement)
        self.assertFalse(trajectory.authorizes_mesh_update)
        self.assertFalse(trajectory.changes_gcode)
        self.assertEqual(trajectory.job_manifest_sha256, job.manifest_sha256)
        self.assertEqual(trajectory.trace_sha256, trace.sha256)
        document = json.loads(trajectory.to_json())
        self.assertEqual(document["schema"], EXECUTED_TRAJECTORY_SCHEMA)
        self.assertEqual(len(document["samples"]), len(angles))

    def test_sender_trace_without_manifest_hash_binds_by_job_and_gcode(self):
        job = make_job([[0.0, 10.0, 20.0]])
        trace = make_trace(job, [0.0, 10.0, 20.0])
        unbound = ControllerExecutionTrace.from_dict(
            {**trace.as_dict(), "job_manifest_sha256": None}
        )
        trajectory = align_execution_trace(job, unbound)
        self.assertEqual(trajectory.job_manifest_sha256, job.manifest_sha256)
        self.assertEqual(trajectory.job_id, job.job_id)
        self.assertEqual(trajectory.samples[0].controller_trace_sequence, 100)

    def test_wrap_and_multiple_turns_are_aligned_without_modulo_loss(self):
        angles = [300.0, 330.0, 360.0, 390.0, 420.0, 450.0, 480.0, 510.0]
        job = make_job([angles], planned_controller_a=False)
        trace = make_trace(job, angles)
        trajectory = align_execution_trace(job, trace)
        self.assertEqual(trajectory.summary.ambiguous_sample_count, 0)
        self.assertAlmostEqual(trajectory.summary.maximum_absolute_angle_delta_deg, 0.0)
        self.assertEqual(
            [round(sample.planned_bed_angle_unwrapped_deg, 6) for sample in trajectory.samples],
            angles,
        )
        self.assertEqual(
            [round(sample.controller_bed_angle_unwrapped_deg, 6) for sample in trajectory.samples],
            angles,
        )

    def test_dropped_status_samples_are_interpolated_between_reports_and_flagged(self):
        planned = [0.0, 10.0, 20.0, 30.0, 40.0, 50.0, 60.0, 70.0, 80.0]
        job = make_job([planned])
        trace = make_trace(
            job,
            [0.0, 20.0, 40.0, 60.0, 80.0],
            times=[0.0, 2.0, 4.0, 6.0, 8.0],
        )
        trajectory = align_execution_trace(job, trace)
        self.assertEqual(trajectory.summary.unique_trace_samples_used, 5)
        self.assertEqual(trajectory.summary.reused_trace_sample_count, 4)
        self.assertEqual(trajectory.summary.maximum_planned_samples_per_trace_sample, 2)
        interpolated = [
            sample for sample in trajectory.samples if sample.controller_angle_is_interpolated
        ]
        self.assertEqual(len(interpolated), 4)
        self.assertAlmostEqual(trajectory.summary.maximum_absolute_angle_delta_deg, 0.0)
        for sample in interpolated:
            self.assertAlmostEqual(sample.controller_interpolation_fraction, 0.5)
            self.assertIsNotNone(sample.controller_next_trace_sequence)
        # The status stream does not prove whether motion between reports was linear.
        self.assertTrue(all(sample.alignment_ambiguous for sample in interpolated))
        self.assertFalse(trajectory.summary.usable_for_angle_attribution)
        self.assertEqual(
            trajectory.summary.interpolated_angle_sample_count,
            len(interpolated),
        )
        self.assertAlmostEqual(
            trajectory.summary.interpolated_angle_sample_fraction,
            len(interpolated) / len(planned),
        )
        self.assertEqual(
            trajectory.summary.reason_if_unusable,
            "ambiguous_controller_sequence_alignment",
        )

    def test_constant_angle_pause_is_reported_as_time_ambiguous(self):
        job = make_job([[30.0, 30.0, 30.0, 30.0, 30.0, 30.0]])
        trace = make_trace(job, [30.0] * 6)
        trajectory = align_execution_trace(job, trace)
        self.assertEqual(trajectory.summary.ambiguous_sample_count, 6)
        self.assertFalse(trajectory.summary.usable_for_angle_attribution)
        self.assertGreater(trajectory.summary.confidence_minimum, 0.0)

    def test_progress_anchors_disambiguate_repeated_angle_pattern(self):
        angles = [0.0, 10.0, 0.0, 10.0, 0.0, 10.0, 0.0, 10.0]
        job = make_job([angles])
        progress = [
            (index * 10, 70) for index in range(len(angles))
        ]
        trace = make_trace(job, angles, progress=progress)
        trajectory = align_execution_trace(job, trace)
        self.assertTrue(trajectory.summary.usable_for_angle_attribution)
        self.assertEqual(trajectory.summary.ambiguous_sample_count, 0)
        self.assertAlmostEqual(trajectory.summary.maximum_absolute_angle_delta_deg, 0.0)

    def test_pause_resume_samples_participate_in_alignment(self):
        angles = [0.0, 10.0, 20.0, 30.0, 40.0]
        job = make_job([angles])
        trace = make_trace(
            job,
            [0.0, 5.0, 10.0, 10.0, 20.0, 30.0, 40.0],
            times=[0.0, 0.2, 0.4, 0.6, 1.0, 1.4, 1.8],
            states=["Run", "Run", "Hold", "Hold", "Run", "Run", "Idle"],
        )
        trajectory = align_execution_trace(job, trace)
        self.assertEqual(trajectory.summary.paused_trace_sample_count, 2)
        self.assertTrue(trajectory.summary.usable_for_angle_attribution)
        self.assertLess(
            trajectory.summary.maximum_absolute_angle_delta_deg,
            0.001,
        )

    def test_wrong_identity_incomplete_job_and_nonmatching_angle_are_rejected(self):
        job = make_job([[0.0, 15.0, 30.0]])
        trace = make_trace(job, [0.0, 15.0, 30.0])
        with self.assertRaisesRegex(ExecutionTraceError, "job ID"):
            align_execution_trace(job, make_trace(job, [0.0, 15.0, 30.0], job_id="other"))
        with self.assertRaisesRegex(ExecutionTraceError, "manifest hash"):
            align_execution_trace(
                job,
                make_trace(job, [0.0, 15.0, 30.0], manifest_sha256="d" * 64),
            )
        with self.assertRaisesRegex(ExecutionTraceError, "G-code hash"):
            align_execution_trace(
                job,
                make_trace(job, [0.0, 15.0, 30.0], gcode_sha256="d" * 64),
            )
        with self.assertRaisesRegex(ExecutionTraceError, "Completed"):
            align_execution_trace(
                job,
                make_trace(job, [0.0, 15.0, 30.0], final_job_state="Interrupted"),
            )
        with self.assertRaisesRegex(ExecutionTraceError, "Idle"):
            align_execution_trace(
                job,
                make_trace(job, [0.0, 15.0, 30.0], final_controller_state="Run"),
            )
        with self.assertRaisesRegex(ExecutionTraceError, "cannot align"):
            align_execution_trace(job, make_trace(job, [90.0, 105.0, 120.0]))

    def test_machine_axis_fallback_is_explicit(self):
        angles = [0.0, 10.0, 20.0, 30.0]
        job = make_job([angles])
        trace = make_trace(
            job,
            [360.0, 370.0, 380.0, 390.0],
            include_work=False,
            machine_a_offset=0.0,
        )
        policy = ExecutionAlignmentPolicy(
            controller_axis="work_then_machine",
        )
        trajectory = align_execution_trace(job, trace, policy)
        self.assertTrue(
            all(sample.controller_axis == "machine" for sample in trajectory.samples)
        )
        self.assertAlmostEqual(trajectory.summary.maximum_absolute_angle_delta_deg, 0.0)
        self.assertEqual(
            round(trajectory.samples[0].controller_bed_angle_deg, 6),
            0.0,
        )

    def test_metrics_include_nonzero_controller_offset(self):
        job = make_job([[0.0, 10.0, 20.0, 30.0, 40.0]])
        trace = make_trace(job, [0.5, 10.5, 20.5, 30.5, 40.5])
        trajectory = align_execution_trace(job, trace)
        self.assertAlmostEqual(trajectory.summary.mean_absolute_angle_delta_deg, 0.5)
        self.assertAlmostEqual(trajectory.summary.rms_angle_delta_deg, 0.5)
        self.assertAlmostEqual(
            trajectory.summary.maximum_absolute_angle_delta_deg, 0.5
        )
        self.assertAlmostEqual(trajectory.samples[2].angle_delta_deg, 0.5)

    def test_multiple_strokes_keep_ids_order_and_sample_indices(self):
        angles = [0.0, 12.0, 24.0, 36.0, 48.0, 60.0]
        job = make_job([angles[:3], angles[3:]])
        trajectory = align_execution_trace(job, make_trace(job, angles))
        self.assertEqual(
            [(sample.stroke_id, sample.sample_index) for sample in trajectory.samples],
            [
                ("stroke-0000", 0),
                ("stroke-0000", 1),
                ("stroke-0000", 2),
                ("stroke-0001", 0),
                ("stroke-0001", 1),
                ("stroke-0001", 2),
            ],
        )
        self.assertTrue(trajectory.summary.usable_for_angle_attribution)

    def test_large_sequence_downsampling_is_flagged_as_review_required(self):
        angles = [float(index * 10) for index in range(12)]
        job = make_job([angles])
        trace = make_trace(job, angles)
        policy = ExecutionAlignmentPolicy(maximum_alignment_points=8)
        trajectory = align_execution_trace(job, trace, policy)
        self.assertTrue(trajectory.summary.alignment_downsampled)
        self.assertFalse(trajectory.summary.usable_for_angle_attribution)
        self.assertEqual(
            trajectory.summary.reason_if_unusable,
            "alignment_downsampled_requires_review",
        )


if __name__ == "__main__":
    unittest.main()
