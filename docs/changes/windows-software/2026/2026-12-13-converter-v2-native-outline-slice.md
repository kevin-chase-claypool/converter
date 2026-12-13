---
id: WSW-20261213-010
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - motion-events
  - gcode
  - python-fallback
tags:
  - converter-v2
  - python-to-csharp
  - native-planner
  - fixed-bed
  - outline
  - motion-events
  - reach-guard
  - cancellation
  - capability-routing
related:
  - ADR-036
  - ADR-037
  - WSW-20261213-009
  - v2/README.md
---

# Add the native Converter V2 outline Convert slice

## Summary

Added the first executable Python-free Convert path. Converter V2 now
capability-routes typed profiles to a native fixed-bed outline planner when
supported and explicitly falls back to Python otherwise.

The native planner produces one ordered motion-event program, validates reach,
supports progress and cancellation, and emits the standard modal, M3/M5/P115,
end-park, and program-end G-code contract.

## Reason

Phases 1 and 2 established the Python oracle and typed settings, but production
G-code still required Python for every plan. The next step needed a real vertical
slice that proves source SVG, geometry, motion, validation, and output can meet
through one native interface without approximating unsupported features.

## Implementation

- Added `ConverterV2.NativePlanning`, referencing Domain, Svg, and Planning.
- Added explicit `NativePlanningCapability` support/rejection reasons.
- Initial support: manual source-page placement, fixed-bed XY, flattened
  outlines, no fill/post-processing/compensation/Z, M3/M5 commands, and
  planner-optimized contour order.
- Added a shared `MotionProgram` with ordered Travel, PenDown, Draw, and PenUp
  events carrying bed points, X/Y/A machine positions, contour index, duration,
  and strategy.
- Added native G-code emission with G21/G90/G94/G17/G54, M5/M3, optional
  `G65 P115`, fed travel/draw moves, full end retract, G53 machine park, and M2.
- Added nearest-endpoint contour ordering and optional endpoint reversal.
- Added reach preflight using machine reach, bed margin, and pen radius.
- Added per-contour cancellation checks and ordered `PlanningProgress`.
- Extended `IPlannerBackend` with optional progress reporting.
- Added `HybridPlannerBackend`; only an explicit unsupported capability triggers
  Python fallback. Cancellation, invalid data, reach failures, and native I/O
  errors remain terminal.
- Integrated capability routing into the WPF host and displayed backend identity
  in the plan summary.
- Added a Python parity scenario for the native fixed-bed outline profile.
- Kept registration execution external: the native artifact reports the
  fixed-bed center-only registration plan but does not insert P111/P100 into
  artwork G-code.

## Verification

- Release build: zero warnings and zero errors.
- xUnit v3/MTP: `91/91` passed.
- WPF/OpenGL render self-test remained successful with complete framebuffer and
  `NoError`.
- Native G-code contract assertions cover modal setup, M3/M5, P115, park, and M2.
- Native motion includes Travel, PenDown, Draw, and PenUp events in order.
- Fixed-bed registration derives center-only requirements.
- Native maximum path radius is within `0.10 mm` of the Python reference
  `native-outline-sample-fixed` scenario.
- Pre-cancelled operation creates no output.
- Excessive scale triggers the reach guard and creates no output.
- Hybrid tests verify supported profiles use native with zero fallback calls and
  unsupported profiles fall back with an explicit reason.
- Python parity baseline is current with six planner scenarios.

## Struggles and rejected approaches

- The first geometry-envelope test included the final `G53` park coordinate and
  falsely measured a `436 mm` artwork radius. The test now excludes the machine
  park line.
- Falling back after any native exception was rejected because it could hide I/O,
  cancellation, or safety failures. Only `NativePlanningNotSupportedException`
  routes to Python.
- Inserting P111/P100 into normal artwork output was rejected because
  registration remains controller/HMI-owned under the existing safety contract.
- Porting fill and rotating-bed planning into the first slice was rejected
  because a narrow, explainable capability is safer than approximate output.

## Risks and follow-up

- Native fill, geometry joining/routing, compensation, Z, rTheta/tangent motion,
  and broad SVG support remain Python fallback.
- Native G-code is not yet digest-identical to Python; this slice is accepted on
  contract and geometry-envelope evidence while remaining opt-in by capability.
- Planned-motion preview now consumes the shared `MotionProgram`; saved-G-code
  readback is the approved adapter for both native and Python jobs.
- The contour-order algorithm is a greedy first slice, not full Python travel
  optimization.

## Files

- `v2/src/ConverterV2.NativePlanning/`: capability model, motion program, native
  planner, G-code writer, and hybrid fallback.
- `v2/src/ConverterV2.Planning/IPlannerBackend.cs`,
  `PlanningProgress.cs`: progress-aware planner interface.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`, `MainViewModel.cs`: capability
  routing, progress display, and backend identity.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native contract,
  safety, routing, cancellation, and envelope tests.
- `v2/migration/parity-scenarios.json`, parity baseline: native outline Python
  reference.
- `docs/decisions/ADR-037-native-capability-routed-convert-slice.md`: lasting
  routing and motion-event decision.
- `docs/architecture/CONVERTER_V2_NATIVE_CONVERT_SLICE.md`: capability, output,
  safety, and follow-up.
