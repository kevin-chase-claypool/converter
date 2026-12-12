---
id: WSW-20261212-002
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - converter-v2
  - pi4
  - sender
  - aspnet-core
  - api
  - systemd
tags:
  - converter-v2
  - pi4
  - sender
  - motion-supervisor
  - mock-transport
  - aspnet-core
  - loopback
  - bearer-token
  - job-lifecycle
  - linux-arm64
  - systemd
related:
  - ADR-020
  - ADR-021
  - ADR-022
  - SENDER_SUPERVISOR_API
---

# Stage the headless Pi sender service

## Summary

Added a Linux-compatible .NET 10 sender service boundary for the Raspberry Pi4.
The staged service exposes an authenticated loopback API for status, idempotent
G-code upload, and mock start/pause/resume/stop actions.

It always reports `hardwareAuthority=false`. It does not connect to grblHAL,
RP23CNC, the HMI, Windows Converter V2, or physical hardware.

## Reason

The Pi HMI requires one future sender/motion supervisor, while Converter V2 and
the HMI must not create competing controller connections. The Windows ioSender
WPF application cannot run on the Pi.

Before porting a real transport, the system needs a runnable, testable service
contract covering authentication, upload limits, immutable job identity,
idempotency, and lifecycle transitions.

## Implementation

- Added `ConverterV2.Sender.Core` with controller/job state, transport
  contracts, SHA-256 job identity, upload limits, idempotency, and mock
  lifecycle behavior.
- Added `ConverterV2.Sender.Service` as an ASP.NET Core host bound to
  `127.0.0.1:8767` by default.
- Required a bearer token of at least 32 characters from
  `CONVERTER_V2_SENDER_TOKEN` for every `/api` route.
- Added `/healthz`, status, list/get job, raw G-code upload, start, pause,
  resume, and stop routes.
- Added string JSON enums, `400/401/404/409/413` failure handling, an 8 MiB
  default upload limit, and in-memory job storage.
- Added systemd and environment templates under `v2/deploy/rpi4`.
- Added Linux ARM64 framework-dependent publish support.
- Updated the Device migration map to show sender API staging while retaining
  the locked motion gate.

## Verification

- Debug/Release-compatible solution build: zero warnings, zero errors.
- xUnit v3/MTP: `27` passed, zero failed or skipped.
- Mock unit tests: no hardware authority, deterministic upload hash,
  idempotency, size rejection, and full lifecycle.
- Live loopback API:
  - Missing token: `401`.
  - Health: `serviceMode=mock`, `hasHardwareAuthority=false`.
  - Upload: created immutable job `d8666480bb53-ea5b0023`.
  - Repeat upload with same idempotency key returned the same job.
  - Start: `Running`.
  - Pause: `Held`.
  - Resume: `Running`.
  - Stop: `Stopped`; controller returned to `Idle`; active job cleared.
- Startup with `http://0.0.0.0:8767` was rejected by the loopback-only guard.
- Linux ARM64 framework-dependent publish passed and produced the service
  apphost plus core assemblies.

The service was stopped after verification. No machine/controller connection
was created.

## Struggles and rejected approaches

- Running the WPF ioSender fork on the Pi was rejected because WPF is not a
  Linux UI platform and the upstream project depends on Windows/.NET Framework
  components.
- Copying the complete ioSender application was rejected. This stage uses a
  narrow HTTP/job/state boundary that can later incorporate selected migrated
  ioSender logic.
- An unauthenticated API was rejected even on loopback.
- Returning enum numbers was corrected to stable string states such as
  `Running`, `Held`, and `Stopped`.
- Installing the .NET Framework 4.6.2 targeting pack remains out of scope; this
  service targets .NET 10.

## Risks and follow-up

- The controller transport is a mock. Real serial/Telnet/WebSocket transport is
  not implemented.
- Jobs are in memory and disappear on restart.
- The HMI and Windows clients are not connected to this API yet.
- Controller alarm/status parsing, sender drain, completion, P100 registration,
  pen-clear/park proof, stale-state rejection, and persistent profile/job
  identity remain required.
- The systemd unit must be validated on the actual Debian 13 ARM64 Pi4,
  including runtime installation, service account, firewall, token permissions,
  restart behavior, and memory use.
- Do not proxy the raw API publicly. Use Tailscale Serve or equivalent
  authenticated access if Windows needs the HMI/API remotely.

## Files

- `v2/src/ConverterV2.Sender.Core/**`: state, transport contract, mock
  transport, job hashing, limits, idempotency, and supervisor.
- `v2/src/ConverterV2.Sender.Service/**`: HTTP API, authentication, JSON
  contract, local run instructions.
- `v2/tests/ConverterV2.Tests/SenderSupervisorTests.cs`: sender-core tests.
- `v2/deploy/rpi4/**`: systemd, environment, and staged deployment procedure.
- `docs/integration/SENDER_SUPERVISOR_API.md`: current API contract.
- `docs/decisions/ADR-022-pi-sender-service-staging.md`: lasting service
  boundary decision.
- `docs/integration/INTERFACES.md`, `v2/README.md`, `software/README.md`,
  `hmi/README.md`, `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: current-state and navigation updates.
