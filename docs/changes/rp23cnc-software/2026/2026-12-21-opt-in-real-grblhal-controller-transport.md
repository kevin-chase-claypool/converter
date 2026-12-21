---
id: RPSW-20261221-001
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
  - v2/src/ConverterV2.Sender.Service/Program.cs
tags:
  - grblhal
  - telnet
  - sender
  - controller-transport
  - runtime-controls
related:
  - docs/integration/SENDER_SUPERVISOR_API.md
  - v2/src/ConverterV2.Sender.Service/README.md
---

# Add an opt-in real grblHAL controller transport

## Summary

Converter V2 Sender now contains a real grblHAL Telnet transport that can own
the single controller connection for status, settings, lockstep G-code
streaming, and optional realtime runtime controls. It defaults off and is not
deployed or enabled on RPI4-HMI.

## Reason

The Sender service could previously only use its mock transport for jobs; the
separate probe could observe status but deliberately could not send commands.
The next step toward controlling RP23CNC was to establish one real transport
without creating a second connection or enabling physical motion before
authoritative safety evidence exists.

## Implementation

- `GrblHalControllerTransport` implements `IControllerTransport` over one
  `GrblHalTelnetClient` session. It publishes fresh status/probe state, reads
  `$$` settings, streams nonblank G-code lines one at a time while awaiting
  `ok`, and waits for Idle before treating the stream as finished.
- Optional runtime controls implement feed override reset/plus/minus steps,
  feed hold, cycle start, and soft reset with the corresponding grblHAL realtime
  bytes.
- `GrblHalTelnetClient` serializes line commands and status reads, adds
  acknowledged command-line sends, and writes realtime bytes directly to the
  network stream.
- `Program.cs` selects the real transport only when
  `Sender:ControllerTransport:Enabled=true`. Real transport and the separate
  read-only probe are mutually exclusive. Hardware authority and runtime
  controls each require their own additional explicit flag.
- Production safety remains `UnsafeMachineSafetyStateSource`; Preflight and
  Start remain fail-closed even when the source transport is configured.

## Verification

- New fake-controller tests cover status and settings reads, lockstep
  acknowledged streaming, hardware-authority lockout, realtime controls, and
  the unchanged fail-closed safety gate.
- Debug test suite: **463/463** passed.
- Release build: **0 warnings, 0 errors**.
- Release test suite: **463/463** passed.
- No hardware command, motion, homing, registration, or deployment was
  performed.

## Struggles and rejected approaches

Writing grblHAL realtime bytes through the existing ASCII `StreamWriter`
turned values above `0x7f` into `?`. Runtime commands now bypass the writer and
go directly to the `NetworkStream`. Combining the real transport with the
read-only probe would create a second controller client, so configuration
rejects enabling both.

## Risks and follow-up

- The source has no automatic reconnect loop after disconnect.
- Lockstep line/`ok` streaming is intentionally simple and does not implement
  grblHAL character-counting flow control; throughput is not yet qualified for
  production jobs.
- Job completion is observed as controller Idle, but no trusted transport event
  yet feeds `AcknowledgeJobCompletionAsync` or package continuation.
- Authoritative homed, P100-registered, pen-clear, parked, profile, and plan
  revision evidence is still absent. The unexplained raw `Pn:ZAP` status must
  also be physically resolved before motion.
- Do not deploy or enable this transport on RPI4-HMI for motion as part of this
  milestone.

## Files

- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs`: real
  single-session controller transport.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransportOptions.cs`:
  default-off configuration and validation.
- `v2/src/ConverterV2.Sender.Core/GrblHalTelnetClient.cs`: serialized command,
  status, and realtime-byte operations.
- `v2/src/ConverterV2.Sender.Core/GrblHalProbeContracts.cs` and
  `GrblHalStatusParser.cs`: optional feed-override status parsing.
- `v2/src/ConverterV2.Sender.Service/Program.cs` and
  `ControllerProbeMonitor.cs`: opt-in selection and probe integration.
- `v2/tests/ConverterV2.Tests/GrblHalControllerTransportTests.cs` and test
  support fakes: transport and safety-boundary coverage.
- `v2/src/ConverterV2.Sender.Service/README.md`, `v2/README.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, and
  `v2/deploy/rpi4/README.md`: current behavior and deployment boundary.
- `docs/project/ROADMAP.md` and `docs/project/ENGINEERING_LOG.md`: progress and
  session evidence.
