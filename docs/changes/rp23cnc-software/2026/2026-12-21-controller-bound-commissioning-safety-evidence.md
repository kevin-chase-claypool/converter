---
id: RPSW-20261221-002
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
  - v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs
  - v2/src/ConverterV2.Sender.Service/Program.cs
tags:
  - grblhal
  - sender
  - safety
  - commissioning
  - home-register
  - pen-up-park
  - p113
  - p116
related:
  - RPSW-20261221-001
  - docs/integration/SENDER_SUPERVISOR_API.md
  - docs/integration/INTERFACES.md
---

# Add controller-bound commissioning and safety evidence

## Summary

The opt-in real Sender transport now has typed `G65 P113` HOME + REGISTER and
`G65 P116` PEN UP + PARK operations, a volatile controller evidence ledger,
and a fail-closed safety provider for Preflight. The default and deployed Pi
configuration remains mock/read-only; no real hardware command was sent.

## Reason

The first real-transport slice could observe status and stream commands but
could not distinguish an actually homed, registered, clear, or parked machine
from requested state. Preflight therefore remained permanently unavailable.
The next safe source slice needed controller-bound evidence that cannot be
created by flags, elapsed time, operator assertions, or mere Idle status.

## Implementation

- `GrblHalControllerTransport` implements typed commissioning operations.
  `HomeAndRegisterAsync` sends only `G65 P113`; `PenUpAndParkAsync` sends only
  `G65 P116`. Both require the real transport, explicit hardware authority, the
  separate default-off commissioning flag, fresh connected Idle state, and no
  active `Pn:` input flags.
- Evidence is recorded only after the exact controller macro completion message
  and two consecutive fresh Idle status reports. `P113` records home and P100
  registration only. `P116` records home, pen-clear, and parked while
  preserving prior registration evidence. A missing acknowledgement times out
  without recording evidence.
- The in-memory ledger is invalidated by job start, stop/soft reset, alarm,
  controller disconnect, protocol/transport failure, or service restart.
- `GrblHalTelnetClient` retains unsolicited protocol messages encountered by
  status polling so completion evidence cannot be lost to poll timing.
- `ControllerMachineSafetyStateSource` selects only for the real transport. It
  combines fresh controller observation with unexpired evidence, configured
  `Sender:Safety:ActiveProfileId`, a stored plan whose bytes still match the
  immutable job SHA-256, and absent `Pn:` flags. `MachineSafetySnapshot` and
  `MachineSafetyGate` now also require confirmed off-bed park state.
- When real transport is enabled, source maps two authenticated routes:
  `POST /api/v1/controller/home-register` and
  `POST /api/v1/controller/pen-up-park`. Each requires the owner lease and an
  exact `X-Commissioning-Confirm` value. Mock mode does not map them.

## Verification

- Debug suite: **473/473** passed.
- Release build: **0 warnings, 0 errors**.
- Release suite: **473/473** passed.
- Unit coverage includes active `Pn:ZAP` blocking before send, disabled
  commissioning sending nothing, missing acknowledgements leaving evidence
  false, exact `P113` then `P116` evidence transitions, alarm invalidation,
  stale evidence, missing profile, stored-plan hash mismatch, and the complete
  safety gate passing only with fresh matching evidence.
- Process coverage starts the real self-contained service against a loopback
  fake grblHAL controller, verifies capability reporting, then proves both
  commissioning routes reject wrong confirmation and accept only an
  owner-leased exact confirmation.
- No physical controller command, homing, registration, park, deployment, Pi
  configuration, or motion was performed.

## Struggles and rejected approaches

Accepting Idle state, command `ok`, or the mere fact that `G65` returned was
rejected because motion acknowledgement is not proof that a macro reached its
terminal message or that all queued movement became Idle. The accepted path
requires the exact terminal message and then observes a fresh Idle report.
An initial test-server disconnect race after killing the service process was
fixed by treating peer-closed loopback sockets as normal server shutdown.

## Risks and follow-up

- The current live controller reports `Pn:ZAP`; source deliberately refuses
  commissioning until that physical input state is explained and cleared.
- Evidence and these routes are verified only against fake controllers. Live
  validation of macro messages, timeout budget, alarm handling, and the
  configured active profile remains required.
- The routes are not yet proxied through the HMI or exposed by the typed
  Windows sender client.
- Reconnect, character-counting flow control, trusted job-completion events,
  and automatic package continuation still remain open.
- The ledger is process-local by design. Restart requires fresh proof and never
  restores authority from disk or configuration.

## Files

- `v2/src/ConverterV2.Sender.Core/ControllerSafetyEvidenceContracts.cs` and
  `ControllerSafetyEvidenceTracker.cs`: evidence/observation contracts and
  invalidation rules.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs` and
  `GrblHalControllerTransport.Commissioning.cs`,
  `GrblHalControllerTransportOptions.cs`, and `GrblHalTelnetClient.cs`:
  commissioning operations, completion capture, status input flags, and
  authority flags.
- `v2/src/ConverterV2.Sender.Core/ControllerSafetyOptions.cs`,
  `MachineSafetyGate.cs`, `ControllerSettingsContracts.cs`,
  `GrblHalProbeContracts.cs`, and `GrblHalStatusParser.cs`: safety source
  inputs, parked requirement, capability, and `Pn:` parsing.
- `v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs`,
  `Program.cs`, and `UnsafeMachineSafetyStateSource.cs`: source selection,
  preflight evidence, and guarded routes.
- `v2/tests/ConverterV2.Tests/ControllerCommissioningTests.cs`,
  `MachineSafetyGateTests.cs`, `MachineSafetyTestSource.cs`, and
  `SenderApiClientProcessTests.cs`: safety transitions and process coverage.
- `v2/tests/ConverterV2.TestSupport/FakeGrblHalContracts.cs` and
  `LoopbackTcpServer.cs`: fake responses and shutdown behavior.
- `v2/src/ConverterV2.Sender.Service/README.md`, `v2/README.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, `INTERFACES.md`, and
  `v2/deploy/rpi4/README.md`: current behavior and deployment boundary.
- `docs/project/ROADMAP.md` and `docs/project/ENGINEERING_LOG.md`: progress and
  verification record.
