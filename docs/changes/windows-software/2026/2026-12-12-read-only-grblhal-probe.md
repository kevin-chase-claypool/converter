---
id: WSW-20261212-004
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - sender-core
  - sender-service
  - grblhal-probe
  - pi4
tags:
  - converter-v2
  - pi4
  - sender
  - grblhal
  - telnet
  - read-only-probe
  - status-parser
  - alarm
  - stale-state
  - reconnect
  - fake-controller
  - ota
related:
  - WSW-20261212-003
  - ADR-022
  - ADR-023
  - SENDER_SUPERVISOR_API
---

# Add the Pi read-only grblHAL probe

## Summary

Added a disabled-by-default, read-only grblHAL Telnet probe to the Pi sender.
It captures the controller banner, polls status with `?`, parses state and
machine position, reports freshness/disconnection, and reconnects automatically.

The probe has no G-code or motion command path. `hasHardwareAuthority` remains
`false`, and the existing job lifecycle remains mock-only.

## Reason

The Ethernet switch is not installed, but connection, parser, stale-state, and
reconnect behavior can be implemented and tested now. Using the existing
Start/Pause/Resume/Stop transport for this work would accidentally create a
premature motion-control path.

A separate observation boundary lets the project test the real protocol shape
without granting hardware authority or enabling HMI/Windows job controls.

## Implementation

- Added `GrblHalTelnetClient`, which opens one TCP connection, reads the banner,
  sends only the real-time status query `?`, and reads status responses with
  bounded timeouts.
- Added `GrblHalStatusParser` for Idle, Run, Hold, Jog, Alarm, Door, Check,
  Home, Sleep, Tool, raw state, raw line, and X/Y/Z/A/B machine position.
- Added `GrblHalProbeOptions` with disabled-by-default configuration for host,
  port, polling, connect/banner/status timeout, stale threshold, and reconnect
  delay.
- Added `ControllerProbeMonitor` as an optional hosted service. It reports
  `Disabled`, `Connecting`, `Connected`, `Stale`, or `Disconnected`, retains
  the latest observation, and retries after failures.
- Added the probe snapshot to `/healthz` and `/api/v1/status`, plus
  authenticated read-only `GET /api/v1/controller`.
- Added the default probe variables to `sender.env.example` and the initial
  installer-generated environment. Existing root-owned env files are preserved,
  so the deployed probe remains disabled unless deliberately enabled.
- Kept the OTA health gate independent of whether the probe is enabled: it still
  requires mock service mode, no hardware authority, and a present
  `controllerProbe` object.

## Verification

- Locked restore passed.
- Release build passed with zero warnings and zero errors.
- xUnit v3/MTP passed `32/32`.
- Parser tests verified Idle, Alarm, and `Hold:0` substate handling, raw status,
  and machine position.
- A fake TCP controller verified banner capture and proved that the only request
  byte received was `?`.
- A reconnect test dropped the first fake-controller connection and verified the
  monitor reconnected to a second connection with fresh Idle status and
  position.
- Probe-disabled local service verification reported:
  - `serviceMode=mock`
  - `hasHardwareAuthority=false`
  - mock `controllerState=Idle`
  - `controllerProbe.enabled=false`
  - `controllerProbe.connectionState=Disabled`
- OTA deployed release `d42c5d9d-dirty-20261213003548` to Pi4.
- Live Pi verification reported an active sender, loopback-only listener,
  unchanged HMI service, `hardwareAuthority=false`, probe disabled, and the
  same read-only snapshot through health, status, and controller routes. The Pi
  held zero TCP connections to `10.10.10.2` while the probe was disabled.

## Struggles and rejected approaches

- `StreamReader.DisposeAsync` was assumed during the first client build but is
  unavailable in the target API. Synchronous reader disposal corrected it.
- The first reconnect test treated normal TCP EOF during test teardown as a
  malformed status request. The fake server now distinguishes a clean close
  from an invalid non-`?` byte.
- Reusing `IControllerTransport` for observation was rejected because it would
  expose Start/Pause/Resume/Stop alongside status parsing and make motion
  authority harder to keep false.
- Enabling the probe by default was rejected. The default service performs no
  controller connection.

## Risks and follow-up

- No real RP23CNC connection has been attempted because the switch and isolated
  `eth0` profile are not installed.
- The current client targets the verified plain Telnet banner/status path.
  Telnet option negotiation remains unhandled unless controller testing proves
  it necessary.
- A fresh probe `Idle` is observation only. Durable jobs, acknowledged
  preflight, pen-clear/park proof, profile identity, and single-owner lease are
  still required before Upload/Start authority.
- The HMI and Windows Device stage are not connected to the probe yet.
- Probe polling and reconnect behavior must be tested against the actual
  controller after the switch is installed.

## Files

- `v2/src/ConverterV2.Sender.Core/GrblHalProbeContracts.cs`: probe state,
  controller state, and machine-position contracts.
- `v2/src/ConverterV2.Sender.Core/GrblHalProbeOptions.cs`: bounded probe
  configuration and validation.
- `v2/src/ConverterV2.Sender.Core/GrblHalStatusParser.cs`: grblHAL status
  parsing.
- `v2/src/ConverterV2.Sender.Core/GrblHalTelnetClient.cs`: read-only TCP client.
- `v2/src/ConverterV2.Sender.Service/ControllerProbeMonitor.cs`: polling,
  stale-state, and reconnect hosted service.
- `v2/src/ConverterV2.Sender.Service/Program.cs`: configuration and API
  integration.
- `v2/tests/ConverterV2.Tests/GrblHalProbeTests.cs`: parser, status-only
  traffic, and reconnect tests.
- `v2/deploy/rpi4/sender.env.example`,
  `v2/deploy/rpi4/install-sender-release.sh`: disabled-by-default deployment
  settings and health-gate validation.
- `docs/decisions/ADR-023-read-only-grblhal-probe.md`: lasting boundary.
- `docs/integration/SENDER_SUPERVISOR_API.md`,
  `docs/integration/INTERFACES.md`: API and integration contract.
- `v2/README.md`, `software/README.md`,
  `v2/src/ConverterV2.Sender.Service/README.md`,
  `v2/deploy/rpi4/README.md`: current behavior and operation.
- `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: focused sequence, progress, and evidence.
