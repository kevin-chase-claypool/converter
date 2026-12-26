"""Plain-language camera and fiducial-ring bring-up checklist.

This command reads evidence files only.  It never contacts the camera,
controller or calibration store and never commands motion.
"""

from __future__ import annotations

import argparse
from datetime import datetime, timezone
import json
from pathlib import Path
import re
import sys
from typing import Any, Sequence


ROOT = Path(__file__).resolve().parents[1]
SOFTWARE = ROOT / "software"
for path in (ROOT, SOFTWARE):
    if str(path) not in sys.path:
        sys.path.insert(0, str(path))

from converter_core.post_print.capture_session import (  # noqa: E402
    CAPTURE_SESSION_SCHEMA,
)
from converter_core.post_print.camera_model import (  # noqa: E402
    calibrate_camera_from_checkerboards,
)
from converter_core.post_print.commissioning import (  # noqa: E402
    GUIDE_STEPS,
    STATE_ACCEPTED,
    STATE_BLOCKED,
    build_installation_bundle,
    decode_ring_image,
    file_evidence_reference,
)
from converter_core.post_print.still_capture import CAPTURE_SCHEMA  # noqa: E402


MAXIMUM_JSON_BYTES = 16 * 1024 * 1024
EVIDENCE_KIND = re.compile(r"^[A-Za-z][A-Za-z0-9_.-]{0,47}$")
COMMAND = "tools\\camera_ring_bringup.py"


def _load_json(path: Path) -> Any:
    data = path.read_bytes()
    if len(data) > MAXIMUM_JSON_BYTES:
        raise ValueError("%s exceeds the 16 MiB JSON input limit" % path)
    try:
        return json.loads(data.decode("utf-8"))
    except (UnicodeDecodeError, json.JSONDecodeError) as error:
        raise ValueError("%s is not valid UTF-8 JSON: %s" % (path, error)) from error


def _resolve_still_input(
    metadata_path: Path, explicit_image: Path | None
) -> tuple[Any, Path | None, list]:
    record = _load_json(metadata_path)
    references = [file_evidence_reference("still_capture_metadata", metadata_path)]
    image_path = explicit_image
    selected = record
    if isinstance(record, dict) and record.get("schema") == CAPTURE_SESSION_SCHEMA:
        records = record.get("records")
        if (
            record.get("status") == "complete"
            and isinstance(records, list)
            and records
            and isinstance(records[-1], dict)
        ):
            selected = records[-1]
        else:
            return record, image_path, references
    if image_path is None and isinstance(selected, dict):
        raw = selected.get("image_path")
        if isinstance(raw, str) and raw.strip():
            candidate = Path(raw)
            if candidate.is_absolute():
                image_path = candidate
            else:
                beside = metadata_path.parent / candidate
                image_path = beside if beside.is_file() else candidate
    return selected, image_path, references


def _evidence_argument(value: str) -> tuple[str, Path]:
    kind, separator, raw_path = value.partition("=")
    if not separator or not EVIDENCE_KIND.fullmatch(kind) or not raw_path:
        raise argparse.ArgumentTypeError(
            "--extra-evidence must use KIND=PATH"
        )
    return kind, Path(raw_path)


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        description=(
            "Build the XYtheta camera/fiducial-ring bring-up checklist and "
            "checksummed installation bundle from saved evidence. No motion "
            "or mesh change is possible from this command."
        )
    )
    parser.add_argument("--plan", action="store_true", help="Show the guided checklist without evaluating evidence.")
    parser.add_argument("--name", default="camera-ring-bringup")
    parser.add_argument("--generated-at")
    parser.add_argument("--camera-status", type=Path)
    parser.add_argument("--health", type=Path)
    parser.add_argument("--still-record", type=Path)
    parser.add_argument("--still-image", type=Path)
    parser.add_argument("--framing", type=Path)
    parser.add_argument("--stability-report", type=Path)
    parser.add_argument("--calibration", type=Path)
    parser.add_argument(
        "--checkerboard-image",
        action="append",
        default=[],
        type=Path,
        help="Repeat for each checkerboard view; runs calibration instead of --calibration.",
    )
    parser.add_argument("--checkerboard-columns", type=int, help="Checkerboard inner corners across.")
    parser.add_argument("--checkerboard-rows", type=int, help="Checkerboard inner corners vertically.")
    parser.add_argument("--checkerboard-square-mm", type=float)
    parser.add_argument("--calibration-output", type=Path)
    parser.add_argument("--ruler-observations", type=Path)
    parser.add_argument("--ring-image", type=Path)
    parser.add_argument("--ring-observations", type=Path)
    parser.add_argument("--tape-check", type=Path)
    parser.add_argument("--hardware-metadata", type=Path)
    parser.add_argument("--versions", type=Path)
    parser.add_argument(
        "--extra-evidence",
        action="append",
        default=[],
        type=_evidence_argument,
        metavar="KIND=PATH",
    )
    parser.add_argument("--output", type=Path)
    parser.add_argument("--json", action="store_true", help="Print the full bundle JSON.")
    return parser


def _input_paths(args) -> list[Path]:
    names = (
        "camera_status",
        "health",
        "still_record",
        "still_image",
        "framing",
        "stability_report",
        "calibration",
        "ruler_observations",
        "ring_image",
        "ring_observations",
        "tape_check",
        "hardware_metadata",
        "versions",
    )
    paths = [getattr(args, name) for name in names if getattr(args, name) is not None]
    paths.extend(args.checkerboard_image)
    paths.extend(path for _kind, path in args.extra_evidence)
    return [path.resolve() for path in paths]


def _render_plan() -> str:
    lines = [
        "XYtheta camera + fiducial-ring guided bring-up",
        "Read-only evidence evaluation; no motion, G-code or mesh change.",
        "",
    ]
    for step in GUIDE_STEPS:
        lines.extend(
            [
                "%d. %s" % (step.order, step.title),
                "   Goal: %s" % step.goal,
                "   Evidence: %s" % step.evidence,
                "   Pass: %s" % step.pass_rule,
                "   If waiting: %s" % step.pending_action,
                "   If failing: %s" % step.failure_action,
                "",
            ]
        )
    lines.extend(
        [
            "The command saves a versioned JSON installation bundle with evidence hashes,",
            "software/firmware versions, pass/fail/pending reasons and final authority flags.",
            "A provisional no-ring result allows recognition work only; it grants no angular",
            "or mesh authority. The post-print c_old + delta workflow stays gated by ADR-021.",
        ]
    )
    return "\n".join(lines)


def _render_text(bundle) -> str:
    labels = {STATE_ACCEPTED: "ACCEPTED", STATE_BLOCKED: "BLOCKED"}
    marker = {"pass": "PASS", "fail": "FAIL", "pending": "WAIT"}
    lines = [
        "XYtheta camera + fiducial-ring bring-up: %s"
        % labels.get(bundle.status, bundle.status.upper()),
        "Name: %s" % bundle.name,
        "Generated: %s" % bundle.generated_at,
        "Bundle SHA-256: %s" % bundle.sha256,
        bundle.summary,
        "Next: %s" % bundle.next_action,
        "",
    ]
    for step in bundle.steps:
        lines.append(
            "%d. [%s] %s" % (step["order"], marker[step["status"]], step["title"])
        )
        lines.append("   %s" % step["summary"])
        if step["status"] != "pass":
            lines.append("   Next: %s" % step["action"])
    lines.extend(
        [
            "",
            "Authority: no motion, G-code, bed-mesh or profile activation occurred.",
            "Post-print path: after safe park, offer Keep current mesh (default) or Analyze;",
            "only explicit Apply can activate a validated c_old + delta for future prints.",
        ]
    )
    return "\n".join(lines)


def _write_bundle(path: Path, text: str) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    temporary = path.with_name(path.name + ".tmp")
    temporary.write_text(text, encoding="utf-8", newline="\n")
    temporary.replace(path)


def main(argv: Sequence[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    if args.plan:
        print(_render_plan())
        return 0
    if args.still_image is not None and args.still_record is None:
        parser.error("--still-image requires --still-record")
    if args.checkerboard_image and args.calibration:
        parser.error("use either --checkerboard-image or --calibration, not both")
    if (
        args.checkerboard_columns is not None
        or args.checkerboard_rows is not None
        or args.checkerboard_square_mm is not None
    ) and not args.checkerboard_image:
        parser.error("checkerboard pattern options require --checkerboard-image")
    if args.checkerboard_image and (
        args.checkerboard_columns is None
        or args.checkerboard_rows is None
        or args.checkerboard_square_mm is None
    ):
        parser.error(
            "--checkerboard-image requires --checkerboard-columns, "
            "--checkerboard-rows and --checkerboard-square-mm"
        )
    if args.calibration_output and not args.checkerboard_image:
        parser.error("--calibration-output requires --checkerboard-image")
    inputs = _input_paths(args)
    if args.output is not None:
        output_resolved = args.output.resolve()
        if output_resolved in inputs:
            parser.error("--output must not overwrite an evidence input file")
        if (
            args.calibration_output is not None
            and output_resolved == args.calibration_output.resolve()
        ):
            parser.error("--output and --calibration-output must be different files")
    if (
        args.calibration_output is not None
        and args.calibration_output.resolve() in inputs
    ):
        parser.error("--calibration-output must not overwrite an evidence input file")
    try:
        evidence_sources = [
            file_evidence_reference(kind, path)
            for kind, path in args.extra_evidence
        ]
        camera_status = (
            _load_json(args.camera_status) if args.camera_status else None
        )
        if args.camera_status:
            evidence_sources.append(
                file_evidence_reference("camera_status_file", args.camera_status)
            )
        health = _load_json(args.health) if args.health else None
        if args.health:
            evidence_sources.append(
                file_evidence_reference("health_file", args.health)
            )
        still_record = still_image = None
        if args.still_record:
            still_record, still_image, refs = _resolve_still_input(
                args.still_record, args.still_image
            )
            evidence_sources.extend(refs)
        framing = _load_json(args.framing) if args.framing else None
        if args.framing:
            evidence_sources.append(
                file_evidence_reference("framing_file", args.framing)
            )
        stability = (
            _load_json(args.stability_report) if args.stability_report else None
        )
        if args.stability_report:
            evidence_sources.append(
                file_evidence_reference("stability_file", args.stability_report)
            )
        calibration = _load_json(args.calibration) if args.calibration else None
        if args.calibration:
            evidence_sources.append(
                file_evidence_reference("calibration_file", args.calibration)
            )
        if args.checkerboard_image:
            calibrated_at = args.generated_at or datetime.now(timezone.utc).isoformat().replace(
                "+00:00", "Z"
            )
            calibration = calibrate_camera_from_checkerboards(
                args.checkerboard_image,
                pattern_columns=args.checkerboard_columns,
                pattern_rows=args.checkerboard_rows,
                square_size_mm=args.checkerboard_square_mm,
                calibrated_at=calibrated_at,
                source="tools/camera_ring_bringup.py checkerboard views",
            ).as_dict()
            for image in args.checkerboard_image:
                evidence_sources.append(
                    file_evidence_reference("checkerboard_image", image)
                )
            if args.calibration_output:
                _write_bundle(
                    args.calibration_output,
                    json.dumps(calibration, indent=2, sort_keys=True) + "\n",
                )
        rulers = (
            _load_json(args.ruler_observations)
            if args.ruler_observations
            else None
        )
        ring_decode = None
        if args.ring_image:
            ring_decode = decode_ring_image(args.ring_image)
            evidence_sources.append(
                file_evidence_reference("ring_image", args.ring_image)
            )
        ring_observations = (
            _load_json(args.ring_observations) if args.ring_observations else None
        )
        if args.ring_observations:
            evidence_sources.append(
                file_evidence_reference(
                    "ring_observations_file", args.ring_observations
                )
            )
        tape_check = _load_json(args.tape_check) if args.tape_check else None
        if args.tape_check:
            evidence_sources.append(
                file_evidence_reference("tape_check_file", args.tape_check)
            )
        hardware = (
            _load_json(args.hardware_metadata) if args.hardware_metadata else None
        )
        if args.hardware_metadata:
            evidence_sources.append(
                file_evidence_reference(
                    "hardware_metadata_file", args.hardware_metadata
                )
            )
        versions = _load_json(args.versions) if args.versions else None
        if args.versions:
            evidence_sources.append(
                file_evidence_reference("versions_file", args.versions)
            )
        bundle = build_installation_bundle(
            name=args.name,
            generated_at=args.generated_at,
            camera_status=camera_status,
            health=health,
            still_record=still_record,
            still_image_path=still_image,
            framing_attestation=framing,
            stability_report=stability,
            calibration_result=calibration,
            ruler_observations=rulers,
            ring_decode=ring_decode,
            ring_observations=ring_observations,
            tape_check=tape_check,
            hardware_metadata=hardware,
            versions=versions,
            evidence_sources=evidence_sources,
        )
    except (OSError, RuntimeError, TypeError, ValueError) as error:
        print("camera/ring bring-up input error: %s" % error, file=sys.stderr)
        return 2
    output_text = bundle.to_json()
    if args.output:
        _write_bundle(args.output, output_text)
    if args.json:
        print(output_text, end="")
    else:
        print(_render_text(bundle))
        if args.output:
            print("\nSaved bundle: %s" % args.output)
        else:
            print("\nBundle not written; pass --output PATH to save it.")
    if bundle.status == STATE_ACCEPTED:
        return 0
    if bundle.status == STATE_BLOCKED:
        return 1
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
