# ADR-028: Separate disk-only upload from motion-authoritative start

- Status: accepted
- Date: 2026-12-12
- Refines: ADR-020, ADR-026

## Context

The original Converter V2 workflow gate disabled both Upload and Start Print
until fresh safe-state evidence existed. However, the sender creates that
evidence through Preflight only after an immutable job has been uploaded,
validated, and associated with its profile and revision.

Applying the full motion gate to Upload therefore made the desktop workflow
circular: an operator could not upload the job needed to evaluate safety.
Uploading a G-code file is a sender filesystem action and does not command the
controller, but Start Print can move hardware and must remain fail-closed.

## Decision

Use two explicit workflow capabilities:

### Upload

Upload, Validate, and Preflight are available when:

- a planned G-code job exists;
- one authenticated Pi sender is reachable;
- the planned profile identity matches the sender request.

Upload does not require current hardware authority. The sender persists an
immutable program and records its SHA-256, profile, line count, revision, and
state. Preflight is a read/evaluation action that may reject and leave the job
Validated.

### Start Print

Start Print additionally requires:

- sender-reported hardware authority;
- fresh controller Idle, home/P100 registration, pen-clear, and park/toolhead
  safety evidence through a current Ready preflight;
- a matching job/profile revision.

The desktop Start action must not reuse stale Ready state. The server's Start
route rechecks safety immediately before Starting, and the sender remains the
final authority.

### Upload + fresh preflight + start

The combined desktop action may begin before fresh safe state exists, but it
must require sender hardware authority first and then perform:

```text
claim owner lease
    -> upload
    -> validate immutable hash
    -> preflight current safety
    -> require Ready
    -> start
```

No prior preflight result may satisfy the combined action.

## Client boundary

`ConverterV2.Sender.Client` owns:

- bearer authentication;
- owner-lease acquisition/renewal;
- stable idempotency and exact UTF-8 file hashing;
- typed API errors and safety reasons;
- the required action ordering.

The Windows host reads `CONVERTER_V2_SENDER_TOKEN` from the user environment.
The token is never written into the repository, UI, URL, or log. Sender URLs
and profile identities are configurable without weakening the gate.

## Consequences

- The desktop can store and validate a planned job while the sender reports
  `hardwareAuthority=false`.
- A mock or staging sender remains physically incapable of enabling Start.
- Safety rejection is visible with the sender's reasons while retaining the
  validated job.
- Start remains unavailable until authority and current safe evidence exist.
- The browser HMI remains read-only; it does not gain the desktop client's
  mutation path.

## Out of scope

- Real controller transport or motion authority.
- Physical P100/pen-clear/park evidence provider.
- Pause, Resume, Stop, and recovery UI.
- Tailscale Serve or a permanent Windows-to-Pi sender route.
- Token rotation automation.

## Verification

- Workflow tests verify upload is available with an authenticated sender and
  matching profile while Start stays locked without hardware/safe evidence.
- Client tests verify bearer authentication, one reusable owner lease, required
  upload headers, exact UTF-8 hashing, validate/preflight ordering, structured
  409 safety reasons, and zero HTTP calls for a locked action.
- A process-level test runs those upload/validate/preflight calls against the
  actual ASP.NET sender service.
- A synthetic hardware-authority sender verifies the combined client sequence
  performs a fresh preflight before Start.
- WPF render self-test verifies the new Device controls and bindings load in the
  real desktop process.

## Related

- [`ADR-020`](ADR-020-converter-v2-workflow-shell.md)
- [`ADR-026`](ADR-026-single-owner-safety-gate.md)
- [`ADR-027`](ADR-027-sender-monitor-sse-proxy.md)
- [`SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md)
- [`CONVERTER_V2_WORKFLOW.md`](../architecture/CONVERTER_V2_WORKFLOW.md)
