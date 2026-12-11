"""Join or route contours while keeping the pen over existing artwork.

This is deliberately a local, conservative operation. Unlike a general
continuous-pen painter, it never connects across a meaningful white gap: the
optional tolerance only absorbs SVG rounding or a hairline separation smaller
than the configured pen. Ink-preview tags are preserved; Wave and registration
metadata stays on its specialized planners.
"""

from collections import defaultdict
import math

from .cancellation import check_cancelled
from .geometry import ArtworkTrail


DEFAULT_JOIN_TOLERANCE_MM = 0.02
_INTERSECTION_EPSILON = 1e-9
MAX_CROSSING_SEGMENTS = 50_000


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


def _is_endpoint_ratio(value):
    return (
        value <= _INTERSECTION_EPSILON
        or value >= 1.0 - _INTERSECTION_EPSILON
    )


def _point_key(point):
    return (round(point[0], 9), round(point[1], 9))


def _segment_intersection(
    first_start,
    first_end,
    second_start,
    second_end,
):
    """Return one non-parallel segment crossing as ratios and a point."""
    first_dx = first_end[0] - first_start[0]
    first_dy = first_end[1] - first_start[1]
    second_dx = second_end[0] - second_start[0]
    second_dy = second_end[1] - second_start[1]
    denominator = first_dx * second_dy - first_dy * second_dx
    scale = math.hypot(first_dx, first_dy) * math.hypot(
        second_dx,
        second_dy,
    )
    if abs(denominator) <= _INTERSECTION_EPSILON * max(scale, 1.0):
        return None
    offset_x = second_start[0] - first_start[0]
    offset_y = second_start[1] - first_start[1]
    first_ratio = (
        offset_x * second_dy - offset_y * second_dx
    ) / denominator
    second_ratio = (
        offset_x * first_dy - offset_y * first_dx
    ) / denominator
    if not (
        -_INTERSECTION_EPSILON
        <= first_ratio
        <= 1.0 + _INTERSECTION_EPSILON
        and -_INTERSECTION_EPSILON
        <= second_ratio
        <= 1.0 + _INTERSECTION_EPSILON
    ):
        return None
    first_ratio = max(0.0, min(1.0, first_ratio))
    second_ratio = max(0.0, min(1.0, second_ratio))
    first_point = (
        first_start[0] + first_ratio * first_dx,
        first_start[1] + first_ratio * first_dy,
    )
    second_point = (
        second_start[0] + second_ratio * second_dx,
        second_start[1] + second_ratio * second_dy,
    )
    return (
        first_ratio,
        second_ratio,
        (
            0.5 * (first_point[0] + second_point[0]),
            0.5 * (first_point[1] + second_point[1]),
        ),
    )


def _segment_projection(point, start, end):
    dx = end[0] - start[0]
    dy = end[1] - start[1]
    length_sq = dx * dx + dy * dy
    if length_sq <= _INTERSECTION_EPSILON * _INTERSECTION_EPSILON:
        return None
    ratio = (
        (point[0] - start[0]) * dx
        + (point[1] - start[1]) * dy
    ) / length_sq
    if ratio < -_INTERSECTION_EPSILON or ratio > 1.0 + _INTERSECTION_EPSILON:
        return None
    ratio = max(0.0, min(1.0, ratio))
    projection = (
        start[0] + ratio * dx,
        start[1] + ratio * dy,
    )
    return (
        ratio,
        projection,
        _endpoint_distance(point, projection),
    )


def _candidate_segment_pairs(segments, tolerance):
    """Return nearby segment pairs through a bounded uniform-grid index."""
    cell_mm = max(0.25, float(tolerance) * 10.0)
    buckets = defaultdict(list)
    pairs = set()
    for index, segment in enumerate(segments):
        start = segment["start"]
        end = segment["end"]
        min_x = min(start[0], end[0]) - tolerance
        max_x = max(start[0], end[0]) + tolerance
        min_y = min(start[1], end[1]) - tolerance
        max_y = max(start[1], end[1]) + tolerance
        for cell_x in range(
            math.floor(min_x / cell_mm),
            math.floor(max_x / cell_mm) + 1,
        ):
            for cell_y in range(
                math.floor(min_y / cell_mm),
                math.floor(max_y / cell_mm) + 1,
            ):
                key = (cell_x, cell_y)
                for other in buckets[key]:
                    pairs.add(
                        (other, index)
                        if other < index
                        else (index, other)
                    )
                buckets[key].append(index)
    return sorted(pairs)


def _build_intersection_graph(contours, tolerance, cancel_check=None):
    nodes = []
    node_ids = {}
    edges = []
    junction_keys = set()
    connectors = {}
    segments = []
    templates = {}
    closed = []

    def node_id(point):
        key = _point_key(point)
        existing = node_ids.get(key)
        if existing is not None:
            return existing
        index = len(nodes)
        node_ids[key] = index
        nodes.append((float(point[0]), float(point[1])))
        return index

    def add_edge(first, second, contour_index):
        first_id = node_id(first)
        second_id = node_id(second)
        if first_id == second_id:
            return
        edges.append(
            (
                first_id,
                second_id,
                _endpoint_distance(first, second),
                contour_index,
            )
        )

    for contour_index, contour in enumerate(contours):
        check_cancelled(cancel_check)
        if len(contour) < 2:
            closed.append(contour)
            continue
        if _endpoint_distance(contour[0], contour[-1]) <= tolerance:
            closed.append(contour)
            continue
        templates[contour_index] = contour
        for start, end in zip(contour, contour[1:]):
            length = _endpoint_distance(start, end)
            if length <= _INTERSECTION_EPSILON:
                continue
            segments.append(
                {
                    "contour_index": contour_index,
                    "start": (float(start[0]), float(start[1])),
                    "end": (float(end[0]), float(end[1])),
                    "length": length,
                    "splits": [
                        (0.0, (float(start[0]), float(start[1]))),
                        (1.0, (float(end[0]), float(end[1]))),
                    ],
                }
            )

    include_crossings = len(segments) <= MAX_CROSSING_SEGMENTS
    for first_index, second_index in _candidate_segment_pairs(
        segments,
        tolerance,
    ):
        check_cancelled(cancel_check)
        first = segments[first_index]
        second = segments[second_index]
        crossing = (
            _segment_intersection(
                first["start"],
                first["end"],
                second["start"],
                second["end"],
            )
            if include_crossings
            else None
        )
        if crossing is not None:
            first_ratio, second_ratio, point = crossing
            first["splits"].append((first_ratio, point))
            second["splits"].append((second_ratio, point))
            if not (
                _is_endpoint_ratio(first_ratio)
                and _is_endpoint_ratio(second_ratio)
            ):
                junction_keys.add(_point_key(point))

        if tolerance <= 0.0:
            continue
        endpoint_rows = (
            (first, first["start"], second),
            (first, first["end"], second),
            (second, second["start"], first),
            (second, second["end"], first),
        )
        for endpoint_segment, endpoint, target_segment in endpoint_rows:
            projected = _segment_projection(
                endpoint,
                target_segment["start"],
                target_segment["end"],
            )
            if projected is None:
                continue
            ratio, projection, connector_length = projected
            if (
                connector_length <= _INTERSECTION_EPSILON
                or connector_length > tolerance + _INTERSECTION_EPSILON
            ):
                continue
            target_segment["splits"].append((ratio, projection))
            key = tuple(
                sorted(
                    (
                        _point_key(endpoint),
                        _point_key(projection),
                    )
                )
            )
            previous = connectors.get(key)
            if previous is None or connector_length < previous[2]:
                connectors[key] = (
                    endpoint,
                    projection,
                    connector_length,
                    endpoint_segment["contour_index"],
                )
            if not _is_endpoint_ratio(ratio):
                junction_keys.add(_point_key(projection))

    for segment in segments:
        check_cancelled(cancel_check)
        ordered = sorted(
            segment["splits"],
            key=lambda item: (item[0], item[1][0], item[1][1]),
        )
        kept = []
        for ratio, point in ordered:
            if (
                kept
                and abs(ratio - kept[-1][0])
                <= _INTERSECTION_EPSILON
            ):
                continue
            kept.append((ratio, point))
        for (first_ratio, first_point), (second_ratio, second_point) in zip(
            kept,
            kept[1:],
        ):
            if second_ratio - first_ratio <= _INTERSECTION_EPSILON:
                continue
            add_edge(
                first_point,
                second_point,
                segment["contour_index"],
            )

    for endpoint, projection, _length, contour_index in connectors.values():
        add_edge(endpoint, projection, contour_index)

    return {
        "nodes": nodes,
        "edges": edges,
        "templates": templates,
        "closed": closed,
        "junction_count": len(junction_keys),
        "source_length": sum(segment["length"] for segment in segments),
        "connector_length": sum(
            connector[2] for connector in connectors.values()
        ),
        "crossings_limited": not include_crossings,
        "segment_count": len(segments),
    }


def _component_nodes(start, adjacency):
    pending = [start]
    seen = {start}
    while pending:
        node = pending.pop()
        for edge_index in adjacency[node]:
            edge = adjacency["_edges"][edge_index]
            other = edge[1] if edge[0] == node else edge[0]
            if other not in seen:
                seen.add(other)
                pending.append(other)
    return seen


def _hierholzer_route(start, adjacency, used_edges):
    """Return one Euler trail when the selected start has valid parity."""
    stack = [(start, iter(adjacency[start]))]
    route = []
    while stack:
        node, incident = stack[-1]
        try:
            edge_index = next(incident)
        except StopIteration:
            route.append(node)
            stack.pop()
            continue
        if used_edges[edge_index]:
            continue
        used_edges[edge_index] = True
        edge = adjacency["_edges"][edge_index]
        other = edge[1] if edge[0] == node else edge[0]
        stack.append((other, iter(adjacency[other])))
    route.reverse()
    return route


def _adjacency_from_edges(edges):
    adjacency = defaultdict(list)
    for edge_index, (first, second, _length, _template) in enumerate(edges):
        adjacency[first].append(edge_index)
        adjacency[second].append(edge_index)
    for node in list(adjacency):
        adjacency[node] = tuple(adjacency[node])
    adjacency["_edges"] = edges
    return adjacency


def _farthest_endpoint_pair(nodes, points):
    """Choose a deterministic endpoint pair from the coordinate extremes."""
    if len(nodes) <= 1:
        return tuple(nodes)
    extremes = {
        min(nodes, key=lambda node: (points[node][0], node)),
        max(nodes, key=lambda node: (points[node][0], node)),
        min(nodes, key=lambda node: (points[node][1], node)),
        max(nodes, key=lambda node: (points[node][1], node)),
    }
    candidates = []
    ordered = sorted(extremes)
    for first_index, first in enumerate(ordered):
        for second in ordered[first_index + 1 :]:
            candidates.append(
                (
                    -_endpoint_distance(points[first], points[second]),
                    first,
                    second,
                )
            )
    _distance, first, second = min(candidates)
    return first, second


def _tree_join_duplicates(component, edges, odd_nodes):
    """Return a deterministic minimum-tree T-join for a large component.

    The duplicated tree paths are not globally shortest, but building one
    minimum spanning tree and fixing odd parity along it avoids an impractical
    all-pairs search while still retracing only existing graph edges.
    """
    parent = {node: node for node in component}
    rank = {node: 0 for node in component}

    def find(node):
        while parent[node] != node:
            parent[node] = parent[parent[node]]
            node = parent[node]
        return node

    def union(first, second):
        first_root = find(first)
        second_root = find(second)
        if first_root == second_root:
            return False
        if rank[first_root] < rank[second_root]:
            first_root, second_root = second_root, first_root
        parent[second_root] = first_root
        if rank[first_root] == rank[second_root]:
            rank[first_root] += 1
        return True

    ordered = sorted(
        range(len(edges)),
        key=lambda index: (
            edges[index][2],
            edges[index][0],
            edges[index][1],
            index,
        ),
    )
    tree_adjacency = defaultdict(list)
    tree_edges = 0
    for edge_index in ordered:
        first, second, _length, _template = edges[edge_index]
        if not union(first, second):
            continue
        tree_adjacency[first].append((second, edge_index))
        tree_adjacency[second].append((first, edge_index))
        tree_edges += 1
        if tree_edges >= len(component) - 1:
            break

    desired = set(odd_nodes)
    root = odd_nodes[0]
    order = [root]
    parent_edge = {root: None}
    for node in order:
        for other, edge_index in tree_adjacency[node]:
            if other in parent_edge:
                continue
            parent_edge[other] = (node, edge_index)
            order.append(other)
    parity = {
        node: 1 if node in desired else 0
        for node in component
    }
    duplicates = []
    for child in reversed(order[1:]):
        parent_node, edge_index = parent_edge[child]
        if parity[child] % 2:
            duplicates.append(edges[edge_index])
        parity[parent_node] += parity[child]
    return duplicates


def _route_component(start, adjacency, edges, points):
    component = _component_nodes(start, adjacency)
    component_edges = sorted(
        {
            edge_index
            for node in component
            for edge_index in adjacency[node]
        }
    )
    route_edges = [edges[index] for index in component_edges]
    route_adjacency = _adjacency_from_edges(route_edges)
    degree = {
        node: len(route_adjacency[node])
        for node in component
    }
    odd = sorted(
        (node for node, value in degree.items() if value % 2),
        key=lambda node: (degree[node], node),
    )
    if len(odd) <= 2:
        route_start = odd[0] if odd else min(component)
        used = [False] * len(route_edges)
        return (
            _hierholzer_route(route_start, route_adjacency, used),
            component_edges,
        )

    endpoints = _farthest_endpoint_pair(odd, points)
    remaining = [node for node in odd if node not in endpoints]
    duplicates = _tree_join_duplicates(
        component,
        route_edges,
        remaining,
    )
    augmented_edges = route_edges + duplicates
    augmented_adjacency = _adjacency_from_edges(augmented_edges)
    used = [False] * len(augmented_edges)
    return (
        _hierholzer_route(endpoints[0], augmented_adjacency, used),
        component_edges,
    )


def _route_intersection_group(contours, tolerance, cancel_check=None):
    before = len(contours)
    graph = _build_intersection_graph(contours, tolerance, cancel_check)
    nodes = graph["nodes"]
    edges = graph["edges"]
    adjacency = _adjacency_from_edges(edges)
    for node in list(adjacency):
        if node == "_edges":
            continue
        adjacency[node] = tuple(
            sorted(
                adjacency[node],
                key=lambda edge_index: (
                    edges[edge_index][2],
                    edge_index,
                ),
            )
        )

    route_rows = []
    components = 0
    visited = set()
    for start in sorted(range(len(nodes))):
        if start in visited:
            continue
        if not adjacency.get(start):
            continue
        component = _component_nodes(start, adjacency)
        visited.update(component)
        component_edges = sorted(
            {
                edge_index
                for node in component
                for edge_index in adjacency[node]
            }
        )
        if not component_edges:
            continue
        components += 1
        route, _component_edges = _route_component(
            start,
            adjacency,
            edges,
            nodes,
        )
        template_index = edges[component_edges[0]][3]
        route_rows.append(
            (route, graph["templates"][template_index])
        )

    routed = []
    route_length = 0.0
    for route, template in route_rows:
        points = [nodes[node] for node in route]
        if len(points) < 2:
            continue
        route_length += sum(
            _endpoint_distance(first, second)
            for first, second in zip(points, points[1:])
        )
        routed.append(_clone_with_tag(template, points))
    routed.extend(graph["closed"])

    return routed, {
        "before": before,
        "after": len(routed),
        "joined": max(0, before - len(routed)),
        "tolerance_mm": float(tolerance),
        "enabled": True,
        "components": components,
        "junctions": graph["junction_count"],
        "closed_preserved": len(graph["closed"]),
        "source_length_mm": graph["source_length"],
        "connector_length_mm": graph["connector_length"],
        "route_length_mm": route_length,
        "crossings_limited": graph["crossings_limited"],
        "segment_count": graph["segment_count"],
        "retraced_length_mm": max(
            0.0,
            route_length
            - graph["source_length"]
            - graph["connector_length"],
        ),
    }


def route_intersecting_contours(
    contours,
    tolerance_mm=DEFAULT_JOIN_TOLERANCE_MM,
    cancel_check=None,
):
    """Route open contours through exact geometric intersections.

    The transform is opt-in. It covers every existing edge in each connected
    artwork component, retracing existing ink only when graph parity requires
    it. Closed, Wave, registration, and generated-fill contours retain their
    specialized planning behavior.
    """
    tolerance = max(float(tolerance_mm), 0.0)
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
            "before": len(contours),
            "after": len(contours),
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

    routed = []
    group_stats = []
    for ink in group_order:
        group, stats = _route_intersection_group(
            groups[ink],
            tolerance,
            cancel_check,
        )
        routed.extend(group)
        group_stats.append(stats)
    return routed, {
        "before": len(contours),
        "after": len(routed),
        "joined": max(0, len(contours) - len(routed)),
        "tolerance_mm": tolerance,
        "enabled": True,
        "components": sum(item["components"] for item in group_stats),
        "junctions": sum(item["junctions"] for item in group_stats),
        "closed_preserved": sum(
            item["closed_preserved"] for item in group_stats
        ),
        "source_length_mm": sum(
            item["source_length_mm"] for item in group_stats
        ),
        "connector_length_mm": sum(
            item["connector_length_mm"] for item in group_stats
        ),
        "route_length_mm": sum(
            item["route_length_mm"] for item in group_stats
        ),
        "retraced_length_mm": sum(
            item["retraced_length_mm"] for item in group_stats
        ),
        "crossings_limited": any(
            item["crossings_limited"] for item in group_stats
        ),
        "segment_count": sum(
            item["segment_count"] for item in group_stats
        ),
        "ink_groups": len(group_order),
        "group_stats": group_stats,
    }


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
