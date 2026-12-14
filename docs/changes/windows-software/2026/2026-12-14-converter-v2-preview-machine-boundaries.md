---
id: WSW-20261214-013
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - preview
  - opengl
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - preview
  - opengl
  - bed-boundary
  - draw-area
  - tests
related:
  - ADR-012
  - ADR-019
  - ADR-020
  - ADR-038
  - ADR-069
  - WSW-20261213-011
  - WSW-20261214-012
---

# Show bed and draw-area boundaries in Preview

## Summary

The shared Converter V2 viewport now draws a gray **18.1-inch** physical bed
boundary and a green **14.5-inch** draw-area boundary, with a matching legend.
The initial view fits the full outer circle so artwork and CMYK frames remain
in physical context.

## Reason

Converter V2 showed artwork and playback paths but not how they related to the
rotating bed or intended drawing disc. The operator had to infer fit from
dimensions instead of seeing the two physical limits around the artwork.

## Implementation

- Added `PreviewMachineGeometry` with exact inch-to-millimetre constants:
  `459.74 mm` bed boundary and `368.3 mm` draw area.
- Added closed 240-segment gray-blue bed and green draw-area paths to the
  OpenGL renderer as overlay geometry, without counting them as artwork paths
  or vertices.
- Added `GpuScene.ViewBounds` containing the full bed circle while preserving
  `GpuScene.Bounds` as content bounds; viewport reset now uses `ViewBounds`.
- Centered source and CMYK scenes on their content frame and playback on
  machine origin.
- Added a persistent viewport legend showing `18.1 in / 459.7 mm` and
  `14.5 in / 368.3 mm`, hidden only on the Device webview stage.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `297/297` passed.
- Tests verify the exact dimensions, closed circles, guide centers, unchanged
  artwork statistics, expanded view bounds, and playback origin.
- Interactive WPF inspection confirmed both circles and the legend in the
  running OpenGL viewport.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Adding the circles to each scene as ordinary artwork paths was rejected
  because it would corrupt path/vertex reporting and playback statistics.
- Changing the planner's bed/reach defaults to match the visual guide was
  rejected because planning limits and viewport reference circles have
  different safety ownership.
- Fitting only artwork bounds was rejected because the boundaries would often
  fall outside the initial viewport.

## Risks and follow-up

- The 18.1-inch value is the current operator-specified preview boundary and
  does not modify the existing nominal 18-inch hardware record or planner
  stock/reach profile.
- The draw circle is visual guidance, not a replacement for reach validation,
  strict motion checks, or controller soft limits.
- A guide-visibility toggle is not yet exposed; both boundaries are always on
  outside Device mode.
- Preview fidelity work remains open for golden Python geometry parity,
  antialiasing, pen-width stroke simulation, and full fit/clip behavior.

## Files

- `v2/src/ConverterV2.Preview/Rendering/PreviewMachineGeometry.cs`: guide
  diameters, circle paths, colors, and view-bound calculation.
- `v2/src/ConverterV2.Preview/Rendering/GpuScene.cs`: guide center and
  `ViewBounds`.
- `v2/src/ConverterV2.Preview/Rendering/OpenGlSceneRenderer.cs`: overlay draw
  ranges without content-count inflation.
- `v2/src/ConverterV2.Preview/MotionPlayback.cs`: machine-origin guide center.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: viewport legend and
  reset-to-`ViewBounds` behavior.
- `v2/tests/ConverterV2.Tests/PreviewMachineGeometryTests.cs`: dimensions,
  circles, and bounds coverage.
- `v2/tests/ConverterV2.Tests/GpuSceneBuilderTests.cs`,
  `GCodeMotionReaderTests.cs`, and `CmykWorkspaceTests.cs`: scene-center and
  view-bound integration coverage.
- `docs/decisions/ADR-069-preview-machine-boundaries.md`: decision.
- Roadmap, playback/workflow, software/V2 README, test-plan, documentation-map,
  and engineering-log updates.
