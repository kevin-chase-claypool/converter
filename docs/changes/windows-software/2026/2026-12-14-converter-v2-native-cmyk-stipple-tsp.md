---
id: WSW-20261214-004
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - cmyk
  - screening
  - tests
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - stipple
  - tsp
  - mt19937
related:
  - ADR-055
  - ADR-056
  - ADR-059
  - ADR-060
---

# Add native Converter V2 CMYK stipple and TSP screens

## Summary

Converter V2 now screens CMYK channels with seeded Poisson-disc `stipple` dots
and routes those same points into one greedy `tsp` line. Both styles can pass
through the audited fixed-angle four-program generator.

## Reason

Stipple and TSP share the same tone-weighted point field; TSP only changes the
traversal. Implementing them together removes Python from two more CMYK screen
styles while preserving deterministic artwork and the existing parity corpus.

## Implementation

- Added `CmykStippleScreen` with one shared sampler and typed result statistics.
- Added an internal Python-compatible MT19937 random stream using integer
  `init_by_array` seeding and 53-bit `random()` output.
- Preserved uniform candidate ordering, the `0.04` tone floor, spatial-grid
  minimum spacing, `60,000` point cap, `1,000,000` attempt cap, and
  cancellation checks.
- Added the established 8-step closed stipple circle radius rule and
  deterministic one-to-three-pass overdraw.
- Added greedy nearest-neighbor TSP ordering with the same cell scan and index
  tie rules as Python.
- Extended fixed-angle generation with stipple/TSP routes, base `Seed`,
  per-channel seed offsets, and profile pen diameter.
- Updated feature migration status.

## Verification

- Debug build: zero warnings and errors.
- Release build: zero warnings and errors.
- xUnit v3/MTP Debug and Release: `235/235` passed.
- Native stipple and TSP marks match Python `screen_channel` point-for-point at
  eight-decimal coordinate precision for one and two overdraw passes.
- Python `random.Random` vectors match for seeds `0`, `1`, `3`, `-1`, and
  `2^40`.
- Stipple and TSP share point and attempt counts; blank tone, point caps,
  overdraw, and cancellation are covered.
- Fixed-angle routing covers both styles and retains audit/publication.
- Focused Python reference tests
  `test_stipple_style_drops_marks_on_paper` and
  `test_wave_gyroid_and_tsp_styles` pass `2/2`.

## Struggles and rejected approaches

- The first direct random-stream test used `randrange(2**32)`, which performs
  Python's 33-bit rejection sampling rather than returning a raw 32-bit MT
  output word. The oracle vectors now use `getrandbits(32)`; product parity
  already passed.
- The stipple sampler inherits Python's `0.04` ink floor, distinct from the
  `0.06` floor used by line and halftone screens.
- `System.Random` was rejected because its algorithm differs from Python and
  would make migration output non-deterministic across implementations.

## Risks and follow-up

- Wave screens remain Python behavior.
- Maximum-attempt stipple jobs and on-paper density need production timing and
  physical validation.
- Shared rotating-A CMYK generation and four-pen overlay remain open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykStippleScreen.cs`: sampler, marks,
  TSP route, statistics, and bounds.
- `v2/src/ConverterV2.NativePlanning/PythonMersenneTwister.cs`: seeded Python
  random stream.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`:
  stipple/TSP routing and channel seed resolution.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: status update.
- `v2/tests/ConverterV2.Tests/CmykStippleScreenTests.cs`: Python parity,
  shared-point, blank, cap, overdraw, and cancellation coverage.
- `v2/tests/ConverterV2.Tests/PythonMersenneTwisterTests.cs`: random-stream
  vectors.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`: routes.
- `docs/decisions/ADR-060-native-cmyk-stipple-tsp-screens.md`: decision.
- Architecture, workflow, roadmap, software, and V2 current-state documents.
