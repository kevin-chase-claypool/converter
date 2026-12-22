# ADR-096: Controller-session capabilities and job-scoped runtime controls

- Status: accepted
- Date: 2026-12-15
- Amended by: ADR-105 for enabled phone/laptop operator controls and Start
- Related: ADR-021, ADR-022, ADR-026, ADR-028

## Context

The Converter V2 sender API already had job upload, validation, preflight, and
mock job transitions. The next ioSender migration slice must expose
plotter-relevant controller settings without confusing three different kinds of
authority:

- observing controller identity, alarms, and configuration;
- changing transient controls while a job is Running or Held; and
- changing persistent `$` settings, which requires an Idle controller.

The existing mock job transport also had no typed settings or runtime-control
seam. Adding raw command passthrough would let callers bypass validation,
ownership, and future safety rules.

## Decision

- Extend `IControllerTransport` as the controller-session seam for capabilities,
  read-only configuration snapshots, and job-scoped runtime controls.
- Report capabilities explicitly instead of deriving all authority from one
  boolean. Persistent settings writes remain disabled.
- Model feed override as a nonpersistent runtime control available only while
  the controller is Running or Held. It does not require the desktop owner
  lease.
- Expose job-scoped hold, resume, and stop as typed operations without an owner
  lease. They resolve the active job and delegate to the existing supervisor
  job state machine.
- Keep persistent controller-setting writes as a future, separately gated
  desktop-only transaction. No generic command or settings-write endpoint is
  added.
- Expose authenticated typed sender routes and focused client methods for
  settings snapshots, runtime state, feed override, hold, resume, and stop.
- The HMI proxy exposes those runtime POST routes only when explicitly enabled
  at startup. It keeps the bearer token server-side and never exposes a generic
  passthrough. The default remains read-only because the same HMI origin is
  reachable through Tailscale Serve.
- The read-only grblHAL Telnet probe remains separate while all runtime-capable
  transports are mock-only. Before enabling a real runtime transport, the
  probe and live job/runtime transport must use one physical controller-session
  instance.

## Consequences

- Converter V2 can display a read-only controller snapshot and change live feed
  override or hold/resume/stop while a mock job is Active.
- Runtime controls cannot accidentally unlock persistent settings writes, job
  Start, or motion authority.
- HMI runtime access is a deliberate deployment choice rather than an implicit
  consequence of opening the monitor.
- The mock transport now exercises the same typed seam future controller
  adapters must implement, without claiming real hardware integration.

## Verification

- Core parser/snapshot, state-scoped runtime, and no-lease feed tests pass.
- Authenticated client/process tests cover settings reads, runtime reads, feed
  override, hold/resume/stop, no owner lease, bounds/state conflicts, and absence
  of a persistent settings-write route.
- Device-stage ViewModel tests cover read-only grouping/filtering, runtime
  capability gating, feed override, pause/resume/stop events, and errors.
- HMI proxy and smoke tests cover default-disabled runtime routes, typed
  validation, authenticated forwarding, the read-only settings subset, and
  confirmation behavior.
