---
id: WSW-20261213-013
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
  - hatch
tags:
  - converter-v2
  - python-to-csharp
  - fill
  - crosshatch
  - scanline
  - even-odd
  - density-limit
related:
  - ADR-039
  - ADR-040
  - WSW-20261213-012
---

# Add native Converter V2 fill and hatch

## Summary

Added native closed-region shape fill for linear and crosshatch patterns.
Generated hatch is clipped by even-odd scanline containment, preserves nested
holes, obeys spacing/scanline/segment limits, and enters the same ordering,
reach validation, G-code, and playback path as artwork outlines.

## Reason

Non-zero fill spacing previously forced the entire plan back to Python even when
the artwork and pattern were basic. A bounded shape-fill implementation adds
useful Python-free coverage without approximating image-tone or specialized
screen generators.

## Implementation

- Added `HatchFillGenerator`.
- Closed contours are rotated into the fill frame by negative hatch angle.
- A half-open scanline rule collects edge crossings.
- Sorted crossings are paired under even-odd containment.
- Paired intervals become two-point open hatch contours in bed coordinates.
- Crosshatch repeats the pass at angle plus 90 degrees.
- Nested closed contours therefore become holes without requiring orientation.
- Native limits:
  - minimum spacing `0.02 mm`;
  - maximum `100,000` scanlines;
  - maximum `250,000` hatch segments.
- Limit/pattern/source violations reject the native capability so the hybrid
  backend can use Python.
- Fill runs inside geometry post-processing after join/route and before final
  ordering.
- `NativeFillStats` records pattern, closed regions, scanline passes, segment
  count, and hatch length.
- Native plan summaries include fill statistics.
- Added a Python parity scenario and fill fixture.

## Verification

- Release build: zero warnings and zero errors.
- xUnit v3/MTP: `108/108` passed.
- WPF/OpenGL render self-test remained successful with complete framebuffer and
  `NoError`.
- Linear 2 mm fill of a 10 mm square produces five intervals and `50 mm` hatch.
- Crosshatch produces two perpendicular passes.
- Nested rectangle holes remain unfilled.
- Minimum-spacing and unsupported-pattern cases reject native capability.
- Open-only artwork rejects native fill.
- Native planner reports positive crosshatch segment count and length.
- Python parity baseline is current with eight planner scenarios.

## Struggles and rejected approaches

- Per-contour bounding-box fill was rejected because concave shapes and holes
  would receive ink outside the actual fill region.
- Orientation-dependent winding fill was deferred; even-odd crossing pairing
  handles nested holes without needing contour direction metadata.
- Filling only one contour at a time was rejected because shared scanline
  pairing is what preserves holes across nested regions.
- Keep-down hatch bridges were not approximated; the current native capability
  rejects them.
- Sub-`0.02 mm` spacing and unbounded scanline generation are rejected rather
  than risking Pi or planner exhaustion.

## Risks and follow-up

- Even-odd is the current fill rule; explicit non-zero winding semantics remain
  future work.
- Only linear and crosshatch are native.
- Image-tone, stipple, halftone, Wave, CMYK, contour/terrain, multi-level shade,
  and keep-down bridge fills remain Python fallback.
- Dense-network performance and maximum-segment behavior need benchmark evidence.
- Stroke-width expansion and pen-width compensation remain unsupported native
  capabilities.

## Files

- `v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs`: scanline fill.
- `v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs`: fill stage and
  statistics integration.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability and
  plan summary.
- `v2/tests/ConverterV2.Tests/HatchFillGeneratorTests.cs`: clipping, holes,
  crosshatch, and limits.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: native fill plan.
- `v2/tests/ConverterV2.Tests/Fixtures/fill-hatch.svg`,
  `v2/migration/parity-scenarios.json`: Python fill reference.
- `docs/decisions/ADR-040-native-linear-crosshatch-fill.md`: lasting fill scope.
- `docs/architecture/CONVERTER_V2_FILL_HATCH.md`: current algorithm, limits, and
  fallback boundary.
