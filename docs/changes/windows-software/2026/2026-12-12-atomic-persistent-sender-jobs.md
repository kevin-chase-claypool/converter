---
id: WSW-20261212-007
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
  - persistence
  - filesystem
  - atomic-write
  - crash-recovery
  - idempotency
  - quarantine
  - interrupted-job
  - storage-quota
  - pi4
  - ota
related:
  - WSW-20261212-002
  - WSW-20261212-004
  - ADR-022
  - ADR-023
  - ADR-025
  - SENDER_SUPERVISOR_API
---

# Persist sender jobs atomically across restart

## Summary

Sender jobs now survive service restarts and OTA deployments. G-code is
immutable on disk, manifests are atomically updated, idempotency remains
effective, corrupt jobs are quarantined, and interrupted active jobs become
`Interrupted` instead of resuming.

## Reason

In-memory jobs disappeared on every restart and could not distinguish an
unstarted upload from work that was active when the sender stopped.

Before real controller streaming or Start authority can be considered, the Pi
needs durable job identity and restart behavior that fails toward manual review.

## Implementation

- Added `IJobStore`, `PersistedSenderJob`, and
  `JobStoreLoadResult`.
- Added filesystem layout:

```text
jobs/<job-id>/program.gcode
jobs/<job-id>/job.json
quarantine/<invalid-job>
```

- G-code bytes are immutable after upload.
- Manifests use schema version 1 and store job/profile identity, SHA-256, byte
  and line counts, state, created/updated timestamps, and a hash of the
  idempotency key.
- New jobs are written in `.staging-*`, flushed, and activated by atomic
  same-filesystem directory rename.
- Manifest state updates are flushed to a temporary file and atomically replace
  `job.json`.
- Startup removes abandoned staging directories, validates manifest identity,
  size, and G-code hash, and quarantines invalid directories.
- `Starting`, `Running`, and `Held` persist across writes but reload as
  `Interrupted`; active job state always clears.
- Start persists `Starting` before transport, then `Running` after transport
  acknowledgement.
- Added 64-job and 256 MiB defaults using
  `Sender__MaxPersistedJobs`/`Sender__MaxPersistedStorageBytes`. Quota rejection
  maps to HTTP `507`.
- The harness now uses `InitializeAsync` before connect/API use.
- The Linux default is `/var/lib/converter-v2/sender`; Windows local run uses
  `%LOCALAPPDATA%\ConverterV2\sender`.

## Verification

- Locked restore and Release build passed with zero warnings/errors.
- xUnit v3/MTP passed `43/43`.
- Six new persistence tests verified:
  - upload files and reload after restart;
  - idempotency key survives restart;
  - Running becomes Interrupted with no active job and cannot Start;
  - hash-mismatched G-code is quarantined;
  - persistent job limit rejects another upload with `SenderStorageException`;
  - abandoned staging and manifest temporary files are removed on startup.
- Manifest inspection confirmed the raw idempotency key is absent.
- A process-level HTTP test uploaded `restart-test.gcode`, fully stopped the
  service, restarted against the same state root, and reloaded the same ID/state.
  Repeating the upload with the persisted idempotency key returned the same ID.
- OTA deployed release `e4584eae-dirty-20261213011506` to Pi4.
  `/var/lib/converter-v2/sender` is mode `0750 converter:converter` and now
  contains `jobs/` and `quarantine/`.
- Pi service remained active with `hardwareAuthority=false`, mock `Idle`, no
  loaded jobs, controller probe disabled, HMI active, and Tailscale active.

## Struggles and rejected approaches

- Keeping active G-code strings in the in-memory job dictionary was rejected.
  The store keeps metadata in memory and reads immutable program bytes only when
  Start needs them.
- Storing the raw idempotency key was rejected; only its SHA-256 hash persists.
- Silently deleting corrupt jobs was rejected. Invalid directories move to
  quarantine for diagnosis.
- Auto-resuming Running/Held jobs was rejected. Restart produces `Interrupted`
  and requires a later explicit review workflow.
- Updating files in place was rejected. Creation and manifest updates use
  same-filesystem staging/rename, with file flush before activation.
- Relying on a database was deferred. The current JSON/file store is
  inspectable and sufficient for the staged service; the ownership lease and
  richer transaction model belong to Task 4.

## Risks and follow-up

- Atomic file rename protects each file, but directory metadata durability is
  still best-effort without an explicit Linux directory `fsync`.
- `Interrupted` jobs currently have no explicit operator review/restart action;
  Task 4 owns that state-machine work.
- Storage pruning is not automatic. The 256 MiB quota avoids filling the small
  Pi filesystem but completed-job retention policy remains open.
- Persistence failures after a mock transport action transition the job to
  Faulted, but real controller recovery semantics still require the ownership
  lease and acknowledged safety gate.
- No real G-code streaming or hardware authority was added.

## Files

- `v2/src/ConverterV2.Sender.Core/IJobStore.cs`: persistence contracts.
- `v2/src/ConverterV2.Sender.Core/FileSystemJobStore.cs`: atomic files,
  validation, quarantine, and quotas.
- `v2/src/ConverterV2.Sender.Core/InMemoryJobStore.cs`: deterministic test
  store.
- `v2/src/ConverterV2.Sender.Core/SenderSupervisor.cs`: async persisted state
  transitions and restart recovery.
- `v2/src/ConverterV2.Sender.Core/SenderContracts.cs`: Starting, Interrupted,
  storage exception, and initialization result.
- `v2/src/ConverterV2.Sender.Service/Program.cs`: state-directory configuration,
  startup initialization, async upload, and `507` mapping.
- `v2/tests/ConverterV2.Tests/SenderPersistenceTests.cs`: restart, idempotency,
  corruption, interruption, and quota coverage.
- `v2/tests/ConverterV2.Tests/SenderSupervisorTests.cs`: async store-aware
  lifecycle coverage.
- `v2/deploy/rpi4/sender.env.example`,
  `v2/deploy/rpi4/install-sender-release.sh`: persistence defaults.
- `docs/decisions/ADR-025-atomic-persistent-sender-jobs.md`: lasting decision.
- `docs/integration/SENDER_SUPERVISOR_API.md`,
  `v2/src/ConverterV2.Sender.Service/README.md`, `v2/README.md`,
  `software/README.md`, `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: current state and evidence.
