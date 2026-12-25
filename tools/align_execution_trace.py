"""Align a Sender controller trace to a converter job manifest.

This is an offline, read-only analysis command.  It does not contact the
Sender or controller and does not produce physical-angle or mesh authority.
"""

from __future__ import annotations

import argparse
import json
from pathlib import Path
import sys
from typing import Sequence


ROOT = Path(__file__).resolve().parents[1]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from software.converter_core.post_print.execution_trace import (  # noqa: E402
    ControllerExecutionTrace,
    ExecutionAlignmentPolicy,
    ExecutionTraceError,
    align_execution_trace,
)
from software.converter_core.post_print.models import JobManifest  # noqa: E402


def _load_trace(path: Path) -> ControllerExecutionTrace:
    document = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(document, dict):
        raise ExecutionTraceError("controller trace JSON must be an object")
    if document.get("schema") == "converter-v2-job-execution-trace-v1" or (
        isinstance(document.get("artifact"), dict)
        and document["artifact"].get("schema")
        == "converter-v2-job-execution-trace-v1"
    ):
        return ControllerExecutionTrace.from_sender_artifact(document)
    return ControllerExecutionTrace.from_dict(document)


def main(argv: Sequence[str] | None = None) -> int:
    parser = argparse.ArgumentParser(
        description="Align planned stroke angles to Sender controller telemetry."
    )
    parser.add_argument("--job-manifest", required=True, type=Path)
    parser.add_argument("--controller-trace", required=True, type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument(
        "--controller-axis",
        choices=("work", "machine", "work_then_machine"),
        default="work",
    )
    parser.add_argument("--motor-deg-per-bed-rev", type=float, default=4331.97)
    parser.add_argument("--maximum-angle-mismatch-deg", type=float, default=15.0)
    parser.add_argument("--maximum-alignment-points", type=int, default=800)
    parser.add_argument(
        "--require-usable",
        action="store_true",
        help="exit 3 when ambiguous/interpolated/downsampled alignment is not usable",
    )
    args = parser.parse_args(argv)

    try:
        job_document = json.loads(
            args.job_manifest.read_text(encoding="utf-8")
        )
        job = JobManifest.from_dict(job_document)
        trace = _load_trace(args.controller_trace)
        policy = ExecutionAlignmentPolicy(
            motor_deg_per_bed_rev=args.motor_deg_per_bed_rev,
            controller_axis=args.controller_axis,
            maximum_angle_mismatch_deg=args.maximum_angle_mismatch_deg,
            maximum_alignment_points=args.maximum_alignment_points,
        )
        trajectory = align_execution_trace(job, trace, policy)
    except (OSError, json.JSONDecodeError, ValueError) as error:
        print(f"execution-trace alignment error: {error}", file=sys.stderr)
        return 2

    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(trajectory.to_json(), encoding="utf-8", newline="\n")
    print(
        json.dumps(
            {
                "schema": trajectory.as_dict()["schema"],
                "job_id": trajectory.job_id,
                "trace_id": trajectory.trace_id,
                "trajectory_sha256": trajectory.sha256,
                "controller_reported_only": trajectory.controller_reported_only,
                "physical_angle_truth": trajectory.physical_angle_truth,
                "authorizes_mesh_update": trajectory.authorizes_mesh_update,
                "summary": trajectory.summary.as_dict(),
            },
            indent=2,
            sort_keys=True,
        )
    )
    if args.require_usable and not trajectory.summary.usable_for_angle_attribution:
        return 3
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
