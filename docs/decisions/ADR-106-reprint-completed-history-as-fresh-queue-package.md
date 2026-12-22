# ADR-106: Reprint completed history as a fresh queued package

- Status: accepted
- Date: 2026-12-22
- Related: ADR-030, ADR-032, ADR-105, WSW-20261217-001

## Context

The Pi sender keeps the last ten completed CMYK packages in immutable history.
Their job manifests and program bytes are hash-bound and marked `Completed`;
the Sender state machine deliberately rejects Completed jobs for Validate,
Preflight, and Start. The operator needs a practical Reprint action from both
HMI surfaces without weakening that audit trail or bypassing current safety
evidence.

Reprint also has to respect the existing Y→C→M→K immutable job order, single
owner lease, FIFO work queue, and per-channel completion continuation.

## Decision

- Add owner-leased, bodyless
  `POST /api/v1/work-queue/packages/{packageId}/reprint`.
- Resolve the source only from `pastPrints`; never mutate or remove the
  archived package or its completed jobs.
- Read all four source programs through the hash-verifying job store and
  create four fresh job IDs with the same program hashes and metadata. Enqueue
  a new package with a fresh ID and `reprintOfPackageId` pointing to history.
- Permit creation only when the work queue is empty, then invoke the existing
  guarded package Print path: Validate, Preflight, fresh safety check, Start,
  and continuation after trusted completion evidence per channel.
- If a reprint copy is already queued or blocked for the same source, retry
  that FIFO-head copy instead of creating duplicate jobs. Another queued
  package or an unrelated active job returns conflict without side effects.
- Expose one fixed same-origin HMI proxy route,
  `POST /api/sender/work-queue/packages/{packageId}/reprint`. The HMI server
  claims and releases the short-lived owner lease server-side; browser
  JavaScript never receives the bearer or lease token.
- Show one confirmation-protected **Reprint** button on completed Past prints
  cards in the shared touch/laptop policy. Enable it only with runtime controls
  enabled, hardware authority, `canStartMotion`, a fresh connected Idle
  controller, no active job, and an eligible empty-or-same-source-head queue.

## Consequences

- Operators can reproduce a completed CMYK package from history without
  re-importing or re-converting the artwork.
- Completed history remains a trustworthy immutable record and each reprint
  has its own job IDs, timestamps, safety evidence, and completion history.
- A preflight or Start failure leaves the fresh copy Blocked with its reason;
  retrying the same history item reuses and re-evaluates that copy.
- Reprint waits for unrelated queued work to clear; this avoids an unstartable
  trailing package and preserves existing FIFO continuation semantics.

## Verification

- Core `WorkQueueTests` cover fresh job/package identity, unchanged source
  history, preserved program hashes, blocked retry without duplicate jobs, and
  conflict without side effects when another package is queued.
- HMI proxy tests cover default-disabled reprint, same-origin enforcement,
  body rejection, owner-lease claim/release, and response relay.
- Touch and desktop smoke tests cover disabled/enabled button state,
  confirmation, the fixed same-origin path, and empty request body.
