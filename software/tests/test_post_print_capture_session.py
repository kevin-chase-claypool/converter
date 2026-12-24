"""Read-only camera capture-session tests."""

from __future__ import annotations

import hashlib
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from io import BytesIO
import json
from pathlib import Path
import sys
import tempfile
import threading
import unittest

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.post_print.capture_session import (
    CAPTURE_SESSION_SCHEMA,
    CaptureSessionError,
    capture_camera_session,
)


def jpeg_bytes(red):
    output = BytesIO()
    Image.new("RGB", (32, 24), (red, 60, 90)).save(
        output, format="JPEG", quality=80
    )
    return output.getvalue()


class _Handler(BaseHTTPRequestHandler):
    requests = 0
    fail_after = None

    def do_GET(self):
        type(self).requests += 1
        if self.fail_after is not None and type(self).requests > self.fail_after:
            self.send_error(503, "camera unavailable")
            return
        payload = jpeg_bytes((type(self).requests * 37) % 256)
        self.send_response(200)
        self.send_header("Content-Type", "image/jpeg")
        self.send_header("Content-Length", str(len(payload)))
        self.end_headers()
        self.wfile.write(payload)

    def log_message(self, *_args):
        pass


class CaptureSessionTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.server = ThreadingHTTPServer(("127.0.0.1", 0), _Handler)
        cls.thread = threading.Thread(target=cls.server.serve_forever, daemon=True)
        cls.thread.start()
        cls.url = "http://127.0.0.1:%d/camera/frame.jpg" % cls.server.server_port

    @classmethod
    def tearDownClass(cls):
        cls.server.shutdown()
        cls.server.server_close()
        cls.thread.join(timeout=2)

    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(prefix="capture-session-")
        self.addCleanup(self.temporary.cleanup)
        _Handler.requests = 0
        _Handler.fail_after = None

    def test_sequential_capture_writes_checksummed_manifest(self):
        sleeps = []
        manifest = capture_camera_session(
            self.url,
            self.temporary.name,
            session_id="unmounted-electrical",
            count=3,
            interval_seconds=0.25,
            sleeper=sleeps.append,
        )
        session_dir = Path(self.temporary.name) / "unmounted-electrical"
        manifest_path = session_dir / "session.json"
        document = json.loads(manifest_path.read_text(encoding="utf-8"))
        self.assertEqual(document["schema"], CAPTURE_SESSION_SCHEMA)
        self.assertEqual(document["status"], "complete")
        self.assertEqual(document["completed_count"], 3)
        self.assertEqual(document["requested_count"], 3)
        self.assertFalse(document["motion_commanded"])
        self._assert_manifest_matches_files(session_dir, document)
        self.assertEqual(
            [record.capture_id for record in manifest.records],
            [
                "unmounted-electrical-001",
                "unmounted-electrical-002",
                "unmounted-electrical-003",
            ],
        )
        self.assertEqual(sleeps, [0.25, 0.25])
        self.assertEqual(_Handler.requests, 3)
        self.assertEqual(list(session_dir.glob("*.part")), [])

    def test_failed_capture_preserves_prefix_and_raises_with_manifest(self):
        _Handler.fail_after = 1
        sleeps = []
        with self.assertRaises(CaptureSessionError) as raised:
            capture_camera_session(
                self.url,
                self.temporary.name,
                session_id="failure-prefix",
                count=4,
                interval_seconds=0.1,
                sleeper=sleeps.append,
            )
        manifest = raised.exception.manifest
        self.assertEqual(manifest.status, "failed")
        self.assertEqual(manifest.completed_count, 1)
        self.assertEqual(manifest.failure["index"], 2)
        self.assertEqual(sleeps, [0.1])
        self.assertEqual(_Handler.requests, 2)
        session_dir = Path(self.temporary.name) / "failure-prefix"
        document = json.loads(
            (session_dir / "session.json").read_text(encoding="utf-8")
        )
        self.assertEqual(document["status"], "failed")
        self.assertEqual(document["failure"]["index"], 2)
        self._assert_manifest_matches_files(session_dir, document)

    def test_limits_and_nonempty_session_directory_are_rejected(self):
        for count in (0, 1001, True, 1.5):
            with self.assertRaises(ValueError):
                capture_camera_session(
                    self.url,
                    self.temporary.name,
                    session_id="bad-count",
                    count=count,
                )
        for interval in (-0.1, 3600.1, float("nan")):
            with self.assertRaises(ValueError):
                capture_camera_session(
                    self.url,
                    self.temporary.name,
                    session_id="bad-interval",
                    count=1,
                    interval_seconds=interval,
                )
        with self.assertRaisesRegex(ValueError, "unsupported"):
            capture_camera_session(
                self.url,
                self.temporary.name,
                session_id="../escape",
                count=1,
            )
        occupied = Path(self.temporary.name) / "occupied"
        occupied.mkdir()
        (occupied / "existing.txt").write_text("evidence", encoding="utf-8")
        with self.assertRaisesRegex(ValueError, "not empty"):
            capture_camera_session(
                self.url,
                self.temporary.name,
                session_id="occupied",
                count=1,
            )
        self.assertEqual(_Handler.requests, 0)

    def _assert_manifest_matches_files(self, session_dir, document):
        for record in document["records"]:
            image = session_dir / (record["capture_id"] + ".jpg")
            metadata = session_dir / (record["capture_id"] + ".json")
            self.assertTrue(image.is_file())
            self.assertTrue(metadata.is_file())
            self.assertEqual(
                record["image_sha256"],
                hashlib.sha256(image.read_bytes()).hexdigest(),
            )
            self.assertEqual(record["byte_count"], image.stat().st_size)
            self.assertFalse(record["motion_commanded"])


if __name__ == "__main__":
    unittest.main()
