# ADR-111: Sequential manual pen changes and Sender-owned boundary pause

- Status: accepted
- Date: 2026-12-22
- Related: ADR-105, ADR-106, ADR-109, ADR-110

## Context

CMYK packages already used verified completion to advance Yellow → Cyan →
Magenta → Black after one Home & Register. Operators also need to change
physical pens between those channels. Presenting all remaining color prompts
at once obscures which single pen belongs in the plotter next, while making
the operator repeat registration would disrupt the shared page frame.

An immediate feed hold can stop a motion planner mid-stroke. A useful
operator pause therefore needs to stop sending work at a controller-
acknowledged pen-up boundary while remaining owned by the single Sender
session. The same telemetry should also improve remaining-time estimates
without claiming that operator-controlled pen-change waits are machine time.

## Decision

- Persist `SenderPackagePenChangeMode` as `Automatic` or `Manual` on uploaded
  packages, include it in package identity, and preserve it on reprint.
  Converter V2 defaults CMYK packages to `Manual` through its Device checkbox.
- In `Manual` mode, verified completion and parking of Y, C, or M clears the
  process-local continuation and publishes `AwaitingPenChange` with exactly
  one `currentChannel`. The existing guarded package `/print` request becomes
  confirmation for that channel only: Cyan after Y, Magenta after C, then
  Black after M. Registration remains valid and is not repeated. `Automatic`
  mode retains the previous unattended continuation.
- Sender owns `pause-after-stroke`. The route is job-scoped, requires a
  Running job whose program contains `M5` followed by `G65 P115 Q0/Q1`, and
  sets a pending gate rather than sending realtime feed hold. The stream loop
  continues through the current stroke, observes the acknowledged clear
  boundary, and holds before sending the next command. Resume releases that
  same gate; Stop cancels it and follows the existing controlled-stop path.
  Every operator surface exposes exactly one **Pause** button backed by this
  route and enabled only when Sender reports the safe-boundary capability.
- The real transport counts Draw, Travel, Tool, Dwell, and Other commands and
  publishes completed/total counts plus exponentially weighted acknowledgement
  latency. HMI ETA blends remaining per-phase time with the calibrated plan
  and estimates whole-package motion from live, stored, or measured
  completed-channel timing. Manual pen-change waits are excluded.
- Failed initial controller connection is non-fatal to the service. An
  established poll failure invalidates evidence, cancels the active stream,
  detaches and disposes the dead client, and allows `ControllerProbeMonitor` to
  open a fresh session without resuming the job.

## Consequences

- Every HMI asks for only the pen that is next, while Sender remains the sole
  package-order and motion authority. No browser chooses a channel or sends
  controller commands directly.
- A boundary pause leaves the controller stream idle at a confirmed pen-up
  rather than freezing a planner mid-segment. Resume does not need another
  cycle-start byte because the stream gate, not controller feed hold, owns it.
- There is no separate **After stroke** button. The ordinary Pause action has
  the safe boundary semantics, while Stop remains the immediate controlled
  stop. The immediate hold route stays API-compatible but is not a second
  operator control.
- Phase ETA improves as each command kind has acknowledgement samples. The
  current classification is deliberately coarse: all M3/M5/P115 commands share
  Tool, and G53 park remains Travel. Missing samples fall back to the calibrated
  plan or report that the motion estimate is pending.
- Manual-mode package time excludes human wait and cannot be presented as an
  autonomous projected finish. Character-counting flow control and clean
  shutdown qualification across repeated hot OTAs remain open.

## Verification

- Full Debug and isolated Release suites pass **522/522**, including package
  mode identity/reprint, sequential Y→C→M→K manual gating, phase telemetry,
  boundary-pause transport/supervisor behavior, client route coverage, and
  established-link reconnect.
- JavaScript syntax, phone smoke, desktop smoke, ETA-estimator, and WebGL
  renderer checks pass; the full HMI Python suite passes **78/78**.
- After the storm power-up, the existing isolated Ethernet profile was raised
  without changing settings and clean Sender/HMI releases
  `0a3cb029-20261223180728` / `0f51ca95-20261223182300` are active. Sender
  remains connected/fresh Idle with zero restarts, no active job/operation, and
  an empty queue. Windows Host was rebuilt and relaunched as PID `38824`; visual
  Device inspection confirmed one Pause control and no After stroke button on
  both the embedded HMI and Windows panel. No homing, macro, package,
  pen-change, boundary-pause, physical link-drop, or motion validation was
  performed.

## Files

- `v2/src/ConverterV2.Sender.Core/WorkQueueContracts.cs`,
  `IWorkQueueStore.cs`, and `SenderSupervisor.cs`.
- `v2/src/ConverterV2.Sender.Core/IControllerTransport.cs`,
  `GrblHalControllerTransport.cs`, `GrblHalProbeContracts.cs`, and
  `ControllerSettingsContracts.cs`.
- `v2/src/ConverterV2.Sender.Service/Program.cs` and
  `ControllerProbeMonitor.cs`.
- `v2/src/ConverterV2.Sender.Client/HttpSenderApiClient.cs`,
  `SenderClientContracts.cs`, and the Host CMYK/Device view models.
- `hmi/operator-controls.js`, `hmi/eta-estimator.js`, `hmi/app.js`,
  `hmi/desktop/desktop.js`, and `hmi/server.py`.
- Corresponding .NET, Node, and Python tests.
