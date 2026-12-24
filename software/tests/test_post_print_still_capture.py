"""Read-only checksummed camera still capture tests."""

from __future__ import annotations

import hashlib
from io import BytesIO
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
import json
from pathlib import Path
import sys
import tempfile
import threading
import unittest

from PIL import Image


ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "software"))

from converter_core.post_print.still_capture import (
    StillCaptureError,
    capture_camera_still,
)


def jpeg_bytes(width=32, height=24, colour=(30, 60, 90)):
    output = BytesIO()
    Image.new("RGB", (width, height), colour).save(output, format="JPEG", quality=80)
    return output.getvalue()


class _Handler(BaseHTTPRequestHandler):
    payload = b""
    content_type = "image/jpeg"
    requests = []

    def do_GET(self):
        type(self).requests.append((self.command, self.path))
        self.send_response(200)
        self.send_header("Content-Type", self.content_type)
        self.send_header("Content-Length", str(len(self.payload)))
        self.end_headers()
        self.wfile.write(self.payload)

    def log_message(self, *_args):
        pass


class StillCaptureTests(unittest.TestCase):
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
        self.temporary = tempfile.TemporaryDirectory(prefix="still-capture-")
        self.addCleanup(self.temporary.cleanup)
        _Handler.payload = jpeg_bytes()
        _Handler.content_type = "image/jpeg"
        _Handler.requests = []

    def test_capture_writes_checksummed_jpeg_and_metadata_with_get_only(self):
        record = capture_camera_still(
            self.url,
            self.temporary.name,
            capture_id="bed-check-001",
        )
        image_path = Path(record.image_path)
        metadata_path = Path(record.metadata_path)
        self.assertTrue(image_path.is_file())
        self.assertTrue(metadata_path.is_file())
        self.assertEqual(record.image_width, 32)
        self.assertEqual(record.image_height, 24)
        self.assertEqual(
            record.image_sha256,
            hashlib.sha256(image_path.read_bytes()).hexdigest(),
        )
        document = json.loads(metadata_path.read_text(encoding="utf-8"))
        self.assertEqual(document["capture_id"], "bed-check-001")
        self.assertFalse(document["motion_commanded"])
        self.assertEqual(_Handler.requests, [("GET", "/camera/frame.jpg")])
        self.assertFalse(list(Path(self.temporary.name).glob("*.part")))

    def test_non_jpeg_and_oversized_payloads_are_rejected(self):
        _Handler.payload = b"not a camera image"
        _Handler.content_type = "text/plain"
        with self.assertRaisesRegex(StillCaptureError, "not image/jpeg"):
            capture_camera_still(
                self.url,
                self.temporary.name,
                capture_id="bad-type",
            )
        _Handler.payload = jpeg_bytes()
        _Handler.content_type = "image/jpeg"
        with self.assertRaisesRegex(StillCaptureError, "size limit"):
            capture_camera_still(
                self.url,
                self.temporary.name,
                capture_id="too-big",
                maximum_bytes=10,
            )
        self.assertEqual(list(Path(self.temporary.name).iterdir()), [])
        with self.assertRaisesRegex(ValueError, "unsupported characters"):
            capture_camera_still(
                self.url,
                self.temporary.name,
                capture_id="../escape",
            )


if __name__ == "__main__":
    unittest.main()
