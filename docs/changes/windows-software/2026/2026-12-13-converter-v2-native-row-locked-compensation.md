---
id: WSW-20261213-016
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
  - wave-row-lock
tags:
  - converter-v2
  - python-to-csharp
  - row-locked
  - wave
  - compensation
  - common-translation
related:
  - ADR-015
  - ADR-042
  - ADR-043
  - WSW-20261213-015
---

# Add native Converter V2 row-locked Wave compensation

## Summary

Converter V2 now projects a raw `theta-bed-compensation-v2` profile into the
Wave row frame without Python. The native projection averages correction across
the row-normal direction, normalizes per-angle common translation to zero, and
participates in the same feed, subdivision, reach, G-code identity, and
playback paths as the raw compensation map.

## Reason

Wave rows require stable parallel baselines. Applying the full two-dimensional
residual field directly can change row-to-row pitch. Python already had a
row-locked projection, but its presence forced otherwise supported native
profiles back to the Python planner.

## Implementation

- Added `IBedCompensationMap` so raw and projected compensation share mapping
  and subdivision behavior.
- Added `RowLockedBedCompensation`.
- Uses 129 along-row samples, 33 across-row averages, and a deterministic
  65 x 65 clipped-disk translation domain.
- Projects machine corrections into bed and then screen coordinates.
- Subtracts each angle's raw translation mean and retains common translation
  `(0,0)`.
- Matches Python's projection fingerprint payload and dense fixture result.
- Extends compensation identity with row-lock fingerprints, screen angle,
  projected/full maxima, shared translation, and translation-domain metadata.
- Native capability now accepts row-lock when a profile is configured.
- G-code emits the row-locked header form used by the existing validation tools.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `124/124` passed.
- Python parity baseline: current with thirteen planner scenarios.
- Deterministic projection fingerprint, maximum, raw means, and correction match
  Python numerically.
- Native fixed output matches the Python reference radius within `0.25 mm`.
- Capability tests cover valid row-lock and missing-profile rejection.

## Struggles and rejected approaches

- Applying the raw field unchanged was rejected because row-normal variation
  changes the fixed Wave baseline contract.
- Reusing the raw map's spatial interpolation was rejected; row-lock correction
  is a one-dimensional lookup in the screen frame.
- Retaining the arithmetic cross-ink mean was rejected because P100 owns
  registration translation. The native projection records zero shared
  translation after per-angle normalization.
- C# initially omitted the Python "zero-shared" marker when constructing the
  projection fingerprint. Numeric tests passed, and the fingerprint payload was
  corrected to reproduce Python exactly.

## Risks and follow-up

- Coordinated four-ink projection-set preparation remains Python behavior.
- Native Wave row generation is not part of this milestone; the projection is
  ready for a future native Wave fill.
- Full production-profile projection cost and memory use need benchmark
  evidence.
- No physical Wave coupon was printed in this software milestone.
- The WPF/OpenGL probe remains blocked by the current automation session's WGL
  context; renderer code did not change.

## Files

- `v2/src/ConverterV2.NativePlanning/BedCompensationMap.cs`: shared map contract
  and compensation-aware subdivision.
- `v2/src/ConverterV2.NativePlanning/RowLockedBedCompensation.cs`: row
  projection, translation normalization, mapping, and fingerprint.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: projection
  selection, reach reserve, diagnostics, and capability.
- `v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs`: row-lock header.
- `v2/src/ConverterV2.Planning/PlannedMotion.cs`: extended projection identity.
- `v2/tests/ConverterV2.Tests/BedCompensationProfileTests.cs`: Python numeric
  parity.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native row-lock
  capability, output, and radius comparison.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python
  row-lock scenario.
- `docs/architecture/CONVERTER_V2_BED_COMPENSATION.md`: current projection
  algorithm and boundary.
- `docs/decisions/ADR-043-native-row-locked-compensation.md`: lasting row-frame
  ownership decision.
