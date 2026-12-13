# ADR-023: Add a read-only grblHAL observation boundary

- Status: accepted
- Date: 2026-12-12
- Refines: ADR-022

## Context

The Pi sender must eventually become the sole owner of the RP23CNC connection.
Before the Ethernet switch or real controller transport is available, we need
to implement and test connection, banner, status, alarm, freshness, and
reconnect behavior without creating a path that can stream G-code or move
hardware.

Using the sender transport interface for initial development would encourage
Start/Pause/Resume/Stop to become reachable before durable jobs, acknowledged
safe state, and machine commissioning exist.

## Decision

Add a separate, disabled-by-default read-only observation boundary:

- `GrblHalTelnetClient` can open one TCP connection, capture the banner, send
  only the real-time status query `?`, and parse the response.
- `GrblHalStatusParser` maps Idle, Run, Hold, Jog, Alarm, Door, Check, Home,
  Sleep, Tool, and machine position without owning controller commands.
- `ControllerProbeMonitor` runs as an optional hosted service, polls at a
  bounded interval, marks stale/disconnected states, and reconnects.
- `/healthz`, `/api/v1/status`, and authenticated `/api/v1/controller` expose
  the latest observation.
- The probe remains separate from `MockControllerTransport`; the service keeps
  `hasHardwareAuthority=false`.
- The probe is disabled in the default environment and cannot be reconfigured
  through the sender HTTP API or HMI.

The probe has no public write method other than sending `?`. It must not expose
generic G-code, macros, jog, settings writes, or controller-socket access.

## Consequences

- Connection, parsing, stale-state, alarm, and reconnect behavior can be tested
  against a fake Telnet server before the switch arrives.
- A fresh observed `Idle` can eventually contribute to a preflight decision,
  but it is not sufficient to authorize Upload or Start.
- The mock job state and observed controller state remain distinct in the API,
  preventing `serviceMode=mock` from being mistaken for a real controller.
- Enabling the probe does not change serial permissions, job ownership,
  persistence, or motion authority.
- The current implementation handles the project's verified plain banner/status
  path. If the deployed Telnet service negotiates Telnet control options, that
  handling remains a separate reviewed requirement.

## Verification

- Parser tests cover Idle, Alarm, Hold substate, and X/Y/Z/A/B machine positions.
- A fake TCP controller verifies banner capture and that the only request byte
  sent is `?`.
- A reconnect test drops the first fake-controller connection and verifies a
  second connection reaches fresh Idle state.
- A probe-disabled service reports `hardwareAuthority=false`, mock controller
  `Idle`, and `controllerProbe.connectionState=Disabled`.
- Build passes with zero warnings/errors; the full suite passes.

## Related

- [`ADR-022`](ADR-022-pi-sender-service-staging.md)
- [`SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md)
- [`INTERFACES.md`](../integration/INTERFACES.md)
