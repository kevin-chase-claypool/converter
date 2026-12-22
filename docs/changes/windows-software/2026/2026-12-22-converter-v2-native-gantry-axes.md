---
id: WSW-20261222-014
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Preview/MotionPlayback.cs
  - v2/src/ConverterV2.Preview/Rendering/GpuScene.cs
  - v2/src/ConverterV2.Preview/Rendering/OpenGlSceneRenderer.cs
  - v2/tests/ConverterV2.Tests/GCodeMotionReaderTests.cs
tags:
  - converter-v2
  - opengl
  - playback
  - gantry
  - xy
  - visualization
related:
  - WSW-20261222-012
  - WSW-20261222-011
---

# Draw full gantry X/Y axes in the native Converter V2 preview

## Summary

Converter V2's native WPF/OpenGL planned-motion viewport now draws two
full-viewport translucent blue axes intersecting at the current interpolated
pen point. The horizontal axis is at that point's bed Y and the vertical axis
at its X. They are renderer overlays, not artwork or output geometry.

## Reason

The translucent gantry axes were first implemented in the browser/phone WebGL
renderer. Converter V2 uses a separate native OpenGL scene and therefore
correctly remained unchanged. The operator expected the same spatial guidance
in the Windows Planned Motion preview.

## Implementation

- `GpuScene` now carries an optional `Overlays` collection, separate from
  artwork `Paths`; artwork path/vertex counts and existing playback tests keep
  their meaning.
- `OpenGlSceneRenderer.UploadPaths` appends overlay primitives after artwork
  paths and before bed/draw reference guides. Normal native OpenGL alpha
  blending renders the axes at 0.22 opacity.
- `MotionPlayback` exposes `CurrentBedPoint`, initialized/reset with the first
  segment and interpolated using the same segment fraction as machine X/Y/A.
- Each `BuildScene` creates one `gantry-xy-axes` `LineList` of two segments
  extending one million millimetres beyond the current pen point. Projection
  clips them to full viewport edges while preserving their intersection at the
  pen.
- The existing 33 ms playback timer already rebuilds/re-uploads the native
  scene. The axes therefore follow playback without a new timer, control path,
  or autonomous motion.

## Verification

- `GCodeMotionReaderTests` advances playback, verifies one overlay with
  `LineList`, four vertices, translucent opacity, edge-spanning lengths, and
  intersection equal to `CurrentBedPoint`.
- Artwork `Paths` assertions remain unchanged, proving the axes are not
  counted or emitted as drawing geometry.
- Debug build completed with zero warnings/errors and the full Debug suite
  passed **504/504**.
- Release build completed with zero warnings/errors and was relaunched as PID
  `33468` at 12:49:27. The first in-place attempt was correctly blocked by an
  older Windows Converter process holding the Release binaries; that frontend
  closed cleanly and the second build succeeded. The Pi Sender was not changed
  and the Plasma job remained `Running`.

## Struggles and rejected approaches

- Adding the cross as ordinary `GpuPath` entries was rejected because it would
  change artwork path and vertex counts used by preview and output guards.
- A screen-space second render pass was rejected for this slice because the
  existing scene upload already runs at 30 fps and the viewport projection has
  no rotation; world-spanning overlay segments produce the same full-screen
  result with less renderer state.
- Copying the phone JavaScript into the WPF view was rejected. The two
  surfaces share behavior, not an implementation.

## Risks and follow-up

- This is planned-motion display guidance and uses the interpolated bed point;
  it is not a live controller position or machine-authority signal.
- The overlay applies to planned-motion playback, not the Prepare source
  placement viewport or CMYK ink-preview scenes.
- Only the Windows planned-motion renderer received the native overlay. The
  embedded Device view continues to use the browser/phone WebGL renderer.

## Files

- `v2/src/ConverterV2.Preview/MotionPlayback.cs`: live bed-point interpolation
  and cross overlay construction.
- `v2/src/ConverterV2.Preview/Rendering/GpuScene.cs` and
  `OpenGlSceneRenderer.cs`: separate overlay contract and native draw upload.
- `v2/tests/ConverterV2.Tests/GCodeMotionReaderTests.cs`: geometry/overlay
  regression.
- `v2/README.md`, `docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`,
  and `docs/project/ENGINEERING_LOG.md`: current behavior and deployment
  evidence.
