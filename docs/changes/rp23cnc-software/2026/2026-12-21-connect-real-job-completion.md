---
id: RPSW-20261221-008
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
  - v2/src/ConverterV2.Sender.Core/SenderSupervisor.Completion.cs
tags:
  - grblhal
  - sender
  - completion
  - p115
  - m2
  - park
  - work-queue
related:
  - RPSW-20261221-007
  - docs/integration/SENDER_SUPERVISOR_API.md
---

# Connect real grblHAL job completion to the supervisor

## Summary

The real transport now produces typed completion evidence and the supervisor
automatically advances a completed real-controller job. Acceptance still
requires normal M2/M30, all lines acknowledged, fresh Idle, exact P115
pen-clear acknowledgement, and measured completion at the commanded G53 park
position.

## Reason

The real transport could stream a job and wait for Idle but did not expose
that result to `SenderSupervisor`. A physically finished job therefore stayed
`Running`, could not advance an Upload-and-print package, and had to rely on
the non-HTTP external completion call. A drawing test needs the same trusted
completion lifecycle as production.

## Implementation

- `GrblHalControllerTransport` implements
  `IControllerJobCompletionEvidenceSource` and creates a per-job completion
  task before streaming begins.
- During lockstep streaming it tracks pen state and exact
  `[MSG:P115 toolhead completion acknowledged]` responses. Q0 can prove an
  initial clear state; Q1 proves clear only when the preceding pen command was
  M5.
- After all lines and a fresh Idle report, it records normal M2/M30, drained
  sender, controller Idle, pen-clear, and G53-park verification within 0.25 mm.
  Missing or incomplete evidence is returned to the supervisor as an explicit
  rejection rather than silently completing.
- `SenderSupervisor` starts a completion monitor only for transports that
  implement the new evidence interface. Verified evidence flows through the
  existing `AcknowledgeJobCompletionAsync` boundary, including work-queue
  continuation and history. Transport cancellation and ordinary manual
  acknowledgement races are ignored; an active job with transport failure is
  faulted.

## Verification

- Debug suite: **483/483** passed.
- Release build: **0 warnings, 0 errors**.
- Release suite: **483/483** passed.
- New tests cover exact P115/M2/G53 evidence generation and automatic
  `Running -> Completed` transition through `SenderSupervisor` with the real
  transport over the loopback fake controller.
- No controller command, deployment, or motion was performed for this code
  milestone.

## Struggles and rejected approaches

Marking completion from Idle alone was rejected because Idle does not prove
M2, pen clearance, sender drain, or final park. Treating any M5 or any P115
response as clear was rejected because P115 Q1 is also the contact-ready
check after M3. The implementation binds Q1 to the last pen state and requires
the terminal M2/M30.

## Risks and follow-up

- This is fake-controller verified only until deployed and exercised with the
  simple drawing.
- The park tolerance is a fixed 0.25 mm and should be reviewed against loaded
  machine repeatability.
- Reconnect and character-counting flow control remain open.

## Files

- `v2/src/ConverterV2.Sender.Core/IControllerJobCompletionEvidenceSource.cs`:
  transport-to-supervisor contract.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs`: command
  evidence tracking and terminal completion.
- `v2/src/ConverterV2.Sender.Core/SenderSupervisor.Completion.cs` and
  `SenderSupervisor.cs`: automatic trusted completion monitor.
- `v2/tests/ConverterV2.Tests/GrblHalControllerTransportTests.cs`: direct and
  supervisor completion coverage.
- `docs/integration/SENDER_SUPERVISOR_API.md`, `INTERFACES.md`, service
  README, `docs/project/ROADMAP.md`, and `ENGINEERING_LOG.md`: current boundary
  and verification.
