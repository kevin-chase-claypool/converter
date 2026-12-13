---
id: WSW-20261213-014
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - theta-motion
  - gcode-playback
tags:
  - converter-v2
  - python-to-csharp
  - rtheta
  - tangent
  - polar-subdivision
  - center-hold
  - reversal-parking
  - tangential-feed
related:
  - ADR-041
  - WSW-20261213-011
  - WSW-20261213-013
---

# Add native Converter V2 rTheta and tangent motion

## Summary

Converter V2 now plans optimized rTheta and tangent motion without Python for
supported profiles. It emits the shared X/Y/A motion-event stream, applies the
bed-step, center-hold, reversal-park, reach, A-rate, and tangential-speed
guards, subdivides in the bed frame to the configured tolerance, and preserves
per-move feed through G-code readback and planned-motion playback.

## Reason

The native planner could previously handle only a fixed bed, so normal
axis-locked and tangent plotter jobs fell back to Python even when their SVG,
geometry preparation, and fill settings were otherwise native. The rotating-bed
motion path is the core machine behavior and needed to move behind the same
capability-routed planner seam.

## Implementation

- Added `RThetaMotionSolver` with optimized axis-lock roots for `x_theta` and
  `y_theta`, scored in coordinated machine X/Y/A distance.
- Added tangent orientation using the segment direction plus theta offset.
- Applied maximum bed-step hold, center-diameter hold, reverse-direction
  parking, and nearest-turn wrap.
- Added radius-aware draw feeds that combine requested X/Y feed, tangential bed
  surface speed, controller A-rate, and acceleration bounds.
- Subdivided the intended bed line and theta together, then converted every
  endpoint back to machine X/Y/A. The 600-step cap and existing tolerance remain
  bounded.
- Kept the winning strategy label on every subdivision instead of labeling
  intermediate moves as an opaque `subdivided` state.
- Added emitted feed rate to `MotionEvent`; the G-code writer and reader now use
  it rather than substituting a single global feed.
- Native capability routes optimized rTheta and tangent profiles to C# and
  keeps DP/greedy, compensation, advanced fill, and unsupported placement on
  Python fallback.
- Added optimized-rTheta and tangent scenarios to the Python parity corpus.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- xUnit v3/MTP: `117/117` passed.
- Python parity baseline: current with ten planner scenarios.
- Native optimized rTheta and tangent G-code both pass
  `tools/check_gcode_motion.py --strict`.
- Focused tests verify axis-lock selection, center hold, tangent strategy
  retention, bed-frame subdivision tolerance, tangential/A-rate bounds,
  maximum-step hold, reverse-direction parking, nearest-pose travel, capability
  routing, and rotating G-code readback.
- WPF/OpenGL runtime self-test remains successful with a complete framebuffer
  and `NoError`.

## Struggles and rejected approaches

- The first partial solver subdivided the straight machine-coordinate chord.
  Collinear machine subdivisions do not reduce the bed-frame bow, so that
  approach was rejected. Each subdivision endpoint must be generated from an
  interpolated bed point and theta.
- Keeping `subdivided` as the visible strategy erased the active `x_theta`,
  `y_theta`, or `tangent` choice from playback and diagnostics. The original
  strategy now survives subdivision.
- Reusing one global feed for every rotating move was rejected because the
  tangential rate changes with radius and requested A motion.
- Applying bed compensation in the native solver was deferred; compensation
  ordering and row-lock behavior remain Python-owned until that milestone.

## Risks and follow-up

- DP/greedy resolvers, full theta-aware contour scheduling, monotonic entry
  ordering, and the complete Python ordering heuristics are not native.
- The native tangent mode applies the configured maximum-step hold; this is a
  deliberate safety bound and may not match every Python fallback sequence.
- Physical M-06 timing, tracking, drag, and repeatability remain unverified for
  native output.
- Native compensation, image-tone fill, advanced screens, and generator parity
  remain open.

## Files

- `v2/src/ConverterV2.NativePlanning/RThetaMotionSolver.cs`: rTheta/tangent
  selection, guards, feed planning, and polar subdivision.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: rotating motion
  integration, progress, diagnostics, and capability routing.
- `v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs`: per-event feed and
  rotating-motion labels.
- `v2/src/ConverterV2.Planning/PlannedMotion.cs`,
  `v2/src/ConverterV2.Planning/GCodeMotionReader.cs`: feed-preserving planned
  motion readback.
- `v2/tests/ConverterV2.Tests/RThetaMotionSolverTests.cs`: focused solver and
  feed/geometry tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native routing,
  G-code output, and strict motion-guard integration.
- `v2/tests/ConverterV2.Tests/GCodeMotionReaderTests.cs`: rotating feed/angle
  readback.
- `v2/migration/parity-scenarios.json`,
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: Python
  rTheta/tangent oracle scenarios.
- `docs/architecture/CONVERTER_V2_RTHETA_MOTION.md`: current algorithm,
  capability boundary, safety, and verification.
- `docs/decisions/ADR-041-native-rtheta-tangent-motion.md`: lasting planner seam.
