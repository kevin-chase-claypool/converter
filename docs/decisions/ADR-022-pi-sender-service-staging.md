# ADR-022: Stage the Pi sender as a headless service

- Status: accepted
- Date: 2026-12-12
- Refined by: ADR-023

## Context

The Pi HMI requires one authenticated sender/motion supervisor. Windows
Converter V2 must not create a competing controller connection. The ioSender
WPF fork cannot run on the Linux Pi and includes Windows-only UI, missing binary
dependencies, and features outside the plotter scope.

A service boundary is needed before porting a real controller transport. The
stage must be runnable and testable without opening serial, Telnet, WebSocket, or
RP23CNC connections.

## Decision

Stage:

- `ConverterV2.Sender.Core` for controller/job state, transport contracts,
  upload hashing, idempotency, and the mock state machine.
- `ConverterV2.Sender.Service` as an ASP.NET Core loopback service on
  `127.0.0.1:8767`.
- Bearer-token authentication for every `/api` route.
- In-memory job storage, an 8 MiB default payload limit, and mock
  start/pause/resume/stop behavior.
- A Linux ARM64 publish path and systemd/environment templates under
  `v2/deploy/rpi4`.

The staged service reports:

```json
{
  "serviceMode": "mock",
  "hasHardwareAuthority": false
}
```

It never opens a controller transport and cannot move hardware.

## Consequences

- HMI and Windows clients can be developed against a stable API contract before
  hardware transport exists.
- Authentication, idempotency, upload sizing, job identity, and lifecycle
  transitions can be tested now.
- The service remains outside the safety-critical path until a real transport,
  persistent storage, controller status mapping, and acknowledged safe-state
  actions replace the mock.
- The Pi HMI Run controls remain disabled.
- The Windows client now supports disk-only authenticated upload/validate/
  preflight under ADR-028. Start Print remains disabled behind hardware and
  fresh safety evidence.

## Next gate

Port selected ioSender job/transport/status logic into `Sender.Core`, beginning
with mock-tested parsing and formatting and then the grblHAL simulator. Real
serial/Telnet transport requires:

- Mock and simulator state-machine parity.
- Controller alarm/status parsing and freshness.
- Durable job/profile identity.
- Stop and cancellation behavior.
- Pen-clear, full-retract, parked, and Idle proof.
- On-device systemd, loopback firewall, token rotation, and restart tests.

## Verification

- Solution build: zero warnings and zero errors.
- xUnit v3/MTP suite: 27 passed at staging.
- Linux ARM64 framework-dependent publish: passed.
- Live loopback API: unauthorized request returned `401`.
- Mock health: `serviceMode=mock`, `hasHardwareAuthority=false`.
- Upload idempotency, hash creation, start, hold, resume, stop, and return to
  Idle passed against the running HTTP host.

See [`../integration/SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md)
for the current contract.
