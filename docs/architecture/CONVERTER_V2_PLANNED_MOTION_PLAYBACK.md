# Converter V2 Planned-Motion Playback

## Status

Planned-motion playback and G-code readback are implemented for native and
Python-produced motion. **Preview** reads back temporary G-code that is removed
before playback starts; **Plan G-code...** reads back the retained output.
Playback is read-only and does not represent live machine position.

## Data path

```text
                         +-> Preview: temporary .gcode -> remove after readback
native planner --+       |
                 +-> GCodeMotionReader -> MotionProgram -> MotionPlayback
Python planner --+       |                         |
                         +-> Plan: saved .gcode   v
                                      GPU completed/pending paths
```

Preview and playback both use the executable G-code reconstruction. Preview
generation uses `MotionPreviewPlanner`, which owns a unique temporary directory,
reads its output into `MotionProgram`, replaces the temporary path in reported
backend output, and deletes the directory before returning. Only a successful
**Plan G-code...** operation records a `Planned job`, output path, or upload
eligibility.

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

The UI provides Play/Pause and Restart, a progress bar, current X/Y/A, active
strategy, and current command. The Convert viewport renders a white paper
surface with black pen-down drawing marks. It omits pen-up travel geometry and
the former colored position cross. Travel still contributes to playback time
and progress but does not appear as a visible path.

`GCodeMotionReader` inverse-projects each machine X/Y/A endpoint into the
bed/paper frame. Playback draws the resulting nominal bed coordinates, so
rotating-bed moves appear as an upright printable image rather than a rotating
machine-space trace. The shared 18.1-inch bed and 14.5-inch draw-area guides
remain centered on the paper/bed origin. This is a Convert-preview-only visual
contract: the surrounding WPF theme and CMYK's color/ink simulation are
unchanged, and emitted G-code is untouched.

Playback defaults to the profile's `Preview.PlaybackSpeedMmPerSecond`. Its
estimated machine duration remains a separate displayed value.

The shared renderer also owns the temporal coverage accumulator. Static scenes
converge over 16 stratified subpixel samples; camera movement or active
playback resets accumulation and presents the latest opaque sample until the
view settles.

## Safety and ownership

- Playback requires a successfully generated and readable G-code
  reconstruction. Preview-only G-code is temporary and removed before the
  playback is exposed.
- Preview-only motion does not set `HasPlannedJob`, populate `GcodePath`, or
  satisfy upload and Start gates. Saving requires the explicit **Plan
  G-code...** action and destination dialog.
- It has no controller, sender, upload, Start/Stop, jog, or macro interface.
- Park and macro commands are not treated as bed artwork motion.
- Physical execution still requires the sender and controller safety gates.

## Verification

- G-code readback reconstructs contour, pen, travel, and drawing events.
- Source SVG scenes map authored downward Y into the upright Y-up paper view.
- Playback geometry uses each event's inverse-projected bed endpoint instead of
  machine X/Y, remains white/black, and contains only pen-down draw paths.
- Regression tests reject travel paths and playback-head markers and check the
  white scene background.
- Rotating moves retain their emitted feed and bed angle through readback.
- Compensated playback uses the saved machine X/Y path; the reconstructed bed
  point remains a nominal inverse projection when a correction field was
  applied.
- Native plan and readback agree on contour count and draw/travel length within
  `0.001 mm`.
- Playback advances, completes, reports position, and builds completed/pending
  scene geometry.
- `MotionPreviewPlannerTests` verifies temporary G-code readback, motion
  reconstruction, path redaction, and directory removal.
- Workflow tests verify Preview and cancel commands do not create a Planned job
  or G-code path and that successful preview enters the Preview stage.
- The rebuilt host previewed `plotropolis-1908.svg` through the Python fallback:
  27,056 lines reconstructed as 2,192 contours, temp path redacted, playback
  advanced from X/Y/A zero, and upload remained locked with no Planned job.
- Playback scenes center both machine-reference circles on `(0, 0)` and use
  view bounds covering the full bed.
- ViewModel commands remain disabled without a parsed program.
- Existing WPF/OpenGL self-test remains valid; the renderer now replaces scene
  buffers without recompiling shader programs.
