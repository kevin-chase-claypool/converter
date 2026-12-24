"""Durable, restart-safe synthetic workflow/generation storage.

SQLite is used as a small transactional state store.  The module never loads
or activates a profile in the converter or on the Pi; it records the pinning
and promotion transaction that a future integration adapter can rely on.
"""

from __future__ import annotations

from contextlib import contextmanager
from dataclasses import dataclass
import json
from pathlib import Path
import sqlite3
from typing import Any, Iterator

from .models import require_sha256, require_text, sha256_canonical


class WorkflowStoreError(RuntimeError):
    """Base error for durable workflow-store conflicts."""


class WorkflowStoreConflict(WorkflowStoreError):
    """A request conflicts with durable state."""


class WorkflowStoreNotFound(WorkflowStoreError):
    """A requested job, generation or transaction does not exist."""


@dataclass(frozen=True)
class ApprovedGeneration:
    generation: int
    profile_fingerprint: str
    profile_sha256: str
    profile_json: str
    validation_json: str
    created_sequence: int


@dataclass(frozen=True)
class PinnedJob:
    job_id: str
    generation: int
    profile_fingerprint: str
    profile_sha256: str
    resolved: bool
    created_sequence: int


class WorkflowStore:
    """SQLite-backed pins, workflow snapshots and atomic profile promotion."""

    def __init__(self, path: str | Path):
        self.path = ":memory:" if str(path) == ":memory:" else str(Path(path))
        if self.path != ":memory:":
            Path(self.path).parent.mkdir(parents=True, exist_ok=True)
        self._connection = sqlite3.connect(
            self.path,
            timeout=10.0,
            isolation_level=None,
            check_same_thread=False,
        )
        self._connection.row_factory = sqlite3.Row
        self._connection.execute("PRAGMA foreign_keys=ON")
        if self.path != ":memory:":
            self._connection.execute("PRAGMA journal_mode=WAL")
            self._connection.execute("PRAGMA synchronous=FULL")
        self._create_schema()

    def close(self) -> None:
        self._connection.close()

    def __enter__(self) -> "WorkflowStore":
        return self

    def __exit__(self, *_args) -> None:
        self.close()

    def _create_schema(self) -> None:
        self._connection.executescript(
            """
            CREATE TABLE IF NOT EXISTS meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS generations (
                generation INTEGER PRIMARY KEY,
                profile_fingerprint TEXT NOT NULL,
                profile_sha256 TEXT NOT NULL,
                profile_json TEXT NOT NULL,
                validation_json TEXT NOT NULL,
                created_sequence INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS jobs (
                job_id TEXT PRIMARY KEY,
                pinned_generation INTEGER NOT NULL,
                pinned_fingerprint TEXT NOT NULL,
                pinned_sha256 TEXT NOT NULL,
                resolved INTEGER NOT NULL DEFAULT 0,
                created_sequence INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS transactions (
                transaction_id TEXT PRIMARY KEY,
                job_id TEXT NOT NULL UNIQUE REFERENCES jobs(job_id),
                state TEXT NOT NULL,
                revision INTEGER NOT NULL,
                payload_json TEXT NOT NULL,
                updated_sequence INTEGER NOT NULL
            );
            CREATE TABLE IF NOT EXISTS activations (
                transaction_id TEXT PRIMARY KEY,
                job_id TEXT NOT NULL REFERENCES jobs(job_id),
                generation INTEGER NOT NULL REFERENCES generations(generation) ON DELETE CASCADE,
                candidate_fingerprint TEXT NOT NULL,
                candidate_sha256 TEXT NOT NULL,
                created_sequence INTEGER NOT NULL
            );
            """
        )

    @contextmanager
    def _write(self) -> Iterator[sqlite3.Connection]:
        connection = self._connection
        connection.execute("BEGIN IMMEDIATE")
        try:
            yield connection
        except BaseException:
            connection.execute("ROLLBACK")
            raise
        else:
            connection.execute("COMMIT")

    def _next_sequence(self, connection: sqlite3.Connection) -> int:
        row = connection.execute(
            "SELECT value FROM meta WHERE key='sequence'"
        ).fetchone()
        value = 0 if row is None else int(row["value"]) + 1
        connection.execute(
            "INSERT INTO meta(key,value) VALUES('sequence',?) "
            "ON CONFLICT(key) DO UPDATE SET value=excluded.value",
            (str(value),),
        )
        return value

    def ensure_initial_generation(
        self,
        *,
        generation: int = 0,
        profile_fingerprint: str,
        profile_sha256: str,
        profile_json: str = "{}",
        validation_json: str = "{}",
    ) -> ApprovedGeneration:
        generation = self._generation_value(generation)
        fingerprint = require_text(profile_fingerprint, "profile fingerprint")
        sha256 = require_sha256(profile_sha256, "profile")
        self._json_text(profile_json, "profile JSON")
        self._json_text(validation_json, "validation JSON")
        with self._write() as connection:
            current = self._current_row(connection)
            if current is not None:
                if (
                    int(current["generation"]) != generation
                    or current["profile_fingerprint"] != fingerprint
                    or current["profile_sha256"] != sha256
                ):
                    raise WorkflowStoreConflict(
                        "store is already initialized with a different current generation"
                    )
                return self._generation_from_row(current)
            sequence = self._next_sequence(connection)
            connection.execute(
                "INSERT INTO generations(generation,profile_fingerprint,profile_sha256,"
                "profile_json,validation_json,created_sequence) VALUES(?,?,?,?,?,?)",
                (generation, fingerprint, sha256, profile_json, validation_json, sequence),
            )
            connection.execute(
                "INSERT INTO meta(key,value) VALUES('current_generation',?)",
                (str(generation),),
            )
            row = connection.execute(
                "SELECT * FROM generations WHERE generation=?", (generation,)
            ).fetchone()
            return self._generation_from_row(row)

    def pin_job(
        self, job_id: str, *, generation: int | None = None
    ) -> PinnedJob:
        job_id = require_text(job_id, "job ID")
        with self._write() as connection:
            existing = connection.execute(
                "SELECT * FROM jobs WHERE job_id=?", (job_id,)
            ).fetchone()
            selected = (
                self._current_row(connection)
                if generation is None
                else connection.execute(
                    "SELECT * FROM generations WHERE generation=?",
                    (self._generation_value(generation),),
                ).fetchone()
            )
            if selected is None:
                raise WorkflowStoreNotFound("approved generation does not exist")
            if existing is not None:
                if (
                    int(existing["pinned_generation"]) != int(selected["generation"])
                    or existing["pinned_fingerprint"]
                    != selected["profile_fingerprint"]
                    or existing["pinned_sha256"] != selected["profile_sha256"]
                ):
                    raise WorkflowStoreConflict(
                        "job is already pinned to a different profile generation"
                    )
                return self._job_from_row(existing)
            sequence = self._next_sequence(connection)
            connection.execute(
                "INSERT INTO jobs(job_id,pinned_generation,pinned_fingerprint,"
                "pinned_sha256,resolved,created_sequence) VALUES(?,?,?,?,0,?)",
                (
                    job_id,
                    int(selected["generation"]),
                    selected["profile_fingerprint"],
                    selected["profile_sha256"],
                    sequence,
                ),
            )
            row = connection.execute(
                "SELECT * FROM jobs WHERE job_id=?", (job_id,)
            ).fetchone()
            return self._job_from_row(row)

    def get_job(self, job_id: str) -> PinnedJob:
        row = self._connection.execute(
            "SELECT * FROM jobs WHERE job_id=?", (job_id,)
        ).fetchone()
        if row is None:
            raise WorkflowStoreNotFound("job %s is not pinned" % job_id)
        return self._job_from_row(row)

    def verify_job_pin(
        self,
        job_id: str,
        *,
        generation: int,
        profile_fingerprint: str,
        profile_sha256: str,
    ) -> bool:
        job = self.get_job(job_id)
        return (
            job.generation == int(generation)
            and job.profile_fingerprint == profile_fingerprint
            and job.profile_sha256 == profile_sha256
        )

    def mark_job_resolved(self, job_id: str) -> None:
        with self._write() as connection:
            cursor = connection.execute(
                "UPDATE jobs SET resolved=1 WHERE job_id=?", (job_id,)
            )
            if cursor.rowcount != 1:
                raise WorkflowStoreNotFound("job %s is not pinned" % job_id)

    def list_unresolved_jobs(self) -> tuple[PinnedJob, ...]:
        rows = self._connection.execute(
            "SELECT * FROM jobs WHERE resolved=0 ORDER BY created_sequence,job_id"
        ).fetchall()
        return tuple(self._job_from_row(row) for row in rows)

    def current_generation(self) -> ApprovedGeneration:
        row = self._current_row(self._connection)
        if row is None:
            raise WorkflowStoreNotFound("store has no current approved generation")
        return self._generation_from_row(row)

    def approved_generations(self) -> tuple[ApprovedGeneration, ...]:
        rows = self._connection.execute(
            "SELECT * FROM generations ORDER BY generation DESC"
        ).fetchall()
        return tuple(self._generation_from_row(row) for row in rows)

    def save_transaction(self, payload: dict[str, Any]) -> None:
        transaction_id = require_text(payload.get("transaction_id"), "transaction ID")
        job_id = require_text(payload.get("job_id"), "job ID")
        state = require_text(payload.get("state"), "workflow state")
        revision = payload.get("revision")
        if isinstance(revision, bool) or int(revision) != revision or int(revision) < 0:
            raise ValueError("transaction revision must be a non-negative integer")
        revision = int(revision)
        payload_json = json.dumps(payload, sort_keys=True, separators=(",", ":"))
        with self._write() as connection:
            job = connection.execute(
                "SELECT * FROM jobs WHERE job_id=?", (job_id,)
            ).fetchone()
            if job is None:
                raise WorkflowStoreConflict(
                    "transaction job is not pinned in the store"
                )
            existing = connection.execute(
                "SELECT * FROM transactions WHERE transaction_id=?",
                (transaction_id,),
            ).fetchone()
            if existing is not None:
                if existing["job_id"] != job_id:
                    raise WorkflowStoreConflict(
                        "transaction ID is already assigned to another job"
                    )
                existing_payload = json.loads(existing["payload_json"])
                if revision < int(existing["revision"]):
                    raise WorkflowStoreConflict(
                        "stale transaction revision cannot overwrite newer state"
                    )
                if revision == int(existing["revision"]):
                    if payload_json != existing["payload_json"]:
                        raise WorkflowStoreConflict(
                            "same transaction revision has different content"
                        )
                    return
            sequence = self._next_sequence(connection)
            connection.execute(
                "INSERT INTO transactions(transaction_id,job_id,state,revision,"
                "payload_json,updated_sequence) VALUES(?,?,?,?,?,?) "
                "ON CONFLICT(transaction_id) DO UPDATE SET state=excluded.state,"
                "revision=excluded.revision,payload_json=excluded.payload_json,"
                "updated_sequence=excluded.updated_sequence",
                (
                    transaction_id,
                    job_id,
                    state,
                    revision,
                    payload_json,
                    sequence,
                ),
            )

    def load_transaction(self, transaction_id: str) -> dict[str, Any] | None:
        row = self._connection.execute(
            "SELECT payload_json FROM transactions WHERE transaction_id=?",
            (transaction_id,),
        ).fetchone()
        return None if row is None else json.loads(row["payload_json"])

    def transaction_for_job(self, job_id: str) -> dict[str, Any] | None:
        row = self._connection.execute(
            "SELECT payload_json FROM transactions WHERE job_id=?", (job_id,)
        ).fetchone()
        return None if row is None else json.loads(row["payload_json"])

    def list_transaction_states(self) -> tuple[tuple[str, str], ...]:
        rows = self._connection.execute(
            "SELECT transaction_id,state FROM transactions ORDER BY updated_sequence"
        ).fetchall()
        return tuple((row["transaction_id"], row["state"]) for row in rows)

    def activate_validated(
        self,
        *,
        transaction_id: str,
        job_id: str,
        candidate_fingerprint: str,
        candidate_sha256: str,
        profile_json: str,
        validation_json: str,
        baseline_sha256: str,
    ) -> int:
        """Atomically store N+1 and make it current; idempotent per transaction."""
        transaction_id = require_text(transaction_id, "transaction ID")
        job_id = require_text(job_id, "job ID")
        fingerprint = require_text(candidate_fingerprint, "candidate fingerprint")
        sha256 = require_sha256(candidate_sha256, "candidate profile")
        baseline = require_sha256(baseline_sha256, "baseline profile")
        self._json_text(profile_json, "profile JSON")
        self._json_text(validation_json, "validation JSON")
        with self._write() as connection:
            prior = connection.execute(
                "SELECT * FROM activations WHERE transaction_id=?",
                (transaction_id,),
            ).fetchone()
            if prior is not None:
                if (
                    prior["job_id"] != job_id
                    or prior["candidate_fingerprint"] != fingerprint
                    or prior["candidate_sha256"] != sha256
                ):
                    raise WorkflowStoreConflict(
                        "transaction was already activated with different content"
                    )
                return int(prior["generation"])
            job = connection.execute(
                "SELECT * FROM jobs WHERE job_id=?", (job_id,)
            ).fetchone()
            if job is None:
                raise WorkflowStoreNotFound("job is not pinned")
            if int(job["resolved"]) != 0:
                raise WorkflowStoreConflict(
                    "a resolved job cannot activate a new generation"
                )
            if job["pinned_sha256"] != baseline:
                raise WorkflowStoreConflict(
                    "candidate baseline does not match the job's pinned profile"
                )
            transaction = connection.execute(
                "SELECT * FROM transactions WHERE transaction_id=? AND job_id=?",
                (transaction_id, job_id),
            ).fetchone()
            if transaction is None:
                raise WorkflowStoreConflict(
                    "activation requires a persisted workflow transaction"
                )
            payload = json.loads(transaction["payload_json"])
            if (
                payload.get("validation_passed") is not True
                or payload.get("candidate_sha256") != sha256
                or payload.get("pinned_sha256") != baseline
            ):
                raise WorkflowStoreConflict(
                    "activation requires matching passing validation state"
                )
            current = self._current_row(connection)
            if current is None:
                raise WorkflowStoreNotFound("store has no current generation")
            generation = int(current["generation"]) + 1
            sequence = self._next_sequence(connection)
            connection.execute(
                "INSERT INTO generations(generation,profile_fingerprint,profile_sha256,"
                "profile_json,validation_json,created_sequence) VALUES(?,?,?,?,?,?)",
                (generation, fingerprint, sha256, profile_json, validation_json, sequence),
            )
            connection.execute(
                "INSERT INTO activations(transaction_id,job_id,generation,"
                "candidate_fingerprint,candidate_sha256,created_sequence) "
                "VALUES(?,?,?,?,?,?)",
                (
                    transaction_id,
                    job_id,
                    generation,
                    fingerprint,
                    sha256,
                    sequence,
                ),
            )
            connection.execute(
                "UPDATE meta SET value=? WHERE key='current_generation'",
                (str(generation),),
            )
            connection.execute(
                "UPDATE jobs SET resolved=1 WHERE job_id=?", (job_id,)
            )
            self._prune_locked(connection, generation)
            return generation

    def prune_generations(self) -> tuple[int, ...]:
        with self._write() as connection:
            current = self._current_row(connection)
            if current is None:
                return ()
            return self._prune_locked(connection, int(current["generation"]))

    def _prune_locked(
        self, connection: sqlite3.Connection, current_generation: int
    ) -> tuple[int, ...]:
        oldest_retained = current_generation - 2
        candidates = connection.execute(
            "SELECT g.generation FROM generations g "
            "WHERE g.generation < ? AND NOT EXISTS "
            "(SELECT 1 FROM jobs j WHERE j.resolved=0 "
            "AND j.pinned_generation=g.generation) "
            "ORDER BY g.generation",
            (oldest_retained,),
        ).fetchall()
        removed = []
        for row in candidates:
            generation = int(row["generation"])
            connection.execute(
                "DELETE FROM generations WHERE generation=?", (generation,)
            )
            removed.append(generation)
        return tuple(removed)

    def _current_row(self, connection: sqlite3.Connection):
        row = connection.execute(
            "SELECT value FROM meta WHERE key='current_generation'"
        ).fetchone()
        if row is None:
            return None
        return connection.execute(
            "SELECT * FROM generations WHERE generation=?", (int(row["value"]),)
        ).fetchone()

    @staticmethod
    def _generation_value(value: Any) -> int:
        if isinstance(value, bool) or int(value) != value or int(value) < 0:
            raise ValueError("generation must be a non-negative integer")
        return int(value)

    @staticmethod
    def _json_text(value: Any, name: str) -> None:
        if not isinstance(value, str):
            raise ValueError("%s must be JSON text" % name)
        try:
            json.loads(value)
        except json.JSONDecodeError as error:
            raise ValueError("%s is not valid JSON" % name) from error

    @staticmethod
    def _generation_from_row(row: sqlite3.Row) -> ApprovedGeneration:
        return ApprovedGeneration(
            generation=int(row["generation"]),
            profile_fingerprint=row["profile_fingerprint"],
            profile_sha256=row["profile_sha256"],
            profile_json=row["profile_json"],
            validation_json=row["validation_json"],
            created_sequence=int(row["created_sequence"]),
        )

    @staticmethod
    def _job_from_row(row: sqlite3.Row) -> PinnedJob:
        return PinnedJob(
            job_id=row["job_id"],
            generation=int(row["pinned_generation"]),
            profile_fingerprint=row["pinned_fingerprint"],
            profile_sha256=row["pinned_sha256"],
            resolved=bool(row["resolved"]),
            created_sequence=int(row["created_sequence"]),
        )


__all__ = [
    "ApprovedGeneration",
    "PinnedJob",
    "WorkflowStore",
    "WorkflowStoreConflict",
    "WorkflowStoreError",
    "WorkflowStoreNotFound",
]
