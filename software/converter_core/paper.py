"""Physical paper templates and lossless safe-area layout.

Paper is a layout frame inside the existing machine envelope. Selecting a
template never changes bed diameter, gantry reach, homing, or registration; it
only centers a known page on the bed, fits intact artwork inside its usable
area, and rejects paths that would cross the page edge or a punched-hole gap.
"""

from dataclasses import dataclass
import math

from .cancellation import check_cancelled
from .geometry import artwork_span, contour_bounds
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

    def nominal_hole_centers_mm(self, side="primary"):
        """Return the standard three-hole centres, before keep-out expansion."""
        mirrored = str(side).strip().lower() == "mirrored"
        long_center = self.height_mm / 2.0
        if self.preset == "letter_landscape":
            long_center = self.width_mm / 2.0
            edge_y = (
                THREE_HOLE_EDGE_CENTER_MM
                if mirrored
                else self.height_mm - THREE_HOLE_EDGE_CENTER_MM
            )
            return tuple(
                (
                    long_center + offset,
                    edge_y,
                )
                for offset in (
                    -THREE_HOLE_SPACING_MM,
                    0.0,
                    THREE_HOLE_SPACING_MM,
                )
            )
        edge_x = (
            self.width_mm - THREE_HOLE_EDGE_CENTER_MM
            if mirrored
            else THREE_HOLE_EDGE_CENTER_MM
        )
        return tuple(
            (
                edge_x,
                long_center + offset,
            )
            for offset in (
                -THREE_HOLE_SPACING_MM,
                0.0,
                THREE_HOLE_SPACING_MM,
            )
        )

    def hole_keepouts_mm(
        self,
        clearance_mm=0.0,
        pen_diameter_mm=0.0,
        side="primary",
    ):
        radius = (
            THREE_HOLE_DIAMETER_MM / 2.0
            + max(float(clearance_mm), 0.0)
            + max(float(pen_diameter_mm), 0.0) / 2.0
        )
        return tuple(
            (center_x, center_y, radius)
            for center_x, center_y in self.nominal_hole_centers_mm(side)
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


@dataclass(frozen=True)
class PaperFit:
    """Scale factor and translation that place intact art in a safe area."""

    scale_factor: float
    offset_x_mm: float
    offset_y_mm: float
    safe_bounds_mm: tuple
    keepout_radius_mm: float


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


def paper_hole_side(settings):
    side = str(
        getattr(settings, "three_hole_side", "primary")
    ).strip().lower()
    return "mirrored" if side == "mirrored" else "primary"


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
        paper_hole_side(settings),
    )


def paper_safe_bounds(settings, frame=None):
    """Page area available to intact artwork after edge and punch gaps."""
    if frame is None:
        frame = paper_frame_for_settings(settings)
    if frame is None:
        return None
    x0, y0, x1, y1 = frame.content_bounds_mm(
        float(getattr(settings, "pen_diameter_mm", 0.0))
    )
    holes = paper_hole_keepouts(settings, frame)
    if holes:
        mirrored = paper_hole_side(settings) == "mirrored"
        if frame.preset == "letter_landscape" and mirrored:
            y0 = max(
                y0,
                max(center_y + radius for _x, center_y, radius in holes),
            )
        elif frame.preset == "letter_landscape":
            y1 = min(
                y1,
                min(center_y - radius for _x, center_y, radius in holes),
            )
        elif mirrored:
            x1 = min(
                x1,
                min(center_x - radius for center_x, _y, radius in holes),
            )
        else:
            x0 = max(
                x0,
                max(center_x + radius for center_x, _y, radius in holes),
            )
    if x1 <= x0 or y1 <= y0:
        raise ValueError("paper keep-outs leave no safe drawing area.")
    return (x0, y0, x1, y1)


def fit_scale_to_paper(contours, width_mm, height_mm, margin=0.98):
    """Compatibility wrapper for fitting inside a plain rectangle."""
    width_mm = float(width_mm)
    height_mm = float(height_mm)
    return fit_scale_to_bounds(
        contours,
        (0.0, 0.0, width_mm, height_mm),
        margin,
    )


def fit_scale_to_bounds(contours, bounds, margin=0.98):
    """Return the scale that keeps an intact bounding box inside ``bounds``."""
    if not contours or bounds is None:
        return 1.0
    x0, y0, x1, y1 = (float(value) for value in bounds)
    margin = float(margin)
    if (
        not all(math.isfinite(value) for value in (x0, y0, x1, y1, margin))
        or x1 <= x0
        or y1 <= y0
        or margin <= 0.0
    ):
        return 1.0
    artwork_width, artwork_height = artwork_span(contours)
    if artwork_width <= 0.0 or artwork_height <= 0.0:
        return 1.0
    return min(
        (x1 - x0) * margin / artwork_width,
        (y1 - y0) * margin / artwork_height,
    )


def paper_fit_for_contours(contours, settings, margin=0.98):
    """Scale and translate intact art into the selected paper's safe area."""
    frame = paper_frame_for_settings(settings)
    if frame is None:
        return PaperFit(1.0, 0.0, 0.0, None, 0.0)
    bounds = paper_safe_bounds(settings, frame)
    factor = fit_scale_to_bounds(contours, bounds, margin)
    min_x, min_y, max_x, max_y = contour_bounds(contours)
    center_x = (min_x + max_x) / 2.0
    center_y = (min_y + max_y) / 2.0
    safe_center_x = (bounds[0] + bounds[2]) / 2.0
    safe_center_y = (bounds[1] + bounds[3]) / 2.0
    holes = paper_hole_keepouts(settings, frame)
    return PaperFit(
        factor,
        safe_center_x - center_x * factor,
        safe_center_y - center_y * factor,
        bounds,
        holes[0][2] if holes else 0.0,
    )


def _point_segment_distance_sq(point, start, end):
    px, py = point
    ax, ay = start
    bx, by = end
    dx = bx - ax
    dy = by - ay
    length_sq = dx * dx + dy * dy
    if length_sq <= _EPSILON:
        return (px - ax) ** 2 + (py - ay) ** 2
    ratio = ((px - ax) * dx + (py - ay) * dy) / length_sq
    ratio = max(0.0, min(1.0, ratio))
    nearest_x = ax + ratio * dx
    nearest_y = ay + ratio * dy
    return (px - nearest_x) ** 2 + (py - nearest_y) ** 2


def validate_contours_on_paper(contours, settings, cancel_check=None):
    """Reject paper or punch intersections instead of deleting artwork."""
    frame = paper_frame_for_settings(settings)
    if frame is None or not contours:
        return
    bounds = frame.content_bounds_mm(
        float(getattr(settings, "pen_diameter_mm", 0.0))
    )
    holes = paper_hole_keepouts(settings, frame)
    tolerance = 1e-6
    page_violations = 0
    hole_violations = 0
    first_details = ""
    for contour in contours:
        check_cancelled(cancel_check)
        for point in contour:
            if not (
                bounds[0] - tolerance <= point[0] <= bounds[2] + tolerance
                and bounds[1] - tolerance <= point[1] <= bounds[3] + tolerance
            ):
                page_violations += 1
                if not first_details:
                    first_details = (
                        f"point ({point[0]:.3f}, {point[1]:.3f}) mm "
                        f"outside paper content bounds "
                        f"({bounds[0]:.3f}, {bounds[1]:.3f})-"
                        f"({bounds[2]:.3f}, {bounds[3]:.3f}) mm"
                    )
        for start, end in zip(contour, contour[1:]):
            check_cancelled(cancel_check)
            for center_x, center_y, radius in holes:
                limit_sq = max(radius - tolerance, 0.0) ** 2
                if _point_segment_distance_sq(
                    (center_x, center_y),
                    start,
                    end,
                ) < limit_sq:
                    hole_violations += 1
                    if not first_details:
                        first_details = (
                            f"segment ({start[0]:.3f}, {start[1]:.3f})-"
                            f"({end[0]:.3f}, {end[1]:.3f}) mm enters "
                            f"3-hole keep-out at "
                            f"({center_x:.3f}, {center_y:.3f}) mm, "
                            f"radius {radius:.3f} mm"
                        )
                    break
    if page_violations:
        raise ValueError(
            f"Artwork crosses the paper boundary at {page_violations} "
            f"point(s); {first_details}. Use Fill paper or Fit paper instead "
            "of cropping the drawing."
        )
    if hole_violations:
        raise ValueError(
            f"Artwork enters the three-hole pen gap on {hole_violations} "
            f"segment(s); {first_details}. Use Fill paper or Fit paper, "
            "reduce Scale, or increase the 3-hole pen gap."
        )


def paper_header(settings):
    """Return a short G-code header description, or an empty string."""
    frame = paper_frame_for_settings(settings)
    if frame is None:
        return ""
    holes = paper_hole_keepouts(settings, frame)
    safe_bounds = paper_safe_bounds(settings, frame)
    if holes:
        side = (
            "back side (right/bottom)"
            if paper_hole_side(settings) == "mirrored"
            else "front side (left/top)"
        )
        return (
            f"paper {frame.label} {frame.width_mm:.1f} x "
            f"{frame.height_mm:.1f} mm, 3-hole pen gap "
            f"{holes[0][2]:.3f} mm radius, {side}, safe content "
            f"{safe_bounds[0]:.3f},{safe_bounds[1]:.3f}-"
            f"{safe_bounds[2]:.3f},{safe_bounds[3]:.3f} mm"
        )
    return (
        f"paper {frame.label} {frame.width_mm:.1f} x "
        f"{frame.height_mm:.1f} mm, no punch keep-out"
    )
