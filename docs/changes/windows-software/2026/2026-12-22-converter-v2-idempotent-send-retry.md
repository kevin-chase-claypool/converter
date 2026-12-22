---
id: WSW-20261222-010
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Sender.Client/SenderWorkflowActions.cs
  - v2/tests/ConverterV2.Tests/SenderApiClientTests.cs
tags:
  - converter-v2
  - sender
  - idempotency
  - retry
  - preflight
  - send-and-print
related:
  - WSW-20261222-009
  - WSW-20261222-007
---

# Resume idempotent send retries from persisted sender state

## Summary

Retrying **Send and print** for the same G-code no longer fails with
`Job ... cannot validate from state Validated`. The Windows sender workflow
now inspects the state returned by idempotent Upload and only performs legal
transitions:

- `Uploaded` or `Stopped` -> Validate;
- existing `Validated` -> fresh Preflight;
- existing `Ready` -> Start, where the Pi sender rechecks current safety;
- active or finished states that cannot be sent again -> explicit conflict.

## Reason

The operator completed Slice, Home & Register, and Pen Up & Park, then retried
Send & print. Upload correctly deduplicated the content to persisted job
`b3189b837491-16602cfa` in state `Validated`, but the Windows client
unconditionally called Validate again. The Pi sender correctly rejected the
illegal `Validated -> Validated` transition before any motion.

## Implementation

- `SenderWorkflowActions.EnsureValidatedAsync` returns an existing
  `Validated`/`Ready` identity and validates only `Uploaded`/`Stopped`.
- Upload-only resumes an existing validated/ready identity without rewriting
  its state. Its Preflight helper reads current state, validates a stopped or
  uploaded job if needed, re-preflights `Validated`, and returns an already
  `Ready` job.
- Combined Upload + Start validates a newly uploaded/stopped job, runs fresh
  Preflight for `Validated`, and starts an existing `Ready` job through the
  sender. Pi `Start` still executes its fresh safety check and downgrades a
  stale Ready job before motion.
- No sender service transition, safety evidence, controller command, or upload
  identity changed. The existing validated job can be retried without a new
  slice or another upload.

## Verification

- Added client-order tests for existing `Validated` Upload + Start, existing
  `Ready` Upload + Start, and existing `Validated` Upload + Validate.
- The existing fresh-upload sequence still follows
  `Upload -> Validate -> Preflight -> Start`.
- Debug build completed with zero warnings/errors; Debug tests passed
  **504/504**.

## Struggles and rejected approaches

- Changing the Pi service to allow `Validated -> Validate` was rejected. The
  state machine was protecting an invariant; the retry client was wrong to
  repeat validation after idempotent deduplication.
- Reslicing under a new identity was rejected because it would waste the
  operator's completed work, create a second stored program, and require the
  physical commissioning sequence again.
- Reusing an old Ready result was rejected. Existing Ready proceeds to Start
  specifically because the Pi sender re-runs fresh safety there.

## Risks and follow-up

- The current operator Release process still holds the completed slice and old
  client assembly. The verified fix reaches it after the process closes and the
  Release target is rebuilt; the persisted `Validated` job remains available.
- A retry after Pi safety evidence expires still receives the exact missing
  evidence reasons. This fix changes only duplicate validation, not safety
  freshness.

## Files

- `v2/src/ConverterV2.Sender.Client/SenderWorkflowActions.cs`: state-aware
  idempotent upload, preflight, and start sequencing.
- `v2/tests/ConverterV2.Tests/SenderApiClientTests.cs`: existing-identity retry
  ordering and no-duplicate-validation coverage.
- `v2/README.md`, `v2/src/ConverterV2.Sender.Client/README.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and evidence.
