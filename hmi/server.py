#!/usr/bin/env python3
"""Static HMI server plus a token-isolated, read-only sender monitor proxy."""

from __future__ import annotations

import argparse
import functools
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
PREVIEW_PATH = re.compile(
    r"^/api/sender/jobs/([A-Za-z0-9._-]{1,128})/preview\.svg$"
)
STATIC_FILES = {"", "/", "/index.html", "/app.js", "/sender-client.js", "/styles.css"}
STATIC_ASSET = re.compile(
    r"^/assets/[A-Za-z0-9._-]+\.(?:png|jpe?g|webp|svg)$",
    re.IGNORECASE,
)
MAX_PREVIEW_BYTES = 5 * 1024 * 1024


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


def require_loopback_sender_url(value: str) -> str:
    parsed = urlsplit(value)
    if (
        parsed.scheme != "http"
        or parsed.hostname not in {"127.0.0.1", "localhost", "::1"}
        or parsed.query
        or parsed.fragment
    ):
        raise ValueError("The sender URL must be an unadorned loopback HTTP URL.")
    return value.rstrip("/")


class HmiHttpServer(ThreadingHTTPServer):
    daemon_threads = True


class HmiRequestHandler(SimpleHTTPRequestHandler):
    server_version = "XYThetaHMI/1.0"

    def __init__(
        self,
        *args,
        directory: str,
        sender_url: str,
        sender_token: str,
        **kwargs,
    ) -> None:
        self.sender_url = sender_url
        self.sender_token = sender_token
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

        match = PREVIEW_PATH.fullmatch(path)
        if match:
            self.proxy_preview(match.group(1))
            return

        if not self.is_static_path(path):
            self.send_error(404)
            return
        super().do_GET()

    def end_headers(self) -> None:
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("X-Frame-Options", "DENY")
        self.send_header(
            "Content-Security-Policy",
            "default-src 'self'; "
            "script-src 'self'; "
            "style-src 'self' 'unsafe-inline'; "
            "img-src 'self' data:; "
            "connect-src 'self' http://127.0.0.1:8765; "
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
) -> HmiHttpServer:
    if not root.is_dir():
        raise ValueError(f"HMI root does not exist: {root}")
    normalized_sender_url = require_loopback_sender_url(sender_url)
    handler = functools.partial(
        HmiRequestHandler,
        directory=str(root),
        sender_url=normalized_sender_url,
        sender_token=require_valid_token(sender_token),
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
    parser.add_argument("--token-file")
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
        )
    except (RuntimeError, ValueError, OSError) as error:
        print(f"HMI monitor proxy startup failed: {error}", file=sys.stderr)
        return 2

    print(
        f"XY-Theta HMI listening on http://{args.bind}:{server.server_port}/ "
        f"with read-only sender proxy {args.sender_url}",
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
