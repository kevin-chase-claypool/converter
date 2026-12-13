# ADR-026: Require one owner lease and explicit safe-state preflight

- Status: accepted
- Date: 2026-12-12
- Extended by: ADR-028

## Context

Persistent jobs alone do not prevent competing clients from mutating the same
job. The Pi sender also needs a strict boundary between “a file is uploaded” and
“the machine is authorized to start it.”

The current service has no real controller authority, homing/registration
acknowledgements, pen-clear proof, or active-plan ownership. Unlocking Start
because an HTTP request is authenticated would be unsafe.

## Decision

Require one short-lived owner lease for every mutation:

- random 256-bit lease token;
- one owner at a time;
- default 60-second expiry;
- explicit renew/release;
- no lease persistence across restart;
- API bearer token plus `X-Owner-Lease` on upload, Validate, Preflight, Start,
  Pause, Resume, Stop, and Interrupted recovery.

Job progression is persisted:

```text
Uploaded -> Validated -> Ready -> Starting -> Running
```

`Validated` confirms immutable program identity. `Ready` requires current safety
evidence:

- controller connected and fresh;
- controller Idle;
- machine home confirmed;
- P100 registration confirmed;
- pen clearance confirmed;
- active profile matches the job;
- loaded plan hash and revision match;
- no provider-supplied blocker.

Start re-evaluates the gate immediately before `Starting`. A failed recheck
downgrades the job to `Validated`.

`Interrupted` can move to `Stopped` only through an explicit
`REVIEWED_SAFE` action and a current safe-state check. It never resumes.

The initial production `IMachineSafetyStateSource` is fail-closed and always
reports missing authority. Tests inject a synthetic safe source to verify the
state machine.

## Consequences

- Desktop and HMI clients cannot race each other for control.
- Lease expiry or service restart forces reacquisition and does not alter job
  persistence.
- A job cannot be started from Uploaded or Stopped directly.
- Real Start remains impossible until a later provider aggregates trustworthy
  controller/probe/home/P100/pen-clear/profile data.
- Every job state has a durable revision, preventing stale preflight evidence
  from authorizing a newer job revision.
- The mock transport remains the only job transport.

## Out of scope

- Real grblHAL streaming.
- Controller command acknowledgements and alarm recovery.
- Physical home/P100/pen-clear integration.
- HMI mutation or direct browser implementation of the lease workflow.

The Windows Converter V2 client now implements the lease workflow through
ADR-028 while keeping Start behind current safety evidence.

## Verification

- Owner lease tests cover conflict, invalid token, renewal, release, expiry, and
  owner validation.
- Safety tests cover complete pass, missing/mismatched evidence, and provider
  blockers.
- Supervisor tests cover Validate/Preflight ordering, unsafe preflight,
  pre-Start safety recheck, and safe/unsafe Interrupted recovery.
- Live loopback HTTP verified `409` for missing lease, successful leased
  upload/validate, fail-closed preflight with reasons, and `409` for a second
  owner.

## Related

- [`ADR-022`](ADR-022-pi-sender-service-staging.md)
- [`ADR-023`](ADR-023-read-only-grblhal-probe.md)
- [`ADR-025`](ADR-025-atomic-persistent-sender-jobs.md)
- [`ADR-027`](ADR-027-sender-monitor-sse-proxy.md)
- [`ADR-028`](ADR-028-non-motion-upload-before-start-gate.md)
- [`SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md)
