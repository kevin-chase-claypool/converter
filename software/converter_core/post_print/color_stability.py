"""Pure temporal brightness/color gate shared by capture and commissioning.

The live sampler in ``tools/camera_color_stability.py`` owns image decoding
and HTTP acquisition.  This module owns only the deterministic summary and
threshold evaluation so the operator bring-up bundle uses the exact same
gate as the standalone regression command.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Any, Sequence


STABILITY_SCHEMA = "xytheta-camera-color-stability-v1"


@dataclass(frozen=True)
class StabilityThresholds:
    """Reference temporal gates used during camera bring-up.

    These values came from the OV5647 dark-frame investigation.  They remain
    configurable because the IMX477 response has not yet been measured.
    """

    minimum_neutral_luma: float = 72.0
    maximum_luma_range: float = 8.0
    maximum_red_green_range: float = 0.02
    maximum_blue_green_range: float = 0.025

    def as_dict(self) -> dict[str, float]:
        return {
            "minimum_neutral_luma": self.minimum_neutral_luma,
            "neutral_luma_range": self.maximum_luma_range,
            "red_green_ratio_range": self.maximum_red_green_range,
            "blue_green_ratio_range": self.maximum_blue_green_range,
        }


def summarize_samples(rows: Sequence[dict[str, Any]]) -> dict[str, Any]:
    """Summarize measured frame rows without trusting their acquisition path."""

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
    maximum_luma_range: float = 8.0,
    maximum_red_green_range: float = 0.02,
    maximum_blue_green_range: float = 0.025,
) -> dict[str, Any]:
    """Evaluate the four temporal camera-stability gates."""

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


__all__ = [
    "STABILITY_SCHEMA",
    "StabilityThresholds",
    "evaluate_stability",
    "summarize_samples",
]
