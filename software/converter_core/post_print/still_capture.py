"""Read-only checksummed still capture for camera commissioning evidence."""

from __future__ import annotations

from dataclasses import dataclass
from datetime import datetime, timezone
from io import BytesIO
import json
from pathlib import Path
import re
from urllib.error import HTTPError, URLError
from urllib.request import Request, urlopen

from PIL import Image

from .models import require_sha256, require_text, sha256_bytes


CAPTURE_SCHEMA = "xytheta-camera-still-capture-v1"
CAPTURE_ID = re.compile(r"^[A-Za-z0-9][A-Za-z0-9_.-]{0,95}$")


class StillCaptureError(RuntimeError):
    """A read-only still could not be acquired or validated."""


@dataclass(frozen=True)
class CameraStillRecord:
    capture_id: str
    source_url: str
    captured_at: str
    image_path: str
    metadata_path: str
    byte_count: int
    image_sha256: str
    image_width: int
    image_height: int
    image_format: str = "JPEG"

    def as_dict(self) -> dict:
        return {
            "schema": CAPTURE_SCHEMA,
            "capture_id": self.capture_id,
            "source_url": self.source_url,
            "captured_at": self.captured_at,
            "image_path": self.image_path,
            "byte_count": self.byte_count,
            "image_sha256": self.image_sha256,
            "image_width": self.image_width,
            "image_height": self.image_height,
            "image_format": self.image_format,
            "motion_commanded": False,
        }

    def to_json(self) -> str:
        return json.dumps(self.as_dict(), indent=2, sort_keys=True) + "\n"


def capture_camera_still(
    url: str,
    output_dir: str | Path,
    *,
    capture_id: str,
    timeout_seconds: float = 5.0,
    maximum_bytes: int = 8 * 1024 * 1024,
    opener=urlopen,
) -> CameraStillRecord:
    """GET one JPEG, validate it and atomically store image plus metadata."""
    url = require_text(url, "camera URL")
    capture_id = require_text(capture_id, "capture ID")
    if not CAPTURE_ID.fullmatch(capture_id):
        raise ValueError("capture ID contains unsupported characters")
    if timeout_seconds <= 0.0:
        raise ValueError("capture timeout must be positive")
    if isinstance(maximum_bytes, bool) or int(maximum_bytes) < 1:
        raise ValueError("maximum capture bytes must be positive")

    request = Request(url, method="GET", headers={"Accept": "image/jpeg"})
    try:
        with opener(request, timeout=float(timeout_seconds)) as response:
            content_type = str(
                response.headers.get("Content-Type", "")
            ).split(";", 1)[0].strip().lower()
            if content_type != "image/jpeg":
                raise StillCaptureError(
                    "camera response is not image/jpeg: %s" % content_type
                )
            length_header = response.headers.get("Content-Length")
            if length_header and int(length_header) > int(maximum_bytes):
                raise StillCaptureError("camera JPEG exceeds size limit")
            data = response.read(int(maximum_bytes) + 1)
    except StillCaptureError:
        raise
    except (HTTPError, URLError, OSError, TimeoutError) as error:
        raise StillCaptureError("camera still request failed: %s" % error) from error
    if not data:
        raise StillCaptureError("camera returned an empty JPEG")
    if len(data) > int(maximum_bytes):
        raise StillCaptureError("camera JPEG exceeds size limit")
    try:
        with Image.open(BytesIO(data)) as image:
            image.load()
            if image.format != "JPEG":
                raise StillCaptureError(
                    "camera payload decoded as %s, not JPEG" % image.format
                )
            width, height = image.size
    except StillCaptureError:
        raise
    except Exception as error:
        raise StillCaptureError("camera payload is not a valid JPEG: %s" % error) from error
    if width < 1 or height < 1:
        raise StillCaptureError("camera JPEG has invalid dimensions")

    directory = Path(output_dir)
    directory.mkdir(parents=True, exist_ok=True)
    image_path = directory / (capture_id + ".jpg")
    metadata_path = directory / (capture_id + ".json")
    image_part = directory / (capture_id + ".jpg.part")
    metadata_part = directory / (capture_id + ".json.part")
    captured_at = datetime.now(timezone.utc).isoformat().replace("+00:00", "Z")
    record = CameraStillRecord(
        capture_id=capture_id,
        source_url=url,
        captured_at=captured_at,
        image_path=str(image_path),
        metadata_path=str(metadata_path),
        byte_count=len(data),
        image_sha256=sha256_bytes(data),
        image_width=width,
        image_height=height,
    )
    image_part.write_bytes(data)
    metadata_part.write_text(record.to_json(), encoding="utf-8", newline="\n")
    image_part.replace(image_path)
    metadata_part.replace(metadata_path)
    return record


__all__ = [
    "CAPTURE_SCHEMA",
    "CameraStillRecord",
    "StillCaptureError",
    "capture_camera_still",
]
