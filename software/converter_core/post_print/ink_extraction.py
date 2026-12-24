"""Deterministic dark-ink centerline extraction from synthetic or still images.

The module deliberately returns observed paper-frame strokes only. It does not
choose expected-stroke correspondence, fit compensation or touch a camera.
"""

from __future__ import annotations

from collections import deque
from dataclasses import dataclass
import math
from typing import Iterable

import numpy as np

from .models import ObservedStroke, finite, nonnegative


@dataclass(frozen=True)
class PixelToPaperTransform:
    """Axis-aligned image-to-paper scale/orientation with millimetre origin."""

    origin_x_mm: float
    origin_y_mm: float
    millimetres_per_pixel_x: float
    millimetres_per_pixel_y: float
    rotation_deg: float = 0.0

    def __post_init__(self):
        object.__setattr__(self, "origin_x_mm", finite(self.origin_x_mm, "origin X"))
        object.__setattr__(self, "origin_y_mm", finite(self.origin_y_mm, "origin Y"))
        for name in ("millimetres_per_pixel_x", "millimetres_per_pixel_y"):
            value = finite(getattr(self, name), name)
            if value <= 0.0:
                raise ValueError("%s must be positive" % name)
            object.__setattr__(self, name, value)
        object.__setattr__(self, "rotation_deg", finite(self.rotation_deg, "rotation"))

    def apply(self, pixel_x: float, pixel_y: float) -> tuple[float, float]:
        # Image Y increases downward; paper Y increases upward before rotation.
        local_x = float(pixel_x) * self.millimetres_per_pixel_x
        local_y = -float(pixel_y) * self.millimetres_per_pixel_y
        radians = math.radians(self.rotation_deg)
        cosine = math.cos(radians)
        sine = math.sin(radians)
        return (
            self.origin_x_mm + cosine * local_x - sine * local_y,
            self.origin_y_mm + sine * local_x + cosine * local_y,
        )


@dataclass(frozen=True)
class InkExtractionPolicy:
    dark_threshold: int = 128
    minimum_component_pixels: int = 12
    minimum_stroke_length_mm: float = 1.0
    simplify_tolerance_pixels: float = 1.25
    uncertainty_pixels: float = 0.5

    def __post_init__(self):
        if isinstance(self.dark_threshold, bool) or not 0 <= int(self.dark_threshold) <= 255:
            raise ValueError("dark threshold must be an integer from 0 through 255")
        object.__setattr__(self, "dark_threshold", int(self.dark_threshold))
        for name in ("minimum_component_pixels",):
            value = getattr(self, name)
            if isinstance(value, bool) or int(value) != value or int(value) < 1:
                raise ValueError("%s must be a positive integer" % name)
            object.__setattr__(self, name, int(value))
        for name in (
            "minimum_stroke_length_mm",
            "simplify_tolerance_pixels",
            "uncertainty_pixels",
        ):
            object.__setattr__(
                self, name, nonnegative(getattr(self, name), name)
            )


def extract_dark_stroke_centerlines(
    image,
    transform: PixelToPaperTransform,
    *,
    tile_id: str = "tile-0",
    policy: InkExtractionPolicy | None = None,
) -> tuple[ObservedStroke, ...]:
    """Threshold, thin and vectorize dark ink into paper-frame polylines.

    The function accepts a 2-D grayscale array or H x W x 3/4 RGB(A) array.
    Alpha, when present, is ignored; callers should pre-composite transparency.
    """
    if not isinstance(transform, PixelToPaperTransform):
        raise TypeError("transform must be PixelToPaperTransform")
    policy = policy or InkExtractionPolicy()
    gray = _grayscale_uint8(image)
    dark = gray <= policy.dark_threshold
    dark = _remove_small_components(dark, policy.minimum_component_pixels)
    skeleton = _zhang_suen_thin(dark)
    chains = _skeleton_chains(skeleton)
    observed = []
    for chain in chains:
        simplified = _simplify_polyline(chain, policy.simplify_tolerance_pixels)
        points = tuple(transform.apply(x, y) for x, y in simplified)
        length = sum(
            math.hypot(points[index + 1][0] - points[index][0], points[index + 1][1] - points[index][1])
            for index in range(len(points) - 1)
        )
        if length < policy.minimum_stroke_length_mm:
            continue
        observed.append(
            ((points[0][1], points[0][0], points[-1][1], points[-1][0]), points)
        )
    observed.sort(key=lambda item: item[0])
    uncertainty = policy.uncertainty_pixels * max(
        transform.millimetres_per_pixel_x,
        transform.millimetres_per_pixel_y,
    )
    return tuple(
        ObservedStroke(
            observation_id="%s-ink-%03d" % (tile_id, index),
            points_mm=item[1],
            uncertainty_mm=uncertainty,
            tile_ids=(tile_id,),
        )
        for index, item in enumerate(observed)
    )
def _grayscale_uint8(image) -> np.ndarray:
    array = np.asarray(image)
    if array.ndim == 3:
        if array.shape[2] not in (3, 4):
            raise ValueError("colour image must have 3 or 4 channels")
        channels = array[..., :3].astype(np.float64)
        array = 0.2126 * channels[..., 0] + 0.7152 * channels[..., 1] + 0.0722 * channels[..., 2]
    if array.ndim != 2 or array.size == 0:
        raise ValueError("image must be a non-empty 2-D grayscale or RGB(A) array")
    array = np.asarray(array, dtype=np.float64)
    if not np.all(np.isfinite(array)):
        raise ValueError("image values must be finite")
    if array.min() < 0.0 or array.max() > 255.0:
        raise ValueError("image values must lie in the 0-255 range")
    return np.rint(array).astype(np.uint8)


def _remove_small_components(mask: np.ndarray, minimum_pixels: int) -> np.ndarray:
    rows, columns = mask.shape
    remaining = mask.copy()
    result = np.zeros_like(mask, dtype=bool)
    for row in range(rows):
        for column in range(columns):
            if not remaining[row, column]:
                continue
            component = []
            queue = deque(((row, column),))
            remaining[row, column] = False
            while queue:
                current_row, current_column = queue.popleft()
                component.append((current_row, current_column))
                for row_delta in (-1, 0, 1):
                    for column_delta in (-1, 0, 1):
                        if row_delta == 0 and column_delta == 0:
                            continue
                        next_row = current_row + row_delta
                        next_column = current_column + column_delta
                        if (
                            0 <= next_row < rows
                            and 0 <= next_column < columns
                            and remaining[next_row, next_column]
                        ):
                            remaining[next_row, next_column] = False
                            queue.append((next_row, next_column))
            if len(component) >= minimum_pixels:
                for component_row, component_column in component:
                    result[component_row, component_column] = True
    return result


def _zhang_suen_thin(mask: np.ndarray) -> np.ndarray:
    image = mask.astype(np.uint8).copy()
    if image.shape[0] < 3 or image.shape[1] < 3:
        return image.astype(bool)
    while True:
        changed = False
        for phase in (0, 1):
            center = image[1:-1, 1:-1]
            p2 = image[:-2, 1:-1]
            p3 = image[:-2, 2:]
            p4 = image[1:-1, 2:]
            p5 = image[2:, 2:]
            p6 = image[2:, 1:-1]
            p7 = image[2:, :-2]
            p8 = image[1:-1, :-2]
            p9 = image[:-2, :-2]
            neighbours = p2 + p3 + p4 + p5 + p6 + p7 + p8 + p9
            transitions = (
                ((p2 == 0) & (p3 == 1)).astype(np.uint8)
                + ((p3 == 0) & (p4 == 1))
                + ((p4 == 0) & (p5 == 1))
                + ((p5 == 0) & (p6 == 1))
                + ((p6 == 0) & (p7 == 1))
                + ((p7 == 0) & (p8 == 1))
                + ((p8 == 0) & (p9 == 1))
                + ((p9 == 0) & (p2 == 1))
            )
            if phase == 0:
                side_a = p2 * p4 * p6
                side_b = p4 * p6 * p8
            else:
                side_a = p4 * p6 * p8
                side_b = p2 * p4 * p8
            remove = (
                (center == 1)
                & (neighbours >= 2)
                & (neighbours <= 6)
                & (transitions == 1)
                & (side_a == 0)
                & (side_b == 0)
            )
            if np.any(remove):
                image[1:-1, 1:-1][remove] = 0
                changed = True
        if not changed:
            break
    return image.astype(bool)


def _skeleton_chains(skeleton: np.ndarray) -> list[list[tuple[int, int]]]:
    pixels = set(tuple(int(value) for value in point) for point in np.argwhere(skeleton))
    adjacency = {pixel: set() for pixel in pixels}
    for row, column in pixels:
        for row_delta in (-1, 0, 1):
            for column_delta in (-1, 0, 1):
                if row_delta == 0 and column_delta == 0:
                    continue
                neighbour = (row + row_delta, column + column_delta)
                if neighbour not in pixels:
                    continue
                # Avoid a diagonal shortcut when an orthogonal pixel already
                # joins the same two cells; this reduces false degree-3 nodes.
                if row_delta and column_delta:
                    if (
                        (row + row_delta, column) in pixels
                        or (row, column + column_delta) in pixels
                    ):
                        continue
                adjacency[(row, column)].add(neighbour)
    visited_edges = set()
    chains = []

    def edge(first, second):
        return (first, second) if first < second else (second, first)

    def walk(start, neighbour):
        chain = [start, neighbour]
        visited_edges.add(edge(start, neighbour))
        previous, current = start, neighbour
        while len(adjacency[current]) == 2:
            candidates = [item for item in adjacency[current] if item != previous]
            if not candidates:
                break
            following = candidates[0]
            key = edge(current, following)
            if key in visited_edges:
                break
            visited_edges.add(key)
            chain.append(following)
            previous, current = current, following
        return chain

    nodes = sorted(
        (pixel for pixel, neighbours in adjacency.items() if len(neighbours) != 2),
        key=lambda point: (len(adjacency[point]), point),
    )
    for node in nodes:
        for neighbour in sorted(adjacency[node]):
            if edge(node, neighbour) not in visited_edges:
                chain = walk(node, neighbour)
                if len(chain) >= 2:
                    chains.append(chain)
    for start in sorted(pixels):
        for neighbour in sorted(adjacency[start]):
            if edge(start, neighbour) not in visited_edges:
                chains.append(walk(start, neighbour))
    return chains


def _simplify_polyline(points, tolerance: float):
    if len(points) <= 2 or tolerance <= 0.0:
        return list(points)
    simplified = [points[0]]
    keep = _rdp_indices(points, tolerance)
    simplified = [points[index] for index in keep]
    return simplified


def _rdp_indices(points, tolerance):
    keep = {0, len(points) - 1}
    stack = [(0, len(points) - 1)]
    while stack:
        start, end = stack.pop()
        if end <= start + 1:
            continue
        ax, ay = points[start]
        bx, by = points[end]
        dx = bx - ax
        dy = by - ay
        denominator = dx * dx + dy * dy
        best_index = None
        best_distance = -1.0
        for index in range(start + 1, end):
            px, py = points[index]
            if denominator == 0.0:
                distance = math.hypot(px - ax, py - ay)
            else:
                t = max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / denominator))
                qx = ax + t * dx
                qy = ay + t * dy
                distance = math.hypot(px - qx, py - qy)
            if distance > best_distance:
                best_distance = distance
                best_index = index
        if best_distance > tolerance and best_index is not None:
            keep.add(best_index)
            stack.append((start, best_index))
            stack.append((best_index, end))
    return sorted(keep)
