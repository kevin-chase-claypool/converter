#!/usr/bin/env python3
"""Serve the local-only HMI mockup on loopback."""

from __future__ import annotations

import argparse
import functools
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--port", type=int, default=8877)
    args = parser.parse_args()

    root = Path(__file__).resolve().parent
    handler = functools.partial(
        SimpleHTTPRequestHandler,
        directory=str(root),
    )
    server = ThreadingHTTPServer(("127.0.0.1", args.port), handler)
    print(
        f"HMI mockup: http://127.0.0.1:{args.port}/index.html?variant=A",
        flush=True,
    )
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
