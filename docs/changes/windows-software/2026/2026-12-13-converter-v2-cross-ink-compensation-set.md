---
id: WSW-20261213-017
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - bed-compensation
  - cross-ink-projection-set
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - row-locked
  - compensation
  - shared-translation
related:
  - ADR-043
  - ADR-044
  - WSW-20261213-016
---

# Add native Converter V2 cross-ink compensation projection set

## Summary

Converter V2 now prepares one deterministic row-locked compensation projection
for every unique CMYK screen angle. The set sorts and deduplicates normalized
angles, exposes lookup by angle, records zero shared translation, and reproduces
Python's combined set fingerprint.

## Reason

Building projections independently for cyan, magenta, yellow, and black can make
the resulting identity depend on processing order and can expose different
translation means. A shared immutable set keeps the row-lock identity stable
before CMYK orchestration is ported.

## Implementation

- Added `RowLockedBedCompensationSet`.
- Normalizes angles modulo 180 degrees, deduplicates, and sorts them.
- Builds `RowLockedBedCompensation` projections for all requested angles.
- Validates lookup by requested screen angle.
- Records profile fingerprint, projection fingerprints, coverage/domain, and
  sample count.
- Retains common translation `(0,0)` after each per-angle mean normalization.
- Computes the combined Python-compatible fingerprint.
- Added deterministic fixture tests for identity, ordering, angle wraparound,
  and missing-angle rejection.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `125/125` passed.
- Python parity baseline remains current with thirteen planner scenarios.
- Set fingerprint `6fcb5a1e5737`, sorted angles, projection fingerprints, domain
  radius, sample count, and zero shared translation match Python.
- Renderer code was not changed. The automation session still lacks a
  WGL-capable context, so the unchanged WPF/OpenGL smoke test was not rerun.

## Struggles and rejected approaches

- Building projections lazily per ink was rejected because processing order
  could change the published identity.
- Reusing the raw profile fingerprint as the set fingerprint was rejected
  because it omits the selected screen angles and their projected fields.
- Adding a nonzero common translation was rejected; P100 owns registration and
  each angle is normalized independently.

## Risks and follow-up

- CMYK layer planning, transactional file publication, and registration audits
  remain Python behavior.
- Preparing four production-profile projections has not yet been benchmarked for
  peak memory and wall-clock cost in the WPF host.
- No physical CMYK Wave coupon is part of this software milestone.
- Re-run the WPF/OpenGL smoke test in an interactive desktop session.

## Files

- `v2/src/ConverterV2.NativePlanning/RowLockedBedCompensationSet.cs`: set
  creation, lookup, metadata, and fingerprint.
- `v2/tests/ConverterV2.Tests/BedCompensationProfileTests.cs`: deterministic
  Python identity tests.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: visible migration
  status.
- `docs/architecture/CONVERTER_V2_BED_COMPENSATION.md`: set behavior and
  ownership boundary.
- `docs/decisions/ADR-044-coordinated-cross-ink-compensation-set.md`: lasting
  set identity decision.
