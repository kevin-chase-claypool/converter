# ADR-021: Offer optional post-print recalibration, then activate validated results immediately for future prints

- Status: accepted; offline/synthetic workflow, durable store, manifest sidecar
  and HMI demo implemented; live Pi/Windows adapters and hardware qualification
  pending
- Date: 2026-12-23

## Context

The operator needs one simple, repeatable process after each print. The active
profile `c_old` must remain pinned for every job already generated or running.
Camera inspection and candidate fitting are expensive and unnecessary when
the operator does not want to recalibrate after a particular print.

The existing analysis records already enforce the important technical
boundaries: post-print capture follows confirmed safe completion and pen park,
ambiguous/paper-shifted evidence is not promoted, the candidate is built atop
`c_old`, and validation must pass before activation.

## Decision

The normal per-job workflow is:

```text
1. Generate/run current print with pinned approved mesh c_old
2. Print reaches normal M2 end, sender drains, controller is Idle,
   and pen end-print park/clearance is confirmed
3. Present the optional operator choice:

       Create a new compensation mesh after this print?
       [ Keep current mesh ]   [ Analyze for new mesh ]

4. If operator keeps current mesh:
       - do not start the metrology scan for this job
       - retain c_old
       - resolve the post-print transaction and allow the next print

5. If operator chooses to create a mesh:
       - Pi scans bed fiducials first, optional paper fiducials second,
         then completed-artwork tiles while the drawing/tape remain installed
       - Pi durably packages the job and captures and synchronizes to Windows
       - Windows verifies the pinned job/profile and computes residuals
       - Windows produces c_candidate = c_old + delta_camera using the
         existing theta-bed-compensation-v2 representation
       - candidate must pass the independent/held-out validation and safety
         gates defined by the calibration policy

6. If validation fails, evidence is insufficient, or analysis is ambiguous:
       - retain c_old
       - do not increment the approved generation
       - record the concrete reason and allow Retry or Keep Current

7. If validation passes under the operator's explicit bounded choice:
       - compute the candidate-versus-current mesh change summary at every
         candidate station: changed count/fraction, mean, RMS, p95 and maximum
         correction-vector delta in millimetres
       - present that delta alongside validation baseline/candidate RMS,
         maximum, improvement, missing/extra ink and repeatability
       - wait in "awaiting operator approval" without changing the current
         profile
       - operator chooses [ Keep current mesh ] or [ Apply new mesh ]

8. Only after explicit Apply new mesh:
       - durably store the validated candidate as approved generation N+1
       - atomically make it current in immediate succession
       - apply it only when generating/pinning jobs that have not yet started
       - retain N, N-1 and N-2/protected unresolved-job references

9. The completed print remains forever associated with c_old. No step may
   regenerate, resume or otherwise alter that completed job using c_new.
```

The initial **Analyze for new mesh** choice authorizes computation only. It is
not activation approval. The operator cannot judge whether a change is worth
making until the UI reports how far the proposed mesh moves from `c_old` and
what validation says about the expected accuracy change. Passing gates make the
candidate eligible for that review; only **Apply new mesh** starts activation.
A failed validation never reaches the approval state and may offer a separate
operator-approved validation print.

## Ease-of-use requirements

- The option appears immediately after confirmed safe print completion; the
  operator does not have to navigate to a separate calibration tool.
- Default/no-action outcome is **Keep current mesh**.
- The operator does not supply file paths, hashes, profile JSON, camera
  endpoints or Windows commands.
- Pi-to-Windows transfer and retry/resume are automatic and durable.
- During work, the UI shows one high-level stage: scanning, syncing,
  analyzing, validating, awaiting approval or activating.
- The approval card shows plain-language mesh magnitude and predicted
  improvement, with technical station counts/details available on expansion.
- Final status is one of: **Current mesh kept**, **New mesh generation N
  active for future prints**, or **No update—reason/retry**.
- A camera, network or Windows failure never commands motion and never
  activates a profile.

## Activation rules

- A profile is pinned when a job is generated and verified again when
  submitted. The Pi must reject a job whose pinned profile changed.
- `c_new` affects only jobs generated after durable activation. If a future
  job's G-code was already generated with `c_old`, it is not a new-print
  candidate until regenerated with `c_new`; the current job and any already
  submitted/running job remain on their pinned versions.
- Activation and current-pointer update are one durable transaction after
  validation and retention protection. Crash/recovery must yield either all
  old or all new.
- A declined option, insufficient evidence, failed validation, canceled sync
  or operator rejection does not consume a generation.

## Consequences

- Normal painting can remain a painting-only workflow unless the operator
  opts into recalibration.
- Choosing Analyze authorizes one attempt; applying the validated result is a
  separate informed decision after seeing mesh delta and validation benefit.
- Ordinary artwork jobs may not contain enough spatial/angular coverage for a
  trustworthy mesh update. The optional workflow must report insufficient
  evidence rather than invent a profile.
- Dedicated held-out calibration/validation geometry may still be required
  for repeatable profile promotion. Its scheduling must remain explicit and
  safe, but can be offered as the next step after an insufficient-evidence
  result.
- This workflow supersedes any proposal to auto-scan every completed print
  without asking first.

Related: [ADR-020](ADR-020-offline-post-print-calibration-analysis.md),
[camera-inspection/architecture.md](../../camera-inspection/architecture.md),
[camera-inspection/roadmap.md](../../camera-inspection/roadmap.md).

## Implemented synthetic foundation (2026-12-23)

`post_print.workflow` and `post_print.store` implement the state machine and
SQLite/WAL transaction layer. `post_print.SyntheticWorkflowAdapter` and tests
cover prompt gating, decline/no-scan, success and `N+1` promotion, validation
failure/retry, candidate-change summary before approval, adapter failure/cancel,
restart/idempotency, stale revisions,
generation retention and old/fresh job pinning.

`converter_core.job_manifest` now builds the pinned sidecar, and
`gcode.convert_file` emits it automatically alongside G-code without changing
G-code bytes. The HMI demo shows the optional
choice, displays mean/max mesh delta and baseline/candidate RMS at the approval
stage, and does not activate until Apply new mesh. All camera, scan,
analysis and validation stages in that demo are explicitly simulated. No Pi
sender, real camera capture, Windows service or live profile activation exists.
