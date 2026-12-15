---
id: WSW-20261215-011
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - sender-core
  - sender-service
  - sender-client
  - wpf-host
  - hmi
  - tests
tags:
  - converter-v2
  - iosender
  - controller-session
  - settings
  - runtime-controls
  - feed-override
  - hmi
  - tests
related:
  - ADR-021
  - ADR-022
  - ADR-026
  - ADR-028
  - ADR-096
---

# Add controller settings and job-scoped runtime controls

## Summary

Converter V2 and the Pi sender now expose a typed controller-session slice:
read-only grblHAL settings plus nonpersistent feed override and active-job
hold/resume/stop. The desktop Device stage shows the settings and live runtime
controls. The HMI can exercise the same job-scoped runtime controls only when
its explicit default-off proxy flag is enabled.

## Reason

The ioSender migration needs to expose plotter-relevant machine settings without
treating every action as one authority. Persistent `$` settings must remain
Idle-only and desktop-owned, while an operator needs feed override and
hold/resume/stop during a running job or a paused feed hold.

The HMI is also reachable through Tailscale Serve, so enabling runtime mutation
must be an explicit deployment decision rather than an implicit consequence of
read-only monitoring.

## Implementation

- Extend `IControllerTransport` into the controller-session seam for explicit
  capabilities, read-only configuration snapshots, state-scoped runtime state,
  and feed override.
- Add a pure grblHAL `$id=value` parser and catalog. It ignores status frames,
  `ok`, comments, and `$N` lines; rejects malformed/duplicate numeric settings;
  retains unknown IDs; validates known numeric values; and computes a stable
  configuration fingerprint.
- Extend `MockControllerTransport` with a representative read-only snapshot and
  nonpersistent runtime controls. Feed override is allowed only while Running
  or Held and resets on stop. Persistent writes and motion authority stay
  disabled.
- Add supervisor methods and authenticated service/client routes for settings,
  runtime state, feed override, and active-job hold/resume/stop. Runtime routes
  are job-scoped and do not require the owner lease.
- Add a dedicated Device-stage settings/feed/pause/resume/stop ViewModel and
  panel. Unknown settings remain visible and read-only; Stop is confirmed and
  explicitly distinguished from the physical E-stop.
- Add HMI server-side allowlisted proxies for feed/hold/resume/stop behind
  `--allow-runtime-controls` (default off), plus a small read-only settings
  subset on System status. The bearer token remains server-side and no generic
  passthrough, persistent write, or raw command route exists.
- The existing controller `$$` snapshot is mock data in this milestone. The
  read-only Telnet probe remains a separate observation path and must be merged
  into one session with any future real runtime transport.

## Verification

- Clean isolated worktree with only this milestone applied:
  - Release solution build: zero warnings, zero errors.
  - xUnit v3/MTP: `394/394` passed.
- Core/API/UI coverage includes parser/fingerprint/unknown IDs, malformed input,
  capability separation, Run/Held feed override, no-lease active-job
  hold/resume/stop, stop reset, bearer auth, state conflicts, absence of a
  settings-write route, read-only UI grouping/filtering, and runtime gating.
- HMI tests:
  - Python proxy suite: `23/23` passed.
  - Node smoke suite: passed, including live runtime requests, default-disabled
    proxy behavior, rejection feedback, confirmation, and the read-only settings
    subset.
- `git diff --check` passed for the scoped files.

## Struggles and rejected approaches

- Reusing the owner lease for feed override or pause/resume/stop was rejected
  because those controls must remain usable by the operator while the desktop
  owns the active job.
- Exposing generic `/api/sender/*` mutation passthrough was rejected because it
  would bypass typed job-state and payload validation.
- Automatically enabling HMI mutation routes was rejected because the same HMI
  origin is reachable through Tailscale Serve. The explicit proxy flag keeps
  remote monitor-only deployments safe by default.
- Treating runtime override as a `$` setting was rejected because it is
  transient controller state and must not persist across jobs or resets.
- Claiming real RP23CNC integration was rejected because this slice is still
  mock/no-hardware-authority and has no persistent settings writer.

## Risks and follow-up

- Before real hardware use, the separate read-only Telnet probe and live
  runtime/job transport must become one physical controller session.
- The future real transport must map target feed percentages to serialized
  real-time override commands and read the actual percentage from controller
  `Ov:` status.
- Pause/Resume/Stop in real hardware still require a validated pen-clear,
  toolhead re-engage, and resume sequence; the current mock transport does not
  prove paper-safe pause behavior.
- Persistent controller-setting writes remain an Idle-only desktop transaction
  with a risk whitelist, write journal, readback, rollback, and recovery state.
- Enabling `--allow-runtime-controls` affects every client that can reach the
  HMI origin until a dedicated local-operator channel is designed.

## Files

- Sender.Core: controller contracts, parser, mock session, supervisor runtime.
- Sender.Service and Sender.Client: authenticated routes and typed client calls.
- Host: Device controller settings/runtime ViewModel and WPF panel.
- HMI: fixed proxy routes, transport deck wiring, read-only settings card.
- Tests/docs: Core, API, Host, HMI proxy/smoke, ADR-096, supervisor contract,
  service/v2/software/HMI READMEs, engineering log, and roadmap.
