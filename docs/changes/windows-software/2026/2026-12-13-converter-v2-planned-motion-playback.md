---
id: WSW-20261213-011
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - preview
  - gcode-readback
  - motion-playback
  - native-planner
tags:
  - converter-v2
  - python-to-csharp
  - planned-motion
  - gcode-readback
  - playback
  - motion-events
  - opengl
related:
  - ADR-037
  - ADR-038
  - WSW-20261213-010
  - v2/README.md
---

# Add Converter V2 planned-motion playback

## Summary

Added read-only planned-motion playback for native and Python jobs. Every
successful plan is reconstructed from saved G-code into the shared motion model;
Preview can play, pause, restart, show progress and current X/Y/A, dim pending
geometry, and highlight completed travel/drawing paths.

## Reason

Preview needed to show what the machine would execute without trusting a
separate in-memory plan. Reading saved G-code ensures preview, persisted jobs,
and uploaded files share one executable source. Native-only preview would also
leave Python-generated production plans without the feature.

## Implementation

- Moved the shared machine position, motion event, motion program, diagnostic,
  and registration-plan contract into `ConverterV2.Planning`.
- Added `GCodeMotionReader`:
  - reconstructs G0/G1 X/Y/A/feed motion;
  - tracks M3/M5 pen state;
  - reads contour boundaries and strategy comments;
  - inverse-projects machine positions into bed points;
  - ignores G53 park and controller-owned macro execution for bed playback;
  - rejects G-code without drawing motion.
- Added `MotionPlayback` with Reset, Seek, Advance, progress, current position,
  current strategy, completion, and GPU scene generation.
- Playback colors distinguish completed travel, completed drawing, pending
  travel, pending drawing, and a red current-position cross.
- Added Play/Pause and Restart controls, progress bar, motion summary, current
  X/Y/A, and command status to Preview.
- Successful plans automatically load playback from their saved G-code.
- Opening a new artwork or starting another plan clears the previous playback.
- The OpenGL renderer can now replace scene buffers while retaining its compiled
  shader programs, VAO, and GPU context.
- Native G-code now writes explicit contour headers so readback preserves
  contour identity.

## Verification

- Release build: zero warnings and zero errors.
- xUnit v3/MTP: `96/96` passed.
- WPF/OpenGL render self-test remained successful with complete framebuffer and
  `NoError`.
- G-code readback reconstructs two contours, travel/draw/pen events, and rejects
  park motion from bed geometry.
- Native planner and saved-G-code readback agree on contour count and draw/travel
  lengths within `0.001 mm`.
- Playback advances, completes, seeks, reports position, and generates
  completed/pending scene geometry.
- ViewModel playback commands remain gated without a parsed program.
- G-code without drawing motion is rejected.

## Struggles and rejected approaches

- The first native G-code lacked contour headers, so readback collapsed all
  three contours into one. Native emission now writes one `(contour N)` header
  per motion-event contour.
- Recreating the entire OpenGL renderer for every playback frame would recompile
  shaders continuously. The renderer now replaces only scene buffers.
- Building preview from the native in-memory plan was rejected because it would
  not detect G-code emission/readback drift and would not support Python jobs.
- Treating G53 park or P1XX macro commands as bed artwork motion was rejected;
  playback excludes them.

## Risks and follow-up

- Playback is a geometric projection, not proof of controller execution.
- Machine-estimated time and playback animation duration are deliberately
  distinct.
- Rich fill/generator layer annotations, warnings, and CMYK per-ink overlays
  remain future work.
- Seek is implemented in the playback model but not yet exposed as a draggable
  timeline control.
- Physical sender/controller state remains outside Preview.

## Files

- `v2/src/ConverterV2.Planning/PlannedMotion.cs`: shared motion contract.
- `v2/src/ConverterV2.Planning/GCodeMotionReader.cs`: saved-G-code readback.
- `v2/src/ConverterV2.Preview/MotionPlayback.cs`: progress, scene projection,
  and current position.
- `v2/src/ConverterV2.Preview/Rendering/OpenGlSceneRenderer.cs`: retain
  compiled rendering state while replacing scene buffers.
- `v2/src/ConverterV2.Host/MainWindow.xaml`, `MainWindow.xaml.cs`,
  `ViewModels/MainViewModel.cs`: playback controls and host loop.
- `v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs`: contour headers.
- `v2/tests/ConverterV2.Tests/GCodeMotionReaderTests.cs`: readback/playback tests.
- `docs/decisions/ADR-038-gcode-readback-planned-motion-playback.md`: lasting
  readback/playback decision.
- `docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`: current design and
  safety boundary.
