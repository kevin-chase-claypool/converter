#!/usr/bin/env python3
"""Loopback-only ESP32-P4 camera status, still, and MJPEG adapter."""

from __future__ import annotations

import argparse
import io
import json
import os
import re
import sys
import threading
import time
from dataclasses import dataclass
from datetime import datetime, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from typing import Any, Mapping
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import HTTPRedirectHandler, Request, build_opener


MAX_STATUS_BYTES = 256 * 1024
MAX_ERROR_CHARS = 240
SAFE_HEADER = re.compile(r"[^\x20-\x7e]")
LOOPBACK_BINDS = {"127.0.0.1", "::1"}


def utc_now() -> datetime:
    return datetime.now(timezone.utc)


def isoformat(value: datetime | None) -> str | None:
    if value is None:
        return None
    return value.astimezone(timezone.utc).isoformat(timespec="milliseconds").replace(
        "+00:00",
        "Z",
    )


def parse_bool(value: str, name: str) -> bool:
    normalized = value.strip().casefold()
    if normalized in {"1", "true", "yes", "on"}:
        return True
    if normalized in {"0", "false", "no", "off"}:
        return False
    raise ValueError(f"{name} must be true or false.")


def parse_int(
    value: str,
    name: str,
    *,
    minimum: int,
    maximum: int,
) -> int:
    try:
        parsed = int(value, 10)
    except ValueError as error:
        raise ValueError(f"{name} must be an integer.") from error
    if parsed < minimum or parsed > maximum:
        raise ValueError(f"{name} must be between {minimum} and {maximum}.")
    return parsed


def validate_path(value: str, name: str) -> str:
    if (
        not value
        or not value.startswith("/")
        or value.startswith("//")
        or any(character in value for character in ("\r", "\n", "?", "#"))
    ):
        raise ValueError(f"{name} must be an absolute path without a query.")
    return value


@dataclass(frozen=True)
class CameraConfig:
    enabled: bool = False
    scheme: str = "http"
    host: str = "10.10.10.20"
    control_port: int = 80
    stream_port: int = 81
    status_path: str = "/api/get_camera_info"
    capture_path: str = "/api/capture_image"
    stream_path: str = "/stream"
    source_index: int = 0
    http_timeout_ms: int = 5_000
    stale_after_ms: int = 10_000
    status_cache_ms: int = 3_000
    maximum_still_bytes: int = 8 * 1024 * 1024
    maximum_stream_clients: int = 2
    stream_poll_interval_ms: int = 1_000
    stream_preview_enabled: bool = True
    stream_preview_max_edge: int = 960
    stream_preview_jpeg_quality: int = 75
    stream_preview_interval_ms: int = 250

    @classmethod
    def from_environment(
        cls,
        environment: Mapping[str, str] | None = None,
    ) -> "CameraConfig":
        env = os.environ if environment is None else environment

        def value(name: str, default: str) -> str:
            return env.get(name, default).strip()

        config = cls(
            enabled=parse_bool(value("CAMERA_ENABLED", "false"), "CAMERA_ENABLED"),
            scheme=value("CAMERA_SCHEME", "http").casefold(),
            host=value("CAMERA_HOST", "10.10.10.20"),
            control_port=parse_int(
                value("CAMERA_CONTROL_PORT", "80"),
                "CAMERA_CONTROL_PORT",
                minimum=1,
                maximum=65_535,
            ),
            stream_port=parse_int(
                value("CAMERA_STREAM_PORT", "81"),
                "CAMERA_STREAM_PORT",
                minimum=1,
                maximum=65_535,
            ),
            status_path=value("CAMERA_STATUS_PATH", "/api/get_camera_info"),
            capture_path=value("CAMERA_CAPTURE_PATH", "/api/capture_image"),
            stream_path=value("CAMERA_STREAM_PATH", "/stream"),
            source_index=parse_int(
                value("CAMERA_SOURCE_INDEX", "0"),
                "CAMERA_SOURCE_INDEX",
                minimum=0,
                maximum=31,
            ),
            http_timeout_ms=parse_int(
                value("CAMERA_HTTP_TIMEOUT_MS", "5000"),
                "CAMERA_HTTP_TIMEOUT_MS",
                minimum=100,
                maximum=60_000,
            ),
            stale_after_ms=parse_int(
                value("CAMERA_STALE_AFTER_MS", "10000"),
                "CAMERA_STALE_AFTER_MS",
                minimum=100,
                maximum=300_000,
            ),
            status_cache_ms=parse_int(
                value("CAMERA_STATUS_CACHE_MS", "3000"),
                "CAMERA_STATUS_CACHE_MS",
                minimum=0,
                maximum=60_000,
            ),
            maximum_still_bytes=parse_int(
                value("CAMERA_MAXIMUM_STILL_BYTES", "8388608"),
                "CAMERA_MAXIMUM_STILL_BYTES",
                minimum=1024,
                maximum=64 * 1024 * 1024,
            ),
            maximum_stream_clients=parse_int(
                value("CAMERA_MAXIMUM_STREAM_CLIENTS", "2"),
                "CAMERA_MAXIMUM_STREAM_CLIENTS",
                minimum=1,
                maximum=8,
            ),
            stream_poll_interval_ms=parse_int(
                value("CAMERA_STREAM_POLL_INTERVAL_MS", "1000"),
                "CAMERA_STREAM_POLL_INTERVAL_MS",
                minimum=100,
                maximum=10_000,
            ),
            stream_preview_enabled=parse_bool(
                value("CAMERA_STREAM_PREVIEW_ENABLED", "true"),
                "CAMERA_STREAM_PREVIEW_ENABLED",
            ),
            stream_preview_max_edge=parse_int(
                value("CAMERA_STREAM_PREVIEW_MAX_EDGE", "960"),
                "CAMERA_STREAM_PREVIEW_MAX_EDGE",
                minimum=320,
                maximum=4096,
            ),
            stream_preview_jpeg_quality=parse_int(
                value("CAMERA_STREAM_PREVIEW_JPEG_QUALITY", "75"),
                "CAMERA_STREAM_PREVIEW_JPEG_QUALITY",
                minimum=30,
                maximum=95,
            ),
            stream_preview_interval_ms=parse_int(
                value("CAMERA_STREAM_PREVIEW_INTERVAL_MS", "250"),
                "CAMERA_STREAM_PREVIEW_INTERVAL_MS",
                minimum=100,
                maximum=10_000,
            ),
        )
        config.validate()
        return config

    def validate(self) -> None:
        if self.scheme not in {"http", "https"}:
            raise ValueError("CAMERA_SCHEME must be http or https.")
        if not 1 <= self.control_port <= 65_535:
            raise ValueError("CAMERA_CONTROL_PORT must be between 1 and 65535.")
        if not 1 <= self.stream_port <= 65_535:
            raise ValueError("CAMERA_STREAM_PORT must be between 1 and 65535.")
        if (
            not self.host
            or any(character.isspace() for character in self.host)
            or any(character in self.host for character in ("/", "\\", ":", "@"))
        ):
            raise ValueError(
                "CAMERA_HOST must contain only a hostname or IPv4 address."
            )
        validate_path(self.status_path, "CAMERA_STATUS_PATH")
        validate_path(self.capture_path, "CAMERA_CAPTURE_PATH")
        validate_path(self.stream_path, "CAMERA_STREAM_PATH")
        if not 0 <= self.source_index <= 31:
            raise ValueError("CAMERA_SOURCE_INDEX must be between 0 and 31.")
        if not 100 <= self.http_timeout_ms <= 60_000:
            raise ValueError("CAMERA_HTTP_TIMEOUT_MS is outside its limit.")
        if not 100 <= self.stale_after_ms <= 300_000:
            raise ValueError("CAMERA_STALE_AFTER_MS is outside its limit.")
        if not 1024 <= self.maximum_still_bytes <= 64 * 1024 * 1024:
            raise ValueError("CAMERA_MAXIMUM_STILL_BYTES is outside its limit.")
        if not 1 <= self.maximum_stream_clients <= 8:
            raise ValueError("CAMERA_MAXIMUM_STREAM_CLIENTS is outside its limit.")
        if not 100 <= self.stream_poll_interval_ms <= 10_000:
            raise ValueError(
                "CAMERA_STREAM_POLL_INTERVAL_MS is outside its limit."
            )
        if not 320 <= self.stream_preview_max_edge <= 4096:
            raise ValueError(
                "CAMERA_STREAM_PREVIEW_MAX_EDGE is outside its limit."
            )
        if not 30 <= self.stream_preview_jpeg_quality <= 95:
            raise ValueError(
                "CAMERA_STREAM_PREVIEW_JPEG_QUALITY is outside its limit."
            )
        if not 100 <= self.stream_preview_interval_ms <= 10_000:
            raise ValueError(
                "CAMERA_STREAM_PREVIEW_INTERVAL_MS is outside its limit."
            )
        if self.stale_after_ms < self.http_timeout_ms:
            raise ValueError(
                "CAMERA_STALE_AFTER_MS must not be shorter than "
                "CAMERA_HTTP_TIMEOUT_MS."
            )

    @property
    def endpoint(self) -> str:
        return f"{self.host}:{self.control_port}"

    @property
    def timeout_seconds(self) -> float:
        return self.http_timeout_ms / 1000

    @property
    def status_url(self) -> str:
        return self._url(self.control_port, self.status_path)

    @property
    def capture_url(self) -> str:
        return self._url(
            self.control_port,
            f"{self.capture_path}?source={self.source_index}",
        )

    @property
    def stream_url(self) -> str:
        return self._url(self.stream_port, self.stream_path)

    def _url(self, port: int, path: str) -> str:
        return f"{self.scheme}://{self.host}:{port}{path}"


class NoRedirectHandler(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        return None


CAMERA_HTTP = build_opener(NoRedirectHandler)


def first_value(mapping: Mapping[str, Any], *names: str) -> Any:
    for name in names:
        if name in mapping and mapping[name] is not None:
            return mapping[name]
    return None


def number_or_none(value: Any) -> float | None:
    if isinstance(value, bool):
        return None
    try:
        parsed = float(value)
    except (TypeError, ValueError):
        return None
    return parsed if parsed >= 0 and parsed != float("inf") else None


def integer_or_none(value: Any) -> int | None:
    parsed = number_or_none(value)
    return int(parsed) if parsed is not None else None


def normalize_resolution(value: Any) -> dict[str, int]:
    if not isinstance(value, Mapping):
        return {"width": 0, "height": 0}
    width = integer_or_none(first_value(value, "width", "w")) or 0
    height = integer_or_none(first_value(value, "height", "h")) or 0
    return {"width": max(0, width), "height": max(0, height)}


def normalize_quality(value: Any) -> dict[str, int | None] | None:
    if not isinstance(value, Mapping):
        return None
    minimum = integer_or_none(first_value(value, "minimum", "min")) or 0
    maximum = integer_or_none(first_value(value, "maximum", "max")) or 0
    step = integer_or_none(first_value(value, "step")) or 1
    default = integer_or_none(first_value(value, "default"))
    return {
        "minimum": minimum,
        "maximum": maximum,
        "step": max(1, step),
        "default": default,
    }


def normalize_image_formats(value: Any) -> list[dict[str, Any]]:
    if not isinstance(value, list):
        return []
    formats: list[dict[str, Any]] = []
    for index, item in enumerate(value[:16]):
        if isinstance(item, Mapping):
            format_id = integer_or_none(first_value(item, "id", "value", "format"))
            description = str(
                first_value(item, "description", "name", "format") or ""
            )[:120]
            quality = normalize_quality(
                first_value(item, "quality", "qualityRange", "quality_range")
            )
        else:
            format_id = integer_or_none(item)
            description = ""
            quality = None
        if format_id is None:
            format_id = index
        formats.append(
            {
                "id": max(0, format_id),
                "description": description,
                "quality": quality,
            }
        )
    return formats


def candidate_sources(payload: Any) -> list[Any]:
    if isinstance(payload, list):
        return payload
    if not isinstance(payload, Mapping):
        return []
    for name in ("sources", "cameras", "camera"):
        value = payload.get(name)
        if isinstance(value, list):
            return value
        if isinstance(value, Mapping):
            return [value]
    for name in ("camera_info", "cameraInfo", "data"):
        value = payload.get(name)
        if isinstance(value, (list, Mapping)):
            nested = candidate_sources(value)
            if nested:
                return nested
    return [payload]


def normalize_sources(payload: Any) -> list[dict[str, Any]]:
    sources: list[dict[str, Any]] = []
    for fallback_index, item in enumerate(candidate_sources(payload)[:16]):
        mapping = item if isinstance(item, Mapping) else {}
        index = integer_or_none(first_value(mapping, "index", "id", "source"))
        if index is None:
            index = fallback_index
        resolution = normalize_resolution(
            first_value(
                mapping,
                "currentResolution",
                "current_resolution",
                "resolution",
            )
            or mapping
        )
        frame_rate = number_or_none(
            first_value(mapping, "currentFrameRate", "frame_rate", "fps")
        )
        image_format = integer_or_none(
            first_value(mapping, "currentImageFormat", "format", "pixel_format")
        )
        quality = number_or_none(
            first_value(mapping, "currentQuality", "quality")
        )
        sources.append(
            {
                "index": max(0, index),
                "name": str(first_value(mapping, "name", "description") or "")[:120]
                or None,
                "currentResolution": resolution,
                "currentFrameRate": float(frame_rate or 0),
                "currentImageFormat": max(0, image_format or 0),
                "currentQuality": quality,
                "imageFormats": normalize_image_formats(
                    first_value(mapping, "imageFormats", "formats")
                ),
                "previewUri": "/api/v1/stream",
            }
        )
    return sources


def public_error(error: BaseException) -> str:
    message = SAFE_HEADER.sub(" ", str(error)).strip()
    return message[:MAX_ERROR_CHARS] or error.__class__.__name__


class CameraState:
    def __init__(self, config: CameraConfig) -> None:
        self.config = config
        self.lock = threading.Lock()
        self.sources: list[dict[str, Any]] = []
        self.last_response_at: datetime | None = None
        self.last_probe_attempt_monotonic = 0.0
        self.last_error: str | None = None
        self.faulted = False
        self.active_streams = 0
        self.active_captures = 0

    def refresh(self, *, force: bool = False) -> None:
        if not self.config.enabled:
            return
        now = time.monotonic()
        with self.lock:
            cache_seconds = self.config.status_cache_ms / 1000
            if (
                not force
                and self.last_probe_attempt_monotonic
                and now - self.last_probe_attempt_monotonic < cache_seconds
            ):
                return
            self.last_probe_attempt_monotonic = now

        request = Request(
            self.config.status_url,
            headers={
                "Accept": "application/json",
                "Cache-Control": "no-cache",
            },
            method="GET",
        )
        try:
            with CAMERA_HTTP.open(
                request,
                timeout=self.config.timeout_seconds,
            ) as response:
                content = response.read(MAX_STATUS_BYTES + 1)
                if len(content) > MAX_STATUS_BYTES:
                    raise ValueError("Camera status exceeded its size limit.")
                payload = json.loads(content.decode("utf-8"))
            sources = normalize_sources(payload)
            with self.lock:
                self.sources = sources
                self.last_response_at = utc_now()
                self.last_error = None
                self.faulted = False
        except HTTPError as error:
            self._record_error(f"Camera returned HTTP {error.code}.", faulted=True)
        except (json.JSONDecodeError, UnicodeDecodeError, ValueError) as error:
            self._record_error(public_error(error), faulted=True)
        except (URLError, TimeoutError, OSError) as error:
            self._record_error(public_error(error), faulted=False)

    def _record_error(self, message: str, *, faulted: bool) -> None:
        with self.lock:
            self.last_error = message
            self.faulted = faulted

    def begin_stream(self) -> bool:
        with self.lock:
            if self.active_streams >= self.config.maximum_stream_clients:
                return False
            self.active_streams += 1
            return True

    def end_stream(self) -> None:
        with self.lock:
            self.active_streams = max(0, self.active_streams - 1)

    def begin_capture(self) -> bool:
        with self.lock:
            if self.active_captures:
                return False
            self.active_captures = 1
            return True

    def end_capture(self) -> None:
        with self.lock:
            self.active_captures = 0

    def snapshot(self) -> dict[str, Any]:
        now = utc_now()
        with self.lock:
            if not self.config.enabled:
                state = "Disabled"
                fresh = False
            elif self.active_streams:
                state = "Streaming"
                fresh = True
            elif self.active_captures:
                state = "Capturing"
                fresh = True
            elif self.last_error:
                state = "Fault" if self.faulted else "Unreachable"
                fresh = False
            elif self.last_response_at is None:
                state = "Unreachable"
                fresh = False
            else:
                age_ms = (now - self.last_response_at).total_seconds() * 1000
                fresh = age_ms <= self.config.stale_after_ms
                state = "Ready" if fresh else "Stale"

            return {
                "enabled": self.config.enabled,
                "connectionState": state,
                "endpoint": self.config.endpoint,
                "sources": self.sources if state not in {"Disabled", "Unreachable", "Fault"} else [],
                "updatedAt": isoformat(now),
                "lastResponseAt": isoformat(self.last_response_at),
                "isFresh": fresh,
                "lastError": self.last_error,
            }


class CameraHttpServer(ThreadingHTTPServer):
    daemon_threads = True
    poller: "CameraPoller | None" = None

    def server_close(self) -> None:
        if self.poller is not None:
            self.poller.stop()
        super().server_close()


class CameraPoller(threading.Thread):
    def __init__(self, state: CameraState) -> None:
        super().__init__(name="xytheta-camera-poller", daemon=True)
        self.state = state
        self.stop_event = threading.Event()
        self.interval_seconds = max(0.5, state.config.status_cache_ms / 1000)

    def run(self) -> None:
        while not self.stop_event.is_set():
            self.state.refresh(force=True)
            if self.stop_event.wait(self.interval_seconds):
                break

    def stop(self) -> None:
        self.stop_event.set()
        self.join(timeout=2)


class CameraRequestHandler(BaseHTTPRequestHandler):
    server_version = "XYThetaCamera/1.0"

    def __init__(
        self,
        *args,
        config: CameraConfig,
        state: CameraState,
        **kwargs,
    ) -> None:
        self.config = config
        self.state = state
        super().__init__(*args, **kwargs)

    def do_GET(self) -> None:
        path = urlsplit(self.path).path
        if path == "/healthz":
            self.send_json(
                200,
                {
                    "status": "ok",
                    "enabled": self.config.enabled,
                    "connectionState": self.state.snapshot()["connectionState"],
                },
            )
            return
        if path == "/api/v1/status":
            self.send_json(200, self.state.snapshot())
            return
        if path == "/api/v1/still":
            self.proxy_still()
            return
        if path == "/api/v1/stream":
            self.proxy_stream()
            return
        self.send_json(404, {"error": "not_found"})

    def do_POST(self) -> None:
        self.send_json(405, {"error": "method_not_allowed"})

    def proxy_still(self) -> None:
        if not self.config.enabled:
            self.send_json(
                503,
                {
                    "error": "camera_disabled",
                    "message": "The camera adapter is disabled.",
                },
            )
            return
        if not self.state.begin_capture():
            self.send_json(
                429,
                {
                    "error": "capture_busy",
                    "message": "A camera still is already being captured.",
                },
            )
            return
        try:
            request = Request(
                self.config.capture_url,
                headers={"Accept": "image/jpeg", "Cache-Control": "no-cache"},
                method="GET",
            )
            with CAMERA_HTTP.open(
                request,
                timeout=self.config.timeout_seconds,
            ) as response:
                content_type = response.headers.get("Content-Type", "").split(
                    ";",
                    1,
                )[0].strip().casefold()
                if content_type != "image/jpeg":
                    raise ValueError("Camera still was not JPEG.")
                content = response.read(self.config.maximum_still_bytes + 1)
                if len(content) > self.config.maximum_still_bytes:
                    raise ValueError("Camera still exceeded its size limit.")
                received_at = isoformat(utc_now())
                self.send_response(200)
                self.send_header("Content-Type", "image/jpeg")
                self.send_header("Cache-Control", "no-store")
                self.send_header("Content-Length", str(len(content)))
                self.send_header("X-Camera-Source-Index", str(self.config.source_index))
                self.send_header("X-Camera-Received-At", received_at or "")
                self.copy_safe_header(response, "X-Timestamp", "X-Camera-Device-Timestamp")
                self.copy_safe_header(response, "X-Capture-Id", "X-Camera-Capture-Id")
                self.copy_safe_header(response, "X-Uptime-Ms", "X-Camera-Device-Uptime-Ms")
                self.end_headers()
                self.wfile.write(content)
        except HTTPError as error:
            self.send_json(
                503,
                {
                    "error": "camera_unavailable",
                    "message": f"Camera returned HTTP {error.code}.",
                },
            )
        except (URLError, TimeoutError, OSError, ValueError) as error:
            self.send_json(
                503,
                {
                    "error": "camera_unavailable",
                    "message": public_error(error),
                },
            )
        finally:
            self.state.end_capture()

    def proxy_stream(self) -> None:
        if not self.config.enabled:
            self.send_json(
                503,
                {
                    "error": "camera_disabled",
                    "message": "The camera adapter is disabled.",
                },
            )
            return
        if not self.state.begin_stream():
            self.send_json(
                503,
                {
                    "error": "stream_capacity",
                    "message": "The camera stream client limit is reached.",
                },
            )
            return
        response_started = False
        try:
            request = Request(
                self.config.stream_url,
                headers={"Accept": "multipart/x-mixed-replace", "Cache-Control": "no-cache"},
                method="GET",
            )
            with CAMERA_HTTP.open(
                request,
                timeout=self.config.timeout_seconds,
            ) as upstream:
                content_type = upstream.headers.get(
                    "Content-Type",
                    "multipart/x-mixed-replace; boundary=frame",
                )
                normalized_type = content_type.split(";", 1)[0].strip().casefold()
                if normalized_type.startswith("multipart/x-mixed-replace"):
                    self.send_response(200)
                    self.send_header("Content-Type", content_type)
                    self.send_header("Cache-Control", "no-store, no-transform")
                    self.send_header("X-Accel-Buffering", "no")
                    self.send_header("X-Camera-Preview-Transcoded", "0")
                    self.send_header("Connection", "close")
                    self.end_headers()
                    response_started = True
                    self.close_connection = True
                    while True:
                        chunk = upstream.read1(16 * 1024)
                        if not chunk:
                            break
                        self.wfile.write(chunk)
                        self.wfile.flush()
                elif normalized_type == "image/jpeg":
                    first_payload = self._read_polled_jpeg(upstream)
                    first_payload, first_transcoded = self._prepare_preview_frame(
                        first_payload
                    )
                    boundary = "xytheta-frame"
                    self.send_response(200)
                    self.send_header(
                        "Content-Type",
                        f"multipart/x-mixed-replace; boundary={boundary}",
                    )
                    self.send_header("Cache-Control", "no-store, no-transform")
                    self.send_header("X-Accel-Buffering", "no")
                    self.send_header(
                        "X-Camera-Preview-Transcoded",
                        "1" if first_transcoded else "0",
                    )
                    if first_transcoded:
                        self.send_header(
                            "X-Camera-Preview-Max-Edge",
                            str(self.config.stream_preview_max_edge),
                        )
                        self.send_header(
                            "X-Camera-Preview-JPEG-Quality",
                            str(self.config.stream_preview_jpeg_quality),
                        )
                    self.send_header("Connection", "close")
                    self.end_headers()
                    response_started = True
                    self.close_connection = True
                    self._write_polled_frame(
                        boundary,
                        first_payload,
                        transcoded=first_transcoded,
                    )
                    while True:
                        interval_ms = (
                            self.config.stream_preview_interval_ms
                            if self.config.stream_preview_enabled
                            else self.config.stream_poll_interval_ms
                        )
                        time.sleep(interval_ms / 1000)
                        next_request = Request(
                            self.config.stream_url,
                            headers={
                                "Accept": "image/jpeg",
                                "Cache-Control": "no-cache",
                            },
                            method="GET",
                        )
                        with CAMERA_HTTP.open(
                            next_request,
                            timeout=self.config.timeout_seconds,
                        ) as next_upstream:
                            payload = self._read_polled_jpeg(next_upstream)
                        payload, transcoded = self._prepare_preview_frame(payload)
                        self._write_polled_frame(
                            boundary,
                            payload,
                            transcoded=transcoded,
                        )
                else:
                    raise ValueError("Camera stream did not return MJPEG or JPEG.")
        except (BrokenPipeError, ConnectionResetError):
            return
        except HTTPError as error:
            if not response_started:
                self.send_json(
                    503,
                    {
                        "error": "camera_unavailable",
                        "message": f"Camera returned HTTP {error.code}.",
                    },
                )
        except (URLError, TimeoutError, OSError, ValueError) as error:
            if not response_started:
                self.send_json(
                    503,
                    {
                        "error": "camera_unavailable",
                        "message": public_error(error),
                    },
                )
        finally:
            self.state.end_stream()

    def _read_polled_jpeg(self, upstream) -> bytes:
        content_type = upstream.headers.get("Content-Type", "").split(";", 1)[0]
        if content_type.strip().casefold() != "image/jpeg":
            raise ValueError("Polled camera frame was not image/jpeg.")
        length_header = upstream.headers.get("Content-Length")
        if length_header:
            try:
                if int(length_header) > self.config.maximum_still_bytes:
                    raise ValueError("Polled camera frame exceeded its size limit.")
            except ValueError as error:
                if "exceeded" in str(error):
                    raise
                raise ValueError("Polled camera frame had an invalid length.") from error
        payload = upstream.read(self.config.maximum_still_bytes + 1)
        if not payload:
            raise ValueError("Polled camera frame was empty.")
        if len(payload) > self.config.maximum_still_bytes:
            raise ValueError("Polled camera frame exceeded its size limit.")
        if not payload.startswith(b"\xff\xd8") or not payload.endswith(b"\xff\xd9"):
            raise ValueError("Polled camera frame was not a complete JPEG.")
        return payload

    def _prepare_preview_frame(self, payload: bytes) -> tuple[bytes, bool]:
        if not self.config.stream_preview_enabled:
            return payload, False
        try:
            from PIL import Image
        except ImportError as error:
            raise ValueError(
                "CAMERA_STREAM_PREVIEW_ENABLED requires python3-pil."
            ) from error
        try:
            with Image.open(io.BytesIO(payload)) as image:
                image.load()
                width, height = image.size
                scale = min(
                    1.0,
                    self.config.stream_preview_max_edge / max(width, height),
                )
                resized = image
                if scale < 1.0:
                    target = (
                        max(1, int(round(width * scale))),
                        max(1, int(round(height * scale))),
                    )
                    resampling = getattr(Image, "Resampling", Image)
                    resized = image.resize(target, resampling.LANCZOS)
                if resized.mode not in {"L", "RGB"}:
                    resized = resized.convert("RGB")
                output = io.BytesIO()
                resized.save(
                    output,
                    format="JPEG",
                    quality=self.config.stream_preview_jpeg_quality,
                    optimize=False,
                    progressive=False,
                )
                preview = output.getvalue()
        except (OSError, ValueError) as error:
            raise ValueError("Preview frame could not be transcoded.") from error
        if not preview.startswith(b"\xff\xd8") or not preview.endswith(b"\xff\xd9"):
            raise ValueError("Preview transcoder returned an incomplete JPEG.")
        return preview, True

    def _write_polled_frame(
        self,
        boundary: str,
        payload: bytes,
        *,
        transcoded: bool = False,
    ) -> None:
        header = (
            f"--{boundary}\r\n"
            "Content-Type: image/jpeg\r\n"
            f"Content-Length: {len(payload)}\r\n"
            f"X-Camera-Received-At: {isoformat(utc_now())}\r\n"
            f"X-Camera-Preview-Transcoded: {'1' if transcoded else '0'}\r\n"
            "\r\n"
        ).encode("ascii")
        self.wfile.write(header)
        self.wfile.write(payload)
        self.wfile.write(b"\r\n")
        self.wfile.flush()

    def copy_safe_header(
        self,
        response,
        upstream_name: str,
        local_name: str,
    ) -> None:
        value = SAFE_HEADER.sub("", response.headers.get(upstream_name, "")).strip()
        if value:
            self.send_header(local_name, value[:240])

    def send_json(self, status: int, payload: dict[str, Any]) -> None:
        content = json.dumps(
            payload,
            separators=(",", ":"),
            ensure_ascii=False,
        ).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(content)))
        self.end_headers()
        self.wfile.write(content)


def create_server(
    config: CameraConfig,
    *,
    bind: str = "127.0.0.1",
    port: int = 8768,
    background_polling: bool = True,
) -> CameraHttpServer:
    config.validate()
    if bind not in LOOPBACK_BINDS:
        raise ValueError("The camera service must bind to a loopback address.")
    state = CameraState(config)
    handler = lambda *args, **kwargs: CameraRequestHandler(
        *args,
        config=config,
        state=state,
        **kwargs,
    )
    server = CameraHttpServer((bind, port), handler)
    server.camera_state = state
    if config.enabled and background_polling:
        server.poller = CameraPoller(state)
        server.poller.start()
    return server


def parse_args(argv: list[str] | None = None) -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--bind", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8768)
    return parser.parse_args(argv)


def main(argv: list[str] | None = None) -> int:
    args = parse_args(argv)
    try:
        config = CameraConfig.from_environment()
        server = create_server(config, bind=args.bind, port=args.port)
    except (OSError, ValueError) as error:
        print(f"Camera adapter startup failed: {error}", file=sys.stderr)
        return 2

    print(
        f"XY-Theta camera adapter listening on "
        f"http://{args.bind}:{server.server_port}/; "
        f"enabled={str(config.enabled).lower()} endpoint={config.endpoint}",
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
