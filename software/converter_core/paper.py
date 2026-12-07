"""Physical paper templates and pen-down keep-out clipping.

Paper is a layout frame inside the existing machine envelope. Selecting a
template never changes bed diameter, gantry reach, homing, or registration; it
only centers a known page on the bed and removes pen-down geometry that would
fall outside the page or inside a punched-hole keep-out.
"""

from dataclasses import dataclass
import math

from .cancellation import check_cancelled
from .geometry import artwork_span, distance, retag_contour
from .settings import THREE_HOLE_PAPER_PRESETS


INCH_MM = 25.4
LETTER_SHORT_MM = 8.5 * INCH_MM
LETTER_LONG_MM = 11.0 * INCH_MM

# Widely used U.S. Letter filing geometry: 1/4 in punch, 4-1/4 in centre
# spacing, and hole centres 1/2 in from the long edge.
THREE_HOLE_DIAMETER_MM = 0.25 * INCH_MM
THREE_HOLE_SPACING_MM = 4.25 * INCH_MM
THREE_HOLE_EDGE_CENTER_MM = 0.5 * INCH_MM

_EPSILON = 1e-9


@dataclass(frozen=True)
class PaperFrame:
    """Known physical page in the converter's on-paper millimetres."""

    preset: str
    width_mm: float
    height_mm: float

    @property
    def center_mm(self):
        return (self.width_mm / 2.0, self.height_mm / 2.0)

    @property
    def bounds_mm(self):
        return (0.0, 0.0, self.width_mm, self.height_mm)

    @property
    def label(self):
        if self.preset == "letter_landscape":
            return "U.S. Letter landscape"
        return "U.S. Letter portrait"

    def nominal_hole_centers_mm(self):
        """Return the standard three-hole centres, before keep-out expansion."""
        long_center = self.height_mm / 2.0
        if self.preset == "letter_landscape":
            long_center = self.width_mm / 2.0
            return tuple(
                (
                    long_center + offset,
                    self.height_mm - THREE_HOLE_EDGE_CENTER_MM,
                )
                for offset in (
                    -THREE_HOLE_SPACING_MM,
                    0.0,
                    THREE_HOLE_SPACING_MM,
                )
            )
        return tuple(
            (
                THREE_HOLE_EDGE_CENTER_MM,
                long_center + offset,
            )
            for offset in (
                -THREE_HOLE_SPACING_MM,
                0.0,
                THREE_HOLE_SPACING_MM,
            )
        )

    def hole_keepouts_mm(self, clearance_mm=0.0, pen_diameter_mm=0.0):
        radius = (
            THREE_HOLE_DIAMETER_MM / 2.0
            + max(float(clearance_mm), 0.0)
            + max(float(pen_diameter_mm), 0.0) / 2.0
        )
        return tuple(
            (center_x, center_y, radius)
            for center_x, center_y in self.nominal_hole_centers_mm()
        )

    def content_bounds_mm(self, pen_diameter_mm=0.0):
        """Bounds available to the pen centreline after edge clearance."""
        radius = max(float(pen_diameter_mm), 0.0) / 2.0
        if radius * 2.0 >= min(self.width_mm, self.height_mm):
            return self.bounds_mm
        return (
            radius,
            radius,
            self.width_mm - radius,
            self.height_mm - radius,
        )


def paper_frame_for_preset(preset):
    """Return the known physical frame, or ``None`` for the source page."""
    key = str(preset or "source").strip().lower()
    if key == "letter_portrait":
        return PaperFrame(
            key,
            LETTER_SHORT_MM,
            LETTER_LONG_MM,
        )
    if key == "letter_landscape":
        return PaperFrame(
            key,
            LETTER_LONG_MM,
            LETTER_SHORT_MM,
        )
    return None


def paper_frame_for_settings(settings):
    return paper_frame_for_preset(
        getattr(settings, "paper_preset", "source")
    )


def paper_hole_keepouts(settings, frame=None):
    """Expanded hole circles that pen-down geometry must avoid."""
    preset = str(
        getattr(settings, "paper_preset", "source")
    ).strip().lower()
    if (
        not bool(getattr(settings, "three_hole_punch_keepout", False))
        or preset not in THREE_HOLE_PAPER_PRESETS
    ):
        return ()
    frame = frame or paper_frame_for_settings(settings)
    if frame is None:
        return ()
    return frame.hole_keepouts_mm(
        float(getattr(settings, "three_hole_clearance_mm", 0.0)),
        float(getattr(settings, "pen_diameter_mm", 0.0)),
    )


def fit_scale_to_paper(
    contours,
    width_mm,
    height_mm,
    margin=0.98,
):
    """Scale already-scaled artwork to fit fully inside a rectangular page."""
    width_mm = float(width_mm)
    height_mm = float(height_mm)
    margin = float(margin)
    if (
        not math.isfinite(width_mm)
        or not math.isfinite(height_mm)
        or not math.isfinite(margin)
        or width_mm <= 0.0
        or height_mm <= 0.0
        or margin <= 0.0
    ):
        return 1.0
    artwork_width, artwork_height = artwork_span(contours)
    if artwork_width <= 0.0 or artwork_height <= 0.0:
        return 1.0
    return min(
        width_mm * margin / artwork_width,
        height_mm * margin / artwork_height,
    )


def clip_segment_to_rect(a, b, bounds):
    """Return the part of segment ``a-b`` inside an axis-aligned rectangle."""
    x0, y0, x1, y1 = (float(value) for value in bounds)
    if x1 <= x0 or y1 <= y0:
        return None
    ax, ay = float(a[0]), float(a[1])
    bx, by = float(b[0]), float(b[1])
    dx = bx - ax
    dy = by - ay
    t0 = 0.0
    t1 = 1.0
    for p, q in (
        (-dx, ax - x0),
        (dx, x1 - ax),
        (-dy, ay - y0),
        (dy, y1 - ay),
    ):
        if abs(p) <= _EPSILON:
            if q < -_EPSILON:
                return None
            continue
        ratio = q / p
        if p < 0.0:
            t0 = max(t0, ratio)
        else:
            t1 = min(t1, ratio)
        if t0 > t1 + _EPSILON:
            return None
    return (
        (ax + t0 * dx, ay + t0 * dy),
        (ax + t1 * dx, ay + t1 * dy),
    )


def _circle_interval(a, b, hole):
    """Closed segment interval hidden by a circular keep-out."""
    cx, cy, radius = (float(value) for value in hole)
    ax, ay = float(a[0]) - cx, float(a[1]) - cy
    bx, by = float(b[0]) - cx, float(b[1]) - cy
    dx = bx - ax
    dy = by - ay
    radius_sq = radius * radius
    a_sq = ax * ax + ay * ay
    b_sq = bx * bx + by * by
    if a_sq <= radius_sq and b_sq <= radius_sq:
        return (0.0, 1.0)
    quadratic_a = dx * dx + dy * dy
    if quadratic_a <= _EPSILON:
        return None
    quadratic_b = 2.0 * (ax * dx + ay * dy)
    quadratic_c = a_sq - radius_sq
    discriminant = (
        quadratic_b * quadratic_b
        - 4.0 * quadratic_a * quadratic_c
    )
    if discriminant <= _EPSILON:
        return None
    root = math.sqrt(discriminant)
    first = (-quadratic_b - root) / (2.0 * quadratic_a)
    second = (-quadratic_b + root) / (2.0 * quadratic_a)
    lo = max(0.0, min(first, second))
    hi = min(1.0, max(first, second))
    if hi <= lo + _EPSILON:
        return None
    return (lo, hi)


def _clip_interval(intervals, hole_interval):
    lo, hi = hole_interval
    kept = []
    for start, end in intervals:
        if hi <= start + _EPSILON or lo >= end - _EPSILON:
            kept.append((start, end))
            continue
        if start < lo - _EPSILON:
            kept.append((start, lo))
        if hi < end - _EPSILON:
            kept.append((hi, end))
    return kept


def _segment_pieces_outside_holes(a, b, holes):
    intervals = [(0.0, 1.0)]
    for hole in holes:
        hidden = _circle_interval(a, b, hole)
        if hidden is not None:
            intervals = _clip_interval(intervals, hidden)
            if not intervals:
                break
    dx = b[0] - a[0]
    dy = b[1] - a[1]
    pieces = []
    for start, end in intervals:
        if end - start <= _EPSILON:
            continue
        piece = (
            (a[0] + start * dx, a[1] + start * dy),
            (a[0] + end * dx, a[1] + end * dy),
        )
        if distance(*piece) > 1e-7:
            pieces.append(piece)
    return pieces


def clip_contours_to_paper(contours, settings, cancel_check=None):
    """Clip pen-down contours to the selected page and punch keep-outs."""
    frame = paper_frame_for_settings(settings)
    if frame is None or not contours:
        return list(contours)
    bounds = frame.content_bounds_mm(
        float(getattr(settings, "pen_diameter_mm", 0.0))
    )
    holes = paper_hole_keepouts(settings, frame)
    tolerance = 1e-7
    out = []
    for contour in contours:
        check_cancelled(cancel_check)
        if len(contour) < 2:
            continue
        current = []
        for start, end in zip(contour, contour[1:]):
            check_cancelled(cancel_check)
            clipped = clip_segment_to_rect(start, end, bounds)
            if clipped is None:
                if len(current) >= 2:
                    out.append(retag_contour(contour, current))
                current = []
                continue
            for piece_start, piece_end in _segment_pieces_outside_holes(
                clipped[0],
                clipped[1],
                holes,
            ):
                if current:
                    last = current[-1]
                    if (
                        (piece_start[0] - last[0]) ** 2
                        + (piece_start[1] - last[1]) ** 2
                        > tolerance * tolerance
                    ):
                        if len(current) >= 2:
                            out.append(retag_contour(contour, current))
                        current = [piece_start, piece_end]
                    else:
                        current.append(piece_end)
                else:
                    current = [piece_start, piece_end]
        if len(current) >= 2:
            out.append(retag_contour(contour, current))
    return out


def paper_header(settings):
    """Return a short G-code header description, or an empty string."""
    frame = paper_frame_for_settings(settings)
    if frame is None:
        return ""
    holes = paper_hole_keepouts(settings, frame)
    if holes:
        return (
            f"paper {frame.label} {frame.width_mm:.1f} x "
            f"{frame.height_mm:.1f} mm, 3-hole keep-out {holes[0][2]:.3f} mm radius"
        )
    return (
        f"paper {frame.label} {frame.width_mm:.1f} x "
        f"{frame.height_mm:.1f} mm, no punch keep-out"
    )
