# Execution time-warp and held-angle witnesses for camera reconciliation

- Date: 2026-12-25
- Status: raw Sender trace and offline monotonic aligner implemented and
  synthetically verified; not deployed/live-tested on a motion job
- Decision: [`ADR-022`](../decisions/ADR-022-planned-controller-observed-trajectories.md)

## High-return direction

The camera measures the actual ink. The planned and controller-reported records
tell the analysis which expected xytheta trajectory that ink should be compared
against. No full-bed image or continuous camera visibility is required for the
telemetry layer.

There are three deliberately separate records:

```text
planned job manifest (what converter intended)
    +
Sender controller-status trace (what controller reported while job ran)
    -> monotonic alignment
controller-reported expected trajectory
    +
post-print camera ink measurement (what was actually drawn)
    -> residual(stroke, bed point, controller-reported angle)
    +
installed fiducial-ring calibration
    -> physical-angle uncertainty for later candidate mesh work
```

The raw trace is also useful when the job cannot be aligned: it records pauses,
stops, stale/disconnected status, controller state and acknowledged-command
progress without changing motion or safety.

## What is implemented

### Sender raw trace

`v2/src/ConverterV2.Sender.Core/JobExecutionTrace*` and the hosted Service
recorder write `stateDirectory/execution-traces/{jobId}.json`. The recorder:

- follows the existing active-job and probe snapshots; it opens no extra
  controller connection and sends no command;
- samples every50ms by default when the published snapshot changes;
- preserves host receipt time, controller status time, machine/work/work-offset
  XYZAB, controller state/freshness, stream/tool/pause state and command
  progress;
- records both recorder and controller-probe poll intervals;
- bounds to100,000 samples by default and reports truncation/dropped counts;
- checkpoints atomically, appends a terminal-state sample, seals with SHA-256
  and recovers unfinalized checkpoints after restart;
- serves `{ artifact, sha256 }` through bearer-auth
  `GET /api/v1/jobs/{jobId}/execution-trace` with404/409/507 failure rules.

The probe fields historically called “completed commands” are stored as
acknowledged counts/indexes in the execution trace. The controller increments
them when it accepts a line (`ok`), while motion may still be queued.

### Offline monotonic alignment

`software/converter_core/post_print/execution_trace.py` normalizes and
validates the raw trace, then aligns ordered planned contour samples against
controller-derived nominal bed angles by circular-angle dynamic time-warp:

- handles wrap/multiple turns, direction reversal, gaps and pause/resume;
- uses acknowledged command progress only as an optional monotone upper-bound
  anchor;
- records bracketing trace sequences/timestamps and interpolation fraction;
- marks repeated/equal-cost time mappings ambiguous;
- refuses failed/incomplete jobs, wrong identity, excessive angle mismatch and
  unsafe non-Idle completion;
- limits quadratic DP to800 points by default; downsampled results are marked
  unusable without review;
- sets controller-reported-only authority and never mesh/G-code authority.

`tools/align_execution_trace.py --job-manifest ... --controller-trace ...
--output ...` produces the aligned JSON and a compact summary. Camera ink
measurement remains separate downstream work.

## What this does not prove yet

1. **No physical-angle truth.** Work/machine A are open-loop controller
   coordinates. Ring calibration is still required to know their physical
   error/uncertainty.
2. **Not exact emitted-block provenance.** Job manifest vertices are planned
   contour points; the emitter may subdivide each segment into several G1
   lines and insert compensated moves, travel, pen, dwell and park commands.
   Current alignment is intentionally angle-sequence based and flags sparse or
   ambiguous results.
3. **No normal-motion deployment claim.** The Sender code and tests are
   committed on `v2/csharp-desktop`; deploying/restarting the Pi and recording
   a real job remain a controlled hardware step. The camera itself still must
   pass its pending post-power-cycle brightness gate.
4. **Not yet wired into residual/candidate fitting.** An aligned trajectory
   must be joined with camera-observed stroke correspondences before residuals
   use controller-reported rather than planned angles. Until aligner summary
   is usable and ring calibration exists, candidate promotion stays blocked.

## Next accuracy upgrade: emitted-block trajectory

Have the converter retain, without changing G-code bytes, each Sender-counted
emitted command with:

```text
gcode line/command index and kind
planned job/source segment/sample interval and interpolation fraction
compensated planned machine X/Y/A motor values
```

Then status `MPos` can be projected onto the actual emitted machine polyline,
monotonically bounded by acknowledged command index. That replaces angle-only
sequence matching with machine-position/time-warped projection and still
leaves physical angle to the ring.

## Complementary held-angle witness print

For promotion-grade calibration, use a separate explicit calibration job:

1. rotate to a target angle, settle and observe the ring to measure actual
   physical angle;
2. draw a small spatially distributed, geometry-coded witness constellation;
3. repeat over selected angles/spatial cells;
4. scan the finished witness sheet with the camera and compare observed ink
   with emitted expected strokes at each directly measured angle.

The witness codes identify angle groups without color; spatially distributed
repeats support finer mesh stations and uncertainty. This is stronger training
evidence than trying to reconstruct historical physical angle from ordinary
artwork. Ordinary prints use the telemetry trace for diagnostics/coverage;
held-angle witness runs supply the clearest candidates for independent
validation.
