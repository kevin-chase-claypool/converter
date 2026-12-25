# ADR-022: Keep planned, controller-reported and camera-observed trajectories separate

- Status: accepted and implemented for raw Sender telemetry plus offline
  monotonic alignment; emitted-block provenance and live deployment pending
- Date: 2026-12-25

## Context

Angle-dependent bed compensation needs each camera-measured residual attached
to the bed angle at which its expected stroke segment was executed. The job
manifest emitted with G-code currently contains planned contour vertices,
planned bed angles and the pinned interpolation of controller A. Those are
useful intent, but they are not independent evidence of what ran.

The Sender is the only process that owns job streaming and observes controller
status during a run. The camera is the only source that observes actual ink.
The fiducial ring is the physical angular reference once installed. Combining
these into one generic “executed” record would blur ownership and invite
invalid calibration claims.

## Decision

Maintain three explicit trajectory evidence classes:

1. **Planned trajectory** — converter-owned immutable G-code/job manifest
   (intended paper/bed points, planned theta schedule and pinned `c_old`).
2. **Controller-reported trajectory** — Sender-owned bounded per-job trace of
   timestamped status (machine/work/work-offset XYZAB, controller state,
   stream/tool/acknowledgement progress), followed by offline monotonic
   alignment to the planned stroke order.
3. **Camera-observed trajectory** — post-print image capture, registration,
   ink extraction and stroke correspondence giving the actual drawn geometry.
   This remains the actual-vs-expected measurement authority.

The physical-angle handoff is separate again: controller A converted by
4331.97 degrees/revolution yields nominal bed angle; only the installed ring
and its calibration can map that to physical angle.

The v2 Sender records `converter-v2-job-execution-trace-v1` without opening a
controller connection and exposes it through authenticated
`GET /api/v1/jobs/{jobId}/execution-trace`. The recorder keeps host receipt
time separate from controller status time, records poll intervals and gaps,
bounds/truncates storage, seals with SHA-256 and appends an explicit terminal
sample. Acknowledgement counters are named acknowledged, never completed,
because `ok` means accepted into the planner.

Windows post-processing normalizes that raw artifact to
`xytheta-controller-execution-trace-v1` and applies a deterministic monotonic
sequence alignment against the ordered planned stroke angles. It records the
assigned controller A/nominal bed angle, bracketing status samples and times,
interpolation fraction, alignment error/confidence and ambiguity. Sparse
interpolation, repeated-angle ambiguity or downsampling prevents
`usable_for_angle_attribution`.

All resulting records are controller-reported-only. They assert no physical
angular truth, independent measurement, mesh-update authority or G-code
change.

## Consequences

- Normal prints gain angle provenance without extra motion or full-bed camera
  visibility.
- Camera comparison still uses observed ink and must not mistake the aligned
  controller trace for a drawing measurement.
- A Sender trace cannot claim the Windows job-manifest hash; binding uses
  immutable job ID, revision and G-code SHA-256, with optional manifest-hash
  verification when attached later.
- Planned contour vertices still omit emitted G1 subdivisions, travel, pen,
  dwell and park blocks. Current angle-only alignment is therefore provisional
  and explicitly flags interpolation/ambiguity. The next accuracy upgrade is
  converter-emitted line-indexed machine trajectory provenance, after which
  status `MPos` can be projected onto the actual machine polyline and bounded
  by acknowledged-command progress.
- Default controller status cadence may be 500 ms while the recorder samples
  at 50 ms. Traces record both, preserve gaps and never fabricate intermediate
  status. A lower configured probe cadence can be evaluated for calibration
  runs; it is not silently assumed.
- Held-angle selected witness marks can later provide stronger physical-angle
  training evidence while this recorder continues to provide per-print
  telemetry for diagnostics and coverage.

Related: [ADR-020](ADR-020-offline-post-print-calibration-analysis.md),
[ADR-021](ADR-021-optional-post-print-recalibration-workflow.md),
[execution time-warp research](../research/2026-12-25-execution-time-warp-and-held-angle-witnesses.md).
