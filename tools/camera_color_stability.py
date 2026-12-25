"""Live regression check for temporal camera brightness/color stability.

This tool samples a still endpoint and measures low-saturation (neutral)
scene pixels, avoiding the saturated blue tape.  It is intended to catch
auto-exposure/auto-gain hunting in the ESP32-P4 OV5647 camera path.
"""

from __future__ import annotations

import argparse
import io
import json
from pathlib import Path
import sys
import time
from typing import Any, Sequence
from urllib.parse import parse_qsl, urlencode, urlsplit, urlunsplit
from urllib.request import Request, urlopen

import numpy as np
from PIL import Image


SCHEMA = "xytheta-camera-color-stability-v1"


def _frame_url(base_url: str, capture_id: str) -> str:
    parts = urlsplit(base_url)
    query = dict(parse_qsl(parts.query, keep_blank_values=True))
    query["capture"] = capture_id
    return urlunsplit(
        (parts.scheme, parts.netloc, parts.path, urlencode(query), parts.fragment)
    )


def measure_rgb_frame(image_rgb: np.ndarray) -> dict[str, Any]:
    """Measure neutral-scene luminance and channel ratios for one RGB frame."""

    if not isinstance(image_rgb, np.ndarray) or image_rgb.ndim != 3:
        raise ValueError("image_rgb must be an HxWx3 array")
    if image_rgb.shape[2] < 3:
        raise ValueError("image_rgb must contain at least three channels")
    pixels = image_rgb[:, :, :3].astype(np.float32, copy=False)
    red, green, blue = (
        pixels[:, :, 0],
        pixels[:, :, 1],
        pixels[:, :, 2],
    )
    maximum = np.maximum.reduce((red, green, blue))
    minimum = np.minimum.reduce((red, green, blue))
    saturation = maximum - minimum
    luma = (red + green + blue) / 3.0
    neutral = (saturation < 35.0) & (luma > 20.0) & (luma < 220.0)
    count = int(np.count_nonzero(neutral))
    if count < 1000:
        raise ValueError("image has too few neutral scene pixels to measure")
    red_mean = float(np.mean(red[neutral]))
    green_mean = float(np.mean(green[neutral]))
    blue_mean = float(np.mean(blue[neutral]))
    return {
        "neutral_pixel_count": count,
        "neutral_mean_rgb": [
            round(red_mean, 4),
            round(green_mean, 4),
            round(blue_mean, 4),
        ],
        "neutral_luma": round(float(np.mean(luma[neutral])), 4),
        "red_green_ratio": round(red_mean / green_mean, 6),
        "blue_green_ratio": round(blue_mean / green_mean, 6),
        "overall_luma": round(float(np.mean(luma)), 4),
    }


def decode_frame(payload: bytes) -> np.ndarray:
    if not payload.startswith(b"\xff\xd8") or not payload.endswith(b"\xff\xd9"):
        raise ValueError("response was not a complete JPEG")
    with Image.open(io.BytesIO(payload)) as image:
        return np.asarray(image.convert("RGB"))


def sample_url(
    still_url: str,
    *,
    samples: int,
    interval_seconds: float,
    timeout_seconds: float,
) -> list[dict[str, Any]]:
    rows: list[dict[str, Any]] = []
    origin = time.monotonic()
    run_id = f"{time.time_ns()}"
    for index in range(samples):
        started = time.monotonic()
        url = _frame_url(still_url, f"color-stability-{run_id}-{index}")
        request = Request(
            url,
            headers={"Accept": "image/jpeg", "Cache-Control": "no-cache"},
        )
        with urlopen(request, timeout=timeout_seconds) as response:
            payload = response.read()
        metrics = measure_rgb_frame(decode_frame(payload))
        rows.append(
            {
                "index": index,
                "elapsed_seconds": round(time.monotonic() - origin, 3),
                "request_seconds": round(time.monotonic() - started, 3),
                "jpeg_bytes": len(payload),
                **metrics,
            }
        )
        if index + 1 < samples and interval_seconds > 0:
            time.sleep(interval_seconds)
    return rows


def summarize_samples(rows: Sequence[dict[str, Any]]) -> dict[str, Any]:
    if not rows:
        raise ValueError("at least one sample is required")

    def _range(key: str) -> float:
        values = [float(row[key]) for row in rows]
        return max(values) - min(values)

    luma_values = [float(row["neutral_luma"]) for row in rows]
    return {
        "sample_count": len(rows),
        "neutral_luma_min": round(min(luma_values), 4),
        "neutral_luma_max": round(max(luma_values), 4),
        "neutral_luma_range": round(_range("neutral_luma"), 4),
        "red_green_ratio_range": round(_range("red_green_ratio"), 6),
        "blue_green_ratio_range": round(_range("blue_green_ratio"), 6),
        "jpeg_bytes_min": min(int(row["jpeg_bytes"]) for row in rows),
        "jpeg_bytes_max": max(int(row["jpeg_bytes"]) for row in rows),
    }


def evaluate_stability(
    summary: dict[str, Any],
    *,
    minimum_neutral_luma: float = 72.0,
    maximum_luma_range: float,
    maximum_red_green_range: float,
    maximum_blue_green_range: float,
) -> dict[str, Any]:
    checks = {
        "minimum_neutral_luma": (
            summary["neutral_luma_min"] >= minimum_neutral_luma
        ),
        "neutral_luma_range": (
            summary["neutral_luma_range"] <= maximum_luma_range
        ),
        "red_green_ratio_range": (
            summary["red_green_ratio_range"] <= maximum_red_green_range
        ),
        "blue_green_ratio_range": (
            summary["blue_green_ratio_range"] <= maximum_blue_green_range
        ),
    }
    return {
        "passed": all(checks.values()),
        "checks": checks,
        "thresholds": {
            "minimum_neutral_luma": minimum_neutral_luma,
            "neutral_luma_range": maximum_luma_range,
            "red_green_ratio_range": maximum_red_green_range,
            "blue_green_ratio_range": maximum_blue_green_range,
        },
    }


def main(argv: Sequence[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Measure temporal brightness/color stability of a still endpoint."
    )
    parser.add_argument("--still-url", required=True)
    parser.add_argument("--samples", type=int, default=30)
    parser.add_argument("--interval-seconds", type=float, default=0.08)
    parser.add_argument("--timeout-seconds", type=float, default=10.0)
    parser.add_argument("--minimum-neutral-luma", type=float, default=72.0)
    parser.add_argument("--maximum-luma-range", type=float, default=8.0)
    parser.add_argument("--maximum-red-green-range", type=float, default=0.02)
    parser.add_argument("--maximum-blue-green-range", type=float, default=0.025)
    parser.add_argument("--verbose", action="store_true")
    parser.add_argument("--json-output", type=Path)
    args = parser.parse_args(argv)
    if args.samples < 2:
        parser.error("--samples must be at least 2")
    if args.interval_seconds < 0:
        parser.error("--interval-seconds must not be negative")

    try:
        rows = sample_url(
            args.still_url,
            samples=args.samples,
            interval_seconds=args.interval_seconds,
            timeout_seconds=args.timeout_seconds,
        )
    except Exception as error:  # acquisition failure is a failed stability run
        print(f"camera stability acquisition error: {error}", file=sys.stderr)
        return 2
    summary = summarize_samples(rows)
    verdict = evaluate_stability(
        summary,
        minimum_neutral_luma=args.minimum_neutral_luma,
        maximum_luma_range=args.maximum_luma_range,
        maximum_red_green_range=args.maximum_red_green_range,
        maximum_blue_green_range=args.maximum_blue_green_range,
    )
    report = {
        "schema": SCHEMA,
        "endpoint": args.still_url,
        "summary": summary,
        "verdict": verdict,
        "samples": rows,
    }
    if args.verbose:
        for row in rows:
            print(
                f"{row['index']:02d} t={row['elapsed_seconds']:6.2f}s "
                f"bytes={row['jpeg_bytes']:6d} "
                f"neutralY={row['neutral_luma']:6.2f} "
                f"R/G={row['red_green_ratio']:.4f} "
                f"B/G={row['blue_green_ratio']:.4f}"
            )
    print(
        json.dumps(
            {
                "schema": SCHEMA,
                "summary": summary,
                "verdict": verdict,
            },
            indent=2,
            sort_keys=True,
        )
    )
    if args.json_output:
        args.json_output.parent.mkdir(parents=True, exist_ok=True)
        args.json_output.write_text(
            json.dumps(report, indent=2, sort_keys=True) + "\n",
            encoding="utf-8",
        )
    return 0 if verdict["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
