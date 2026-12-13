---
id: WSW-20261213-015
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
tags:
  - converter-v2
  - python-to-csharp
  - bed-compensation
  - angular-interpolation
  - local-affine
  - reach-guard
  - polar-subdivision
related:
  - ADR-009
  - ADR-042
  - WSW-20261213-014
---

# Add native Converter V2 bed compensation

## Summary

Converter V2 now loads and applies raw `theta-bed-compensation-v2` profiles in
native fixed-bed, optimized rTheta, and tangent plans. Compensation is added
after theta selection, participates in feed and path subdivision, reserves its
maximum correction in the reach guard, and records its fingerprint in saved
G-code.

## Reason

The production default profile previously forced otherwise supported native
jobs back to Python solely because compensation was configured. The migration
needed one native implementation of the existing post-registration residual map
without changing P100 ownership, G-code units, or theta strategy selection.

## Implementation

- Added `BedCompensationProfile`.
- Validates schema, units, finite values, periodic unique angles, matching
  grids, spatial uniqueness, coverage, and the existing 5 mm correction cap.
- Recreates Python's twelve-character canonical profile fingerprint. The dense-v3
  production profile remains `f85ec410dbac`.
- Converts measured corrections into bed-frame vectors, interpolates between
  angles there, and rotates the result into machine coordinates at the selected
  angle.
- Uses eight-neighbour weighted local-affine spatial interpolation with
  inverse-distance fallback.
- Applies `machine_XY = R(theta) * bed_XY + correction` after nominal theta
  planning.
- Adds compensation-deviation probes and increases subdivision up to the
  existing 600-step cap.
- Reserves `profile.max_correction_mm` in the native reach calculation and
  revalidates every final machine point.
- Adds compensation identity to `MotionProgram`.
- Writes fingerprint, coverage, maximum correction, compensation reserve, and
  planning radius into native G-code.
- Keeps row-locked Wave projection on Python fallback.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `122/122` passed.
- Python parity baseline: current with twelve planner scenarios.
- The dense-v3 profile fingerprint, coverage, maximum correction, and a
  representative interpolation match Python numerically.
- The deterministic two-angle fixture matches Python fingerprint and
  interpolation.
- Fixed and optimized rTheta native plans apply non-zero compensation.
- The production profile passes `tools/check_gcode_motion.py --strict`.
- The renderer was not changed. Two current WPF/OpenGL evidence attempts failed
  before renderer startup with `WGL: The driver does not appear to support
  OpenGL`; the same self-test passed at commit `46cf60f5` before this backend
  milestone.

## Struggles and rejected approaches

- Interpolating stored correction vectors directly in machine coordinates was
  rejected because angular changes would shorten or misdirect them. Values are
  rotated into bed coordinates before interpolation.
- Applying compensation while choosing theta candidates was rejected because
  the established contract chooses kinematics from nominal artwork first.
- A simple constant endpoint offset was rejected; the field needs spatial
  interpolation and additional subdivision to keep intermediate machine moves
  near the intended bed path.
- Treating the profile maximum as harmless because it is under 5 mm was
  rejected. The reach guard reserves it before clipping and checks final points.

## Risks and follow-up

- Row-locked Wave projection and cross-ink shared-translation preparation remain
  native parity gaps.
- Exact inverse recovery of the nominal bed point from compensated saved G-code
  is not implemented; playback correctly uses the machine path.
- Large-job performance and memory use need benchmark evidence.
- A software pass does not replace physical compensated verification or prove
  bed flatness.
- Re-run the WPF/OpenGL self-test in an interactive desktop session; the current
  automation session did not expose a WGL-capable context.

## Files

- `v2/src/ConverterV2.NativePlanning/BedCompensationProfile.cs`: schema,
  interpolation, fingerprint, mapping, subdivision, and identity.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: loading,
  planning order, reach reservations, and emitted-point validation.
- `v2/src/ConverterV2.NativePlanning/RThetaMotionSolver.cs`: compensated
  rotating endpoints with compensation-aware subdivision.
- `v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs`: identity and reach
  headers.
- `v2/src/ConverterV2.Planning/PlannedMotion.cs`: compensation identity on the
  shared motion program.
- `v2/tests/ConverterV2.Tests/BedCompensationProfileTests.cs`: parser,
  fingerprint, and interpolation tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: fixed/rotating
  integration and strict motion guard.
- `v2/tests/ConverterV2.Tests/Fixtures/compensation-fixture.json`: deterministic
  reference field.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python
  fixed/rotating compensation scenarios.
- `docs/architecture/CONVERTER_V2_BED_COMPENSATION.md`: current transform,
  validation, subdivision, and limits.
- `docs/decisions/ADR-042-native-raw-bed-compensation.md`: lasting ownership and
  ordering decision.
