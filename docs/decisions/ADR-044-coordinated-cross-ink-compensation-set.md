# ADR-044: Prepare one native compensation projection set for every ink angle

- Status: accepted
- Date: 2026-12-13
- Related: ADR-009, ADR-015, ADR-043

## Context

Resolving the same measured profile independently on four CMYK row axes can
produce different spatial means. Every finished file must nevertheless agree on
the same G54/P100 registration identity and must not introduce a channel-order
dependent translation.

Python prepares row-lock projections once for the complete set of screen angles,
normalizes each angle to zero shared translation, and publishes one deterministic
set identity.

## Decision

Add `RowLockedBedCompensationSet`.

The set:

- normalizes supplied screen angles modulo 180 degrees;
- deduplicates and sorts them;
- builds one `RowLockedBedCompensation` per angle;
- retains common translation `(0,0)`;
- records the common coverage/translation domain;
- exposes lookup by normalized screen angle;
- calculates a combined fingerprint from the source profile, ordered angles, and
  ordered projection fingerprints.

The set is immutable for the duration of planning.

## Consequences

- Cross-ink projection identity can be prepared without Python.
- Channel processing order cannot change angle ordering or set identity.
- P100 remains the sole owner of registration translation.
- This component does not yet orchestrate CMYK layer generation, transactional
  file publication, or G-code registration audits; those remain separate
  migration work.

## Verification

The deterministic fixture matches Python set fingerprint `6fcb5a1e5737`, sorted
angle order, projection fingerprints, translation metadata, zero shared
translation, angle wrapping, and missing-angle rejection.
