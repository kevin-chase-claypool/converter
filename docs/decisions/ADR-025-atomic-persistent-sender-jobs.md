# ADR-025: Persist sender jobs atomically and never auto-resume

- Status: accepted
- Date: 2026-12-12

## Context

The staged Pi sender originally kept jobs only in memory. A service restart,
power loss, or OTA would erase job identity and could not distinguish an
unstarted upload from a job that was running when the process stopped.

The Pi owns the future machine-side job lifecycle. Restart behavior therefore
needs durable, inspectable state before a real controller transport or
Start/Stop authority is enabled.

## Decision

Store every job under the configured sender state directory:

```text
jobs/<job-id>/program.gcode
jobs/<job-id>/job.json
quarantine/<invalid-job>
```

`program.gcode` is immutable after upload. `job.json` records schema version,
job identity, profile, SHA-256, size, line count, lifecycle state, timestamps,
and a hash of the idempotency key. The raw idempotency key is not persisted.

`ADR-027` advances the manifest to version 3 to add motion mode, optional
estimated duration, and start/finish timestamps. The atomic storage and
never-auto-resume decisions are unchanged.

Creation uses a temporary staging directory and same-filesystem rename.
Manifest updates use a durable temporary file and atomic replacement. Files are
flushed to disk before activation where the platform supports it.

On startup:

- valid jobs are reloaded;
- idempotency-key hashes remain effective;
- staging debris is removed;
- program/manifest hash or identity mismatches are moved to quarantine;
- `Starting`, `Running`, and `Hold` jobs become `Interrupted`;
- no job becomes active and no job resumes automatically.

Starting a job persists `Starting` before transport start, then `Running` only
after transport acknowledgement. Pause/resume/stop state changes persist only
after the corresponding mock transport action.

Default limits:

- 8 MiB per upload;
- 64 persisted jobs;
- 256 MiB total persisted program storage.

## Consequences

- OTA and process restarts no longer erase uploaded jobs.
- Repeated uploads with the same idempotency key remain idempotent after
  restart.
- Corrupt programs are not loaded as valid executable jobs.
- An interrupted job requires explicit operator review and cannot be restarted
  by the current API.
- The filesystem is inspectable and recoverable with ordinary tools.
- State writes block the mutating request until durable activation completes.
- Directory metadata durability is best-effort through atomic file/directory
  rename; a future database may add stronger transaction semantics.

## Out of scope

- Real grblHAL job streaming.
- Start/Pause/Resume/Stop hardware authority.
- Controller state ownership lease.
- Storage pruning or automatic deletion.
- Camera inspection packages.

Those remain under the focused sender sequence.

## Verification

- Six persistence tests cover upload/reload, idempotency across restart,
  Running-to-Interrupted, corruption quarantine, the job-count limit, and
  abandoned staging/temp cleanup.
- A live local HTTP process test uploaded a job, stopped the service, restarted
  against the same directory, and reloaded the same ID/state.
- The same idempotency key after restart returned the original job ID.
- Pi deployment created `jobs/` and `quarantine/` under the existing
  `0750 converter:converter` state directory.

## Related

- [`ADR-022`](ADR-022-pi-sender-service-staging.md)
- [`ADR-023`](ADR-023-read-only-grblhal-probe.md)
- [`ADR-027`](ADR-027-sender-monitor-sse-proxy.md)
- [`SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md)
- [`INTERFACES.md`](../integration/INTERFACES.md)
