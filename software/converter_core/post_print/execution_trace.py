"""Controller-reported execution trace alignment for planned plotter strokes.

This module joins an immutable planned job manifest to timestamped controller
status samples captured by the Sender while the job ran.  The output records
the controller-reported work/machine position associated with each planned
stroke sample.  Controller A is an open-loop motor coordinate: the result is
not an independent physical-angle measurement and carries no mesh or G-code
activation authority.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime, timezone
import json
import math
import statistics
from typing import Any, Iterable

from .models import (
    JobManifest,
    finite,
    require_sha256,
    require_text,
    sha256_canonical,
)
from .provisional_rotation import (
    controller_work_a_to_bed_angle_deg,
    normalize_angle_deg,
    signed_angle_difference_deg,
)


CONTROLLER_TRACE_SCHEMA = "xytheta-controller-execution-trace-v1"
EXECUTED_TRAJECTORY_SCHEMA = "xytheta-controller-executed-trajectory-v1"
DEFAULT_MOTOR_DEG_PER_BED_REV = 4331.97
VALID_COMPLETION_STATES = ("Completed",)


class ExecutionTraceError(ValueError):
    """Raw execution evidence is invalid or cannot be aligned safely."""


def _nonzero(value: Any, name: str) -> float:
    parsed = finite(value, name)
    return 0.0 if parsed == 0.0 else parsed


def _positive(value: Any, name: str) -> float:
    parsed = _nonzero(value, name)
    if parsed <= 0.0:
        raise ExecutionTraceError("%s must be positive" % name)
    return parsed


def _nonnegative(value: Any, name: str) -> float:
    parsed = _nonzero(value, name)
    if parsed < 0.0:
        raise ExecutionTraceError("%s must not be negative" % name)
    return parsed


def _optional_nonnegative(value: Any, name: str) -> float | None:
    return None if value is None else _nonnegative(value, name)


def _optional_integer(value: Any, name: str, minimum: int = 0) -> int | None:
    if value is None:
        return None
    if isinstance(value, bool) or not isinstance(value, int):
        raise ExecutionTraceError("%s must be an integer" % name)
    if value < minimum:
        raise ExecutionTraceError("%s must be at least %d" % (name, minimum))
    return value


def _required_integer(value: Any, name: str, minimum: int = 0) -> int:
    parsed = _optional_integer(value, name, minimum)
    if parsed is None:
        raise ExecutionTraceError("%s is required" % name)
    return parsed


def _parse_timestamp(value: Any, name: str) -> datetime:
    text = require_text(value, name)
    normalized = text[:-1] + "+00:00" if text.endswith("Z") else text
    try:
        parsed = datetime.fromisoformat(normalized)
    except ValueError as error:
        raise ExecutionTraceError("%s must be ISO-8601" % name) from error
    if parsed.tzinfo is None:
        raise ExecutionTraceError("%s must include a timezone" % name)
    return parsed.astimezone(timezone.utc)


def _utc_text(value: datetime) -> str:
    return value.astimezone(timezone.utc).isoformat().replace("+00:00", "Z")


def _point(value: Any, name: str) -> tuple[float, float]:
    if not isinstance(value, (list, tuple)) or len(value) != 2:
        raise ExecutionTraceError("%s must contain two coordinates" % name)
    return _nonzero(value[0], name + " X"), _nonzero(value[1], name + " Y")


@dataclass(frozen=True)
class ControllerPoseSample:
    """One timestamped status snapshot captured while a job was active."""

    sequence: int
    captured_at_utc: str
    controller_state: str
    machine_x_mm: float
    machine_y_mm: float
    machine_a_deg: float
    work_x_mm: float | None = None
    work_y_mm: float | None = None
    work_a_deg: float | None = None
    acknowledged_command_index: int | None = None
    acknowledged_command_count: int | None = None
    total_command_count: int | None = None
    raw_controller_state: str | None = None

    def __post_init__(self):
        object.__setattr__(
            self, "sequence", _required_integer(self.sequence, "sequence")
        )
        timestamp = _parse_timestamp(self.captured_at_utc, "capture time")
        object.__setattr__(self, "captured_at_utc", _utc_text(timestamp))
        object.__setattr__(
            self,
            "controller_state",
            require_text(self.controller_state, "controller state"),
        )
        for name in ("machine_x_mm", "machine_y_mm", "machine_a_deg"):
            object.__setattr__(
                self, name, _nonzero(getattr(self, name), name.replace("_", " "))
            )
        for name in ("work_x_mm", "work_y_mm", "work_a_deg"):
            value = getattr(self, name)
            object.__setattr__(
                self,
                name,
                None if value is None else _nonzero(value, name.replace("_", " ")),
            )
        for name in (
            "acknowledged_command_index",
            "acknowledged_command_count",
            "total_command_count",
        ):
            object.__setattr__(
                self, name, _optional_integer(getattr(self, name), name.replace("_", " "))
            )
        if self.raw_controller_state is not None:
            object.__setattr__(
                self,
                "raw_controller_state",
                require_text(self.raw_controller_state, "raw controller state"),
            )
        if (
            self.acknowledged_command_count is not None
            and self.total_command_count is not None
            and self.acknowledged_command_count > self.total_command_count
        ):
            raise ExecutionTraceError(
                "completed command count cannot exceed total commands"
            )
        if (
            self.acknowledged_command_index is not None
            and self.total_command_count is not None
            and self.acknowledged_command_index > self.total_command_count
        ):
            raise ExecutionTraceError(
                "active command index cannot exceed total commands"
            )

    @property
    def timestamp(self) -> datetime:
        return _parse_timestamp(self.captured_at_utc, "capture time")

    @property
    def progress_fraction(self) -> float | None:
        if self.total_command_count is None or self.total_command_count == 0:
            return None
        completed = (
            self.acknowledged_command_count
            if self.acknowledged_command_count is not None
            else self.acknowledged_command_index
        )
        if completed is None:
            return None
        return max(0.0, min(1.0, completed / self.total_command_count))

    def as_dict(self) -> dict[str, Any]:
        return {
            "sequence": self.sequence,
            "captured_at_utc": self.captured_at_utc,
            "controller_state": self.controller_state,
            "machine_mm": [self.machine_x_mm, self.machine_y_mm],
            "machine_a_deg": self.machine_a_deg,
            "work_mm": (
                None
                if self.work_x_mm is None or self.work_y_mm is None
                else [self.work_x_mm, self.work_y_mm]
            ),
            "work_a_deg": self.work_a_deg,
            "acknowledged_command_index": self.acknowledged_command_index,
            "acknowledged_command_count": self.acknowledged_command_count,
            "total_command_count": self.total_command_count,
            "raw_controller_state": self.raw_controller_state,
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ControllerPoseSample":
        if not isinstance(data, dict):
            raise ExecutionTraceError("controller pose sample must be an object")
        try:
            machine = _point(data["machine_mm"], "machine position")
            work = data.get("work_mm")
            work_point = None if work is None else _point(work, "work position")
            return cls(
                sequence=data["sequence"],
                captured_at_utc=data["captured_at_utc"],
                controller_state=data["controller_state"],
                machine_x_mm=machine[0],
                machine_y_mm=machine[1],
                machine_a_deg=data["machine_a_deg"],
                work_x_mm=None if work_point is None else work_point[0],
                work_y_mm=None if work_point is None else work_point[1],
                work_a_deg=data.get("work_a_deg"),
                acknowledged_command_index=data.get("acknowledged_command_index"),
                acknowledged_command_count=data.get("acknowledged_command_count"),
                total_command_count=data.get("total_command_count"),
                raw_controller_state=data.get("raw_controller_state"),
            )
        except KeyError as error:
            raise ExecutionTraceError(
                "controller pose sample is missing %s" % error.args[0]
            ) from error


@dataclass(frozen=True)
class ControllerExecutionTrace:
    """Durable window of controller status samples bound to one job hash."""

    trace_id: str
    job_id: str
    job_manifest_sha256: str | None
    job_gcode_sha256: str
    started_at_utc: str
    ended_at_utc: str
    source: str
    source_version: str
    final_job_state: str
    final_controller_state: str
    samples: tuple[ControllerPoseSample, ...]
    source_artifact_sha256: str | None = None
    job_revision_at_start: int | None = None
    job_revision_at_finish: int | None = None

    def __post_init__(self):
        object.__setattr__(self, "trace_id", require_text(self.trace_id, "trace ID"))
        object.__setattr__(self, "job_id", require_text(self.job_id, "job ID"))
        if self.job_manifest_sha256 is not None:
            object.__setattr__(
                self,
                "job_manifest_sha256",
                require_sha256(self.job_manifest_sha256, "job manifest"),
            )
        object.__setattr__(
            self, "job_gcode_sha256", require_sha256(self.job_gcode_sha256, "job G-code")
        )
        started = _parse_timestamp(self.started_at_utc, "trace start")
        ended = _parse_timestamp(self.ended_at_utc, "trace end")
        if ended < started:
            raise ExecutionTraceError("trace end cannot precede trace start")
        object.__setattr__(self, "started_at_utc", _utc_text(started))
        object.__setattr__(self, "ended_at_utc", _utc_text(ended))
        object.__setattr__(self, "source", require_text(self.source, "trace source"))
        object.__setattr__(
            self, "source_version", require_text(self.source_version, "source version")
        )
        object.__setattr__(
            self, "final_job_state", require_text(self.final_job_state, "final job state")
        )
        object.__setattr__(
            self,
            "final_controller_state",
            require_text(self.final_controller_state, "final controller state"),
        )
        samples = tuple(self.samples)
        if len(samples) < 2:
            raise ExecutionTraceError("execution trace needs at least two samples")
        if not all(isinstance(sample, ControllerPoseSample) for sample in samples):
            raise ExecutionTraceError(
                "execution trace samples must be ControllerPoseSample records"
            )
        sequences = [sample.sequence for sample in samples]
        if any(second <= first for first, second in zip(sequences, sequences[1:])):
            raise ExecutionTraceError("trace sequences must be strictly increasing")
        timestamps = [sample.timestamp for sample in samples]
        if timestamps[0] < started or timestamps[-1] > ended:
            raise ExecutionTraceError("trace samples must lie inside trace start/end")
        if any(second < first for first, second in zip(timestamps, timestamps[1:])):
            raise ExecutionTraceError("trace timestamps must be nondecreasing")
        object.__setattr__(self, "samples", samples)
        if self.source_artifact_sha256 is not None:
            object.__setattr__(
                self,
                "source_artifact_sha256",
                require_sha256(
                    self.source_artifact_sha256,
                    "source artifact SHA-256",
                ),
            )
        for name in ("job_revision_at_start", "job_revision_at_finish"):
            value = getattr(self, name)
            if value is not None:
                object.__setattr__(
                    self,
                    name,
                    _required_integer(value, name.replace("_", " "), minimum=1),
                )

    @property
    def sha256(self) -> str:
        return sha256_canonical(self.as_dict())

    @property
    def duration_seconds(self) -> float:
        return (self.samples[-1].timestamp - self.samples[0].timestamp).total_seconds()

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": CONTROLLER_TRACE_SCHEMA,
            "trace_id": self.trace_id,
            "job_id": self.job_id,
            "job_manifest_sha256": self.job_manifest_sha256,
            "job_gcode_sha256": self.job_gcode_sha256,
            "started_at_utc": self.started_at_utc,
            "ended_at_utc": self.ended_at_utc,
            "source": self.source,
            "source_version": self.source_version,
            "final_job_state": self.final_job_state,
            "final_controller_state": self.final_controller_state,
            "samples": [sample.as_dict() for sample in self.samples],
            "source_artifact_sha256": self.source_artifact_sha256,
            "job_revision_at_start": self.job_revision_at_start,
            "job_revision_at_finish": self.job_revision_at_finish,
        }

    def to_json(self) -> str:
        return json.dumps(self.as_dict(), indent=2, sort_keys=True, allow_nan=False) + "\n"

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "ControllerExecutionTrace":
        if not isinstance(data, dict):
            raise ExecutionTraceError("controller execution trace must be an object")
        if data.get("schema") != CONTROLLER_TRACE_SCHEMA:
            raise ExecutionTraceError("controller execution trace has unsupported schema")
        try:
            return cls(
                trace_id=data["trace_id"],
                job_id=data["job_id"],
                job_manifest_sha256=data.get("job_manifest_sha256"),
                job_gcode_sha256=data["job_gcode_sha256"],
                started_at_utc=data["started_at_utc"],
                ended_at_utc=data["ended_at_utc"],
                source=data["source"],
                source_version=data["source_version"],
                final_job_state=data["final_job_state"],
                final_controller_state=data["final_controller_state"],
                samples=tuple(
                    ControllerPoseSample.from_dict(item) for item in data["samples"]
                ),
                source_artifact_sha256=data.get("source_artifact_sha256"),
                job_revision_at_start=data.get("job_revision_at_start"),
                job_revision_at_finish=data.get("job_revision_at_finish"),
            )
        except KeyError as error:
            raise ExecutionTraceError(
                "controller execution trace is missing %s" % error.args[0]
            ) from error

    @classmethod
    def from_json(cls, text: str) -> "ControllerExecutionTrace":
        try:
            parsed = json.loads(text)
        except (TypeError, json.JSONDecodeError) as error:
            raise ExecutionTraceError("execution trace is not valid JSON") from error
        return cls.from_dict(parsed)

    @classmethod
    def from_sender_artifact(cls, document: dict[str, Any]) -> "ControllerExecutionTrace":
        """Adapt the authenticated Sender execution-trace response.

        Sender records host-receipt timestamps and optional planner
        acknowledgement progress.  Samples without enough machine coordinates
        for angle alignment are omitted from this normalized trace; the
        original artifact remains identified by ``source_artifact_sha256``.
        """

        if not isinstance(document, dict):
            raise ExecutionTraceError("Sender trace response must be an object")
        wrapper_sha = document.get("sha256")
        artifact = document.get("artifact", document)
        if not isinstance(artifact, dict):
            raise ExecutionTraceError("Sender trace artifact must be an object")
        if artifact.get("schema") != "converter-v2-job-execution-trace-v1":
            raise ExecutionTraceError("Sender execution trace schema is unsupported")

        samples: list[ControllerPoseSample] = []
        for raw in artifact.get("samples", []):
            if not isinstance(raw, dict):
                continue
            machine = raw.get("machinePosition")
            if not isinstance(machine, dict):
                continue
            try:
                machine_x = float(machine["x"])
                machine_y = float(machine["y"])
                machine_a = float(machine["a"])
            except (KeyError, TypeError, ValueError):
                continue
            work = raw.get("workPosition")
            work_x = work_y = work_a = None
            if isinstance(work, dict) and all(
                work.get(axis) is not None for axis in ("x", "y", "a")
            ):
                try:
                    work_x = float(work["x"])
                    work_y = float(work["y"])
                    work_a = float(work["a"])
                except (TypeError, ValueError):
                    work_x = work_y = work_a = None
            state = raw.get("controllerState")
            if isinstance(state, int):
                state = {
                    0: "Unknown",
                    1: "Idle",
                    2: "Run",
                    3: "Hold",
                    4: "Jog",
                    5: "Alarm",
                    6: "Door",
                    7: "Check",
                    8: "Home",
                    9: "Sleep",
                    10: "Tool",
                }.get(state, "Unknown")
            samples.append(
                ControllerPoseSample(
                    sequence=raw.get("sequence"),
                    captured_at_utc=raw.get("capturedAt"),
                    controller_state=state or "Unknown",
                    machine_x_mm=machine_x,
                    machine_y_mm=machine_y,
                    machine_a_deg=machine_a,
                    work_x_mm=work_x,
                    work_y_mm=work_y,
                    work_a_deg=work_a,
                    acknowledged_command_index=raw.get(
                        "acknowledgedCommandIndex",
                        raw.get("commandIndex"),
                    ),
                    acknowledged_command_count=raw.get(
                        "acknowledgedCommandCount",
                        raw.get("completedCommands"),
                    ),
                    total_command_count=raw.get("totalCommands"),
                    raw_controller_state=raw.get("rawControllerState"),
                )
            )
        if len(samples) < 2:
            raise ExecutionTraceError(
                "Sender trace has fewer than two alignable controller samples"
            )
        finished = artifact.get("finishedAt")
        if finished is None:
            finished = samples[-1].captured_at_utc
        final_state = artifact.get("finalJobState")
        if isinstance(final_state, int):
            final_state = str(final_state)
        digest = wrapper_sha or artifact.get("sha256")
        trace_id = (
            "sender-" + str(digest)[:16]
            if digest
            else "%s-r%s" % (
                artifact.get("jobId", "unknown-job"),
                artifact.get("jobRevisionAtStart", 0),
            )
        )
        return cls(
            trace_id=trace_id,
            job_id=artifact.get("jobId"),
            job_manifest_sha256=None,
            job_gcode_sha256=artifact.get("programSha256"),
            started_at_utc=artifact.get("startedAt"),
            ended_at_utc=finished,
            source=artifact.get("sourceMode") or "sender-controller-probe",
            source_version=artifact.get("schema"),
            final_job_state=final_state or "Unknown",
            final_controller_state=samples[-1].controller_state,
            samples=tuple(samples),
            source_artifact_sha256=digest,
            job_revision_at_start=artifact.get("jobRevisionAtStart"),
            job_revision_at_finish=artifact.get("jobRevisionAtFinish"),
        )


@dataclass(frozen=True)
class ExecutionAlignmentPolicy:
    motor_deg_per_bed_rev: float = DEFAULT_MOTOR_DEG_PER_BED_REV
    controller_axis: str = "work"
    maximum_angle_mismatch_deg: float = 15.0
    maximum_alignment_points: int = 800
    trace_skip_penalty_deg: float = 0.05
    progress_weight_deg: float = 12.0
    ambiguity_cost_tolerance_deg: float = 0.25
    ambiguity_time_span_seconds: float = 1.0
    ambiguity_angle_span_deg: float = 1.0
    require_completed_job: bool = True

    def __post_init__(self):
        object.__setattr__(
            self,
            "motor_deg_per_bed_rev",
            _positive(self.motor_deg_per_bed_rev, "motor degrees per bed revision"),
        )
        axis = require_text(self.controller_axis, "controller axis").casefold()
        if axis not in ("work", "machine", "work_then_machine"):
            raise ExecutionTraceError(
                "controller axis must be work, machine or work_then_machine"
            )
        object.__setattr__(self, "controller_axis", axis)
        for name in (
            "maximum_angle_mismatch_deg",
            "trace_skip_penalty_deg",
            "progress_weight_deg",
            "ambiguity_cost_tolerance_deg",
            "ambiguity_time_span_seconds",
            "ambiguity_angle_span_deg",
        ):
            setattr_value = _positive(getattr(self, name), name.replace("_", " "))
            object.__setattr__(self, name, setattr_value)
        maximum = _required_integer(
            self.maximum_alignment_points, "maximum alignment points", minimum=8
        )
        object.__setattr__(self, "maximum_alignment_points", maximum)
        if not isinstance(self.require_completed_job, bool):
            raise ExecutionTraceError("require completed job must be boolean")

    def as_dict(self) -> dict[str, Any]:
        return {
            "motor_deg_per_bed_rev": self.motor_deg_per_bed_rev,
            "controller_axis": self.controller_axis,
            "maximum_angle_mismatch_deg": self.maximum_angle_mismatch_deg,
            "maximum_alignment_points": self.maximum_alignment_points,
            "trace_skip_penalty_deg": self.trace_skip_penalty_deg,
            "progress_weight_deg": self.progress_weight_deg,
            "ambiguity_cost_tolerance_deg": self.ambiguity_cost_tolerance_deg,
            "ambiguity_time_span_seconds": self.ambiguity_time_span_seconds,
            "ambiguity_angle_span_deg": self.ambiguity_angle_span_deg,
            "require_completed_job": self.require_completed_job,
        }


@dataclass(frozen=True)
class ExecutedTraceSample:
    """One planned sample joined to the best monotonic controller status."""

    stroke_id: str
    stroke_index: int
    sample_index: int
    planned_bed_angle_deg: float
    planned_bed_angle_unwrapped_deg: float
    planned_controller_a_deg: float | None
    controller_trace_sequence: int
    controller_next_trace_sequence: int | None
    controller_reported_at_utc: str
    controller_next_reported_at_utc: str | None
    controller_estimated_time_utc: str
    controller_state: str
    controller_next_state: str | None
    controller_axis: str
    controller_a_deg: float
    controller_interpolation_fraction: float
    controller_angle_is_interpolated: bool
    controller_bed_angle_deg: float
    controller_bed_angle_unwrapped_deg: float
    angle_delta_deg: float
    alignment_error_deg: float
    alignment_confidence: float
    alignment_ambiguous: bool
    trace_sample_reused: bool

    def as_dict(self) -> dict[str, Any]:
        return {
            "stroke_id": self.stroke_id,
            "stroke_index": self.stroke_index,
            "sample_index": self.sample_index,
            "planned_bed_angle_deg": self.planned_bed_angle_deg,
            "planned_bed_angle_unwrapped_deg": self.planned_bed_angle_unwrapped_deg,
            "planned_controller_a_deg": self.planned_controller_a_deg,
            "controller_trace_sequence": self.controller_trace_sequence,
            "controller_next_trace_sequence": self.controller_next_trace_sequence,
            "controller_reported_at_utc": self.controller_reported_at_utc,
            "controller_next_reported_at_utc": self.controller_next_reported_at_utc,
            "controller_estimated_time_utc": self.controller_estimated_time_utc,
            "controller_state": self.controller_state,
            "controller_next_state": self.controller_next_state,
            "controller_axis": self.controller_axis,
            "controller_a_deg": self.controller_a_deg,
            "controller_interpolation_fraction": self.controller_interpolation_fraction,
            "controller_angle_is_interpolated": self.controller_angle_is_interpolated,
            "controller_bed_angle_deg": self.controller_bed_angle_deg,
            "controller_bed_angle_unwrapped_deg": self.controller_bed_angle_unwrapped_deg,
            "angle_delta_deg": self.angle_delta_deg,
            "alignment_error_deg": self.alignment_error_deg,
            "alignment_confidence": self.alignment_confidence,
            "alignment_ambiguous": self.alignment_ambiguous,
            "trace_sample_reused": self.trace_sample_reused,
        }


@dataclass(frozen=True)
class ExecutionAlignmentSummary:
    planned_sample_count: int
    trace_sample_count: int
    alignment_downsampled: bool
    unique_trace_samples_used: int
    reused_trace_sample_count: int
    skipped_trace_sample_count: int
    maximum_planned_samples_per_trace_sample: int
    ambiguous_sample_count: int
    interpolated_angle_sample_count: int
    interpolated_angle_sample_fraction: float
    paused_trace_sample_count: int
    mean_absolute_angle_delta_deg: float
    rms_angle_delta_deg: float
    maximum_absolute_angle_delta_deg: float
    confidence_mean: float
    confidence_minimum: float
    elapsed_seconds: float
    usable_for_angle_attribution: bool
    reason_if_unusable: str | None

    def as_dict(self) -> dict[str, Any]:
        return {
            "planned_sample_count": self.planned_sample_count,
            "trace_sample_count": self.trace_sample_count,
            "alignment_downsampled": self.alignment_downsampled,
            "unique_trace_samples_used": self.unique_trace_samples_used,
            "reused_trace_sample_count": self.reused_trace_sample_count,
            "skipped_trace_sample_count": self.skipped_trace_sample_count,
            "maximum_planned_samples_per_trace_sample": (
                self.maximum_planned_samples_per_trace_sample
            ),
            "ambiguous_sample_count": self.ambiguous_sample_count,
            "interpolated_angle_sample_count": (
                self.interpolated_angle_sample_count
            ),
            "interpolated_angle_sample_fraction": (
                self.interpolated_angle_sample_fraction
            ),
            "paused_trace_sample_count": self.paused_trace_sample_count,
            "mean_absolute_angle_delta_deg": self.mean_absolute_angle_delta_deg,
            "rms_angle_delta_deg": self.rms_angle_delta_deg,
            "maximum_absolute_angle_delta_deg": self.maximum_absolute_angle_delta_deg,
            "confidence_mean": self.confidence_mean,
            "confidence_minimum": self.confidence_minimum,
            "elapsed_seconds": self.elapsed_seconds,
            "usable_for_angle_attribution": self.usable_for_angle_attribution,
            "reason_if_unusable": self.reason_if_unusable,
        }


@dataclass(frozen=True)
class ExecutedTrajectory:
    """Aligned planned samples with controller-reported pose provenance."""

    trace_id: str
    job_id: str
    job_manifest_sha256: str
    trace_sha256: str
    policy: ExecutionAlignmentPolicy
    samples: tuple[ExecutedTraceSample, ...]
    summary: ExecutionAlignmentSummary
    controller_reported_only: bool = field(default=True, init=False)
    physical_angle_truth: bool = field(default=False, init=False)
    independent_measurement: bool = field(default=False, init=False)
    authorizes_mesh_update: bool = field(default=False, init=False)
    changes_gcode: bool = field(default=False, init=False)

    @property
    def sha256(self) -> str:
        return sha256_canonical(self.as_dict())

    def as_dict(self) -> dict[str, Any]:
        return {
            "schema": EXECUTED_TRAJECTORY_SCHEMA,
            "trace_id": self.trace_id,
            "job_id": self.job_id,
            "job_manifest_sha256": self.job_manifest_sha256,
            "trace_sha256": self.trace_sha256,
            "controller_reported_only": self.controller_reported_only,
            "physical_angle_truth": self.physical_angle_truth,
            "independent_measurement": self.independent_measurement,
            "authorizes_mesh_update": self.authorizes_mesh_update,
            "changes_gcode": self.changes_gcode,
            "policy": self.policy.as_dict(),
            "summary": self.summary.as_dict(),
            "samples": [sample.as_dict() for sample in self.samples],
        }

    def to_json(self) -> str:
        return json.dumps(self.as_dict(), indent=2, sort_keys=True, allow_nan=False) + "\n"


@dataclass(frozen=True)
class _PlannedPoint:
    stroke_id: str
    stroke_index: int
    sample_index: int
    angle_raw_deg: float
    angle_unwrapped_deg: float
    controller_a_planned_deg: float | None


def _planned_points(job: JobManifest, policy: ExecutionAlignmentPolicy) -> tuple[_PlannedPoint, ...]:
    raw: list[tuple[str, int, int, float, float | None]] = []
    for stroke_index, stroke in enumerate(job.strokes):
        for sample_index, sample in enumerate(stroke.samples):
            if sample.controller_a_deg is not None:
                angle = controller_work_a_to_bed_angle_deg(
                    sample.controller_a_deg, policy.motor_deg_per_bed_rev
                )
            else:
                angle = sample.bed_angle_deg
            raw.append(
                (
                    stroke.stroke_id,
                    stroke_index,
                    sample_index,
                    angle,
                    sample.controller_a_deg,
                )
            )
    unwrapped = _unwrap_sequence([item[3] for item in raw])
    return tuple(
        _PlannedPoint(
            stroke_id=item[0],
            stroke_index=item[1],
            sample_index=item[2],
            angle_raw_deg=item[3],
            angle_unwrapped_deg=unwrapped[index],
            controller_a_planned_deg=item[4],
        )
        for index, item in enumerate(raw)
    )


def _unwrap_sequence(values: list[float]) -> list[float]:
    if not values:
        return []
    result = [values[0]]
    for value in values[1:]:
        anchor = result[-1]
        wrapped = ((value - anchor + 180.0) % 360.0) - 180.0
        result.append(anchor + wrapped)
    return result


def _controller_axis_value(
    sample: ControllerPoseSample, policy: ExecutionAlignmentPolicy
) -> tuple[float, str]:
    if policy.controller_axis in ("work", "work_then_machine"):
        if sample.work_a_deg is not None:
            return sample.work_a_deg, "work"
        if policy.controller_axis == "work":
            raise ExecutionTraceError(
                "controller trace sample %d has no work A" % sample.sequence
            )
    if sample.machine_a_deg is None:
        raise ExecutionTraceError(
            "controller trace sample %d has no machine A" % sample.sequence
        )
    return sample.machine_a_deg, "machine"


def _space_indices(count: int, maximum: int) -> list[int]:
    if count <= maximum:
        return list(range(count))
    if maximum <= 1:
        return [0]
    values = [
        int(round(index * (count - 1) / (maximum - 1))) for index in range(maximum)
    ]
    result: list[int] = []
    for value in values:
        if not result or value != result[-1]:
            result.append(value)
    return result


def _circular_distance(first: float, second: float) -> float:
    return abs(signed_angle_difference_deg(first, second))


def _dtw_match_cost(
    planned_angle: float,
    planned_fraction: float,
    trace_angle: float,
    trace_progress: float | None,
    policy: ExecutionAlignmentPolicy,
) -> float:
    cost = _circular_distance(planned_angle, trace_angle)
    if trace_progress is not None:
        cost += policy.progress_weight_deg * abs(
            planned_fraction - trace_progress
        )
    return cost


def _align_reduced_sequences(
    planned_angles: list[float],
    trace_angles: list[float],
    trace_progress: list[float | None],
    policy: ExecutionAlignmentPolicy,
) -> tuple[list[int], float, list[list[float]], list[list[float]], list[list[float]]]:
    planned_count = len(planned_angles)
    trace_count = len(trace_angles)
    fractions = [
        index / (planned_count - 1) if planned_count > 1 else 0.0
        for index in range(planned_count)
    ]
    match = [
        [
            _dtw_match_cost(
                planned_angles[i],
                fractions[i],
                trace_angles[j],
                trace_progress[j],
                policy,
            )
            for j in range(trace_count)
        ]
        for i in range(planned_count)
    ]
    skip = policy.trace_skip_penalty_deg
    forward = [[math.inf] * trace_count for _ in range(planned_count)]
    parent = [[-1] * trace_count for _ in range(planned_count)]
    for j in range(trace_count):
        forward[0][j] = match[0][j] + skip * j
    for i in range(1, planned_count):
        prefix_best = math.inf
        prefix_index = -1
        for j in range(trace_count):
            stay = forward[i - 1][j]
            advance = forward[i - 1][j - 1] if j > 0 else math.inf
            # Before evaluating trace j, prefix_best represents skipping from
            # a previously matched trace k<j to j without consuming another
            # planned sample more than once.
            if j > 0:
                candidate_prefix = (
                    forward[i - 1][j - 1] - skip * (j - 1)
                )
                if candidate_prefix < prefix_best:
                    prefix_best = candidate_prefix
                    prefix_index = j - 1
            gap = prefix_best + skip * (j - 1) if j > 0 else math.inf
            choices = (stay, advance, gap)
            chosen = min(range(3), key=lambda index: choices[index])
            forward[i][j] = match[i][j] + choices[chosen]
            if chosen == 0:
                parent[i][j] = j
            elif chosen == 1:
                parent[i][j] = j - 1
            else:
                parent[i][j] = prefix_index

    backward = [[math.inf] * trace_count for _ in range(planned_count)]
    for j in range(trace_count):
        backward[planned_count - 1][j] = match[planned_count - 1][j] + skip * (
            trace_count - 1 - j
        )
    for i in range(planned_count - 2, -1, -1):
        suffix_best = math.inf
        for j in range(trace_count - 1, -1, -1):
            stay = backward[i + 1][j]
            if j + 1 < trace_count:
                candidate_suffix = (
                    backward[i + 1][j + 1] - skip * (j + 1)
                )
                if candidate_suffix < suffix_best:
                    suffix_best = candidate_suffix
            gap = suffix_best + skip * (j + 1) if suffix_best < math.inf else math.inf
            backward[i][j] = match[i][j] + min(stay, gap)

    end_index = min(
        range(trace_count),
        key=lambda j: forward[planned_count - 1][j] + skip * (trace_count - 1 - j),
    )
    best_cost = forward[planned_count - 1][end_index] + skip * (
        trace_count - 1 - end_index
    )
    assignment = [0] * planned_count
    i = planned_count - 1
    j = end_index
    while i > 0:
        assignment[i] = j
        j = parent[i][j]
        i -= 1
    assignment[0] = j
    return assignment, best_cost, forward, backward, match


def _expand_assignment(
    planned_count: int,
    trace_count: int,
    planned_indices: list[int],
    trace_indices: list[int],
) -> list[int]:
    if len(planned_indices) == planned_count:
        return list(trace_indices)
    result = [0] * planned_count
    anchors = list(zip(planned_indices, trace_indices))
    for index in range(planned_count):
        while len(anchors) > 1 and index > anchors[1][0]:
            anchors.pop(0)
        if index <= anchors[0][0]:
            result[index] = anchors[0][1]
            continue
        left_plan, left_trace = anchors[0]
        right_plan, right_trace = anchors[1]
        fraction = (index - left_plan) / (right_plan - left_plan)
        traced = left_trace + fraction * (right_trace - left_trace)
        result[index] = max(0, min(trace_count - 1, int(round(traced))))
    return result


def _alternate_trace_span(
    index: int,
    planned_count: int,
    trace_count: int,
    best_cost: float,
    forward: list[list[float]],
    backward: list[list[float]],
    match: list[list[float]],
    policy: ExecutionAlignmentPolicy,
) -> tuple[int, int]:
    tolerance = policy.ambiguity_cost_tolerance_deg
    alternatives: list[int] = []
    for j in range(trace_count):
        total = forward[index][j] + backward[index][j] - match[index][j]
        if total <= best_cost + tolerance:
            alternatives.append(j)
    if not alternatives:
        return 0, 0
    return alternatives[0], alternatives[-1]


def align_execution_trace(
    job: JobManifest,
    trace: ControllerExecutionTrace,
    policy: ExecutionAlignmentPolicy | None = None,
) -> ExecutedTrajectory:
    """Join planned samples to a monotonic controller status trace."""

    if not isinstance(job, JobManifest):
        raise ExecutionTraceError("job must be a JobManifest")
    if not isinstance(trace, ControllerExecutionTrace):
        raise ExecutionTraceError("trace must be a ControllerExecutionTrace")
    policy = ExecutionAlignmentPolicy() if policy is None else policy
    if not isinstance(policy, ExecutionAlignmentPolicy):
        raise ExecutionTraceError("policy must be ExecutionAlignmentPolicy")
    if trace.job_id != job.job_id:
        raise ExecutionTraceError("controller trace job ID does not match manifest")
    if (
        trace.job_manifest_sha256 is not None
        and trace.job_manifest_sha256 != job.manifest_sha256
    ):
        raise ExecutionTraceError("controller trace manifest hash does not match job")
    if trace.job_gcode_sha256 != job.gcode_sha256:
        raise ExecutionTraceError("controller trace G-code hash does not match job")
    if policy.require_completed_job and trace.final_job_state not in VALID_COMPLETION_STATES:
        raise ExecutionTraceError(
            "controller trace does not record normal Completed job state"
        )
    if (
        policy.require_completed_job
        and trace.final_controller_state.casefold() != "idle"
    ):
        raise ExecutionTraceError(
            "controller trace does not finish in controller Idle state"
        )

    planned = _planned_points(job, policy)
    trace_records: list[tuple[ControllerPoseSample, float, str]] = []
    for sample in trace.samples:
        controller_a, axis = _controller_axis_value(sample, policy)
        bed_angle = controller_work_a_to_bed_angle_deg(
            controller_a, policy.motor_deg_per_bed_rev
        )
        trace_records.append((sample, bed_angle, axis))
    planned_indices = _space_indices(
        len(planned), policy.maximum_alignment_points
    )
    trace_indices = _space_indices(
        len(trace_records), policy.maximum_alignment_points
    )
    reduced_plan_angles = [planned[index].angle_unwrapped_deg for index in planned_indices]
    reduced_trace_angles = [trace_records[index][1] for index in trace_indices]
    reduced_progress = [trace_records[index][0].progress_fraction for index in trace_indices]
    (
        reduced_assignment,
        best_cost,
        forward,
        backward,
        match,
    ) = _align_reduced_sequences(
        reduced_plan_angles,
        reduced_trace_angles,
        reduced_progress,
        policy,
    )
    mapped_reduced_trace = [trace_indices[index] for index in reduced_assignment]
    assignment = _expand_assignment(
        len(planned),
        len(trace_records),
        planned_indices,
        mapped_reduced_trace,
    )
    last_occurrence: dict[int, int] = {}
    for planned_index, trace_index in enumerate(assignment):
        last_occurrence[trace_index] = planned_index
    knots = sorted(
        (planned_index, trace_index)
        for trace_index, planned_index in last_occurrence.items()
    )

    samples: list[ExecutedTraceSample] = []
    previous_j: int | None = None
    knot_index = 0
    for index, point in enumerate(planned):
        j = assignment[index]
        while (
            knot_index + 1 < len(knots)
            and index >= knots[knot_index + 1][0]
        ):
            knot_index += 1
        left_plan_index, left_trace_index = knots[knot_index]
        left_sample, left_angle, axis = trace_records[left_trace_index]
        trace_sample = left_sample
        trace_angle = left_angle
        left_a = (
            left_sample.work_a_deg
            if axis == "work"
            else left_sample.machine_a_deg
        )
        interpolated_a = float(left_a)
        next_sequence = None
        next_time = None
        next_state = None
        estimated_time = left_sample.timestamp
        interpolation_fraction = 0.0
        if knot_index + 1 < len(knots):
            right_plan_index, right_trace_index = knots[knot_index + 1]
            if index > left_plan_index and right_plan_index > left_plan_index:
                interpolation_fraction = (
                    (index - left_plan_index)
                    / (right_plan_index - left_plan_index)
                )
                right_sample, right_angle, right_axis = trace_records[
                    right_trace_index
                ]
                if right_axis != axis:
                    raise ExecutionTraceError(
                        "controller axis changes inside one aligned work-then-machine trace"
                    )
                next_sequence = right_sample.sequence
                next_time = right_sample.timestamp
                next_state = right_sample.controller_state
                trace_angle = left_angle + (right_angle - left_angle) * interpolation_fraction
                right_a = (
                    right_sample.work_a_deg
                    if axis == "work"
                    else right_sample.machine_a_deg
                )
                interpolated_a = float(left_a) + (
                    float(right_a) - float(left_a)
                ) * interpolation_fraction
                estimated_time = left_sample.timestamp + (
                    right_sample.timestamp - left_sample.timestamp
                ) * interpolation_fraction
        controller_angle_is_interpolated = 0.0 < interpolation_fraction < 1.0
        delta = signed_angle_difference_deg(trace_angle, point.angle_raw_deg)
        error = abs(delta)
        if error > policy.maximum_angle_mismatch_deg:
            raise ExecutionTraceError(
                "controller trace cannot align planned sample %s[%d]: %.3f degree mismatch"
                % (point.stroke_id, point.sample_index, error)
            )
        ambiguous = False
        if len(planned_indices) == len(planned) and len(trace_indices) == len(trace_records):
            reduced_index = assigned_reduced_index(
                index, planned_indices, len(reduced_plan_angles)
            )
            low, high = _alternate_trace_span(
                reduced_index,
                len(reduced_plan_angles),
                len(reduced_trace_angles),
                best_cost,
                forward,
                backward,
                match,
                policy,
            )
            if high > low:
                low_time = trace_records[trace_indices[low]][0].timestamp
                high_time = trace_records[trace_indices[high]][0].timestamp
                low_angle = trace_records[trace_indices[low]][1]
                high_angle = trace_records[trace_indices[high]][1]
                if (
                    (high_time - low_time).total_seconds()
                    > policy.ambiguity_time_span_seconds
                    or _circular_distance(low_angle, high_angle)
                    > policy.ambiguity_angle_span_deg
                ):
                    ambiguous = True
        confidence = math.exp(-error / policy.maximum_angle_mismatch_deg)
        if ambiguous:
            confidence *= 0.5
        reused = previous_j == j
        previous_j = j
        samples.append(
            ExecutedTraceSample(
                stroke_id=point.stroke_id,
                stroke_index=point.stroke_index,
                sample_index=point.sample_index,
                planned_bed_angle_deg=normalize_angle_deg(point.angle_raw_deg),
                planned_bed_angle_unwrapped_deg=point.angle_unwrapped_deg,
                planned_controller_a_deg=point.controller_a_planned_deg,
                controller_trace_sequence=trace_sample.sequence,
                controller_next_trace_sequence=next_sequence,
                controller_reported_at_utc=trace_sample.captured_at_utc,
                controller_next_reported_at_utc=(
                    None if next_time is None else _utc_text(next_time)
                ),
                controller_estimated_time_utc=_utc_text(estimated_time),
                controller_state=trace_sample.controller_state,
                controller_next_state=next_state,
                controller_axis=axis,
                controller_a_deg=float(interpolated_a),
                controller_interpolation_fraction=interpolation_fraction,
                controller_angle_is_interpolated=controller_angle_is_interpolated,
                controller_bed_angle_deg=normalize_angle_deg(trace_angle),
                controller_bed_angle_unwrapped_deg=trace_angle,
                angle_delta_deg=delta,
                alignment_error_deg=error,
                alignment_confidence=confidence,
                alignment_ambiguous=ambiguous,
                trace_sample_reused=reused,
            )
        )

    unique_used = len({assignment[index] for index in range(len(assignment))})
    reuse_counts: dict[int, int] = {}
    for j in assignment:
        reuse_counts[j] = reuse_counts.get(j, 0) + 1
    errors = [sample.alignment_error_deg for sample in samples]
    deltas = [sample.angle_delta_deg for sample in samples]
    confidences = [sample.alignment_confidence for sample in samples]
    ambiguous_count = sum(1 for sample in samples if sample.alignment_ambiguous)
    interpolated_count = sum(
        1 for sample in samples if sample.controller_angle_is_interpolated
    )
    downsampled = (
        len(planned_indices) < len(planned)
        or len(trace_indices) < len(trace_records)
    )
    usable = ambiguous_count == 0 and not downsampled and interpolated_count == 0
    if usable:
        reason = None
    elif downsampled:
        reason = "alignment_downsampled_requires_review"
    elif ambiguous_count:
        reason = "ambiguous_controller_sequence_alignment"
    else:
        reason = "controller_angles_interpolated_requires_review"
    summary = ExecutionAlignmentSummary(
        planned_sample_count=len(samples),
        trace_sample_count=len(trace_records),
        alignment_downsampled=downsampled,
        unique_trace_samples_used=unique_used,
        reused_trace_sample_count=max(0, len(samples) - unique_used),
        skipped_trace_sample_count=len(trace_records) - unique_used,
        maximum_planned_samples_per_trace_sample=max(reuse_counts.values()),
        ambiguous_sample_count=ambiguous_count,
        interpolated_angle_sample_count=interpolated_count,
        interpolated_angle_sample_fraction=interpolated_count / len(samples),
        paused_trace_sample_count=sum(
            1
            for sample, _angle, _axis in trace_records
            if sample.controller_state.casefold().startswith("hold")
        ),
        mean_absolute_angle_delta_deg=statistics.fmean(errors),
        rms_angle_delta_deg=math.sqrt(statistics.fmean(value * value for value in deltas)),
        maximum_absolute_angle_delta_deg=max(errors),
        confidence_mean=statistics.fmean(confidences),
        confidence_minimum=min(confidences),
        elapsed_seconds=trace.duration_seconds,
        usable_for_angle_attribution=usable,
        reason_if_unusable=reason,
    )
    return ExecutedTrajectory(
        trace_id=trace.trace_id,
        job_id=job.job_id,
        job_manifest_sha256=job.manifest_sha256,
        trace_sha256=trace.sha256,
        policy=policy,
        samples=tuple(samples),
        summary=summary,
    )


def assigned_reduced_index(
    full_index: int, planned_indices: list[int], reduced_count: int
) -> int:
    """Return the nearest reduced plan index for a full plan index."""

    best = 0
    best_distance = abs(full_index - planned_indices[0])
    for index in range(1, reduced_count):
        distance = abs(full_index - planned_indices[index])
        if distance < best_distance:
            best = index
            best_distance = distance
    return best


__all__ = [
    "CONTROLLER_TRACE_SCHEMA",
    "DEFAULT_MOTOR_DEG_PER_BED_REV",
    "EXECUTED_TRAJECTORY_SCHEMA",
    "ControllerExecutionTrace",
    "ControllerPoseSample",
    "ExecutedTraceSample",
    "ExecutedTrajectory",
    "ExecutionAlignmentPolicy",
    "ExecutionAlignmentSummary",
    "ExecutionTraceError",
    "align_execution_trace",
]
