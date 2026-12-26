"""Guided camera and fiducial-ring bring-up with explicit acceptance gates.

This module turns existing camera, color-stability, intrinsics, tag-decode and
ring-fit evidence into one plain-language checklist and a checksummed
installation bundle. It is deliberately offline: it imports no transport,
controller, planner, G-code or calibration-store code and can never command
motion or activate a compensation mesh.
"""

from __future__ import annotations

from collections.abc import Mapping, Sequence
import json
from pathlib import Path
import platform
from typing import Any

from .commissioning_camera import (
    evaluate_calibration,
    evaluate_camera_detection,
    evaluate_preview_and_framing,
    evaluate_stability_report,
)
from .commissioning_contracts import (
    AUTHORITY,
    BUNDLE_NAME,
    BUNDLE_SCHEMA,
    BUNDLE_STATES,
    GUIDE_STEPS,
    GUIDE_VERSION,
    POST_PRINT_UPDATE_PATH,
    STATE_ACCEPTED,
    STATE_BLOCKED,
    STATE_INCOMPLETE,
    STATE_PROVISIONAL,
    STATE_RING_CALIBRATED,
    STATUS_FAIL,
    STATUS_PASS,
    STATUS_PENDING,
    SUPPORTED_SENSORS,
    TAPE_CHECK_SCHEMA,
    CommissioningPolicy,
    CommissioningStepResult,
    EvidenceReference,
    GuideStep,
    InstallationBundle,
    RingImageDecode,
    append_evidence as _append_evidence,
    file_evidence_reference,
    parse_utc as _parse_utc,
    utc_now as _utc_now,
)
from .commissioning_ring import (
    decode_ring_image,
    evaluate_ring,
    evaluate_tape,
    observations_from_json,
)
from .models import canonical_json, require_text


def build_installation_bundle(
    *,
    name: str = "camera-ring-bringup",
    generated_at: str | None = None,
    camera_status: Any = None,
    health: Any = None,
    still_record: Any = None,
    still_image_path: str | Path | None = None,
    framing_attestation: Mapping[str, Any] | None = None,
    stability_report: Any = None,
    calibration_result: Any = None,
    ruler_observations: Any = None,
    ring_decode: Any = None,
    ring_observations: Any = None,
    tape_check: Any = None,
    hardware_metadata: Mapping[str, Any] | None = None,
    versions: Mapping[str, Any] | None = None,
    policy: CommissioningPolicy | None = None,
    evidence_sources: Sequence[EvidenceReference] = (),
) -> InstallationBundle:
    """Evaluate all six bring-up gates and return one immutable bundle."""

    policy = policy or CommissioningPolicy()
    if not isinstance(name, str) or not BUNDLE_NAME.fullmatch(name):
        raise ValueError(
            "installation name must be 1-80 letters, digits, dots, underscores or hyphens"
        )
    generated_text = generated_at or _utc_now()
    generated = _parse_utc(generated_text, "generated_at")
    normalized_generated = generated.isoformat().replace("+00:00", "Z")
    references = []
    for reference in evidence_sources:
        if not isinstance(reference, EvidenceReference):
            raise TypeError("evidence_sources must contain EvidenceReference records")
        references.append(reference)
    _append_evidence(references, "camera_status", camera_status)
    _append_evidence(references, "health", health)
    _append_evidence(references, "still_record", still_record)
    _append_evidence(references, "framing_attestation", framing_attestation)
    _append_evidence(references, "stability_report", stability_report)
    _append_evidence(references, "calibration_result", calibration_result)
    _append_evidence(references, "ruler_observations", ruler_observations)
    _append_evidence(references, "ring_decode", ring_decode)
    _append_evidence(references, "ring_observations", ring_observations)
    _append_evidence(references, "tape_check", tape_check)
    _append_evidence(references, "hardware_metadata", hardware_metadata)

    camera_result, camera_normalized = evaluate_camera_detection(camera_status)
    preview_result = evaluate_preview_and_framing(
        still_record,
        still_image_path,
        framing_attestation,
        camera_normalized,
        generated,
        policy,
        references,
    )
    stability_result = evaluate_stability_report(
        stability_report, policy, camera_normalized
    )
    calibration_step = evaluate_calibration(
        calibration_result,
        ruler_observations,
        camera_normalized,
        policy,
    )
    ring_result = evaluate_ring(ring_decode, ring_observations, policy)
    tape_result = evaluate_tape(tape_check, policy)
    results = (
        camera_result,
        preview_result,
        stability_result,
        calibration_step,
        ring_result,
        tape_result,
    )
    statuses = {result.step_id: result.status for result in results}
    failed = [result for result in results if result.status == STATUS_FAIL]
    camera_ids = (
        "camera_detection",
        "preview_and_framing",
        "brightness_color_stability",
        "focus_lens_and_intrinsics",
    )
    camera_ready = all(statuses[step_id] == STATUS_PASS for step_id in camera_ids)
    if failed:
        overall = STATE_BLOCKED
        summary = "Bring-up blocked: %s failed." % ", ".join(
            result.title for result in failed
        )
    elif camera_ready and ring_result.status == STATUS_PASS and tape_result.status == STATUS_PASS:
        overall = STATE_ACCEPTED
        summary = (
            "Installation accepted: camera, optics, fiducial ring and independent "
            "tape checks all passed."
        )
    elif camera_ready and ring_result.status == STATUS_PASS:
        overall = STATE_RING_CALIBRATED
        summary = (
            "Ring calibrated: the physical ring reference is accepted; the independent "
            "A-D checkpoint is still pending."
        )
    elif camera_ready and ring_result.status == STATUS_PENDING:
        overall = STATE_PROVISIONAL
        summary = (
            "Provisional camera ready: camera checks passed without a commissioned ring. "
            "Recognition only; no physical ring angle or mesh update."
        )
    else:
        overall = STATE_INCOMPLETE
        remaining = sum(result.status != STATUS_PASS for result in results)
        summary = (
            "Bring-up incomplete: %d check%s still need evidence; no physical ring "
            "angle claim or mesh update is permitted."
            % (remaining, "" if remaining == 1 else "s")
        )
    next_action = (
        "No further bring-up action; retain this bundle with the installation record and recapture after any hardware change."
        if overall == STATE_ACCEPTED
        else next(result.action for result in results if result.status != STATUS_PASS)
    )
    if overall in (STATE_RING_CALIBRATED, STATE_ACCEPTED):
        angle_reference = {
            "state": "commissioned_ring_relative_fit",
            "absolute_angular_truth": False,
            "note": (
                "The fit commissions this optical/ring installation in its calibrated "
                "observation plane; it is not an independent measurement of absolute angle."
            ),
        }
    else:
        angle_reference = {
            "state": "not_commissioned",
            "absolute_angular_truth": False,
            "note": "Do not claim physical ring angles or feed a mesh candidate from this installation.",
        }
    version_record: dict[str, str] = {
        "commissioning_bundle_schema": BUNDLE_SCHEMA,
        "commissioning_guide_version": GUIDE_VERSION,
        "python": platform.python_version(),
        "esp32p4_firmware": "unknown",
    }
    if isinstance(health, Mapping):
        candidate_version = health.get("version")
        if isinstance(candidate_version, (str, int, float)) and str(
            candidate_version
        ).strip():
            version_record["esp32p4_firmware"] = str(candidate_version).strip()
    if versions is not None:
        if not isinstance(versions, Mapping):
            raise ValueError("versions must be an object")
        for key, value in versions.items():
            key_text = require_text(key, "version key")
            if isinstance(value, (Mapping, list, tuple)) or value is None:
                raise ValueError("version %s must be a scalar" % key_text)
            version_record[key_text] = str(value).strip() or "unknown"
    normalized_hardware: dict[str, Any] = {}
    if hardware_metadata is not None:
        if not isinstance(hardware_metadata, Mapping):
            raise ValueError("hardware_metadata must be an object")
        normalized_hardware = json.loads(canonical_json(dict(hardware_metadata)))
    unique_references = {
        (
            reference.kind,
            reference.source,
            reference.sha256,
            reference.byte_count,
            reference.canonical,
        ): reference
        for reference in references
    }
    body = {
        "schema": BUNDLE_SCHEMA,
        "name": name,
        "generated_at": normalized_generated,
        "status": overall,
        "summary": summary,
        "next_action": next_action,
        "guide": [step.as_dict() for step in GUIDE_STEPS],
        "steps": [result.as_dict() for result in results],
        "policy": policy.as_dict(),
        "versions": version_record,
        "hardware": normalized_hardware,
        "evidence": [
            unique_references[key].as_dict()
            for key in sorted(
                unique_references, key=lambda item: (item[0], item[1], item[2])
            )
        ],
        "authority": dict(AUTHORITY),
        "angle_reference": angle_reference,
        "post_print_update_path": list(POST_PRINT_UPDATE_PATH),
    }
    return InstallationBundle.from_body(body)


__all__ = [
    "AUTHORITY",
    "BUNDLE_SCHEMA",
    "BUNDLE_STATES",
    "CommissioningPolicy",
    "CommissioningStepResult",
    "EvidenceReference",
    "GUIDE_STEPS",
    "GUIDE_VERSION",
    "GuideStep",
    "InstallationBundle",
    "POST_PRINT_UPDATE_PATH",
    "RingImageDecode",
    "STATE_ACCEPTED",
    "STATE_BLOCKED",
    "STATE_INCOMPLETE",
    "STATE_PROVISIONAL",
    "STATE_RING_CALIBRATED",
    "STATUS_FAIL",
    "STATUS_PASS",
    "STATUS_PENDING",
    "SUPPORTED_SENSORS",
    "TAPE_CHECK_SCHEMA",
    "build_installation_bundle",
    "decode_ring_image",
    "file_evidence_reference",
    "observations_from_json",
]
