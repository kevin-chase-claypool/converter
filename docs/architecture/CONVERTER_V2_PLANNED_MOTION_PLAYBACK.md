# Converter V2 Planned-Motion Playback

## Status

Planned-motion playback and saved-G-code readback are implemented for native and
Python-produced jobs. Playback is read-only and does not represent live machine
position.

## Data path

```text
native planner --+
                 +-> saved .gcode -> GCodeMotionReader -> MotionProgram
Python planner --+                                      |
                                                        v
                                                MotionPlayback
                                                        |
                                                        v
                                             GPU completed/pending paths
```

The uploaded and previewed identity is the saved G-code. Native in-memory motion
is still tested, but playback is always reconstructed from the file.

## MotionProgram

The shared contract now lives in `ConverterV2.Planning` and contains:

- Travel, PenDown, Draw, and PenUp events;
- start/end X/Y/A machine positions;
- inverse-projected bed point and bed angle;
- contour index, emitted feed rate, duration, and strategy comment;
- diagnostics and registration plan;
- contour/point counts and draw/travel lengths;
- optional native bed-compensation fingerprint, coverage, and maximum
  correction;
- row-lock screen angle, full-profile fingerprint, projected/full maxima, and
  shared-translation identity when the Wave projection is active.

## G-code readback

`GCodeMotionReader` supports:

- modal G0/G1 move coordinates;
- X/Y/A interpolation;
- F feed changes and duration;
- M3/M5 pen state;
- `(contour N)` boundaries;
- trailing motion-strategy comments;
- inverse bed-frame projection from A and theta ratio;
- `M2`/`M30` program end;
- exclusion of `G53` machine-park motion from bed preview.

It rejects G-code with no drawing motion rather than presenting an empty or
fabricated preview.

## Playback interface

`MotionPlayback` exposes:

```text
Advance / Reset / Seek
Progress / IsComplete
CurrentPosition / CurrentCommand
BuildScene
```

The UI provides Play/Pause and Restart, a progress bar, current X/Y/A, and the
active strategy. Completed draw and travel segments use distinct colors;
remaining geometry is dimmed; a red cross marks the current position.

The playback scene centers the shared 18.1-inch bed and 14.5-inch draw-area
guides on machine origin. This keeps the saved X/Y motion in the same physical
frame as the reference circles while remaining inside the same OpenGL scene.

Playback defaults to the profile's `Preview.PlaybackSpeedMmPerSecond`. Its
estimated machine duration remains a separate displayed value.

The shared renderer also owns the temporal coverage accumulator. Static scenes
converge over 16 stratified subpixel samples; camera movement or active
playback resets accumulation and presents the latest opaque sample until the
view settles.

## Safety and ownership

- Playback requires a successfully saved and readable G-code file.
- It has no controller, sender, upload, Start/Stop, jog, or macro interface.
- Park and macro commands are not treated as bed artwork motion.
- Physical execution still requires the sender and controller safety gates.

## Verification

- G-code readback reconstructs contour, pen, travel, and drawing events.
- Rotating moves retain their emitted feed and bed angle through readback.
- Compensated playback uses the saved machine X/Y path; the reconstructed bed
  point remains a nominal inverse projection when a correction field was
  applied.
- Native plan and readback agree on contour count and draw/travel length within
  `0.001 mm`.
- Playback advances, completes, reports position, and builds completed/pending
  scene geometry.
- Playback scenes center both machine-reference circles on `(0, 0)` and use
  view bounds covering the full bed.
- ViewModel commands remain disabled without a parsed program.
- Existing WPF/OpenGL self-test remains valid; the renderer now replaces scene
  buffers without recompiling shader programs.
