#!/usr/bin/env python3
"""Static HMI server plus token-isolated sender and loopback camera proxies."""

from __future__ import annotations

import argparse
import functools
import json
import os
import re
import sys
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from typing import Mapping
from urllib.error import HTTPError, URLError
from urllib.parse import unquote, urlsplit
from urllib.request import Request, urlopen


SENDER_TOKEN_ENV = "CONVERTER_V2_SENDER_TOKEN"
SENDER_TOKEN_CREDENTIAL = "sender-token"
SETTINGS_GET_PATHS = {
    "/api/settings/status": "/status",
    "/api/settings/battery": "/battery",
    "/api/settings/timeout": "/timeout",
    "/api/settings/screen-off": "/screen-off",
}
CAMERA_READ_PATHS = {
    "/api/camera/status": "/api/v1/status",
}
SETTINGS_POST_PATHS = {
    "/api/settings/brightness": "/brightness",
    "/api/settings/timeout": "/timeout",
    "/api/settings/screen-off": "/screen-off",
    "/api/settings/reboot": "/reboot",
    "/api/settings/poweroff": "/poweroff",
}
SENDER_READ_PATHS = {
    "/api/sender/status": "/api/v1/status",
    "/api/sender/controller": "/api/v1/controller",
    "/api/sender/controller/settings": "/api/v1/controller/settings",
    "/api/sender/controller/runtime": "/api/v1/controller/runtime",
    "/api/sender/monitor": "/api/v1/monitor",
    "/api/sender/diagnostics": "/api/v1/diagnostics",
    "/api/sender/storage": "/api/v1/storage",
    "/api/sender/storage/integrity": "/api/v1/storage/integrity",
}
SENDER_RUNTIME_POST_PATHS = {
    "/api/sender/controller/runtime/feed-override":
        "/api/v1/controller/runtime/feed-override",
    "/api/sender/controller/runtime/hold":
        "/api/v1/controller/runtime/hold",
    "/api/sender/controller/runtime/pause-after-stroke":
        "/api/v1/controller/runtime/pause-after-stroke",
    "/api/sender/controller/runtime/resume":
        "/api/v1/controller/runtime/resume",
    "/api/sender/controller/runtime/stop":
        "/api/v1/controller/runtime/stop",
}
SENDER_COMMISSIONING_POST_PATHS = {
    "/api/sender/controller/commissioning/home-register": (
        "/api/v1/controller/home-register",
        "RUN_HOME_AND_REGISTER",
    ),
    "/api/sender/controller/commissioning/pen-up-park": (
        "/api/v1/controller/pen-up-park",
        "RUN_PEN_UP_AND_PARK",
    ),
}
PREVIEW_PATH = re.compile(
    r"^/api/sender/jobs/([A-Za-z0-9._-]{1,128})/preview\.svg$"
)
START_PATH = re.compile(
    r"^/api/sender/jobs/([A-Za-z0-9._-]{1,128})/start$"
)
REPRINT_PATH = re.compile(
    r"^/api/sender/work-queue/packages/([A-Za-z0-9._-]{1,128})/reprint$"
)
PACKAGE_PRINT_PATH = re.compile(
    r"^/api/sender/work-queue/packages/([A-Za-z0-9._-]{1,128})/print$"
)
OPERATOR_OWNER_ID = "xytheta-hmi-operator"
STATIC_FILES = {
    "",
    "/",
    "/index.html",
    "/app.js",
    "/live-preview.js",
    "/plasma-renderer.js",
    "/eta-estimator.js",
    "/operator-controls.js",
    "/viewport-fit.js",
    "/sender-client.js",
    "/styles.css",
    "/theta-turnstone-theme.css",
    "/desktop",
    "/desktop/",
    "/desktop/index.html",
    "/desktop/desktop.css",
    "/desktop/desktop.js",
    "/desktop/theta-turnstone-desktop.css",
}
STATIC_ASSET = re.compile(
    r"^/assets/[A-Za-z0-9._-]+\.(?:png|jpe?g|webp|svg|ttf|otf|woff2?)$",
    re.IGNORECASE,
)
MAX_PREVIEW_BYTES = 5 * 1024 * 1024
MAX_SENDER_READ_BYTES = 2 * 1024 * 1024
MAX_SENDER_RUNTIME_REQUEST_BYTES = 4096
MAX_SENDER_RUNTIME_RESPONSE_BYTES = 128 * 1024
SENDER_COMMISSIONING_TIMEOUT_SECONDS = 610
MAX_SETTINGS_REQUEST_BYTES = 4096
MAX_SETTINGS_RESPONSE_BYTES = 128 * 1024
MAX_CAMERA_STATUS_BYTES = 512 * 1024
MAX_CAMERA_STILL_BYTES = 8 * 1024 * 1024


def load_sender_token(
    environment: Mapping[str, str] | None = None,
    token_file: str | None = None,
) -> str:
    env = os.environ if environment is None else environment
    direct = env.get(SENDER_TOKEN_ENV, "").strip()
    if direct:
        return require_valid_token(direct)

    candidate_paths: list[Path] = []
    if token_file:
        candidate_paths.append(Path(token_file))
    credentials_directory = env.get("CREDENTIALS_DIRECTORY", "").strip()
    if credentials_directory:
        candidate_paths.append(Path(credentials_directory) / SENDER_TOKEN_CREDENTIAL)

    for path in candidate_paths:
        try:
            content = path.read_text(encoding="utf-8")
        except OSError:
            continue
        token = parse_environment_value(content, SENDER_TOKEN_ENV)
        if token:
            return require_valid_token(token)

    raise RuntimeError(
        f"{SENDER_TOKEN_ENV} is unavailable to the HMI proxy."
    )


def parse_environment_value(content: str, key: str) -> str:
    for raw_line in content.splitlines():
        line = raw_line.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        name, value = line.split("=", 1)
        name = name.strip()
        if name.startswith("export "):
            name = name[7:].strip()
        if name != key:
            continue
        value = value.strip()
        if len(value) >= 2 and value[0] == value[-1] and value[0] in {"'", '"'}:
            value = value[1:-1]
        return value
    return ""


def require_valid_token(token: str) -> str:
    if len(token) < 32 or any(character.isspace() for character in token):
        raise RuntimeError("The sender proxy token is missing or invalid.")
    return token


def require_loopback_service_url(value: str, service: str) -> str:
    parsed = urlsplit(value)
    if (
        parsed.scheme != "http"
        or parsed.hostname not in {"127.0.0.1", "localhost", "::1"}
        or parsed.query
        or parsed.fragment
    ):
        raise ValueError(
            f"The {service} URL must be an unadorned loopback HTTP URL."
        )
    return value.rstrip("/")


def require_loopback_sender_url(value: str) -> str:
    return require_loopback_service_url(value, "sender")


def require_loopback_settings_url(value: str) -> str:
    return require_loopback_service_url(value, "settings")


def require_loopback_camera_url(value: str) -> str:
    return require_loopback_service_url(value, "camera")


class HmiHttpServer(ThreadingHTTPServer):
    daemon_threads = True


class HmiRequestHandler(SimpleHTTPRequestHandler):
    server_version = "XYThetaHMI/1.0"
    extensions_map = {
        **SimpleHTTPRequestHandler.extensions_map,
        ".ttf": "font/ttf",
        ".otf": "font/otf",
        ".woff": "font/woff",
        ".woff2": "font/woff2",
    }

    def __init__(
        self,
        *args,
        directory: str,
        sender_url: str,
        settings_url: str,
        camera_url: str,
        sender_token: str,
        allow_runtime_controls: bool = False,
        allow_commissioning_macros: bool = False,
        **kwargs,
    ) -> None:
        self.sender_url = sender_url
        self.settings_url = settings_url
        self.camera_url = camera_url
        self.sender_token = sender_token
        self.allow_runtime_controls = bool(allow_runtime_controls)
        self.allow_commissioning_macros = bool(allow_commissioning_macros)
        super().__init__(*args, directory=directory, **kwargs)

    def do_HEAD(self) -> None:
        path = unquote(urlsplit(self.path).path)
        if self.is_static_path(path):
            super().do_HEAD()
        else:
            self.send_error(404)

    def do_GET(self) -> None:
        parsed = urlsplit(self.path)
        path = unquote(parsed.path)
        if path == "/api/sender/events":
            self.proxy_sender_events()
            return

        sender_path = SENDER_READ_PATHS.get(path)
        if sender_path:
            self.proxy_sender_read(sender_path)
            return
        if path == "/api/sender/runtime-policy":
            self.relay_json_response(
                200,
                "application/json",
                json.dumps(
                    {
                        "runtimeControlsEnabled":
                            self.allow_runtime_controls,
                        "commissioningMacrosEnabled":
                            self.allow_commissioning_macros,
                    },
                    separators=(",", ":"),
                ).encode("utf-8"),
                maximum_bytes=MAX_SETTINGS_RESPONSE_BYTES,
                service_label="Sender runtime policy",
            )
            return

        settings_path = SETTINGS_GET_PATHS.get(path)
        if settings_path:
            self.proxy_settings("GET", settings_path)
            return

        camera_path = CAMERA_READ_PATHS.get(path)
        if camera_path:
            self.proxy_camera_read(camera_path)
            return
        if path == "/api/camera/still":
            self.proxy_camera_still()
            return
        if path == "/api/camera/stream":
            self.proxy_camera_stream()
            return

        match = PREVIEW_PATH.fullmatch(path)
        if match:
            self.proxy_preview(match.group(1))
            return

        if not self.is_static_path(path):
            self.send_error(404)
            return
        super().do_GET()

    def do_POST(self) -> None:
        path = unquote(urlsplit(self.path).path)
        if path == "/api/client-diagnostics":
            self.record_client_diagnostics()
            return
        start_match = START_PATH.fullmatch(path)
        reprint_match = REPRINT_PATH.fullmatch(path)
        package_print_match = PACKAGE_PRINT_PATH.fullmatch(path)
        if start_match or reprint_match or package_print_match:
            if not self.allow_runtime_controls:
                self.relay_json_response(
                    403,
                    "application/json",
                    b'{"error":"Operator controls are disabled by the HMI proxy"}',
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender operator control",
                )
                return
            if not self.has_same_origin():
                self.relay_json_response(
                    403,
                    "application/json",
                    b'{"error":"Cross-origin operator control rejected"}',
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender operator control",
                )
                return
            if start_match:
                self.proxy_sender_start(start_match.group(1))
            elif reprint_match:
                self.proxy_sender_reprint(reprint_match.group(1))
            else:
                self.proxy_sender_print_package(
                    package_print_match.group(1)
                )
            return
        sender_runtime_path = SENDER_RUNTIME_POST_PATHS.get(path)
        if sender_runtime_path is not None:
            if not self.allow_runtime_controls:
                self.relay_json_response(
                    403,
                    "application/json",
                    b'{"error":"Runtime controls are disabled by the HMI proxy"}',
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender runtime control",
                )
                return
            if not self.has_same_origin():
                self.relay_json_response(
                    403,
                    "application/json",
                    b'{"error":"Cross-origin runtime control rejected"}',
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender runtime control",
                )
                return
            self.proxy_sender_runtime(sender_runtime_path)
            return
        commissioning = SENDER_COMMISSIONING_POST_PATHS.get(path)
        if commissioning is not None:
            if not self.allow_commissioning_macros:
                self.relay_json_response(
                    403,
                    "application/json",
                    b'{"error":"Commissioning macros are disabled by the HMI proxy"}',
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender commissioning macro",
                )
                return
            if not self.has_same_origin():
                self.relay_json_response(
                    403,
                    "application/json",
                    b'{"error":"Cross-origin commissioning macro rejected"}',
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender commissioning macro",
                )
                return
            self.proxy_sender_commissioning(commissioning[0], commissioning[1])
            return
        settings_path = SETTINGS_POST_PATHS.get(path)
        if settings_path is None:
            self.send_error(404)
            return
        if not self.has_same_origin():
            self.send_error(403, "Cross-origin settings mutation rejected")
            return
        self.proxy_settings("POST", settings_path)

    def record_client_diagnostics(self) -> None:
        if not self.has_same_origin():
            self.send_error(403, "Cross-origin diagnostic report rejected")
            return
        try:
            content_length = int(self.headers.get("Content-Length", ""))
        except ValueError:
            self.send_error(411, "Content-Length is required")
            return
        if content_length < 2 or content_length > 4096:
            self.send_error(413, "Diagnostic report must be 2 to 4096 bytes")
            return
        raw = self.rfile.read(content_length)
        try:
            document = json.loads(raw.decode("utf-8"))
        except (UnicodeDecodeError, json.JSONDecodeError):
            self.send_error(400, "Diagnostic report must be valid JSON")
            return
        if not isinstance(document, dict) or len(document) > 32:
            self.send_error(400, "Diagnostic report must be a bounded object")
            return
        canonical = json.dumps(
            document,
            sort_keys=True,
            separators=(",", ":"),
        )
        self.log_message("HMI_CLIENT_VIEWPORT %s", canonical)
        self.send_response(204)
        self.send_header("Cache-Control", "no-store")
        self.end_headers()

    def end_headers(self) -> None:
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("X-Frame-Options", "DENY")
        path = unquote(urlsplit(getattr(self, "path", "")).path)
        if self.is_static_path(path):
            self.send_header(
                "Cache-Control",
                "no-store, no-cache, must-revalidate, max-age=0",
            )
            self.send_header("Pragma", "no-cache")
            self.send_header("Expires", "0")
            if path in {
                "/",
                "/index.html",
                "/desktop",
                "/desktop/",
                "/desktop/index.html",
            }:
                self.send_header("Clear-Site-Data", '"cache"')
        self.send_header(
            "Content-Security-Policy",
            "default-src 'self'; "
            "script-src 'self'; "
            "style-src 'self' 'unsafe-inline'; "
            "img-src 'self' data:; "
            "connect-src 'self'; "
            "base-uri 'none'; frame-ancestors 'none'; form-action 'self'",
        )
        super().end_headers()

    def proxy_sender_events(self) -> None:
        response_started = False
        headers = {
            "Authorization": f"Bearer {self.sender_token}",
            "Accept": "text/event-stream",
            "Cache-Control": "no-cache",
        }
        last_event_id = self.headers.get("Last-Event-ID", "")
        if last_event_id:
            headers["Last-Event-ID"] = last_event_id
        request = Request(
            f"{self.sender_url}/api/v1/events",
            headers=headers,
            method="GET",
        )
        try:
            with urlopen(request, timeout=20) as upstream:
                self.send_response(upstream.status)
                self.send_header(
                    "Content-Type",
                    upstream.headers.get(
                        "Content-Type",
                        "text/event-stream; charset=utf-8",
                    ),
                )
                self.send_header("Cache-Control", "no-cache, no-transform")
                self.send_header("X-Accel-Buffering", "no")
                self.end_headers()
                response_started = True
                self.close_connection = True
                while True:
                    chunk = upstream.read1(8192)
                    if not chunk:
                        break
                    self.wfile.write(chunk)
                    self.wfile.flush()
        except (BrokenPipeError, ConnectionResetError):
            return
        except (HTTPError, URLError, OSError, TimeoutError):
            if not response_started and not self.wfile.closed:
                self.send_error(503, "Sender monitor unavailable")

    def proxy_preview(self, job_id: str) -> None:
        request = Request(
            f"{self.sender_url}/api/v1/jobs/{job_id}/preview.svg",
            headers={
                "Authorization": f"Bearer {self.sender_token}",
                "Accept": "image/svg+xml",
            },
            method="GET",
        )
        try:
            with urlopen(request, timeout=10) as upstream:
                content = upstream.read(MAX_PREVIEW_BYTES + 1)
                if len(content) > MAX_PREVIEW_BYTES:
                    self.send_error(502, "Sender preview exceeded its size limit")
                    return
                self.send_response(upstream.status)
                self.send_header(
                    "Content-Type",
                    upstream.headers.get("Content-Type", "image/svg+xml"),
                )
                self.send_header("Cache-Control", "no-store")
                self.send_header("Content-Length", str(len(content)))
                self.end_headers()
                self.wfile.write(content)
        except HTTPError as error:
            self.send_error(404 if error.code == 404 else 503)
        except (URLError, OSError, TimeoutError):
            self.send_error(503, "Sender preview unavailable")

    def proxy_sender_read(self, upstream_path: str) -> None:
        request = Request(
            f"{self.sender_url}{upstream_path}",
            headers={
                "Authorization": f"Bearer {self.sender_token}",
                "Accept": "application/json",
            },
            method="GET",
        )
        try:
            with urlopen(request, timeout=15) as upstream:
                self.relay_json_response(
                    upstream.status,
                    upstream.headers.get("Content-Type", "application/json"),
                    upstream.read(MAX_SENDER_READ_BYTES + 1),
                    maximum_bytes=MAX_SENDER_READ_BYTES,
                    service_label="Sender monitor",
                )
        except HTTPError as error:
            self.relay_json_response(
                error.code,
                error.headers.get("Content-Type", "application/json"),
                error.read(MAX_SENDER_READ_BYTES + 1),
                maximum_bytes=MAX_SENDER_READ_BYTES,
                service_label="Sender monitor",
            )
        except (URLError, OSError, TimeoutError):
            self.send_error(503, "Sender monitor data unavailable")

    def proxy_sender_runtime(self, upstream_path: str) -> None:
        payload: bytes | None = None
        if upstream_path.endswith("/feed-override"):
            content_type = self.headers.get("Content-Type", "")
            if not content_type.casefold().startswith("application/json"):
                self.send_error(415, "Runtime requests must use JSON")
                return
            try:
                content_length = int(
                    self.headers.get("Content-Length", "")
                )
            except ValueError:
                self.send_error(411, "Content-Length is required")
                return
            if (
                content_length < 1
                or content_length > MAX_SENDER_RUNTIME_REQUEST_BYTES
            ):
                self.send_error(
                    413,
                    "Runtime request body is too large",
                )
                return
            raw_payload = self.rfile.read(content_length)
            try:
                document = json.loads(raw_payload.decode("utf-8"))
            except (UnicodeDecodeError, json.JSONDecodeError):
                self.send_error(400, "Runtime request must be valid JSON")
                return
            if (
                not isinstance(document, dict)
                or set(document) != {"percent"}
                or type(document.get("percent")) is not int
                or not 10 <= document["percent"] <= 200
            ):
                self.send_error(
                    400,
                    "Feed override must contain only an integer percent from 10 to 200",
                )
                return
            payload = json.dumps(
                {"percent": document["percent"]},
                separators=(",", ":"),
            ).encode("utf-8")
        else:
            try:
                content_length = int(
                    self.headers.get("Content-Length", "0") or "0"
                )
            except ValueError:
                self.send_error(400, "Invalid Content-Length")
                return
            if content_length != 0:
                self.send_error(
                    400,
                    "This runtime action does not accept a request body",
                )
                return

        headers = {
            "Authorization": f"Bearer {self.sender_token}",
            "Accept": "application/json",
        }
        if payload is not None:
            headers["Content-Type"] = "application/json"
        request = Request(
            f"{self.sender_url}{upstream_path}",
            data=payload,
            headers=headers,
            method="POST",
        )
        try:
            with urlopen(request, timeout=10) as upstream:
                self.relay_json_response(
                    upstream.status,
                    upstream.headers.get(
                        "Content-Type",
                        "application/json",
                    ),
                    upstream.read(MAX_SENDER_RUNTIME_RESPONSE_BYTES + 1),
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender runtime control",
                )
        except HTTPError as error:
            self.relay_json_response(
                error.code,
                error.headers.get(
                    "Content-Type",
                    "application/json",
                ),
                error.read(MAX_SENDER_RUNTIME_RESPONSE_BYTES + 1),
                maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                service_label="Sender runtime control",
            )
        except (URLError, OSError, TimeoutError):
            self.send_error(503, "Sender runtime control unavailable")

    def proxy_sender_start(self, job_id: str) -> None:
        try:
            content_length = int(self.headers.get("Content-Length", "0") or "0")
        except ValueError:
            self.send_error(400, "Invalid Content-Length")
            return
        if content_length != 0:
            self.send_error(400, "Start does not accept a request body")
            return

        job_path = f"/api/v1/jobs/{job_id}"
        try:
            job_result = self.exchange_sender_json("GET", job_path)
            if job_result[0] >= 400:
                self.relay_sender_json(job_result, "Sender operator control")
                return
            state = self.job_state(job_result[2])
            if state in {"Uploaded", "Stopped"}:
                actions = ("validate", "preflight", "start")
            elif state == "Validated":
                actions = ("preflight", "start")
            elif state == "Ready":
                actions = ("start",)
            else:
                self.relay_json_response(
                    409,
                    "application/json",
                    json.dumps(
                        {
                            "error":
                                f"Job {job_id} is {state}; Start requires "
                                "Uploaded, Validated, Ready, or Stopped."
                        },
                        separators=(",", ":"),
                    ).encode("utf-8"),
                    maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
                    service_label="Sender operator control",
                )
                return
            claimed = self.exchange_sender_json(
                "POST",
                "/api/v1/owner/claim",
                payload=json.dumps(
                    {"ownerId": OPERATOR_OWNER_ID},
                    separators=(",", ":"),
                ).encode("utf-8"),
            )
            if claimed[0] >= 400:
                self.relay_sender_json(claimed, "Sender operator control")
                return
            lease_token = self.extract_lease_token(claimed[2])
        except (URLError, OSError, TimeoutError, ValueError, json.JSONDecodeError):
            self.send_error(503, "Sender operator control unavailable")
            return

        outcome = None
        unavailable = False
        try:
            result = job_result
            for action in actions:
                result = self.exchange_sender_json(
                    "POST",
                    f"{job_path}/{action}",
                    lease_token=lease_token,
                    timeout=30,
                )
                if result[0] >= 400:
                    outcome = result
                    break
            else:
                outcome = result
        except (URLError, OSError, TimeoutError, ValueError, json.JSONDecodeError):
            unavailable = True
        finally:
            try:
                self.exchange_sender_json(
                    "POST",
                    "/api/v1/owner/release",
                    lease_token=lease_token,
                    timeout=10,
                )
            except (URLError, OSError, TimeoutError):
                pass
        if unavailable:
            self.send_error(503, "Sender operator control unavailable")
        elif outcome is not None:
            self.relay_sender_json(outcome, "Sender operator control")

    def proxy_sender_reprint(self, package_id: str) -> None:
        self.proxy_sender_package_action(package_id, "reprint")

    def proxy_sender_print_package(self, package_id: str) -> None:
        self.proxy_sender_package_action(package_id, "print")

    def proxy_sender_package_action(
        self,
        package_id: str,
        action: str,
    ) -> None:
        if action not in {"print", "reprint"}:
            raise ValueError("Unsupported package action")
        action_label = "Reprint" if action == "reprint" else "Package print"
        try:
            content_length = int(self.headers.get("Content-Length", "0") or "0")
        except ValueError:
            self.send_error(400, "Invalid Content-Length")
            return
        if content_length != 0:
            self.send_error(
                400,
                f"{action_label} does not accept a request body",
            )
            return

        try:
            claimed = self.exchange_sender_json(
                "POST",
                "/api/v1/owner/claim",
                payload=json.dumps(
                    {"ownerId": OPERATOR_OWNER_ID},
                    separators=(",", ":"),
                ).encode("utf-8"),
            )
            if claimed[0] >= 400:
                self.relay_sender_json(claimed, "Sender operator control")
                return
            lease_token = self.extract_lease_token(claimed[2])
        except (URLError, OSError, TimeoutError, ValueError, json.JSONDecodeError):
            self.send_error(503, "Sender operator control unavailable")
            return

        outcome = None
        unavailable = False
        try:
            outcome = self.exchange_sender_json(
                "POST",
                f"/api/v1/work-queue/packages/{package_id}/{action}",
                lease_token=lease_token,
                timeout=30,
            )
        except (URLError, OSError, TimeoutError, ValueError, json.JSONDecodeError):
            unavailable = True
        finally:
            try:
                self.exchange_sender_json(
                    "POST",
                    "/api/v1/owner/release",
                    lease_token=lease_token,
                    timeout=10,
                )
            except (URLError, OSError, TimeoutError):
                pass
        if unavailable:
            self.send_error(503, "Sender operator control unavailable")
        elif outcome is not None:
            self.relay_sender_json(outcome, "Sender operator control")

    def proxy_sender_commissioning(
        self,
        upstream_path: str,
        confirmation: str,
    ) -> None:
        try:
            content_length = int(self.headers.get("Content-Length", "0") or "0")
        except ValueError:
            self.send_error(400, "Invalid Content-Length")
            return
        if content_length != 0:
            self.send_error(
                400,
                "Commissioning macro does not accept a request body",
            )
            return

        try:
            claimed = self.exchange_sender_json(
                "POST",
                "/api/v1/owner/claim",
                payload=json.dumps(
                    {"ownerId": OPERATOR_OWNER_ID},
                    separators=(",", ":"),
                ).encode("utf-8"),
            )
            if claimed[0] >= 400:
                self.relay_sender_json(claimed, "Sender commissioning macro")
                return
            lease_token = self.extract_lease_token(claimed[2])
        except (URLError, OSError, TimeoutError, ValueError, json.JSONDecodeError):
            self.send_error(503, "Sender commissioning macro unavailable")
            return

        outcome = None
        unavailable = False
        try:
            outcome = self.exchange_sender_json(
                "POST",
                upstream_path,
                lease_token=lease_token,
                extra_headers={"X-Commissioning-Confirm": confirmation},
                timeout=SENDER_COMMISSIONING_TIMEOUT_SECONDS,
            )
        except (URLError, OSError, TimeoutError, ValueError, json.JSONDecodeError):
            unavailable = True
        finally:
            try:
                self.exchange_sender_json(
                    "POST",
                    "/api/v1/owner/release",
                    lease_token=lease_token,
                    timeout=10,
                )
            except (URLError, OSError, TimeoutError):
                pass
        if unavailable:
            self.send_error(503, "Sender commissioning macro unavailable")
        elif outcome is not None:
            self.relay_sender_json(outcome, "Sender commissioning macro")

    def exchange_sender_json(
        self,
        method: str,
        upstream_path: str,
        *,
        payload: bytes | None = None,
        lease_token: str | None = None,
        extra_headers: Mapping[str, str] | None = None,
        timeout: int = 15,
    ) -> tuple[int, str, bytes]:
        headers = {
            "Authorization": f"Bearer {self.sender_token}",
            "Accept": "application/json",
        }
        if payload is not None:
            headers["Content-Type"] = "application/json"
        if lease_token is not None:
            headers["X-Owner-Lease"] = lease_token
        if extra_headers is not None:
            headers.update(extra_headers)
        request = Request(
            f"{self.sender_url}{upstream_path}",
            data=payload,
            headers=headers,
            method=method,
        )
        try:
            with urlopen(request, timeout=timeout) as upstream:
                body = upstream.read(MAX_SENDER_RUNTIME_RESPONSE_BYTES + 1)
                if len(body) > MAX_SENDER_RUNTIME_RESPONSE_BYTES:
                    raise ValueError("Sender response exceeded its size limit")
                return (
                    upstream.status,
                    upstream.headers.get("Content-Type", "application/json"),
                    body,
                )
        except HTTPError as error:
            body = error.read(MAX_SENDER_RUNTIME_RESPONSE_BYTES + 1)
            if len(body) > MAX_SENDER_RUNTIME_RESPONSE_BYTES:
                body = b'{"error":"Sender error response exceeded its size limit"}'
            return error.code, "application/json", body

    def relay_sender_json(
        self,
        result: tuple[int, str, bytes],
        service_label: str,
    ) -> None:
        status, content_type, body = result
        self.relay_json_response(
            status,
            content_type,
            body,
            maximum_bytes=MAX_SENDER_RUNTIME_RESPONSE_BYTES,
            service_label=service_label,
        )

    @staticmethod
    def extract_lease_token(body: bytes) -> str:
        document = json.loads(body.decode("utf-8"))
        token = document.get("leaseToken") if isinstance(document, dict) else None
        if not isinstance(token, str) or len(token) < 16:
            raise ValueError("Sender lease response did not contain a token")
        return token

    @staticmethod
    def job_state(body: bytes) -> str:
        document = json.loads(body.decode("utf-8"))
        state = document.get("state") if isinstance(document, dict) else None
        if not isinstance(state, str) or not state:
            raise ValueError("Sender job response did not contain a state")
        return state

    def proxy_camera_read(self, upstream_path: str) -> None:
        request = Request(
            f"{self.camera_url}{upstream_path}",
            headers={"Accept": "application/json"},
            method="GET",
        )
        try:
            with urlopen(request, timeout=10) as upstream:
                self.relay_json_response(
                    upstream.status,
                    upstream.headers.get("Content-Type", "application/json"),
                    upstream.read(MAX_CAMERA_STATUS_BYTES + 1),
                    maximum_bytes=MAX_CAMERA_STATUS_BYTES,
                    service_label="Camera adapter",
                )
        except HTTPError as error:
            self.relay_json_response(
                error.code,
                error.headers.get("Content-Type", "application/json"),
                error.read(MAX_CAMERA_STATUS_BYTES + 1),
                maximum_bytes=MAX_CAMERA_STATUS_BYTES,
                service_label="Camera adapter",
            )
        except (URLError, OSError, TimeoutError):
            self.send_error(503, "Camera adapter unavailable")

    def proxy_camera_still(self) -> None:
        request = Request(
            f"{self.camera_url}/api/v1/still",
            headers={"Accept": "image/jpeg"},
            method="GET",
        )
        try:
            with urlopen(request, timeout=15) as upstream:
                content_type = upstream.headers.get("Content-Type", "").split(
                    ";",
                    1,
                )[0].strip().casefold()
                if content_type != "image/jpeg":
                    self.send_error(502, "Camera still was not JPEG")
                    return
                content = upstream.read(MAX_CAMERA_STILL_BYTES + 1)
                if len(content) > MAX_CAMERA_STILL_BYTES:
                    self.send_error(502, "Camera still exceeded its size limit")
                    return
                self.send_response(upstream.status)
                self.send_header("Content-Type", "image/jpeg")
                self.send_header("Cache-Control", "no-store")
                self.send_header("Content-Length", str(len(content)))
                for header in (
                    "X-Camera-Source-Index",
                    "X-Camera-Received-At",
                    "X-Camera-Device-Timestamp",
                    "X-Camera-Capture-Id",
                    "X-Camera-Device-Uptime-Ms",
                ):
                    value = upstream.headers.get(header, "")
                    if value:
                        self.send_header(header, value)
                self.end_headers()
                self.wfile.write(content)
        except HTTPError as error:
            self.relay_camera_service_error(error)
        except (URLError, OSError, TimeoutError):
            self.send_error(503, "Camera still unavailable")

    def proxy_camera_stream(self) -> None:
        response_started = False
        request = Request(
            f"{self.camera_url}/api/v1/stream",
            headers={"Accept": "multipart/x-mixed-replace"},
            method="GET",
        )
        try:
            with urlopen(request, timeout=20) as upstream:
                content_type = upstream.headers.get(
                    "Content-Type",
                    "multipart/x-mixed-replace; boundary=frame",
                )
                if not content_type.casefold().startswith(
                    "multipart/x-mixed-replace"
                ):
                    self.send_error(502, "Camera stream was not MJPEG")
                    return
                self.send_response(upstream.status)
                self.send_header("Content-Type", content_type)
                self.send_header("Cache-Control", "no-store, no-transform")
                self.send_header("X-Accel-Buffering", "no")
                self.end_headers()
                response_started = True
                self.close_connection = True
                while True:
                    chunk = upstream.read1(16 * 1024)
                    if not chunk:
                        break
                    self.wfile.write(chunk)
                    self.wfile.flush()
        except (BrokenPipeError, ConnectionResetError):
            return
        except HTTPError as error:
            if not response_started:
                self.relay_camera_service_error(error)
        except (URLError, OSError, TimeoutError):
            if not response_started:
                self.send_error(503, "Camera stream unavailable")

    def relay_camera_service_error(self, error: HTTPError) -> None:
        content_type = error.headers.get("Content-Type", "")
        if content_type.casefold().startswith("application/json"):
            self.relay_json_response(
                error.code,
                content_type,
                error.read(MAX_CAMERA_STATUS_BYTES + 1),
                maximum_bytes=MAX_CAMERA_STATUS_BYTES,
                service_label="Camera adapter",
            )
            return
        self.send_error(503, "Camera adapter unavailable")

    def has_same_origin(self) -> bool:
        origin = self.headers.get("Origin", "").strip()
        if not origin:
            return True
        parsed = urlsplit(origin)
        request_host = self.headers.get("Host", "").strip()
        return (
            parsed.scheme in {"http", "https"}
            and bool(request_host)
            and parsed.netloc.casefold() == request_host.casefold()
        )

    def proxy_settings(self, method: str, upstream_path: str) -> None:
        payload: bytes | None = None
        if method == "POST":
            content_type = self.headers.get("Content-Type", "")
            if not content_type.casefold().startswith("application/json"):
                self.send_error(415, "Settings requests must use JSON")
                return
            try:
                content_length = int(self.headers.get("Content-Length", ""))
            except ValueError:
                self.send_error(411, "Content-Length is required")
                return
            if content_length < 1 or content_length > MAX_SETTINGS_REQUEST_BYTES:
                self.send_error(413, "Settings request body is too large")
                return
            payload = self.rfile.read(content_length)

        headers = {"Accept": "application/json"}
        if payload is not None:
            headers["Content-Type"] = "application/json"
        request = Request(
            f"{self.settings_url}{upstream_path}",
            data=payload,
            headers=headers,
            method=method,
        )
        try:
            with urlopen(request, timeout=10) as upstream:
                self.relay_json_response(
                    upstream.status,
                    upstream.headers.get("Content-Type", "application/json"),
                    upstream.read(MAX_SETTINGS_RESPONSE_BYTES + 1),
                    maximum_bytes=MAX_SETTINGS_RESPONSE_BYTES,
                    service_label="Pi settings",
                )
        except HTTPError as error:
            self.relay_json_response(
                error.code,
                error.headers.get("Content-Type", "application/json"),
                error.read(MAX_SETTINGS_RESPONSE_BYTES + 1),
                maximum_bytes=MAX_SETTINGS_RESPONSE_BYTES,
                service_label="Pi settings",
            )
        except (URLError, OSError, TimeoutError):
            self.send_error(503, "Pi settings service unavailable")

    def relay_json_response(
        self,
        status: int,
        content_type: str,
        content: bytes,
        *,
        maximum_bytes: int = MAX_SETTINGS_RESPONSE_BYTES,
        service_label: str = "Pi settings",
    ) -> None:
        if len(content) > maximum_bytes:
            self.send_error(502, f"{service_label} response exceeded its size limit")
            return
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(content)))
        self.end_headers()
        self.wfile.write(content)

    @staticmethod
    def is_static_path(path: str) -> bool:
        if path in STATIC_FILES:
            return True
        return path != "/" and STATIC_ASSET.fullmatch(path) is not None


def create_server(
    root: Path,
    *,
    sender_token: str,
    bind: str = "127.0.0.1",
    port: int = 8766,
    sender_url: str = "http://127.0.0.1:8767",
    settings_url: str = "http://127.0.0.1:8765",
    camera_url: str = "http://127.0.0.1:8768",
    allow_runtime_controls: bool = False,
    allow_commissioning_macros: bool = False,
) -> HmiHttpServer:
    if not root.is_dir():
        raise ValueError(f"HMI root does not exist: {root}")
    if allow_commissioning_macros and not allow_runtime_controls:
        raise ValueError(
            "Commissioning macros require the operator control proxy."
        )
    normalized_sender_url = require_loopback_sender_url(sender_url)
    normalized_settings_url = require_loopback_settings_url(settings_url)
    normalized_camera_url = require_loopback_camera_url(camera_url)
    handler = functools.partial(
        HmiRequestHandler,
        directory=str(root),
        sender_url=normalized_sender_url,
        settings_url=normalized_settings_url,
        camera_url=normalized_camera_url,
        sender_token=require_valid_token(sender_token),
        allow_runtime_controls=allow_runtime_controls,
        allow_commissioning_macros=allow_commissioning_macros,
    )
    return HmiHttpServer((bind, port), handler)


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bind", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8766)
    parser.add_argument(
        "--root",
        type=Path,
        default=Path(__file__).resolve().parent,
    )
    parser.add_argument("--sender-url", default="http://127.0.0.1:8767")
    parser.add_argument("--settings-url", default="http://127.0.0.1:8765")
    parser.add_argument("--camera-url", default="http://127.0.0.1:8768")
    parser.add_argument("--token-file")
    parser.add_argument(
        "--allow-runtime-controls",
        action="store_true",
        help=(
            "Expose the fixed feed-override and active-job hold/resume/stop "
            "proxy routes. Disabled by default."
        ),
    )
    parser.add_argument(
        "--allow-commissioning-macros",
        action="store_true",
        help=(
            "Also expose the two fixed Home & Register and Pen Up & Park "
            "commissioning routes. Requires --allow-runtime-controls; "
            "disabled by default."
        ),
    )
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    try:
        sender_token = load_sender_token(token_file=args.token_file)
        server = create_server(
            args.root.resolve(),
            sender_token=sender_token,
            bind=args.bind,
            port=args.port,
            sender_url=args.sender_url,
            settings_url=args.settings_url,
            camera_url=args.camera_url,
            allow_runtime_controls=args.allow_runtime_controls,
            allow_commissioning_macros=args.allow_commissioning_macros,
        )
    except (RuntimeError, ValueError, OSError) as error:
        print(f"HMI monitor proxy startup failed: {error}", file=sys.stderr)
        return 2

    print(
        f"XY-Theta HMI listening on http://{args.bind}:{server.server_port}/ "
        f"with read-only sender proxy {args.sender_url} "
        f"(runtime controls "
        f"{'enabled' if args.allow_runtime_controls else 'disabled'}) "
        f"(commissioning macros "
        f"{'enabled' if args.allow_commissioning_macros else 'disabled'}) "
        f"same-origin settings proxy {args.settings_url} "
        f"and loopback camera proxy {args.camera_url}",
        flush=True,
    )
    try:
        server.serve_forever(poll_interval=0.5)
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
