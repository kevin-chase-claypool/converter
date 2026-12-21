---
id: WSW-20261221-003
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Preview/Rendering/GpuScene.cs
  - v2/src/ConverterV2.Preview/Rendering/GpuSceneBuilder.cs
  - v2/src/ConverterV2.Preview/Rendering/OpenGlSceneRenderer.cs
  - v2/src/ConverterV2.Preview/MotionPlayback.cs
  - v2/tests/ConverterV2.Tests/GpuSceneBuilderTests.cs
  - v2/tests/ConverterV2.Tests/GCodeMotionReaderTests.cs
tags:
  - converter-v2
  - preview
  - white-paper
  - black-ink
  - orientation
  - travel-paths
  - opengl
related:
  - ADR-101
  - ADR-069
  - WSW-20261221-001
---

# Present Convert preview as upright black ink on white paper

## Summary

The single-pen Convert preview viewport now looks like white paper with black
pen marks. It stays upright between the imported SVG, generated Preview, and
saved-job playback. Pen-up travel routes and the colored playback position
marker are no longer drawn. Only the OpenGL preview changes; the surrounding
Converter V2 panels remain dark and CMYK keeps its colored ink simulation.

## Reason

The operator rejected the dark canvas with cyan artwork and colored
completed/pending/travel playback routes because it did not look like a
single-black-pen result. The operator also reported that the displayed image
was upside down.

Source inspection found two separate orientation causes. SVG uses downward Y,
while the OpenGL viewport is Y-up, so source paths were inverted. Generated
playback then used raw machine X/Y rather than the inverse-projected bed/paper
endpoints; rotating-bed jobs therefore showed machine-space motion instead of
the upright page image that the G-code produces.

## Implementation

- `GpuScene` owns an optional scene background. The pre-existing dark default
  preserves CMYK scenes, while `GpuSceneBuilder` and `MotionPlayback` create
  Convert scenes with white `(1,1,1)` paper. The OpenGL clear color reads the
  active scene background instead of using one application-wide constant.
- Convert source paths map authored `svgY` to `pageHeight - svgY`, producing a
  Y-up upright paper view. Every source path is rendered black regardless of
  authored SVG paint because the selected Convert output is one black pen.
- Playback still retains travel in its elapsed-distance/progress model, but
  `BuildScene` emits only pen-down `Draw` paths. All such paths are black.
  Travel geometry, completed/pending color changes, and the playback-head cross
  are removed.
- `MotionPlayback` carries each event's inverse-projected bed endpoints from
  `GCodeMotionReader` and builds its visual geometry from those endpoints.
  Rotating machine X/Y/A therefore appears as the upright nominal paper/bed
  image. Numeric current X/Y/A remains the commanded machine position.
- No WPF theme resource, CMYK ink color, planner, feed/dwell, G-code emitter,
  registration, upload gate, or controller behavior changed.

## Verification

- `GpuSceneBuilderTests` verifies a line near SVG's top appears near the top of
  the upright paper, every Convert path color is black, and the background is
  white.
- `GCodeMotionReaderTests` verifies black Draw-only playback, absence of Travel
  and `playback-head` paths, white background, and use of inverse-projected bed
  points instead of a rotated machine-space endpoint.
- Targeted renderer/readback tests passed **9/9**.
- `dotnet test ConverterV2.slnx --no-restore -c Debug`: **440/440 passed**, no
  failures or skips.
- Release build: **0 warnings, 0 errors**. Release suite: **440/440 passed**.
- Interactive Debug and Release inspection with `plotropolis-1908.svg` showed
  white only inside the OpenGL viewport, black artwork, unchanged dark side
  panels, and no travel route or position marker. The source and generated
  views showed the same upright orientation; generated Preview reported 2,192
  contours and left Play enabled with upload locked.

## Struggles and rejected approaches

- Changing the application theme or WPF background was rejected after the
  operator clarified that only the preview should be white.
- Applying white/black to every shared scene was rejected because CMYK's
  subtractive ink simulation intentionally uses colored channels on its own
  paper composition.
- Flipping the whole viewport projection was rejected because it would invert
  guides, machine readouts, and CMYK page geometry. The source adapter now maps
  Convert SVG coordinates explicitly, and playback uses the correct bed frame.
- Leaving travel paths visible in black was rejected: the operator asked not
  to show pen movement routes at all. Travel remains part of timing/progress
  only.

## Risks and follow-up

- Playback no longer shows travel routing or a moving cross, so diagnosing
  travel efficiency requires other evidence. Progress, current command, and
  numeric X/Y/A still advance.
- Playback is the nominal inverse-projected paper/bed view. With compensation
  active it is not a compensated machine-X/Y trace; saved G-code remains
  authoritative.
- Dense black marks can average to gray raster pixels from subpixel coverage
  and temporal accumulation. This is black-on-white antialiasing, not a
  separate pen color.

## Files

- `v2/src/ConverterV2.Preview/Rendering/GpuScene.cs`: per-scene background.
- `GpuSceneBuilder.cs`: upright black Convert source paths on white.
- `OpenGlSceneRenderer.cs`: active scene clear color.
- `v2/src/ConverterV2.Preview/MotionPlayback.cs`: black Draw-only bed-frame
  playback geometry.
- `v2/tests/ConverterV2.Tests/GpuSceneBuilderTests.cs` and
  `GCodeMotionReaderTests.cs`: paper color, ink, orientation, and no-travel
  regressions.
- `v2/README.md`, `software/README.md`,
  `docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`,
  `CONVERTER_V2_WORKFLOW.md`, and `ADR-101`: current behavior and decision.
