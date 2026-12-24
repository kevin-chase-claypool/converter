"""Bounded, read-only camera still sequences with durable checksums."""

from __future__ import annotations

from dataclasses import dataclass
from datetime import datetime, timezone
import json
from pathlib import Path
import time as time_module

from .models import finite, require_text, sha256_canonical
from .still_capture import (
    CAPTURE_ID,
    CameraStillRecord,
    StillCaptureError,
    capture_camera_still,
)


CAPTURE_SESSION_SCHEMA = "xytheta-camera-capture-session-v1"
MAXIMUM_CAPTURES = 1000


class CaptureSessionError(RuntimeError):
    """A bounded sequence stopped after its manifest was made durable."""

    def __init__(self, message: str, manifest: "CaptureSessionManifest"):
        super().__init__(message)
        self.manifest = manifest


@dataclass(frozen=True)
class CaptureSessionManifest:
    session_id: str
    source_url: str
    output_dir: str
    manifest_path: str
    started_at: str
    completed_at: str
    requested_count: int
    interval_seconds: float
    records: tuple[CameraStillRecord, ...]
    failure: dict | None = None

    @property
    def completed_count(self) -> int:
        return len(self.records)

    @property
    def status(self) -> str:
        return "failed" if self.failure is not None else "complete"

    def as_dict(self) -> dict:
        return {
            "schema": CAPTURE_SESSION_SCHEMA,
            "session_id": self.session_id,
            "source_url": self.source_url,
            "output_dir": self.output_dir,
            "manifest_path": self.manifest_path,
            "started_at": self.started_at,
            "completed_at": self.completed_at,
            "requested_count": self.requested_count,
            "completed_count": self.completed_count,
            "interval_seconds": self.interval_seconds,
            "status": self.status,
            "records": [record.as_dict() for record in self.records],
            "failure": dict(self.failure) if self.failure is not None else None,
            "motion_commanded": False,
        }

    @property
    def sha256(self) -> str:
        return sha256_canonical(self.as_dict())

    def to_json(self) -> str:
        return json.dumps(self.as_dict(), indent=2, sort_keys=True) + "\n"


def _timestamp() -> str:
    return datetime.now(timezone.utc).isoformat().replace("+00:00", "Z")


def capture_camera_session(
    url: str,
    output_dir: str | Path,
    *,
    session_id: str,
    count: int,
    interval_seconds: float = 1.0,
    timeout_seconds: float = 5.0,
    maximum_bytes: int = 8 * 1024 * 1024,
    opener=None,
    sleeper=time_module.sleep,
) -> CaptureSessionManifest:
    """GET a bounded sequence of JPEGs, one at a time, and write one manifest.

    The routine never commands motion or changes camera controls.  A failed
    request records the completed prefix in a durable ``failed`` manifest and
    raises :class:`CaptureSessionError` carrying that manifest.
    """

    session_id = require_text(session_id, "session ID")
    if not CAPTURE_ID.fullmatch(session_id) or len(session_id) > 80:
        raise ValueError("session ID contains unsupported characters or is too long")
    if isinstance(count, bool) or int(count) != count:
        raise ValueError("capture count must be an integer")
    count = int(count)
    if count < 1 or count > MAXIMUM_CAPTURES:
        raise ValueError(
            "capture count must be between 1 and %d" % MAXIMUM_CAPTURES
        )
    interval = finite(interval_seconds, "interval seconds")
    if interval < 0.0 or interval > 3600.0:
        raise ValueError("interval seconds must be between 0 and 3600")
    if not isinstance(url, str) or not url.strip():
        raise ValueError("camera URL must be a non-empty string")

    session_dir = Path(output_dir) / session_id
    if session_dir.exists() and any(session_dir.iterdir()):
        raise ValueError("capture session directory is not empty: %s" % session_dir)
    manifest_path = session_dir / "session.json"
    started_at = _timestamp()
    records: list[CameraStillRecord] = []
    failure = None

    for index in range(1, count + 1):
        capture_id = "%s-%03d" % (session_id, index)
        try:
            kwargs = {
                "capture_id": capture_id,
                "timeout_seconds": timeout_seconds,
                "maximum_bytes": maximum_bytes,
            }
            if opener is not None:
                kwargs["opener"] = opener
            records.append(
                capture_camera_still(url, session_dir, **kwargs)
            )
        except (StillCaptureError, OSError) as error:
            failure = {
                "index": index,
                "capture_id": capture_id,
                "message": str(error),
            }
            break
        if index < count and interval > 0.0:
            sleeper(interval)

    manifest = CaptureSessionManifest(
        session_id=session_id,
        source_url=url,
        output_dir=str(session_dir),
        manifest_path=str(manifest_path),
        started_at=started_at,
        completed_at=_timestamp(),
        requested_count=count,
        interval_seconds=interval,
        records=tuple(records),
        failure=failure,
    )
    session_dir.mkdir(parents=True, exist_ok=True)
    part_path = manifest_path.with_suffix(".json.part")
    part_path.write_text(manifest.to_json(), encoding="utf-8", newline="\n")
    part_path.replace(manifest_path)
    if failure is not None:
        raise CaptureSessionError(
            "camera capture session stopped at image %d: %s"
            % (failure["index"], failure["message"]),
            manifest,
        )
    return manifest


__all__ = [
    "CAPTURE_SESSION_SCHEMA",
    "MAXIMUM_CAPTURES",
    "CaptureSessionError",
    "CaptureSessionManifest",
    "capture_camera_session",
]
