---
id: WSW-20261213-020
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - fill
  - multi-angle-line
tags:
  - converter-v2
  - python-to-csharp
  - fill
  - diagonal
  - diagonal-crosshatch
  - cubic
related:
  - ADR-040
  - ADR-046
  - ADR-047
---

# Add native Converter V2 multi-angle line fill

## Summary

Native Converter V2 fill now supports `diagonal`, `diagonal_crosshatch`, and
`cubic`, in addition to linear, crosshatch, and uniform Waves. Each new pattern
uses the existing exact even-odd scanline clipper over a defined angle family.

## Reason

These patterns require no new fill algorithm. Keeping them on Python added
fallback overhead and delayed parity even though the native clipper already
supported arbitrary scanline angles.

## Implementation

- Generalized native fill routing to pattern angle families.
- `diagonal`: fill angle plus 45 degrees.
- `diagonal_crosshatch`: plus 45 and 135 degrees.
- `cubic`: plus 30, 90, and 150 degrees.
- All passes share scanline, segment, and length limits and hole clipping.
- Native capability accepts the new patterns with shape/auto fill and one
  shade level.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `136/136` passed.
- Python parity baseline: current with eighteen planner scenarios.
- Pass-count tests compare multi-angle output with equivalent individual
  linear passes.
- Native planner tests cover diagonal crosshatch and cubic.

## Struggles and rejected approaches

- Duplicating scanline clipping for each pattern was rejected; only angle-family
  selection differs.
- Treating cubic as a lattice pattern was rejected; it is three independent line
  families and fits the existing clipper exactly.
- Adding density or tone behavior was deferred; this slice remains one shade
  level and shape/auto source.

## Risks and follow-up

- Lattice, concentric, gyroid, terrain, and tone-driven fills remain open.
- Dense cubic fills have three times the line-family output and still need
  large-job performance evidence.
- WPF/OpenGL verification remains blocked by the current automation session's
  unavailable WGL context; renderer code did not change.

## Files

- `v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs`: angle-family
  routing.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: UI migration status.
- `v2/tests/ConverterV2.Tests/HatchFillGeneratorTests.cs`: pass-count tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native pattern
  routing.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python
  parity scenarios.
- `docs/architecture/CONVERTER_V2_FILL_HATCH.md`: current angle families.
- `docs/decisions/ADR-047-native-multi-angle-line-fill.md`: lasting routing
  decision.
