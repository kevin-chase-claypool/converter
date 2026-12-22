# Converter V2 Planned-Motion Playback

## Status

Planned-motion playback is implemented from both direct native preview
programs and G-code readback. Normal single-artwork **Preview** plans a nominal
native `MotionProgram` in memory without writing or reading G-code; unsupported
profiles and Exact compensated preview use temporary-G-code readback that is
removed before playback. **Slice plate** keeps the exact readback G-code text
in memory for sending without retaining a file; optional **Export G-code...**
reads back a retained exact output. Playback is read-only and does not
represent live machine position.

## Data path

```text
Convert profile -> fitted nominal native preview -> MotionProgram
                                                        |
exact fallback -> temporary .gcode -> GCodeMotionReader +
                                                        v
Slice plate -> temporary/readback/remove -> G-code text in memory +
Export G-code -> saved .gcode -> GCodeMotionReader -> MotionPlayback
```

The fast profile converts Fill bed/Fit inside to explicit Manual scale using
the compensation- and pen-aware planning radius. It clears compensation and
pen-width stroke compensation for nominal display. `PlanPreviewAsync` skips
`NativeGCodeWriter` and returns the in-memory artifact; preview-only clipping
uses `CmykArtworkPlacement.ClipPolylinesToCircle`. A file path, content length,
modification time, and profile fingerprint key an in-memory cache for identical
repeat requests.

`MotionPreviewPlanner` remains the exact fallback. It and
`TransientGcodePlanner` share one temporary-output sequence: create a unique
directory, write executable G-code, read strict UTF-8 text into `MotionProgram`,
redact the temporary path, and delete the directory. Preview discards the
G-code text; Slice plate retains it in memory and unlocks upload while
`HasPlannedJob` and `GcodePath` stay false/empty. Only **Export G-code...**
records a retained Planned job and output path.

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

The native OpenGL scene keeps gantry guidance separate from artwork
`GpuScene.Paths`. Two translucent blue axis segments are stored in
`GpuScene.Overlays`, span far beyond the viewport, and intersect at
`MotionPlayback.CurrentBedPoint`. Playback interpolates that bed point with the
same fraction used for current X/Y/A and rebuilds the scene at the existing
30 fps timer cadence, so both native axes move with the planned pen point
without changing path counts, saved G-code, or the browser/phone WebGL
renderer.

Two display-only checkboxes control the Convert playback scene. **Show
drawing** defaults on and renders black pen-down artwork. **Show drawing path
(red, 50%)** defaults off and overlays the commanded machine X/Y pen-down draw
path in red with `0.5` alpha and commanded machine X/Y pen-up travel in light
blue `(0.15,0.55,1.0)` with `0.5` alpha. Black artwork uses inverse-projected
bed endpoints; red and blue use each Draw/Travel event's machine
`Start.X/Y/End.X/Y`, so x_theta and y_theta motion visibly includes the
rotating-bed X/Y trajectory.
`GpuPath.Opacity` is carried through the OpenGL vertex
attribute and standard alpha blending, so the red overlay is translucent over
white paper or black artwork. Changes rebuild only the current scene; they do
not plan, read back files, or change emitted commands. They can show or hide
travel as part of the path option; the position marker is never shown.

`GCodeMotionReader` inverse-projects each machine X/Y/A endpoint into the
bed/paper frame. Playback draws the resulting nominal bed coordinates, so
rotating-bed moves appear as an upright printable image rather than a rotating
machine-space trace. The shared 18.1-inch bed and 14.5-inch draw-area guides
remain centered on the paper/bed origin. This is a Convert-preview-only visual
contract: the surrounding WPF theme and CMYK's color/ink simulation are
unchanged, and emitted G-code is untouched.

Playback defaults to the profile's `Preview.PlaybackSpeedMmPerSecond` and does
not represent print time.

`ProgramTimeEstimator` restores V1's projected print-time display. For the
current `MotionProgram` it sums Draw and Travel `DurationMilliseconds`, scales
only that modeled motion by `PlannerPreviewSettings.MotionEstimateScale`
(default `75.05/160.58 = 0.467368...`), then adds configured pen dwells
unscaled. Native pen events retain recorded dwells; G-code readback has
zero-duration pen markers and substitutes configured first-down, normal-down,
and up dwells. Motion Review shows projected total plus model total, motion
scale, draw, travel, and pen breakdown. It is a projection for the reviewed
program, not playback timing or measured completion. Fast nominal and exact
programs can project different times when their geometry/contour counts
differ.

The shared renderer also owns the temporal coverage accumulator. Static scenes
converge over 16 stratified subpixel samples; camera movement or active
playback resets accumulation and presents the latest opaque sample until the
view settles.

## Safety and ownership

- Playback requires a successfully generated and readable G-code
  reconstruction. Preview-only and exact fallback G-code is removed before
  playback is exposed; Slice plate removes the backend output and retains only
  the returned in-memory text.
- Preview-only motion does not set `HasPlannedJob`, populate `GcodePath`, or
  satisfy upload and Start gates. Slice plate satisfies upload only while its
  settings fingerprint remains current and still does not claim a saved file;
  Start retains all sender safety gates. Saving requires the explicit
  **Export G-code...** action and destination dialog.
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
  reconstruction, path redaction, and directory removal for both preview and
  the in-memory slice.
- Workflow tests verify Preview and cancel commands do not create a Planned job
  or G-code path and that successful preview enters the Preview stage. Sender
  tests verify a current slice unlocks upload without a path and a settings
  change or stale completion does not.
- The rebuilt host previewed `plotropolis-1908.svg` through the Python fallback:
  27,056 lines reconstructed as 2,192 contours, temp path redacted, playback
  advanced from X/Y/A zero, and upload remained locked with no Planned job.
- Playback scenes center both machine-reference circles on `(0, 0)` and use
  view bounds covering the full bed.
- ViewModel commands remain disabled without a parsed program.
- Existing WPF/OpenGL self-test remains valid; the renderer now replaces scene
  buffers without recompiling shader programs.
