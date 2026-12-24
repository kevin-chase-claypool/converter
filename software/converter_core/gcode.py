import hashlib
import math
from pathlib import Path
import re

from .cancellation import check_cancelled
from .geometry import FillTrail, clip_contours_to_bed, contour_center, distance, format_float, normalized_hatch_pattern, read_svg, retag_contour
from .paper import (
    paper_frame_for_settings,
    paper_header,
    validate_contours_on_paper,
)
from .path_join import (
    join_touching_contours,
    route_intersecting_contours,
)
from .kinematics import (
    _polar_move_deviation,
    bed_to_machine,
    plan_radius_aware_draw_feed,
    planned_contours,
    plan_contour_thetas,
    plan_travel_move,
    polar_segment_steps,
)
from .wave_rows import (
    wave_row_screen_axes,
    wave_row_theta_schedule,
    wave_row_thetas,
)
from .bed_compensation import (
    compensated_machine_point,
    compensation_step_count,
    load_bed_compensation,
    row_locked_bed_compensation,
)
from .settings import (
    calibrated_motion_seconds,
    pattern_size_override,
    pattern_size_values,
    validate_settings,
)
from .program_plan import PlannedJob, ProgramPlan

def append_custom_command(lines, command):
    for raw_line in (command or "").replace(";", "\n").splitlines():
        line = raw_line.strip()
        if line and (not lines or lines[-1] != line):
            lines.append(line)


def pen_up_duration_ms(settings):
    return max(float(getattr(settings, "pen_up_ms", 300.0)), 0.0)


def pen_down_duration_ms(settings):
    return max(float(getattr(settings, "pen_down_ms", 600.0)), 0.0)


def pen_down_first_duration_ms(settings):
    # Only the program's first pen-down starts from the GP2 lift switch; see
    # Settings.pen_down_first_ms.
    return max(float(getattr(settings, "pen_down_first_ms", 0.0)), 0.0)


def pen_dwell_duration_ms(settings, direction, is_first_down=False):
    if direction == "down":
        return pen_down_first_duration_ms(settings) if is_first_down else pen_down_duration_ms(settings)
    return pen_up_duration_ms(settings)


def handshake_command(settings, requires_transition, direction, is_first_down=False):
    """Build the P115 call, adding the optional commissioned arguments.

    P115 accepts ``B`` (completion bound), ``A`` (fallback dwell), ``W1``
    (warn-only), and ``W2`` (recover: lift and continue). Older macros ignore
    the extra words, so emitting them stays backward compatible: an un-updated
    controller keeps the 5.00 s bound and its fatal timeout.
    """
    command = "G65 P115 Q1" if requires_transition else "G65 P115 Q0"
    if is_first_down:
        # The program's first M3 travels the whole GP2 retract distance and is
        # measured at about 7 s, longer than P115's default 5.00 s completion
        # bound. Derive the bound from the configured first-down dwell so a
        # healthy slow seek is not reported as a handshake failure.
        bound_s = max(5.0, pen_down_first_duration_ms(settings) / 1000.0 + 2.0)
        command += f" B{format_float(bound_s)}"
    if getattr(settings, "toolhead_handshake_recover", False):
        # On a miss the macro lifts the pen (M5) to the fail-safe state, so the
        # fallback dwell only needs to cover the lift, not the original M3/M5
        # transition. The first-down completion bound above is unchanged.
        lift_s = pen_up_duration_ms(settings) / 1000.0
        if lift_s > 0:
            command += f" A{format_float(lift_s)}"
        command += " W2"
    return command


def append_pen_dwell(lines, settings, direction, requires_transition=True, is_first_down=False):
    # Pause after an M3/M5 pen actuation so the pen reaches the paper (or lifts
    # clear) before motion resumes. grblHAL runs the next line immediately after
    # M3/M5, so without this the pen would drag or start a stroke mid-air. In Z
    # mode the pen move is itself a timed motion, so no dwell is needed.
    if settings.include_z:
        return
    if getattr(settings, "toolhead_status_handshake", False):
        # P115 runs on RP23CNC and polls GP27/PRB with bounded timeouts. Q1
        # requires the output to deassert then reassert, preventing the
        # previous M3/M5 completion from being mistaken for this command's
        # acknowledgment. The program-opening M5 uses Q0 because it may
        # already be proven clear before the program begins.
        lines.append(handshake_command(settings, requires_transition, direction, is_first_down))
        return
    ms = pen_dwell_duration_ms(settings, direction, is_first_down)
    if ms > 0:
        lines.append(f"G4 P{format_float(ms / 1000.0)}")


def format_xy_command(point):
    x, y = point
    return f"X{format_float(x)} Y{format_float(y)}"


def bed_motion_label(settings):
    """Short label for the emitted kinematics, used in the program header."""
    mode = str(getattr(settings, "theta_mode", "optimized")).strip().lower()
    if mode == "fixed":
        return "XY only"
    if mode in ("tangent", "raw"):
        return "tangent"
    return "x_theta/y_theta"


def park_home_command(settings):
    # End-of-print park in machine coordinates. G53 bypasses G54 so the pen
    # moves to the fixed homed rest position regardless of the work offset the
    # controller registered at runtime; this is what clears the pen off the
    # rotating bed so the paper can be removed.
    park_x = float(getattr(settings, "park_x_machine", -10.0))
    park_y = float(getattr(settings, "park_y_machine", -436.0))
    # Fed, not a rapid: this is a long move on the axis that carries the most
    # mass, it happens with the pen clear of the bed, and running it at the
    # modelled travel rate keeps the G-code honest about how long it takes.
    travel_rate = format_float(settings.travel_rate)
    return (
        f"G53 G1 X{format_float(park_x)} Y{format_float(park_y)}"
        f" F{travel_rate} (park home)"
    )


def append_full_retract(lines, settings):
    # After the final pen-up, request a full retract to the GP2 lift-home
    # switch through the Aux0/GP28 arm line, so the pen is fully clear of the
    # bed for paper removal instead of resting at the ~1 mm clearance gap. The
    # toolhead acknowledges by asserting GP27 clear-ready when GP2 is reached.
    lines.append("M65 P0")  # assert Aux0/GP28 (active-low arm)
    if getattr(settings, "toolhead_status_handshake", False):
        command = "G65 P115 Q0"  # wait for clear-ready at GP2
        if getattr(settings, "toolhead_handshake_recover", False):
            # The full retract is driven by the Aux0/GP28 arm line, not M5, and
            # the pen is already up here, so recover degrades to a warn-only
            # dwell instead of issuing a normal-clear M5 mid-retract.
            command += " A3 W1"
        lines.append(command)
    else:
        lines.append("G4 P3.0")  # fixed dwell covering the full retract
    lines.append("M64 P0")  # release Aux0/GP28


def _is_open_contour(path, tol=0.5):
    # Infill lattice trails are open polylines; stroke outlines (letters, star)
    # are closed loops. Only bridge between two open trails so the pen never
    # drags across a visible shape boundary (e.g. the A -> star gap).
    return len(path) >= 2 and distance(path[0], path[-1]) > tol


def bridge_motion(prev_machine, prev_motor_theta, next_machine, next_motor_theta, center, settings):
    if not bool(getattr(settings, "keep_down_bridges", False)):
        return None
    pattern = normalized_hatch_pattern(getattr(settings, "hatch_pattern", "crosshatch"))
    # Patterns whose consecutive passes `line_region_contours` already emits
    # head-to-tail (it reverses every other row). Keeping the pen down across
    # those passes turns a solid fill into one continuous zigzag instead of one
    # pen cycle per row. The gap guards below are what make this safe: a
    # connector is only drawn when it is short, so sparse parallel hatching
    # still gets separate passes and crosshatch still lifts between its two
    # angle families.
    bridge_patterns = {
        "concentric",
        "triangular",
        "diamonds",
        "hexagonal",
        "linear",
        "crosshatch",
        "diagonal",
        "diagonal_crosshatch",
        "cubic",
    }
    if pattern not in bridge_patterns:
        return None
    xy_len = distance(prev_machine, next_machine)
    spacing = max(float(getattr(settings, "hatch_spacing_mm", 0.0)), 0.0)
    spacing = pattern_size_override(pattern, spacing, pattern_size_values(settings))
    if spacing <= 0.0:
        return None
    pattern_gap = spacing * (1.35 if pattern == "concentric" else 0.85)
    max_gap = max(pattern_gap, float(getattr(settings, "pen_diameter_mm", 0.0)) * 6.0)
    if xy_len <= 1e-9 or xy_len > max_gap:
        return None
    motor_delta = abs(next_motor_theta - prev_motor_theta)
    feed_plan = plan_radius_aware_draw_feed(
        prev_machine,
        next_machine,
        center,
        xy_len,
        motor_delta,
        settings,
    )
    motion_len = feed_plan["motion_length"]
    draw_ms = feed_plan["duration_ms"]
    travel_ms = motion_len / max(float(getattr(settings, "travel_rate", 1.0)), 1e-9) * 60000.0
    lift_lower_ms = pen_up_duration_ms(settings) + pen_down_duration_ms(settings)
    if draw_ms >= travel_ms + lift_lower_ms:
        return None
    return {
        "xy_len": xy_len,
        "motor_delta": motor_delta,
        "motion_len": motion_len,
        "duration_ms": draw_ms,
        "feed_plan": feed_plan,
    }


def _reregister_thetas(thetas, settings):
    """Shift a contour's bed angles by whole revolutions.

    The bed has no absolute multi-turn reference, so subtracting ``k * 360``
    degrees of bed angle leaves every drawn point exactly where it was. What it
    changes is the commanded A: the value ioSender's DRO shows. On a machine
    whose A axis carries a small scale error, the positional error at a feature
    grows with the *commanded* angle, so re-registering each contour keeps the
    worst-case error near half a revolution instead of letting it accumulate
    over the whole program.
    """
    if not getattr(settings, "theta_wrap", True) or not thetas:
        return thetas
    turns = round(thetas[0] / 360.0)
    if not turns:
        return thetas
    shift = -360.0 * turns
    return [theta + shift for theta in thetas]


def _wave_row_step_count(start_theta, end_theta, program_plan):
    """Bound X/Y/A interpolation error for row or shared-A schedules."""
    schedule = (
        program_plan.shared_theta_schedule
        or program_plan.wave_row_schedule
    )
    if not schedule:
        return 1
    max_step = max(float(schedule.get("max_step_deg", 0.0)), 1e-9)
    return max(1, int(math.ceil(abs(end_theta - start_theta) / max_step)))


def _wave_baseline_grid(planned_jobs, settings):
    """Return the final paper-space row-baseline contract, when available."""
    along_axis, across_axis = wave_row_screen_axes(settings)
    fixed_baseline_policies = {
        "fixed_baselines",
        "per_row_tone_baselines",
    }
    row_samples = {}
    policies = set()
    clearance_scales = []
    wave_periods = []
    wave_period_variations = []
    wave_depth_intensities = []
    for _planned, points, _thetas, _strategies in planned_jobs:
        row_index = getattr(points, "wave_row_index", None)
        baseline = getattr(points, "wave_baseline_mm", None)
        if row_index is None or baseline is None:
            continue
        policy = getattr(points, "wave_row_policy", None)
        if policy:
            policies.add(str(policy))
        row_samples.setdefault(int(row_index), []).append(
            baseline[0] * across_axis[0] + baseline[1] * across_axis[1]
        )
        scale = getattr(points, "wave_clearance_scale", None)
        if scale is not None:
            clearance_scales.append(float(scale))
        period = getattr(points, "wave_period_pitches", None)
        if period is not None:
            wave_periods.append(float(period))
        variation = getattr(points, "wave_period_variation", None)
        if variation is not None:
            wave_period_variations.append(float(variation))
        intensity = getattr(
            points,
            "wave_depth_intensity",
            None,
        )
        if intensity is not None:
            wave_depth_intensities.append(float(intensity))
    if len(row_samples) < 2:
        return None
    if any(
        max(values) - min(values) > 0.005
        for values in row_samples.values()
    ):
        # Coupon tools can combine several independently screened patches with
        # restarted row indices. That is not one coherent final row grid.
        return None

    rows = []
    for row_index in sorted(row_samples):
        values = sorted(row_samples[row_index])
        rows.append((row_index, values[len(values) // 2]))
    first_index, first_across = rows[0]
    last_index, last_across = rows[-1]
    if last_index <= first_index:
        return None
    pitch_mm = (last_across - first_across) / (last_index - first_index)
    if abs(pitch_mm) <= 1e-9:
        return None
    origin_mm = first_across - first_index * pitch_mm
    maximum_residual = max(
        abs(across - (origin_mm + row_index * pitch_mm))
        for row_index, across in rows
    )
    if maximum_residual > 0.005:
        if policies.isdisjoint(fixed_baseline_policies):
            return None
        raise ValueError(
            "Wave row baselines are not uniformly spaced in final paper "
            "coordinates"
        )
    mode = (
        "fixed_baselines"
        if not policies.isdisjoint(fixed_baseline_policies)
        else "constant_baselines"
    )
    return {
        "mode": mode,
        "pitch_mm": abs(pitch_mm),
        "signed_pitch_mm": pitch_mm,
        "origin_mm": origin_mm,
        "rows": len(rows),
        "first_row": rows[0][0],
        "last_row": rows[-1][0],
        "maximum_residual_mm": maximum_residual,
        "screen_angle_deg": math.degrees(
            math.atan2(along_axis[1], along_axis[0])
        ),
        "minimum_clearance_scale": (
            min(clearance_scales) if clearance_scales else None
        ),
        "wave_period_pitches": (
            sorted(wave_periods)[len(wave_periods) // 2]
            if wave_periods
            else None
        ),
        "wave_period_variation": (
            sorted(wave_period_variations)[
                len(wave_period_variations) // 2
            ]
            if wave_period_variations
            else None
        ),
        "wave_depth_intensity": (
            sorted(wave_depth_intensities)[
                len(wave_depth_intensities) // 2
            ]
            if wave_depth_intensities
            else None
        ),
    }


def _verify_final_wave_clearance(contours, settings):
    """Reject a final scaled Wave layer that violates the physical pen gap."""
    from .cmyk import (  # avoid a module import cycle at load time
        WAVE_MIN_EDGE_GAP_MM,
        _polyline_pair_is_clear,
        _polyline_segments,
    )

    groups = {}
    _along_axis, across_axis = wave_row_screen_axes(settings)
    for contour in contours:
        row_index = getattr(contour, "wave_row_index", None)
        baseline = getattr(contour, "wave_baseline_mm", None)
        if (
            row_index is None
            or baseline is None
            or getattr(contour, "wave_row_policy", None)
            != "fixed_baselines"
            or len(contour) < 2
        ):
            continue
        groups.setdefault(int(row_index), []).append((baseline, contour))
    if len(groups) < 2:
        return
    baselines = {}
    for row_index, entries in groups.items():
        across = [
            entry[0][0] * across_axis[0]
            + entry[0][1] * across_axis[1]
            for entry in entries
        ]
        if max(across) - min(across) > 0.005:
            # Multiple independently positioned coupon patches can reuse row
            # indices; each patch was already checked before they were combined.
            return
        ordered = sorted(across)
        baselines[row_index] = ordered[len(ordered) // 2]
    minimum_clearance = (
        max(0.0, float(getattr(settings, "pen_diameter_mm", 0.0)))
        + WAVE_MIN_EDGE_GAP_MM
    )
    for first_index, second_index in zip(
        sorted(groups),
        sorted(groups)[1:],
    ):
        if second_index != first_index + 1:
            continue
        for first_baseline, first in groups[first_index]:
            for second_baseline, second in groups[second_index]:
                first_across = (
                    first_baseline[0] * across_axis[0]
                    + first_baseline[1] * across_axis[1]
                )
                second_across = (
                    second_baseline[0] * across_axis[0]
                    + second_baseline[1] * across_axis[1]
                )
                if abs(first_across - baselines[first_index]) > 0.005:
                    continue
                if abs(second_across - baselines[second_index]) > 0.005:
                    continue
                if not _polyline_pair_is_clear(
                    _polyline_segments(first),
                    _polyline_segments(second),
                    minimum_clearance,
                ):
                    raise ValueError(
                        "Wave rows violate the final pen plus edge-gap "
                        "clearance after artwork scaling; increase the "
                        "effective pitch or reduce the pen width"
                    )


def planning_envelope(settings):
    """Return the compensation- and pen-aware G54 planning envelope."""
    bed_compensation = load_bed_compensation(
        getattr(settings, "bed_compensation_path", "")
    )
    compensation_margin = 0.0
    if bed_compensation is not None and not bed_compensation.identity:
        compensation_margin = max(
            float(getattr(bed_compensation, "max_correction_mm", 0.0)),
            float(
                getattr(
                    bed_compensation,
                    "full_max_correction_mm",
                    0.0,
                )
            ),
        )
    pen_radius_margin = max(
        float(getattr(settings, "pen_diameter_mm", 0.0)) / 2.0,
        0.0,
    )
    bed_radius = max(
        float(getattr(settings, "bed_diameter_mm", 457.2)) / 2.0
        - float(getattr(settings, "bed_margin_mm", 0.0)),
        0.0,
    )
    reach = float(getattr(settings, "machine_reach_radius_mm", 0.0))
    envelope_radius = min(bed_radius, reach) if reach > 0.0 else bed_radius
    planning_radius = max(
        0.0,
        envelope_radius - compensation_margin - pen_radius_margin,
    )
    return {
        "bed_compensation": bed_compensation,
        "bed_radius_mm": bed_radius,
        "machine_reach_radius_mm": reach,
        "envelope_radius_mm": envelope_radius,
        "compensation_safety_margin_mm": compensation_margin,
        "pen_radius_safety_margin_mm": pen_radius_margin,
        "planning_radius_mm": planning_radius,
    }


def _recenter_points(contour, source_center, placement):
    return retag_contour(
        contour,
        [
            (
                point[0] - source_center[0] + placement[0],
                point[1] - source_center[1] + placement[1],
            )
            for point in contour
        ],
        point_transform=lambda point: (
            point[0] - source_center[0] + placement[0],
            point[1] - source_center[1] + placement[1],
        ),
    )


def _prepare_registration_mark_contours(
    contours,
    source_center,
    placement,
    planning_radius_mm,
):
    """Keep shared registration crosses inside the circular print envelope.

    Page-fit scaling can move rectangular page corners beyond the round bed.
    Registration crosses are control geometry, so they must survive clipping.
    Their page-relative layout is preserved while it fits; otherwise the four
    cross centres are pulled onto a safe inscribed rectangle. Pen offsets stay
    absolute paper-space millimetres rather than being multiplied by bed fit.
    """
    if not contours:
        return []
    transformed = [
        _recenter_points(contour, source_center, placement)
        for contour in contours
    ]
    normalized = []
    for contour in transformed:
        center = getattr(
            contour,
            "registration_mark_center_mm",
            None,
        )
        if center is None or len(contour) < 2:
            continue
        offset = tuple(
            getattr(
                contour,
                "registration_mark_pen_offset_mm",
                (0.0, 0.0),
            )
        )
        start, end = contour[0], contour[-1]
        half_vector = (
            0.5 * (end[0] - start[0]),
            0.5 * (end[1] - start[1]),
        )
        midpoint = (
            center[0] + offset[0],
            center[1] + offset[1],
        )
        points = [
            (
                midpoint[0] - half_vector[0],
                midpoint[1] - half_vector[1],
            ),
            (
                midpoint[0] + half_vector[0],
                midpoint[1] + half_vector[1],
            ),
        ]
        normalized.append(
            (
                retag_contour(contour, points),
                half_vector,
            )
        )
    if not normalized:
        return []

    max_radius = max(
        math.hypot(point[0], point[1])
        for contour, _half_vector in normalized
        for point in contour
    )
    safe_radius = max(0.1, float(planning_radius_mm) * 0.98)
    if max_radius <= safe_radius:
        return [contour for contour, _half_vector in normalized]

    max_x = max(
        abs(contour.registration_mark_center_mm[0])
        for contour, _half_vector in normalized
    )
    max_y = max(
        abs(contour.registration_mark_center_mm[1])
        for contour, _half_vector in normalized
    )
    max_half = max(
        math.hypot(*half_vector)
        for _contour, half_vector in normalized
    )
    half_limit = min(5.0, max(0.5, safe_radius / (3.0 * math.sqrt(2.0))))
    arm_half = min(max_half, half_limit)
    safe_axis = max(
        0.0,
        safe_radius / math.sqrt(2.0) - arm_half,
    )
    target_x = min(max_x, safe_axis)
    target_y = min(max_y, safe_axis)

    rebuilt = []
    for contour, half_vector in normalized:
        center = contour.registration_mark_center_mm
        offset = getattr(
            contour,
            "registration_mark_pen_offset_mm",
            (0.0, 0.0),
        )
        target_center = (
            math.copysign(target_x, center[0])
            if abs(center[0]) > 1e-9
            else 0.0,
            math.copysign(target_y, center[1])
            if abs(center[1]) > 1e-9
            else 0.0,
        )
        midpoint = (
            target_center[0] + offset[0],
            target_center[1] + offset[1],
        )
        if arm_half > 1e-9:
            length = math.hypot(*half_vector)
            direction = (
                half_vector[0] / length,
                half_vector[1] / length,
            )
        else:
            direction = (1.0, 0.0)
        points = [
            (
                midpoint[0] - arm_half * direction[0],
                midpoint[1] - arm_half * direction[1],
            ),
            (
                midpoint[0] + arm_half * direction[0],
                midpoint[1] + arm_half * direction[1],
            ),
        ]
        rebuilt_contour = retag_contour(contour, points)
        rebuilt_contour.registration_mark_center_mm = target_center
        rebuilt.append(rebuilt_contour)
    return rebuilt


def plan_program(contours, settings, cancel_check=None):
    """Plan clipped contours in the G54 bed-center work frame.

    SVG coordinates are document-local. The controller's G54 frame is instead
    registered with its origin at the physical bed center, so normalize the
    clipped artwork once here before any theta planning, preview, or G-code
    emission consumes it.
    """
    validate_settings(settings)
    check_cancelled(cancel_check)
    source_center = contour_center(contours)
    # Multi-pass tools can pin the frame themselves. CMYK passes four separate
    # layer SVGs through this planner; their ink coverage (and therefore their
    # bounding boxes) differ, so each layer would otherwise be centered on its
    # own ink and the passes would not overlay. A shared anchor - the page
    # centre - makes the scale and placement identical for every layer.
    paper_frame = paper_frame_for_settings(settings)
    frame_center = getattr(settings, "frame_center_mm", None)
    if paper_frame is not None:
        # A known paper frame owns placement. Its centre, not the artwork's
        # ink bounds, keeps page margins and punch positions repeatable.
        source_center = paper_frame.center_mm
    elif frame_center is not None:
        source_center = (float(frame_center[0]), float(frame_center[1]))
    envelope = planning_envelope(settings)
    bed_compensation = envelope["bed_compensation"]
    reach = envelope["machine_reach_radius_mm"]
    radius = envelope["planning_radius_mm"]
    compensation_margin = envelope["compensation_safety_margin_mm"]
    pen_radius_margin = envelope["pen_radius_safety_margin_mm"]
    if radius <= 0.0:
        raise ValueError(
            "bed compensation plus pen radius consumes the entire machine reach"
        )
    # The artwork's own center is placed at this offset from the bed center, so
    # the reachable disc - which is fixed on the bed center - corresponds to the
    # artwork point `offset` away from its own center. Clipping is expressed in
    # artwork coordinates, hence the subtraction; the placement is then applied
    # when the contours are moved into the bed frame.
    placement_x = float(getattr(settings, "artwork_offset_x_mm", 0.0))
    placement_y = float(getattr(settings, "artwork_offset_y_mm", 0.0))
    clip_center = (source_center[0] - placement_x, source_center[1] - placement_y)
    registration_contours = [
        contour
        for contour in contours
        if getattr(contour, "registration_mark_id", None) is not None
    ]
    drawable_contours = [
        contour
        for contour in contours
        if getattr(contour, "registration_mark_id", None) is None
    ]
    if paper_frame is not None:
        paper_validation_contours = [
            [
                (
                    point[0] + placement_x,
                    point[1] + placement_y,
                )
                for point in contour
            ]
            for contour in drawable_contours
        ]
        validate_contours_on_paper(
            paper_validation_contours,
            settings,
            cancel_check,
        )
    clipped_contours = clip_contours_to_bed(
        drawable_contours,
        clip_center,
        radius,
        cancel_check,
    )
    center = (0.0, 0.0)
    clipped_contours = [
        _recenter_points(
            contour,
            source_center,
            (placement_x, placement_y),
        )
        for contour in clipped_contours
    ]
    _verify_final_wave_clearance(clipped_contours, settings)
    contour_join = None
    endpoint_join = None
    intersection_router = None
    if bool(getattr(settings, "join_touching_contours", False)):
        clipped_contours, endpoint_join = join_touching_contours(
            clipped_contours,
            getattr(settings, "path_join_tolerance_mm", 0.02),
            cancel_check,
        )
    if bool(getattr(settings, "route_intersecting_contours", False)):
        clipped_contours, intersection_router = (
            route_intersecting_contours(
                clipped_contours,
                getattr(settings, "path_join_tolerance_mm", 0.02),
                cancel_check,
            )
        )
    if endpoint_join is not None or intersection_router is not None:
        contour_join = {
            "enabled": bool(
                (
                    endpoint_join is not None
                    and endpoint_join.get("enabled")
                )
                or (
                    intersection_router is not None
                    and intersection_router.get("enabled")
                )
            ),
            "before": (
                endpoint_join.get("before", 0)
                if endpoint_join is not None
                else (
                    intersection_router.get("before", 0)
                    if intersection_router is not None
                    else len(clipped_contours)
                )
            ),
            "after": len(clipped_contours),
            "joined": 0,
            "tolerance_mm": float(
                getattr(settings, "path_join_tolerance_mm", 0.02)
            ),
            "endpoint_join": endpoint_join,
            "intersection_router": intersection_router,
        }
        contour_join["joined"] = max(
            0,
            contour_join["before"] - contour_join["after"],
        )
    clipped_contours.extend(
        _prepare_registration_mark_contours(
            registration_contours,
            source_center,
            (placement_x, placement_y),
            radius,
        )
    )
    if bed_compensation is not None and bool(
        getattr(settings, "row_locked_compensation", False)
    ):
        screen_angle = float(
            getattr(settings, "row_lock_screen_angle_deg", 0.0)
        )
        prepared = getattr(settings, "row_lock_projection", None)
        if prepared is not None:
            if not getattr(prepared, "row_locked", False):
                raise ValueError("prepared row-lock projection is invalid")
            if (
                prepared.full_profile_fingerprint
                != bed_compensation.fingerprint
            ):
                raise ValueError(
                    "prepared row-lock projection does not match the selected "
                    "bed-compensation profile"
                )
            if abs(prepared.screen_angle_deg - (screen_angle % 180.0)) > 1e-9:
                raise ValueError(
                    "prepared row-lock projection does not match the ink "
                    "screen angle"
                )
            bed_compensation = prepared
        else:
            bed_compensation = row_locked_bed_compensation(
                bed_compensation,
                screen_angle,
                bed_angle_deg=(
                    float(settings.theta_offset)
                    if str(
                        getattr(settings, "theta_mode", "")
                    ).strip().lower()
                    == "fixed"
                    else None
                ),
            )
    if bed_compensation is not None:
        coverage = bed_compensation.coverage_radius_mm
        for contour in clipped_contours:
            for point in contour:
                if math.hypot(point[0], point[1]) > coverage + 1e-6:
                    raise ValueError(
                        "artwork reaches %.3f mm from bed center, outside the "
                        "%.3f mm bed compensation coverage"
                        % (math.hypot(point[0], point[1]), coverage)
                    )
    ordered_contours = planned_contours(
        clipped_contours, settings, center, cancel_check
    )
    shared_theta_schedule = getattr(
        settings,
        "shared_theta_schedule",
        None,
    )
    wave_row_schedule = (
        None
        if shared_theta_schedule is not None
        else wave_row_theta_schedule(
            ordered_contours,
            settings,
            center,
            plan_contour_thetas,
            cancel_check,
        )
    )
    active_theta_schedule = (
        shared_theta_schedule
        if shared_theta_schedule is not None
        else wave_row_schedule
    )
    parked_a_rotates_xy = bool(
        getattr(settings, "parked_a_rotates_xy", True)
    )

    def bed_geometry_point(point, theta):
        if parked_a_rotates_xy:
            return bed_to_machine(point, theta, center)
        return (point[0], point[1])

    planned_jobs = []
    previous_theta = None
    previous_machine = None
    for planned in ordered_contours:
        check_cancelled(cancel_check)
        points = planned["path"]
        if (
            active_theta_schedule is not None
            and (
                shared_theta_schedule is not None
                or getattr(points, "wave_row_index", None) is not None
            )
        ):
            thetas = wave_row_thetas(points, active_theta_schedule)
            strategies = []
            for first, second, first_theta, second_theta in zip(
                points,
                points[1:],
                thetas,
                thetas[1:],
            ):
                if abs(second_theta - first_theta) <= 1e-9:
                    strategies.append("hold")
                    continue
                first_machine = bed_geometry_point(first, first_theta)
                second_machine = bed_geometry_point(second, second_theta)
                strategies.append(
                    "x_theta"
                    if abs(second_machine[0] - first_machine[0])
                    >= abs(second_machine[1] - first_machine[1])
                    else "y_theta"
                )
        else:
            thetas, strategies = plan_contour_thetas(
                points,
                settings,
                previous_theta,
                center,
                previous_machine,
                cancel_check,
            )
        if not thetas:
            continue
        thetas = _reregister_thetas(thetas, settings)
        planned_jobs.append(
            PlannedJob(
                contour=planned,
                points=points,
                thetas=thetas,
                strategies=strategies,
            )
        )
        previous_theta = thetas[-1]
        previous_machine = bed_geometry_point(points[-1], thetas[-1])
    planned_jobs = tuple(planned_jobs)
    return ProgramPlan(
        center=center,
        source_center=source_center,
        contours=clipped_contours,
        planned_jobs=planned_jobs,
        bed_compensation=bed_compensation,
        planning_radius_mm=radius,
        compensation_safety_margin_mm=compensation_margin,
        pen_radius_safety_margin_mm=pen_radius_margin,
        machine_reach_radius_mm=reach,
        paper_frame=paper_frame,
        wave_row_schedule=wave_row_schedule,
        shared_theta_schedule=shared_theta_schedule,
        wave_baseline_grid=_wave_baseline_grid(
            planned_jobs,
            settings,
        ),
        contour_join=contour_join,
    )


def contours_to_gcode(contours, settings, program_plan=None, stats=None):
    validate_settings(settings)
    program_plan = ProgramPlan.coerce(
        program_plan or plan_program(contours, settings)
    )
    axis = re.sub(r"[^A-Za-z]", "", settings.theta_axis.upper())[:1] or "A"
    center = program_plan.center
    bed_compensation = program_plan.bed_compensation

    def machine_point(point, theta, rotate_bed_geometry=True):
        return compensated_machine_point(
            point,
            theta,
            center,
            bed_compensation,
            rotate_bed_geometry=rotate_bed_geometry,
        )
    motion_label = bed_motion_label(settings)
    fixed_a_identity = str(
        getattr(settings, "a_schedule_identity", "")
    ).startswith("fixed-bed-angle-")
    fixed_a_parked = (
        fixed_a_identity
        and str(settings.theta_mode).strip().lower() == "fixed"
    )
    if fixed_a_parked:
        motion_label += ", fixed A angle"
    elif program_plan.shared_theta_schedule:
        motion_label += ", shared A trajectory"
    elif program_plan.wave_row_schedule:
        motion_label += ", shared Wave row angles"
    wave_baseline_grid = program_plan.wave_baseline_grid
    # Establish the drawing file's own units, distance, feed, plane, and work
    # coordinate modes. ioSender streams these lines; it does not repair modal
    # state inherited from an earlier console command or macro.
    lines = [
        "(Generated by svg_to_gcode.pyw)",
        # Record the numbers that make a plot reproducible. Without this the
        # A values cannot be checked after the fact: a bed-ratio change is
        # invisible in the file, which has cost a diagnosis round already.
        "(theta ratio %.5f motor deg per bed deg, offset %.3f)"
        % (settings.theta_drive_ratio, settings.theta_offset),
        "(feed %.1f mm/min, travel %.1f mm/min, tolerance %.3f mm, pen %.2f mm)"
        % (
            settings.feed_rate,
            settings.travel_rate,
            settings.tolerance,
            settings.pen_diameter_mm,
        ),
        # The A limits the planner assumed, so a file can be compared with the
        # controller's `$$` after the fact: the two drifting apart is invisible
        # otherwise, and it silently makes the emitted feeds unachievable.
        "(A limits assumed %.0f motor deg/min, %.0f motor deg/s^2)"
        % (
            settings.theta_controller_limits.max_rate_deg_min,
            settings.theta_controller_limits.max_acceleration_deg_s2,
        ),
        "(program scale %.9f, A schedule %s)"
        % (
            float(settings.scale),
            re.sub(
                r"[^A-Za-z0-9_.-]+",
                "-",
                str(
                    getattr(
                        settings,
                        "a_schedule_identity",
                        "per-contour",
                    )
                ),
            ).strip("-")
            or "per-contour",
        ),
        # Which frame and kinematics produced the file. Multi-pass tools need
        # this to tell a shared-page-frame save from an older per-layer one.
        "(frame %s, bed motion %s)"
        % (
            (
                "center %.3f,%.3f mm"
                % (
                    float(settings.frame_center_mm[0]),
                    float(settings.frame_center_mm[1]),
                )
                if getattr(settings, "frame_center_mm", None) is not None
                else "artwork bbox"
            ),
            motion_label,
        ),
        "G21",
        "G90",
        "G94",
        "G17",
        "G54",
        f"G0 F{format_float(settings.travel_rate)}",
    ]
    paper_description = paper_header(settings)
    if paper_description:
        lines.insert(5, f"({paper_description})")
    if fixed_a_parked:
        lines.insert(
            5,
            "(fixed bed start %.3f bed deg = %.3f motor deg; "
            "A remains parked)"
            % (
                float(settings.theta_offset),
                float(settings.theta_offset) * settings.theta_drive_ratio,
            ),
        )
    if bed_compensation is not None:
        lines.insert(
            5,
            (
                "(bed compensation %s, coverage %.3f mm, "
                "row-locked projection max %.3f mm from full max %.3f mm "
                "at row angle %.3f deg, shared translation %.3f,%.3f mm "
                "on a %.3f mm common disk, angular interpolation bed-frame)"
                % (
                    bed_compensation.full_profile_fingerprint,
                    bed_compensation.coverage_radius_mm,
                    bed_compensation.max_correction_mm,
                    bed_compensation.full_max_correction_mm,
                    bed_compensation.screen_angle_deg,
                    bed_compensation.common_translation_mm[0],
                    bed_compensation.common_translation_mm[1],
                    bed_compensation.translation_domain_radius_mm,
                )
                if getattr(bed_compensation, "row_locked", False)
                else (
                    "(bed compensation %s, coverage %.3f mm, max %.3f mm, "
                    "angular interpolation bed-frame)"
                    % (
                        bed_compensation.fingerprint,
                        bed_compensation.coverage_radius_mm,
                        bed_compensation.max_correction_mm,
                    )
                )
            ),
        )
    machine_reach = program_plan.machine_reach_radius_mm
    planning_radius = program_plan.planning_radius_mm
    compensation_reserve = program_plan.compensation_safety_margin_mm
    pen_radius_reserve = program_plan.pen_radius_safety_margin_mm
    if machine_reach > 0.0:
        lines.insert(
            5,
            "(reach guard %.3f mm, compensation reserve %.3f mm, "
            "pen radius %.3f mm, planning radius %.3f mm)"
            % (
                machine_reach,
                compensation_reserve,
                pen_radius_reserve,
                planning_radius,
            ),
        )
    if (
        wave_baseline_grid
        and wave_baseline_grid.get("mode") == "fixed_baselines"
    ):
        lines.insert(
            5,
            (
                "(Wave fixed baselines: pitch %.4f mm, origin %.4f mm, "
                "rows %d, screen angle %.3f deg, base period %.2f x pitch, "
                "period variation %.0f %%, depth intensity %.0f %%, "
                "row-local amplitude and period, visible gaps vary by design)"
            )
            % (
                wave_baseline_grid["pitch_mm"],
                wave_baseline_grid["origin_mm"],
                wave_baseline_grid["rows"],
                wave_baseline_grid["screen_angle_deg"],
                wave_baseline_grid.get("wave_period_pitches") or 0.0,
                float(
                    wave_baseline_grid.get(
                        "wave_period_variation",
                    )
                    or 0.0
                )
                * 100.0,
                float(
                    wave_baseline_grid.get(
                        "wave_depth_intensity",
                    )
                    or 0.0
                )
                * 100.0,
            ),
        )
    contour_join = program_plan.contour_join
    if contour_join and contour_join.get("enabled"):
        lines.insert(
            5,
            "(contour join %d -> %d contours, tolerance %.4f mm)"
            % (
                contour_join["before"],
                contour_join["after"],
                contour_join["tolerance_mm"],
            ),
        )
    intersection_router = (
        contour_join.get("intersection_router")
        if contour_join
        else None
    )
    if intersection_router and intersection_router.get("enabled"):
        lines.insert(
            5,
            (
                "(intersection router %d -> %d contours, "
                "%d components, %d junctions, connector %.4f mm, "
                "retrace %.3f mm, tolerance %.4f mm%s)"
            )
            % (
                intersection_router["before"],
                intersection_router["after"],
                intersection_router["components"],
                intersection_router["junctions"],
                intersection_router["connector_length_mm"],
                intersection_router["retraced_length_mm"],
                intersection_router["tolerance_mm"],
                (
                    ", dense-crossing guard"
                    if intersection_router.get("crossings_limited")
                    else ""
                ),
            ),
        )
    if settings.include_z:
        lines.append(f"G0 Z{format_float(settings.safe_z)}")
    else:
        append_custom_command(lines, settings.pen_up_command)
        append_pen_dwell(lines, settings, "up", requires_transition=False)

    previous_machine = None
    previous_motor_theta = (
        float(settings.theta_offset) * settings.theta_drive_ratio
        if fixed_a_parked
        else 0.0
    )

    def motor_axis_word(theta):
        if fixed_a_parked:
            return ""
        return " %s%s" % (axis, format_float(theta))

    if fixed_a_parked:
        lines.append(
            "G1 %s%s F%s (fixed bed angle)"
            % (
                axis,
                format_float(previous_motor_theta),
                format_float(settings.travel_rate),
            )
        )
    pen_is_down = False
    # Only the program's first pen-down starts from GP2 and needs the long
    # cold-seek dwell; every later one starts from the M5 clearance height.
    first_pen_down_pending = True
    previous_pts = None
    for planned, pts, thetas, strategies in program_plan.planned_jobs:
        first_theta = thetas[0]

        registration_mark_id = getattr(
            pts,
            "registration_mark_id",
            None,
        )
        rotate_bed_geometry = (
            bool(getattr(settings, "parked_a_rotates_xy", True))
            or registration_mark_id is not None
        )
        x0, y0 = machine_point(
            pts[0],
            first_theta,
            rotate_bed_geometry,
        )
        first_motor_theta = first_theta * settings.theta_drive_ratio
        registration_center = getattr(
            pts,
            "registration_mark_center_mm",
            None,
        )
        registration_offset = getattr(
            pts,
            "registration_mark_pen_offset_mm",
            None,
        )
        if registration_mark_id and registration_center is not None:
            offset = registration_offset or (0.0, 0.0)
            lines.append(
                "(registration mark id=%s arm=%s "
                "center=%.6f,%.6f offset=%.6f,%.6f mm)"
                % (
                    re.sub(
                        r"[^A-Za-z0-9_.-]+",
                        "-",
                        str(registration_mark_id),
                    ),
                    re.sub(
                        r"[^A-Za-z0-9_.-]+",
                        "-",
                        str(
                            getattr(
                                pts,
                                "registration_mark_arm",
                                "unknown",
                            )
                        ),
                    ),
                    float(registration_center[0]),
                    float(registration_center[1]),
                    float(offset[0]),
                    float(offset[1]),
                )
            )
        lines.append(f"(contour {planned['index'] + 1}{' reversed' if planned.get('reversed') else ''})")
        wave_row_index = getattr(pts, "wave_row_index", None)
        wave_baseline = getattr(pts, "wave_baseline_mm", None)
        if (
            wave_row_index is not None
            and wave_baseline is not None
            and wave_baseline_grid
            and wave_baseline_grid.get("mode") == "fixed_baselines"
        ):
            _along_axis, across_axis = wave_row_screen_axes(settings)
            baseline_across = (
                wave_baseline[0] * across_axis[0]
                + wave_baseline[1] * across_axis[1]
            )
            lines.append(
                "(wave row %d baseline %.4f mm)"
                % (int(wave_row_index), baseline_across)
            )
        bridge = None
        if (
            previous_machine is not None
            and previous_pts is not None
            and isinstance(previous_pts, FillTrail)
            and isinstance(pts, FillTrail)
            and _is_open_contour(previous_pts)
            and _is_open_contour(pts)
        ):
            bridge = bridge_motion(
                previous_machine,
                previous_motor_theta,
                (x0, y0),
                first_motor_theta,
                center,
                settings,
            )
        if bridge and pen_is_down:
            bridge_feed = bridge["feed_plan"]["feed_rate"]
            lines.append(
                f"G1 {format_xy_command((x0, y0))}"
                f"{motor_axis_word(first_motor_theta)}"
                f" F{format_float(bridge_feed)} (keep-down bridge)"
            )
        else:
            if pen_is_down:
                if settings.include_z:
                    lines.append(f"G0 Z{format_float(settings.safe_z)}")
                else:
                    append_custom_command(lines, settings.pen_up_command)
                    append_pen_dwell(lines, settings, "up")
                pen_is_down = False
            if settings.include_z:
                lines.append(
                    f"G0 {format_xy_command((x0, y0))}"
                    f"{motor_axis_word(first_motor_theta)}"
                    f" Z{format_float(settings.safe_z)}"
                )
                lines.append(f"G1 Z{format_float(settings.work_z)} F{format_float(settings.feed_rate)}")
            else:
                # Pen-up travel is fed, never a bare rapid: a rapid ignores the
                # `F` word and runs at the controller's axis maxima, so a
                # theta re-registration would unwind a whole bed revolution at
                # the A rapid rate, and plain X/Y travel would run at `$110`/
                # `$111` - on this machine, the heaviest demand the Y axis ever
                # sees - while the preview models `travel_rate`.
                travel_xy = distance(previous_machine, (x0, y0)) if previous_machine is not None else 0.0
                travel_plan = plan_travel_move(
                    settings,
                    travel_xy,
                    abs(first_motor_theta - previous_motor_theta),
                )
                lines.append(
                    f"G1 {format_xy_command((x0, y0))}"
                    f"{motor_axis_word(first_motor_theta)}"
                    f" F{format_float(travel_plan['feed_rate'])} (travel)"
                )
                append_custom_command(lines, settings.pen_down_command)
                append_pen_dwell(lines, settings, "down", is_first_down=first_pen_down_pending)
                first_pen_down_pending = False
                lines.append(f"G1 F{format_float(settings.feed_rate)}")
            pen_is_down = True

        for k in range(len(pts) - 1):
            a, b = pts[k], pts[k + 1]
            if distance(a, b) <= 1e-9:
                continue
            theta = thetas[k + 1]
            strategy = strategies[k] or "tangent"
            start_theta = thetas[k]
            start_machine = machine_point(
                a,
                start_theta,
                rotate_bed_geometry,
            )
            end_machine = machine_point(
                b,
                theta,
                rotate_bed_geometry,
            )
            motor_theta = theta * settings.theta_drive_ratio
            start_motor_theta = start_theta * settings.theta_drive_ratio
            feed_plan = plan_radius_aware_draw_feed(
                a,
                b,
                center,
                distance(start_machine, end_machine),
                motor_theta - start_motor_theta,
                settings,
            )
            # One coordinated X/Y/A move interpolates linearly, so a single move
            # that spans a bed rotation bows the pen off the straight bed path.
            # Subdivide so the drawn bed path stays within tolerance.
            steps = polar_segment_steps(
                a, b, center, start_theta, theta, settings.tolerance
            )
            if bed_compensation is not None:
                steps = max(
                    steps,
                    compensation_step_count(
                        a,
                        b,
                        start_theta,
                        theta,
                        center,
                        bed_compensation,
                        settings.tolerance,
                        rotate_bed_geometry=rotate_bed_geometry,
                    ),
                )
            steps = max(
                steps,
                _wave_row_step_count(start_theta, theta, program_plan),
            )
            if stats is not None:
                # Report what the *commanded* path can still deviate from the
                # intended line on the bed: the bow of a whole move divided by
                # its subdivision. This is the number that explains wobble in
                # tight curves near the centre and on long sweeping arcs, and it
                # scales with the Tolerance setting.
                residual = _polar_move_deviation(
                    a, b, center, start_theta, theta
                ) / max(steps, 1)
                if residual > stats.get("worst_bed_deviation_mm", 0.0):
                    stats["worst_bed_deviation_mm"] = residual
                    stats["worst_bed_deviation_radius_mm"] = 0.5 * (
                        math.hypot(*a) + math.hypot(*b)
                    )
                    stats["worst_bed_deviation_strategy"] = strategy
            feed_text = format_float(feed_plan["feed_rate"])
            for step in range(1, steps + 1):
                t = step / steps
                bed_point = (a[0] + t * (b[0] - a[0]), a[1] + t * (b[1] - a[1]))
                sub_theta = start_theta + t * (theta - start_theta)
                sx, sy = machine_point(
                    bed_point,
                    sub_theta,
                    rotate_bed_geometry,
                )
                sub_motor_theta = sub_theta * settings.theta_drive_ratio
                lines.append(
                    f"G1 {format_xy_command((sx, sy))}"
                    f"{motor_axis_word(sub_motor_theta)}"
                    f" F{feed_text} ({strategy})"
                )
        previous_pts = pts
        previous_theta = thetas[-1]
        previous_machine = machine_point(
            pts[-1],
            thetas[-1],
            rotate_bed_geometry,
        )
        previous_motor_theta = previous_theta * settings.theta_drive_ratio

    if pen_is_down:
        if settings.include_z:
            lines.append(f"G0 Z{format_float(settings.safe_z)}")
        else:
            append_custom_command(lines, settings.pen_up_command)
            append_pen_dwell(lines, settings, "up")
            append_full_retract(lines, settings)
    if previous_machine is not None:
        lines.append(park_home_command(settings))
    lines.append("M2")
    program = "\n".join(lines) + "\n"
    # Re-read the emitted G0/G1 points rather than trusting planning intent.
    # G53 park moves are deliberately excluded by the motion checker because
    # they operate in the machine frame outside the G54 bed envelope.
    from .motion_check import analyse_gcode

    emitted = analyse_gcode(program, settings)
    reach = float(emitted.get("machine_reach_radius_mm", 0.0))
    max_ink_radius = float(emitted.get("max_ink_radius_mm", 0.0))
    if reach > 0.0 and max_ink_radius > reach + 0.001:
        raise ValueError(
            "generated ink envelope reaches %.3f mm from the bed center, "
            "over the %.3f mm machine reach"
            % (max_ink_radius, reach)
        )
    return program

def convert_file(
    svg_path,
    gcode_path,
    settings,
    *,
    job_id=None,
    emit_manifest=True,
):
    contours = read_svg(svg_path, settings)
    if not contours:
        raise ValueError("No drawable SVG geometry was found.")
    program_plan = plan_program(contours, settings)
    gcode = contours_to_gcode(
        contours,
        settings,
        program_plan=program_plan,
    )
    with open(gcode_path, "w", encoding="utf-8", newline="\n") as handle:
        handle.write(gcode)
    if emit_manifest:
        # Lazy import avoids a module cycle while keeping manifest emission
        # automatic for the standalone conversion path.
        from .job_manifest import (
            emit_manifest_sidecar,
            job_manifest_from_plan,
        )

        source_path = Path(svg_path)
        manifest = job_manifest_from_plan(
            program_plan,
            settings,
            gcode,
            job_id=job_id or Path(gcode_path).stem,
            svg_sha256=hashlib.sha256(source_path.read_bytes()).hexdigest(),
        )
        emit_manifest_sidecar(gcode_path, manifest)
    return len(contours), len(gcode.splitlines())


def build_preview_moves(
    contours,
    settings,
    cancel_check=None,
    program_plan=None,
    apply_compensation=True,
):
    validate_settings(settings)
    check_cancelled(cancel_check)
    moves = []
    program_plan = ProgramPlan.coerce(
        program_plan or plan_program(contours, settings, cancel_check)
    )
    center = program_plan.center
    bed_compensation = (
        program_plan.bed_compensation if apply_compensation else None
    )

    def machine_point(point, theta, rotate_bed_geometry=True):
        return compensated_machine_point(
            point,
            theta,
            center,
            bed_compensation,
            rotate_bed_geometry=rotate_bed_geometry,
        )

    last_machine_end = None
    previous_theta = None
    previous_motor_theta = 0.0
    axis = re.sub(r"[^A-Za-z]", "", settings.theta_axis.upper())[:1] or "A"
    fixed_a_parked = (
        str(getattr(settings, "a_schedule_identity", "")).startswith(
            "fixed-bed-angle-"
        )
        and str(settings.theta_mode).strip().lower() == "fixed"
    )

    def motor_axis_word(theta):
        if fixed_a_parked:
            return ""
        return " %s%s" % (axis, format_float(theta))

    previous_theta = None
    previous_motor_theta = 0.0
    pen_is_down = False
    first_pen_down_pending = True
    previous_path = None
    for planned, path, thetas, strategies in program_plan.planned_jobs:
        check_cancelled(cancel_check)
        contour_index = planned["index"]
        first_theta = thetas[0]

        registration_mark_id = getattr(
            path,
            "registration_mark_id",
            None,
        )
        rotate_bed_geometry = (
            bool(getattr(settings, "parked_a_rotates_xy", True))
            or registration_mark_id is not None
        )
        machine_start = machine_point(
            path[0],
            first_theta,
            rotate_bed_geometry,
        )
        first_motor_theta = first_theta * settings.theta_drive_ratio
        bridge = None
        if (
            last_machine_end is not None
            and previous_path is not None
            and isinstance(previous_path, FillTrail)
            and isinstance(path, FillTrail)
            and _is_open_contour(previous_path)
            and _is_open_contour(path)
        ):
            bridge = bridge_motion(
                last_machine_end,
                previous_motor_theta,
                machine_start,
                first_motor_theta,
                center,
                settings,
            )
        if last_machine_end is None:
            pen_up = f"G0 Z{format_float(settings.safe_z)}" if settings.include_z else (settings.pen_up_command or "(pen up)")
            moves.append({"type": "pen_up", "start": machine_start, "end": machine_start, "bed_start": path[0], "bed_end": path[0], "contour": contour_index, "duration_ms": pen_up_duration_ms(settings), "gcode": pen_up})
            initial_motor_delta = abs(first_motor_theta - previous_motor_theta)
            initial_travel = plan_travel_move(settings, 0.0, initial_motor_delta)
            # Fed, like every other pen-up move: see `plan_travel_move`.
            g0 = (
                f"G1 {format_xy_command(machine_start)}"
                f"{motor_axis_word(first_motor_theta)}"
                f" F{format_float(initial_travel['feed_rate'])} (travel)"
            )
            initial_travel_ms = initial_travel["duration_ms"]
            moves.append({"type": "travel", "start": machine_start, "end": machine_start, "bed_start": path[0], "bed_end": path[0], "bed_theta": first_theta, "motor_theta": first_motor_theta, "contour": contour_index, "duration_ms": initial_travel_ms, "motion_length": initial_motor_delta, "xy_length": 0.0, "gcode": g0})
            previous_motor_theta = first_motor_theta
        elif bridge and pen_is_down:
            bridge_feed = bridge["feed_plan"]["feed_rate"]
            gcode = f"G1 {format_xy_command(machine_start)}"
            gcode += motor_axis_word(first_motor_theta)
            gcode += f" F{format_float(bridge_feed)} (keep-down bridge)"
            # The connector is drawn ink, so it needs real bed-frame endpoints or
            # the preview cannot show the passes joined up. The previous path
            # ends where this connector starts; this path starts where it ends.
            moves.append({
                "type": "draw",
                "start": last_machine_end,
                "end": machine_start,
                "bed_start": previous_path[-1],
                "bed_end": path[0],
                "bed_theta": first_theta,
                "motor_theta": first_motor_theta,
                "strategy": "keep_down_bridge",
                "contour": contour_index,
                "duration_ms": bridge["duration_ms"],
                "motion_length": bridge["motion_len"],
                "xy_length": bridge["xy_len"],
                "feed_rate": bridge_feed,
                "radius_mm": bridge["feed_plan"]["radius_mm"],
                "tangential_speed_mm_min": bridge["feed_plan"]["tangential_speed_mm_min"],
                "limited_by": bridge["feed_plan"]["limited_by"],
                "gcode": gcode,
            })
            previous_motor_theta = first_motor_theta
        else:
            if pen_is_down:
                pen_up = f"G0 Z{format_float(settings.safe_z)}" if settings.include_z else (settings.pen_up_command or "(pen up)")
                moves.append({"type": "pen_up", "start": last_machine_end, "end": last_machine_end, "bed_start": path[0], "bed_end": path[0], "contour": contour_index, "duration_ms": pen_up_duration_ms(settings), "gcode": pen_up})
                pen_is_down = False
            if distance(last_machine_end, machine_start) > 1e-9 or abs(first_motor_theta - previous_motor_theta) > 1e-9:
                travel_xy = distance(last_machine_end, machine_start)
                travel_motor = abs(first_motor_theta - previous_motor_theta)
                travel_len = math.hypot(travel_xy, travel_motor)
                travel_plan = plan_travel_move(settings, travel_xy, travel_motor)
                travel_ms = travel_plan["duration_ms"]
                # Fed, matching the emitter exactly: pen-up travel runs at the
                # modelled rate, not at the controller's axis rapid rates.
                g0 = (
                    f"G1 {format_xy_command(machine_start)}"
                    f"{motor_axis_word(first_motor_theta)}"
                    f" F{format_float(travel_plan['feed_rate'])} (travel)"
                )
                moves.append({"type": "travel", "start": last_machine_end, "end": machine_start, "bed_start": path[0], "bed_end": path[0], "bed_theta": first_theta, "motor_theta": first_motor_theta, "contour": contour_index, "duration_ms": travel_ms, "motion_length": travel_len, "xy_length": travel_xy, "gcode": g0})
                previous_motor_theta = first_motor_theta

        if not pen_is_down:
            pen_down = f"G1 Z{format_float(settings.work_z)} F{format_float(settings.feed_rate)}" if settings.include_z else (settings.pen_down_command or "(pen down)")
            pen_down_ms = pen_down_first_duration_ms(settings) if first_pen_down_pending else pen_down_duration_ms(settings)
            first_pen_down_pending = False
            moves.append({"type": "pen_down", "start": machine_start, "end": machine_start, "bed_start": path[0], "bed_end": path[0], "contour": contour_index, "duration_ms": pen_down_ms, "gcode": pen_down})
            moves.append({"type": "feed", "start": machine_start, "end": machine_start, "bed_start": path[0], "bed_end": path[0], "contour": contour_index, "duration_ms": 0, "gcode": f"G1 F{format_float(settings.feed_rate)}"})
            pen_is_down = True

        last_machine = machine_start
        for k in range(len(path) - 1):
            check_cancelled(cancel_check)
            a, b = path[k], path[k + 1]
            if distance(a, b) <= 1e-9:
                continue
            bed_theta = thetas[k + 1]
            strategy = strategies[k] or "tangent"
            machine_end = machine_point(
                b,
                bed_theta,
                rotate_bed_geometry,
            )
            motor_theta = bed_theta * settings.theta_drive_ratio
            xy_len = distance(last_machine, machine_end)
            motor_delta = motor_theta - previous_motor_theta
            feed_plan = plan_radius_aware_draw_feed(
                a,
                b,
                center,
                xy_len,
                motor_delta,
                settings,
            )
            steps = polar_segment_steps(
                a,
                b,
                center,
                thetas[k],
                bed_theta,
                settings.tolerance,
            )
            if bed_compensation is not None:
                steps = max(
                    steps,
                    compensation_step_count(
                        a,
                        b,
                        thetas[k],
                        bed_theta,
                        center,
                        bed_compensation,
                        settings.tolerance,
                        rotate_bed_geometry=rotate_bed_geometry,
                    ),
                )
            steps = max(
                steps,
                _wave_row_step_count(
                    thetas[k],
                    bed_theta,
                    program_plan,
                ),
            )
            move_len = feed_plan["motion_length"] / steps
            move_ms = feed_plan["duration_ms"] / steps
            sub_start = last_machine
            sub_bed_start = a
            previous_motor_theta = thetas[k] * settings.theta_drive_ratio
            for step in range(1, steps + 1):
                t = step / steps
                sub_bed_end = (
                    a[0] + t * (b[0] - a[0]),
                    a[1] + t * (b[1] - a[1]),
                )
                sub_theta = thetas[k] + t * (bed_theta - thetas[k])
                sub_machine_end = machine_point(
                    sub_bed_end,
                    sub_theta,
                    rotate_bed_geometry,
                )
                sub_motor_theta = sub_theta * settings.theta_drive_ratio
                sub_xy_len = distance(sub_start, sub_machine_end)
                gcode = (
                    f"G1 {format_xy_command(sub_machine_end)}"
                    f"{motor_axis_word(sub_motor_theta)} "
                    f"F{format_float(feed_plan['feed_rate'])} ({strategy})"
                )
                moves.append({
                    "type": "draw",
                    "start": sub_start,
                    "end": sub_machine_end,
                    "bed_start": sub_bed_start,
                    "bed_end": sub_bed_end,
                    "bed_theta": sub_theta,
                    "motor_theta": sub_motor_theta,
                    "strategy": strategy,
                    "contour": contour_index,
                    "duration_ms": move_ms,
                    "motion_length": move_len,
                    "xy_length": sub_xy_len,
                    "feed_rate": feed_plan["feed_rate"],
                    "radius_mm": feed_plan["radius_mm"],
                    "tangential_speed_mm_min": feed_plan[
                        "tangential_speed_mm_min"
                    ],
                    "limited_by": feed_plan["limited_by"],
                    "gcode": gcode,
                })
                sub_start = sub_machine_end
                sub_bed_start = sub_bed_end
                previous_motor_theta = sub_motor_theta
            last_machine = machine_end
        previous_path = path
        previous_theta = thetas[-1]
        last_machine_end = last_machine
    if last_machine_end is not None:
        if pen_is_down:
            pen_up = f"G0 Z{format_float(settings.safe_z)}" if settings.include_z else (settings.pen_up_command or "(pen up)")
            moves.append({"type": "pen_up", "start": last_machine_end, "end": last_machine_end, "bed_start": last_machine_end, "bed_end": last_machine_end, "contour": None, "duration_ms": pen_up_duration_ms(settings), "gcode": pen_up})
        # The real program ends with the full retract to GP2 and a G53
        # machine-coordinate park. The park target has no fixed G54 equivalent
        # (the work offset is registered at run time), so the preview accounts
        # for a nominal off-bed travel plus the full-retract bound instead of
        # drawing an exact G54 destination.
        park_len = max(float(getattr(settings, "bed_diameter_mm", 457.2)) / 2.0, 1.0)
        park_ms = park_len / max(settings.travel_rate, 1e-9) * 60000.0
        park_ms += 3000.0  # nominal full-retract to the GP2 lift-home switch
        gcode = park_home_command(settings)
        moves.append({
            "type": "travel",
            "start": last_machine_end,
            "end": last_machine_end,
            "bed_start": last_machine_end,
            "bed_end": last_machine_end,
            "bed_theta": previous_theta if previous_theta is not None else 0.0,
            "motor_theta": previous_motor_theta,
            "contour": None,
            "duration_ms": park_ms,
            "motion_length": park_len,
            "xy_length": park_len,
            "gcode": gcode,
        })
    return moves


def move_strategy_length(move):
    """Coordinated motion length of one planned move.

    Uses the move's own ``motion_length`` when present; older or synthetic
    moves fall back to the strategy's gantry axis, the same currency the
    preview estimate displays.
    """
    if "motion_length" in move:
        return float(move["motion_length"])
    if "xy_length" in move:
        return float(move["xy_length"])
    start = move.get("start", (0.0, 0.0))
    end = move.get("end", start)
    dx = abs(end[0] - start[0])
    dy = abs(end[1] - start[1])
    strategy = move.get("strategy")
    if strategy == "x_theta":
        return dx
    if strategy == "y_theta":
        return dy
    return math.hypot(dx, dy)


def estimate_program_time(moves, motion_estimate_scale):
    """Model and calibrated controller-time estimate for a planned program.

    Shared by the main window's estimate line and by multi-layer tools that
    need the same numbers per program without touching widgets. The returned
    ``strategy_counts``/``strategy_mm`` split the draw moves by the solver's
    per-segment choice (``x_theta`` vs ``y_theta``).
    """
    draw_mm = 0.0
    draw_seconds = 0.0
    travel_seconds = 0.0
    pen_seconds = 0.0
    strategy_counts = {}
    strategy_mm = {}
    for move in moves:
        kind = move.get("type")
        if kind == "draw":
            length = move_strategy_length(move)
            draw_mm += length
            draw_seconds += float(move.get("duration_ms", 0.0)) / 1000.0
            strategy = move.get("strategy", "tangent")
            strategy_counts[strategy] = strategy_counts.get(strategy, 0) + 1
            strategy_mm[strategy] = strategy_mm.get(strategy, 0.0) + length
        elif kind == "travel":
            travel_seconds += float(move.get("duration_ms", 0.0)) / 1000.0
        elif kind in ("pen_up", "pen_down"):
            pen_seconds += float(move.get("duration_ms", 0.0)) / 1000.0

    model_motion_seconds = draw_seconds + travel_seconds
    calibrated = calibrated_motion_seconds(model_motion_seconds, motion_estimate_scale)
    return {
        "total_seconds": calibrated + pen_seconds,
        "model_total_seconds": model_motion_seconds + pen_seconds,
        "draw_seconds": draw_seconds,
        "travel_seconds": travel_seconds,
        "pen_seconds": pen_seconds,
        "motion_estimate_scale": float(motion_estimate_scale),
        "calibrated_motion_seconds": calibrated,
        "draw_mm": draw_mm,
        "strategy_counts": strategy_counts,
        "strategy_mm": strategy_mm,
    }
