---
id: WSW-20261221-009
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Preview/MotionPlayback.cs
  - v2/src/ConverterV2.Preview/Rendering/GpuScene.cs
  - v2/src/ConverterV2.Preview/Rendering/OpenGlSceneRenderer.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/GCodeMotionReaderTests.cs
tags:
  - converter-v2
  - preview
  - visibility
  - drawing-path
  - red-overlay
  - opacity
  - opengl
related:
  - WSW-20261221-003
  - ADR-101
---

# Add drawing and translucent red path toggles to Motion Review

## Summary

Motion Review again has V1-style preview visibility checkmarks:

- **Show drawing** controls the black pen-down artwork and is on by default.
- **Show paths (red draw, blue pen-up)** overlays the commanded machine X/Y
  pen-down path in translucent red and is off by default. This includes the Xθ/Yθ
  rotating-bed trajectory, not merely a recolored copy of the upright drawing.
- The same path option overlays commanded machine X/Y pen-up travel in light
  blue at 50%, so draw and travel strategies are distinguishable.

The checkboxes are independent and rebuild only the displayed GPU scene. They
never replan or change G-code. Pen-up travel and the position marker remain
hidden.

## Reason

The operator requested the V1 checkmark that showed or hid the generated
drawing path in 50% transparent red, and also requested a separate show/hide
control for the drawing itself. V2's previous white-paper simplification had
removed both color and motion-path visibility controls.

## Implementation

- `GpuPath` now carries `Opacity` with default `1.0`. The OpenGL vertex layout
  grows from position+RGB to position+RGBA, and the line fragment shader uses
  that alpha. Standard alpha blending was already configured for non-multiply
  paths.
- `MotionPlayback.BuildScene(showDrawing, showDrawingPath)` always computes
  scene bounds from Draw events. Black opaque drawing paths use reconstructed
  bed-frame endpoints to remain upright. The optional red `(1,0,0)` paths with
  opacity `0.5` use each Draw event's commanded machine `Start.X/Y` and
  `End.X/Y`, so x_theta/y_theta coordinated rotary moves show their real
  commanded X/Y trajectory. Travel events use commanded machine Start/End in
  light blue `(0.15,0.55,1.0)` at opacity `0.5`. Enabled path endpoints are
  included in scene bounds.
- Motion Review labels the option **Show paths (red draw, blue pen-up)** and
  keeps it off by default beside the independent **Show drawing** checkmark.
- Travel events remain excluded. No position cross or travel route is emitted
  by either option.
- `MainViewModel` owns `ShowPreviewDrawing=true` and `ShowPreviewPath=false`.
  Motion Review places the two checkboxes beneath Play/Restart.
- Property changes call `UpdatePlaybackVisual(resetView:false)`, replacing the
  scene immediately while preserving camera pan/zoom and playback state.

## Verification

- `GCodeMotionReaderTests` verifies draw-only, red `(1,0,0)`, opacity `0.5`
  overlay geometry; both independent layers together; and an empty path list
  when both are hidden. Its rotated fixture has different bed and machine
  endpoints: black drawing uses bed `(3,7)` while red path uses machine
  `(0,10)`, proving the XYθ distinction. A second playback case verifies the
  light-blue travel path from machine X0 to X5 while the red draw follows X5
  to X15; default artwork-only playback still contains neither path.
- `GpuSceneBuilderTests` verifies the new path opacity defaults to `1.0`.
- Live Debug inspection showed the default black drawing, confirmed the red
  overlay when checked, then unchecked Show drawing and confirmed only the
  pale-red 50% path remained on white. No travel route or marker appeared.
- Debug and Release suites passed **449/449**; Release build had **0 warnings
  and 0 errors**.

## Struggles and rejected approaches

- Representing 50% transparency by changing RGB to pale red with alpha 1 was
  rejected: it would overwrite black artwork instead of blending over it. Real
  alpha is required so the path tints both white paper and black marks.
- Re-running planning when a checkbox changes was rejected. Visibility is a
  display-only property of the existing `MotionPlayback` scene.
- Reusing the old red position-cross or completed/pending segment colors was
  rejected. The operator specified red for pen-down motion, light blue for
  pen-up travel, and no position marker.

## Risks and follow-up

- With both layers enabled, 50% red over opaque black marks appears dark red;
  with Show drawing off it appears light red over white. This is the expected
  alpha composite.
- Light-blue travel paths show machine travel across the bed and are expected
  to differ from the upright bed-frame drawing during rotary motion.
- The overlay uses the current program's emitted Draw machine coordinates and
  therefore inherits whether it is fast nominal or exact. With the bed moving,
  red intentionally differs from the upright black bed-frame artwork. It does
  not imply saved-job or machine authority.

## Files

- `GpuPath.cs` and `OpenGlSceneRenderer.cs`: per-path opacity/RGBA vertex path.
- `MotionPlayback.cs`: independent black bed-frame drawing plus red pen-down
  and light-blue pen-up commanded machine-X/Y path layers.
- `MainViewModel.cs`, `MainWindow.xaml`, `MainWindow.xaml.cs`: toggles and
  display-only scene refresh.
- `GCodeMotionReaderTests.cs`, `GpuSceneBuilderTests.cs`: overlay and default
  opacity regressions.
- `v2/README.md`, `software/README.md`,
  `CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`: current behavior.
