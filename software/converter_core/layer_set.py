"""Plan one shared bed trajectory for separate multi-pass G-code files."""

from __future__ import annotations

import dataclasses
import hashlib

from .cancellation import check_cancelled
from .gcode import (
    contours_to_gcode,
    plan_program,
)
from .kinematics import plan_contour_thetas
from .motion_check import (
    analyse_gcode,
    preflight_problems,
    validate_program_set_identity,
)
from .wave_rows import (
    build_shared_theta_schedule,
)


def _fixed_schedule(settings):
    theta = float(getattr(settings, "theta_offset", 0.0))
    positions = (-1.0, 1.0)
    thetas = (theta, theta)
    payload = "-1.000000000,%.9f;1.000000000,%.9f" % (
        theta,
        theta,
    )
    return {
        "kind": "shared-a-trajectory",
        "positions": positions,
        "thetas": thetas,
        "angle_deg": 0.0,
        "max_step_deg": 0.01,
        "peak_deg": abs(theta),
        "travel_deg": 0.0,
        "fingerprint": hashlib.sha256(
            payload.encode("utf-8")
        ).hexdigest()[:12],
    }


def plan_shared_a_trajectory(layer_contours, settings, cancel_check=None):
    """Return one shared A trajectory and identity for parsed paper layers.

    The caller supplies contours in the final shared page frame. This helper
    deliberately does not rewrite unrelated settings, so CMYK can retain its
    per-ink screen-angle compensation projections while still sharing A.
    """
    layers = list(layer_contours)
    if not layers:
        raise ValueError("shared A trajectory has no layers")
    frame_center = getattr(settings, "frame_center_mm", None)
    if frame_center is None:
        raise ValueError(
            "shared A trajectory requires an explicit shared page frame"
        )
    schedule = build_shared_theta_schedule(
        layers,
        settings,
        frame_center,
        plan_contour_thetas,
        cancel_check,
    )
    if schedule is None:
        schedule = _fixed_schedule(settings)
    identity = "shared-a-" + schedule["fingerprint"]
    return {
        "schedule": schedule,
        "a_schedule_identity": identity,
    }


def plan_layer_set(layer_contours, settings, cancel_check=None):
    """Plan separate layers with one identical page-coordinate A trajectory.

    ``layer_contours`` maps channel labels to already parsed and scaled
    contours. The page frame must be explicit. Every emitted program is
    checked independently against the machine reach, A-rate, and bed-step
    guards after all layers have sampled the same schedule.
    """
    layers = {
        str(channel): list(contours)
        for channel, contours in dict(layer_contours).items()
    }
    if not layers:
        raise ValueError("layer set has no contours")
    if getattr(settings, "frame_center_mm", None) is None:
        raise ValueError(
            "layer set requires an explicit shared page frame"
        )

    shared = plan_shared_a_trajectory(
        layers.values(),
        settings,
        cancel_check,
    )
    schedule = shared["schedule"]
    identity = shared["a_schedule_identity"]
    locked_settings = dataclasses.replace(
        settings,
        shared_theta_schedule=schedule,
        a_schedule_identity=identity,
        theta_wrap=False,
        row_locked_compensation=False,
        row_lock_projection=None,
    )

    programs = {}
    gcode_by_channel = {}
    for channel, contours in layers.items():
        check_cancelled(cancel_check)
        plan = plan_program(
            contours,
            locked_settings,
            cancel_check,
        )
        gcode = contours_to_gcode(
            contours,
            locked_settings,
            plan,
            {},
        )
        metrics = analyse_gcode(gcode, locked_settings)
        problems = preflight_problems(metrics)
        if int(metrics["over_tolerance"]) > 0:
            problems.append(
                "%d drawing moves exceed the %.3f mm path tolerance"
                % (
                    int(metrics["over_tolerance"]),
                    float(metrics["tolerance"]),
                )
            )
        if problems:
            raise ValueError(
                "%s layer fails the shared motion guard: %s"
                % (channel, "; ".join(problems))
            )
        programs[channel] = {
            "settings": locked_settings,
            "plan": plan,
            "gcode": gcode,
            "metrics": metrics,
        }
        gcode_by_channel[channel] = gcode

    set_identity = validate_program_set_identity(
        gcode_by_channel,
    )
    return {
        "schedule": schedule,
        "a_schedule_identity": identity,
        "set_identity": set_identity,
        "programs": programs,
    }
