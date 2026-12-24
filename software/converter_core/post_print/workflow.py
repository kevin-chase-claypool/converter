"""Operator-controlled, hardware-independent post-print recalibration workflow.

The module deliberately contains no camera, motion, network or converter
adapter.  Callers provide small adapter objects and a durable store; this
module owns only the operator contract and deterministic state transitions.
"""

from __future__ import annotations

from dataclasses import dataclass, replace
from enum import Enum
import json
from typing import Any, Callable, Protocol
from uuid import uuid4

from .models import require_sha256, require_text


class WorkflowError(ValueError):
    """An event is not legal in the current workflow state."""


class WorkflowState(str, Enum):
    WAITING_FOR_COMPLETION = "waiting_for_completion"
    OFFERED = "recalibration_offered"
    SCANNING = "scanning"
    SYNCING = "syncing"
    ANALYZING = "analyzing"
    VALIDATING = "validating"
    AWAITING_APPROVAL = "awaiting_operator_approval"
    ACTIVATING = "activating"
    ACTIVE_FOR_FUTURE_PRINTS = "active_for_future_prints"
    KEPT_CURRENT = "kept_current"
    FAILED = "failed"
    CANCELED = "canceled"


TERMINAL_STATES = frozenset(
    {
        WorkflowState.ACTIVE_FOR_FUTURE_PRINTS,
        WorkflowState.KEPT_CURRENT,
        WorkflowState.CANCELED,
    }
)


@dataclass(frozen=True)
class PrintCompletionEvidence:
    """All conditions required before the optional recalibration prompt."""

    normal_program_end: bool
    sender_drained: bool
    controller_idle: bool
    pen_end_print_park_confirmed: bool
    controller_alarm: bool = False
    program_aborted: bool = False

    @property
    def safe_for_offer(self) -> bool:
        return (
            self.normal_program_end
            and self.sender_drained
            and self.controller_idle
            and self.pen_end_print_park_confirmed
            and not self.controller_alarm
            and not self.program_aborted
        )

    def as_dict(self) -> dict[str, bool]:
        return {
            "normal_program_end": self.normal_program_end,
            "sender_drained": self.sender_drained,
            "controller_idle": self.controller_idle,
            "pen_end_print_park_confirmed": self.pen_end_print_park_confirmed,
            "controller_alarm": self.controller_alarm,
            "program_aborted": self.program_aborted,
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "PrintCompletionEvidence":
        return cls(
            normal_program_end=bool(data["normal_program_end"]),
            sender_drained=bool(data["sender_drained"]),
            controller_idle=bool(data["controller_idle"]),
            pen_end_print_park_confirmed=bool(
                data["pen_end_print_park_confirmed"]
            ),
            controller_alarm=bool(data.get("controller_alarm", False)),
            program_aborted=bool(data.get("program_aborted", False)),
        )


@dataclass(frozen=True)
class WorkflowSnapshot:
    """Serializable state for one post-print transaction."""

    transaction_id: str
    job_id: str
    pinned_generation: int
    pinned_fingerprint: str
    pinned_sha256: str
    state: WorkflowState = WorkflowState.WAITING_FOR_COMPLETION
    completion: PrintCompletionEvidence | None = None
    operator_choice: str | None = None
    scan_detail: str | None = None
    sync_detail: str | None = None
    candidate_fingerprint: str | None = None
    candidate_sha256: str | None = None
    candidate_profile_json: str | None = None
    candidate_change_json: str | None = None
    validation_passed: bool | None = None
    validation_reasons: tuple[str, ...] = ()
    validation_json: str = "{}"
    output_generation: int | None = None
    retry_count: int = 0
    revision: int = 0
    last_error: str | None = None
    activation_attempted: bool = False

    def __post_init__(self):
        object.__setattr__(self, "transaction_id", require_text(self.transaction_id, "transaction ID"))
        object.__setattr__(self, "job_id", require_text(self.job_id, "job ID"))
        if (
            isinstance(self.pinned_generation, bool)
            or int(self.pinned_generation) != self.pinned_generation
            or int(self.pinned_generation) < 0
        ):
            raise ValueError("pinned generation must be a non-negative integer")
        object.__setattr__(self, "pinned_generation", int(self.pinned_generation))
        object.__setattr__(
            self,
            "pinned_fingerprint",
            require_text(self.pinned_fingerprint, "pinned fingerprint"),
        )
        object.__setattr__(
            self,
            "pinned_sha256",
            require_sha256(self.pinned_sha256, "pinned profile"),
        )
        object.__setattr__(self, "state", WorkflowState(self.state))
        object.__setattr__(self, "validation_reasons", tuple(self.validation_reasons))
        for name in ("retry_count", "revision"):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 0:
                raise ValueError("%s must be a non-negative integer" % name)
            object.__setattr__(self, name, int(value))
        if self.output_generation is not None:
            value = self.output_generation
            if isinstance(value, bool) or int(value) != value or int(value) < 0:
                raise ValueError("output generation must be a non-negative integer")
            object.__setattr__(self, "output_generation", int(value))

    @property
    def terminal(self) -> bool:
        return self.state in TERMINAL_STATES

    @property
    def scan_requested(self) -> bool:
        return self.operator_choice == "analyze_for_validated_mesh"

    def as_dict(self) -> dict[str, Any]:
        return {
            "transaction_id": self.transaction_id,
            "job_id": self.job_id,
            "pinned_generation": self.pinned_generation,
            "pinned_fingerprint": self.pinned_fingerprint,
            "pinned_sha256": self.pinned_sha256,
            "state": self.state.value,
            "completion": (
                None if self.completion is None else self.completion.as_dict()
            ),
            "operator_choice": self.operator_choice,
            "scan_detail": self.scan_detail,
            "sync_detail": self.sync_detail,
            "candidate_fingerprint": self.candidate_fingerprint,
            "candidate_sha256": self.candidate_sha256,
            "candidate_profile_json": self.candidate_profile_json,
            "candidate_change_json": self.candidate_change_json,
            "validation_passed": self.validation_passed,
            "validation_reasons": list(self.validation_reasons),
            "validation_json": self.validation_json,
            "output_generation": self.output_generation,
            "retry_count": self.retry_count,
            "revision": self.revision,
            "last_error": self.last_error,
            "activation_attempted": self.activation_attempted,
        }

    @classmethod
    def from_dict(cls, data: dict[str, Any]) -> "WorkflowSnapshot":
        completion = data.get("completion")
        return cls(
            transaction_id=data["transaction_id"],
            job_id=data["job_id"],
            pinned_generation=data["pinned_generation"],
            pinned_fingerprint=data["pinned_fingerprint"],
            pinned_sha256=data["pinned_sha256"],
            state=WorkflowState(data["state"]),
            completion=(
                None
                if completion is None
                else PrintCompletionEvidence.from_dict(completion)
            ),
            operator_choice=data.get("operator_choice"),
            scan_detail=data.get("scan_detail"),
            sync_detail=data.get("sync_detail"),
            candidate_fingerprint=data.get("candidate_fingerprint"),
            candidate_sha256=data.get("candidate_sha256"),
            candidate_profile_json=data.get("candidate_profile_json"),
            candidate_change_json=data.get("candidate_change_json"),
            validation_passed=data.get("validation_passed"),
            validation_reasons=tuple(data.get("validation_reasons", ())),
            validation_json=data.get("validation_json", "{}"),
            output_generation=data.get("output_generation"),
            retry_count=data.get("retry_count", 0),
            revision=data.get("revision", 0),
            last_error=data.get("last_error"),
            activation_attempted=bool(data.get("activation_attempted", False)),
        )


def start_workflow(
    *,
    transaction_id: str,
    job_id: str,
    pinned_generation: int,
    pinned_fingerprint: str,
    pinned_sha256: str,
) -> WorkflowSnapshot:
    return WorkflowSnapshot(
        transaction_id=transaction_id,
        job_id=job_id,
        pinned_generation=pinned_generation,
        pinned_fingerprint=pinned_fingerprint,
        pinned_sha256=pinned_sha256,
    )


def _changed(snapshot: WorkflowSnapshot, **updates: Any) -> WorkflowSnapshot:
    return replace(snapshot, revision=snapshot.revision + 1, **updates)


def _require_state(snapshot: WorkflowSnapshot, *states: WorkflowState) -> None:
    if snapshot.state not in states:
        raise WorkflowError(
            "event is not legal in state %s" % snapshot.state.value
        )


def print_completed(
    snapshot: WorkflowSnapshot, evidence: PrintCompletionEvidence
) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.WAITING_FOR_COMPLETION)
    if not evidence.safe_for_offer:
        raise WorkflowError(
            "safe normal completion and confirmed pen end-print park are required"
        )
    return _changed(
        snapshot,
        state=WorkflowState.OFFERED,
        completion=evidence,
        last_error=None,
    )


def choose_keep_current(snapshot: WorkflowSnapshot) -> WorkflowSnapshot:
    _require_state(
        snapshot,
        WorkflowState.OFFERED,
        WorkflowState.FAILED,
        WorkflowState.AWAITING_APPROVAL,
    )
    return _changed(
        snapshot,
        state=WorkflowState.KEPT_CURRENT,
        operator_choice="keep_current",
        last_error=None,
    )


def choose_create_and_apply(snapshot: WorkflowSnapshot) -> WorkflowSnapshot:
    """Authorize one analysis attempt; activation needs later approval."""
    _require_state(snapshot, WorkflowState.OFFERED)
    return _changed(
        snapshot,
        state=WorkflowState.SCANNING,
        operator_choice="analyze_for_validated_mesh",
        last_error=None,
    )


def scan_completed(
    snapshot: WorkflowSnapshot, *, ok: bool, detail: str = ""
) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.SCANNING)
    if ok:
        return _changed(
            snapshot,
            state=WorkflowState.SYNCING,
            scan_detail=detail,
            last_error=None,
        )
    return _failed(snapshot, detail or "scanning failed")


def sync_completed(
    snapshot: WorkflowSnapshot, *, ok: bool, detail: str = ""
) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.SYNCING)
    if ok:
        return _changed(
            snapshot,
            state=WorkflowState.ANALYZING,
            sync_detail=detail,
            last_error=None,
        )
    return _failed(snapshot, detail or "synchronization failed")


def analysis_completed(
    snapshot: WorkflowSnapshot,
    *,
    ok: bool,
    candidate_fingerprint: str | None = None,
    candidate_sha256: str | None = None,
    candidate_profile_json: str | None = None,
    detail: str = "",
    candidate_change_json: str | None = None,
) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.ANALYZING)
    if not ok:
        return _failed(snapshot, detail or "analysis produced no usable candidate")
    if not candidate_fingerprint or not candidate_sha256 or not candidate_profile_json:
        raise WorkflowError(
            "successful analysis must provide a candidate profile and hashes"
        )
    return _changed(
        snapshot,
        state=WorkflowState.VALIDATING,
        candidate_fingerprint=require_text(
            candidate_fingerprint, "candidate fingerprint"
        ),
        candidate_sha256=require_sha256(
            candidate_sha256, "candidate profile"
        ),
        candidate_profile_json=candidate_profile_json,
        candidate_change_json=candidate_change_json,
        last_error=None,
    )


def validation_completed(
    snapshot: WorkflowSnapshot,
    *,
    passed: bool,
    reasons: tuple[str, ...] = (),
    validation_json: str = "{}",
) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.VALIDATING)
    if passed:
        if reasons:
            raise WorkflowError("passing validation cannot carry failure reasons")
        return _changed(
            snapshot,
            state=WorkflowState.AWAITING_APPROVAL,
            validation_passed=True,
            validation_reasons=(),
            validation_json=validation_json,
            last_error=None,
        )
    return _changed(
        snapshot,
        state=WorkflowState.FAILED,
        validation_passed=False,
        validation_reasons=tuple(reasons) or ("validation_failed",),
        validation_json=validation_json,
        last_error="validation failed",
    )


def approve_validated_mesh(snapshot: WorkflowSnapshot) -> WorkflowSnapshot:
    """Explicitly approve a passing, validated candidate for activation."""
    _require_state(snapshot, WorkflowState.AWAITING_APPROVAL)
    if not snapshot.validation_passed:
        raise WorkflowError("cannot approve a candidate that did not validate")
    return _changed(
        snapshot,
        state=WorkflowState.ACTIVATING,
        operator_choice="approved_validated_mesh",
        last_error=None,
    )


def activation_started(snapshot: WorkflowSnapshot) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.ACTIVATING)
    return _changed(snapshot, activation_attempted=True)


def activation_completed(
    snapshot: WorkflowSnapshot, *, generation: int
) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.ACTIVATING)
    if not snapshot.validation_passed:
        raise WorkflowError("cannot activate an unvalidated candidate")
    if isinstance(generation, bool) or int(generation) != generation or int(generation) <= snapshot.pinned_generation:
        raise WorkflowError("activated generation must advance beyond c_old")
    return _changed(
        snapshot,
        state=WorkflowState.ACTIVE_FOR_FUTURE_PRINTS,
        output_generation=int(generation),
        activation_attempted=True,
        last_error=None,
    )


def retry_failed(snapshot: WorkflowSnapshot) -> WorkflowSnapshot:
    _require_state(snapshot, WorkflowState.FAILED)
    return _changed(
        snapshot,
        state=WorkflowState.SCANNING,
        operator_choice="create_and_apply_validated_mesh",
        candidate_fingerprint=None,
        candidate_sha256=None,
        candidate_profile_json=None,
        candidate_change_json=None,
        validation_passed=None,
        validation_reasons=(),
        validation_json="{}",
        output_generation=None,
        retry_count=snapshot.retry_count + 1,
        last_error=None,
        activation_attempted=False,
    )


def cancel_and_keep_current(snapshot: WorkflowSnapshot) -> WorkflowSnapshot:
    _require_state(
        snapshot,
        WorkflowState.SCANNING,
        WorkflowState.SYNCING,
        WorkflowState.ANALYZING,
        WorkflowState.VALIDATING,
        WorkflowState.AWAITING_APPROVAL,
        WorkflowState.ACTIVATING,
        WorkflowState.FAILED,
    )
    return _changed(
        snapshot,
        state=WorkflowState.CANCELED,
        operator_choice="cancel_and_keep_current",
        validation_passed=False,
        output_generation=None,
        last_error=None,
    )


def _failed(snapshot: WorkflowSnapshot, detail: str) -> WorkflowSnapshot:
    return _changed(
        snapshot,
        state=WorkflowState.FAILED,
        last_error=require_text(detail, "failure detail"),
    )


@dataclass(frozen=True)
class StageOutcome:
    ok: bool
    detail: str = ""


@dataclass(frozen=True)
class AnalysisOutcome:
    ok: bool
    candidate_fingerprint: str | None = None
    candidate_sha256: str | None = None
    candidate_profile_json: str | None = None
    detail: str = ""
    candidate_change_json: str | None = None


@dataclass(frozen=True)
class ValidationOutcome:
    passed: bool
    reasons: tuple[str, ...] = ()
    validation_json: str = "{}"


class WorkflowAdapter(Protocol):
    def scan(self, snapshot: WorkflowSnapshot) -> StageOutcome: ...
    def sync(self, snapshot: WorkflowSnapshot) -> StageOutcome: ...
    def analyze(self, snapshot: WorkflowSnapshot) -> AnalysisOutcome: ...
    def validate(
        self, snapshot: WorkflowSnapshot, analysis: AnalysisOutcome
    ) -> ValidationOutcome: ...


@dataclass
class SyntheticWorkflowAdapter:
    """Test/demo adapter; copies no real files and touches no hardware."""

    scan_ok: bool = True
    sync_ok: bool = True
    analysis_ok: bool = True
    validation_passed: bool = True
    candidate_fingerprint: str = "aaaaaaaaaaaa"
    candidate_sha256: str = "a" * 64
    reasons: tuple[str, ...] = ()
    raise_on: str | None = None
    calls: list[str] | None = None

    def _call(self, name: str) -> None:
        if self.calls is None:
            self.calls = []
        self.calls.append(name)
        if self.raise_on == name:
            raise RuntimeError("%s adapter failure" % name)

    def scan(self, snapshot: WorkflowSnapshot) -> StageOutcome:
        self._call("scan")
        return StageOutcome(self.scan_ok, "synthetic scan")

    def sync(self, snapshot: WorkflowSnapshot) -> StageOutcome:
        self._call("sync")
        return StageOutcome(self.sync_ok, "synthetic sync")

    def analyze(self, snapshot: WorkflowSnapshot) -> AnalysisOutcome:
        self._call("analyze")
        if not self.analysis_ok:
            return AnalysisOutcome(False, detail="insufficient evidence")
        profile = json.dumps(
            {
                "schema": "theta-bed-compensation-v2",
                "source": "synthetic workflow candidate",
                "job_id": snapshot.job_id,
            },
            sort_keys=True,
        )
        return AnalysisOutcome(
            True,
            self.candidate_fingerprint,
            self.candidate_sha256,
            profile,
            "synthetic candidate",
            json.dumps(
                {
                    "station_count": 12,
                    "changed_station_count": 12,
                    "changed_fraction": 1.0,
                    "mean_delta_mm": 0.42,
                    "rms_delta_mm": 0.46,
                    "p95_delta_mm": 0.76,
                    "max_delta_mm": 0.91,
                },
                sort_keys=True,
            ),
        )

    def validate(
        self, snapshot: WorkflowSnapshot, analysis: AnalysisOutcome
    ) -> ValidationOutcome:
        self._call("validate")
        if self.validation_passed:
            return ValidationOutcome(True, (), '{"passed":true}')
        return ValidationOutcome(
            False,
            self.reasons or ("synthetic_validation_gate",),
            '{"passed":false}',
        )


class WorkflowCoordinator:
    """Drives snapshots through adapters and a durable store.

    The store is duck-typed to keep this module free of persistence details.
    See ``WorkflowStore`` for the concrete SQLite implementation.
    """

    def __init__(
        self,
        store,
        adapter: WorkflowAdapter,
        *,
        transaction_id_factory: Callable[[str], str] | None = None,
    ):
        self.store = store
        self.adapter = adapter
        self.transaction_id_factory = transaction_id_factory or (
            lambda job_id: "%s:post-print" % job_id
        )
        self._validation_outcomes: dict[str, ValidationOutcome] = {}

    def register_job(self, job_id: str, *, generation: int | None = None) -> WorkflowSnapshot:
        pinned = self.store.pin_job(job_id, generation=generation)
        transaction_id = self.transaction_id_factory(job_id)
        existing = self.store.load_transaction(transaction_id)
        if existing is not None:
            return WorkflowSnapshot.from_dict(existing)
        snapshot = start_workflow(
            transaction_id=transaction_id,
            job_id=job_id,
            pinned_generation=pinned.generation,
            pinned_fingerprint=pinned.profile_fingerprint,
            pinned_sha256=pinned.profile_sha256,
        )
        self.store.save_transaction(snapshot.as_dict())
        return snapshot

    def complete_print(
        self, job_id: str, evidence: PrintCompletionEvidence
    ) -> WorkflowSnapshot:
        snapshot = self._load_for_job(job_id)
        updated = print_completed(snapshot, evidence)
        self.store.save_transaction(updated.as_dict())
        return updated

    def offer(self, job_id: str) -> WorkflowSnapshot | None:
        snapshot = self._load_for_job(job_id)
        return snapshot if snapshot.state == WorkflowState.OFFERED else None

    def keep_current(self, job_id: str) -> WorkflowSnapshot:
        snapshot = self._load_for_job(job_id)
        if snapshot.state == WorkflowState.KEPT_CURRENT:
            return snapshot
        updated = choose_keep_current(snapshot)
        self.store.save_transaction(updated.as_dict())
        self.store.mark_job_resolved(job_id)
        return updated

    def accept_recalibration(self, job_id: str) -> WorkflowSnapshot:
        snapshot = self._load_for_job(job_id)
        updated = choose_create_and_apply(snapshot)
        self.store.save_transaction(updated.as_dict())
        return self.resume(job_id)

    def approve_validated_mesh(self, job_id: str) -> WorkflowSnapshot:
        snapshot = self._load_for_job(job_id)
        updated = approve_validated_mesh(snapshot)
        self.store.save_transaction(updated.as_dict())
        return self.resume(job_id)

    def retry(self, job_id: str) -> WorkflowSnapshot:
        snapshot = self._load_for_job(job_id)
        updated = retry_failed(snapshot)
        self.store.save_transaction(updated.as_dict())
        return self.resume(job_id)

    def cancel_and_keep_current(self, job_id: str) -> WorkflowSnapshot:
        snapshot = self._load_for_job(job_id)
        if snapshot.state in (
            WorkflowState.KEPT_CURRENT,
            WorkflowState.CANCELED,
        ):
            return snapshot
        updated = cancel_and_keep_current(snapshot)
        self.store.save_transaction(updated.as_dict())
        self.store.mark_job_resolved(job_id)
        return updated

    def resume(self, job_id: str) -> WorkflowSnapshot:
        snapshot = self._load_for_job(job_id)
        while snapshot.state not in TERMINAL_STATES:
            if snapshot.state == WorkflowState.WAITING_FOR_COMPLETION:
                break
            if snapshot.state == WorkflowState.OFFERED:
                break
            if snapshot.state == WorkflowState.AWAITING_APPROVAL:
                break
            if snapshot.state == WorkflowState.FAILED:
                break
            failure_base = snapshot
            try:
                if snapshot.state == WorkflowState.SCANNING:
                    outcome = self.adapter.scan(snapshot)
                    updated = scan_completed(
                        snapshot, ok=outcome.ok, detail=outcome.detail
                    )
                elif snapshot.state == WorkflowState.SYNCING:
                    outcome = self.adapter.sync(snapshot)
                    updated = sync_completed(
                        snapshot, ok=outcome.ok, detail=outcome.detail
                    )
                elif snapshot.state == WorkflowState.ANALYZING:
                    analysis = self.adapter.analyze(snapshot)
                    updated = analysis_completed(
                        snapshot,
                        ok=analysis.ok,
                        candidate_fingerprint=analysis.candidate_fingerprint,
                        candidate_sha256=analysis.candidate_sha256,
                        candidate_profile_json=analysis.candidate_profile_json,
                        detail=analysis.detail,
                        candidate_change_json=analysis.candidate_change_json,
                    )
                elif snapshot.state == WorkflowState.VALIDATING:
                    analysis = AnalysisOutcome(
                        True,
                        snapshot.candidate_fingerprint,
                        snapshot.candidate_sha256,
                        snapshot.candidate_profile_json,
                    )
                    validation = self.adapter.validate(snapshot, analysis)
                    self._validation_outcomes[snapshot.transaction_id] = validation
                    updated = validation_completed(
                        snapshot,
                        passed=validation.passed,
                        reasons=validation.reasons,
                        validation_json=validation.validation_json,
                    )
                elif snapshot.state == WorkflowState.ACTIVATING:
                    started = activation_started(snapshot)
                    self.store.save_transaction(started.as_dict())
                    failure_base = started
                    generation = self.store.activate_validated(
                        transaction_id=snapshot.transaction_id,
                        job_id=snapshot.job_id,
                        candidate_fingerprint=snapshot.candidate_fingerprint,
                        candidate_sha256=snapshot.candidate_sha256,
                        profile_json=snapshot.candidate_profile_json,
                        validation_json=snapshot.validation_json,
                        baseline_sha256=snapshot.pinned_sha256,
                    )
                    updated = activation_completed(started, generation=generation)
                else:
                    raise WorkflowError(
                        "unsupported resumable state %s" % snapshot.state.value
                    )
            except Exception as error:  # adapter failures become durable state
                updated = _failed(
                    failure_base, "%s: %s" % (type(error).__name__, error)
                )
            self.store.save_transaction(updated.as_dict())
            snapshot = WorkflowSnapshot.from_dict(
                self.store.load_transaction(snapshot.transaction_id)
            )
            if snapshot.state in TERMINAL_STATES:
                self.store.mark_job_resolved(snapshot.job_id)
        return snapshot

    def _load_for_job(self, job_id: str) -> WorkflowSnapshot:
        transaction_id = self.transaction_id_factory(job_id)
        data = self.store.load_transaction(transaction_id)
        if data is None:
            raise WorkflowError("no post-print workflow for job %s" % job_id)
        return WorkflowSnapshot.from_dict(data)


__all__ = [
    "AnalysisOutcome",
    "PrintCompletionEvidence",
    "StageOutcome",
    "SyntheticWorkflowAdapter",
    "ValidationOutcome",
    "WorkflowAdapter",
    "WorkflowCoordinator",
    "WorkflowError",
    "WorkflowSnapshot",
    "WorkflowState",
    "analysis_completed",
    "approve_validated_mesh",
    "activation_completed",
    "activation_started",
    "cancel_and_keep_current",
    "choose_create_and_apply",
    "choose_keep_current",
    "print_completed",
    "retry_failed",
    "scan_completed",
    "start_workflow",
    "sync_completed",
    "validation_completed",
]
