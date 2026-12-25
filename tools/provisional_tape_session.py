"""Build provisional tape-marker sessions from a stopped-angle sweep.

The input is the reconnaissance observations JSON emitted by the bounded
Sender sweep.  Raw camera frames are hash-checked, rotated from the sensor
orientation to the operator view, temporally averaged, enhanced for the
low-light OV5647 sensor, and classified against the four session-local tape
exemplars.  Results remain reconnaissance evidence only.

Run with Python 3.12 (the project interpreter that has OpenCV installed).
"""

from __future__ import annotations

import argparse
from dataclasses import dataclass
from datetime import datetime
import hashlib
import json
from pathlib import Path
import sys
from typing import Any, Sequence

import cv2
import numpy as np

_REPOSITORY_ROOT = Path(__file__).resolve().parents[1]
if str(_REPOSITORY_ROOT) not in sys.path:
    sys.path.insert(0, str(_REPOSITORY_ROOT))

from tools.provisional_tape_vision import (
    ClassificationResult,
    RectifiedTape,
    TapeRegion,
    classify_label,
    detect_tape_regions,
    load_session_exemplars,
    rectify_tape,
    select_label_region,
)

from software.converter_core.post_print.provisional_markers import (
    ControllerEvidenceSnapshot,
    ProvisionalMarkerSession,
    ProvisionalMarkerStep,
    TapeLabelObservation,
    summarize_tape_repeatability,
)
from software.converter_core.post_print.provisional_rotation import (
    ProvisionalRotationObservation,
    analyze_provisional_rotation,
)


REPORT_SCHEMA = "xytheta-provisional-tape-fine-sweep-v1"
RECON_ROTATIONS_DEG = tuple(float(value) for value in range(-180, 180, 5))
RECON_SCALES = (0.65, 0.75, 0.85, 0.95, 1.05, 1.15, 1.25, 1.35)
DEFAULT_CLAHE_CLIP = 4.0
DEFAULT_CLAHE_GRID = 8


@dataclass(frozen=True)
class RecognizedFrame:
    """Internal recognition result for one stopped-angle frame average."""

    record: dict[str, Any]
    regions: tuple[TapeRegion, ...]
    selected_region: TapeRegion
    selection_mode: str
    rectified: RectifiedTape
    classification: ClassificationResult
    enhanced_image_bgr: np.ndarray

    @property
    def expected_label(self) -> str:
        return str(self.record["label"])

    @property
    def expected_match(self) -> bool:
        return self.classification.label == self.expected_label

    @property
    def included(self) -> bool:
        return bool(self.classification.accepted and self.expected_match)


def _sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for block in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def _parse_timestamp(value: Any, name: str) -> datetime:
    text = str(value).strip()
    if text.endswith("Z"):
        text = text[:-1] + "+00:00"
    parsed = datetime.fromisoformat(text)
    if parsed.tzinfo is None:
        raise ValueError(f"{name} must include a timezone")
    return parsed


def _clamp_unit(value: float) -> float:
    return float(max(0.0, min(1.0, value)))


def enhance_for_recon(
    image_bgr: np.ndarray,
    *,
    clip_limit: float = DEFAULT_CLAHE_CLIP,
    tile_grid: int = DEFAULT_CLAHE_GRID,
) -> np.ndarray:
    """Enhance the dark, noisy reconnaissance average without changing geometry."""

    if image_bgr.ndim != 3 or image_bgr.shape[2] != 3:
        raise ValueError("image_bgr must have HxWx3 shape")
    lab = cv2.cvtColor(image_bgr, cv2.COLOR_BGR2LAB)
    clahe = cv2.createCLAHE(
        clipLimit=float(clip_limit),
        tileGridSize=(int(tile_grid), int(tile_grid)),
    )
    lab[:, :, 0] = clahe.apply(lab[:, :, 0])
    return cv2.cvtColor(lab, cv2.COLOR_LAB2BGR)


def load_averaged_frame(
    record: dict[str, Any],
    frames_dir: Path,
) -> tuple[np.ndarray, tuple[str, ...], tuple[str, ...]]:
    """Verify and average one stopped-angle burst in operator-view orientation."""

    frames = record.get("frames")
    if not isinstance(frames, list) or not frames:
        raise ValueError(f"{record.get('step_id')} has no captured frames")

    images: list[np.ndarray] = []
    frame_ids: list[str] = []
    hashes: list[str] = []
    step_id = str(record.get("step_id", "")).strip()
    if not step_id:
        raise ValueError("record has no step ID")

    for frame in frames:
        filename = str(frame.get("file", "")).strip()
        expected_hash = str(frame.get("sha256", "")).strip().lower()
        if not filename or len(expected_hash) != 64:
            raise ValueError(f"{step_id} has malformed frame provenance")
        path = frames_dir / filename
        actual_hash = _sha256_file(path)
        if actual_hash != expected_hash:
            raise ValueError(f"frame hash mismatch: {path}")
        image = cv2.imread(str(path), cv2.IMREAD_COLOR)
        if image is None:
            raise ValueError(f"could not decode frame: {path}")
        images.append(image)
        frame_ids.append(f"{step_id}/{filename}")
        hashes.append(actual_hash)

    shapes = {image.shape for image in images}
    if len(shapes) != 1:
        raise ValueError(f"{step_id} frames have inconsistent shapes")
    average = np.mean(images, axis=0, dtype=np.float32).astype(np.uint8)
    rotated = cv2.rotate(average, cv2.ROTATE_90_COUNTERCLOCKWISE)
    return rotated, tuple(frame_ids), tuple(hashes)


def recognize_record(
    record: dict[str, Any],
    frames_dir: Path,
    templates: dict[str, np.ndarray],
) -> RecognizedFrame:
    """Recognize one averaged record using explicit fine-sweep transforms."""

    raw_average, _frame_ids, _hashes = load_averaged_frame(record, frames_dir)
    enhanced = enhance_for_recon(raw_average)
    regions = tuple(detect_tape_regions(enhanced))
    if not regions:
        raise ValueError(f"{record.get('step_id')} has no blue-tape regions")

    strict = select_label_region(regions)
    if strict is not None:
        selected = strict
        selection_mode = "strict_square_candidate"
    else:
        # At visibility extremes the square label can clip the frame or have
        # a ragged edge below the strict candidate threshold.  Rank the
        # already-segmented regions, but retain the classifier acceptance and
        # margin gates so a weak geometry fallback cannot publish a label.
        selected = max(
            regions,
            key=lambda region: (region.label_score, region.area_px2),
        )
        selection_mode = "geometry_rank_fallback"

    rectified = rectify_tape(enhanced, selected)
    classification = classify_label(
        rectified.image_bgr,
        templates,
        rotations_deg=RECON_ROTATIONS_DEG,
        scales=RECON_SCALES,
    )
    return RecognizedFrame(
        record=record,
        regions=regions,
        selected_region=selected,
        selection_mode=selection_mode,
        rectified=rectified,
        classification=classification,
        enhanced_image_bgr=enhanced,
    )


def controller_snapshot(
    record: dict[str, Any],
    *,
    work_offset: str,
) -> ControllerEvidenceSnapshot:
    """Convert the sweep's recorded controller posture to session evidence."""

    evidence = record.get("evidence")
    if not isinstance(evidence, dict):
        raise ValueError("record is missing controller evidence")
    captured_at = _parse_timestamp(record.get("captured_at"), "capture time")
    updated_at = _parse_timestamp(
        record.get("controller_updated_at"), "controller update time"
    )
    sample_age = max(0.0, (captured_at - updated_at).total_seconds())
    state = str(record.get("controller_state", ""))
    flags_ready = all(
        evidence.get(name) is True
        for name in ("homed", "registered", "penClear", "parked")
    )
    job_completed = record.get("final_job_state") == "Completed"
    snapshot = ControllerEvidenceSnapshot(
        captured_at=str(record["captured_at"]),
        state=state,
        work_offset=work_offset,
        homed=bool(evidence.get("homed")),
        registered=bool(evidence.get("registered")),
        pen_clear=bool(evidence.get("penClear")),
        parked=bool(evidence.get("parked")),
        pose_stable=bool(job_completed and state.casefold() == "idle"),
        sample_age_seconds=sample_age,
    )
    if not flags_ready or not snapshot.ready_for_provisional_capture:
        raise ValueError(
            f"{record.get('step_id')} is not eligible for provisional capture"
        )
    return snapshot


def _build_observation(
    recognized: RecognizedFrame,
    *,
    session_id: str,
    camera_source: str,
    work_offset: str,
    frames_dir: Path,
) -> TapeLabelObservation:
    record = recognized.record
    _raw, frame_ids, hashes = load_averaged_frame(record, frames_dir)
    snapshot = controller_snapshot(record, work_offset=work_offset)
    classification = recognized.classification
    corners = tuple(
        (float(point[0]), float(point[1]))
        for point in recognized.rectified.corners_px
    )
    return TapeLabelObservation(
        observation_id=f"{record['step_id']}-{classification.label}",
        session_id=session_id,
        step_id=str(record["step_id"]),
        label=classification.label,
        pixel_center=tuple(
            float(value) for value in recognized.rectified.center_px
        ),
        corners_px=corners,
        apparent_orientation_deg=float(
            recognized.rectified.orientation_deg
        ),
        confidence=_clamp_unit(classification.confidence),
        quality=_clamp_unit(recognized.selected_region.label_score),
        margin=_clamp_unit(classification.margin),
        source_frame_ids=frame_ids,
        source_frame_sha256s=hashes,
        commanded_work_a_deg=float(record["commanded_work_a_motor_deg"]),
        observed_work_a_deg=float(record["work_a_motor_deg"]),
        observed_machine_a_deg=float(record["machine_a_motor_deg"]),
        controller_evidence=snapshot,
    )


def _record_diagnostics(recognized: RecognizedFrame) -> dict[str, Any]:
    classification = recognized.classification
    return {
        "step_id": recognized.record["step_id"],
        "expected_label": recognized.expected_label,
        "pass": recognized.record["pass"],
        "logical_bed_deg": recognized.record["logical_bed_deg"],
        "controller_work_a_deg": recognized.record["work_a_motor_deg"],
        "blue_region_count": len(recognized.regions),
        "selection_mode": recognized.selection_mode,
        "accepted": classification.accepted,
        "expected_match": recognized.expected_match,
        "included_in_session": recognized.included,
        "recognized_label": classification.label,
        "confidence": round(float(classification.confidence), 6),
        "confidence_margin": round(float(classification.margin), 6),
        "runner_up": classification.runner_up,
        "pixel_center": [
            round(float(value), 3) for value in recognized.rectified.center_px
        ],
        "apparent_orientation_deg": round(
            float(recognized.rectified.orientation_deg), 3
        ),
        "geometry_score": round(
            float(recognized.selected_region.label_score), 6
        ),
    }


def analyze_fine_sweep(
    observations_path: Path,
    *,
    frames_dir: Path,
    exemplar_dir: Path,
    work_offset: str = "G54",
) -> tuple[ProvisionalMarkerSession, dict[str, Any], list[RecognizedFrame]]:
    """Verify frames, recognize labels, and build provisional evidence reports."""

    observations_path = Path(observations_path)
    frames_dir = Path(frames_dir)
    exemplar_dir = Path(exemplar_dir)
    payload = json.loads(observations_path.read_text(encoding="utf-8"))
    records = payload.get("records")
    if not isinstance(records, list) or not records:
        raise ValueError("observations JSON has no records")
    session_id = str(payload.get("session_id", "")).strip()
    if not session_id:
        raise ValueError("observations JSON has no session ID")

    templates = load_session_exemplars(exemplar_dir)
    recognized = [
        recognize_record(record, frames_dir, templates) for record in records
    ]
    included = [item for item in recognized if item.included]
    if not included:
        raise ValueError("no fine-sweep positions passed tape recognition")

    camera_source = (
        "fixed west-side ESP32-P4 OV5647 via rpi4-hmi /api/camera/still; "
        "raw frames rotated 90 degrees CCW for operator view"
    )
    observations_by_step: dict[str, TapeLabelObservation] = {}
    for item in included:
        observation = _build_observation(
            item,
            session_id=session_id,
            camera_source=camera_source,
            work_offset=work_offset,
            frames_dir=frames_dir,
        )
        observations_by_step[observation.step_id] = observation

    steps: list[ProvisionalMarkerStep] = []
    for record in records:
        step_id = str(record["step_id"])
        direction = {
            "fwd": "forward",
            "rev": "reverse",
        }.get(str(record.get("pass")))
        if direction is None:
            raise ValueError(f"{step_id} has unsupported pass direction")
        observation = observations_by_step.get(step_id)
        steps.append(
            ProvisionalMarkerStep(
                step_id=step_id,
                direction=direction,
                commanded_bed_angle_deg=float(record["logical_bed_deg"]),
                observations=() if observation is None else (observation,),
            )
        )

    created_at = max(str(record["captured_at"]) for record in records)
    session = ProvisionalMarkerSession(
        session_id=session_id,
        created_at=created_at,
        camera_source=camera_source,
        image_width=int(included[0].enhanced_image_bgr.shape[1]),
        image_height=int(included[0].enhanced_image_bgr.shape[0]),
        raw_orientation_deg=270.0,
        steps=tuple(steps),
    )
    repeatability = summarize_tape_repeatability(session)

    rotation_observations = tuple(
        ProvisionalRotationObservation(
            label=item.classification.label,
            direction={
                "fwd": "forward",
                "rev": "reverse",
            }[str(item.record["pass"])],
            pass_id={
                "fwd": "forward-pass-1",
                "rev": "reverse-pass-1",
            }[str(item.record["pass"])],
            nominal_bed_angle_deg=float(item.record["logical_bed_deg"]),
            controller_work_a_deg=float(item.record["work_a_motor_deg"]),
            image_xy=tuple(
                float(value) for value in item.rectified.center_px
            ),
            image_orientation_deg=float(
                item.rectified.orientation_deg
            ),
        )
        for item in included
    )
    rotation = analyze_provisional_rotation(rotation_observations)
    differences = rotation.image_direction_differences
    distances = [item.center_distance_px for item in differences]
    orientation_deltas = [
        item.orientation_delta_deg
        for item in differences
        if item.orientation_delta_deg is not None
    ]

    accepted_conflicts = sum(
        item.classification.accepted and not item.expected_match
        for item in recognized
    )
    rejected = [item for item in recognized if not item.included]
    report: dict[str, Any] = {
        "schema": REPORT_SCHEMA,
        "session_id": session_id,
        "provisional": True,
        "fiducial_ring_installed": False,
        "angular_truth": False,
        "excluded_from_profile_activation": True,
        "authorizes_mesh_update": False,
        "changes_gcode": False,
        "source_observations": {
            "filename": observations_path.name,
            "sha256": _sha256_file(observations_path),
            "record_count": len(records),
            "verified_frame_count": sum(
                len(item.record["frames"]) for item in recognized
            ),
        },
        "recognition": {
            "accepted_count": len(included),
            "rejected_count": len(rejected),
            "accepted_label_conflicts": accepted_conflicts,
            "matched_forward_reverse_positions": len(differences),
            "thresholds": {
                "min_confidence": 0.45,
                "min_margin": 0.12,
                "rotations_deg_step": 5,
                "scales": list(RECON_SCALES),
                "clahe_clip_limit": DEFAULT_CLAHE_CLIP,
                "clahe_tile_grid": DEFAULT_CLAHE_GRID,
            },
            "records": [_record_diagnostics(item) for item in recognized],
        },
        "image_space_direction_difference": {
            "definition": "reverse minus forward at matched label and nominal angle",
            "note": (
                "Observed pixel/orientation difference; one pair per pose. "
                "This is not calibrated mechanical backlash or repeatability."
            ),
            "pairs": [item.as_dict() for item in differences],
            "mean_center_distance_px": (
                round(float(np.mean(distances)), 3) if distances else None
            ),
            "maximum_center_distance_px": (
                round(float(np.max(distances)), 3) if distances else None
            ),
            "mean_absolute_orientation_delta_deg": (
                round(float(np.mean(np.abs(orientation_deltas))), 3)
                if orientation_deltas
                else None
            ),
        },
        "marker_descriptive_statistics": repeatability.as_dict(),
        "rotation": rotation.as_dict(),
        "interpretation_limits": {
            "repeatability": (
                "The fine sweep contains one forward and one reverse visit per "
                "matched pose. Same-direction repeatability is therefore not "
                "established; per-direction sample_count=1 entries are not "
                "repeatability evidence."
            ),
            "image_orbits": (
                "Each label is accepted over only a 10-20 degree nominal arc. "
                "Algebraic circle centres and radii are poorly constrained on "
                "short arcs and are diagnostic fields only, not calibrated "
                "orbit geometry."
            ),
            "controller_backlash": (
                "Controller work-A reports an open-loop commanded coordinate. "
                "Zero reverse-minus-forward work-A difference does not measure "
                "mechanical backlash; the image-space direction difference is "
                "the relevant provisional observation."
            ),
            "authority": (
                "No fiducial ring is installed. These results establish no "
                "absolute angular truth and cannot update a mesh or G-code."
            ),
        },
        "ring_handoff": {
            "pre_ring_session_sha256": session.sha256,
            "pre_ring_flags_are_immutable": True,
            "ring_fit_uses_tape_checkpoints": False,
            "post_ring_use": [
                "independent ring-fit residual at tape centres across angles",
                "camera pose, scale, orientation and direction-difference drift checks",
                "before/after maintenance and recalibration regression evidence",
                "diagnostic controls beside later registered ink residuals",
            ],
            "still_required_before_mesh_authority": [
                "installed and commissioned B00-B19 ring",
                "calibrated camera intrinsics and authoritative bed registration",
                "separate paper registration and approved residual validation",
            ],
        },
    }
    return session, report, recognized


def _write_contact_sheet(
    path: Path,
    recognized: Sequence[RecognizedFrame],
) -> None:
    included = [item for item in recognized if item.included]
    tile_width, tile_height = 320, 200
    columns = 4
    rows = (len(included) + columns - 1) // columns
    sheet = np.full(
        (rows * tile_height, columns * tile_width, 3),
        24,
        dtype=np.uint8,
    )
    for index, item in enumerate(included):
        resized = cv2.resize(
            item.enhanced_image_bgr,
            (tile_width, tile_height),
            interpolation=cv2.INTER_AREA,
        )
        row, column = divmod(index, columns)
        x0, y0 = column * tile_width, row * tile_height
        sheet[y0 : y0 + tile_height, x0 : x0 + tile_width] = resized
        text = (
            f"{item.record['step_id']} -> {item.classification.label} "
            f"c={item.classification.confidence:.2f}"
        )
        cv2.rectangle(sheet, (x0, y0), (x0 + tile_width, y0 + 22), (0, 0, 0), -1)
        cv2.putText(
            sheet,
            text,
            (x0 + 5, y0 + 16),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.42,
            (230, 230, 230),
            1,
            cv2.LINE_AA,
        )
    path.parent.mkdir(parents=True, exist_ok=True)
    if not cv2.imwrite(str(path), sheet):
        raise OSError(f"could not write contact sheet: {path}")


def main(argv: Sequence[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Analyze a stopped-angle provisional tape-marker sweep."
    )
    parser.add_argument("--observations", required=True, type=Path)
    parser.add_argument("--frames-dir", required=True, type=Path)
    parser.add_argument("--exemplar-dir", required=True, type=Path)
    parser.add_argument("--session-json", type=Path)
    parser.add_argument("--report-json", type=Path)
    parser.add_argument("--contact-sheet", type=Path)
    parser.add_argument("--work-offset", default="G54")
    args = parser.parse_args(argv)

    session, report, recognized = analyze_fine_sweep(
        args.observations,
        frames_dir=args.frames_dir,
        exemplar_dir=args.exemplar_dir,
        work_offset=args.work_offset,
    )
    if args.session_json:
        args.session_json.parent.mkdir(parents=True, exist_ok=True)
        args.session_json.write_text(session.to_json(), encoding="utf-8")
    if args.report_json:
        args.report_json.parent.mkdir(parents=True, exist_ok=True)
        args.report_json.write_text(
            json.dumps(report, indent=2, sort_keys=True, allow_nan=False)
            + "\n",
            encoding="utf-8",
        )
    if args.contact_sheet:
        _write_contact_sheet(args.contact_sheet, recognized)
    print(
        json.dumps(
            {
                "session_id": session.session_id,
                "steps": len(session.steps),
                "observations": len(session.observations),
                "accepted_conflicts": report["recognition"][
                    "accepted_label_conflicts"
                ],
                "matched_forward_reverse_positions": report["recognition"][
                    "matched_forward_reverse_positions"
                ],
                "session_sha256": session.sha256,
                "provisional": True,
            },
            indent=2,
        )
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
