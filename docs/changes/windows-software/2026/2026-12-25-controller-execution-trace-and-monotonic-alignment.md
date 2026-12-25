---
id: WSW-20261225-002
date: 2026-12-25
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/post_print/execution_trace.py
  - tools/align_execution_trace.py
  - v2/src/ConverterV2.Sender.Core/JobExecutionTraceContracts.cs
  - v2/src/ConverterV2.Sender.Service/JobExecutionTraceRecorder.cs
tags:
  - camera-reconciliation
  - execution-trace
  - time-warp
  - angle-provenance
  - sender
  - controller-telemetry
related:
  - ADR-022
  - docs/research/2026-12-25-execution-time-warp-and-held-angle-witnesses.md
---

# Record controller execution traces and align planned strokes monotonically

## Summary

Added the first pure-telemetry layer for camera-vs-expected reconciliation.
The v2 Sender records a bounded, hash-sealed per-job history of timestamped
controller status and exposes it through an authenticated read-only endpoint.
Windows can normalize that artifact, align it monotonically to planned stroke
angles and emit an explicitly controller-reported trajectory with uncertainty
and ambiguity flags.

The camera remains the actual-drawing authority. This change does not replace
image capture, registration or ink measurement, and it supplies no physical
angle or mesh authority.

## Reason

Angle-dependent `c_old + delta` updates require attributing camera residuals
to the bed angle at which expected strokes ran. Existing `ExecutedSample`
records in the job sidecar are built from `planned_job.thetas`; they are
planned intent, not controller-run evidence. The Sender already polls
machine/work XYZAB and job progress while streaming. Capturing that history
avoids adding motion, an encoder or a full-bed camera requirement.

The audit also found that Sender “completed command” counters increment when
grblHAL replies `ok` (accepted into its planner), not when motion completes.
The new contract names them acknowledged counters and treats them only as an
upper-bound monotonic anchor.

## Implementation

- Sender Core adds immutable trace contracts, a bounded accumulator and an
  atomic hash-verifying filesystem store. The hosted recorder follows the
  existing supervisor/probe snapshots every50ms by default; it opens no
  controller connection and sends no command.
- Samples record UTC host receipt and controller-status times, connection/
  freshness/controller state, machine/work/work-offset XYZAB, job/stream/tool/
  pause state, acknowledged command count/index/total and poll cadence.
- The recorder checkpoints immediately/periodically, appends an explicit
  terminal-state probe sample, finalizes on Completed/Stopped/Faulted/
  Interrupted, recovers unfinalized checkpoints after restart and enforces
  sample/file/byte bounds.
- `GET /api/v1/jobs/{jobId}/execution-trace` uses existing bearer auth and
  returns `{ artifact, sha256 }`; absence is404, unfinalized is409 and corrupt
  integrity is507.
- `post_print/execution_trace.py` validates Sender/normalized records and
  performs deterministic monotonic circular-angle DP alignment from ordered
  planned stroke samples. Wrap, multiple turns, reversals, pauses, gaps,
  interpolation, repeated-angle ambiguity and downsampling are explicit.
- `tools/align_execution_trace.py` joins one `.job.json` and one saved Sender
  response, optionally fails unless the alignment is usable, and writes
  `xytheta-controller-executed-trajectory-v1`.

## Verification

- Python3.13:16 execution-trace tests passed, including camelCase Sender
  artifact adaptation, missing Sender-known manifest hash, exact ordered
  alignment, constant-angle ambiguity, wrap/multiple turns, direction reversal,
  pause/resume, sparse interpolation, acknowledged-progress anchors,
  downsampling gate, wrong identity/incomplete job refusal, authority flags and
  JSON round trip. `py_compile` and package export smoke passed.
- V2 .NET: focused execution-trace tests7/7; full ConverterV2 test suite
  **536/536 passed**. Build had zero warnings/errors.
- V2 implementation committed/pushed as `dfa07f54` on
  `v2/csharp-desktop`.
- This milestone is offline/automated verification only. It has not been
  deployed/restarted on the Pi or recorded against a live motion job.

## Struggles and rejected approaches

- Calling controller acknowledgement “executed” or “completed” would overstate
  evidence; fields were renamed acknowledged.
- Treating a raw trace as proof of physical angle was rejected; A is open-loop
  controller coordinates until ring calibration.
- Treating interpolated sparse status as usable was rejected; interpolation
  count/fraction is summarized and disables `usable_for_angle_attribution`.
- Sender cannot bind the Windows job-manifest hash because it never receives
  that sidecar. Raw traces bind job ID, revision and G-code SHA-256; optional
  manifest-hash matching occurs offline.
- Angle-only alignment to planned contour vertices is an initial slice, not
  exact emitted-block projection. Emitted G1 subdivision, travel/tool/dwell
  blocks and compensated machine positions still need converter provenance.

## Risks and follow-up

Default deployed controller probing may remain500ms even though the recorder
samples50ms. Short/fast strokes can therefore be interpolated or ambiguous;
traces record both intervals and never fabricate samples. A lower probe cadence
should be evaluated for calibration runs.

The next accuracy upgrade is a converter-generated line-indexed emitted-block
machine trajectory; status `MPos` can then be projected onto the real
compensated polyline bounded by acknowledged command progress. After that,
join camera-observed stroke correspondences to confident aligned samples and
only then consider controller-reported angles in residual fitting. Held-angle
witness prints remain the route to stronger physical-angle training evidence.

## Files

- `v2/src/ConverterV2.Sender.Core/JobExecutionTrace*.cs`,
  `IJobExecutionTraceStore.cs`, `FileSystemJobExecutionTraceStore.cs`: Sender
  contract/accumulator/store.
- `v2/src/ConverterV2.Sender.Service/JobExecutionTraceRecorder.cs`,
  `Program.cs`: hosted capture and authenticated route.
- `v2/tests/ConverterV2.Tests/JobExecutionTraceTests.cs`: lifecycle,
  persistence, bounds, integrity, recovery and terminal-sample tests.
- `software/converter_core/post_print/execution_trace.py`,
  `software/tests/test_execution_trace.py`: normalized records and monotonic
  alignment.
- `software/converter_core/post_print/__init__.py`,
  `tools/align_execution_trace.py`: exports and offline CLI.
- `docs/decisions/ADR-022-planned-controller-observed-trajectories.md`,
  `docs/research/2026-12-25-execution-time-warp-and-held-angle-witnesses.md`:
  authority boundaries, implemented status and next emitted-block/witness
  slices.
- `docs/integration/INTERFACES.md`, `software/README.md`,
  `v2/README.md`, `v2/src/ConverterV2.Sender.Service/README.md`: current
  interface and capabilities.
- `docs/project/ENGINEERING_LOG.md`: chronological milestone.
