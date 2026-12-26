"""Camera readiness, framing, stability and intrinsics acceptance gates."""

from __future__ import annotations

from collections.abc import Mapping
from datetime import datetime
from pathlib import Path
from typing import Any
from urllib.parse import urlsplit

from .camera_model import (
    CAMERA_MODEL_SCHEMA,
    CameraCalibrationResult,
    CameraIntrinsics,
)
from .color_stability import STABILITY_SCHEMA, evaluate_stability
from .commissioning_contracts import (
    GUIDE_BY_ID,
    STATUS_FAIL,
    STATUS_PASS,
    STATUS_PENDING,
    SUPPORTED_SENSORS,
    CommissioningPolicy,
    CommissioningStepResult,
    EvidenceReference,
    chip_id as _chip_id,
    nonnegative_number as _nonnegative_number,
    parse_utc as _parse_utc,
    positive_integer as _positive_integer,
    window_detail,
)
from .models import (
    finite,
    require_sha256,
    require_text,
    sha256_bytes,
    sha256_canonical,
)
from .still_capture import CAPTURE_SCHEMA, CameraStillRecord


def _camera_view(payload: Any) -> dict[str, Any] | tuple[str, str]:
    if not isinstance(payload, Mapping):
        return ("invalid", "camera status must be a JSON object")
    view: Mapping[str, Any] = payload
    if (
        isinstance(payload.get("camera"), Mapping)
        and payload["camera"].get("state") is not None
    ):
        view = payload["camera"]
    return dict(view)


def evaluate_camera_detection(payload: Any) -> tuple[CommissioningStepResult, dict | None]:
    step_id = "camera_detection"
    guide = GUIDE_BY_ID[step_id]
    if payload is None:
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_PENDING,
                "No camera status has been supplied yet.",
                guide.pending_action,
                {"status_supplied": False},
            ),
            None,
        )
    parsed = _camera_view(payload)
    if isinstance(parsed, tuple):
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                "The camera status evidence is not readable JSON.",
                guide.failure_action,
                {"status_supplied": True, "error": parsed[1]},
            ),
            None,
        )
    view = parsed
    adapter_state = view.get("connectionState")
    if isinstance(adapter_state, str):
        state = adapter_state.strip()
        fresh = view.get("isFresh")
        sources = view.get("sources")
        first = sources[0] if isinstance(sources, list) and sources else {}
        resolution = {}
        if isinstance(first, Mapping):
            candidate = first.get("currentResolution")
            if isinstance(candidate, Mapping):
                resolution = {
                    "width": candidate.get("width"),
                    "height": candidate.get("height"),
                }
        normalized = {
            "source": "normalized-camera-adapter",
            "state": state,
            "ready": state == "Ready" and fresh is not False,
            "sensor": None,
            "sensor_chip_id": None,
            "width": resolution.get("width"),
            "height": resolution.get("height"),
            "low_luma_guard_enabled": None,
        }
        if state != "Ready" or fresh is False:
            return (
                CommissioningStepResult.create(
                    step_id,
                    STATUS_FAIL,
                    "The camera adapter reports %s%s."
                    % (state or "unknown", "" if fresh is not False else " and stale"),
                    guide.failure_action,
                    {"normalized": normalized},
                ),
                normalized,
            )
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_PENDING,
                "The camera adapter is Ready, but normalized status omits sensor identity.",
                "Query the ESP32-P4 directly at /camera/status and supply that JSON.",
                {"normalized": normalized},
            ),
            normalized,
        )

    ready = view.get("ready")
    state = str(view.get("state") or "").strip()
    raw_sensor = view.get("sensor")
    sensor = str(raw_sensor).strip().upper() if raw_sensor is not None else ""
    chip_raw = view.get("sensor_chip_id")
    chip = _chip_id(chip_raw)
    width = view.get("width")
    height = view.get("height")
    guard = view.get("low_luma_guard_enabled")
    normalized = {
        "source": "direct-status",
        "state": state or None,
        "ready": ready if isinstance(ready, bool) else None,
        "sensor": sensor or None,
        "sensor_chip_id": chip,
        "sensor_chip_id_hex": ("0x%04x" % chip) if chip is not None else None,
        "width": int(width) if isinstance(width, (int, float)) and not isinstance(width, bool) else None,
        "height": int(height) if isinstance(height, (int, float)) and not isinstance(height, bool) else None,
        "low_luma_guard_enabled": guard if isinstance(guard, bool) else None,
        "frames_encoded": view.get("frames_encoded"),
        "last_jpeg_bytes": view.get("last_jpeg_bytes"),
        "detail": view.get("detail"),
    }
    if ready is not True and state.lower() != "ready":
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                "The camera is not ready%s."
                % (": %s" % window_detail(view.get("detail")) if view.get("detail") else ""),
                guide.failure_action,
                {"normalized": normalized},
            ),
            normalized,
        )
    if not sensor:
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_PENDING,
                "The camera reports ready, but this payload does not identify the sensor.",
                "Supply the ESP32-P4 /camera/status JSON from firmware with sensor identification.",
                {"normalized": normalized},
            ),
            normalized,
        )
    if sensor not in SUPPORTED_SENSORS:
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                "Unsupported camera sensor %s reported." % sensor,
                guide.failure_action,
                {"normalized": normalized},
            ),
            normalized,
        )
    expected_chip = SUPPORTED_SENSORS[sensor]
    if chip is None:
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_PENDING,
                "%s was named, but its chip ID was not supplied." % sensor,
                "Update/query the ESP32-P4 camera firmware and supply sensor_chip_id.",
                {"normalized": normalized},
            ),
            normalized,
        )
    if chip != expected_chip:
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                "%s was named, but chip ID 0x%04x does not match 0x%04x."
                % (sensor, chip, expected_chip),
                guide.failure_action,
                {"normalized": normalized},
            ),
            normalized,
        )
    if normalized["width"] is None or normalized["height"] is None or (
        normalized["width"] < 1 or normalized["height"] < 1
    ):
        return (
            CommissioningStepResult.create(
                step_id,
                STATUS_PENDING,
                "%s is ready, but valid image dimensions were not supplied." % sensor,
                "Supply a complete /camera/status payload with width and height.",
                {"normalized": normalized},
            ),
            normalized,
        )
    guard_text = (
        "low-luma guard on"
        if normalized["low_luma_guard_enabled"] is True
        else "low-luma guard off"
        if normalized["low_luma_guard_enabled"] is False
        else "low-luma guard not reported"
    )
    return (
        CommissioningStepResult.create(
            step_id,
            STATUS_PASS,
            "%s detected (chip 0x%04x) at %dx%d; %s."
            % (
                sensor,
                chip,
                normalized["width"],
                normalized["height"],
                guard_text,
            ),
            "Continue to a checksummed full-resolution still and framing check.",
            {"normalized": normalized},
        ),
        normalized,
    )


def evaluate_preview_and_framing(
    still_record: Any,
    still_image_path: str | Path | None,
    framing_attestation: Mapping[str, Any] | None,
    camera_normalized: Mapping[str, Any] | None,
    generated_at: datetime,
    policy: CommissioningPolicy,
    references: list[EvidenceReference],
) -> CommissioningStepResult:
    step_id = "preview_and_framing"
    guide = GUIDE_BY_ID[step_id]
    if still_record is None:
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            "No checksummed full-resolution still has been supplied.",
            guide.pending_action,
            {"still_supplied": False},
        )
    if isinstance(still_record, CameraStillRecord):
        record = still_record.as_dict()
    elif isinstance(still_record, Mapping):
        record = dict(still_record)
    else:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The still-capture record is not an object.",
            guide.failure_action,
            {"still_supplied": True, "error": "capture record is not a JSON object"},
        )
    try:
        if record.get("schema") not in (None, CAPTURE_SCHEMA):
            raise ValueError("still capture has an unsupported schema")
        source_url = require_text(record.get("source_url"), "still source URL")
        captured_at = _parse_utc(record.get("captured_at"), "still captured_at")
        expected_sha = require_sha256(record.get("image_sha256"), "still SHA-256")
        expected_width = _positive_integer(record.get("image_width"), "still width")
        expected_height = _positive_integer(record.get("image_height"), "still height")
        byte_count = _positive_integer(record.get("byte_count"), "still byte count")
        image_text = still_image_path or record.get("image_path")
        if not isinstance(image_text, (str, Path)) or not str(image_text).strip():
            raise ValueError("still image path is missing")
        image_path = Path(image_text)
        source_path = urlsplit(source_url).path.lower()
        if (
            source_path.endswith("/stream")
            or "preview" in source_path
            or record.get("preview_transcoded") is True
        ):
            raise ValueError("preview stream image cannot be used as metrology evidence")
        age = (generated_at - captured_at).total_seconds()
        if age < -policy.maximum_still_future_skew_seconds:
            raise ValueError("still timestamp is in the future")
        if age > policy.maximum_still_age_seconds:
            raise ValueError("still is older than the configured freshness window")
        data = image_path.read_bytes()
    except (OSError, ValueError) as error:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The full-resolution still could not be verified: %s."
            % window_detail(error),
            guide.failure_action,
            {"still_supplied": True, "error": str(error)},
        )
    actual_sha = sha256_bytes(data)
    references.append(
        EvidenceReference(
            kind="still_image",
            source=image_path.name,
            sha256=actual_sha,
            byte_count=len(data),
            canonical=False,
        )
    )
    if actual_sha != expected_sha:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The still image SHA-256 is different from its capture record.",
            guide.failure_action,
            {"capture_record": record, "actual_sha256": actual_sha},
        )
    if len(data) != byte_count:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The still image size is different from its capture record.",
            guide.failure_action,
            {"capture_record": record, "actual_byte_count": len(data)},
        )
    try:
        from PIL import Image

        with Image.open(image_path) as image:
            image.load()
            actual_width, actual_height = image.size
            actual_format = str(image.format or "")
    except Exception as error:  # malformed external image is failed evidence
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The still image could not be decoded.",
            guide.failure_action,
            {"capture_record": record, "error": str(error)},
        )
    if actual_format.upper() != "JPEG":
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The still image is %s rather than JPEG." % (actual_format or "unknown"),
            guide.failure_action,
            {"capture_record": record, "actual_format": actual_format},
        )
    if (actual_width, actual_height) != (expected_width, expected_height):
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The decoded still dimensions disagree with the capture record.",
            guide.failure_action,
            {
                "capture_record": record,
                "actual_width": actual_width,
                "actual_height": actual_height,
            },
        )
    if camera_normalized and camera_normalized.get("width") and camera_normalized.get(
        "height"
    ):
        if (
            camera_normalized["width"],
            camera_normalized["height"],
        ) != (actual_width, actual_height):
            return CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                "The still dimensions disagree with the current camera status.",
                guide.failure_action,
                {
                    "still": [actual_width, actual_height],
                    "camera_status": [
                        camera_normalized["width"],
                        camera_normalized["height"],
                    ],
                },
            )
    still_summary = {
        "schema": CAPTURE_SCHEMA,
        "source_url": source_url,
        "captured_at": record.get("captured_at"),
        "image_sha256": actual_sha,
        "byte_count": len(data),
        "width": actual_width,
        "height": actual_height,
        "format": actual_format,
        "motion_commanded": False,
    }
    if framing_attestation is None:
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            "The still is valid, but bed framing has not been confirmed.",
            "Inspect the still and supply the four framing answers.",
            {"still": still_summary, "framing_supplied": False},
        )
    if not isinstance(framing_attestation, Mapping):
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The framing attestation is not an object.",
            guide.failure_action,
            {"still": still_summary, "error": "framing is not a JSON object"},
        )
    required_answers = (
        "bed_center_visible",
        "outer_ring_region_visible",
        "image_orientation_confirmed",
        "lens_unobstructed",
    )
    answers: dict[str, bool] = {}
    unknown = []
    for key in required_answers:
        value = framing_attestation.get(key)
        if value is True or value is False:
            answers[key] = value
        elif value is None:
            unknown.append(key)
        else:
            return CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                "Framing answer %s must be true or false." % key,
                guide.failure_action,
                {"still": still_summary, "invalid_answer": key},
            )
    extra = sorted(
        set(framing_attestation)
        - set(required_answers)
        - {"working_distance_mm", "notes"}
    )
    if extra:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The framing attestation contains unsupported fields.",
            guide.failure_action,
            {"still": still_summary, "unsupported_fields": extra},
        )
    working_distance = framing_attestation.get("working_distance_mm")
    validated_distance = None
    if working_distance is not None:
        try:
            validated_distance = finite(working_distance, "working distance")
            if validated_distance <= 0.0:
                raise ValueError("working distance must be positive")
        except ValueError as error:
            return CommissioningStepResult.create(
                step_id,
                STATUS_FAIL,
                "The working distance is invalid.",
                guide.failure_action,
                {"still": still_summary, "error": str(error)},
            )
    evidence = {
        "still": still_summary,
        "framing": {
            "basis": "operator_attestation",
            "answers": answers,
            "working_distance_mm": validated_distance,
            "notes": str(framing_attestation.get("notes") or ""),
        },
    }
    if unknown:
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            "Some framing answers are still missing.",
            "Answer: %s." % ", ".join(unknown),
            evidence,
        )
    failed = [key for key in required_answers if answers[key] is False]
    if failed:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "Framing failed: %s." % ", ".join(failed),
            guide.failure_action,
            evidence,
        )
    return CommissioningStepResult.create(
        step_id,
        STATUS_PASS,
        "Fresh %dx%d full-resolution still verified; framing confirmed%s."
        % (
            actual_width,
            actual_height,
            " at %.1f mm working distance" % validated_distance
            if validated_distance is not None
            else "",
        ),
        "Next confirm temporal brightness and neutral color stability.",
        evidence,
    )


def evaluate_stability_report(
    report: Any,
    policy: CommissioningPolicy,
    camera_normalized: Mapping[str, Any] | None,
) -> CommissioningStepResult:
    step_id = "brightness_color_stability"
    guide = GUIDE_BY_ID[step_id]
    if report is None:
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            "No brightness/color stability report has been supplied.",
            guide.pending_action,
            {"report_supplied": False},
        )
    if not isinstance(report, Mapping):
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The stability report is not a JSON object.",
            guide.failure_action,
            {"report_supplied": True, "error": "report is not an object"},
        )
    sensor = (
        camera_normalized.get("sensor")
        if isinstance(camera_normalized, Mapping)
        else None
    )
    guard = (
        camera_normalized.get("low_luma_guard_enabled")
        if isinstance(camera_normalized, Mapping)
        else None
    )
    try:
        if report.get("schema") != STABILITY_SCHEMA:
            raise ValueError("stability report has an unsupported schema")
        summary = report.get("summary")
        if not isinstance(summary, Mapping):
            raise ValueError("stability report has no summary object")
        sample_count = _positive_integer(summary.get("sample_count"), "sample_count")
        if sample_count < policy.minimum_stability_samples:
            raise ValueError("stability report has too few samples")
        numeric = {}
        for key in (
            "neutral_luma_min",
            "neutral_luma_max",
            "neutral_luma_range",
            "red_green_ratio_range",
            "blue_green_ratio_range",
            "jpeg_bytes_min",
            "jpeg_bytes_max",
        ):
            numeric[key] = _nonnegative_number(summary.get(key), key)
        if numeric["neutral_luma_max"] < numeric["neutral_luma_min"]:
            raise ValueError("neutral luma maximum is below its minimum")
        if numeric["jpeg_bytes_min"] < 1 or numeric["jpeg_bytes_max"] < numeric[
            "jpeg_bytes_min"
        ]:
            raise ValueError("JPEG byte summary is invalid")
        samples = report.get("samples")
        if samples is not None and (
            not isinstance(samples, list) or len(samples) != sample_count
        ):
            raise ValueError("sample rows disagree with summary sample_count")
        verdict = evaluate_stability(
            dict(summary),
            minimum_neutral_luma=policy.stability.minimum_neutral_luma,
            maximum_luma_range=policy.stability.maximum_luma_range,
            maximum_red_green_range=policy.stability.maximum_red_green_range,
            maximum_blue_green_range=policy.stability.maximum_blue_green_range,
        )
        supplied_verdict = report.get("verdict")
        if supplied_verdict is not None:
            if not isinstance(supplied_verdict, Mapping) or not isinstance(
                supplied_verdict.get("passed"), bool
            ):
                raise ValueError("supplied stability verdict is malformed")
            if supplied_verdict["passed"] != verdict["passed"]:
                raise ValueError(
                    "supplied stability verdict disagrees with the guide thresholds"
                )
    except (TypeError, ValueError) as error:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "The stability report is malformed or inconsistent: %s."
            % window_detail(error),
            guide.failure_action,
            {"report_supplied": True, "error": str(error)},
        )
    guard_note = (
        "The OV5647 low-luma guard is not a requirement for IMX477."
        if sensor == "IMX477"
        else "No sensor-specific guard substitution was made."
    )
    evidence = {
        "summary": dict(summary),
        "verdict": verdict,
        "sensor": sensor,
        "low_luma_guard_enabled": guard,
        "guard_note": guard_note,
        "threshold_scope": "configured bring-up gate, not approved production tolerance",
    }
    if not verdict["passed"]:
        failed = [name for name, passed in verdict["checks"].items() if not passed]
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "Stability failed: %s." % ", ".join(failed),
            guide.failure_action,
            evidence,
        )
    return CommissioningStepResult.create(
        step_id,
        STATUS_PASS,
        "%d frames stayed within all luma and neutral-color range gates."
        % sample_count,
        "Next prove focus and lens geometry with checkerboards.",
        evidence,
    )


def evaluate_calibration(
    calibration: Any,
    ruler_observations: Any,
    camera_normalized: Mapping[str, Any] | None,
    policy: CommissioningPolicy,
) -> CommissioningStepResult:
    step_id = "focus_lens_and_intrinsics"
    guide = GUIDE_BY_ID[step_id]
    if calibration is None:
        return CommissioningStepResult.create(
            step_id,
            STATUS_PENDING,
            "No checkerboard camera calibration has been supplied.",
            guide.pending_action,
            {"calibration_supplied": False},
        )
    try:
        if isinstance(calibration, CameraCalibrationResult):
            raw = calibration.as_dict()
        elif isinstance(calibration, Mapping):
            raw = dict(calibration)
        else:
            raise ValueError("calibration must be a CameraCalibrationResult object")
        raw_intrinsics = raw.get("intrinsics")
        if not isinstance(raw_intrinsics, Mapping):
            raise ValueError("calibration has no intrinsics object")
        if raw_intrinsics.get("schema") != CAMERA_MODEL_SCHEMA:
            raise ValueError("camera intrinsics have an unsupported schema")
        intrinsics = CameraIntrinsics.from_dict(dict(raw_intrinsics))
        rms = _nonnegative_number(
            raw.get("rms_reprojection_error_px"), "rms_reprojection_error_px"
        )
        view_count = _positive_integer(raw.get("view_count"), "view_count")
        columns = _positive_integer(raw.get("pattern_columns"), "pattern_columns")
        rows = _positive_integer(raw.get("pattern_rows"), "pattern_rows")
        square = finite(raw.get("square_size_mm"), "square_size_mm")
        if square <= 0.0:
            raise ValueError("square_size_mm must be positive")
        if view_count < policy.minimum_checkerboard_views:
            raise ValueError(
                "only %d checkerboard views; need %d"
                % (view_count, policy.minimum_checkerboard_views)
            )
        if (
            columns < policy.minimum_checkerboard_columns
            or rows < policy.minimum_checkerboard_rows
        ):
            raise ValueError("checkerboard pattern has too few inner corners")
        if rms > policy.maximum_camera_reprojection_rms_px:
            raise ValueError(
                "RMS %.4f px exceeds %.4f px"
                % (rms, policy.maximum_camera_reprojection_rms_px)
            )
        if camera_normalized and camera_normalized.get("width") and camera_normalized.get(
            "height"
        ):
            if (
                intrinsics.image_width,
                intrinsics.image_height,
            ) != (
                camera_normalized["width"],
                camera_normalized["height"],
            ):
                raise ValueError(
                    "calibration image size disagrees with current camera status"
                )
        ruler_rows = []
        if ruler_observations is not None:
            if not isinstance(ruler_observations, list):
                raise ValueError("ruler observations must be a list")
            for index, item in enumerate(ruler_observations):
                if not isinstance(item, Mapping):
                    raise ValueError("ruler observation %d is not an object" % index)
                location = require_text(item.get("location"), "ruler location")
                pixels_per_mm = finite(item.get("pixels_per_mm"), "pixels_per_mm")
                if pixels_per_mm <= 0.0:
                    raise ValueError("ruler pixels_per_mm must be positive")
                ruler_rows.append(
                    {"location": location, "pixels_per_mm": pixels_per_mm}
                )
    except (KeyError, TypeError, ValueError) as error:
        return CommissioningStepResult.create(
            step_id,
            STATUS_FAIL,
            "Checkerboard calibration rejected: %s." % window_detail(error),
            guide.failure_action,
            {"calibration_supplied": True, "error": str(error)},
        )
    normalized = {
        **raw,
        "intrinsics": intrinsics.as_dict(),
        "rms_reprojection_error_px": rms,
        "view_count": view_count,
        "pattern_columns": columns,
        "pattern_rows": rows,
        "square_size_mm": square,
    }
    evidence = {
        "calibration": normalized,
        "calibration_sha256": sha256_canonical(normalized),
        "intrinsics_sha256": intrinsics.sha256,
        "ruler_observations": ruler_rows,
        "focus_advice": "Lock focus mechanically after calibration and recapture if it changes.",
    }
    return CommissioningStepResult.create(
        step_id,
        STATUS_PASS,
        "Camera model accepted from %d views at %.3f px RMS (%dx%d, fx %.2f, fy %.2f)."
        % (
            view_count,
            rms,
            intrinsics.image_width,
            intrinsics.image_height,
            intrinsics.fx,
            intrinsics.fy,
        ),
        "Next prove the B00-B19 ring is readable and fits its physical orbit.",
        evidence,
    )


__all__ = [
    "evaluate_calibration",
    "evaluate_camera_detection",
    "evaluate_preview_and_framing",
    "evaluate_stability_report",
]
