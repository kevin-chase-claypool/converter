---
id: WSW-20261213-025
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - cmyk
  - registration
  - publication
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - registration-audit
  - compensation-inversion
  - transactional-publication
  - manifest
related:
  - ADR-035
  - ADR-042
  - ADR-043
  - ADR-044
  - ADR-052
---

# Add native Converter V2 CMYK set audit and publication

## Summary

Converter V2 now validates, registers, and publishes four-channel CMYK G-code
sets natively. It requires one shared machine identity, reconstructs declared
registration marks from final geometry, inverts raw or row-locked compensation,
checks per-ink offsets and registration residuals, and writes four programs plus
a manifest through a rollback-safe transaction.

## Reason

The Python CMYK workflow already blocked unsafe sets before release, but that
combined screening, identity validation, registration recovery, file writes,
and manifest generation in one UI path. Native CMYK screening can proceed
safely only when reusing a tested set-release gate that does not depend on the
screen algorithm that produced each channel.

## Implementation

- Added strict C/M/Y/K channel-set and nonempty-program validation.
- Parsed shared G54, frame-center, reach, compensation, scale, row-angle, and
  A-schedule identity from final G-code.
- Parsed horizontal and vertical registration arms from per-contour comments
  and emitted pen-down moves.
- Recovered bed coordinates by inverting the configured raw or row-locked
  compensation map.
- Required four non-collinear marks, matching IDs, configured pen offsets,
  `0.10 mm` maximum/translation and `0.05 mm` RMS limits, plus radius-derived
  rotation and scale envelopes.
- Published four programs and `<stem>-set.json` from durable staging files.
- Added backup/install/rollback behavior. Incomplete rollback preserves the
  backup directory for recovery.
- Recorded exact output hashes, byte counts, identity, registration metrics,
  mark geometry, and `pending physical four-pen test` in the manifest.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `173/173` passed.
- Clean four-ink identity and registration set passes.
- Frame and A-schedule mismatches block the set.
- A whole-ink translation fails maximum-residual and translation gates.
- Raw and row-locked compensation both recover to the declared marks.
- Per-ink maximum and RMS residuals match the Python registration oracle.
- Existing Python layer-set and G-code-overlay reference tests pass `14/14`.
- Successful publication writes four channel files plus a manifest.
- A pre-write audit failure leaves prior files untouched.
- An injected third-move failure restores every prior program and the manifest.

## Struggles and rejected approaches

- Treating the projected row-lock fingerprint as the full profile identity was
  rejected. G-code records the full profile fingerprint and the row angle; the
  audit reconstructs the projected map from both.
- Reusing only expected registration-center text was rejected. The gate must
  recover final machine geometry so a whole-program translation, rotation, or
  scale error is visible.
- Writing directly to final paths was rejected. A staged write can still fail
  during rename, so the publisher backs up existing outputs and restores them.
- Deleting all staging state after an incomplete rollback was rejected because
  the backup may be the only recoverable copy.

## Risks and follow-up

- CMYK image preparation, separation, screening, and per-channel G-code creation
  remain Python behavior.
- A four-file commit is rollback-safe but not one atomic filesystem rename;
  consumers must wait for successful completion before treating it as final.
- Software registration does not prove physical ink alignment. P100 remains the
  physical registration owner, and the four-pen paper overlay remains required.
- Manifest timestamps and transaction IDs vary by publication; output hashes and
  safety fields are the stable comparison inputs.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykSetModels.cs`: public contracts.
- `v2/src/ConverterV2.NativePlanning/GCodeProgramIdentityReader.cs`: headers.
- `v2/src/ConverterV2.NativePlanning/CmykSetIdentityValidator.cs`: shared frame,
  reach, profile, and A-schedule checks.
- `v2/src/ConverterV2.NativePlanning/GCodeRegistrationMarkParser.cs`: mark and
  compensation recovery.
- `v2/src/ConverterV2.NativePlanning/CmykRegistrationAuditor.cs`: residuals,
  similarity, offsets, and reports.
- `v2/src/ConverterV2.NativePlanning/CmykSetAuditor.cs`: combined gate.
- `v2/src/ConverterV2.NativePlanning/CmykSetPublisher.cs`: manifest and
  transaction.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/CmykSetTests.cs`: audit and publication tests.
- `docs/decisions/ADR-052-native-cmyk-set-audit-publication.md`: decision.
- `docs/architecture/CONVERTER_V2_CMYK_SET_PUBLICATION.md`: current contract.
- Architecture, workflow, roadmap, software, and V2 status documents.
