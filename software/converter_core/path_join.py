"""Join contours whose endpoints already touch.

This is deliberately a local, conservative operation. Unlike a general
continuous-pen painter, it never connects across a meaningful white gap: the
optional tolerance only absorbs SVG rounding or a hairline separation smaller
than the configured pen. Ink-preview tags are preserved; Wave and registration
metadata stays on its specialized planners.
"""

import math

from .cancellation import check_cancelled
from .geometry import ArtworkTrail


DEFAULT_JOIN_TOLERANCE_MM = 0.02


def _is_joinable_contour(contour):
    """Allow plain and ink-preview contours, but protect semantic trails.

    CMYK layer parsing tags every screen contour as ``InkTrail`` so the shared
    preview can colour it. That tag carries no row, registration, or planner
    semantics and is safe to preserve through a join. Wave and registration
    trails remain excluded because their metadata controls placement and
    clearance.
    """
    if type(contour) is list:
        return True
    if isinstance(contour, ArtworkTrail):
        return True
    return (
        hasattr(contour, "ink")
        and getattr(contour, "wave_row_index", None) is None
        and getattr(contour, "registration_mark_id", None) is None
    )


def _clone_with_tag(template, points):
    """Return a joined contour while preserving a compatible source tag."""
    if type(template) is list:
        return points
    try:
        clone = type(template)(points)
    except Exception:
        return points
    clone.__dict__.update(getattr(template, "__dict__", {}))
    return clone


def _grid_key(point, cell_mm):
    return (
        int(math.floor(point[0] / cell_mm)),
        int(math.floor(point[1] / cell_mm)),
    )


def _endpoint_distance(first, second):
    return math.hypot(second[0] - first[0], second[1] - first[1])


def _turn_penalty(incoming, outgoing):
    incoming_length = math.hypot(incoming[0], incoming[1])
    outgoing_length = math.hypot(outgoing[0], outgoing[1])
    if incoming_length <= 1e-12 or outgoing_length <= 1e-12:
        return 1.0
    cosine = (
        incoming[0] * outgoing[0] + incoming[1] * outgoing[1]
    ) / (incoming_length * outgoing_length)
    return 1.0 - max(-1.0, min(1.0, cosine))


def join_touching_contours(
    contours,
    tolerance_mm=DEFAULT_JOIN_TOLERANCE_MM,
    cancel_check=None,
):
    """Join plain or ink-tagged open contours with touching endpoints.

    Returns ``(joined_contours, stats)``. Wave and registration contours are
    left untouched because their source identity, row ordering, and placement
    metadata are semantically significant. CMYK ``InkTrail`` tags are safe and
    are copied onto the joined result. A mixed set is grouped by ink and joined
    independently, so preview colours cannot collapse onto the first layer.
    """
    tolerance = max(float(tolerance_mm), 0.0)
    before = len(contours)
    if not contours:
        return [], {
            "before": 0,
            "after": 0,
            "joined": 0,
            "tolerance_mm": tolerance,
            "enabled": False,
        }
    if any(not _is_joinable_contour(contour) for contour in contours):
        return list(contours), {
            "before": before,
            "after": before,
            "joined": 0,
            "tolerance_mm": tolerance,
            "enabled": False,
            "reason": "tagged contours",
        }
    groups = {}
    group_order = []
    for contour in contours:
        ink = getattr(contour, "ink", None)
        if ink not in groups:
            groups[ink] = []
            group_order.append(ink)
        groups[ink].append(contour)

    if len(group_order) > 1:
        joined = []
        group_stats = []
        for ink in group_order:
            group, stats = _join_contour_group(
                groups[ink],
                tolerance,
                cancel_check,
            )
            joined.extend(group)
            group_stats.append(stats)
        return joined, {
            "before": before,
            "after": len(joined),
            "joined": max(0, before - len(joined)),
            "tolerance_mm": tolerance,
            "enabled": True,
            "ink_groups": len(group_order),
            "group_stats": group_stats,
        }

    return _join_contour_group(
        contours,
        tolerance,
        cancel_check,
    )


def _join_contour_group(
    contours,
    tolerance,
    cancel_check=None,
):
    """Join one plain or single-ink contour group."""
    before = len(contours)

    lines = []
    templates = []
    preserved = []
    for contour in contours:
        if len(contour) < 2:
            preserved.append(contour)
            continue
        lines.append([(float(x), float(y)) for x, y in contour])
        templates.append(contour)
    if len(lines) < 2:
        joined = [
            _clone_with_tag(template, line)
            for template, line in zip(templates, lines)
        ]
        joined.extend(preserved)
        return joined, {
            "before": before,
            "after": len(joined),
            "joined": max(0, before - len(joined)),
            "tolerance_mm": tolerance,
            "enabled": True,
        }

    cell_mm = max(tolerance, 1e-6)
    endpoints = {}
    eligible = [True] * len(lines)
    for index, line in enumerate(lines):
        check_cancelled(cancel_check)
        if _endpoint_distance(line[0], line[-1]) <= tolerance:
            eligible[index] = False
            continue
        for side, point in ((0, line[0]), (1, line[-1])):
            endpoints.setdefault(_grid_key(point, cell_mm), []).append(
                (index, side)
            )

    def candidates_for(point):
        gx, gy = _grid_key(point, cell_mm)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for index, side in endpoints.get((gx + dx, gy + dy), ()):
                    if not eligible[index]:
                        continue
                    endpoint = lines[index][0 if side == 0 else -1]
                    if _endpoint_distance(point, endpoint) <= tolerance + 1e-9:
                        yield index, side, endpoint

    used = [False] * len(lines)
    chains = []
    for start_index, start_line in enumerate(lines):
        check_cancelled(cancel_check)
        if used[start_index] or not eligible[start_index]:
            continue
        used[start_index] = True
        chain = list(start_line)
        chain_template = templates[start_index]
        while len(chain) >= 2:
            check_cancelled(cancel_check)
            incoming = (
                chain[-1][0] - chain[-2][0],
                chain[-1][1] - chain[-2][1],
            )
            best = None
            for index, side, endpoint in candidates_for(chain[-1]):
                if used[index]:
                    continue
                candidate = lines[index]
                oriented = candidate if side == 0 else list(reversed(candidate))
                outgoing = (
                    oriented[1][0] - oriented[0][0],
                    oriented[1][1] - oriented[0][1],
                )
                rank = (
                    _endpoint_distance(chain[-1], endpoint),
                    _turn_penalty(incoming, outgoing),
                    index,
                )
                if best is None or rank < best[0]:
                    best = (rank, index, oriented)
            if best is None:
                break
            _rank, index, oriented = best
            used[index] = True
            chain.extend(oriented[1:])
        chains.append(_clone_with_tag(chain_template, chain))

    # Closed contours remain exactly as they were, with their original
    # traversal left to the normal planner.
    for index, contour in enumerate(templates):
        if used[index] or eligible[index]:
            continue
        chains.append(contour)
    chains.extend(preserved)

    return chains, {
        "before": before,
        "after": len(chains),
        "joined": max(0, before - len(chains)),
        "tolerance_mm": tolerance,
        "enabled": True,
    }
