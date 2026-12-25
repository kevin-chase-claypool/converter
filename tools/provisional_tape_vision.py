"""Provisional tape-symbol recognition for camera/reconciliation experiments.

This module recognizes the operator's handwritten A/B/C/D tape labels from
temporally averaged camera frames.  It is deliberately a session-local
prototype: it does not establish a permanent angular datum, register paper,
activate a bed-compensation profile, or authorize mesh/G-code changes.

The pipeline is:

1. Segment blue painter's tape by BGR/HSV chroma dominance.
2. Separate square label candidates from long or frame-clipped blank strips
   using rectangle geometry and convex-hull fill.
3. Rectify the selected label to a canonical square.
4. Subtract smooth tape illumination to obtain a dark-ink signal.
5. Compare rotated/scaled signals against session-local exemplars.

The four known averaged reconnaissance frames can be used as exemplars::

    python tools/provisional_tape_vision.py \
        --image C:/Users/jacks/AppData/Local/Temp/xytheta-marker-recon/avg-300-enh.png

That is a closed-set sanity check, not a held-out accuracy claim.
"""

from __future__ import annotations

import argparse
from dataclasses import dataclass
import hashlib
import json
import os
from pathlib import Path
from typing import Iterable, Mapping, Sequence

import cv2
import numpy as np


SCHEMA = "xytheta-provisional-tape-symbol-v1"

# Reconnaissance burst filenames mapped to the labels visible after temporal
# averaging.  These names are intentionally session-local and easy to replace.
DEFAULT_SESSION_EXEMPLAR_FILES: dict[str, str] = {
    "A": "avg-300-enh.png",
    "B": "avg-210-enh.png",
    "C": "avg-120-enh.png",
    "D": "avg-030-enh.png",
}

DEFAULT_ROTATIONS_DEG = tuple(float(value) for value in range(-180, 180, 15))
DEFAULT_SCALES = (0.8, 0.9, 1.0, 1.1, 1.2)


@dataclass(frozen=True)
class TapeRegion:
    """One connected blue-tape region and its label-candidate geometry."""

    contour: np.ndarray
    area_px2: float
    bbox_xywh: tuple[int, int, int, int]
    center_px: tuple[float, float]
    width_px: float
    height_px: float
    orientation_deg: float
    aspect_ratio: float
    rectangularity: float
    hull_fill: float
    solidity: float
    border_contact_ratio: float
    label_score: float
    is_label_candidate: bool


@dataclass(frozen=True)
class RectifiedTape:
    """A tape crop warped to a canonical square plus its source geometry."""

    image_bgr: np.ndarray
    corners_px: np.ndarray
    center_px: tuple[float, float]
    orientation_deg: float
    width_px: float
    height_px: float


@dataclass(frozen=True)
class ClassificationResult:
    """Best handwritten-label match and its discrimination evidence."""

    label: str
    confidence: float
    margin: float
    runner_up: str | None
    scores: dict[str, float]
    best_rotation_deg: float
    best_scale: float
    accepted: bool


def _validate_bgr(image_bgr: np.ndarray, *, name: str = "image_bgr") -> np.ndarray:
    if not isinstance(image_bgr, np.ndarray):
        raise TypeError(f"{name} must be a numpy array")
    if image_bgr.ndim != 3 or image_bgr.shape[2] != 3:
        raise ValueError(f"{name} must have HxWx3 BGR shape")
    if image_bgr.dtype != np.uint8:
        raise ValueError(f"{name} must have uint8 dtype")
    if min(image_bgr.shape[:2]) < 16:
        raise ValueError(f"{name} is too small for tape recognition")
    return image_bgr


def _normalise_angle_deg(angle: float) -> float:
    """Return the long-edge orientation in [-90, 90)."""
    return float(((angle + 90.0) % 180.0) - 90.0)


def _canonical_rectangle(
    center: tuple[float, float],
    size: tuple[float, float],
    angle_deg: float,
) -> tuple[tuple[float, float], float, float, float]:
    """Put the long rectangle edge on ``width`` and normalize its angle."""
    width, height = (float(size[0]), float(size[1]))
    angle = float(angle_deg)
    if width < height:
        width, height = height, width
        angle += 90.0
    return (float(center[0]), float(center[1])), width, height, _normalise_angle_deg(angle)


def _ordered_box_corners(
    center: tuple[float, float],
    width: float,
    height: float,
    angle_deg: float,
) -> np.ndarray:
    """Return clockwise box corners beginning at the top-most/left-most one."""
    points = cv2.boxPoints(
        ((float(center[0]), float(center[1])), (float(width), float(height)), float(angle_deg))
    ).astype(np.float32)
    offsets_y = points[:, 1] - float(center[1])
    offsets_x = points[:, 0] - float(center[0])
    # Increasing atan2 in image coordinates (y down) traverses clockwise.
    points = points[np.argsort(np.arctan2(offsets_y, offsets_x))]
    start = min(range(4), key=lambda index: (float(points[index, 1]), float(points[index, 0])))
    return np.roll(points, -start, axis=0)


def _odd_kernel_size(size: int, minimum: int = 3) -> int:
    size = max(minimum, int(size))
    return size if size % 2 else size + 1


def detect_tape_regions(
    image_bgr: np.ndarray,
    *,
    min_area_ratio: float = 0.002,
    min_label_area_ratio: float = 0.01,
) -> list[TapeRegion]:
    """Find blue tape components and flag square handwritten-label candidates.

    Painters tape is strongly blue-dominant here: its blue channel exceeds red
    by roughly 80 levels and green by roughly 60 levels, while the bed is near
    neutral/green.  Morphological closing repairs noise and handwriting holes,
    and opening removes isolated chroma specks.
    """

    image = _validate_bgr(image_bgr)
    height, width = image.shape[:2]
    image_area = float(height * width)

    blue, green, red = cv2.split(image)
    hsv = cv2.cvtColor(image, cv2.COLOR_BGR2HSV)
    blue_i16 = blue.astype(np.int16)
    green_i16 = green.astype(np.int16)
    red_i16 = red.astype(np.int16)

    raw_mask = (
        (blue_i16 - red_i16 > 22)
        & (blue_i16 - green_i16 > 10)
        & (hsv[:, :, 1] > 65)
        & (hsv[:, :, 2] > 65)
    ).astype(np.uint8) * 255

    min_dimension = min(height, width)
    close_size = _odd_kernel_size(round(min_dimension / 73.0), minimum=3)
    open_size = _odd_kernel_size(round(min_dimension / 160.0), minimum=3)
    cleaned = cv2.morphologyEx(
        raw_mask,
        cv2.MORPH_CLOSE,
        np.ones((close_size, close_size), dtype=np.uint8),
    )
    cleaned = cv2.morphologyEx(
        cleaned,
        cv2.MORPH_OPEN,
        np.ones((open_size, open_size), dtype=np.uint8),
    )

    contours, _hierarchy = cv2.findContours(
        cleaned, cv2.RETR_EXTERNAL, cv2.CHAIN_APPROX_SIMPLE
    )
    minimum_area = max(64.0, image_area * float(min_area_ratio))
    minimum_label_area = max(minimum_area, image_area * float(min_label_area_ratio))

    regions: list[TapeRegion] = []
    for contour in contours:
        area = float(cv2.contourArea(contour))
        if area < minimum_area:
            continue

        raw_center, raw_size, raw_angle = cv2.minAreaRect(contour)
        center, rect_width, rect_height, orientation = _canonical_rectangle(
            raw_center, raw_size, raw_angle
        )
        rect_area = max(1.0, rect_width * rect_height)
        aspect_ratio = max(rect_width, rect_height) / max(1.0, min(rect_width, rect_height))
        rectangularity = area / rect_area

        convex_hull = cv2.convexHull(contour)
        hull_area = max(1.0, float(cv2.contourArea(convex_hull)))
        hull_fill = hull_area / rect_area
        solidity = area / hull_area

        points = contour.reshape(-1, 2)
        if points.size:
            near_border = (
                (points[:, 0] <= 1)
                | (points[:, 1] <= 1)
                | (points[:, 0] >= width - 2)
                | (points[:, 1] >= height - 2)
            )
            border_contact = float(np.mean(near_border))
        else:
            border_contact = 1.0

        # Long strips have a large aspect ratio or run out of frame.  A blank
        # strip that is clipped into a near-square crop has poor rectangle/hull
        # fill, so both shape and frame-contact evidence are required.
        label_score = (
            (rectangularity**2) * (hull_fill**2) / max(1.0, aspect_ratio)
        )
        is_candidate = bool(
            area >= minimum_label_area
            and aspect_ratio <= 1.70
            and rectangularity >= 0.69
            and hull_fill >= 0.72
            and border_contact < 0.02
        )

        regions.append(
            TapeRegion(
                contour=contour,
                area_px2=area,
                bbox_xywh=tuple(int(value) for value in cv2.boundingRect(contour)),
                center_px=center,
                width_px=rect_width,
                height_px=rect_height,
                orientation_deg=orientation,
                aspect_ratio=float(aspect_ratio),
                rectangularity=float(rectangularity),
                hull_fill=float(hull_fill),
                solidity=float(solidity),
                border_contact_ratio=border_contact,
                label_score=float(label_score),
                is_label_candidate=is_candidate,
            )
        )

    # Put label candidates first, then rank by square/fill evidence and size.
    regions.sort(
        key=lambda region: (
            region.is_label_candidate,
            region.label_score,
            region.area_px2,
        ),
        reverse=True,
    )
    return regions


def select_label_region(regions: Sequence[TapeRegion]) -> TapeRegion | None:
    """Select the strongest square label candidate, or ``None`` if absent."""
    candidates = [region for region in regions if region.is_label_candidate]
    if not candidates:
        return None
    return max(candidates, key=lambda region: (region.label_score, region.area_px2))


def _rectangle_from_input(
    contour_or_region: TapeRegion | np.ndarray | tuple,
) -> tuple[tuple[float, float], float, float, float]:
    if isinstance(contour_or_region, TapeRegion):
        raw_center, raw_size, raw_angle = cv2.minAreaRect(contour_or_region.contour)
        return _canonical_rectangle(raw_center, raw_size, raw_angle)

    if isinstance(contour_or_region, tuple) and len(contour_or_region) == 3:
        raw_center, raw_size, raw_angle = contour_or_region
        return _canonical_rectangle(raw_center, raw_size, raw_angle)

    points = np.asarray(contour_or_region, dtype=np.float32)
    if points.ndim < 2 or points.shape[-1] != 2 or points.size < 8:
        raise ValueError("contour_or_region must be a TapeRegion, OpenCV box, or XY contour")
    raw_center, raw_size, raw_angle = cv2.minAreaRect(points.reshape(-1, 1, 2))
    return _canonical_rectangle(raw_center, raw_size, raw_angle)


def rectify_tape(
    image_bgr: np.ndarray,
    contour_or_region: TapeRegion | np.ndarray | tuple,
    *,
    output_size: int = 192,
) -> RectifiedTape:
    """Perspective-warp a tape contour/box to a canonical square image."""

    image = _validate_bgr(image_bgr)
    if int(output_size) < 24:
        raise ValueError("output_size must be at least 24 pixels")
    output_size = int(output_size)
    center, width_px, height_px, orientation = _rectangle_from_input(contour_or_region)
    corners = _ordered_box_corners(center, width_px, height_px, orientation)
    destination = np.array(
        [
            [0.0, 0.0],
            [output_size - 1.0, 0.0],
            [output_size - 1.0, output_size - 1.0],
            [0.0, output_size - 1.0],
        ],
        dtype=np.float32,
    )
    transform = cv2.getPerspectiveTransform(corners, destination)
    rectified = cv2.warpPerspective(
        image,
        transform,
        (output_size, output_size),
        flags=cv2.INTER_CUBIC,
        borderMode=cv2.BORDER_REPLICATE,
    )
    return RectifiedTape(
        image_bgr=rectified,
        corners_px=corners,
        center_px=center,
        orientation_deg=orientation,
        width_px=width_px,
        height_px=height_px,
    )


def extract_ink_signal(
    rectified_bgr: np.ndarray,
    *,
    signal_size: int = 96,
    border_inset_fraction: float = 0.10,
    suppression_power: float = 2.0,
    blur_sigma: float = 1.2,
) -> np.ndarray:
    """Return a normalized dark-ink signal for a rectified tape image.

    Smooth-illumination subtraction removes the bright blue tape gradient.
    Robust percentile scaling makes the result insensitive to exposure and
    contrast changes; squaring suppresses residual tape texture.
    """

    rectified = _validate_bgr(rectified_bgr, name="rectified_bgr")
    height, width = rectified.shape[:2]
    if height != width:
        raise ValueError("rectified_bgr must be square")
    if signal_size < 16:
        raise ValueError("signal_size must be at least 16 pixels")
    if not 0.0 <= border_inset_fraction < 0.4:
        raise ValueError("border_inset_fraction must be in [0, 0.4)")

    gray = cv2.cvtColor(rectified, cv2.COLOR_BGR2GRAY).astype(np.float32)
    illumination = cv2.GaussianBlur(
        gray,
        (0, 0),
        sigmaX=max(1.0, height / 16.0),
        sigmaY=max(1.0, height / 16.0),
    )
    darkness = illumination - gray

    inset = int(round(width * float(border_inset_fraction)))
    if width - 2 * inset < 12:
        raise ValueError("border inset leaves too little tape interior")
    interior = darkness[inset : height - inset, inset : width - inset]
    resized = cv2.resize(
        interior.astype(np.float32),
        (int(signal_size), int(signal_size)),
        interpolation=cv2.INTER_AREA,
    )

    median = float(np.median(resized))
    upper = float(np.percentile(resized, 98.5))
    scale = max(upper - median, 1.0)
    normalized = np.clip((resized - median) / scale, 0.0, 1.0)
    normalized = np.power(normalized, float(suppression_power))
    if blur_sigma > 0:
        normalized = cv2.GaussianBlur(
            normalized.astype(np.float32),
            (0, 0),
            sigmaX=float(blur_sigma),
            sigmaY=float(blur_sigma),
        )
    return normalized.astype(np.float32)


def _load_bgr(source: str | os.PathLike[str] | np.ndarray, *, label: str) -> np.ndarray:
    if isinstance(source, np.ndarray):
        return _validate_bgr(source, name=f"{label} exemplar image")
    path = Path(source)
    image = cv2.imread(str(path), cv2.IMREAD_COLOR)
    if image is None:
        raise FileNotFoundError(f"could not read exemplar {label}: {path}")
    return image


def build_exemplars(
    sources: Mapping[str, str | os.PathLike[str] | np.ndarray],
    *,
    rectified_size: int = 192,
    signal_size: int = 96,
) -> dict[str, np.ndarray]:
    """Build session-local ink templates from labelled, averaged BGR frames."""

    if not sources:
        raise ValueError("at least one exemplar source is required")
    templates: dict[str, np.ndarray] = {}
    for raw_label, source in sources.items():
        label = str(raw_label).strip().upper()
        if len(label) != 1 or not label.isalpha():
            raise ValueError(f"invalid one-letter exemplar label: {raw_label!r}")
        image = _load_bgr(source, label=label)
        regions = detect_tape_regions(image)
        label_region = select_label_region(regions)
        if label_region is None:
            raise ValueError(f"no square tape label candidate found in exemplar {label}")
        rectified = rectify_tape(image, label_region, output_size=rectified_size)
        templates[label] = extract_ink_signal(
            rectified.image_bgr, signal_size=signal_size
        )
    return templates


def load_session_exemplars(
    directory: str | os.PathLike[str],
    *,
    rectified_size: int = 192,
    signal_size: int = 96,
) -> dict[str, np.ndarray]:
    """Load the four known averaged reconnaissance frames from ``directory``."""

    root = Path(directory)
    sources = {
        label: root / filename
        for label, filename in DEFAULT_SESSION_EXEMPLAR_FILES.items()
    }
    missing = [str(path) for path in sources.values() if not path.is_file()]
    if missing:
        raise FileNotFoundError(
            "session exemplar directory is missing: " + ", ".join(missing)
        )
    return build_exemplars(
        sources, rectified_size=rectified_size, signal_size=signal_size
    )


def _prepare_ink_input(value: np.ndarray, *, signal_size: int) -> np.ndarray:
    if not isinstance(value, np.ndarray):
        raise TypeError("classify_label expects a numpy array")
    if value.ndim == 3:
        signal = extract_ink_signal(value, signal_size=signal_size)
    elif value.ndim == 2:
        signal = value.astype(np.float32, copy=False)
        if signal.shape != (signal_size, signal_size):
            signal = cv2.resize(
                signal, (signal_size, signal_size), interpolation=cv2.INTER_AREA
            )
    else:
        raise ValueError("ink/template input must be 2-D signal or 3-D BGR rectified tape")
    if not np.all(np.isfinite(signal)):
        raise ValueError("ink/template input contains non-finite values")
    return signal.astype(np.float32, copy=False)


def _normalized_correlation(first: np.ndarray, second: np.ndarray) -> float:
    a = first.astype(np.float64, copy=False).reshape(-1)
    b = second.astype(np.float64, copy=False).reshape(-1)
    a = a - float(np.mean(a))
    b = b - float(np.mean(b))
    denominator = float(np.sqrt(np.sum(a * a) * np.sum(b * b)))
    if denominator <= 1e-12:
        return -1.0
    return float(np.dot(a, b) / denominator)


def classify_label(
    rectified_ink: np.ndarray,
    templates: Mapping[str, np.ndarray],
    *,
    rotations_deg: Iterable[float] = DEFAULT_ROTATIONS_DEG,
    scales: Iterable[float] = DEFAULT_SCALES,
    min_confidence: float = 0.45,
    min_margin: float = 0.12,
    signal_size: int = 96,
) -> ClassificationResult:
    """Classify a rectified tape signal with rotated/scaled correlation."""

    if not templates:
        raise ValueError("templates must not be empty")
    rotations = tuple(float(value) for value in rotations_deg)
    scale_values = tuple(float(value) for value in scales)
    if not rotations or not scale_values:
        raise ValueError("rotations_deg and scales must contain at least one value")
    if any(scale <= 0 for scale in scale_values):
        raise ValueError("scales must be positive")

    query = _prepare_ink_input(rectified_ink, signal_size=signal_size)
    prepared_templates: dict[str, np.ndarray] = {}
    for raw_label, template in templates.items():
        label = str(raw_label).strip().upper()
        if not label:
            raise ValueError("template labels must not be empty")
        prepared_templates[label] = _prepare_ink_input(
            template, signal_size=signal_size
        )

    best_scores = {label: float("-inf") for label in prepared_templates}
    best_transforms = {label: (0.0, 1.0) for label in prepared_templates}
    center = ((signal_size - 1) / 2.0, (signal_size - 1) / 2.0)

    # Transform the query once per candidate pose and compare it to every
    # template.  Rotation is clockwise-positive in OpenCV image coordinates.
    for angle in rotations:
        for scale in scale_values:
            matrix = cv2.getRotationMatrix2D(center, angle, scale)
            transformed = cv2.warpAffine(
                query,
                matrix,
                (signal_size, signal_size),
                flags=cv2.INTER_LINEAR,
                borderMode=cv2.BORDER_CONSTANT,
                borderValue=0,
            )
            for label, template in prepared_templates.items():
                score = _normalized_correlation(transformed, template)
                if score > best_scores[label]:
                    best_scores[label] = score
                    best_transforms[label] = (angle, scale)

    ranked = sorted(
        best_scores.items(), key=lambda item: (item[1], item[0]), reverse=True
    )
    best_label, best_score = ranked[0]
    if len(ranked) > 1:
        runner_up, second_score = ranked[1]
        margin = best_score - second_score
    else:
        runner_up = None
        margin = 0.0
    best_rotation, best_scale = best_transforms[best_label]
    accepted = bool(best_score >= min_confidence and margin >= min_margin)
    return ClassificationResult(
        label=best_label,
        confidence=float(best_score),
        margin=float(margin),
        runner_up=runner_up,
        scores={label: float(score) for label, score in ranked},
        best_rotation_deg=float(best_rotation),
        best_scale=float(best_scale),
        accepted=accepted,
    )


def _region_to_dict(region: TapeRegion) -> dict[str, object]:
    return {
        "center_px": [round(region.center_px[0], 3), round(region.center_px[1], 3)],
        "bbox_xywh_px": list(region.bbox_xywh),
        "area_px2": round(region.area_px2, 2),
        "width_px": round(region.width_px, 3),
        "height_px": round(region.height_px, 3),
        "orientation_deg": round(region.orientation_deg, 3),
        "aspect_ratio": round(region.aspect_ratio, 4),
        "rectangularity": round(region.rectangularity, 4),
        "hull_fill": round(region.hull_fill, 4),
        "solidity": round(region.solidity, 4),
        "border_contact_ratio": round(region.border_contact_ratio, 4),
        "label_score": round(region.label_score, 5),
        "is_label_candidate": region.is_label_candidate,
    }


def analyze_provisional_image(
    image_path: str | os.PathLike[str],
    *,
    exemplar_dir: str | os.PathLike[str] | None = None,
    exemplars: Mapping[str, np.ndarray] | None = None,
    rectified_size: int = 192,
    signal_size: int = 96,
    min_confidence: float = 0.45,
    min_margin: float = 0.12,
    rotations_deg: Iterable[float] = DEFAULT_ROTATIONS_DEG,
    scales: Iterable[float] = DEFAULT_SCALES,
) -> dict[str, object]:
    """Run the provisional recognizer and return a JSON-serializable record."""

    path = Path(image_path)
    payload = path.read_bytes()
    image = cv2.imread(str(path), cv2.IMREAD_COLOR)
    if image is None:
        raise ValueError(f"could not decode image: {path}")

    if exemplars is None:
        directory = Path(exemplar_dir) if exemplar_dir is not None else path.parent
        templates = load_session_exemplars(
            directory, rectified_size=rectified_size, signal_size=signal_size
        )
        exemplar_provenance: dict[str, object] = {
            "mode": "session-directory",
            "directory": str(directory.resolve()),
            "files": dict(DEFAULT_SESSION_EXEMPLAR_FILES),
        }
    else:
        templates = dict(exemplars)
        exemplar_provenance = {
            "mode": "caller-supplied",
            "labels": sorted(str(label).upper() for label in templates),
        }

    regions = detect_tape_regions(image)
    label_region = select_label_region(regions)
    if label_region is None:
        raise ValueError(
            "no square tape label candidate found; "
            f"detected {len(regions)} blue-tape region(s)"
        )

    rectified = rectify_tape(
        image, label_region, output_size=rectified_size
    )
    classification = classify_label(
        rectified.image_bgr,
        templates,
        rotations_deg=rotations_deg,
        scales=scales,
        min_confidence=min_confidence,
        min_margin=min_margin,
        signal_size=signal_size,
    )

    return {
        "schema": SCHEMA,
        "provisional": True,
        "fiducial_ring_installed": False,
        "angular_truth": False,
        "excluded_from_profile_activation": True,
        "cannot_update_mesh_or_gcode": True,
        "image": {
            "path": str(path.resolve()),
            "sha256": hashlib.sha256(payload).hexdigest(),
            "width_px": int(image.shape[1]),
            "height_px": int(image.shape[0]),
        },
        "exemplars": exemplar_provenance,
        "label": classification.label,
        "confidence": round(classification.confidence, 6),
        "confidence_margin": round(classification.margin, 6),
        "runner_up": classification.runner_up,
        "accepted": classification.accepted,
        "thresholds": {
            "min_confidence": float(min_confidence),
            "min_margin": float(min_margin),
        },
        "scores": {
            label: round(score, 6)
            for label, score in classification.scores.items()
        },
        "best_transform": {
            "query_rotation_deg": classification.best_rotation_deg,
            "query_scale": classification.best_scale,
        },
        "tape": {
            "center_px": [
                round(rectified.center_px[0], 3),
                round(rectified.center_px[1], 3),
            ],
            "corners_px": [
                [round(float(point[0]), 3), round(float(point[1]), 3)]
                for point in rectified.corners_px
            ],
            "orientation_deg": round(rectified.orientation_deg, 3),
            "width_px": round(rectified.width_px, 3),
            "height_px": round(rectified.height_px, 3),
            "rectified_size_px": int(rectified_size),
            **_region_to_dict(label_region),
        },
        "tape_regions": [_region_to_dict(region) for region in regions],
    }


def _parse_exemplar_arguments(values: Sequence[str]) -> dict[str, Path]:
    sources: dict[str, Path] = {}
    for value in values:
        if "=" not in value:
            raise ValueError(f"--exemplar must be LABEL=PATH, got {value!r}")
        raw_label, raw_path = value.split("=", 1)
        label = raw_label.strip().upper()
        if len(label) != 1 or not label.isalpha():
            raise ValueError(f"invalid exemplar label in {value!r}")
        sources[label] = Path(raw_path)
    return sources


def main(argv: Sequence[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Recognize a provisional handwritten tape label in an averaged frame."
    )
    parser.add_argument("--image", required=True, help="averaged BGR PNG/JPG frame")
    parser.add_argument(
        "--exemplar-dir",
        help="directory containing the four known avg-*-enh.png session exemplars",
    )
    parser.add_argument(
        "--exemplar",
        action="append",
        default=[],
        metavar="LABEL=PATH",
        help="explicit session exemplar (repeat for each label)",
    )
    parser.add_argument("--rectified-size", type=int, default=192)
    parser.add_argument("--signal-size", type=int, default=96)
    parser.add_argument("--min-confidence", type=float, default=0.45)
    parser.add_argument("--min-margin", type=float, default=0.12)
    parser.add_argument(
        "--compact", action="store_true", help="emit compact single-line JSON"
    )
    args = parser.parse_args(argv)

    try:
        exemplars = None
        if args.exemplar:
            sources = _parse_exemplar_arguments(args.exemplar)
            exemplars = build_exemplars(
                sources,
                rectified_size=args.rectified_size,
                signal_size=args.signal_size,
            )
        result = analyze_provisional_image(
            args.image,
            exemplar_dir=args.exemplar_dir,
            exemplars=exemplars,
            rectified_size=args.rectified_size,
            signal_size=args.signal_size,
            min_confidence=args.min_confidence,
            min_margin=args.min_margin,
        )
    except (FileNotFoundError, ValueError, TypeError) as error:
        parser.error(str(error))
    print(json.dumps(result, indent=None if args.compact else 2))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
