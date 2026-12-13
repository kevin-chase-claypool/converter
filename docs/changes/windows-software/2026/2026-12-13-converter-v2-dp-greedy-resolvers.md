---
id: WSW-20261213-018
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - theta-resolvers
tags:
  - converter-v2
  - python-to-csharp
  - dp
  - viterbi
  - greedy
  - theta
  - bed-step-guard
related:
  - ADR-041
  - ADR-045
  - WSW-20261213-014
---

# Add native Converter V2 DP and greedy theta resolvers

## Summary

Converter V2 now supports optimized-motion DP (Viterbi) and greedy theta
resolvers without Python. Both consume nominal geometry, preserve the incoming
travel orientation as the first draw pose, apply smoothing and center hold, and
enforce the configured bed-step cap before emitting compensated G-code.

## Reason

The native planner already supported fixed, tangent, and axis-cost rTheta
motion, but DP and greedy profiles still fell back to Python. These resolvers
operate on whole-contour candidates and belong behind a dedicated sequence seam.

## Implementation

- Added `DpGreedyThetaResolver`.
- Greedy evaluates axis-lock and tangent candidates per segment, scores
  coordinated XY/A cost plus tangent rounding, smooths the result, and relabels
  moves by the dominant gantry axis.
- DP constructs a Viterbi lattice from incoming/outgoing tangent flips,
  axis-lock roots, and smoothness-dependent hold-grid candidates.
- DP edge cost uses nearest-wrap motor angle, coordinated XY/A distance,
  rounding bias, and hold penalty.
- DP backtracks, unwraps, smooths, and relabels the selected sequence.
- Both resolvers restore the first orientation to the incoming travel pose and
  enforce `theta_max_step_deg`.
- Common center-hold post-processing runs after smoothing and cap enforcement.
- Native capability now accepts DP and greedy optimized profiles.
- Added Python parity scenarios and direct resolver tests.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `129/129` passed.
- Python parity baseline: current with fifteen planner scenarios.
- Direct DP/greedy tests and native plans obey the 15-degree bed-step guard.
- Both native resolver profiles pass
  `tools/check_gcode_motion.py --strict`.

## Struggles and rejected approaches

- The first implementation smoothed the sequence after pinning point zero,
  allowing the smoothed first value to diverge from the travel pose. This
  produced large first-draw A moves and failed the motion guard. The resolver
  now restores point zero to the incoming pose after smoothing and caps from
  that value.
- Relying only on per-segment candidate checks was rejected because smoothing
  can create a larger later step. A final sequence cap is mandatory.
- Selecting a new first draw orientation was rejected because it would require
  an unplanned pen-down relocation; that remains future travel scheduling work.

## Risks and follow-up

- Native first-segment orientation is pinned to incoming travel.
- Full multi-contour theta-aware ordering and monotonic entry scheduling remain
  Python behavior.
- Physical timing/tracking evidence for DP/greedy output remains pending.
- WPF/OpenGL verification remains blocked by the current automation session's
  unavailable WGL context; renderer code did not change.

## Files

- `v2/src/ConverterV2.NativePlanning/DpGreedyThetaResolver.cs`: greedy, DP,
  smoothing, center hold, and step-cap behavior.
- `v2/src/ConverterV2.NativePlanning/RThetaMotionSolver.cs`: resolver routing,
  final emitted-step cap, and start-theta metadata.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability update.
- `v2/src/ConverterV2.NativePlanning/Properties/AssemblyInfo.cs`: internal test
  access.
- `v2/tests/ConverterV2.Tests/DpGreedyThetaResolverTests.cs`: direct sequence
  guard tests.
- `v2/tests/ConverterV2.Tests/RThetaMotionSolverTests.cs`: solver integration.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native routing and
  strict G-code checks.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: DP/greedy
  Python oracle scenarios.
- `docs/architecture/CONVERTER_V2_DP_GREEDY_RESOLVERS.md`: algorithm and bounded
  behavior.
- `docs/decisions/ADR-045-native-dp-greedy-theta-resolvers.md`: lasting resolver
  seam.
