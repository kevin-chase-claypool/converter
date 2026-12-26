"""Fiducial-ring decode/orbit and independent tape-check acceptance gates."""

from __future__ import annotations

from collections.abc import Mapping, Sequence
from dataclasses import asdict
import math
from pathlib import Path
from typing import Any

from ..geometry_tensors import Covariance2D
from .commissioning_contracts import (
    GUIDE_BY_ID,
    STATUS_FAIL,
    STATUS_PASS,
    STATUS_PENDING,
    TAPE_CHECK_SCHEMA,
    CommissioningPolicy,
    CommissioningStepResult,
    RingImageDecode,
    nonnegative_number as _nonnegative,
    window_detail,
)
from .fiducials import (
    OBSERVATION_SCHEMA,
    FiducialObservation,
    FiducialRegistrationError,
    audit_fiducial_observations,
    decode_tag36h11_image,
    fit_fiducial_registration,
    prototype_fiducial_layout,
)
from .models import finite, require_sha256, require_text


def decode_ring_image(
    image_path: str | Path,
    *,
    expected_layout=None,
) -> RingImageDecode:
    """Decode tag36h11 IDs when OpenCV contrib is available.

    No camera or motion action occurs. An unavailable decoder is represented
    as pending evidence rather than as a hardware or calibration failure.
    """

    layout = expected_layout or prototype_fiducial_layout()
    try:
        import cv2
    except ImportError:
        return RingImageDecode(
            status="unavailable",
            detector="opencv-aruco-apriltag36h11",
            missing_tag_ids=layout.tag_ids,
            reason="OpenCV contrib is not installed in this Python environment",
        )
    path = Path(image_path)
    image = cv2.imread(str(path))
    if image is None:
        return RingImageDecode(
            status="error",
            detector="opencv-aruco-apriltag36h11",
            missing_tag_ids=layout.tag_ids,
            reason="cannot read ring image: %s" % path.name,
        )
    try:
        detections = decode_tag36h11_image(image, expected_layout=layout)
    except (RuntimeError, ValueError) as error:
        return RingImageDecode(
            status="error",
            detector="opencv-aruco-apriltag36h11",
            image_width=int(image.shape[1]),
            image_height=int(image.shape[0]),
            missing_tag_ids=layout.tag_ids,
            reason=str(error),
        )
    counts: dict[str, int] = {}
    qualities: dict[str, float] = {}
    for detection in detections:
        counts[detection.tag_id] = counts.get(detection.tag_id, 0) + 1
        previous = qualities.get(detection.tag_id)
        qualities[detection.tag_id] = (
            detection.quality
            if previous is None
            else min(previous, detection.quality)
        )
    detected = set(counts)
    expected = set(layout.tag_ids)
    return RingImageDecode(
        status="decoded",
        detector="opencv-aruco-apriltag36h11",
        image_width=int(image.shape[1]),
        image_height=int(image.shape[0]),
        detected_tag_ids=tuple(detected),
        missing_tag_ids=tuple(expected - detected),
        duplicate_tag_ids=tuple(
            tag_id for tag_id, count in counts.items() if count > 1
        ),
        unexpected_tag_ids=tuple(detected - expected),
        minimum_quality=min(qualities.values()) if qualities else None,
    )


def observations_from_json(data: Any) -> tuple[FiducialObservation, ...]:
    """Parse the documented observation JSON into immutable records."""

    if isinstance(data, Mapping):
        raw = data.get("observations")
    else:
        raw = data
    if not isinstance(raw, Sequence) or isinstance(raw, (str, bytes, bytearray)):
        raise ValueError("ring observations must be a list or an object with observations")
    observations = []
    for index, item in enumerate(raw):
        if isinstance(item, FiducialObservation):
            observations.append(item)
            continue
        if not isinstance(item, Mapping):
            raise ValueError("ring observation %d must be an object" % index)
        if item.get("schema") not in (None, OBSERVATION_SCHEMA):
            raise ValueError("ring observation %d has an unsupported schema" % index)
        try:
            observations.append(
                FiducialObservation(
                    observation_id=item["observation_id"],
                    tag_id=item["tag_id"],
                    plane_x_mm=item["plane_x_mm"],
                    plane_y_mm=item["plane_y_mm"],
                    bed_angle_deg=item["bed_angle_deg"],
                    station_id=item["station_id"],
                    uncertainty_mm=item["uncertainty_mm"],
                    quality=item["quality"],
                    gantry_x_mm=item.get("gantry_x_mm", 0.0),
                    gantry_y_mm=item.get("gantry_y_mm", 0.0),
                    covariance_mm2=(
                        None
                        if item.get("covariance_mm2") is None
                        else Covariance2D.from_value(item["covariance_mm2"])
                    ),
                )
            )
        except (KeyError, TypeError, ValueError) as error:
            raise ValueError("ring observation %d is invalid: %s" % (index, error)) from error
    return tuple(observations)


def _normalise_ring_decode(value: Any) -> RingImageDecode | None:
    if value is None:
        return None
    if isinstance(value, RingImageDecode):
        return value
    if not isinstance(value, Mapping):
        raise ValueError("ring decode must be a RingImageDecode or object")
    return RingImageDecode(
        status=value.get("status"),
        detector=value.get("detector"),
        image_width=value.get("image_width", 0),
        image_height=value.get("image_height", 0),
        detected_tag_ids=tuple(value.get("detected_tag_ids") or ()),
        missing_tag_ids=tuple(value.get("missing_tag_ids") or ()),
        duplicate_tag_ids=tuple(value.get("duplicate_tag_ids") or ()),
        unexpected_tag_ids=tuple(value.get("unexpected_tag_ids") or ()),
        minimum_quality=value.get("minimum_quality"),
        reason=value.get("reason", ""),
    )


def evaluate_ring(
    ring_decode: Any,
    ring_observations: Any,
    policy: CommissioningPolicy,
) -> CommissioningStepResult:
    step_id = "fiducial_ring"
    guide = GUIDE_BY_ID[step_id]
    layout = prototype_fiducial_layout()
    evidence: dict[str, Any] = {
        "layout": layout.as_dict(),
        "fit_policy": asdict(policy.fiducial),
    }
    if ring_decode is None and ring_observations is None:
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            "No ring image decode or multi-angle tag observations have been supplied.",
            guide.pending_action,
            evidence,
        )
    image_blocking_reason = None
    try:
        decoded = _normalise_ring_decode(ring_decode)
    except (TypeError, ValueError) as error:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The ring image decode record is malformed.",
            guide.failure_action,
            {**evidence, "error": str(error)},
        )
    if decoded is not None:
        evidence["image_decode"] = decoded.as_dict()
        if decoded.status == "error":
            image_blocking_reason = decoded.reason or "ring image could not be decoded"
        elif decoded.status == "decoded":
            if decoded.missing_tag_ids:
                image_blocking_reason = "ring image is missing readable tags: %s" % ", ".join(
                    decoded.missing_tag_ids
                )
            elif decoded.duplicate_tag_ids:
                image_blocking_reason = "ring image contains duplicate tag IDs: %s" % ", ".join(
                    decoded.duplicate_tag_ids
                )
            elif decoded.unexpected_tag_ids:
                image_blocking_reason = "ring image contains unexpected tag IDs: %s" % ", ".join(
                    decoded.unexpected_tag_ids
                )
            elif len(decoded.detected_tag_ids) != len(layout.tag_ids):
                image_blocking_reason = "ring image did not decode the complete 20-tag set"
        elif decoded.status == "unavailable":
            evidence["image_decode_note"] = decoded.reason
    if ring_observations is None:
        if image_blocking_reason:
            return CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                image_blocking_reason + ".",
                guide.failure_action,
                evidence,
            )
        summary = (
            "All 20 ring tags decoded in the supplied image, but no multi-angle orbit fit has been supplied."
            if decoded is not None
            and decoded.status == "decoded"
            and not image_blocking_reason
            else "Ring pose evidence is not complete yet."
        )
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            summary,
            "Capture B00-B19 across bed angles in the calibrated observation plane and supply FiducialObservation JSON.",
            evidence,
        )
    try:
        observations = observations_from_json(ring_observations)
        audit = audit_fiducial_observations(observations, layout, policy.fiducial)
        evidence["observation_audit"] = audit.as_dict()
    except (TypeError, ValueError) as error:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The ring observations are malformed or cannot be audited.",
            guide.failure_action,
            {**evidence, "error": str(error)},
        )
    if not audit.valid:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "Ring observations failed: %s." % ", ".join(audit.reasons),
            guide.failure_action,
            evidence,
        )
    try:
        fit = fit_fiducial_registration(observations, layout, policy.fiducial)
    except FiducialRegistrationError as error:
        evidence["fit_reasons"] = list(error.reasons)
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "Ring orbit fit failed: %s." % ", ".join(error.reasons),
            guide.failure_action,
            evidence,
        )
    evidence["fit"] = fit.as_dict()
    evidence["covariance_weighting"] = {
        "full_covariance_observation_count": fit.full_covariance_observation_count,
        "scalar_fallback_observation_count": (
            fit.observation_count - fit.full_covariance_observation_count
        ),
        "frame": "calibrated observation plane; covariance is R*C*R^T when rotated",
    }
    radii = []
    angular_errors = []
    for observation in observations:
        dx_mm = observation.plane_x_mm - fit.center_x_mm
        dy_mm = observation.plane_y_mm - fit.center_y_mm
        radii.append(math.hypot(dx_mm, dy_mm))
        observed_angle = math.degrees(math.atan2(dy_mm, dx_mm))
        tag = layout.tag(observation.tag_id)
        predicted_angle = (
            tag.nominal_pose_angle_deg
            + observation.bed_angle_deg
            + fit.rotation_offset_deg
        )
        delta = ((observed_angle - predicted_angle + 180.0) % 360.0) - 180.0
        angular_errors.append(abs(delta))
    nominal_radius = layout.tags[0].center_radius_mm
    radial_squared = sum((radius - nominal_radius) ** 2 for radius in radii)
    evidence["orbit_summary"] = {
        "nominal_center_radius_mm": nominal_radius,
        "observed_radius_mean_mm": sum(radii) / len(radii),
        "observed_radius_min_mm": min(radii),
        "observed_radius_max_mm": max(radii),
        "radial_rms_from_nominal_mm": (radial_squared / len(radii)) ** 0.5,
        "angular_rms_deg": (
            sum(error * error for error in angular_errors) / len(angular_errors)
        )
        ** 0.5,
        "maximum_absolute_angular_error_deg": max(angular_errors),
    }
    evidence["accepted"] = True
    if image_blocking_reason:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            image_blocking_reason + " despite an otherwise passing orbit fit.",
            guide.failure_action,
            evidence,
        )
    return CommissioningStepResult.create(
        step_id,
        STATUS_PASS,
        "Ring fit accepted from %d observations across %d bed angles (%.3f mm RMS, %.3f deg rotation sigma, %.3f mm mean orbit radius%s)."
        % (
            fit.observation_count,
            len(fit.distinct_bed_angles_deg),
            fit.rms_mm,
            fit.rotation_sigma_deg,
            evidence["orbit_summary"]["observed_radius_mean_mm"],
            ", %d full-covariance weights" % fit.full_covariance_observation_count
            if fit.full_covariance_observation_count
            else "",
        ),
        "Ring reference is commissioned for this installation; next re-observe the independent A-D checkpoints.",
        evidence,
    )


def evaluate_tape(
    tape_check: Any,
    policy: CommissioningPolicy,
) -> CommissioningStepResult:
    step_id = "independent_tape_check"
    guide = GUIDE_BY_ID[step_id]
    if tape_check is None:
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            "No independent post-ring A-D checkpoint record has been supplied.",
            guide.pending_action,
            {"checkpoint_record_supplied": False},
        )
    if not isinstance(tape_check, Mapping):
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The tape checkpoint record is not a JSON object.",
            guide.failure_action,
            {"checkpoint_record_supplied": True, "error": "record is not an object"},
        )
    try:
        if tape_check.get("schema") != TAPE_CHECK_SCHEMA:
            raise ValueError("tape checkpoint record has an unsupported schema")
        if tape_check.get("independent_of_ring_fit") is not True:
            raise ValueError("record must declare independent_of_ring_fit: true")
        pre_ring_hash = tape_check.get("pre_ring_session_sha256")
        if pre_ring_hash is not None:
            pre_ring_hash = require_sha256(pre_ring_hash, "pre-ring session SHA-256")
        raw_points = tape_check.get("checkpoints")
        if not isinstance(raw_points, list):
            raise ValueError("tape checkpoint record needs a checkpoints list")
        rows = []
        seen = set()
        for index, item in enumerate(raw_points):
            if not isinstance(item, Mapping):
                raise ValueError("checkpoint %d is not an object" % index)
            label = require_text(item.get("label"), "checkpoint label").upper()
            if label in seen:
                raise ValueError("duplicate checkpoint label %s" % label)
            seen.add(label)
            expected_x = finite(
                item.get("expected_plane_x_mm"), "expected plane X"
            )
            expected_y = finite(
                item.get("expected_plane_y_mm"), "expected plane Y"
            )
            observed_x = finite(
                item.get("observed_plane_x_mm"), "observed plane X"
            )
            observed_y = finite(
                item.get("observed_plane_y_mm"), "observed plane Y"
            )
            uncertainty = _nonnegative(
                item.get("uncertainty_mm", 0.0), "checkpoint uncertainty"
            )
            residual_x = observed_x - expected_x
            residual_y = observed_y - expected_y
            rows.append(
                {
                    "label": label,
                    "expected_plane_mm": [expected_x, expected_y],
                    "observed_plane_mm": [observed_x, observed_y],
                    "residual_plane_mm": [residual_x, residual_y],
                    "error_mm": (residual_x * residual_x + residual_y * residual_y)
                    ** 0.5,
                    "uncertainty_mm": uncertainty,
                }
            )
        required = set(policy.required_tape_labels)
        missing = sorted(required - seen)
        extra = sorted(seen - required)
        if missing:
            raise ValueError("missing checkpoint labels: %s" % ", ".join(missing))
        if extra:
            raise ValueError("unexpected checkpoint labels: %s" % ", ".join(extra))
        rows.sort(key=lambda row: row["label"])
        rms = (sum(row["error_mm"] ** 2 for row in rows) / len(rows)) ** 0.5
        maximum = max(row["error_mm"] for row in rows)
    except (TypeError, ValueError) as error:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The independent tape checkpoint record is invalid: %s."
            % window_detail(error),
            guide.failure_action,
            {"checkpoint_record_supplied": True, "error": str(error)},
        )
    passed = (
        rms <= policy.maximum_tape_rms_mm
        and maximum <= policy.maximum_tape_error_mm
    )
    evidence = {
        "checkpoints": rows,
        "summary": {"rms_mm": rms, "max_error_mm": maximum},
        "limits": {
            "maximum_rms_mm": policy.maximum_tape_rms_mm,
            "maximum_max_error_mm": policy.maximum_tape_error_mm,
        },
        "pre_ring_session_sha256": pre_ring_hash,
        "independence": (
            "operator declares a post-ring re-observation that was not used to fit the ring; "
            "the tool records this assertion but cannot prove physical separation"
        ),
        "used_for_ring_fit": False,
    }
    if not passed:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "Independent tape check failed: %.3f mm RMS, %.3f mm maximum."
            % (rms, maximum),
            guide.failure_action,
            evidence,
        )
    return CommissioningStepResult.create(
        step_id,
        STATUS_PASS,
        "Independent A-D re-observation agrees to %.3f mm RMS, %.3f mm maximum."
        % (rms, maximum),
        "Acceptance checks are complete; retain this bundle with the installation record.",
        evidence,
    )
__all__ = [
    "decode_ring_image",
    "evaluate_ring",
    "evaluate_tape",
    "observations_from_json",
]
