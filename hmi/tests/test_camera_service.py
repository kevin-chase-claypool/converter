from __future__ import annotations

import importlib.util
import io
import json
from pathlib import Path
import socket
import sys
import threading
import time
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.error import HTTPError
from urllib.request import urlopen
from PIL import Image


HMI_ROOT = Path(__file__).resolve().parents[1]
SERVICE_PATH = HMI_ROOT / "pi" / "xytheta-camera-service.py"
spec = importlib.util.spec_from_file_location("xytheta_camera_service", SERVICE_PATH)
assert spec and spec.loader
camera_service = importlib.util.module_from_spec(spec)
sys.modules[spec.name] = camera_service
spec.loader.exec_module(camera_service)


STATUS_BODY = {
    "camera": [
        {
            "index": 0,
            "name": "OV5647",
            "resolution": {"width": 1920, "height": 1080},
            "frame_rate": 30,
            "format": 1,
            "quality": 80,
            "formats": [
                {
                    "id": 1,
                    "name": "JPEG",
                    "quality": {"min": 10, "max": 100, "step": 5, "default": 80},
                }
            ],
        }
    ]
}
JPEG_BODY = b"\xff\xd8\xff\xe0test-jpeg\xff\xd9"
MJPEG_BODY = (
    b"--frame\r\n"
    b"Content-Type: image/jpeg\r\n"
    b"X-Timestamp: 12345\r\n"
    b"Content-Length: 4\r\n\r\n"
    b"jpeg\r\n"
)


class FakeCameraHandler(BaseHTTPRequestHandler):
    requests: list[str] = []
    status_code = 200
    still_code = 200
    still_body = JPEG_BODY
    stream_code = 200
    stream_content_type = "multipart/x-mixed-replace; boundary=frame"
    stream_body = MJPEG_BODY
    status_delay_seconds = 0.0

    def do_GET(self) -> None:
        type(self).requests.append(self.path)
        if self.path == "/api/get_camera_info":
            if type(self).status_delay_seconds:
                time.sleep(type(self).status_delay_seconds)
            if type(self).status_code != 200:
                self.send_error(type(self).status_code)
                return
            self.send_bytes(
                200,
                "application/json",
                json.dumps(STATUS_BODY).encode("utf-8"),
            )
            return
        if self.path == "/api/capture_image?source=0":
            self.send_bytes(
                type(self).still_code,
                "image/jpeg",
                type(self).still_body,
                extra_headers={
                    "X-Timestamp": "12345",
                    "X-Capture-Id": "capture-7",
                    "X-Uptime-Ms": "9000",
                },
            )
            return
        if self.path == "/stream":
            self.send_bytes(
                type(self).stream_code,
                type(self).stream_content_type,
                type(self).stream_body,
            )
            return
        self.send_error(404)

    def send_bytes(
        self,
        status: int,
        content_type: str,
        content: bytes,
        *,
        extra_headers: dict[str, str] | None = None,
    ) -> None:
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(content)))
        for name, value in (extra_headers or {}).items():
            self.send_header(name, value)
        self.end_headers()
        self.wfile.write(content)

    def log_message(self, *_args) -> None:
        return


class LocalServer:
    def __init__(self, server):
        self.server = server
        self.thread = threading.Thread(
            target=self.server.serve_forever,
            kwargs={"poll_interval": 0.05},
            daemon=True,
        )

    @property
    def port(self) -> int:
        return self.server.server_port

    def __enter__(self):
        self.thread.start()
        return self

    def __exit__(self, exc_type, exc, traceback):
        self.server.shutdown()
        self.server.server_close()
        self.thread.join(timeout=5)


def unused_port() -> int:
    with socket.socket(socket.AF_INET, socket.SOCK_STREAM) as listener:
        listener.bind(("127.0.0.1", 0))
        return listener.getsockname()[1]


def make_gradient_jpeg(width: int, height: int) -> bytes:
    vertical = Image.linear_gradient("L").resize((width, height))
    horizontal = vertical.rotate(90, expand=True).resize((width, height))
    diagonal = Image.blend(horizontal, vertical, 0.5)
    image = Image.merge("RGB", (horizontal, vertical, diagonal))
    output = io.BytesIO()
    image.save(output, format="JPEG", quality=92)
    return output.getvalue()


def read_first_mjpeg_frame(response) -> bytes:
    data = bytearray()
    while b"\r\n\r\n" not in data:
        chunk = response.read(4096)
        if not chunk:
            raise AssertionError("MJPEG response ended before part headers")
        data.extend(chunk)
    header_end = data.index(b"\r\n\r\n") + 4
    headers = bytes(data[:header_end]).decode("ascii", errors="replace")
    length = None
    for line in headers.split("\r\n"):
        if line.casefold().startswith("content-length:"):
            length = int(line.split(":", 1)[1].strip())
            break
    if length is None:
        raise AssertionError("MJPEG part omitted Content-Length")
    while len(data) < header_end + length:
        chunk = response.read(header_end + length - len(data))
        if not chunk:
            raise AssertionError("MJPEG response ended inside first frame")
        data.extend(chunk)
    return bytes(data[header_end : header_end + length])


class CameraServiceTests(unittest.TestCase):
    def setUp(self) -> None:
        FakeCameraHandler.requests = []
        FakeCameraHandler.status_code = 200
        FakeCameraHandler.still_code = 200
        FakeCameraHandler.still_body = JPEG_BODY
        FakeCameraHandler.stream_code = 200
        FakeCameraHandler.stream_content_type = (
            "multipart/x-mixed-replace; boundary=frame"
        )
        FakeCameraHandler.stream_body = MJPEG_BODY
        FakeCameraHandler.status_delay_seconds = 0.0
        self.control = LocalServer(
            ThreadingHTTPServer(("127.0.0.1", 0), FakeCameraHandler)
        ).__enter__()
        self.stream = LocalServer(
            ThreadingHTTPServer(("127.0.0.1", 0), FakeCameraHandler)
        ).__enter__()
        self.services: list[tuple[LocalServer, object]] = []

    def tearDown(self) -> None:
        for local, service in reversed(self.services):
            service.shutdown()
            service.server_close()
            local.thread.join(timeout=5)
        self.stream.__exit__(None, None, None)
        self.control.__exit__(None, None, None)

    def start_service(self, config: camera_service.CameraConfig) -> str:
        server = camera_service.create_server(
            config,
            port=0,
            background_polling=False,
        )
        if config.enabled:
            server.camera_state.refresh(force=True)
        local = LocalServer(server).__enter__()
        self.services.append((local, server))
        return f"http://127.0.0.1:{local.port}"

    def enabled_config(self, **overrides) -> camera_service.CameraConfig:
        values = {
            "enabled": True,
            "host": "127.0.0.1",
            "control_port": self.control.port,
            "stream_port": self.stream.port,
            "http_timeout_ms": 1000,
            "stale_after_ms": 5000,
            "status_cache_ms": 0,
        }
        values.update(overrides)
        return camera_service.CameraConfig(**values)

    def test_disabled_default_makes_no_upstream_requests(self):
        service_url = self.start_service(
            self.enabled_config(enabled=False)
        )

        with urlopen(service_url + "/api/v1/status", timeout=5) as response:
            body = json.load(response)

        self.assertFalse(body["enabled"])
        self.assertEqual("Disabled", body["connectionState"])
        self.assertEqual([], body["sources"])
        self.assertEqual([], FakeCameraHandler.requests)

    def test_status_normalizes_device_information(self):
        service_url = self.start_service(self.enabled_config())

        with urlopen(service_url + "/api/v1/status", timeout=5) as response:
            body = json.load(response)

        self.assertEqual("Ready", body["connectionState"])
        self.assertTrue(body["enabled"])
        self.assertTrue(body["isFresh"])
        self.assertEqual("127.0.0.1:" + str(self.control.port), body["endpoint"])
        self.assertEqual(1920, body["sources"][0]["currentResolution"]["width"])
        self.assertEqual(1080, body["sources"][0]["currentResolution"]["height"])
        self.assertEqual("/api/v1/stream", body["sources"][0]["previewUri"])
        self.assertEqual(["/api/get_camera_info"], FakeCameraHandler.requests)

    def test_unreachable_device_is_reported_without_hiding_status_contract(self):
        service_url = self.start_service(
            self.enabled_config(
                control_port=unused_port(),
                http_timeout_ms=250,
            )
        )

        with urlopen(service_url + "/api/v1/status", timeout=5) as response:
            body = json.load(response)

        self.assertEqual("Unreachable", body["connectionState"])
        self.assertFalse(body["isFresh"])
        self.assertIsNotNone(body["lastError"])

    def test_background_poll_does_not_block_status_request(self):
        FakeCameraHandler.status_delay_seconds = 1.0
        config = self.enabled_config(
            http_timeout_ms=2000,
            stale_after_ms=5000,
            status_cache_ms=500,
        )
        server = camera_service.create_server(
            config,
            port=0,
            background_polling=True,
        )
        local = LocalServer(server).__enter__()
        self.services.append((local, server))

        started = time.monotonic()
        with urlopen(
            f"http://127.0.0.1:{local.port}/api/v1/status",
            timeout=2,
        ) as response:
            body = json.load(response)
        elapsed = time.monotonic() - started

        self.assertLess(elapsed, 0.5)
        self.assertEqual("Unreachable", body["connectionState"])

    def test_still_is_proxied_with_bounded_capture_metadata(self):
        service_url = self.start_service(self.enabled_config())

        with urlopen(service_url + "/api/v1/still", timeout=5) as response:
            body = response.read()
            self.assertEqual("image/jpeg", response.headers["Content-Type"])
            self.assertEqual("0", response.headers["X-Camera-Source-Index"])
            self.assertEqual("12345", response.headers["X-Camera-Device-Timestamp"])
            self.assertEqual("capture-7", response.headers["X-Camera-Capture-Id"])
            self.assertEqual("9000", response.headers["X-Camera-Device-Uptime-Ms"])

        self.assertEqual(JPEG_BODY, body)
        self.assertIn("/api/capture_image?source=0", FakeCameraHandler.requests)

    def test_oversized_still_is_rejected(self):
        FakeCameraHandler.still_body = b"x" * 2048
        service_url = self.start_service(
            self.enabled_config(maximum_still_bytes=1024)
        )

        with self.assertRaises(HTTPError) as raised:
            urlopen(service_url + "/api/v1/still", timeout=5)

        self.assertEqual(503, raised.exception.code)
        body = json.load(raised.exception)
        self.assertEqual("camera_unavailable", body["error"])

    def test_mjpeg_stream_is_proxied_without_buffering_the_complete_stream(self):
        service_url = self.start_service(self.enabled_config())

        with urlopen(service_url + "/api/v1/stream", timeout=5) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]
            no_buffer = response.headers["X-Accel-Buffering"]

        self.assertEqual(MJPEG_BODY, body)
        self.assertIn("multipart/x-mixed-replace", content_type)
        self.assertEqual("no", no_buffer)
        self.assertIn("/stream", FakeCameraHandler.requests)

    def test_polled_jpeg_stream_is_downscaled_for_preview_only(self):
        FakeCameraHandler.stream_content_type = "image/jpeg"
        FakeCameraHandler.stream_body = make_gradient_jpeg(1920, 1520)
        service_url = self.start_service(
            self.enabled_config(
                stream_poll_interval_ms=100,
                stream_preview_interval_ms=100,
                stream_preview_max_edge=960,
                stream_preview_jpeg_quality=75,
            )
        )

        with urlopen(service_url + "/api/v1/stream", timeout=5) as response:
            self.assertEqual(
                "1",
                response.headers["X-Camera-Preview-Transcoded"],
            )
            self.assertEqual(
                "960",
                response.headers["X-Camera-Preview-Max-Edge"],
            )
            self.assertEqual(
                "75",
                response.headers["X-Camera-Preview-JPEG-Quality"],
            )
            first = read_first_mjpeg_frame(response)

        with Image.open(io.BytesIO(first)) as preview:
            self.assertEqual((960, 760), preview.size)
        self.assertLess(len(first), len(FakeCameraHandler.stream_body))
        self.assertNotEqual(FakeCameraHandler.stream_body, first)

    def test_preview_transcoding_can_be_disabled_without_changing_jpeg(self):
        source = make_gradient_jpeg(640, 480)
        FakeCameraHandler.stream_content_type = "image/jpeg"
        FakeCameraHandler.stream_body = source
        service_url = self.start_service(
            self.enabled_config(
                stream_preview_enabled=False,
                stream_poll_interval_ms=100,
            )
        )

        with urlopen(service_url + "/api/v1/stream", timeout=5) as response:
            self.assertEqual(
                "0",
                response.headers["X-Camera-Preview-Transcoded"],
            )
            first = read_first_mjpeg_frame(response)
        self.assertEqual(source, first)

    def test_disabled_still_and_stream_do_not_contact_the_device(self):
        service_url = self.start_service(
            self.enabled_config(enabled=False)
        )
        for path in ("/api/v1/still", "/api/v1/stream"):
            with self.subTest(path=path):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(service_url + path, timeout=5)
                self.assertEqual(503, raised.exception.code)
                body = json.load(raised.exception)
                self.assertEqual("camera_disabled", body["error"])
        self.assertEqual([], FakeCameraHandler.requests)

    def test_service_rejects_non_loopback_bind(self):
        with self.assertRaises(ValueError):
            camera_service.create_server(
                self.enabled_config(enabled=False),
                bind="0.0.0.0",
                port=0,
            )

    def test_environment_rejects_untrusted_host_and_path(self):
        with self.assertRaises(ValueError):
            camera_service.CameraConfig.from_environment(
                {"CAMERA_HOST": "10.10.10.20/private"}
            )
        with self.assertRaises(ValueError):
            camera_service.CameraConfig.from_environment(
                {"CAMERA_STREAM_PATH": "http://example.test/stream"}
            )

    def test_systemd_unit_is_loopback_and_uses_disabled_config(self):
        unit = (HMI_ROOT / "deploy" / "xytheta-camera.service").read_text(
            encoding="utf-8"
        )
        env = (HMI_ROOT / "deploy" / "camera.env").read_text(encoding="utf-8")

        self.assertIn("EnvironmentFile=/etc/converter-v2/camera.env", unit)
        self.assertIn("--bind 127.0.0.1 --port 8768", unit)
        self.assertIn("NoNewPrivileges=true", unit)
        self.assertIn("ProtectSystem=strict", unit)
        self.assertIn("CAMERA_ENABLED=false", env)

    def test_ota_preserves_existing_camera_configuration(self):
        installer = (HMI_ROOT / "deploy" / "install-hmi-release.sh").read_text(
            encoding="utf-8"
        )

        self.assertIn('if [[ ! -f "$camera_env" ]]; then', installer)
        self.assertIn(
            '"$release_dir/deploy/camera.env" "$camera_env"',
            installer,
        )
        self.assertIn("/api/camera/status", installer)
        self.assertIn('systemctl is-active --quiet "$web_service" '
                      '"$settings_service" "$camera_service"', installer)


if __name__ == "__main__":
    unittest.main()
