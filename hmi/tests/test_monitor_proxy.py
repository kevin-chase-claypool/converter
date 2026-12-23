from __future__ import annotations

from pathlib import Path
import json
import sys
import tempfile
import threading
import unittest
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.error import HTTPError
from urllib.request import Request, urlopen


HMI_ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(HMI_ROOT))

import server as hmi_server  # noqa: E402


TEST_TOKEN = "test-sender-token-" + ("x" * 32)
EVENT_BODY = (
    b"retry: 2000\n\n"
    b"id: stream-a:4\n"
    b"event: sender-state\n"
    b'data: {"streamId":"stream-a","sequence":4}\n\n'
)
PREVIEW_BODY = b'<svg xmlns="http://www.w3.org/2000/svg"><title>preview</title></svg>'
SETTINGS_STATUS_BODY = (
    b'{"wifi":{"interface":"wlan0","state":"connected","ipv4":["192.168.7.188/22"]},'
    b'"ethernet":{"interface":"eth0","state":"unavailable","ipv4":[]},'
    b'"brightness":20}'
)
SETTINGS_BATTERY_BODY = (
    b'{"available":true,"ok":true,"percent":17.5,"voltage_volts":3.865,'
    b'"charging":true,"stale":false,"age_seconds":12.0,'
    b'"updated_at":1798054415.0,"error":null}'
)
SENDER_DIAGNOSTICS_BODY = (
    b'{"serviceMode":"mock","hasHardwareAuthority":false,'
    b'"runtime":{"buildId":"test-build"},"jobs":[]}'
)
CONTROLLER_SETTINGS_BODY = (
    b'{"mode":"mock","identity":"RP23CNC mock","settings":[]}'
)
RUNTIME_CONTROL_BODY = (
    b'{"feedOverridePercent":85,"canAdjustFeedOverride":true,'
    b'"canPause":true,"canResume":false,"canStop":true,"isPersistent":false}'
)
PAUSE_AFTER_STROKE_BODY = (
    b'{"feedOverridePercent":100,"canAdjustFeedOverride":true,'
    b'"canPause":true,"canPauseAfterStroke":false,'
    b'"pauseAfterStrokePending":true,"pausedAfterStroke":false,'
    b'"canResume":false,"canStop":true,"isPersistent":false}'
)
REPRINT_BODY = (
    b'{"id":"reprint-package-1","name":"portrait","state":"InProgress",'
    b'"reprintOfPackageId":"package-past"}'
)
PACKAGE_PRINT_BODY = (
    b'{"id":"package-head","name":"sunset","state":"InProgress",'
    b'"autoPrintArmed":true,"currentChannel":"Y","completedPrograms":0,'
    b'"totalPrograms":4,"order":["Y","C","M","K"],"programs":[]}'
)
HOME_REGISTER_BODY = (
    b'{"action":"HomeAndRegister","command":"G65 P113",'
    b'"controllerState":"Idle","observedAt":"2026-12-22T17:30:00Z",'
    b'"responses":["[MSG:P113 HOME + REGISTER wrapper complete]"]}'
)
PEN_UP_PARK_BODY = (
    b'{"action":"PenUpAndPark","command":"G65 P116",'
    b'"controllerState":"Idle","observedAt":"2026-12-22T17:31:00Z",'
    b'"responses":["[MSG:P116 pen-up, home, and park complete]"]}'
)
OPERATOR_LEASE_TOKEN = "operator-lease-token-1234567890"
CAMERA_STATUS_BODY = (
    b'{"enabled":true,"connectionState":"Ready","endpoint":"127.0.0.1:80",'
    b'"sources":[],"updatedAt":"2026-12-13T14:00:00Z",'
    b'"lastResponseAt":"2026-12-13T14:00:00Z","isFresh":true,"lastError":null}'
)
CAMERA_STILL_BODY = b"\xff\xd8\xff\xe0proxy-jpeg\xff\xd9"
CAMERA_STREAM_BODY = (
    b"--frame\r\nContent-Type: image/jpeg\r\n"
    b"X-Timestamp: 12345\r\nContent-Length: 4\r\n\r\njpeg\r\n"
)


class FakeSenderHandler(BaseHTTPRequestHandler):
    requests: list[tuple[str, str]] = []
    post_requests: list[tuple[str, str, str, bytes]] = []
    lease_headers: list[str] = []
    commissioning_headers: list[str] = []
    job_state = "Uploaded"

    @classmethod
    def job_body(cls) -> bytes:
        return json.dumps(
            {
                "id": "job-1",
                "name": "operator-test.gcode",
                "profileId": "test-profile",
                "state": cls.job_state,
                "revision": 3,
                "lineCount": 42,
                "motionMode": "XYOnly",
            },
            separators=(",", ":"),
        ).encode("utf-8")

    def do_GET(self) -> None:
        type(self).requests.append(
            (self.path, self.headers.get("Authorization", ""))
        )
        if self.headers.get("Authorization") != f"Bearer {TEST_TOKEN}":
            self.send_error(401)
            return
        if self.path == "/api/v1/events":
            self.send_response(200)
            self.send_header("Content-Type", "text/event-stream; charset=utf-8")
            self.send_header("Connection", "close")
            self.send_header("Content-Length", str(len(EVENT_BODY)))
            self.end_headers()
            self.wfile.write(EVENT_BODY)
            return
        if self.path == "/api/v1/jobs/job-1/preview.svg":
            self.send_response(200)
            self.send_header("Content-Type", "image/svg+xml")
            self.send_header("Content-Length", str(len(PREVIEW_BODY)))
            self.end_headers()
            self.wfile.write(PREVIEW_BODY)
            return
        if self.path == "/api/v1/diagnostics":
            self.send_response(200)
            self.send_header("Content-Type", "application/json")
            self.send_header("Content-Length", str(len(SENDER_DIAGNOSTICS_BODY)))
            self.end_headers()
            self.wfile.write(SENDER_DIAGNOSTICS_BODY)
            return
        if self.path == "/api/v1/controller/settings":
            self.send_json(200, CONTROLLER_SETTINGS_BODY)
            return
        if self.path == "/api/v1/controller/runtime":
            self.send_json(200, RUNTIME_CONTROL_BODY)
            return
        if self.path == "/api/v1/jobs/job-1":
            self.send_json(200, type(self).job_body())
            return
        self.send_error(404)

    def do_POST(self) -> None:
        content_length = int(self.headers.get("Content-Length", "0") or "0")
        body = self.rfile.read(content_length) if content_length else b""
        authorization = self.headers.get("Authorization", "")
        type(self).lease_headers.append(self.headers.get("X-Owner-Lease", ""))
        type(self).commissioning_headers.append(
            self.headers.get("X-Commissioning-Confirm", "")
        )
        type(self).post_requests.append(
            (
                self.path,
                authorization,
                self.headers.get("Content-Type", ""),
                body,
            )
        )
        if authorization != f"Bearer {TEST_TOKEN}":
            self.send_error(401)
            return
        if self.path == "/api/v1/owner/claim":
            self.send_json(
                200,
                (
                    '{"leaseToken":"'
                    + OPERATOR_LEASE_TOKEN
                    + '","snapshot":{"ownerId":"xytheta-hmi-operator"}}'
                ).encode("utf-8"),
            )
            return
        if self.path == "/api/v1/owner/release":
            if self.headers.get("X-Owner-Lease") != OPERATOR_LEASE_TOKEN:
                self.send_error(409)
                return
            self.send_response(204)
            self.end_headers()
            return
        if self.path == "/api/v1/work-queue/packages/package-past/reprint":
            if self.headers.get("X-Owner-Lease") != OPERATOR_LEASE_TOKEN:
                self.send_error(409)
                return
            self.send_json(200, REPRINT_BODY)
            return
        if self.path == "/api/v1/work-queue/packages/package-head/print":
            if self.headers.get("X-Owner-Lease") != OPERATOR_LEASE_TOKEN:
                self.send_error(409)
                return
            self.send_json(200, PACKAGE_PRINT_BODY)
            return
        if self.path in {
            "/api/v1/controller/home-register",
            "/api/v1/controller/pen-up-park",
        }:
            expected_confirmation = (
                "RUN_HOME_AND_REGISTER"
                if self.path.endswith("/home-register")
                else "RUN_PEN_UP_AND_PARK"
            )
            if (
                self.headers.get("X-Owner-Lease") != OPERATOR_LEASE_TOKEN
                or self.headers.get("X-Commissioning-Confirm")
                != expected_confirmation
            ):
                self.send_error(409)
                return
            self.send_json(
                200,
                HOME_REGISTER_BODY
                if self.path.endswith("/home-register")
                else PEN_UP_PARK_BODY,
            )
            return
        if self.path in {
            "/api/v1/jobs/job-1/validate",
            "/api/v1/jobs/job-1/preflight",
            "/api/v1/jobs/job-1/start",
        }:
            if self.headers.get("X-Owner-Lease") != OPERATOR_LEASE_TOKEN:
                self.send_error(409)
                return
            action = self.path.rsplit("/", 1)[-1]
            transitions = {
                ("validate", "Uploaded"): "Validated",
                ("validate", "Stopped"): "Validated",
                ("preflight", "Validated"): "Ready",
                ("start", "Ready"): "Running",
            }
            next_state = transitions.get((action, type(self).job_state))
            if next_state is None:
                self.send_error(409)
                return
            type(self).job_state = next_state
            self.send_json(200, type(self).job_body())
            return
        if self.path in {
            "/api/v1/controller/runtime/feed-override",
            "/api/v1/controller/runtime/hold",
            "/api/v1/controller/runtime/pause-after-stroke",
            "/api/v1/controller/runtime/resume",
            "/api/v1/controller/runtime/stop",
        }:
            self.send_json(
                200,
                PAUSE_AFTER_STROKE_BODY
                if self.path.endswith("/pause-after-stroke")
                else RUNTIME_CONTROL_BODY,
            )
            return
        self.send_error(404)

    def send_json(self, status: int, content: bytes) -> None:
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(content)))
        self.end_headers()
        self.wfile.write(content)

    def log_message(self, *_args) -> None:
        return


class FakeSettingsHandler(BaseHTTPRequestHandler):
    requests: list[tuple[str, str, str, bytes]] = []

    def do_GET(self) -> None:
        type(self).requests.append(
            (
                "GET",
                self.path,
                self.headers.get("Content-Type", ""),
                b"",
            )
        )
        if self.path == "/status":
            self.send_json(200, SETTINGS_STATUS_BODY)
            return
        if self.path == "/battery":
            self.send_json(200, SETTINGS_BATTERY_BODY)
            return
        if self.path == "/timeout":
            self.send_json(200, b'{"minutes":5}')
            return
        self.send_error(404)

    def do_POST(self) -> None:
        content_length = int(self.headers.get("Content-Length", "0"))
        content = self.rfile.read(content_length)
        type(self).requests.append(
            (
                "POST",
                self.path,
                self.headers.get("Content-Type", ""),
                content,
            )
        )
        if self.path in {"/brightness", "/timeout", "/reboot", "/poweroff"}:
            self.send_json(200, b'{"ok":true}')
            return
        self.send_error(404)

    def send_json(self, status: int, content: bytes) -> None:
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(content)))
        self.end_headers()
        self.wfile.write(content)

    def log_message(self, *_args) -> None:
        return


class FakeCameraHandler(BaseHTTPRequestHandler):
    requests: list[str] = []

    def do_GET(self) -> None:
        type(self).requests.append(self.path)
        if self.path == "/api/v1/status":
            self.send_bytes(200, "application/json", CAMERA_STATUS_BODY)
            return
        if self.path == "/api/v1/still":
            self.send_bytes(
                200,
                "image/jpeg",
                CAMERA_STILL_BODY,
                extra_headers={
                    "X-Camera-Source-Index": "0",
                    "X-Camera-Received-At": "2026-12-13T14:00:01Z",
                    "X-Camera-Capture-Id": "capture-7",
                },
            )
            return
        if self.path == "/api/v1/stream":
            self.send_bytes(
                200,
                "multipart/x-mixed-replace; boundary=frame",
                CAMERA_STREAM_BODY,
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
    def __init__(self, handler):
        self.server = ThreadingHTTPServer(("127.0.0.1", 0), handler)
        self.server.daemon_threads = True
        self.thread = threading.Thread(
            target=self.server.serve_forever,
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


class MonitorProxyTests(unittest.TestCase):
    def setUp(self) -> None:
        FakeSenderHandler.requests = []
        FakeSenderHandler.post_requests = []
        FakeSenderHandler.lease_headers = []
        FakeSenderHandler.commissioning_headers = []
        FakeSenderHandler.job_state = "Uploaded"
        FakeSettingsHandler.requests = []
        FakeCameraHandler.requests = []
        self.sender = LocalServer(FakeSenderHandler).__enter__()
        self.settings = LocalServer(FakeSettingsHandler).__enter__()
        self.camera = LocalServer(FakeCameraHandler).__enter__()
        self.hmi = hmi_server.create_server(
            HMI_ROOT,
            port=0,
            sender_url=f"http://127.0.0.1:{self.sender.port}",
            settings_url=f"http://127.0.0.1:{self.settings.port}",
            camera_url=f"http://127.0.0.1:{self.camera.port}",
            sender_token=TEST_TOKEN,
        )
        self.hmi_thread = threading.Thread(
            target=self.hmi.serve_forever,
            kwargs={"poll_interval": 0.05},
            daemon=True,
        )
        self.hmi_thread.start()

    def configure_runtime_controls(
        self,
        enabled: bool,
        commissioning: bool = False,
    ) -> None:
        self.hmi.shutdown()
        self.hmi.server_close()
        self.hmi_thread.join(timeout=5)
        self.hmi = hmi_server.create_server(
            HMI_ROOT,
            port=0,
            sender_url=f"http://127.0.0.1:{self.sender.port}",
            settings_url=f"http://127.0.0.1:{self.settings.port}",
            camera_url=f"http://127.0.0.1:{self.camera.port}",
            sender_token=TEST_TOKEN,
            allow_runtime_controls=enabled,
            allow_commissioning_macros=commissioning,
        )
        self.hmi_thread = threading.Thread(
            target=self.hmi.serve_forever,
            kwargs={"poll_interval": 0.05},
            daemon=True,
        )
        self.hmi_thread.start()

    def tearDown(self) -> None:
        self.hmi.shutdown()
        self.hmi.server_close()
        self.hmi_thread.join(timeout=5)
        self.camera.__exit__(None, None, None)
        self.settings.__exit__(None, None, None)
        self.sender.__exit__(None, None, None)

    def proxy_url(self, path: str) -> str:
        return f"http://127.0.0.1:{self.hmi.server_port}{path}"

    def test_event_stream_adds_sender_auth_without_exposing_the_token(self):
        with urlopen(self.proxy_url("/api/sender/events"), timeout=5) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]

        self.assertEqual(EVENT_BODY, body)
        self.assertIn("text/event-stream", content_type)
        self.assertNotIn(TEST_TOKEN.encode(), body)
        self.assertEqual(
            ("/api/v1/events", "Bearer " + TEST_TOKEN),
            FakeSenderHandler.requests[-1],
        )

    def test_client_viewport_diagnostics_are_same_origin_and_bounded(self):
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        payload = b'{"inner":[395,882],"visual":[395,882,1],"coarse":true}'
        with urlopen(
            Request(
                self.proxy_url("/api/client-diagnostics"),
                data=payload,
                headers={
                    "Content-Type": "application/json",
                    "Origin": origin,
                },
                method="POST",
            ),
            timeout=5,
        ) as response:
            self.assertEqual(204, response.status)

        with self.assertRaises(HTTPError) as raised:
            urlopen(
                Request(
                    self.proxy_url("/api/client-diagnostics"),
                    data=payload,
                    headers={
                        "Content-Type": "application/json",
                        "Origin": "https://evil.example",
                    },
                    method="POST",
                ),
                timeout=5,
            )
        self.assertEqual(403, raised.exception.code)

    def test_preview_is_proxied_through_a_fixed_job_route(self):
        with urlopen(
            self.proxy_url("/api/sender/jobs/job-1/preview.svg"),
            timeout=5,
        ) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]

        self.assertEqual(PREVIEW_BODY, body)
        self.assertEqual("image/svg+xml", content_type)
        self.assertEqual(
            (
                "/api/v1/jobs/job-1/preview.svg",
                "Bearer " + TEST_TOKEN,
            ),
            FakeSenderHandler.requests[-1],
        )

    def test_sender_diagnostics_are_proxied_without_exposing_the_token(self):
        with urlopen(
            self.proxy_url("/api/sender/diagnostics"),
            timeout=5,
        ) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]

        self.assertEqual(SENDER_DIAGNOSTICS_BODY, body)
        self.assertEqual("application/json", content_type)
        self.assertNotIn(TEST_TOKEN.encode(), body)
        self.assertEqual(
            ("/api/v1/diagnostics", "Bearer " + TEST_TOKEN),
            FakeSenderHandler.requests[-1],
        )

    def test_controller_settings_and_runtime_are_read_through_fixed_routes(self):
        for proxy_path, upstream_path, expected in (
            (
                "/api/sender/controller/settings",
                "/api/v1/controller/settings",
                CONTROLLER_SETTINGS_BODY,
            ),
            (
                "/api/sender/controller/runtime",
                "/api/v1/controller/runtime",
                RUNTIME_CONTROL_BODY,
            ),
        ):
            with self.subTest(proxy_path=proxy_path):
                with urlopen(self.proxy_url(proxy_path), timeout=5) as response:
                    body = response.read()
                self.assertEqual(expected, body)
                self.assertNotIn(TEST_TOKEN.encode(), body)
                self.assertEqual(
                    (upstream_path, "Bearer " + TEST_TOKEN),
                    FakeSenderHandler.requests[-1],
                )

    def test_runtime_control_posts_are_disabled_by_default(self):
        with urlopen(
            self.proxy_url("/api/sender/runtime-policy"),
            timeout=5,
        ) as response:
            policy = response.read()
        self.assertEqual(
            b'{"runtimeControlsEnabled":false,"commissioningMacrosEnabled":false}',
            policy,
        )

        request = Request(
            self.proxy_url(
                "/api/sender/controller/runtime/feed-override"
            ),
            data=b'{"percent":85}',
            headers={"Content-Type": "application/json"},
            method="POST",
        )
        with self.assertRaises(HTTPError) as raised:
            urlopen(request, timeout=5)
        self.assertEqual(403, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_enabled_runtime_proxy_forwards_only_typed_control_routes(self):
        self.configure_runtime_controls(True)
        with urlopen(
            self.proxy_url("/api/sender/runtime-policy"),
            timeout=5,
        ) as response:
            policy = response.read()
        self.assertEqual(
            b'{"runtimeControlsEnabled":true,"commissioningMacrosEnabled":false}',
            policy,
        )

        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        feed_request = Request(
            self.proxy_url(
                "/api/sender/controller/runtime/feed-override"
            ),
            data=b'{"percent": 85}',
            headers={
                "Content-Type": "application/json",
                "Origin": origin,
            },
            method="POST",
        )
        with urlopen(feed_request, timeout=5) as response:
            self.assertEqual(RUNTIME_CONTROL_BODY, response.read())
        self.assertEqual(
            (
                "/api/v1/controller/runtime/feed-override",
                "Bearer " + TEST_TOKEN,
                "application/json",
                b'{"percent":85}',
            ),
            FakeSenderHandler.post_requests[-1],
        )

        for action in ("hold", "pause-after-stroke", "resume", "stop"):
            with self.subTest(action=action):
                request = Request(
                    self.proxy_url(
                        f"/api/sender/controller/runtime/{action}"
                    ),
                    headers={"Origin": origin},
                    method="POST",
                )
                with urlopen(request, timeout=5) as response:
                    self.assertEqual(
                        PAUSE_AFTER_STROKE_BODY
                        if action == "pause-after-stroke"
                        else RUNTIME_CONTROL_BODY,
                        response.read(),
                    )
                self.assertEqual(
                    (
                        f"/api/v1/controller/runtime/{action}",
                        "Bearer " + TEST_TOKEN,
                        "",
                        b"",
                    ),
                    FakeSenderHandler.post_requests[-1],
                )

    def test_runtime_proxy_rejects_invalid_cross_origin_and_unlisted_requests(self):
        self.configure_runtime_controls(True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        invalid_cases = (
            (
                b'{"percent":85}',
                {"Content-Type": "application/json", "Origin": "https://evil.example"},
                403,
            ),
            (
                b'{"percent":9}',
                {"Content-Type": "application/json", "Origin": origin},
                400,
            ),
            (
                b'{"percent":201}',
                {"Content-Type": "application/json", "Origin": origin},
                400,
            ),
            (
                b'{"percent":85,"command":"$X"}',
                {"Content-Type": "application/json", "Origin": origin},
                400,
            ),
            (
                b'not json',
                {"Content-Type": "application/json", "Origin": origin},
                400,
            ),
            (
                b'{"percent":85}',
                {"Content-Type": "text/plain", "Origin": origin},
                415,
            ),
        )
        for body, headers, expected_status in invalid_cases:
            with self.subTest(body=body, status=expected_status):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(
                        Request(
                            self.proxy_url(
                                "/api/sender/controller/runtime/feed-override"
                            ),
                            data=body,
                            headers=headers,
                            method="POST",
                        ),
                        timeout=5,
                    )
                self.assertEqual(expected_status, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

        with self.assertRaises(HTTPError) as raised:
            urlopen(
                Request(
                    self.proxy_url("/api/sender/controller/runtime/hold"),
                    data=b"unexpected",
                    headers={
                        "Content-Type": "text/plain",
                        "Origin": origin,
                    },
                    method="POST",
                ),
                timeout=5,
            )
        self.assertEqual(400, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

        # Windows can reset a rejected POST while the client is still writing
        # its unread body. Both a reset and an HTTP 404 mean the unlisted route
        # performed no upstream request.
        with self.assertRaises((HTTPError, ConnectionAbortedError)) as raised:
            urlopen(
                Request(
                    self.proxy_url("/api/sender/controller/settings"),
                    data=b'{"$100":"80"}',
                    headers={"Content-Type": "application/json"},
                    method="POST",
                ),
                timeout=5,
            )
        if isinstance(raised.exception, HTTPError):
            self.assertEqual(404, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_operator_start_is_disabled_by_default(self):
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        request = Request(
            self.proxy_url("/api/sender/jobs/job-1/start"),
            headers={"Origin": origin},
            method="POST",
        )
        with self.assertRaises(HTTPError) as raised:
            urlopen(request, timeout=5)
        self.assertEqual(403, raised.exception.code)
        self.assertIn(
            b"Operator controls are disabled",
            raised.exception.read(),
        )
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_operator_start_validates_preflights_starts_and_releases_lease(self):
        self.configure_runtime_controls(True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        request = Request(
            self.proxy_url("/api/sender/jobs/job-1/start"),
            headers={"Origin": origin},
            method="POST",
        )
        with urlopen(request, timeout=5) as response:
            body = response.read()
        self.assertEqual("Running", json.loads(body)["state"])
        self.assertNotIn(OPERATOR_LEASE_TOKEN.encode(), body)
        self.assertEqual(
            [
                "/api/v1/owner/claim",
                "/api/v1/jobs/job-1/validate",
                "/api/v1/jobs/job-1/preflight",
                "/api/v1/jobs/job-1/start",
                "/api/v1/owner/release",
            ],
            [entry[0] for entry in FakeSenderHandler.post_requests],
        )
        self.assertEqual(
            [
                "",
                OPERATOR_LEASE_TOKEN,
                OPERATOR_LEASE_TOKEN,
                OPERATOR_LEASE_TOKEN,
                OPERATOR_LEASE_TOKEN,
            ],
            FakeSenderHandler.lease_headers,
        )
        self.assertEqual("Running", FakeSenderHandler.job_state)

    def test_operator_start_rejects_bad_body_origin_and_unstartable_state(self):
        self.configure_runtime_controls(True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        for headers, expected in (
            ({"Origin": "https://evil.example"}, 403),
            ({"Origin": origin, "Content-Type": "text/plain"}, 400),
        ):
            body = b"unexpected" if expected == 400 else b""
            with self.subTest(status=expected):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(
                        Request(
                            self.proxy_url("/api/sender/jobs/job-1/start"),
                            data=body,
                            headers=headers,
                            method="POST",
                        ),
                        timeout=5,
                    )
                self.assertEqual(expected, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

        FakeSenderHandler.job_state = "Completed"
        with self.assertRaises(HTTPError) as raised:
            urlopen(
                Request(
                    self.proxy_url("/api/sender/jobs/job-1/start"),
                    headers={"Origin": origin},
                    method="POST",
                ),
                timeout=5,
            )
        self.assertEqual(409, raised.exception.code)
        self.assertIn(b"Start requires", raised.exception.read())
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_operator_reprint_is_disabled_by_default(self):
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        request = Request(
            self.proxy_url(
                "/api/sender/work-queue/packages/package-past/reprint"
            ),
            headers={"Origin": origin},
            method="POST",
        )
        with self.assertRaises(HTTPError) as raised:
            urlopen(request, timeout=5)
        self.assertEqual(403, raised.exception.code)
        self.assertIn(
            b"Operator controls are disabled",
            raised.exception.read(),
        )
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_operator_reprint_claims_lease_and_releases_it(self):
        self.configure_runtime_controls(True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        request = Request(
            self.proxy_url(
                "/api/sender/work-queue/packages/package-past/reprint"
            ),
            headers={"Origin": origin},
            method="POST",
        )
        with urlopen(request, timeout=5) as response:
            body = response.read()
        self.assertEqual("reprint-package-1", json.loads(body)["id"])
        self.assertEqual("package-past", json.loads(body)["reprintOfPackageId"])
        self.assertEqual(
            [
                "/api/v1/owner/claim",
                "/api/v1/work-queue/packages/package-past/reprint",
                "/api/v1/owner/release",
            ],
            [entry[0] for entry in FakeSenderHandler.post_requests],
        )
        self.assertEqual(
            ["", OPERATOR_LEASE_TOKEN, OPERATOR_LEASE_TOKEN],
            FakeSenderHandler.lease_headers,
        )

    def test_operator_reprint_rejects_cross_origin_and_body(self):
        self.configure_runtime_controls(True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        for headers, body, expected in (
            ({"Origin": "https://evil.example"}, b"", 403),
            ({"Origin": origin}, b"unexpected", 400),
        ):
            with self.subTest(status=expected):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(
                        Request(
                            self.proxy_url(
                                "/api/sender/work-queue/packages/"
                                "package-past/reprint"
                            ),
                            data=body,
                            headers=headers,
                            method="POST",
                        ),
                        timeout=5,
                    )
                self.assertEqual(expected, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_operator_package_print_is_disabled_by_default(self):
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        request = Request(
            self.proxy_url(
                "/api/sender/work-queue/packages/package-head/print"
            ),
            headers={"Origin": origin},
            method="POST",
        )
        with self.assertRaises(HTTPError) as raised:
            urlopen(request, timeout=5)
        self.assertEqual(403, raised.exception.code)
        self.assertIn(
            b"Operator controls are disabled",
            raised.exception.read(),
        )
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_operator_package_print_claims_lease_and_releases_it(self):
        self.configure_runtime_controls(True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        request = Request(
            self.proxy_url(
                "/api/sender/work-queue/packages/package-head/print"
            ),
            headers={"Origin": origin},
            method="POST",
        )
        with urlopen(request, timeout=5) as response:
            body = response.read()
        self.assertEqual(PACKAGE_PRINT_BODY, body)
        self.assertNotIn(TEST_TOKEN.encode(), body)
        self.assertNotIn(OPERATOR_LEASE_TOKEN.encode(), body)
        self.assertEqual(
            [
                "/api/v1/owner/claim",
                "/api/v1/work-queue/packages/package-head/print",
                "/api/v1/owner/release",
            ],
            [entry[0] for entry in FakeSenderHandler.post_requests],
        )
        self.assertEqual(
            ["", OPERATOR_LEASE_TOKEN, OPERATOR_LEASE_TOKEN],
            FakeSenderHandler.lease_headers,
        )

    def test_operator_package_print_rejects_cross_origin_body_and_suffix(self):
        self.configure_runtime_controls(True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        for headers, body, expected in (
            ({"Origin": "https://evil.example"}, b"", 403),
            ({"Origin": origin}, b"unexpected", 400),
        ):
            with self.subTest(status=expected):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(
                        Request(
                            self.proxy_url(
                                "/api/sender/work-queue/packages/"
                                "package-head/print"
                            ),
                            data=body,
                            headers=headers,
                            method="POST",
                        ),
                        timeout=5,
                    )
                self.assertEqual(expected, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

        with self.assertRaises(HTTPError) as raised:
            urlopen(
                Request(
                    self.proxy_url(
                        "/api/sender/work-queue/packages/"
                        "package-head/print/extra"
                    ),
                    headers={"Origin": origin},
                    method="POST",
                ),
                timeout=5,
            )
        self.assertEqual(404, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_commissioning_macros_are_disabled_by_default(self):
        with urlopen(
            self.proxy_url("/api/sender/runtime-policy"),
            timeout=5,
        ) as response:
            policy = json.loads(response.read())
        self.assertFalse(policy["commissioningMacrosEnabled"])

        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        for action in ("home-register", "pen-up-park"):
            with self.subTest(action=action):
                request = Request(
                    self.proxy_url(
                        f"/api/sender/controller/commissioning/{action}"
                    ),
                    headers={"Origin": origin},
                    method="POST",
                )
                with self.assertRaises(HTTPError) as raised:
                    urlopen(request, timeout=5)
                self.assertEqual(403, raised.exception.code)
                self.assertIn(
                    b"Commissioning macros are disabled",
                    raised.exception.read(),
                )
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_enabled_commissioning_proxy_forwards_only_fixed_macros(self):
        self.configure_runtime_controls(True, commissioning=True)
        with urlopen(
            self.proxy_url("/api/sender/runtime-policy"),
            timeout=5,
        ) as response:
            self.assertEqual(
                {
                    "runtimeControlsEnabled": True,
                    "commissioningMacrosEnabled": True,
                },
                json.loads(response.read()),
            )

        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        cases = (
            (
                "home-register",
                "/api/v1/controller/home-register",
                "RUN_HOME_AND_REGISTER",
                HOME_REGISTER_BODY,
            ),
            (
                "pen-up-park",
                "/api/v1/controller/pen-up-park",
                "RUN_PEN_UP_AND_PARK",
                PEN_UP_PARK_BODY,
            ),
        )
        for action, upstream_path, confirmation, expected_body in cases:
            with self.subTest(action=action):
                request = Request(
                    self.proxy_url(
                        f"/api/sender/controller/commissioning/{action}"
                    ),
                    headers={"Origin": origin},
                    method="POST",
                )
                with urlopen(request, timeout=5) as response:
                    body = response.read()
                self.assertEqual(expected_body, body)
                self.assertNotIn(TEST_TOKEN.encode(), body)
                self.assertNotIn(OPERATOR_LEASE_TOKEN.encode(), body)
                self.assertEqual(
                    (
                        upstream_path,
                        "Bearer " + TEST_TOKEN,
                        "",
                        b"",
                    ),
                    FakeSenderHandler.post_requests[-2],
                )

        self.assertEqual(
            [
                "/api/v1/owner/claim",
                "/api/v1/controller/home-register",
                "/api/v1/owner/release",
                "/api/v1/owner/claim",
                "/api/v1/controller/pen-up-park",
                "/api/v1/owner/release",
            ],
            [entry[0] for entry in FakeSenderHandler.post_requests],
        )
        self.assertEqual(
            [
                "",
                OPERATOR_LEASE_TOKEN,
                OPERATOR_LEASE_TOKEN,
                "",
                OPERATOR_LEASE_TOKEN,
                OPERATOR_LEASE_TOKEN,
            ],
            FakeSenderHandler.lease_headers,
        )
        self.assertEqual(
            [
                "",
                "RUN_HOME_AND_REGISTER",
                "",
                "",
                "RUN_PEN_UP_AND_PARK",
                "",
            ],
            FakeSenderHandler.commissioning_headers,
        )

    def test_commissioning_proxy_rejects_bad_requests_and_unsafe_config(self):
        with self.assertRaisesRegex(
            ValueError,
            "require the operator control proxy",
        ):
            hmi_server.create_server(
                HMI_ROOT,
                port=0,
                sender_url=f"http://127.0.0.1:{self.sender.port}",
                settings_url=f"http://127.0.0.1:{self.settings.port}",
                camera_url=f"http://127.0.0.1:{self.camera.port}",
                sender_token=TEST_TOKEN,
                allow_runtime_controls=False,
                allow_commissioning_macros=True,
            )

        self.configure_runtime_controls(True, commissioning=True)
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        for headers, body, expected in (
            (
                {"Origin": "https://evil.example"},
                b"",
                403,
            ),
            (
                {"Origin": origin},
                b"unexpected",
                400,
            ),
        ):
            with self.subTest(status=expected):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(
                        Request(
                            self.proxy_url(
                                "/api/sender/controller/"
                                "commissioning/home-register"
                            ),
                            data=body,
                            headers=headers,
                            method="POST",
                        ),
                        timeout=5,
                    )
                self.assertEqual(expected, raised.exception.code)

        with self.assertRaises(HTTPError) as raised:
            urlopen(
                Request(
                    self.proxy_url(
                        "/api/sender/controller/commissioning/arbitrary"
                    ),
                    headers={"Origin": origin},
                    method="POST",
                ),
                timeout=5,
            )
        self.assertEqual(404, raised.exception.code)
        self.assertEqual([], FakeSenderHandler.post_requests)

    def test_camera_status_is_proxied_through_a_fixed_route(self):
        with urlopen(
            self.proxy_url("/api/camera/status"),
            timeout=5,
        ) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]

        self.assertEqual(CAMERA_STATUS_BODY, body)
        self.assertEqual("application/json", content_type)
        self.assertEqual(["/api/v1/status"], FakeCameraHandler.requests)

    def test_camera_still_is_proxied_with_metadata(self):
        with urlopen(
            self.proxy_url("/api/camera/still"),
            timeout=5,
        ) as response:
            body = response.read()
            self.assertEqual("image/jpeg", response.headers["Content-Type"])
            self.assertEqual("capture-7", response.headers["X-Camera-Capture-Id"])

        self.assertEqual(CAMERA_STILL_BODY, body)
        self.assertEqual(["/api/v1/still"], FakeCameraHandler.requests)

    def test_camera_mjpeg_stream_is_proxied_without_buffering(self):
        with urlopen(
            self.proxy_url("/api/camera/stream"),
            timeout=5,
        ) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]
            no_buffer = response.headers["X-Accel-Buffering"]

        self.assertEqual(CAMERA_STREAM_BODY, body)
        self.assertIn("multipart/x-mixed-replace", content_type)
        self.assertEqual("no", no_buffer)
        self.assertEqual(["/api/v1/stream"], FakeCameraHandler.requests)

    def test_camera_routes_cannot_be_used_as_an_arbitrary_proxy(self):
        for path in (
            "/api/camera",
            "/api/camera/?url=http://10.10.10.20/",
            "/api/camera/raw",
            "/api/camera/stream/../../server.py",
        ):
            with self.subTest(path=path):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(self.proxy_url(path), timeout=5)
                self.assertEqual(404, raised.exception.code)
        self.assertEqual([], FakeCameraHandler.requests)

    def test_static_source_and_arbitrary_job_paths_are_not_served(self):
        for path in ("/server.py", "/README.md", "/assets/../server.py"):
            with self.subTest(path=path):
                with self.assertRaises(HTTPError) as raised:
                    urlopen(self.proxy_url(path), timeout=5)
                self.assertEqual(404, raised.exception.code)

    def test_desktop_browser_shell_is_served(self):
        with urlopen(self.proxy_url("/desktop/"), timeout=5) as response:
            body = response.read().decode("utf-8")
        with urlopen(
            self.proxy_url("/desktop/desktop.css"),
            timeout=5,
        ) as response:
            css = response.read().decode("utf-8")

        self.assertIn("Theta Turnstone Browser Console", body)
        self.assertIn("desktop.js", body)
        self.assertIn("operator-controls.js", body)
        self.assertIn("theta-turnstone-desktop.css", body)
        self.assertIn('id="runtime-policy-badge"', body)
        self.assertIn('id="browser-policy-text"', body)
        self.assertIn("touch-action: none", css)
        self.assertIn("vector-effect: non-scaling-stroke", css)
        self.assertIn(".preview-zoom-controls", css)

    def test_hmi_service_enables_the_typed_operator_proxy(self):
        unit = (
            HMI_ROOT / "deploy" / "xytheta-hmi-web.service"
        ).read_text(encoding="utf-8")
        self.assertIn("--allow-runtime-controls", unit)
        self.assertIn("--allow-commissioning-macros", unit)
        self.assertIn("operator proxy", unit)

    def test_theme_styles_font_and_turnstone_asset_are_served(self):
        cases = (
            ("/theta-turnstone-theme.css", "text/css", "@font-face"),
            ("/desktop/theta-turnstone-desktop.css", "text/css", ".desktop-shell"),
            (
                "/assets/TurnstoneCinzel-Regular.ttf",
                "font/ttf",
                b"",
            ),
            ("/assets/turnstone-frame.svg", "image/svg+xml", b"<svg"),
        )
        for path, content_type, marker in cases:
            with self.subTest(path=path):
                with urlopen(self.proxy_url(path), timeout=5) as response:
                    body = response.read()
                    actual_type = response.headers["Content-Type"]
                self.assertEqual(content_type, actual_type)
                if isinstance(marker, str):
                    self.assertIn(marker, body.decode("utf-8"))
                else:
                    self.assertIn(marker, body)

    def test_splash_animation_markup_and_reduced_motion_contract(self):
        with urlopen(self.proxy_url("/"), timeout=5) as response:
            html = response.read().decode("utf-8")
        with urlopen(self.proxy_url("/theta-turnstone-theme.css"), timeout=5) as response:
            css = response.read().decode("utf-8")

        self.assertIn('class="turnstone-rune-ring"', html)
        self.assertIn('class="splash-core">XYθ</div>', html)
        self.assertEqual(html.count("<span><i></i></span>"), 0)
        self.assertEqual(html.count("<i></i>"), 12)
        self.assertIn("@keyframes turnstone-orbit", css)
        self.assertIn("@keyframes turnstone-ember-rise", css)
        self.assertIn("@media(prefers-reduced-motion:reduce)", css)
        self.assertIn("border: 0;\n  background: transparent;", css)
        self.assertNotIn("splash-border-flames", css)
        self.assertNotIn("turnstone-border-flame", css)
        self.assertNotIn("@property --turnstone-flame-angle", css)
        self.assertNotIn("turnstone-core-pulse", css)
        self.assertNotIn("turnstone-ward-breathe", css)

    def test_touch_shell_hides_document_and_view_scrollbars(self):
        with urlopen(self.proxy_url("/styles.css"), timeout=5) as response:
            css = response.read().decode("utf-8")

        self.assertIn(
            "html,body{width:100%;height:100%;overflow:hidden;overscroll-behavior:none",
            css,
        )
        self.assertIn(
            "scrollbar-width:none;-ms-overflow-style:none;overscroll-behavior:contain",
            css,
        )
        self.assertIn(
            ".view::-webkit-scrollbar{display:none;width:0;height:0}",
            css,
        )
        self.assertIn(
            ".app-shell{width:100%;height:100dvh;min-height:0;max-width:720px;"
            "margin:auto;overflow:hidden;",
            css,
        )
        self.assertIn("@media(max-width:600px)", css)
        self.assertIn(
            ".app-bar>.badge:not(:last-child){display:none}",
            css,
        )
        self.assertIn(".status-link{display:inline-flex", css)
        self.assertIn("html.phone-fit-active .status-link{", css)
        self.assertIn(".queue-reprint,.queue-package-action{", css)
        self.assertIn(".queue-action-note{", css)
        self.assertIn(
            ".splash-overlay .splash-core{width:34%;"
            "font-size:clamp(44px,8.5vw,58px)}",
            css,
        )
        self.assertIn(
            "grid-template-columns:44px 36px minmax(54px,1fr) 36px 43px",
            css,
        )
        self.assertIn("touch-action:none;cursor:zoom-in", css)
        self.assertIn("vector-effect:non-scaling-stroke", css)
        self.assertIn(".preview-zoom-controls", css)
        self.assertIn("html.phone-fit-active .app-shell", css)
        self.assertIn("zoom:var(--phone-fit-scale)", css)
        self.assertIn(
            "html.phone-fit-active .app-bar>.badge:not(:last-child)",
            css,
        )
        with urlopen(
            self.proxy_url("/theta-turnstone-theme.css"),
            timeout=5,
        ) as response:
            theme = response.read().decode("utf-8")
        self.assertIn("@media(max-width:600px)", theme)
        self.assertIn(".status-link.good", theme)

    def test_live_preview_module_is_served_and_loaded(self):
        with urlopen(self.proxy_url("/"), timeout=5) as response:
            html = response.read().decode("utf-8")
            entry_headers = response.headers
        with urlopen(self.proxy_url("/desktop/"), timeout=5) as response:
            desktop_html = response.read().decode("utf-8")
        with urlopen(self.proxy_url("/live-preview.js"), timeout=5) as response:
            script = response.read().decode("utf-8")
            cache_control = response.headers["Cache-Control"]
        with urlopen(self.proxy_url("/plasma-renderer.js"), timeout=5) as response:
            plasma_renderer = response.read().decode("utf-8")
        with urlopen(self.proxy_url("/eta-estimator.js"), timeout=5) as response:
            eta_estimator = response.read().decode("utf-8")
        with urlopen(self.proxy_url("/operator-controls.js"), timeout=5) as response:
            operators = response.read().decode("utf-8")
        with urlopen(self.proxy_url("/viewport-fit.js"), timeout=5) as response:
            viewport_fit = response.read().decode("utf-8")

        self.assertIn('src="./live-preview.js?v=20261222-operatordeck"', html)
        self.assertIn('src="../live-preview.js?v=20261222-operatordeck"', desktop_html)
        self.assertIn('src="./plasma-renderer.js?v=20261222-operatordeck"', html)
        self.assertIn('src="../plasma-renderer.js?v=20261222-operatordeck"', desktop_html)
        self.assertIn('src="./eta-estimator.js?v=20261222-operatordeck"', html)
        self.assertIn('src="../eta-estimator.js?v=20261222-operatordeck"', desktop_html)
        self.assertIn('src="./operator-controls.js?v=20261222-operatordeck"', html)
        self.assertIn('src="../operator-controls.js?v=20261222-operatordeck"', desktop_html)
        self.assertIn('src="./viewport-fit.js?v=20261222-operatordeck"', html)
        self.assertNotIn("viewport-fit.js", desktop_html)
        self.assertEqual('"cache"', entry_headers["Clear-Site-Data"])
        self.assertIn("workCoordinateOffset", script)
        self.assertIn("MOTOR_DEGREES_PER_BED_REVOLUTION", script)
        self.assertIn("activeJobProgressPercent", script)
        self.assertIn("completed-band", script)
        self.assertIn("plasma-head", script)
        self.assertIn("live-completed-path", script)
        self.assertIn("live-pen-marker", script)
        self.assertIn("MAX_ZOOM", script)
        self.assertIn("pointerdown", script)
        self.assertIn('addEventListener("wheel"', script)
        self.assertIn("preview-zoom-controls", script)
        self.assertIn("zoomAt", script)
        self.assertIn("XYThetaPlasmaRenderer", script)
        self.assertIn("requestAnimationFrame", script)
        self.assertIn("createFollower", script)
        self.assertIn("plasma-xy-cross", script)
        self.assertIn("activeJobToolState", script)
        self.assertIn("plasmaGlowActive", script)
        self.assertIn("gl_PointCoord", plasma_renderer)
        self.assertIn("gl.LINES", plasma_renderer)
        self.assertIn("gl.drawArrays(gl.POINTS", plasma_renderer)
        self.assertIn("XYThetaEtaEstimator", eta_estimator)
        self.assertIn("activeJobCompletedCommands", eta_estimator)
        self.assertIn("phone-fit-active", viewport_fit)
        self.assertIn("planFor", viewport_fit)
        self.assertIn("requestStartJob", operators)
        self.assertIn("requestReprintPackage", operators)
        self.assertIn("canReprintPackage", operators)
        self.assertIn("/api/sender/controller/runtime/", operators)
        self.assertIn('controllerState === "Idle"', operators)
        self.assertIn("no-store", cache_control)

    def test_crossed_o_font_and_wordmark_contract(self):
        with urlopen(self.proxy_url("/"), timeout=5) as response:
            touch_html = response.read().decode("utf-8")
        with urlopen(self.proxy_url("/desktop/"), timeout=5) as response:
            desktop_html = response.read().decode("utf-8")
        with urlopen(self.proxy_url("/theta-turnstone-theme.css"), timeout=5) as response:
            css = response.read().decode("utf-8")

        self.assertIn("T H E T A &nbsp; T U R N S T O N E", touch_html)
        self.assertIn("THETA<br>TURNSTONE", desktop_html)
        self.assertIn(
            'src: url("./assets/TurnstoneCinzel-Regular.ttf")',
            css,
        )
        self.assertIn('font-family: "Turnstone Cinzel"', css)

    def test_pi_settings_reads_are_proxied_same_origin(self):
        with urlopen(
            self.proxy_url("/api/settings/status"),
            timeout=5,
        ) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]

        self.assertEqual(SETTINGS_STATUS_BODY, body)
        self.assertEqual("application/json", content_type)
        self.assertEqual(
            ("GET", "/status", "", b""),
            FakeSettingsHandler.requests[-1],
        )

    def test_pi_battery_status_is_proxied_read_only(self):
        with urlopen(
            self.proxy_url("/api/settings/battery"),
            timeout=5,
        ) as response:
            body = response.read()
            content_type = response.headers["Content-Type"]

        self.assertEqual(SETTINGS_BATTERY_BODY, body)
        self.assertEqual("application/json", content_type)
        self.assertEqual(
            ("GET", "/battery", "", b""),
            FakeSettingsHandler.requests[-1],
        )

    def test_pi_settings_post_rejects_cross_origin_browser_request(self):
        request = Request(
            self.proxy_url("/api/settings/brightness"),
            data=b'{"value":20}',
            headers={
                "Content-Type": "application/json",
                "Origin": "https://untrusted.example",
            },
            method="POST",
        )

        with self.assertRaises(HTTPError) as raised:
            urlopen(request, timeout=5)

        self.assertEqual(403, raised.exception.code)
        self.assertEqual([], FakeSettingsHandler.requests)

    def test_pi_settings_post_forwards_json_from_hmi_origin(self):
        origin = f"http://127.0.0.1:{self.hmi.server_port}"
        request = Request(
            self.proxy_url("/api/settings/timeout"),
            data=b'{"minutes":10}',
            headers={
                "Content-Type": "application/json",
                "Origin": origin,
            },
            method="POST",
        )

        with urlopen(request, timeout=5) as response:
            body = response.read()

        self.assertEqual(b'{"ok":true}', body)
        self.assertEqual(
            ("POST", "/timeout", "application/json", b'{"minutes":10}'),
            FakeSettingsHandler.requests[-1],
        )

    def test_sender_url_must_remain_loopback(self):
        with self.assertRaises(ValueError):
            hmi_server.create_server(
                HMI_ROOT,
                port=0,
                sender_url="http://192.168.7.188:8767",
                sender_token=TEST_TOKEN,
            )

    def test_settings_url_must_remain_loopback(self):
        with self.assertRaises(ValueError):
            hmi_server.create_server(
                HMI_ROOT,
                port=0,
                settings_url="http://192.168.7.188:8765",
                sender_token=TEST_TOKEN,
            )

    def test_camera_url_must_remain_loopback(self):
        with self.assertRaises(ValueError):
            hmi_server.create_server(
                HMI_ROOT,
                port=0,
                camera_url="http://10.10.10.20:8768",
                sender_token=TEST_TOKEN,
            )

    def test_token_can_be_loaded_from_a_systemd_credential_file(self):
        with tempfile.TemporaryDirectory() as directory:
            credentials = Path(directory)
            (credentials / "sender-token").write_text(
                f'CONVERTER_V2_SENDER_TOKEN="{TEST_TOKEN}"\n',
                encoding="utf-8",
            )
            token = hmi_server.load_sender_token(
                {"CREDENTIALS_DIRECTORY": directory}
            )
        self.assertEqual(TEST_TOKEN, token)


if __name__ == "__main__":
    unittest.main()
