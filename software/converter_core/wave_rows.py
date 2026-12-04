"""Tone-driven Wave row generation and pen-clearance enforcement."""

import hashlib

import numpy as np

from .geometry import WaveTrail
# Below this ink coverage a mark is dropped so paper stays clean.
INK_FLOOR = 0.06
# Preserve broad vertical image tone in wave height, but average over enough
# rows that row-frequency detail cannot make neighbouring curves jitter.
WAVE_DEPTH_ROW_WINDOW = 7
# Keep paper texture and sharp image detail from modulating the legacy
# fixed-baseline depth field as a second waveform. ``waves_fidelity`` keeps
# broad absolute darkness for depth and adds immediate adjacent contrast as a
# local spike on top of that base amplitude.
WAVE_DEPTH_ALONG_SMOOTHING_PITCHES = 1.5
# Use a smoothed coverage field to decide where a Wave row exists. Raw
# per-pixel channel coverage can cross INK_FLOOR repeatedly inside one dark
# area, chopping the carrier into many short wavelets that read as nested
# waveforms in a zoomed preview.
WAVE_COVERAGE_ALONG_SMOOTHING_PITCHES = 2.5
WAVE_COVERAGE_ROW_WINDOW = 3
# A row may not depart from its neighbour by more than this fraction of the
# nominal pitch. The resulting gap remains between 88% and 112% of pitch,
# keeping the intended depth variation without crossings or runaway gaps.
WAVE_MAX_ADJACENT_GAP_FRACTION = 0.12
# The second clearance check measures the actual shortest distance between
# emitted row segments, not only their separation at matching sample columns.
# Keep at least this much bare paper between the nominal pen edges.
WAVE_MIN_EDGE_GAP_MM = 0.25
WAVE_CLEARANCE_SEARCH_STEPS = 7
# Smoothly vary the Wave carrier frequency across the image. Per-row phase
# modes share this low-frequency modulation while retaining their local
# tone-driven winding, so crest/trough columns do not lock into a grid.
WAVE_FREQUENCY_VARIATION = 0.18
# The fixed-baseline mode keeps each row's own phase and lets local scene
# depth vary its winding rate by up to this fraction. Baseline spacing remains
# independent of that waveform choice.
WAVE_FIXED_FREQUENCY_TONE_GAIN = 0.32
# Keep row-local period changes visible without letting neighbouring rows
# accumulate a permanent phase slip that consumes the entire pen-clearance
# reserve. Each window ends at the shared carrier phase.
WAVE_FIXED_ROW_PHASE_WINDOW_WAVELENGTHS = 2.0
WAVE_FIXED_ROW_PHASE_LIMIT_RAD = 0.9
DEFAULT_WAVE_PERIOD_PITCHES = 2.0
DEFAULT_WAVE_PERIOD_VARIATION = 0.35
DEFAULT_WAVE_DEPTH_INTENSITY = 1.0
DEFAULT_WAVE_FIDELITY_DENSITY_GAIN = 1.0
WAVE_CLEARANCE_SAFETY_MARGIN_MM = 0.02
WAVE_ANALYTIC_CLEARANCE_MARGIN_MM = 0.001
WAVE_FIDELITY_MIN_EDGE_GAP_MM = 0.0
WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM = 0.0
WAVE_FIDELITY_MAX_DENSITY = 0.72
WAVE_FIDELITY_TIGHT_LATTICE_GAP_MM = 0.05
WAVE_FIDELITY_CHANNEL_DUTY_FULL_RATIO = 0.30
WAVE_NESTED_PITCH_SAFETY_FACTOR = 1.05
WAVE_DEPTH_INTENSITY_HEADROOM = 0.02
# A rasterized stroke exposes less than its nominal width/pitch area because
# only the stroke body covers a pixel. Use the compensated line coverage when
# deciding whether a one-cell density gap is safe to bridge.
WAVE_FIDELITY_LINE_COVERAGE_SCALE = 0.88
# Fidelity density decisions use complete 2-D cells rather than one
# probability per whole row. The size is expressed in row pitches, then
# clamped to a paper-space useful range. Keep the cell near one Wave pitch so
# eyes, glasses, and mouth detail are not averaged away, while the cell still
# exceeds the normal minimum run and cannot create per-pixel dashes.
WAVE_FIDELITY_CELL_PITCHES = 0.75
WAVE_FIDELITY_MIN_CELL_MM = 0.8
WAVE_FIDELITY_MAX_CELL_MM = 1.6
WAVE_FIDELITY_CELL_SMOOTHING_CELLS = 8
WAVE_FIDELITY_BRIDGE_CELLS = 1
WAVE_FIDELITY_BRIDGE_MIN_COVERAGE = 0.65
# Adjacent-pixel tone differences are usually much smaller than full black to
# white. This gain makes a moderate image edge visually decisive. The absolute
# scene-tone field supplies the base depth, so a uniformly dark area still has
# broad visible waves while source white remains absolutely flat.
WAVE_FIDELITY_CONTRAST_GAIN = 4.0
WAVE_FIDELITY_CONTRAST_EDGE_THRESHOLD = 0.025
WAVE_FIDELITY_CONTRAST_CONTINUITY_THRESHOLD = 0.38
WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS = 3
WAVE_FIDELITY_CARRIER_SCALE = 1.08
# Fixed-baseline crest height as a fraction of the carrier wavelength. A
# quarter wavelength at full tone is clearly wavy; the old constant half-pitch
# amplitude became near-invisible once operators lengthened the Wave period.
WAVE_AMPLITUDE_FRACTION = 0.25
def fixed_wave_minimum_pitch_mm(
    clearance_mm,
    tight_lattice=False,
    **_options,
):
    """Minimum effective pitch for fixed-baseline Wave rows.

    The clearance margin alone only guarantees that rows can be built; the
    ``1.05`` safety factor additionally reserves a minimum step between
    adjacent amplitudes so the carrier is not flattened to invisibility when
    the pitch approaches the pen envelope.
    """
    clearance = max(0.0, float(clearance_mm))
    minimum = clearance + WAVE_CLEARANCE_SAFETY_MARGIN_MM
    if tight_lattice:
        return clearance
    return minimum * WAVE_NESTED_PITCH_SAFETY_FACTOR
def _local_frame(bounds, angle_deg):
    """Rotated bounding box of a rectangle plus the local->world basis."""
    left, top, right, bottom = (float(value) for value in bounds)
    angle = math.radians(float(angle_deg))
    ca, sa = math.cos(angle), math.sin(angle)
    cs, sn = math.cos(-angle), math.sin(-angle)
    corners = [(left, top), (right, top), (right, bottom), (left, bottom)]
    rotated = [(x * cs - y * sn, x * sn + y * cs) for x, y in corners]
    return (
        min(point[0] for point in rotated),
        max(point[0] for point in rotated),
        min(point[1] for point in rotated),
        max(point[1] for point in rotated),
        ca,
        sa,
    )
def _point_segment_distance(point, start, end):
    """Return the shortest distance from *point* to a finite segment."""
    vx = end[0] - start[0]
    vy = end[1] - start[1]
    wx = point[0] - start[0]
    wy = point[1] - start[1]
    length_sq = vx * vx + vy * vy
    if length_sq <= 1e-18:
        return math.hypot(wx, wy)
    fraction = max(0.0, min(1.0, (wx * vx + wy * vy) / length_sq))
    return math.hypot(
        point[0] - (start[0] + fraction * vx),
        point[1] - (start[1] + fraction * vy),
    )


def _segment_distance(first_a, first_b, second_a, second_b):
    """Return the shortest distance between two finite 2-D segments."""
    first_x = first_b[0] - first_a[0]
    first_y = first_b[1] - first_a[1]
    second_x = second_b[0] - second_a[0]
    second_y = second_b[1] - second_a[1]
    denominator = first_x * second_y - first_y * second_x
    if abs(denominator) > 1e-12:
        delta_x = second_a[0] - first_a[0]
        delta_y = second_a[1] - first_a[1]
        first_fraction = (
            delta_x * second_y - delta_y * second_x
        ) / denominator
        second_fraction = (
            delta_x * first_y - delta_y * first_x
        ) / denominator
        if (
            0.0 <= first_fraction <= 1.0
            and 0.0 <= second_fraction <= 1.0
        ):
            return 0.0
    return min(
        _point_segment_distance(first_a, second_a, second_b),
        _point_segment_distance(first_b, second_a, second_b),
        _point_segment_distance(second_a, first_a, first_b),
        _point_segment_distance(second_b, first_a, first_b),
    )


def _polyline_segments(points):
    """Return the non-blank segments from one row of sampled points."""
    return [
        (first, second)
        for first, second in zip(points, points[1:])
        if first is not None and second is not None
    ]


def _interior_run_segments(row, trim_segments=1):
    """Return segments without each contiguous run's boundary chords."""
    trim_segments = max(0, int(trim_segments))
    result = []
    current = []
    for point in list(row) + [None]:
        if point is not None:
            current.append(point)
            continue
        if len(current) >= 2:
            segments = _polyline_segments(current)
            if trim_segments:
                trimmed = segments[
                    trim_segments : len(segments) - trim_segments
                ]
                # A short density fragment must still receive the exact
                # clearance check. Slicing a five-segment run with the normal
                # three-segment endpoint trim otherwise produces no segments
                # and silently excludes the whole mark.
                if trimmed:
                    segments = trimmed
            result.extend(segments)
        current = []
    return result


def _polyline_pair_is_clear(first_segments, second_segments, minimum):
    """Check two x-monotone polylines using a linear segment sweep."""
    if not first_segments or not second_segments:
        return True
    if len(first_segments) * len(second_segments) >= 256:
        first = np.asarray(
            first_segments,
            dtype=np.float64,
        ).reshape(-1, 4)
        second = np.asarray(
            second_segments,
            dtype=np.float64,
        ).reshape(-1, 4)
        first_min_x = np.minimum(first[:, 0], first[:, 2])
        first_max_x = np.maximum(first[:, 0], first[:, 2])
        second_min_x = np.minimum(second[:, 0], second[:, 2])
        second_max_x = np.maximum(second[:, 0], second[:, 2])
        overlapping = (
            (second_min_x[None, :] <= first_max_x[:, None] + minimum)
            & (second_max_x[None, :] >= first_min_x[:, None] - minimum)
        )
        first_index, second_index = np.nonzero(overlapping)
        if not len(first_index):
            return True
        first = first[first_index]
        second = second[second_index]
        first_x = first[:, 2] - first[:, 0]
        first_y = first[:, 3] - first[:, 1]
        second_x = second[:, 2] - second[:, 0]
        second_y = second[:, 3] - second[:, 1]
        denominator = first_x * second_y - first_y * second_x
        delta_x = second[:, 0] - first[:, 0]
        delta_y = second[:, 1] - first[:, 1]
        nonzero = np.abs(denominator) > 1e-12
        first_fraction = np.divide(
            delta_x * second_y - delta_y * second_x,
            denominator,
            out=np.full_like(denominator, -1.0),
            where=nonzero,
        )
        second_fraction = np.divide(
            delta_x * first_y - delta_y * first_x,
            denominator,
            out=np.full_like(denominator, -1.0),
            where=nonzero,
        )
        if np.any(
            nonzero
            & (first_fraction >= 0.0)
            & (first_fraction <= 1.0)
            & (second_fraction >= 0.0)
            & (second_fraction <= 1.0)
        ):
            return False

        def point_segment_distance(
            point_x,
            point_y,
            start_x,
            start_y,
            end_x,
            end_y,
        ):
            vector_x = end_x - start_x
            vector_y = end_y - start_y
            length_sq = vector_x * vector_x + vector_y * vector_y
            projection = np.divide(
                (point_x - start_x) * vector_x
                + (point_y - start_y) * vector_y,
                length_sq,
                out=np.zeros_like(length_sq),
                where=length_sq > 1e-18,
            )
            projection = np.clip(projection, 0.0, 1.0)
            return np.hypot(
                point_x - (start_x + projection * vector_x),
                point_y - (start_y + projection * vector_y),
            )

        distances = np.minimum.reduce(
            (
                point_segment_distance(
                    first[:, 0],
                    first[:, 1],
                    second[:, 0],
                    second[:, 1],
                    second[:, 2],
                    second[:, 3],
                ),
                point_segment_distance(
                    first[:, 2],
                    first[:, 3],
                    second[:, 0],
                    second[:, 1],
                    second[:, 2],
                    second[:, 3],
                ),
                point_segment_distance(
                    second[:, 0],
                    second[:, 1],
                    first[:, 0],
                    first[:, 1],
                    first[:, 2],
                    first[:, 3],
                ),
                point_segment_distance(
                    second[:, 2],
                    second[:, 3],
                    first[:, 0],
                    first[:, 1],
                    first[:, 2],
                    first[:, 3],
                ),
            )
        )
        return bool(np.all(distances >= minimum - 1e-9))
    second_index = 0
    for first_a, first_b in first_segments:
        first_min_x = min(first_a[0], first_b[0])
        first_max_x = max(first_a[0], first_b[0])
        while (
            second_index < len(second_segments)
            and max(
                second_segments[second_index][0][0],
                second_segments[second_index][1][0],
            )
            < first_min_x - minimum
        ):
            second_index += 1
        check_index = second_index
        while check_index < len(second_segments):
            second_a, second_b = second_segments[check_index]
            second_min_x = min(second_a[0], second_b[0])
            second_max_x = max(second_a[0], second_b[0])
            if second_min_x > first_max_x + minimum:
                break
            if (
                _segment_distance(first_a, first_b, second_a, second_b)
                < minimum - 1e-9
            ):
                return False
            check_index += 1
    return True


def _upper_polyline_stays_above(lower_segments, upper_segments, tolerance=1e-9):
    """Allow contact while rejecting an order reversal between x-monotone rows."""
    if not lower_segments or not upper_segments:
        return True
    lower = np.asarray(
        lower_segments,
        dtype=np.float64,
    ).reshape(-1, 4)
    upper = np.asarray(
        upper_segments,
        dtype=np.float64,
    ).reshape(-1, 4)
    lower_min_x = np.minimum(lower[:, 0], lower[:, 2])
    lower_max_x = np.maximum(lower[:, 0], lower[:, 2])
    upper_min_x = np.minimum(upper[:, 0], upper[:, 2])
    upper_max_x = np.maximum(upper[:, 0], upper[:, 2])
    overlap_start = np.maximum(
        lower_min_x[:, None],
        upper_min_x[None, :],
    )
    overlap_end = np.minimum(
        lower_max_x[:, None],
        upper_max_x[None, :],
    )
    lower_index, upper_index = np.nonzero(
        overlap_start <= overlap_end + tolerance
    )
    if not len(lower_index):
        return True
    lower = lower[lower_index]
    upper = upper[upper_index]
    overlap_start = overlap_start[lower_index, upper_index]
    overlap_end = overlap_end[lower_index, upper_index]

    def interpolated_y(segment, sample_x):
        delta_x = segment[:, 2] - segment[:, 0]
        fraction = np.divide(
            sample_x - segment[:, 0],
            delta_x,
            out=np.zeros_like(delta_x),
            where=np.abs(delta_x) > 1e-12,
        )
        fraction = np.clip(fraction, 0.0, 1.0)
        return segment[:, 1] + fraction * (segment[:, 3] - segment[:, 1])

    gap_start = (
        interpolated_y(lower, overlap_start)
        - interpolated_y(upper, overlap_start)
    )
    gap_end = (
        interpolated_y(lower, overlap_end)
        - interpolated_y(upper, overlap_end)
    )
    return bool(
        np.all(gap_start >= -tolerance)
        and np.all(gap_end >= -tolerance)
    )


def _visible_row_geometry(positions, trim_endpoints):
    """Return visible row segments and bounds for pairwise ordering checks."""
    result = []
    for row_index, row in enumerate(positions):
        segments = _polyline_segments(row)
        if not segments:
            continue
        if trim_endpoints and len(segments) > 2:
            segments = _interior_run_segments(
                row,
                WAVE_FIDELITY_CLEARANCE_BOUNDARY_TRIM_SEGMENTS,
            )
        if not segments:
            continue
        x_values = [
            point[0] for segment in segments for point in segment
        ]
        y_values = [
            point[1] for segment in segments for point in segment
        ]
        result.append(
            (
                row_index,
                segments,
                min(x_values),
                max(x_values),
                min(y_values),
                max(y_values),
            )
        )
    return result


def _row_boxes_can_conflict(first, second, minimum_clearance):
    """Return whether two ordered row bounds can touch or overlap."""
    upper_min_x, upper_max_x, _upper_min_y, upper_max_y = first[2:]
    lower_min_x, lower_max_x, lower_min_y, _lower_max_y = second[2:]
    if (
        lower_max_x < upper_min_x - minimum_clearance
        or lower_min_x > upper_max_x + minimum_clearance
    ):
        return False
    return lower_min_y < upper_max_y + minimum_clearance - 1e-9


def _ordered_rows_are_clear(
    upper_segments,
    lower_segments,
    minimum_clearance,
):
    if minimum_clearance <= 1e-9:
        return _upper_polyline_stays_above(
            lower_segments,
            upper_segments,
        )
    return _polyline_pair_is_clear(
        upper_segments,
        lower_segments,
        minimum_clearance,
    )


def _wave_clearance_ok(
    positions,
    spacing,
    minimum_clearance_mm=0.0,
    trim_endpoints=False,
):
    """Check every visible row pair that can touch or cross."""
    minimum_clearance = max(0.0, float(minimum_clearance_mm))
    visible_rows = _visible_row_geometry(positions, trim_endpoints)
    for visible_index, upper in enumerate(visible_rows):
        for lower in visible_rows[visible_index + 1:]:
            if not _row_boxes_can_conflict(
                upper,
                lower,
                minimum_clearance,
            ):
                continue
            if not _ordered_rows_are_clear(
                upper[1],
                lower[1],
                minimum_clearance,
            ):
                return False
    return True


def _wave_clearance_conflict_rows(
    positions,
    minimum_clearance_mm=0.0,
    trim_endpoints=False,
):
    """Return rows participating in the first failed adjacent-row clearances."""
    minimum_clearance = max(0.0, float(minimum_clearance_mm))
    visible_rows = _visible_row_geometry(positions, trim_endpoints)
    conflicts = set()
    for visible_index, upper in enumerate(visible_rows):
        for lower in visible_rows[visible_index + 1:]:
            if not _row_boxes_can_conflict(
                upper,
                lower,
                minimum_clearance,
            ):
                continue
            if not _ordered_rows_are_clear(
                upper[1],
                lower[1],
                minimum_clearance,
            ):
                conflicts.update((upper[0], lower[0]))
    return conflicts


def _wave_clearance_conflict_columns(
    positions,
    baselines,
    minimum_clearance_mm,
):
    """Return same-column row conflicts for local amplitude damping.

    A phase difference between otherwise ordered rows first shows up as a
    reduced vertical gap at some along-row samples. Damping the complete row
    for one local encounter removes the tonal waveform everywhere. Prefer
    damping the row with the smaller current displacement; the larger
    dark-tone crest is the one that carries the visible waveform. The exact
    segment audit still remains authoritative; this map identifies a much
    smaller neighbourhood for the first correction pass.
    """
    minimum_clearance = max(0.0, float(minimum_clearance_mm))
    visible = [
        (row_index, row)
        for row_index, row in enumerate(positions)
        if any(point is not None for point in row)
    ]
    conflicts = {}
    for (upper_index, upper), (lower_index, lower) in zip(
        visible,
        visible[1:],
    ):
        upper_y = np.asarray(
            [
                point[1] if point is not None else np.nan
                for point in upper
            ],
            dtype=np.float64,
        )
        lower_y = np.asarray(
            [
                point[1] if point is not None else np.nan
                for point in lower
            ],
            dtype=np.float64,
        )
        conflict_indexes = np.flatnonzero(
            np.isfinite(upper_y)
            & np.isfinite(lower_y)
            & (
                lower_y - upper_y
                < minimum_clearance - 1e-9
            )
        )
        if not len(conflict_indexes):
            continue
        upper_offsets = np.abs(
            upper_y[conflict_indexes]
            - float(baselines[upper_index])
        )
        lower_offsets = np.abs(
            lower_y[conflict_indexes]
            - float(baselines[lower_index])
        )
        smaller_is_upper = upper_offsets <= lower_offsets
        for conflict_position, x_index in enumerate(conflict_indexes):
            smaller_index = (
                upper_index
                if smaller_is_upper[conflict_position]
                else lower_index
            )
            larger_index = (
                lower_index
                if smaller_index == upper_index
                else upper_index
            )
            for row_index, factor in (
                (smaller_index, 0.65),
                (larger_index, 0.90),
            ):
                row_conflicts = conflicts.setdefault(
                    row_index,
                    {},
                )
                row_conflicts[int(x_index)] = min(
                    factor,
                    row_conflicts.get(int(x_index), 1.0),
                )
    return conflicts


def _smooth_tone_row(values, radius):
    """Return a horizontal box-smoothed tone row without per-pixel ripples."""
    if radius <= 0 or len(values) < 3:
        return list(values)
    prefix = [0.0]
    for value in values:
        prefix.append(prefix[-1] + float(value))
    smoothed = []
    last = len(values) - 1
    for index in range(len(values)):
        low = max(0, index - radius)
        high = min(last, index + radius)
        smoothed.append(
            (prefix[high + 1] - prefix[low]) / max(high - low + 1, 1)
        )
    return smoothed


def _smooth_tone_rows(rows, along_radius, row_window):
    """Smooth tone spatially in the Wave screen's row frame."""
    if not rows:
        return []
    horizontally_smoothed = [
        _smooth_tone_row(row, along_radius)
        for row in rows
    ]
    window = min(max(1, int(row_window)), len(horizontally_smoothed))
    if window <= 1:
        return horizontally_smoothed
    smoothed = []
    for row_index in range(len(horizontally_smoothed)):
        low = min(
            max(0, row_index - window // 2),
            len(horizontally_smoothed) - window,
        )
        high = low + window
        smoothed.append(
            [
                sum(
                    horizontally_smoothed[index][x_index]
                    for index in range(low, high)
                )
                / window
                for x_index in range(len(horizontally_smoothed[row_index]))
            ]
        )
    return smoothed


def _zero_blank_tone_rows(rows, blank_rows):
    """Apply the source-white mask to sampled or smoothed tone rows."""
    if not blank_rows:
        return rows
    return [
        [
            0.0 if blank_rows[row_index][x_index] >= 0.5 else value
            for x_index, value in enumerate(row)
        ]
        for row_index, row in enumerate(rows)
    ]


def _directional_tone_contrast(rows):
    """Return an edge envelope from immediate along-row tone differences.

    Absolute, smoothed tone supplies the base wave depth and row density. This
    unsmoothed contrast envelope adds a matching local spike, so narrow image
    detail remains visible without making the entire waveform depend on edges.
    """
    contrast_rows = []
    for row in rows:
        if not row:
            contrast_rows.append([])
            continue
        contrast = [0.0] * len(row)
        for index, value in enumerate(row):
            differences = []
            if index:
                differences.append(abs(float(value) - float(row[index - 1])))
            if index + 1 < len(row):
                differences.append(abs(float(value) - float(row[index + 1])))
            if differences:
                contrast[index] = min(1.0, max(differences))
        contrast_rows.append(contrast)
    return contrast_rows


def _windowed_tone_contrast(
    rows,
    x_values,
    row_ys,
    min_x,
    max_x,
    ca,
    sa,
    source_step_mm,
    sampler,
):
    """Find immediate light/dark differences around each output sample.

    Sampling one source pixel to either side catches a one-pixel line even
    when its centre falls between the Wave carrier's normal output samples.
    The small dead band discards compression or paper-texture noise without
    smoothing the remaining edge response.
    """
    source_step = max(0.0, float(source_step_mm or 0.0))
    if source_step <= 1e-9:
        return _directional_tone_contrast(rows)
    contrast_rows = []
    for row_index, y in enumerate(row_ys):
        contrast = []
        for x_index, x in enumerate(x_values):
            center = float(rows[row_index][x_index])
            left_x = max(min_x, x - source_step)
            right_x = min(max_x, x + source_step)
            left = float(
                sampler(
                    left_x * ca - y * sa,
                    left_x * sa + y * ca,
                )
            )
            right = float(
                sampler(
                    right_x * ca - y * sa,
                    right_x * sa + y * ca,
                )
            )
            difference = max(center, left, right) - min(
                center,
                left,
                right,
            )
            contrast.append(
                max(
                    0.0,
                    difference
                    - WAVE_FIDELITY_CONTRAST_EDGE_THRESHOLD,
                )
                / (1.0 - WAVE_FIDELITY_CONTRAST_EDGE_THRESHOLD)
            )
        contrast_rows.append(contrast)
    return contrast_rows


def _bound_fixed_baseline_amplitudes(
    amplitudes,
    maximum_step,
):
    """Keep the fixed-baseline amplitude field within a row-gap budget.

    Limiting the amplitude difference between consecutive rows preserves local
    tonal contrast while bounding their relative motion. This remains useful
    when each row has its own tone-driven phase: the exact segment-distance
    check then handles the phase-dependent part of the clearance. The forward
    and backward passes construct the lowest amplitude field that is both at
    least the tone-driven request and satisfies that bound. The coverage mask
    still decides whether a row emits a mark; this envelope only controls the
    relative motion of rows that do appear there.
    """
    maximum_step = max(0.0, float(maximum_step))
    bounded = [0.0] * len(amplitudes)
    for row_index, amplitude in enumerate(amplitudes):
        bounded[row_index] = max(0.0, float(amplitude))
    for row_index in range(1, len(bounded)):
        bounded[row_index] = max(
            bounded[row_index],
            bounded[row_index - 1] - maximum_step,
        )
    for row_index in range(len(bounded) - 2, -1, -1):
        bounded[row_index] = max(
            bounded[row_index],
            bounded[row_index + 1] - maximum_step,
        )
    return bounded


def _bound_visible_fixed_baseline_amplitudes(
    amplitudes,
    visible,
    spacing,
    clearance,
):
    """Bound amplitude changes across the rows a fidelity grid actually emits.

    Tone-density gating can remove whole candidate rows. The remaining rows are
    still on the original integer baseline lattice, so a gap of two or more
    pitches leaves proportionally more room for their shared-phase amplitudes
    to differ. This keeps the tone-driven depth that the skip created instead
    of applying the one-pitch envelope as if every intermediate row existed.
    """
    spacing = max(0.0, float(spacing))
    clearance = max(0.0, float(clearance))
    bounded = [0.0] * len(amplitudes)
    active = [
        index
        for index, is_visible in enumerate(visible)
        if is_visible
    ]
    for index in active:
        bounded[index] = max(0.0, float(amplitudes[index]))

    def enforce(forward):
        indexes = active if forward else reversed(active)
        previous = None
        for index in indexes:
            if previous is not None:
                row_gap = abs(index - previous)
                maximum_step = max(
                    0.0,
                    row_gap * spacing - clearance,
                )
                if forward:
                    bounded[index] = max(
                        bounded[index],
                        bounded[previous] - maximum_step,
                    )
                else:
                    bounded[index] = max(
                        bounded[index],
                        bounded[previous] - maximum_step,
                    )
            previous = index

    enforce(forward=True)
    enforce(forward=False)
    return bounded


def _ordered_cell_threshold(seed, row_index, cell_index):
    """Return a stable ordered threshold for one Wave density cell.

    Mixing independent row and along-row cell coordinates extends the existing
    low-discrepancy row dithering into two dimensions. Every cell is complete
    rather than sampled per raster pixel, so a light field can turn whole
    coarse strokes on and off without producing one-sample dashes.
    """
    value = (
        (int(row_index) * 0x9E3779B1)
        ^ (int(cell_index) * 0x85EBCA77)
        ^ (int(seed) * 0xC2B2AE3D)
    ) & 0xFFFFFFFF
    reversed_value = 0
    for _bit in range(32):
        reversed_value = (reversed_value << 1) | (value & 1)
        value >>= 1
    return (reversed_value + 0.5) / 4294967296.0


def _fidelity_density_probability(scene_tone, density_gain):
    """Lift a shared scene-darkness probability without flattening its range.

    A direct multiplier makes every nonzero cell visible once it reaches the
    ink floor. The square-root gain curve instead keeps light and dark scene
    cells ordered: ``100 %`` is linear, values above it lift middle tones
    toward one, and values below it open the screen more aggressively.
    """
    tone = max(0.0, min(1.0, float(scene_tone)))
    gain = max(0.1, float(density_gain))
    probability = tone ** (1.0 / math.sqrt(gain))
    if gain <= 1.0:
        return probability
    # High density should preferentially fill shadows. Keep mid-grey fixed,
    # expand around it, then smooth the shoulders so highlights stay sparse.
    contrast = 1.0 + 0.75 * (gain - 1.0)
    shaped = max(
        0.0,
        min(1.0, 0.5 + (probability - 0.5) * contrast),
    )
    return min(
        WAVE_FIDELITY_MAX_DENSITY,
        shaped * shaped * (3.0 - 2.0 * shaped),
    )


def _fidelity_channel_duty_scale(scene_probability, coverage_probability):
    """Preserve per-ink quantity when a weak plate trails the scene gate."""
    scene_probability = max(0.0, min(1.0, float(scene_probability)))
    coverage_probability = max(0.0, min(1.0, float(coverage_probability)))
    if scene_probability <= 1e-9:
        return 1.0
    duty_ratio = coverage_probability / scene_probability
    return min(
        1.0,
        duty_ratio / WAVE_FIDELITY_CHANNEL_DUTY_FULL_RATIO,
    )


def _ordered_density_thresholds(seed, row_index, cell_count):
    """Build a smooth deterministic threshold field along one Wave row.

    Independent cell thresholds match local tone but break every coarse cell
    into a separate pen-down mark. Smoothing the ordered field before
    normalizing it keeps several adjacent cells on the same side of the
    cutoff, so the density dither forms strokes rather than a cell checkerboard.
    """
    if cell_count <= 0:
        return []
    thresholds = [
        _ordered_cell_threshold(seed, row_index, cell_index)
        for cell_index in range(cell_count)
    ]
    smoothed = _smooth_tone_row(
        thresholds,
        min(WAVE_FIDELITY_CELL_SMOOTHING_CELLS, max(0, (cell_count - 1) // 2)),
    )
    low = min(smoothed)
    high = max(smoothed)
    if high - low <= 1e-12:
        return thresholds
    return [
        (value - low) / (high - low)
        for value in smoothed
    ]


def _fill_short_density_gaps(
    visible_cells,
    cell_coverage,
    minimum_coverage=INK_FLOOR,
    bridge_cells=1,
):
    """Close short hidden gaps between visible tone cells in one row.

    A cell-scale ordered threshold can leave one isolated hidden cell between
    two inked runs. Closing only that bounded gap keeps the nominal coarse
    threshold while preventing a one-cell checkerboard from turning into
    separate pen-down strokes.
    """
    if len(visible_cells) < 3 or bridge_cells <= 0:
        return visible_cells
    visible = list(visible_cells)
    index = 0
    while index < len(visible):
        if visible[index]:
            index += 1
            continue
        gap_start = index
        while index < len(visible) and not visible[index]:
            index += 1
        gap_end = index
        if (
            gap_start > 0
            and gap_end < len(visible)
            and visible[gap_start - 1]
            and visible[gap_end]
            and gap_end - gap_start <= int(bridge_cells)
            and sum(cell_coverage[gap_start:gap_end])
            / max(gap_end - gap_start, 1)
            >= max(INK_FLOOR, float(minimum_coverage))
        ):
            visible[gap_start:gap_end] = [True] * (gap_end - gap_start)
    return visible


def _clearance_limited_wave_amplitude(
    requested_amplitude,
    spacing,
    clearance,
    maximum_amplitude_difference,
    maximum_phase_slope,
):
    """Limit a carrier so its steep flanks stay outside the pen gap.

    Equal fixed-baseline rows are parallel curves. At phase zero their
    perpendicular separation is smaller than their vertical separation, while
    at a crest or trough the slope is zero and the full amplitude difference
    controls the gap. Sampling both terms together avoids treating the pen
    envelope as a purely vertical budget.
    """
    requested = max(0.0, float(requested_amplitude))
    spacing = max(0.0, float(spacing))
    clearance = max(0.0, float(clearance))
    difference = max(0.0, float(maximum_amplitude_difference))
    phase_slope = max(0.0, float(maximum_phase_slope))
    if requested <= 1e-12 or spacing <= clearance:
        return 0.0 if spacing <= clearance else requested

    def is_clear(amplitude):
        for sample in range(64):
            phase = math.pi * sample / 63.0
            vertical = spacing - difference * abs(math.sin(phase))
            tangent = amplitude * phase_slope * abs(math.cos(phase))
            if vertical / math.sqrt(1.0 + tangent * tangent) < clearance:
                return False
        return True

    if is_clear(requested):
        return requested
    low = 0.0
    high = requested
    for _iteration in range(28):
        middle = 0.5 * (low + high)
        if is_clear(middle):
            low = middle
        else:
            high = middle
    return low


def _visible_depth_anchor(smoothed_tone, coverage_rows):
    """Median depth value over the samples an ink actually draws.

    The depth-intensity curve must be centered on the ink's own visible
    mid-tone. A fixed 0.5 anchor pushes every below-mid value toward zero as
    intensity rises, which collapses a dark ink (for example black after
    gray-component replacement) onto a straight baseline even though its
    relative light/dark structure is real.
    """
    visible = [
        float(value)
        for row_index, row in enumerate(smoothed_tone)
        for value_index, value in enumerate(row)
        if coverage_rows[row_index][value_index] >= INK_FLOOR
    ]
    if not visible:
        return 0.5
    ordered = sorted(visible)
    middle = len(ordered) // 2
    if len(ordered) % 2:
        return ordered[middle]
    return 0.5 * (ordered[middle - 1] + ordered[middle])


def _wave_rows(
    darkness,
    bounds,
    angle_deg,
    spacing,
    amplitude_scale,
    min_length_mm=0.8,
    cancel_check=None,
    path_tolerance_mm=0.05,
    depth_darkness=None,
    blank_darkness=None,
    equal_spacing=False,
    per_row_tone_spacing=False,
    zero_anchored_depth=False,
    fixed_baseline_depth=False,
    minimum_clearance_mm=0.0,
    wave_frequency_variation=0.0,
    wave_period_pitches=DEFAULT_WAVE_PERIOD_PITCHES,
    wave_period_variation=DEFAULT_WAVE_PERIOD_VARIATION,
    wave_depth_intensity=DEFAULT_WAVE_DEPTH_INTENSITY,
    fidelity_density_gain=DEFAULT_WAVE_FIDELITY_DENSITY_GAIN,
    seed=0,
    fidelity_row_density=False,
    row_pen_diameter_mm=None,
    fidelity_cell_pitches=WAVE_FIDELITY_CELL_PITCHES,
    contrast_source_step_mm=None,
):
    """Sine rows with tone-driven depth and a safety envelope.

    Local tone still masks each mark to the image. A locally smoothed two-axis
    tone field also varies wave shape without turning image texture into a
    second high-frequency wave. The phase-locked depth mode
    keeps one phase carrier across all rows and varies only their amplitude
    from scene depth. The equidistant mode translates one common waveform with
    no row-specific movement while its shared tone field integrates a local
    period and normalized amplitude. The fixed-baseline mode keeps the equal
    row
    lattice, uses the darkest local value in the supplied depth field to set a
    per-plate carrier rate, and adds a bounded row-local phase warp. That depth
    drives each row's amplitude, so dark fields receive denser, taller waves
    while light fields flatten. All modes use the final shortest-segment check
    to preserve the configured pen envelope, with fixed rows damping only
    local conflict neighbourhoods first.

    The fidelity variant keeps that same baseline lattice but applies a stable
    ordered threshold field over coarse along-row cells. Shared scene darkness
    controls whether each cell contributes a row, while the ink's separated
    coverage remains the draw mask. Sparse, light cells therefore skip whole
    short runs instead of paying the continuous-line coverage floor everywhere,
    while dark cells keep the carrier continuous. ``fidelity_density_gain``
    lifts that scene-tone probability while preserving its local order.
    Its amplitude follows absolute smoothed scene luminance, with unsmoothed
    immediate along-row contrast added as a local spike. A uniformly dark area
    therefore retains broad waves, while source white has no amplitude. The
    threshold is keyed only by seed, row index, and cell index; it does not
    use random state. The separate carrier phase remains deterministic and
    gives adjacent rows a tone-driven alternating winding.
    """
    min_x, max_x, min_y, max_y, ca, sa = _local_frame(bounds, angle_deg)
    spacing = max(0.2, float(spacing))
    amplitude_scale = max(0.05, float(amplitude_scale))
    tight_fidelity_lattice = (
        fidelity_row_density
        and spacing - max(0.0, float(minimum_clearance_mm))
        <= WAVE_FIDELITY_TIGHT_LATTICE_GAP_MM
    )
    if zero_anchored_depth:
        # Adjacent row bands meet, but cannot overlap, at half the pitch. This
        # keeps nearest-neighbour checking local to consecutive rows.
        amplitude_scale = min(1.0, amplitude_scale)
    amplitude_max = spacing * 0.5 * amplitude_scale
    if fixed_baseline_depth:
        clearance = max(0.0, float(minimum_clearance_mm))
        if clearance > spacing + 1e-9:
            raise ValueError(
                "Wave screen cannot keep adjacent pen strokes apart: "
                "the effective pitch is smaller than the pen width plus "
                "edge gap."
            )
    wavelength = (
        spacing * max(0.5, float(wave_period_pitches))
        if equal_spacing or fixed_baseline_depth
        else spacing * 2.0
    )
    frequency_variation = max(
        0.0, min(0.45, float(wave_frequency_variation))
    )
    period_variation = max(
        0.0,
        float(wave_period_variation),
    )
    max_frequency_scale = (
        1.0
        + (
            frequency_variation
            if equal_spacing or fixed_baseline_depth
            else 0.0
        )
        + (
            WAVE_FIXED_FREQUENCY_TONE_GAIN * 0.5
            if fixed_baseline_depth and wave_period_variation <= 0.0
            else period_variation * 0.5
            if fixed_baseline_depth
            else period_variation * 0.5
            if equal_spacing
            else 0.0
        )
    )
    if fixed_baseline_depth:
        # Keep crest height proportional to wavelength so a long period still
        # reads as a wave instead of a near-straight line. Cap at one row
        # pitch so the fixed baselines stay legible. The row-local phase path
        # applies a separate arbitrary-phase amplitude budget below.
        wave_amplitude = (
            min(spacing, wavelength * WAVE_AMPLITUDE_FRACTION)
            * amplitude_scale
        )
        base_wavenumber = 2.0 * math.pi / wavelength
    else:
        wave_amplitude = amplitude_max
        base_wavenumber = math.pi / spacing
    # A piecewise-linear sine turns into visible facets when its samples are
    # too far apart. Bound the sagitta against the configured path budget:
    # max|y''| for amplitude * sin(k*x) is amplitude * k^2, and a chord of
    # length h has about h^2/8 times that curvature as its midpoint error.
    curvature = wave_amplitude * (base_wavenumber * max_frequency_scale) ** 2
    tolerance_step = math.sqrt(
        8.0 * max(0.001, float(path_tolerance_mm)) / curvature
    )
    sample_step = max(
        0.05,
        min(spacing * 0.25, 0.8, tolerance_step),
    )
    row_ys = []
    y = min_y + spacing * 0.5
    while y <= max_y:
        row_ys.append(y)
        y += spacing

    x_values = []
    x = min_x
    while x <= max_x:
        x_values.append(x)
        x += sample_step

    base_phases = [
        2.0 * math.pi * (x - min_x) / wavelength for x in x_values
    ]
    wave_phases = base_phases
    if (
        equal_spacing
        and not per_row_tone_spacing
        and frequency_variation > 1e-9
        and len(x_values) > 1
    ):
        span = max(max_x - min_x, wavelength)
        long_period = max(wavelength * 7.0, span * 0.73)
        short_period = max(wavelength * 2.2, span * 0.29)
        phase_offset = (
            2.0
            * math.pi
            * ((int(seed) * 0.6180339887498949) % 1.0)
        )
        short_phase_offset = (
            2.0
            * math.pi
            * ((int(seed) * 0.4142135623730950 + 0.31) % 1.0)
        )
        frequency_scales = [
            1.0
            + frequency_variation
            * (
                0.67
                * math.sin(
                    2.0
                    * math.pi
                    * (x - min_x)
                    / long_period
                    + phase_offset
                )
                + 0.33
                * math.sin(
                    2.0
                    * math.pi
                    * (x - min_x)
                    / short_period
                    + short_phase_offset
                )
            )
            for x in x_values
        ]
        radians_per_mm = 2.0 * math.pi / wavelength
        wave_phases = [0.0]
        for index in range(1, len(x_values)):
            delta_x = x_values[index] - x_values[index - 1]
            mean_frequency_scale = 0.5 * (
                frequency_scales[index - 1] + frequency_scales[index]
            )
            wave_phases.append(
                wave_phases[-1]
                + radians_per_mm * mean_frequency_scale * delta_x
            )

    tone_rows = []
    depth_rows = []
    blank_rows = []
    for y in row_ys:
        check_cancelled(cancel_check)
        tone_rows.append(
            [
                darkness(x * ca - y * sa, x * sa + y * ca)
                for x in x_values
            ]
        )
        if depth_darkness is not None:
            depth_rows.append(
                [
                    depth_darkness(x * ca - y * sa, x * sa + y * ca)
                    for x in x_values
                ]
            )
        if blank_darkness is not None:
            blank_rows.append(
                [
                    blank_darkness(x * ca - y * sa, x * sa + y * ca)
                    for x in x_values
                ]
            )
    if depth_darkness is None:
        depth_rows = tone_rows
    coverage_rows = tone_rows
    if fixed_baseline_depth and len(x_values) > 2:
        contrast_rows = (
            _windowed_tone_contrast(
                depth_rows,
                x_values,
                row_ys,
                min_x,
                max_x,
                ca,
                sa,
                contrast_source_step_mm,
                depth_darkness if depth_darkness is not None else darkness,
            )
            if fidelity_row_density
            else None
        )
        depth_span_samples = max(
            1,
            int(
                round(
                    WAVE_DEPTH_ALONG_SMOOTHING_PITCHES
                    * spacing
                    / max(sample_step, 1e-9)
                )
            ),
        )
        coverage_span_samples = max(
            1,
            int(
                round(
                    WAVE_COVERAGE_ALONG_SMOOTHING_PITCHES
                    * spacing
                    / max(sample_step, 1e-9)
                )
            ),
        )
        coverage_rows = _smooth_tone_rows(
            tone_rows,
            max(0, coverage_span_samples // 2),
            WAVE_COVERAGE_ROW_WINDOW,
        )
        coverage_rows = _zero_blank_tone_rows(
            coverage_rows,
            blank_rows,
        )
        quantity_rows = _zero_blank_tone_rows(tone_rows, blank_rows)
        smoothed_tone = _smooth_tone_rows(
            depth_rows,
            max(0, depth_span_samples // 2),
            WAVE_DEPTH_ROW_WINDOW,
        )
    else:
        contrast_rows = None
        quantity_rows = tone_rows
        smoothed_tone = _smooth_tone_rows(
            depth_rows,
            0,
            WAVE_DEPTH_ROW_WINDOW,
        )
    smoothed_absolute_tone = [list(row) for row in smoothed_tone]
    density_tone = smoothed_absolute_tone
    if fidelity_row_density:
        visible_density_tone = [
            smoothed_absolute_tone[row_index][x_index]
            for row_index in range(len(row_ys))
            for x_index in range(len(x_values))
            if coverage_rows[row_index][x_index] >= INK_FLOOR
        ]
        if visible_density_tone:
            low_tone, high_tone = np.percentile(
                np.asarray(visible_density_tone, dtype=np.float32),
                [5.0, 95.0],
            )
            tone_span = float(high_tone) - float(low_tone)
            if tone_span > 1e-3:
                density_tone = [
                    [
                        max(
                            0.0,
                            min(1.0, (value - low_tone) / tone_span),
                        )
                        for value in row
                    ]
                    for row in smoothed_absolute_tone
                ]
    depth_intensity = max(0.0, float(wave_depth_intensity))
    if depth_intensity <= 1e-9:
        smoothed_tone = [
            [0.0] * len(row)
            for row in smoothed_tone
        ]
    elif abs(depth_intensity - 1.0) > 1e-9:
        anchor = _visible_depth_anchor(smoothed_tone, coverage_rows)
        shaped = []
        for row in smoothed_tone:
            shaped_row = []
            for value in row:
                value = max(0.0, min(1.0, float(value)))
                if depth_intensity < 1.0:
                    shaped_row.append(
                        anchor + (value - anchor) * depth_intensity
                    )
                    continue
                band = max(0.08, 0.5 / depth_intensity)
                normalized = max(
                    0.0,
                    min(
                        1.0,
                        0.5 + (value - anchor) / (2.0 * band),
                    ),
                )
                smooth = normalized * normalized * (
                    3.0 - 2.0 * normalized
                )
                linear = max(
                    0.0,
                    min(
                        1.0,
                        anchor + (value - anchor) * depth_intensity,
                    ),
                )
                weight = min(1.0, depth_intensity - 1.0)
                shaped_row.append(
                    linear * (1.0 - weight) + smooth * weight
                )
            shaped.append(shaped_row)
        smoothed_tone = shaped
    shared_tone = [
        sum(row[x_index] for row in smoothed_tone)
        / max(len(smoothed_tone), 1)
        for x_index in range(len(x_values))
    ]
    per_row_equal_tone = (
        equal_spacing
        and per_row_tone_spacing
        and period_variation > 1e-9
        and len(x_values) > 1
    )
    equal_amplitude_tone_rows = [
        list(row)
        for row in smoothed_tone
    ]
    row_wave_phases = None
    if per_row_equal_tone:
        visible_shared_tone = [
            smoothed_tone[row_index][x_index]
            for row_index in range(len(row_ys))
            for x_index in range(len(x_values))
            if coverage_rows[row_index][x_index] >= INK_FLOOR
        ]
        if visible_shared_tone:
            low_tone, high_tone = np.percentile(
                np.asarray(visible_shared_tone, dtype=np.float32),
                [5.0, 95.0],
            )
            tone_span = float(high_tone) - float(low_tone)
            if tone_span > 1e-3:
                equal_amplitude_tone_rows = [
                    [
                        0.10
                        + 0.90
                        * max(
                            0.0,
                            min(
                                1.0,
                                (value - low_tone) / tone_span,
                            ),
                        )
                        for value in row
                    ]
                    for row in smoothed_tone
                ]
        span = max(max_x - min_x, wavelength)
        long_period = max(wavelength * 7.0, span * 0.73)
        short_period = max(wavelength * 2.2, span * 0.29)
        phase_offset = (
            2.0
            * math.pi
            * ((int(seed) * 0.6180339887498949) % 1.0)
        )
        short_phase_offset = (
            2.0
            * math.pi
            * ((int(seed) * 0.4142135623730950 + 0.31) % 1.0)
        )
        radians_per_mm = 2.0 * math.pi / wavelength
        row_wave_phases = []
        for tone_row in equal_amplitude_tone_rows:
            phases = [phase_offset]
            for x_index in range(1, len(x_values)):
                delta_x = x_values[x_index] - x_values[x_index - 1]
                frequency_scales = []
                for index in (x_index - 1, x_index):
                    x = x_values[index]
                    common_variation = (
                        frequency_variation
                        * (
                            0.67
                            * math.sin(
                                2.0
                                * math.pi
                                * (x - min_x)
                                / long_period
                                + phase_offset
                            )
                            + 0.33
                            * math.sin(
                                2.0
                                * math.pi
                                * (x - min_x)
                                / short_period
                                + short_phase_offset
                            )
                        )
                        if frequency_variation > 1e-9
                        else 0.0
                    )
                    frequency_scales.append(
                        max(
                            0.5,
                            1.0
                            + common_variation
                            + period_variation
                            * (tone_row[index] - 0.5),
                        )
                    )
                phases.append(
                    phases[-1]
                    + radians_per_mm
                    * sum(frequency_scales)
                    * 0.5
                    * delta_x
                )
            row_wave_phases.append(phases)
    fixed_phase_tone = (
        [
            max(row[x_index] for row in smoothed_tone)
            for x_index in range(len(x_values))
        ]
        if fixed_baseline_depth and smoothed_tone
        else shared_tone
    )
    amplitude_tone = smoothed_tone
    if contrast_rows is not None:
        contrast_gain = (
            max(0.0, float(depth_intensity))
            * WAVE_FIDELITY_CONTRAST_GAIN
        )
        absolute_amplitude_exponent = (
            1.0 / depth_intensity
            if depth_intensity > 1.0
            else 1.0
        )
        amplitude_tone = [
            [
                min(
                    1.0,
                    max(
                        min(
                            1.0,
                            (
                                smoothed_absolute_tone[row_index][
                                    value_index
                                ]
                                ** absolute_amplitude_exponent
                            )
                            * min(1.0, depth_intensity),
                        ),
                        value * contrast_gain,
                    ),
                )
                for value_index, value in enumerate(row)
            ]
            for row_index, row in enumerate(contrast_rows)
        ]
    density_visible = [
        [True] * len(x_values)
        for _row_index in range(len(row_ys))
    ]
    if fidelity_row_density:
        density_gain = max(0.1, float(fidelity_density_gain))
        pen_diameter = (
            max(0.0, float(row_pen_diameter_mm))
            if row_pen_diameter_mm is not None
            else max(
                0.0,
                float(minimum_clearance_mm) - WAVE_MIN_EDGE_GAP_MM,
            )
        )
        # One selected row adds about pen-width / pitch coverage. Dividing
        # the requested local ink by that floor makes the row-selection
        # probability approximate the separated channel coverage, while dark
        # cells still retain every row.
        line_coverage = max(
            0.02,
            min(
                1.0,
                WAVE_FIDELITY_LINE_COVERAGE_SCALE
                * pen_diameter
                / spacing,
            ),
        )
        cell_width = max(
            WAVE_FIDELITY_MIN_CELL_MM,
            min(
                WAVE_FIDELITY_MAX_CELL_MM,
                spacing * max(0.01, float(fidelity_cell_pitches)),
            ),
        )
        cell_indexes = [int((x - min_x) / cell_width) for x in x_values]
        cell_count = max(cell_indexes, default=-1) + 1
        contrast_rows_by_cell = {}
        for row_index, row in enumerate(contrast_rows or []):
            for value_index, cell_index in enumerate(cell_indexes):
                contrast_rows_by_cell.setdefault(cell_index, {}).setdefault(
                    row_index,
                    [],
                ).append(row[value_index])
        contrast_cells = {}
        if not tight_fidelity_lattice:
            for cell_index, row_samples in contrast_rows_by_cell.items():
                high_rows = [
                    row_index
                    for row_index, samples in row_samples.items()
                    if max(samples, default=0.0)
                    >= WAVE_FIDELITY_CONTRAST_CONTINUITY_THRESHOLD
                ]
                if not high_rows:
                    continue
                selected_rows = list(range(0, len(row_ys), 2))
                for candidate in (
                    cell_index - 1,
                    cell_index,
                    cell_index + 1,
                ):
                    if 0 <= candidate < cell_count:
                        contrast_cells[candidate] = selected_rows
        for row_index in range(len(row_ys)):
            thresholds = _ordered_density_thresholds(
                seed,
                0 if tight_fidelity_lattice else row_index,
                cell_count,
            )
            cell_samples = {}
            scene_cell_samples = {}
            for value_index, cell_index in enumerate(cell_indexes):
                cell_samples.setdefault(cell_index, []).append(
                    quantity_rows[row_index][value_index]
                )
                scene_cell_samples.setdefault(cell_index, []).append(
                    density_tone[row_index][value_index]
                )
            visible_cells = {}
            for cell_index, samples in cell_samples.items():
                scene_samples = scene_cell_samples.get(
                    cell_index,
                    [0.0],
                )
                scene_tone = sum(scene_samples) / len(scene_samples)
                coverage = sum(samples) / len(samples)
                scene_probability = _fidelity_density_probability(
                    scene_tone,
                    density_gain,
                )
                coverage_probability = min(1.0, coverage / line_coverage)
                duty_scale = _fidelity_channel_duty_scale(
                    scene_probability,
                    coverage_probability,
                )
                tone_probability = scene_probability * duty_scale
                visible_cells[cell_index] = (
                    coverage >= INK_FLOOR
                    and thresholds[cell_index] <= tone_probability
                )
            visible_values = _fill_short_density_gaps(
                [
                    visible_cells.get(cell_index, False)
                    for cell_index in range(cell_count)
                ],
                [
                    sum(cell_samples.get(cell_index, [0.0]))
                    / max(len(cell_samples.get(cell_index, [1])), 1)
                    for cell_index in range(cell_count)
                ],
                bridge_cells=WAVE_FIDELITY_BRIDGE_CELLS,
                minimum_coverage=(
                    WAVE_FIDELITY_BRIDGE_MIN_COVERAGE * line_coverage
                ),
            )
            if contrast_cells:
                for cell_index, selected_rows in contrast_cells.items():
                    if row_index in selected_rows:
                        visible_values[cell_index] = True
                    elif any(
                        abs(row_index - selected) <= 1
                        for selected in selected_rows
                    ):
                        visible_values[cell_index] = False
            visible_cells = {
                cell_index: visible_values[cell_index]
                for cell_index in range(cell_count)
            }
            density_visible[row_index] = [
                visible_cells[cell_indexes[x_index]]
                and coverage_rows[row_index][x_index] >= INK_FLOOR
                for x_index in range(len(x_values))
            ]
        coverage_rows = [
            [
                coverage if density_visible[row_index][x_index] else 0.0
                for x_index, coverage in enumerate(coverage_rows[row_index])
            ]
            for row_index in range(len(row_ys))
        ]
    row_clearance_scales = [None] * len(row_ys)

    if equal_spacing:
        if not per_row_equal_tone:
            # Every row receives the same displacement at each x. The vertical
            # distance between all row centre lines is therefore exactly
            # ``spacing``.
            positions = [
                [None] * len(x_values)
                for _row_index in range(len(row_ys))
            ]
            for row_index, y in enumerate(row_ys):
                for x_index, x in enumerate(x_values):
                    if coverage_rows[row_index][x_index] >= INK_FLOOR:
                        offset = (
                            amplitude_max
                            * shared_tone[x_index]
                            * math.sin(wave_phases[x_index])
                        )
                        positions[row_index][x_index] = (x, y + offset)
        else:
            clearance_target = (
                max(0.0, float(minimum_clearance_mm))
                + WAVE_CLEARANCE_SAFETY_MARGIN_MM
            )
            if clearance_target > spacing + 1e-9:
                raise ValueError(
                    "Wave screen cannot keep adjacent pen strokes apart: "
                    "the effective pitch is smaller than the pen width plus "
                    "edge gap."
                )
            per_row_wave_amplitude = min(
                amplitude_max,
                max(0.0, spacing - clearance_target) * 0.48,
            )

            def candidate_positions(row_scales=None):
                if row_scales is None:
                    row_scales = [
                        [1.0] * len(x_values)
                        for _row_index in range(len(row_ys))
                    ]
                elif not row_scales or not isinstance(
                    row_scales[0],
                    (list, tuple, np.ndarray),
                ):
                    row_scales = [
                        [float(row_scales[row_index])]
                        * len(x_values)
                        for row_index in range(len(row_ys))
                    ]
                result = [
                    [None] * len(x_values)
                    for _row_index in range(len(row_ys))
                ]
                for row_index, y in enumerate(row_ys):
                    for x_index, x in enumerate(x_values):
                        if coverage_rows[row_index][x_index] < INK_FLOOR:
                            continue
                        offset = (
                            row_scales[row_index][x_index]
                            * per_row_wave_amplitude
                            * equal_amplitude_tone_rows[row_index][x_index]
                            * math.sin(
                                row_wave_phases[row_index][x_index]
                            )
                        )
                        result[row_index][x_index] = (x, y + offset)
                return result

            row_scales = [
                [1.0] * len(x_values)
                for _row_index in range(len(row_ys))
            ]
            positions = candidate_positions(row_scales)
            for _step in range(16):
                conflicts = _wave_clearance_conflict_rows(
                    positions,
                    clearance_target,
                )
                if not conflicts:
                    break
                local_conflicts = _wave_clearance_conflict_columns(
                    positions,
                    row_ys,
                    clearance_target,
                )
                changed = False
                neighbour_span = max(
                    1,
                    int(round(0.12 / sample_step)),
                )
                for row_index, x_indexes in local_conflicts.items():
                    for x_index, conflict_factor in x_indexes.items():
                        low = max(0, x_index - neighbour_span)
                        high = min(
                            len(x_values),
                            x_index + neighbour_span + 1,
                        )
                        for local_index in range(low, high):
                            if row_scales[row_index][local_index] <= 0.01:
                                continue
                            row_scales[row_index][local_index] *= (
                                conflict_factor
                            )
                            changed = True
                if not changed:
                    for row_index in conflicts:
                        if min(row_scales[row_index]) <= 0.01:
                            continue
                        row_scales[row_index] = [
                            scale * 0.65
                            for scale in row_scales[row_index]
                        ]
                        changed = True
                if not changed:
                    break
                positions = candidate_positions(row_scales)
            if not _wave_clearance_ok(
                positions,
                spacing,
                clearance_target,
            ):
                flat_scales = [0.0] * len(row_ys)
                flat = candidate_positions(flat_scales)
                if not _wave_clearance_ok(
                    flat,
                    spacing,
                    clearance_target,
                ):
                    raise ValueError(
                        "Wave screen cannot keep the fixed baseline rows apart."
                    )
                positions = flat
                row_scales = flat_scales
            row_clearance_scales = [
                min(scales)
                if isinstance(scales, (list, tuple, np.ndarray))
                else float(scales)
                for scales in row_scales
            ]
    elif fixed_baseline_depth:
        clearance = max(0.0, float(minimum_clearance_mm))
        tight_parallel_carrier = tight_fidelity_lattice
        clearance_target = (
            WAVE_FIDELITY_TIGHT_CENTERLINE_CLEARANCE_MM
            if fidelity_row_density
            else clearance + WAVE_CLEARANCE_SAFETY_MARGIN_MM
        )
        if clearance_target > spacing + 1e-9:
            raise ValueError(
                "Wave screen cannot keep adjacent pen strokes apart: "
                "the effective pitch is smaller than the pen width plus "
                "edge gap."
            )
        required_pitch = fixed_wave_minimum_pitch_mm(
            clearance,
            tight_lattice=fidelity_row_density,
            period_pitches=wave_period_pitches,
            period_variation=wave_period_variation,
            frequency_variation=wave_frequency_variation,
            amplitude_scale=amplitude_scale,
        )
        if spacing < required_pitch - 1e-9:
            raise ValueError(
                "Variable-depth Wave needs a larger effective pitch for "
                "the selected period and tonal variation: current %.3f mm, "
                "minimum %.3f mm."
                % (spacing, required_pitch)
            )
        radians_per_mm = 2.0 * math.pi / wavelength
        common_phase_offset = (
            2.0
            * math.pi
            * ((int(seed) * 0.6180339887498949) % 1.0)
        )
        span = max(max_x - min_x, wavelength)

        def common_frequency_variation(x_index, phase_offset):
            if frequency_variation <= 1e-9:
                return 0.0
            return frequency_variation * (
                0.6
                * math.sin(
                    2.0
                    * math.pi
                    * (x_values[x_index] - min_x)
                    / max(span * 0.71, wavelength * 5.0)
                    + phase_offset * 0.37
                )
                + 0.4
                * math.sin(
                    2.0
                    * math.pi
                    * (x_values[x_index] - min_x)
                    / max(span * 0.29, wavelength * 2.2)
                    + phase_offset * 0.83
                )
            )

        row_phases = []
        if fidelity_row_density:
            for row_index, row_tone in enumerate(smoothed_tone):
                phases = [
                    common_phase_offset
                    + (math.pi if row_index % 2 else 0.0)
                ]
                for x_index in range(1, len(x_values)):
                    delta_x = x_values[x_index] - x_values[x_index - 1]
                    frequency_scale = max(
                        0.5,
                        1.0
                        + common_frequency_variation(
                            x_index,
                            common_phase_offset,
                        )
                        + period_variation
                        * (row_tone[x_index] - 0.5),
                    )
                    phases.append(
                        phases[-1]
                        + radians_per_mm * frequency_scale * delta_x
                    )
                row_phases.append(phases)
        else:
            shared_phases = [common_phase_offset]
            for x_index in range(1, len(x_values)):
                delta_x = x_values[x_index] - x_values[x_index - 1]
                frequency_scale = max(
                    0.5,
                    1.0
                    + common_frequency_variation(
                        x_index,
                        common_phase_offset,
                    )
                    + period_variation
                    * (fixed_phase_tone[x_index] - 0.5),
                )
                shared_phases.append(
                    shared_phases[-1]
                    + radians_per_mm * frequency_scale * delta_x
                )
            for row_tone in smoothed_tone:
                # The darkest row at each column sets the common carrier rate,
                # so a shadow visibly tightens the sinusoid. A bounded
                # row-local deviation lets adjacent tonal bands differ without
                # accumulating enough phase slip to flatten the carrier during
                # clearance.
                raw_deviation = 0.0
                window_length = (
                    wavelength
                    * WAVE_FIXED_ROW_PHASE_WINDOW_WAVELENGTHS
                )
                window_index = 0
                phases = [common_phase_offset]
                for x_index in range(1, len(x_values)):
                    delta_x = x_values[x_index] - x_values[x_index - 1]
                    next_window = int(
                        (x_values[x_index] - min_x)
                        / max(window_length, 1e-9)
                    )
                    if next_window != window_index:
                        window_index = next_window
                        raw_deviation = 0.0
                    raw_deviation += (
                        radians_per_mm
                        * period_variation
                        * (
                            row_tone[x_index]
                            - fixed_phase_tone[x_index]
                        )
                        * delta_x
                    )
                    window_position = (
                        x_values[x_index]
                        - min_x
                        - window_index * window_length
                    ) / max(window_length, 1e-9)
                    window_weight = max(
                        0.0,
                        1.0 - abs(2.0 * window_position - 1.0),
                    )
                    deviation = (
                        WAVE_FIXED_ROW_PHASE_LIMIT_RAD
                        * math.tanh(
                            window_weight
                            * raw_deviation
                            / WAVE_FIXED_ROW_PHASE_LIMIT_RAD
                        )
                    )
                    phases.append(
                        shared_phases[x_index] + deviation
                    )
                row_phases.append(phases)

        analytic_clearance = (
            clearance_target
            if fidelity_row_density
            else clearance_target + WAVE_ANALYTIC_CLEARANCE_MARGIN_MM
        )
        available_step = max(0.0, spacing - analytic_clearance)
        uncapped_wave_amplitude = wave_amplitude
        if tight_parallel_carrier:
            # True normal offsets maintain the requested separation through
            # steep flanks, so do not flatten amplitude to fit a vertical
            # spacing budget.
            wave_amplitude = uncapped_wave_amplitude
        else:
            wave_amplitude = _clearance_limited_wave_amplitude(
                wave_amplitude,
                spacing,
                analytic_clearance,
                0.0,
                radians_per_mm * max_frequency_scale,
            )
        if fidelity_row_density:
            fidelity_depth_gain = 0.82 + 0.22 * min(
                1.0,
                max(0.0, (depth_intensity - 0.5) / 1.0),
            )
            wave_amplitude *= (
                fidelity_depth_gain
                * WAVE_FIDELITY_CARRIER_SCALE
            )
        depth_normalization = 1.0
        if (
            contrast_rows is None
            and wave_amplitude < uncapped_wave_amplitude - 1e-12
        ):
            intensity_fill = min(
                1.0,
                1.0
                - WAVE_DEPTH_INTENSITY_HEADROOM
                + WAVE_DEPTH_INTENSITY_HEADROOM
                * min(1.5, max(0.0, depth_intensity))
                / 1.5,
            )
            wave_amplitude *= intensity_fill
            visible_depth = [
                smoothed_tone[row_index][x_index]
                for row_index in range(len(row_ys))
                for x_index in range(len(x_values))
                if coverage_rows[row_index][x_index] >= INK_FLOOR
            ]
            depth_peak = max(visible_depth, default=0.0)
            if depth_peak > 1e-12:
                depth_normalization = 1.0 / depth_peak
        bounded_amplitudes = [
            [0.0] * len(x_values)
            for _row_index in range(len(row_ys))
        ]
        amplitude_rows = []
        for row_index in range(len(row_ys)):
            amplitude_row = []
            for x_index in range(len(x_values)):
                tone = min(
                    1.0,
                    amplitude_tone[row_index][x_index]
                    * depth_normalization,
                )
                amplitude_row.append(wave_amplitude * tone)
            amplitude_rows.append(amplitude_row)
        for x_index in range(len(x_values)):
            column_amplitudes = [
                amplitude_rows[row_index][x_index]
                for row_index in range(len(row_ys))
            ]
            if fidelity_row_density:
                bounded_column = _bound_visible_fixed_baseline_amplitudes(
                    column_amplitudes,
                    [
                        density_visible[row_index][x_index]
                        for row_index in range(len(row_ys))
                    ],
                    spacing,
                    analytic_clearance,
                )
            else:
                bounded_column = _bound_fixed_baseline_amplitudes(
                    column_amplitudes,
                    available_step,
                )
            for row_index, amplitude in enumerate(bounded_column):
                bounded_amplitudes[row_index][x_index] = amplitude
        def candidate_positions(row_scales=None):
            if row_scales is None:
                row_scales = [
                    [1.0] * len(x_values)
                    for _row_index in range(len(row_ys))
                ]
            elif not row_scales or not isinstance(
                row_scales[0],
                (list, tuple, np.ndarray),
            ):
                row_scales = [
                    [float(row_scales[row_index])] * len(x_values)
                    for row_index in range(len(row_ys))
                ]
            positions = [
                [None] * len(x_values)
                for _row_index in range(len(row_ys))
            ]
            for row_index, y in enumerate(row_ys):
                for x_index, x in enumerate(x_values):
                    if coverage_rows[row_index][x_index] < INK_FLOOR:
                        continue
                    offset = (
                        row_scales[row_index][x_index]
                        * bounded_amplitudes[row_index][x_index]
                        * math.sin(
                            row_phases[row_index][x_index],
                        )
                    )
                    positions[row_index][x_index] = (x, y + offset)
            return positions

        if tight_parallel_carrier:
            low_scale = 0.0
            high_scale = 1.0
            positions = candidate_positions([1.0] * len(row_ys))
            if _wave_clearance_ok(
                positions,
                spacing,
                clearance_target,
                trim_endpoints=True,
            ):
                low_scale = 1.0
            else:
                best = candidate_positions([0.0] * len(row_ys))
                for _iteration in range(20):
                    middle = 0.5 * (low_scale + high_scale)
                    candidate = candidate_positions(
                        [middle] * len(row_ys)
                    )
                    if _wave_clearance_ok(
                        candidate,
                        spacing,
                        clearance_target,
                        trim_endpoints=True,
                    ):
                        low_scale = middle
                        best = candidate
                    else:
                        high_scale = middle
                positions = best
            row_scales = [low_scale] * len(row_ys)
        else:
            row_scales = [
                [1.0] * len(x_values)
                for _row_index in range(len(row_ys))
            ]
            positions = candidate_positions(row_scales)
            for _step in range(16):
                conflicts = _wave_clearance_conflict_rows(
                    positions,
                    clearance_target,
                    trim_endpoints=fidelity_row_density,
                )
                if not conflicts:
                    break
                local_conflicts = _wave_clearance_conflict_columns(
                    positions,
                    row_ys,
                    clearance_target,
                )
                changed = False
                if local_conflicts:
                    neighbour_span = max(
                        1,
                        int(round(0.12 / sample_step)),
                    )
                    for row_index, x_indexes in local_conflicts.items():
                        for x_index, conflict_factor in x_indexes.items():
                            low = max(0, x_index - neighbour_span)
                            high = min(
                                len(x_values),
                                x_index + neighbour_span + 1,
                            )
                            for local_index in range(low, high):
                                if row_scales[row_index][local_index] <= 0.01:
                                    continue
                                row_scales[row_index][local_index] *= (
                                    conflict_factor
                                )
                                changed = True
                if not changed:
                    for row_index in conflicts:
                        if min(row_scales[row_index]) <= 0.01:
                            continue
                        row_scales[row_index] = [
                            scale * 0.65
                            for scale in row_scales[row_index]
                        ]
                        changed = True
                if not changed:
                    break
                positions = candidate_positions(row_scales)
            if not _wave_clearance_ok(
                positions,
                spacing,
                clearance_target,
                trim_endpoints=fidelity_row_density,
            ):
                flat_scales = [0.0] * len(row_ys)
                flat = candidate_positions(flat_scales)
                if not _wave_clearance_ok(
                    flat,
                    spacing,
                    clearance_target,
                    trim_endpoints=fidelity_row_density,
                ):
                    raise ValueError(
                        "Wave screen cannot keep the fixed baseline rows apart."
                    )
                positions = flat
                row_scales = flat_scales
        row_clearance_scales = (
            [min(scales) for scales in row_scales]
            if row_scales and isinstance(row_scales[0], (list, tuple, np.ndarray))
            else row_scales
        )
    elif zero_anchored_depth:
        clearance = max(0.0, float(minimum_clearance_mm))
        if clearance > spacing + 1e-9:
            raise ValueError(
                "Wave screen cannot keep adjacent pen strokes apart: "
                "the effective pitch is smaller than the pen width plus "
                "edge gap."
            )

        def candidate_positions(
            depth_scale=1.0,
        ):
            result = [
                [None] * len(x_values)
                for _row_index in range(len(row_ys))
            ]
            for x_index, x in enumerate(x_values):
                check_cancelled(cancel_check)
                for row_index, y in enumerate(row_ys):
                    if coverage_rows[row_index][x_index] < INK_FLOOR:
                        continue
                    offset = (
                        amplitude_max
                        * depth_scale
                        * smoothed_tone[row_index][x_index]
                        * math.sin(base_phases[x_index])
                    )
                    result[row_index][x_index] = (x, y + offset)
            return result

        positions = candidate_positions(
            depth_scale=1.0
        )
        if not _wave_clearance_ok(
            positions,
            spacing,
            minimum_clearance_mm,
        ):
            flat = candidate_positions(depth_scale=0.0)
            if not _wave_clearance_ok(
                flat,
                spacing,
                minimum_clearance_mm,
            ):
                raise ValueError(
                    "Wave screen cannot keep adjacent pen strokes apart: "
                    "the effective pitch is too small for the configured "
                    "pen width and edge gap."
                )
            low = 0.0
            high = 1.0
            best = flat
            for _step in range(WAVE_CLEARANCE_SEARCH_STEPS):
                depth_scale = (low + high) * 0.5
                candidate = candidate_positions(depth_scale=depth_scale)
                if _wave_clearance_ok(
                    candidate,
                    spacing,
                    minimum_clearance_mm,
                ):
                    low = depth_scale
                    best = candidate
                else:
                    high = depth_scale
            positions = best
        row_clearance_scales = [None] * len(row_ys)
    else:
        max_tone_step = min(
            1.0,
            spacing * WAVE_MAX_ADJACENT_GAP_FRACTION / amplitude_max,
        )
        depth_tone = []
        for x_index in range(len(x_values)):
            column = []
            for row_index in range(len(smoothed_tone)):
                current = smoothed_tone[row_index][x_index]
                if column:
                    previous = column[-1]
                    current = previous + max(
                        -max_tone_step,
                        min(max_tone_step, current - previous),
                    )
                column.append(current)
            depth_tone.append(column)
        positions = [
            [None] * len(x_values)
            for _row_index in range(len(row_ys))
        ]
        for row_index, y in enumerate(row_ys):
            for x_index, x in enumerate(x_values):
                if coverage_rows[row_index][x_index] >= INK_FLOOR:
                    offset = (
                        amplitude_max
                        * depth_tone[x_index][row_index]
                        * math.sin(base_phases[x_index])
                    )
                    positions[row_index][x_index] = (x, y + offset)
        row_clearance_scales = [None] * len(row_ys)

    rows = []
    row_policy = (
        "normal_offset_parallel_rows"
        if fixed_baseline_depth
        and fidelity_row_density
        and spacing - minimum_clearance_mm
        <= WAVE_FIDELITY_TIGHT_LATTICE_GAP_MM
        else "fixed_baselines"
        if fixed_baseline_depth
        else "per_row_tone_baselines"
        if equal_spacing and per_row_equal_tone
        else "translated_shared_wave"
        if equal_spacing
        else "phase_locked_row_depth"
        if zero_anchored_depth
        else "bounded_row_depth"
    )
    for row_index in range(len(row_ys)):
        check_cancelled(cancel_check)
        baseline = (
            min_x * ca - row_ys[row_index] * sa,
            min_x * sa + row_ys[row_index] * ca,
        )
        current = []
        for point in positions[row_index]:
            if point is not None:
                current.append(point)
            elif current:
                if current[-1][0] - current[0][0] >= min_length_mm:
                    trail = WaveTrail(
                        [
                            (px * ca - py * sa, px * sa + py * ca)
                            for px, py in current
                        ],
                        wave_row_index=row_index,
                        wave_baseline_mm=baseline,
                        wave_row_policy=row_policy,
                    )
                    trail.wave_clearance_scale = row_clearance_scales[
                        row_index
                    ]
                    trail.wave_period_pitches = float(
                        wave_period_pitches
                    )
                    trail.wave_period_variation = float(
                        wave_period_variation
                    )
                    trail.wave_depth_intensity = float(
                        wave_depth_intensity
                    )
                    rows.append(trail)
                current = []
        if current and current[-1][0] - current[0][0] >= min_length_mm:
            trail = WaveTrail(
                [
                    (px * ca - py * sa, px * sa + py * ca)
                    for px, py in current
                ],
                wave_row_index=row_index,
                wave_baseline_mm=baseline,
                wave_row_policy=row_policy,
            )
            trail.wave_clearance_scale = row_clearance_scales[row_index]
            trail.wave_period_pitches = float(wave_period_pitches)
            trail.wave_period_variation = float(
                wave_period_variation
            )
            trail.wave_depth_intensity = float(wave_depth_intensity)
            rows.append(trail)
    return rows
import bisect
import math

from .cancellation import check_cancelled


# Bound the midpoint shrink between adjacent rows caused by linear X/Y/A
# interpolation. For row pitch h and one emitted angle interval d:
# shrink ~= h * (1 - cos(d / 2)).
WAVE_ROW_INTERPOLATION_TOLERANCE_MM = 0.0005


def wave_row_screen_axes(settings):
    """Return ``(along, across)`` for final paper-space Wave rows."""
    angle_deg = float(
        getattr(settings, "row_lock_screen_angle_deg", 0.0)
    )
    if bool(getattr(settings, "flip_y", True)):
        angle_deg = -angle_deg
    return _screen_axes_from_angle(angle_deg)


def _screen_axes_from_angle(angle_deg):
    angle = math.radians(float(angle_deg))
    return (
        (math.cos(angle), math.sin(angle)),
        (-math.sin(angle), math.cos(angle)),
    )


def _project(point, axis):
    return point[0] * axis[0] + point[1] * axis[1]


def _median(values):
    ordered = sorted(values)
    if not ordered:
        return 0.0
    middle = len(ordered) // 2
    if len(ordered) % 2:
        return ordered[middle]
    return 0.5 * (ordered[middle - 1] + ordered[middle])


def wave_row_theta_lock_enabled(settings):
    """Whether explicit Wave rows require one shared rotating-bed schedule."""
    if not bool(getattr(settings, "row_locked_compensation", False)):
        return False
    contour_order = str(
        getattr(settings, "contour_order", "optimized")
    ).strip().lower()
    if contour_order not in ("rows_ascending", "rows_descending"):
        return False
    theta_mode = str(
        getattr(settings, "theta_mode", "optimized")
    ).strip().lower()
    return theta_mode != "fixed"


def wave_row_theta_schedule(
    planned_items,
    settings,
    center,
    theta_planner,
    cancel_check=None,
):
    """Build one bed-angle schedule shared by every parallel Wave row.

    A rotating bed is valid for an equidistant Wave layer only if adjacent
    rows have the same orientation wherever they cross the same along-row
    coordinate. The representative row is planned once in the converter's
    screen frame, then every row samples the same ``theta(along)`` function.
    """
    if not wave_row_theta_lock_enabled(settings):
        return None

    along_axis, across_axis = wave_row_screen_axes(settings)
    row_groups = {}
    for item in planned_items:
        path = item["path"]
        row_index = getattr(path, "wave_row_index", None)
        if row_index is not None:
            row_groups.setdefault(int(row_index), []).append(path)
    if len(row_groups) < 2:
        return None

    row_across = {}
    candidates = []
    global_along = []
    for row_index, paths in row_groups.items():
        check_cancelled(cancel_check)
        values = [
            _project(point, across_axis)
            for path in paths
            for point in path
        ]
        if not values:
            continue
        row_across[row_index] = _median(values)
        for path in paths:
            check_cancelled(cancel_check)
            along_values = [_project(point, along_axis) for point in path]
            if along_values:
                global_along.extend(along_values)
                candidates.append(
                    (max(along_values) - min(along_values), path)
                )
    if len(row_across) < 2 or not candidates:
        return None

    pitch_mm = _row_pitch(row_across)
    if pitch_mm <= 1e-9:
        return None

    _span, template = max(candidates, key=lambda item: item[0])
    template_points = sorted(
        (_project(point, along_axis), _project(point, across_axis))
        for point in template
    )
    baseline = _median(value for _along, value in template_points)
    guide_screen = [
        (along, across - baseline)
        for along, across in template_points
    ]
    _extend_guide(
        guide_screen,
        min(global_along),
        max(global_along),
    )
    guide = [
        (
            along * along_axis[0] + across * across_axis[0],
            along * along_axis[1] + across * across_axis[1],
        )
        for along, across in guide_screen
    ]
    guide_thetas, _strategies = theta_planner(
        guide,
        settings,
        None,
        center,
        None,
        cancel_check,
    )
    if len(guide_thetas) != len(guide):
        return None
    positions, thetas = _deduplicate_along(
        guide,
        guide_thetas,
        along_axis,
    )
    if len(positions) < 2:
        return None

    configured_cap = max(
        float(getattr(settings, "theta_max_step_deg", 15.0)),
        0.0,
    )
    row_tolerance = min(
        WAVE_ROW_INTERPOLATION_TOLERANCE_MM,
        0.49 * pitch_mm,
    )
    spacing_cap = math.degrees(
        2.0 * math.acos(1.0 - row_tolerance / pitch_mm)
    )
    max_step_deg = max(0.25, min(configured_cap, spacing_cap))
    return {
        "positions": tuple(positions),
        "thetas": tuple(thetas),
        "pitch_mm": pitch_mm,
        "max_step_deg": max_step_deg,
        "angle_deg": math.degrees(
            math.atan2(along_axis[1], along_axis[0])
        ),
    }


def build_shared_theta_schedule(
    layer_contours,
    settings,
    frame_center,
    theta_planner,
    cancel_check=None,
):
    """Build one coordinate-addressable A trajectory for a multi-file set.

    Each candidate is the longest scanline from one layer. Candidates are
    planned independently, then the least demanding non-stationary trajectory
    is selected and shared by every layer. The schedule is sampled by paper
    X, so two inks that pass through the same bed-frame coordinate receive the
    same bed orientation even when their local waveform vertices differ.
    """
    frame_x, frame_y = (float(value) for value in frame_center)
    candidates = []
    global_along_low = math.inf
    global_along_high = -math.inf
    for contours in layer_contours:
        layer_candidates = []
        for path in contours:
            if len(path) < 2:
                continue
            along_values = [
                float(point[0]) - frame_x
                for point in path
            ]
            if not along_values:
                continue
            global_along_low = min(
                global_along_low,
                min(along_values),
            )
            global_along_high = max(
                global_along_high,
                max(along_values),
            )
            layer_candidates.append(
                (max(along_values) - min(along_values), path)
            )
        if layer_candidates:
            candidates.append(
                max(layer_candidates, key=lambda item: item[0])
            )

    if (
        not candidates
        or not math.isfinite(global_along_low)
        or not math.isfinite(global_along_high)
        or global_along_high - global_along_low <= 1e-9
    ):
        return None

    evaluated = []
    for _span, template in candidates:
        check_cancelled(cancel_check)
        screen_points = sorted(
            (
                float(point[0]) - frame_x,
                float(point[1]) - frame_y,
            )
            for point in template
        )
        baseline = _median(value for _along, value in screen_points)
        guide = [
            (along, across - baseline)
            for along, across in screen_points
        ]
        _extend_guide(guide, global_along_low, global_along_high)
        thetas, _strategies = theta_planner(
            guide,
            settings,
            None,
            (0.0, 0.0),
            None,
            cancel_check,
        )
        if len(thetas) != len(guide):
            continue
        turns = round(thetas[0] / 360.0)
        if turns:
            thetas = [
                theta - 360.0 * turns
                for theta in thetas
            ]
        positions, values = _deduplicate_along(
            guide,
            thetas,
            (1.0, 0.0),
        )
        if len(positions) < 2:
            continue
        peak = max(
            (abs(value) for value in values),
            default=0.0,
        )
        travel = sum(
            abs(second - first)
            for first, second in zip(values, values[1:])
        )
        evaluated.append(
            {
                "positions": tuple(positions),
                "thetas": tuple(values),
                "angle_deg": 0.0,
                "max_step_deg": max(
                    0.01,
                    float(
                        getattr(
                            settings,
                            "theta_max_step_deg",
                            15.0,
                        )
                    ),
                ),
                "peak_deg": peak,
                "travel_deg": travel,
            }
        )

    if not evaluated:
        return None
    moving = [
        candidate
        for candidate in evaluated
        if candidate["peak_deg"] > 1e-6
    ]
    selected = min(
        moving or evaluated,
        key=lambda candidate: (
            candidate["peak_deg"],
            candidate["travel_deg"],
        ),
    )
    payload = ";".join(
        "%.9f,%.9f" % pair
        for pair in zip(
            selected["positions"],
            selected["thetas"],
        )
    )
    fingerprint = hashlib.sha256(
        payload.encode("utf-8")
    ).hexdigest()[:12]
    return {
        "kind": "shared-a-trajectory",
        "positions": selected["positions"],
        "thetas": selected["thetas"],
        "angle_deg": selected["angle_deg"],
        "max_step_deg": selected["max_step_deg"],
        "peak_deg": selected["peak_deg"],
        "travel_deg": selected["travel_deg"],
        "fingerprint": fingerprint,
    }


def _row_pitch(row_across):
    index_gaps = []
    ordered_rows = sorted(row_across)
    for first, second in zip(ordered_rows, ordered_rows[1:]):
        row_delta = second - first
        if row_delta > 0:
            pitch = abs(row_across[second] - row_across[first]) / row_delta
            if pitch > 1e-9:
                index_gaps.append(pitch)
    return _median(index_gaps)


def _extend_guide(guide_screen, low_along, high_along):
    if not guide_screen:
        return
    if guide_screen[0][0] > low_along:
        guide_screen.insert(0, (low_along, guide_screen[0][1]))
    if guide_screen[-1][0] < high_along:
        guide_screen.append((high_along, guide_screen[-1][1]))


def _deduplicate_along(guide, thetas, along_axis):
    positions = []
    values = []
    for point, theta in zip(guide, thetas):
        along = _project(point, along_axis)
        if positions and abs(along - positions[-1]) <= 1e-9:
            values[-1] = theta
        else:
            positions.append(along)
            values.append(theta)
    return positions, values


def wave_row_thetas(path, schedule):
    """Sample one shared Wave-row schedule at every path point."""
    along_axis, _across_axis = _screen_axes_from_angle(
        schedule["angle_deg"]
    )
    positions = schedule["positions"]
    values = schedule["thetas"]
    thetas = []
    for point in path:
        along = _project(point, along_axis)
        right = bisect.bisect_right(positions, along)
        if right <= 0:
            theta = values[0]
        elif right >= len(positions):
            theta = values[-1]
        else:
            left = right - 1
            span = positions[right] - positions[left]
            fraction = (
                0.0
                if span <= 1e-12
                else (along - positions[left]) / span
            )
            theta = values[left] + fraction * (values[right] - values[left])
        thetas.append(theta)
    return thetas
