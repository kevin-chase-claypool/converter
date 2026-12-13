---
id: WSW-20261212-008
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - sender-core
  - sender-service
  - pi4
tags:
  - sender
  - ownership-lease
  - single-owner
  - job-state-machine
  - safety-gate
  - stale-state
  - revision
  - interrupted-recovery
  - fail-closed
  - mock-transport
related:
  - WSW-20261212-007
  - ADR-022
  - ADR-023
  - ADR-025
  - ADR-026
---

# Gate sender mutation behind one lease and safe evidence

## Summary

Added a single-owner mutation lease and a persisted
`Uploaded -> Validated -> Ready -> Starting -> Running` state machine.

The production safety source fails closed. No real job can reach Ready or Start
until trustworthy controller, home, P100 registration, pen-clear, profile, and
plan-revision evidence is integrated.

## Reason

Authentication alone does not identify one active operator, and a durable upload
does not prove the machine is safe to start. Restart recovery also needs an
explicit reviewed-safe path before an Interrupted job can become eligible again.

## Implementation

- Added `OwnershipLeaseManager` with 256-bit random tokens, one-owner conflict,
  default 60-second expiry, renew/release, fixed-time comparison, and no restart
  persistence.
- Required owner lease on all mutation routes:
  upload, validate, preflight, recover, start, pause, resume, and stop.
- Added `Validated` and `Ready` job states.
- Added durable revision to job summaries/manifests; every transition increments
  it. Manifest schema advanced to version 2 while retaining version-1 reads.
- Added Validate to verify immutable stored G-code identity.
- Added Preflight and a safety snapshot contract covering:
  controller connectivity/freshness/Idle, home, P100 registration, pen clear,
  active profile, plan hash, plan revision, and provider blockers.
- Start accepts only Ready and repeats the safety gate immediately before
  Starting. Failed recheck downgrades the job to Validated.
- Added explicit Interrupted recovery requiring the lease and
  `X-Recovery-Confirm: REVIEWED_SAFE`; success moves to Stopped, never Running.
- Added a fail-closed production safety source because no real authority
  provider exists.
- Added owner and gate state to status, while keeping the secret token out.

## Verification

- Release build passed with zero warnings/errors.
- xUnit v3/MTP passed `52/52`.
- Lease tests cover one-owner conflict, token validation, renewal, release,
  expiry, and invalid owner names.
- Safety tests cover complete evidence and every stale/mismatched category.
- Supervisor tests cover state ordering, unsafe preflight, pre-Start recheck,
  and safe/unsafe Interrupted recovery.
- Live loopback API:
  - upload without lease returned `409`;
  - claim succeeded;
  - leased upload produced `Uploaded`;
  - Validate produced `Validated`;
  - production Preflight returned `409` with a complete reasons array;
  - second owner claim returned `409`.
- OTA deployed release `c77ae134-dirty-20261213012332` to Pi4. Production
  preflight remains fail-closed; no owner lease or job is active initially.

## Struggles and rejected approaches

- API-token-only ownership was rejected because multiple clients share the
  token and could race.
- Persisting a lease was rejected. A restart invalidates the old operator and
  should require an explicit claim.
- Starting from Uploaded/Stopped was rejected; validation and safety preflight
  are separate persisted stages.
- Trusting Ready without a final pre-Start check was rejected because status and
  selected plan can change.
- Auto-recovering Interrupted was rejected. It requires explicit operator
  confirmation and current safe state.
- Using controller probe `Idle` alone was rejected; home, registration,
  pen-clear, profile, and plan identity are also required.

## Risks and follow-up

- The production safety source is intentionally unavailable, so real jobs
  cannot proceed beyond Validated.
- The owner lease is in-memory and not coordinated across multiple sender
  processes. Only one service instance may run.
- Tailscale Serve/Windows/HMI clients do not implement claim/renew yet.
- Controller probe data is not wired into the safety source until the real
  transport and P100/pen-clear acknowledgements exist.
- Pause/Resume/Stop require a lease but do not yet perform a separate controller
  acknowledgement audit beyond the mock transport.

## Files

- `v2/src/ConverterV2.Sender.Core/OwnershipLeaseManager.cs`: lease acquisition,
  expiry, renewal, release, and validation.
- `v2/src/ConverterV2.Sender.Core/MachineSafetyGate.cs`: gate snapshot,
  provider contract, and evidence evaluator.
- `v2/src/ConverterV2.Sender.Core/SenderSupervisor.cs`,
  `SenderSupervisor.Safety.cs`: lifecycle orchestration plus
  Validate/Preflight/Recovery and pre-Start recheck.
- `v2/src/ConverterV2.Sender.Core/SenderContracts.cs`: new states, revision,
  safety, and lease exceptions.
- `v2/src/ConverterV2.Sender.Core/FileSystemJobStore.cs`: revision/schema-v2
  persistence.
- `v2/src/ConverterV2.Sender.Service/Program.cs`: lease routes, lease-protected
  mutations, recovery confirmation, and safety failure mapping.
- `v2/src/ConverterV2.Sender.Service/UnsafeMachineSafetyStateSource.cs`:
  fail-closed production provider.
- `v2/tests/ConverterV2.Tests/OwnershipLeaseTests.cs`,
  `MachineSafetyGateTests.cs`, `SenderSupervisorTests.cs`,
  `SenderPersistenceTests.cs`: lease, gate, transition, and recovery coverage.
- `docs/decisions/ADR-026-single-owner-safety-gate.md`: lasting decision.
- `docs/integration/SENDER_SUPERVISOR_API.md`,
  `v2/src/ConverterV2.Sender.Service/README.md`, V2/software READMEs,
  deployment docs, roadmap, engineering log, and generated indexes.
