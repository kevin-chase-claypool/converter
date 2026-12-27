# Converter V2 Desktop Skeleton

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [V2 directory](../docs/GUIDE.md) · [Lab notes](../docs/BENCH.md)

[Build and test](#build-and-test) · [Run the preview](#run-the-preview) · [Typed settings and profiles](#typed-settings-and-profiles) · [Native CMYK separation](#native-cmyk-separation) · [Planned-motion playback](#planned-motion-playback) · [Current verification](#current-verification)

This directory contains the production C#/WPF Converter V2 workflow shell. It
organizes the operator sequence as OrcaSlicer does:

```text
Prepare -> Preview -> Device
```

Prepare and Preview share one GPU viewport. Device lazily opens the configured
HMI in WebView2. The first vertical slice still proves:

```text
SVG input -> typed geometry -> GPU-ready paths -> embedded OpenGL preview
                                                        |
                                                        +-> pan / cursor zoom
```

The Python/PySide6 converter remains the authoritative production planner in
this phase. The C# planner bridge can retain exact output in memory for a
no-save **Slice plate -> Send to printer / Send and print** flow, or write an
explicit optional export. The Device stage uses a typed, authenticated Pi
sender client. The desktop still has no controller connection, G-code streaming
transport, calibration execution, or motion authority.

The Windows Host embeds a custom multi-resolution icon from
`src/ConverterV2.Host/Assets/ConverterV2.AppIcon.ico`, with the matching
`ConverterV2.AppIcon.svg` as its editable source. The dark tile carries the cyan
rotating-bed ring, pale XY gantry cross, and orange pen point so the executable,
title bar, taskbar, and Alt-Tab entry share the plotter visual language.

## Project boundaries

| Project | Responsibility |
|---|---|
| `ConverterV2.Domain` | Typed line, cubic, quadratic, and arc segments; affine transforms; bounds; colors; SVG scene records |
| `ConverterV2.Camera.Abstractions` | Separate ESP32-P4 camera endpoint, status, source, capture, and preview contracts; no motion authority |
| `ConverterV2.Svg` | `Svg 3.4.8` adapter for files and shapes; transform/reference traversal; explicit unsupported-construct diagnostics |
| `ConverterV2.Workflow` | Prepare/Preview/Device stages, migration map, and Upload/Start Print gate |
| `migration/` | Machine-readable migration scope, parity profiles, generator inventory, and corpus scenarios |
| `ConverterV2.Planning` | `IPlannerBackend`, typed settings/profiles, plan records, and the authoritative Python process bridge |
| `ConverterV2.NativePlanning` | Capability-routed native geometry, fill, fixed/rTheta/tangent motion, bed compensation, and Python fallback |
| `ConverterV2.Sender.Core` | Sender state, job identity, controller-session contract, read-only settings parser, mock runtime controls, and lifecycle |
| `ConverterV2.Sender.Client` | Windows bearer client for settings/runtime reads, job-scoped feed/hold/pause-after-stroke/resume/stop, owner-lease package upload/preflight, diagnostics, and support bundle |
| `ConverterV2.Sender.Service` | Loopback-only supervisor host with real/mock controller session, phase telemetry, boundary pause, CMYK queue/pen-change mode, SSE/preview, storage integrity, diagnostics, and support bundle |
| `ConverterV2.Preview` | One-time path flattening into GPU buffers, OpenGL renderer, camera, projection, and offscreen readback |
| `ConverterV2.Host` | WPF workflow shell, planner command, WebView2 Device stage, viewport input, and render self-test |
| `ConverterV2.Telemetry` | Disconnected SignalR client boundary only |
| `ConverterV2.IoSender.Abstractions` | Placeholder status/session/job interfaces only |
| `ConverterV2.Tests` | xUnit v3 on Microsoft.Testing.Platform |
| `ConverterV2.TestSupport` | Loopback fake grblHAL controller and reusable integration-test fixtures |

`Domain` does not reference WPF, OpenTK, or the SVG library. The SVG adapter and
OpenGL preview meet only through domain scene records. Workflow and planning
contracts do not own controller or motion behavior. The Python converter is not
modified.

## Migration scope and parity corpus

Converter V2 completion now has an explicit scope and Python oracle:

- [`migration/scope.json`](migration/scope.json) defines 23 parity-required
  surfaces: core Convert, all 20 generator tabs, Kaleidoscope, and Maps.
- Plotterfun and Maps remain local embedded web assets behind the future
  WebView2 boundary rather than algorithm-by-algorithm C# rewrites.
- [`migration/parity-scenarios.json`](migration/parity-scenarios.json) defines
  core profiles, SVG scenarios, a four-channel shared-A set, and representative
  images.
- `tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json` records
  settings, source fingerprints, G-code digests and metrics, layer-set
  identities, generator metadata/source hashes, images, and web asset hashes.

Regenerate a reviewed baseline:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  .\tools\build_python_parity_baseline.py --write
```

Validate it without modifying files:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  .\tools\build_python_parity_baseline.py --check
```

The .NET suite also runs this check. Generator entries remain
`inventory-only` until each has parameterized output fixtures; inventory is not
feature parity.

## Typed settings and profiles

Converter V2 now owns the editable planning contract in C#:

- grouped artwork, geometry, fill, pen, motion, theta, machine, compensation,
  preview, and generator-recipe records;
- schema/version validation and safety checks before Python starts;
- deterministic profile save/load with generator recipes;
- a single flattening adapter at the Python process seam;
- profile id and planner-settings fingerprint in `PlanningResult`;
- registration requirements derived from bed motion rather than duplicated.

`Slice plate`, optional `Export G-code...`, and exact Python-fallback preview
send the typed production profile to:

```text
software/svg_to_gcode.pyw input.svg output.gcode --settings-file <temporary.json>
```

Python merges the validated settings over `default_settings()`, rejects unknown
or derived fields, runs the existing `validate_settings()`, and emits G-code.
The legacy two-argument converter CLI remains compatible.

The single-artwork **Preview only** action uses the same capability-routed
backend without asking for an output path or creating a saved Planned job.
`MotionPreviewPlanner` uses the shared transient planner to read generated
G-code back into the motion model and removes its unique OS-temporary directory
before returning. Fast nominal Preview normally avoids G-code entirely.

**Slice plate** uses `TransientGcodePlanner` with that same exact output path:
the backend receives an isolated temporary directory, strict UTF-8 executable
G-code and the shared motion program are read back, and the directory is
removed before the UI receives the result. `HasTransientSlice` unlocks the
ordinary sender gates, `GcodePath` and `HasPlannedJob` remain empty/false, and
the upload client hashes the in-memory G-code directly. **Export G-code...** is
the separate explicit save action and is the only single-artwork path that
creates a retained local `.gcode` file. The current slice is invalidated when
the source or settings fingerprint changes.

Prepare uses a left **Process settings** panel and a right **Feature settings**
panel. The right panel selects only the available Convert or CMYK feature and
owns its source artwork or image; the full migration catalog remains available
internally without appearing as UI entries. For Convert, the right panel also
owns the feature-generation controls:

- **Geometry (13 controls):** placement, fit, tolerance, stroke compensation,
  stroke expansion, wide-stroke fill, endpoint joining/intersection routing,
  and their tolerances;
- **Fill (21 controls):** fill source, pattern, spacing, angle, pattern-size
  controls, shade levels,
  gradient/tone controls, raster sampling, and pen-down fill bridging;

The left panel displays the active profile, settings fingerprint, planner
backend/authority summary, pen width, and process controls:

- draw/travel rates and contour order;
- bed motion, theta resolver/weight, maximum bed step, reversal parking, center
  hold, curve/smoothing controls, monotonic motion, and revolution wrapping;
- pen width, Z compatibility, cycle/up/down/first-down dwells, M3/M5 commands,
  GP27 handshake, and timeout recovery;
- bed diameter/margin, reach, paper preset, three-hole keepout, compensation
  JSON, machine park coordinates, and exact compensated preview;
- display-only playback speed and motion-estimate scale.

The same grouped editor is partitioned into the right Feature settings
(34 controls) and left Process settings (41 controls) without duplicating
state or validation. There are 75 controls total plus the dedicated pen-width
field.
Theta axis remains fixed to `A` in motor-shaft degrees. Valid edits rebuild the
typed profile and fingerprint immediately. Invalid edits display their
validation error and block Preview, Slice plate, and Export G-code until
corrected or reset.
Preview-only controls remain outside the planning fingerprint. **Reset Convert
settings** restores the production profile loaded at startup. Profile
save/load selection and per-artwork restoration remain separate migration
work.

### Interactive Prepare placement

Convert's Prepare viewport is a placement surface in the registered bed frame.
The gray 18.1-inch bed and green drawable circle stay centered on `(0,0)`.
Black source artwork is shown at the active fit and offset without clipping:
Fill bed and Fit inside use the same reach-, compensation-, and pen-aware
planning radius as the typed planner with the 98% auto-fit margin; Manual uses
the Scale field. This is a source-placement view, so it intentionally does not
apply fill generation, stroke expansion, or reach clipping yet.

Left-drag artwork in Prepare to move its center. The drag updates
`Artwork offset X mm` and `Y mm` atomically in the settings editor and rebuilds
the typed profile/fingerprint. Shift-drag pans the camera; the wheel zooms.
Artwork may extend beyond the green drawable circle while being positioned.
Press **Preview** to run the authoritative planner: portions outside the
planning envelope are clipped, and the Preview tab shows the resulting motion.
For example, moving `plotropolis-1908.svg` right/up in Prepare changed Preview
from 2,192 to 1,844 emitted contours as overflow was removed.

## Native Convert slice

The host now routes planning through:

```text
typed profile -> native capability -> native motion program + G-code
                       |
                       +-> unsupported -> Python fallback
```

The bounded `ConverterV2.NativePlanning` slice supports manual source-page
placement, fixed-bed XY output, optimized rTheta and tangent rotating-bed
output with rTheta, DP, or greedy resolvers, flattened outline paths, M3/M5 with
P115, duplicate removal, tolerance-bounded simplification, optional endpoint
joining, optional
intersection routing with graph retracing, nearest/reversed contour ordering,
closed-region line families, uniform Wave, and lattice fill, reach validation,
concentric/gyroid fill, progress, cancellation, raw spatial bed compensation,
synthetic terrain, rendered-tone `sine_gradient`, and the standard end park.

It emits one ordered `MotionProgram` consumed by the G-code writer; saved-G-code
readback reconstructs the same contract for planned-motion playback. P111/P100
registration execution is not inserted into artwork G-code; the native artifact
reports the registration plan derived from bed motion.

Native fill uses even-odd clipping so holes remain unfilled, supports `linear`,
`crosshatch`, `diagonal`, `diagonal_crosshatch`, `cubic`, and uniform `waves`,
plus `dots`, `circles`, `diamonds`, `hexagonal`, and `triangular` lattices, and
`concentric` and `gyroid`, and enforces spacing, scanline, Wave sample, mark,
row, ring, cell, level, tone sample, and segment limits. Synthetic terrain is
native. Rendered-tone sine gradients sample a bounded SVG/PNG/JPEG-style
darkness surface, apply the `0.04` ink floor, integrate local wave phase, and
optionally join rows without crossing blank paper. Other image-tone patterns,
multi-level shading, keep-down bridges, stroke-width geometry, shared
Z motion, and full theta-aware contour ordering use Python fallback.
Only an explicit capability rejection triggers fallback; native cancellation,
safety failures, and I/O errors remain terminal.
Rotating motion details are in
[`../docs/architecture/CONVERTER_V2_RTHETA_MOTION.md`](../docs/architecture/CONVERTER_V2_RTHETA_MOTION.md).
Native profile loading and correction behavior are in
[`../docs/architecture/CONVERTER_V2_BED_COMPENSATION.md`](../docs/architecture/CONVERTER_V2_BED_COMPENSATION.md).

## Native CMYK separation

`CmykImagePreparer` decodes common raster files, honors EXIF orientation,
converts embedded ICC profiles on opaque RGB images to sRGB, composites
transparency over paper white, fits or centrally crops to page millimetres,
resamples within a 4096-pixel/16.7-million-pixel native bound, and applies auto
levels, saturation, soft contrast, and brightness. It emits prepared RGB,
scene-depth samples, a final-adjusted white-paper mask (computed after auto
levels, sharpening, saturation, contrast, and brightness), and page geometry.
The white-paper luminance threshold is adjustable from `0.50` to `1.00` and
defaults to `0.98`; preview, export, and presets share that setting.
Prepared tone arrays retain source top-to-bottom row order. The shared
`CmykImageSampling` accessor maps those rows into the registered page frame,
where `+X` is right/east and `+Y` is up/north: source top rows therefore map
to high page Y for every native screen and G-code program. Registration names
follow the same convention: NW/NE are on the high-Y edge and SW/SE on the
low-Y edge.

`CmykArtworkPlacement` applies the workspace's paper-space placement to every
native screen. Fit inside preserves the full image inside the margins, Fill
centrally crops it to the margin aspect, and Manual scales the fitted screened
artwork around page center from 10% to 1000%. X/Y offsets are bounded to
`+/-1000 mm` and positive Y moves up the page. Transformed polylines are
clipped to a centered safe planning circle inside the 14.0-inch drawable guide;
registration crosses are appended afterward and remain fixed. Pen offsets
apply separately after placement. The workspace resolves the known legacy
360 mm production compensation path to the documented 368 mm profile for its
correction field, while the active machine reach is the `14.0 in` / `177.8 mm`
drawable radius. With the default `1.141625 mm` reserve and `0.95 mm` Tombow
pen, the shared preview/export clip is `176.183 mm`.
`ScreenSpacingMm` is divided by artwork scale before screening and the
resulting geometry is scaled again, so the configured **Screen pitch (paper
mm)** stays constant as the image enlarges. Effective path tolerance,
sharpening/k-only radii, and Wave row clearance are likewise compensated for
Manual scale so filter radii, pen width, and pen offsets keep their intended
physical meaning.

`CmykColorSeparator` ports the composite-aware multiply-ink solve used by CMYK
Photo. It accepts normalized RGB samples and returns float C/M/Y/K coverage
arrays. Nominal or custom process-ink transmittances, GCR, per-channel weights,
target-luminance gamma, total-ink limits, and coordinate-descent iteration
counts are configurable. `Composite` reconstructs RGB from the four plates for
fidelity checks.

Native arrays match Python `separate_cmyk_composite` within `2e-5` on the
current oracle combinations, and in-gamut patch recomposition stays within
`0.03` mean RGB error. An exact-size prepared image matches Python
`prepare_image_tones` RGB, depth, geometry, and channel arrays. Embedded RGB
ICC profiles convert to sRGB through a bounded native matrix/TRC path for
common profiles or a WIC `Rgba64` fallback; Display P3-style results match
Python LittleCMS within two 8-bit levels. Native luminance sharpening and
k-only neutral-shadow cleanup match Python within `5e-5`. See
[`../docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`](../docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md).

`CmykRectilinearScreen` now produces one channel's page-space marks with
nearest-pixel tone sampling, an adaptive light-tone pitch, a `0.06` ink floor,
minimum run length, and blank-safe serpentine chaining. Native marks match
Python `screen_channel(style="rectilinear")` point-for-point at 8-decimal
coordinate precision.

`CmykLineScreen` adds `lines` and `crosshatch` over the same native row-run
engine. Lines use adaptive pitch with light stretch 2 and no connectors.
Crosshatch uses `max(1, levels - 1)` families, two-pitch connectors, and a 15%
pen-cycle savings gate. Separate row runs are emitted serpentine—left-to-right
for one row and right-to-left for the next—so pen-up returns stay local. Both
match Python `screen_channel` point-for-point.

`CmykHalftoneScreen` adds fixed-pitch variable-radius dots with maximum-mark
pitch inflation, hollow circles, solid two-turn spirals, dot scaling, and
deterministic one-to-three-pass overdraw. Its mark geometry matches Python.

`CmykFieldContourScreen` adds `gyroid` and tonal `contours` through one
calibrated field-contour engine. Contours use tone elevation with
quarter-spacing blur; gyroid uses a tone-modulated sinusoidal field. Both use
mean-gradient level calibration, canonical marching squares, half-spacing
density thinning, and exact segment stitching. Their mark geometry matches
Python `screen_channel` point-for-point.

`CmykStippleScreen` adds seeded `stipple` points and greedy `tsp` routing. Its
internal MT19937 stream matches Python `random.Random(integer)`; point,
attempt, spacing, dot-radius, 8-step circle, overdraw, and nearest-neighbor
tie rules match Python `screen_channel` point-for-point.

`CmykWaveScreen` adds all five stored Wave styles: shared and per-row-tone
`waves_even`, fixed-baseline `waves_fixed`, density-gated `waves_fidelity`,
and opt-in legacy `waves`/`waves_zero`. It preserves smoothed tone and depth,
local phase and amplitude response, source-white gating, exact
shortest-segment clearance, and explicit per-row metadata. Marks match Python
`screen_channel` with identical topology and a maximum coordinate difference
below `1e-7 mm`. Emitted marks alternate row direction in a serpentine sweep;
the `Rows` metadata and waveform points remain canonical left-to-right.

`CmykWaveColorScreen` adds the native-only `waves_color` sine screen used by
the desktop workspace's **Wave - equidistant color match** default. It inverts
measured ink-coverage curves over pen/pitch and amplitude ratios to select
local angular frequency. Row geometry is strictly fixed: every channel gets
one constant envelope computed from its overall mean tone and capped by the
clearance budget `(pitch - clearance) * 0.48` (`1.44 mm` at the `4 mm`,
`0.95 mm`-pen default). Tone changes only frequency, never amplitude,
centerline, or row membership. There is no tone-driven row-membership gating.
Traversal alternates row direction; the next row starts at the previous row's
ending side after a local Y/pen-up step rather than returning across the page.
All four channels use one fixed lattice at the configured paper pitch: every
`4 mm` band at the default. The former cyan `8 mm` two-band lattice was removed
after color-reproduction testing showed it limited cyan and prevented a more
balanced mix from matching the source. Row normals include `1.4x` channel and
`0.55x` scene-luminance detail probes at the baseline and both
`0.32 * rowSpacing` offsets, normalized from geometry pixels independent of
mask/clipping.
Points emit only where that channel's raw separated coverage at the baseline
or a band probe is at least the `0.06` ink floor and lies inside non-white
artwork/planning clipping. This skips colors unnecessary for local
subtractive mixing and may split a fixed row into segments.
Phase integrates from one global local-frame origin across all samples; white,
clip, or channel-necessity breaks suppress points but never restart or scale phase. All
rows share one seeded, smoothly frequency-modulated carrier. Frequency
sampling stays at six points per shortest cycle. The default Tombow paper
pitch is `4 mm`, the accepted production minimum for this recipe; `3 mm`
remains rejected and `5-8 mm` remain available for lighter output. The
`waves_color` initial bed tilts are C45/M67.5/Y22.5/K0. Its paper screen
angles use the machine-Y complements C45/M22.5/Y67.5/K90 so that after the
one-time tilt the rows travel along machine Y and X carries sinusoid
amplitude. Other Wave angle maps and Python-compatible Wave modes remain
unchanged.

`CmykFixedAngleGCodeGenerator` converts four rectilinear, lines, crosshatch,
halftone, gyroid, contour, stipple, TSP, or Wave screens into an
audit-compatible fixed-angle set. It applies absolute pen offsets, shared
corner crosses, page-frame recentering, C22.5/M67.5/Y0/K45 initial-tilt
defaults for ordinary screens, and C45/M67.5/Y22.5/K0 for production Wave
screens, raw compensation or per-channel row-locked Wave compensation, M3/M5,
and end park. Every program first
commands the shared G54 origin `G1 X0 Y0 A0`, performs at most one initial A
tilt at X0,Y0, and emits only X/Y for all later travel, drawing, and park
motion. Wave row-locked projections convert corrections to bed coordinates,
average the full row-common bed vector across the perpendicular at each
along-row position, reconstruct that vector back to bed coordinates after
along-row interpolation, and remove the common XY translation. P100 remains
the registration center owner while all parallel rows receive the same
row-common displacement.
Registration fiducials default on and can be disabled; without them the set is
still identity/motion audited but registration is explicitly unverified.
The resulting programs pass native identity/registration audit,
publish through `CmykSetPublisher`, and pass the strict saved-G-code motion
guard. See
[`../docs/architecture/CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md`](../docs/architecture/CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md).

`CmykSharedAGCodeGenerator` adds native ordinary-screen shared rotating-A
sets as a low-level parity API; the CMYK workspace does not expose or route
to it.
`CmykSharedThetaScheduleBuilder` selects one longest-scanline-guided trajectory
across all four screened channels and matches Python fingerprints for rTheta,
DP, greedy, tangent, and fixed guide modes. Every mark samples the schedule by
paper X before its channel rotation and raw or row-locked compensation map.
`RThetaMotionSolver` applies prescribed theta values with polar,
compensation-variation, and schedule-step subdivision. All four programs share
one `shared-a-*` identity, registration audit, and publisher path; publication
can record exact trajectory evidence. Production Wave styles remain fixed-angle.
See
[`../docs/architecture/CONVERTER_V2_CMYK_SHARED_A_GCODE.md`](../docs/architecture/CONVERTER_V2_CMYK_SHARED_A_GCODE.md).

## Native CMYK set release

`CmykSetAuditor` requires exactly four C/M/Y/K G-code programs with one G54
frame, reach envelope, compensation identity, final scale, and A schedule.
`CmykRegistrationMarkParser` recovers registration crosses from final emitted
geometry and can invert raw or row-locked compensation. The audit rejects
missing or non-collinear marks, configured pen-offset mismatches, translation,
rotation, scale, RMS above `0.05 mm`, or maximum residual above `0.10 mm`.

`CmykSetPublisher` stages and flushes all programs plus `<stem>-set.json`, moves
the prior set into backups, installs the new files, and restores the complete
prior set on commit failure. An incomplete rollback preserves the backup
directory and throws an aggregate error rather than deleting recovery data.
This is software registration only; P100 remains the physical registration
owner and a four-pen paper overlay is still required. See
[`../docs/architecture/CONVERTER_V2_CMYK_SET_PUBLICATION.md`](../docs/architecture/CONVERTER_V2_CMYK_SET_PUBLICATION.md).

## Planned-motion playback

The normal single-artwork **Preview** uses a V1-style fast nominal path. The
host converts Fill bed/Fit inside into an explicit fitted manual placement and
asks `NativePlannerBackend.PlanPreviewAsync` for an in-memory `MotionProgram`.
It omits bed compensation, pen-width geometry compensation, G-code writing, and
G-code readback. The native preview clips over-range polylines to the preview
planning circle. Planning runs off the WPF dispatcher, so progress updates and
**Cancel preview** remain responsive. The parsed SVG scene is cached by path,
file length, and last-write time for reuse across setting changes. Identical
unchanged Preview requests reuse the in-memory result.
Unsupported native profiles, source-paper/frame modes, row-locked compensation,
and **Exact compensated preview (slow)** route to `MotionPreviewPlanner`, which
generates temporary executable G-code, reads it back, and removes it.
**Slice plate** uses the same exact backend output through
`TransientGcodePlanner`; it keeps strict UTF-8 G-code and the motion program in
memory after removing the temporary directory. **Export G-code...** uses the
authoritative retained-output path and is the only single-artwork action that
creates a local output file.

Native geometry acceleration is output-preserving. Endpoint joining indexes
open-contour endpoints in a tolerance-sized grid while evaluating candidates in
their original ascending index order. Intersection routing sweeps segments by
minimum X and sends only AABB-overlapping candidates to the same exact
parametric test with the lower original segment index first. Connected
components are collected through adjacency traversal and sorted back to edge
index order before the same T-join and Euler walk. On `plotropolis-1908 (2).svg`
with Join + Route enabled, the full 97,348-event traversal digest is unchanged
while live Release Preview time dropped from `15.66 s` to `1.73 s`.

The Preview stage can play, pause, restart, and display current X/Y/A,
progress, active strategy, and current command. Its single-pen viewport is a
white paper surface with black drawing marks. Source and generated views are
upright in the page/bed frame. Pen-up travel paths and the playback position
marker are not drawn. The native OpenGL playback scene adds two full-viewport
translucent gantry axes as a separate overlay: horizontal at the interpolated
playback bed-point Y and vertical at its X. They intersect at the pen point,
track every 33 ms playback update, and do not alter artwork path counts or
output. The fast path is explicitly nominal and may differ from
exact executable G-code in compensation-adjusted geometry and contour density.

Motion Review has two independent visibility checkboxes. **Show drawing** is on
by default and controls the black pen-down artwork. **Show paths (red draw,
blue pen-up)** is off by default and overlays commanded machine X/Y paths: translucent
red for pen-down drawing and light blue for pen-up travel, including the
Xθ/Yθ rotating-bed trajectory. With the bed stationary draw paths coincide
with the upright drawing; with the bed rotating red/blue machine geometry
intentionally differs from the black bed-frame artwork. Toggles rebuild only
the display scene; they do not replan or alter G-code. The position marker
remains hidden.

Motion Review also restores V1's calibrated projected print time. It sums
modeled Draw/Travel event durations, multiplies that motion total by
`Preview.MotionEstimateScale`, then adds configured pen-down/up dwells without
scaling them. The card prominently shows the projected total and a smaller
breakdown of model total, motion scale, draw, travel, and pen dwells. This is a
projection for the currently reviewed program: fast nominal preview uses its
native approximation, while exact Preview/Plan playback uses the reconstructed
exact program. It is neither playback duration nor controller-measured
completion time.

The right-hand **Plan Status** card formats `PlanningResult` into a bounded
scrollable two-column label/value table instead of one wrapped paragraph.
The first two rows report actual emitted M3 and M5 command counts derived from
`MotionProgram` pen-down/pen-up events. Rows then cover result, backend,
preview/save mode, elapsed/cache state, G-code line/size/file metadata, motion
mode, contours, points, draw/travel length, simplified/joined/routed/reversed
counts, and hatch segments/length. Cached preview repeats explicitly show
`0.00 s (cached)` and a cache-hit row.
Unrecognized planner output remains available in a wrapped `Planner output`
row, and `PlanSummary` is retained for other status consumers.

Playback speed comes from the typed profile and does not alter G-code. The
preview has no sender, controller, WebView, file-upload, or motion authority.
`GCodeMotionReader` excludes `G53` park and controller macro execution from bed
motion.

The OpenGL renderer swaps scene buffers for playback while retaining its
compiled shaders and GPU context. Static frames accumulate 64 `8 x 8`
rotated-grid subpixel samples in an `RGBA16F` target so narrow high-frequency
ribbons retain their color coverage at fit zoom. Projection or scene changes
reset accumulation and display the newest opaque sample until convergence.

## ioSender fork staging

The stable upstream ioSender `2.0.48` source is pinned at
[`forks/ioSender`](forks/ioSender/FORK.md). It is a byte-identical source
snapshot at commit `288736578c8deed6301b650b1fcec78d98257dd5`, retained for a
scoped .NET 10 migration of sender/job/status/transport behavior.

The fork is intentionally outside `ConverterV2.slnx`. Upstream targets .NET
Framework 4.6.2 and expects several sibling binaries that are not present.
Staging it does not enable Device upload or Start Print. See `ADR-021` for the
ownership, dependency, license, and safe migration boundary.

## Pi sender service staging

[`src/ConverterV2.Sender.Service`](src/ConverterV2.Sender.Service/README.md)
is a runnable Linux-compatible ASP.NET Core service with a mock controller
transport. It exposes authenticated job upload and mock start/pause/resume/stop
operations while reporting:

```json
{
  "serviceMode": "mock",
  "hasHardwareAuthority": false
}
```

It includes a disabled-by-default, read-only grblHAL Telnet probe. When enabled,
the probe captures the banner, sends only the real-time status query `?`, and
reports state, alarm, machine position, freshness, and reconnect status. It
cannot stream G-code, issue macros, or change the HMI transport controls.

The core project now also contains an explicit opt-in
`GrblHalControllerTransport` for grblHAL Telnet. It owns one connection for
fresh status, `$$` settings, lockstep G-code line/`ok` streaming, and the
realtime feed/hold/resume/reset bytes. It is mutually exclusive with the
separate read-only probe and defaults disabled. The current Pi deployment still
uses the real transport on the isolated machine network with the bench-supported
`ZA` baseline and its authority, runtime, and commissioning gates explicitly
enabled. Real-transport selection also activates
`ControllerMachineSafetyStateSource`: exact `G65 P113` acknowledgement followed
by two fresh Idle reports records home, P100 registration, and pre-start
pen-clear; `G65 P116` additionally records optional full-retract/off-bed park.
Preflight does not require the optional park. It also requires a configured
matching `Sender:Safety:ActiveProfileId`, controller-bound evidence, a
verified immutable plan, and a non-probe `Pn:` set that exactly matches
`Sender:ControllerTransport:ExpectedAssertedInputPinFlags`. The setting
defaults empty; `ZA` is the bench-supported RP23U5XBB baseline. Probe `P` is
excluded because it asserts for both contact-ready and clear-ready toolhead
states. Any added or missing expected non-probe flag still blocks. Evidence
does not expire by elapsed time: stop/reset, fault, disconnect, transport
failure, or service restart clears it. A normal completed converter channel
retains established home/P100 registration and refreshes clear/park evidence
from its verified M2/P115/G53 completion, so Y → C → M → K needs one Home &
Register, not one per channel. A completed job containing a home/work-
coordinate mutation clears the retained evidence.

The real-transport commissioning routes are separately default-off and require
explicit hardware authority plus lease and confirmation headers. The real
transport now supplies M2/P115/Parked completion evidence to the supervisor;
failed startup leaves the service alive for monitor retry; an established poll
failure tears down the dead client, cancels the active stream, invalidates
evidence, and allows a fresh `ControllerProbeMonitor` connection without
auto-resume. Character-counting flow control remains open.

The controller session also exposes an authenticated read-only settings
snapshot and nonpersistent runtime controls. Feed override is adjustable only
while Running or Held; typed hold, pause-after-stroke, resume, and stop actions
resolve the active job
without requiring the owner lease. Capabilities separate controller
observation, runtime controls, persistent writes, and motion authority;
persistent `$` writes remain disabled.

`pause-after-stroke` is Sender-owned and is what every operator UI exposes as
its single **Pause** button. A running job whose stream contains `M5` followed
by `G65 P115 Q0/Q1` can arm it; the current stroke finishes and the stream gate
stops before the next command only after the acknowledged clear boundary.
Resume releases the same gate; Stop is the immediate controlled stop. The real transport also counts
Draw, Travel, Tool, Dwell, and Other commands and publishes remaining counts
plus exponentially weighted acknowledgement latency so phone, desktop, and
Converter ETA displays can blend phase-aware estimates with the calibrated
plan.

The service also exposes authenticated `/api/v1/events`, `/api/v1/monitor`, and
`/api/v1/jobs/{id}/preview.svg`. Event IDs combine a process stream ID with a
monotonic sequence. Each new connection receives the current full monitor
snapshot, so the HMI restores the latest active/latest job state after reconnect.

Authenticated diagnostics add `/api/v1/diagnostics`, `/api/v1/storage`,
`/api/v1/storage/integrity`, and `/api/v1/support-bundle`. Integrity inspection
is read-only; support ZIPs exclude bearer/lease tokens and raw G-code.

The atomic OTA installer under
[`deploy/rpi4`](deploy/rpi4/README.md) publishes a self-contained ARM64 bundle,
verifies its checksum on the Pi, switches a versioned release symlink, and rolls
back failed restarts or health checks. On 2026-12-12 the mock service was
installed under systemd on the Pi4, remained loopback-only, and left the
existing HMI service active.

```powershell
.\tools\deploy-rpi4-sender.ps1 -RemoteHost rpi4-hmi.local -User rpi
```

The current release keeps no serial-device access. Do not grant `dialout` or
enable controller transport until the safety acceptance in the deployment
guide passes.

The current API contract is documented in
[`../docs/integration/SENDER_SUPERVISOR_API.md`](../docs/integration/SENDER_SUPERVISOR_API.md).

## Windows sender client

`ConverterV2.Host` uses
[`src/ConverterV2.Sender.Client`](src/ConverterV2.Sender.Client/ConverterV2.Sender.Client.csproj)
for Device actions. Configure the Windows user environment:

```powershell
$env:CONVERTER_V2_SENDER_TOKEN = "<the Pi sender bearer token>"
$env:CONVERTER_V2_DEVICE_URL = "https://rpi4-hmi.tail9c7564.ts.net/desktop/"
$env:CONVERTER_V2_SENDER_URL = "https://rpi4-hmi.tail9c7564.ts.net:8443"
$env:CONVERTER_V2_SENDER_PROFILE_ID = "converter-v2-python-bridge"
```

Do not save the token in the repository. The configured URLs use the
tailnet-only Tailscale Serve routes; an SSH local forward remains a fallback.
See [`../docs/integration/TAILSCALE_ACCESS.md`](../docs/integration/TAILSCALE_ACCESS.md).

In a normal interactive launch, a configured token makes the Host authenticate
to the Pi sender automatically during window startup. The same read-only
status, controller-settings, and diagnostics requests as **Check sender** run
in the background; once the sender reports hardware authority, slicing can
enable the send actions without a separate Device click. **Check sender**
remains the retry action after a transient network or token failure. A missing
token stays locked, and render self-tests skip the startup request.

Convert and CMYK both show a persistent **PRINT ORDER** checklist between the
header and work area. It presents four numbered cards with live state, a
one-line Next instruction, and the next action button. Convert uses:

1. **Slice** -> **Slice plate**;
2. **Connect sender** -> **Check sender**;
3. **Home + register** -> **Home & Register** (includes M5 pen-clear);
4. **Print** -> **Send & print**.

CMYK uses the same sequence for its audited package:

1. **Generate CMYK** -> audited Y → C → M → K package and manifest;
2. **Connect sender** -> **Check sender**;
3. **Home + register** -> **Home & Register** (includes M5 pen-clear);
4. **Print** -> **Send to printer / Send & print**.

Completed steps turn green, the current step is outlined in cyan, waiting or
blocked steps retain their reason, and Home & Register remains confirmed
without a wall-clock countdown until Sender reports invalidation or restart.
**Home & Register** uses an
inline two-click confirmation: the first click turns that card amber, changes
its button to **Confirm Home & Register**, and starts a twelve-second window;
only the second click sends. While the guarded request runs, the card is cyan
and reads **Running...**. Home & Register alone satisfies the required
home/registration/pen-clear evidence, so a completed Device action can turn
that card green without a separate Pen Up & Park step. **Pen Up & Park**
remains available in Device as an optional P115-confirmed GP2 full retract and
off-bed park. The checklist buttons call the same guarded routes as Device;
they do not add a second controller path. **Send and print** stays disabled
until the current slice, sender authority, and fresh home/registration/pen-clear
evidence or a current Ready Preflight are present. Checklist buttons share one
explicit dark control template across enabled, hover, pressed, and disabled
states, so a disabled **Send & print** stays muted slate rather than reverting
to WPF's light system chrome.

While authenticated, the Host also polls the read-only Sender monitor every
1.5 seconds for `controllerProbe.commissioningEvidence`. A fresh P113 timestamp
updates Home + register and its included pen-clear state even when the macro
was run from Converter's embedded Device console, phone HMI, or another
authorized client. Expired or invalidated evidence turns the card off again.
The same poll maps Sender `controllerProbe.activeOperation` for P113/P116 so a
macro started from another operator surface displays the top card's
**Running...** state before its acknowledged evidence turns it green.

The client:

- checks `/api/v1/status`;
- lists persisted jobs;
- consumes optional controller `WCO` / `WPos`, live A-axis, command progress,
  and A-aware preview metadata so the HMI can animate the rotating-bed plasma
  view without a second controller connection;
- claims/renews one owner lease;
- accepts strict UTF-8 G-code either from a retained planned file or directly
  from the active in-memory slice, and computes its SHA-256;
- uploads with exact profile and idempotency identity;
- carries the calibrated Motion Review projected duration from **Preview** or
  **Slice plate** as `estimatedDurationSeconds` / `X-Estimated-Duration-Seconds`
  so Sender and HMI **Estimated** stay populated for new single-G-code jobs;
- validates the stored program;
- evaluates Preflight and surfaces `reasons`.
- reads controller identity/settings and current runtime capabilities;
- changes feed override and requests active-job hold, P115-boundary
  pause-after-stroke, resume, and stop without taking the owner lease.

The persistent upper-right send menu is an Orca-style split action with **Send
to printer** and **Send and print**. Results left from the other preparation
workflow cannot activate either action. Device retains sender setup,
diagnostics, controller status, and the single **Operator Deck** whose
Start/Resume action covers an already uploaded Ready job without duplicating
the send menu.

For **Convert**, **Slice plate** first creates a current in-memory exact output
without a save dialog. Send to printer then becomes available with an
authenticated sender and matching profile; it uploads that text directly,
validates it, and attempts non-motion Preflight. Send and print requires
`hasHardwareAuthority=true` plus current commissioning/Preflight readiness and
performs a new upload → validate → fresh preflight → start sequence without
reusing older Start safety evidence. Changing the source or settings
fingerprint invalidates the slice before either send action.

Retrying the same content is state-aware. Upload deduplication may return the
existing `Validated` or `Ready` job instead of creating another copy.
**Send to printer** accepts an already validated/ready identity without calling
`Validate` again, and **Send and print** resumes an existing `Validated` job by
running a fresh Preflight or starts an existing `Ready` job whose Start still
rechecks fresh Pi safety evidence. It never attempts the invalid
`Validated -> Validate` transition reported after an earlier blocked print.

For **CMYK**, the client verifies the passed audited manifest and four hashes,
then sends one package request. Send to printer creates the four immutable jobs
and queues them without motion. Send and print additionally calls the leased
`POST /api/v1/work-queue/packages/{packageId}/print` route. The sender
validates/preflights/starts Y and advances C → M → K only after verified
controller completion and a fresh safety check for each next channel. Safety,
Start, Stop, or Fault terminates automatic continuation; restart never resumes
it from stale evidence. The work queue exposes queued packages plus persisted
last-10 history through the monitor stream and `/api/v1/work-queue`. The phone
touch HMI and `/desktop/` console expose a
confirmation-protected **Start package print** / **Resume package print**
action for the FIFO-head package through the fixed owner-leased HMI proxy;
later packages show a disabled FIFO wait, and an active job keeps the action
locked. Windows Device exposes the same package/pen-change action in a
conditional **Print Packages** sidebar card while its embedded HMI remains
monitor-only. Each channel program still ends with M5 clear, optional commissioned
full retract, measured G53 park, and M2 before the Sender starts the next
channel from G54 center; no intermediate P113 is required. The Sender remains
the sole channel-sequence authority. The mock
sender has no hardware authority or completion source, so Send and print is
disabled there and Send to printer remains usable. Converter's upload-print
split action also requires fresh Home & Register evidence before enabling
Send and print; upload-only Send to printer needs only the generated manifest
and authenticated Sender.

The Device CMYK panel's **Pause for pen change between Y → C → M → K** checkbox
defaults on and uploads `penChangeMode: Manual`. In that mode each verified
channel clears and parks, process-local continuation is disarmed, and Sender
reports `AwaitingPenChange` with one next channel. Phone, desktop, and embedded
Converter cards then display **Confirm pen change · Start C/M/K** and name only
Cyan after Y, Magenta after C, or Black after M. Confirming retains the
established registration and starts only that channel. Clearing the checkbox
uploads `Automatic` mode for the prior unattended continuation behavior.
Queue cards also show whole-package motion remaining from live phase ETA,
stored planned duration, or the measured completed-channel rate; manual
pen-change waits are excluded.

The Device sidebar can refresh diagnostics, inspect job identity, and save a
redacted support bundle. Sender token rotation is a root maintenance command
with Idle/no-active-job checks, sender/HMI health verification, and rollback:

```powershell
.\tools\rotate-rpi4-sender-token.ps1 `
  -RemoteHost 192.168.7.188 `
  -User rpi `
  -IdentityFile <ssh-key>
```

The Device sidebar places the **Operator Deck** first, followed by the
conditional package card, sender diagnostics, and grouped read-only controller
settings. The deck shows feed override; a combined Start/Resume primary
action; Pause; Stop; a plain reason beneath every disabled control; and a
**Next action** line. **Pause** waits for the next acknowledged P115 pen-clear
while Resume continues from that boundary; Stop is immediate. The embedded
HMI is opened with `embed=monitor`, hiding its navigation and action controls
and showing live status, preview, progress, battery, and current print only.
Persistent controller-setting writes remain desktop-only future work.

Home & Register remains in the top checklist. Device **Service Actions** exposes
both guarded macros side by side in one card: **Home & Register (G65 P113)** and
the optional, explicitly confirmed **Pen Up & Park (G65 P116)**. Both buttons
bind the same Main ViewModel commands as the checklist, share one
confirmation state, use the Sender owner lease, and refresh controller status
afterward. Because restart clears volatile safety evidence, the normal operator
sequence is Home & Register → Send and print. Pen Up & Park is optional
full-retract/off-bed service. The Client uses a 12-minute commissioning request
timeout while other requests keep their normal 20-second bound. During that
wait the Sender tolerates realtime-status gaps up to 30 seconds per read and
keeps the same controller connection, so homing/indexing stages cannot let
the normal one-second poll timeout reconnect and interrupt the macro. The 1.5-second
Sender monitor updates the Host's controller state, authority, commissioning
capability, connection text and runtime controls, so the Device macro gate
unlocks automatically when the controller returns to Idle without requiring a
manual **Check sender** click. Periodic monitor updates do not clear an armed
confirmation.

## Build and test

Use the user-local .NET 10 SDK explicitly:

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
& $dotnet restore .\ConverterV2.slnx --locked-mode
& $dotnet build .\ConverterV2.slnx --no-restore -c Debug
& $dotnet test --solution .\ConverterV2.slnx --no-build -c Debug
```

Run these commands from this `v2` directory so `global.json` selects the
Microsoft.Testing.Platform runner.

`global.json` pins SDK `10.0.405` and selects Microsoft.Testing.Platform.
`Directory.Packages.props` owns all package versions. Restore writes and
honors a package lock file for every project.

## Run the preview

```powershell
& .\src\ConverterV2.Host\bin\Debug\net10.0-windows\ConverterV2.Host.exe
```

The default fixture is `sample.svg`. **Open SVG...** loads another file. Drag
to pan and roll the wheel over the cursor to zoom. Both gestures update the
projection uniform; they do not rebuild or re-upload the path buffers.

The viewport overlays a gray 18.1-inch (`459.74 mm`) bed boundary and a green
14.0-inch (`355.6 mm`) draw-area boundary, with a legend at lower left. Initial
fit includes the full bed circle. Source and CMYK scenes center the guides on
their content frame; planned-motion playback centers them on machine origin.
Guide paths are renderer overlays and are not counted as artwork paths.
The native window title bar uses DWM dark caption theming to match the app
header: `#0B1520` background, `#EAF2F8` title text, and a `#253B4D` border.
Windows versions without exact caption-colour attributes retain immersive dark
mode.

### Prepare

Prepare shows Process settings on the left, the shared GPU viewport in the
center, and Feature settings on the right. The upper-right header replaces the
earlier planner-status block with split action menus: **Slice plate / Preview
only** and **Send to printer / Send and print**. Slice plate and Preview only
use the active Convert or CMYK feature; the send actions retain the existing
workflow and motion-authority gates. Slice, Preview, and optional Export run
through `HybridPlannerBackend`:

```text
supported profile -> native planner -----------------------+
unsupported profile -> Python 3.13 bridge -> G-code output -+
                                                            |
                         Preview only: temporary -> readback -> remove
                         Slice plate:  temporary -> readback/remove
                                       -> executable text retained in memory
                         Export:       selected .gcode path -> retained
```

Python remains the fallback and behavioral oracle while native coverage grows.
The V2 production profile defaults to a `0.15 mm` non-CMYK pen and
`1000/3000 mm/min` draw/travel rates (and `1000 mm/min` theta tangential
speed). **Pen width (mm)** is editable; valid changes rebuild the typed profile
and fingerprint used by either backend.

### CMYK

Select **CMYK** from the **Feature settings** selector in **Prepare** to use
the native four-plate desktop export. The top workflow bar remains **Prepare**,
**Preview**, and **Device**; Convert and CMYK are selected as tools inside
Prepare. Choosing **Preview only** or the top **Preview** tab enters the
Preview stage while retaining the CMYK process/feature sidebars and the live
screened GPU view. Choose one raster image, review the four-ink screen preview
or switch back to
the source raster, toggle individual inks, and select one of eleven production
screen styles plus the page, margin, spacing, pen, resolution, and seed
controls. CMYK always uses fixed cumulative parked-angle motion. Production
Wave styles default to row-locked compensation; ordinary patterns use the raw
field. The editable CMYK pen width defaults to `0.95 mm` for the
Tombow watercolor pen set. Context-specific advanced controls expose
crosshatch levels, dot/Wave scale, solid halftone dots, overdraw, maximum
marks, field cells, Wave carrier/period/variation/depth/fidelity density, and
Wave path tolerance. The default `Wave - equidistant color match` screen uses
coverage-calibrated continuous sine tracks with strictly fixed envelopes and
fixed per-channel lattices. Tone drives frequency only; rows are never
deepened, flattened, moved at the lattice level, or phase-reset by image tone
or masking. Each channel emits points only where its separated coverage clears
the `0.06` necessity floor, so unneeded inks do not overprint clean regions.
`Ink density gain (%)` scales that frequency response.
**Screen pitch (paper mm)** defaults to `4` for the `0.95 mm` Tombow pen;
C/M/Y/K all use the same fixed `4 mm` band lattice.
**Wave - equidistant rows**, **Wave - fixed baselines**, and
**Wave - fidelity density** remain available for the Python-compatible Wave
geometry. **Stipple dots** is deliberately not exposed in the CMYK workspace
because discrete dot screens are unsuitable for the XY-theta plotter;
**Single-line TSP** remains available. The native parity implementation of
stipple remains in `NativePlanning` but workspace presets and export reject it.
**Artwork placement** exposes **Fit inside page**, **Fill page (center crop)**,
or **Manual scale**, with 10-1000% scale and bounded X/Y placement offsets.
The scale field is enabled only for Manual mode. Fit inside is the default and
retains the full image; Fill crops the source centrally to the margin aspect;
Manual scales the screened artwork around page center. Positive Y moves down
the page. Scaling or moving beyond the original PNG/page box continues across
the white drawable paper disc and is clipped at the safe planning circle just
inside the green 14.0-inch drawable guide. Screen pitch is paper-space and
remains constant under scaling. Placement changes artwork only, not
registration crosses or pen offsets, and the same transform feeds the GPU
preview and both native G-code generators.
The image-preparation expander also exposes auto levels, percentile clip,
saturation, contrast, brightness, GCR, ink gamma, C/M/Y/K weights, total ink
limit, and separation solver iterations. Optional **Sharpen luminance (unsharp
mask)** controls amount and radius before separation, and **Use black-only
neutral shadows** moves dark locally neutral CMY overlap into K after
separation using shadow-start and color-tolerance gates over half the
configured pen width. Both filters default off. All eleven production screen
styles force fixed-angle motion: one common `X0 Y0 A0` start, one cumulative
initial A tilt (`C45 / M67.5 / Y22.5 / K0`; Black has no tilt), then X/Y-only
travel and drawing. Wave styles default to row-locked compensation so the
fixed tilt keeps machine X as amplitude and machine Y as row travel while
compensation cannot translate each parked color independently. **Corner
registration fiducials (all inks)** starts unchecked; checking it includes the
four corner crosses in preview and output and restores the registration gate.
Leaving it unchecked removes those crosses and records registration as
`not_evaluated` rather than claiming it passed.

**Load ink profile...** accepts the Converter V1 `cmyk-ink-profile` JSON
written by `tools/cmyk_calibrate.py`. Present C/M/Y/K RGB transmittances
override nominal process values for separation and subtractive preview;
missing channels keep nominal values. **Use nominal inks** clears the profile.
The selected profile is embedded in saved presets and recorded in the
published set manifest.

A second expander exposes paper-space X/Y pen offsets for C/M/Y/K. The same
corrections translate preview marks and registration crosses and are written
into fixed-angle registration evidence.

**Import measured offsets...** loads a strict versioned
`*.cmyk-alignment.json` document containing X/Y landing displacements relative
to yellow or legacy cyan. Schema version `1` requires `name`,
`referenceChannel` set to `"yellow"` or `"cyan"`, and
`measuredDisplacementsMm` with `cyan`, `magenta`, `yellow`, and `black`
entries; every entry requires `xmm` and `ymm`. The selected reference must be
`0,0 mm`. An A0 measurement is a machine-frame tip displacement `D`; for each
non-reference ink at fixed bed angle `theta`, import applies the paper-frame
correction `O = -R(-theta) D` using C45 / M67.5 / Y22.5 / K0. Yellow is the
production reference for Yellow -> Cyan -> Magenta -> Black, so cyan can be
nonzero and legacy cyan-reference files still work.

The row-locked projection regressions use corrected fixture fingerprints
`1e890401e81b` and `671267b0e6b1`. Production row-common maxima from profile
`745e3d264cc5` are C `0.695`, M `0.900`, Y `0.435`, and K `0.531 mm`.

**Save preset...** and **Load preset...** store the complete page, screen,
motion, image/separation, measured ink profile, and registration recipe as
strict versioned `*.cmyk-preset.json` files. Presets do not include the image,
and loading validates every nested value before replacing the current recipe
while keeping the selected image.

**Save defaults for this image** writes the same complete validated recipe to
an adjacent `<image filename>.cmyk-preset.json` sidecar. Choosing that image
again automatically applies the sidecar before building one fresh preview;
the workspace reports when the saved defaults were restored. A missing sidecar
keeps the current workspace behavior, while an invalid or unreadable sidecar
is reported without blocking image selection. The sidecar belongs to that exact
file path, so a moved or renamed copy needs its sidecar beside it. Converter V2
does not read or rewrite the Python converter's `.theta-layout.json`.

Preview geometry comes from the same native screen path and registration
crosses as export. Interactive work is bounded to 512 pixels, 5,000 screen
marks per ink, and `0.75 mm` minimum spacing; changes are debounced and stale
work is cancelled. Source/ink/motion view toggles reuse the cached scene
synchronously and do not replace a completed summary with a false building
status or enable Cancel preview when no work is running. **Subtractive ink
simulation** is enabled by default: it
draws white paper followed by C/M/Y/K triangle ribbons at physical pen width,
using nominal or measured process transmittances and multiply blending in plot
order. Turning it off restores opaque per-channel lines. **Red pen-motion
lines** is an optional overlay of visible screened pen-down draw segments and
is off by default. These preview toggles do not enter presets or change export.
Export uses the exact configured settings and remains authoritative.

**Generate CMYK set...** prepares tones, screens all four inks, plans motion,
runs the registration audit, and transactionally publishes four programs plus
`<stem>-set.json`. Generation runs off the UI thread and reports the common
A-schedule identity plus all output paths. While work is active the publication
card shows the current named stage and a monotonic progress bar, with a
**Cancel export** action. Cancellation stops before the atomic publication
commit and leaves existing output files unchanged. **Open output folder**
selects the manifest in Explorer. The stage has no upload or machine authority.

Opaque RGB images with embedded ICC profiles are converted automatically to
sRGB before tone preparation and separation; the preview status notes when a
profile converted. Alpha-bearing RGB images retain the legacy unmanaged
paper-composite branch. Native CMYK screens are emitted in the Y-up OpenGL
page frame, so the GPU preview passes marks, ink ribbons, registration
geometry, and optional motion lines through without a render-time vertical
flip. Preview and export therefore share one upright page orientation. The
live preview remains page-space screen guidance, not
saved-G-code playback or machine authority.

The upper-right **Preview** menu action is the shared preview entry point for
single-pen Convert and CMYK. For single-pen Convert, it plans with the current
settings into temporary storage, reads the result back, removes it, and opens
the Preview stage with playback controls; it does not prompt for or save a
`.gcode` file. For CMYK, Preview requests a fresh four-ink screen and remains a
live page-space preview. The shared preview box shows **Cancel preview** only
while preview work is active; it stops that work and is separate from **Cancel
export**. Cancelled work cannot publish stale scenes or G-code.

### Preview

Successful **Preview only**, **Slice plate**, or **Export G-code...** work
switches to Preview. Preview reports “Preview only; no G-code file was saved,”
slicing reports “Held in memory for sending; no G-code file was saved,” and
export reports the saved output path. All show line count, file size, elapsed
planner time, and the current motion-authority gate. Exact slices and exports
retain G-code-readback motion guards. Memory-only Preview does not satisfy the
upload gate; Slice plate or Export does, and Start still requires fresh sender
safety evidence. For CMYK, Preview keeps the screened four-ink GPU scene and
CMYK settings instead of the single-artwork Motion review panel, and never
publishes G-code.

### Device

Device lazily initializes `Microsoft.Web.WebView2` and loads the configurable
HMI URL. The default is:

```text
http://127.0.0.1:8766/
```

The browser-console URL defaults from `CONVERTER_V2_DEVICE_URL`. The local
fallback remains `http://127.0.0.1:8766/`. The URL can be changed at runtime or
launch:

```powershell
$host = ".\src\ConverterV2.Host\bin\Debug\net10.0-windows\ConverterV2.Host.exe"
& $host --device-url "https://rpi4-hmi.tail9c7564.ts.net/desktop/"
```

The webview is a Pi-owned operator surface. Host objects, web messages,
DevTools, default context menus, and pop-up windows are disabled; the adjacent
Converter V2 Device controls use the typed Windows sender client and do not
inject JavaScript or gain authority through the webview. Initialization and
**Open / reload webview** clear WebView2 disk/cache storage, and revisiting the
same URL invokes `CoreWebView2.Reload()` rather than reassigning an identical
`Source`. Static HMI assets are `no-store`, so the embedded view receives new
wheel/pinch preview code after an HMI OTA.

## Runtime render self-test

```powershell
$host = ".\src\ConverterV2.Host\bin\Debug\net10.0-windows\ConverterV2.Host.exe"
$fixture = ".\tests\ConverterV2.Tests\Fixtures\curve-roundness-test.svg"
& $host --fixture $fixture `
  --render-test ..\docs\research\assets\converter-v2-render-evidence.json
```

The process creates the WPF window and GL context, compiles shaders, renders
the scene, executes an offscreen triangle/readback probe, writes JSON evidence,
and exits nonzero on failure. A successful run reports GPU vendor, renderer,
OpenGL and GLSL versions, path/vertex counts, framebuffer status, RGBA, and GL
error.

## SVG and compatibility scope

Supported geometry includes path move/line/cubic/quadratic/arc/close commands,
lines, polylines, polygons, rectangles (including rounded corners), circles,
ellipses, cumulative transforms, and same-document `<use>` references.

Text, images, foreign objects, clipping, masks, filters, external uses, cyclic
uses, and non-color paint servers produce parser diagnostics. They are not
silently treated as equivalent plotted geometry.

The three checked fixtures are compared against the existing Python parser at
`0.05` tolerance with `flip_y=false`, fill off, stroke expansion off, and scale
`1.0`. Bounds use a `0.05` comparison tolerance. Regenerate the reference data
with the explicit Python 3.13 executable:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  .\tools\export_python_svg_baseline.py
```

## Current verification

- Production and test builds: zero warnings, zero errors.
- xUnit v3/MTP: **522/522** pass in full Debug and isolated Release, zero failed
  or skipped after native CMYK desktop
  tuning, tool pen/motion defaults, measured ink profiles, embedded ICC
  conversion, sharpening and k-only cleanup, subtractive four-ink preview,
  registration/import, presets, export progress/cancellation, fixed-angle
  workspace routing, low-level shared-A parity, artwork fit/scale/placement,
  upright Y-up image sampling and exported-wave overlay, color-matched sine
  screening, coverage calibration, strictly fixed row lattices and global
  phase integration, temporal preview averaging, Prepare-tool navigation,
  preview-boundary coverage, and synchronous view-toggle status.
- Python parity baseline freshness is enforced from the .NET suite; it covers
  twenty-six planner scenarios, one shared-A layer set, two images, 20 generator
  modules, and both embedded web asset trees.
- The C# parity default profile matches Python's 81-field editable settings
  mapping, and the real bridge reproduces the `sample.svg` G-code digest. The
  V2 production default layers `0.15 mm` and `1000/3000 mm/min` over that
  parity baseline and reaches Python fallback explicitly.
- Native outline tests cover machine-contract G-code, motion events,
  registration derivation, reach rejection, cancellation, Python geometry
  comparison, capability routing, explicit fallback, and saved-G-code motion
  guard checks for optimized rTheta, tangent, raw compensation, and row-locked
  Wave compensation, plus DP and greedy resolver guard checks. Cross-ink
  projection-set identity, screen-angle lookup, uniform Wave clipping, and
  multi-angle line-family passes, lattice clipping, concentric insets, and
  gyroid cells and terrain contours are covered separately.
- CMYK set tests cover shared identity, frame/A-schedule mismatch, whole-ink
  translation, raw and row-locked compensation inversion, manifest creation,
  pre-write blocking, and forced mid-commit rollback.
- CMYK separation tests compare full C/M/Y/K arrays with Python across default,
  shaped, gamma, weight, and ink-limit settings, then verify RGB recomposition.
  Embedded Display P3-style parametric, gamma, and table-curve ICC profiles
  match Python LittleCMS within two 8-bit levels; invalid profiles fall back
  to raw RGB and alpha-bearing images keep legacy compositing. Sharpening and
  k-only neutral-shadow tone arrays match Python within `5e-5` and scene depth
  within `2e-6`.
- CMYK line-screen tests compare rectilinear, lines, and crosshatch marks
  point-for-point with Python and cover crosshatch levels, blank tone, and
  cancellation.
- CMYK halftone tests compare hollow circles, solid spirals, and two-pass
  overdraw point-for-point with Python and cover pitch inflation and
  cancellation.
- CMYK field-contour tests compare gyroid and contour marks point-for-point
  with Python and cover flat/white inputs, cancellation, and fixed-angle
  routing.
- CMYK stipple/TSP tests compare one- and two-pass marks point-for-point with
  Python, verify both styles share the same points, and cover blank tone, point
  caps, and cancellation.
- CMYK Wave tests compare shared and per-row `waves_even`, `waves_fixed`,
  non-tight and tight `waves_fidelity`, `waves_zero`, and legacy `waves`
  against Python, then cover legacy promotion, masked white paper, baseline
  metadata, clearance rejection, cancellation, production angles, audit, and
  strict saved-G-code motion.
- Color-match Wave tests cover channel-tone frequency response, deterministic
  shared phase, exact fixed one-band `4 mm` lattices for C/M/Y/K with no
  low-tone row deletion, parallel uniform-tone gaps, constant clearance-capped
  excursion, mask-split phase identity, continuous rows across non-white
  artwork, frequency-only detail response, cancellation, fixed-angle strict
  motion, preset round-trip, the calibrated preview mark budget, and comparison against the
  Python-compatible fidelity screen.
  Workspace tests also require Stipple to be unavailable and rejected while
  TSP remains, verify 200% artwork overflow and clipping at the safe planning
  circle, the paper disc, and four-program export, and confirm Manual scale
  keeps row pitch in paper millimetres.
- Golden Sunset at Manual `152%`, `4 mm`, `0.98` white threshold, and
  `512 px` renders effective C/M/Y/K coverage `0.136 / 0.460 / 0.514 / 0.378`
  against target `0.108 / 0.458 / 0.509 / 0.348` with the tuned
  `FidelityDensityGain 82%` / `WaveDepthIntensity 112%`, ink gamma `0.95`,
  weights `100/100/95/90%` recipe. Against the adjusted source image,
  channel/global RGB correlation and MAE are `0.700/0.770/0.139` at 2 px,
  `0.840/0.884/0.092` at 3 px, `0.926/0.946/0.061` at 6 px, and
  `0.937/0.957/0.052` at 12 px blur.
- The fresh Manual `152%` export publishes four audited programs (`1,924` marks
  / `445,346` points) with a passing manifest and zero errors. Python
  configured-reach checks at `0.95 mm` pen and `177.8 mm` reach report zero
  problems, and maximum ink envelopes are K `177.024`, C `176.989`, M
  `176.948`, and Y `176.875 mm`, all inside `177.8 mm`.
- Interactive preview inspection confirms restored faces, glasses, closed
  eyelids, clothing, and background detail at `4 mm`. Switching between source
  and screened views updates immediately, preserves the completed row/mark
  summary, and leaves Cancel preview disabled.
- Shared-A schedule tests match Python fingerprints and coordinates for rTheta,
  DP, greedy, tangent, and fixed guide modes. Generator tests cover audit-clean
  rotating output, raw and row-locked compensation, production Wave rejection,
  publication trajectory evidence, cancellation, and four strict motion guards.
- Fixed-tilt regressions require machine-Y row travel and machine-X amplitude.
  A non-identity compensation fixture publishes four row-locked `waves_color`
  programs with per-channel screen/bed projections, zero shared translation,
  common reach reserve, successful registration inversion, and unique row
  angles.
- CMYK workspace tests cover stage navigation, Wave-driven fixed-angle
  selection, numeric validation, command gating, context-specific advanced
  controls, image/separation mapping, fit-mode crop behavior, manual
  scale/offset transformation and page clipping, registration invariance,
  preview scene/visibility behavior,
  Y-up page-to-OpenGL coordinate preservation,
  measured ink-profile import/reset/persistence, physical-width subtractive
  multiply ribbons, sharpening and k-only range/mapping, optional red motion
  ordering, per-ink offset translation, measured-alignment import/sign
  inversion, strict preset round-trip/apply, preview cancellation and caps,
  preview/native
  geometry parity, ordered export progress, Cancel command gating,
  fixed/shared export option propagation, mid-publication cancellation with
  existing-file preservation, and shared-A and fixed-angle publication.
- The internal MT19937 stream is checked against Python `random.Random` for
  zero, small, negative, and above-32-bit seeds.
- G-code readback tests cover native/Python-compatible motion reconstruction,
  contour and pen events, park exclusion, path-length agreement, playback
  progress, scene generation, and ViewModel command gating.
- Geometry tests cover tolerance-bounded simplification, touching joins,
  intersection splitting/routing/retracing, contour reversal/order, native
  capability acceptance, native-plan statistics, and an exact SHA-256 digest
  over a dense join/route fixture that pins output order and coordinates.
- Fill tests cover linear clipping, crosshatch passes, nested holes, density and
  pattern rejection, closed-region requirements, and native-plan generation.
- Planner bridge: the real Python planner creates valid modal G-code from
  `sample.svg`; `M3`/`M5` and `G21/G90/G94/G17/G54` are present.
- Python/C# fixture comparisons: `3/5/20` paths and matching bounds.
- Runtime GPU: AMD Radeon 880M, OpenGL 4.6, GLSL 4.60.
- Framebuffer: complete; readback RGBA `31,199,235,255`; `NoError`.
- Preview guides: gray 18.1-inch bed and green 14.0-inch draw-area circles
  render in the shared OpenGL viewport with content/playback-aware centers and
  a lower-left legend.
- Interactive drag pan, cursor-centred wheel zoom, and reset verified.
- Prepare, CMYK, Preview, and Device stages render and remain responsive.
- Interactive CMYK validation verifies four colored ink paths, all four
  registration crosses, source/screened switching, ink toggles, Wave and
  halftone context controls, and invalid-input fallback in the live preview.
- Device WebView2 loads the live HMI. Sender URL/token state, Check sender,
  upload, upload-plus-fresh-preflight-plus-start, and Start controls are
  present and command-gated.
- A live Debug launch with the Windows token configured authenticated to the
  Pi sender before any **Check sender** click. Slicing the default artwork then
  enabled **Send to printer** with “Upload is available” and no manual Device
  step.
- WPF and view-model verification covers the four-card Print order ribbon,
  completed Slice/Connect states, the cyan current-step outline, Home &
  Register's visible second-click confirmation/running state, and advancement
  to Send & print with P113-only home/registration/pen-clear evidence.
- Sender client tests verify bearer auth, one owner lease, exact file hash and
  idempotency, required upload headers, Uploaded -> Validated -> Preflight ->
  Start ordering, structured safety reasons, and zero HTTP calls for gated
  actions.
- A process-level compatibility test starts the actual ASP.NET sender and
  uploads/validates through the Windows client to confirm the real fail-closed
  Preflight contract.
- Workflow gate tests verify disk-only upload is available with a matching
  authenticated sender while Start remains locked without hardware/safe state.
- Sender diagnostics tests cover storage/quota/quarantine counts, read-only
  manifest/hash inspection, redacted support ZIPs, and absence of G-code/token
  sentinels.
- Per-job execution tracing records bounded, atomically hash-sealed controller
  status histories without opening another controller connection. The
  authenticated job trace route exposes machine/work XYZAB, controller state
  and acknowledged-command progress for later monotonic alignment; it states
  controller-reported-only authority and does not alter motion or calibration.
- Pi sender staging service: loopback API authentication, idempotent upload,
  mock start/hold/resume/stop, and return to Idle verified.
- Persistent sender jobs: immutable G-code and versioned manifests survive
  restart; idempotency remains effective; active jobs reload as Interrupted;
  corrupt jobs are quarantined; count/storage quotas are enforced.
- Sender ownership gate: one expiring owner lease controls all mutations;
  Uploaded -> Validated -> Ready -> Starting is enforced; Start rechecks current
  safety evidence; Interrupted jobs require reviewed-safe recovery.
- Controller-session slice: settings parsing/fingerprint/unknown-ID retention,
  explicit capabilities, state-scoped feed override, job-scoped
  hold/pause-after-stroke/resume/stop without an owner lease, phase telemetry,
  process routes, and Device-stage controls are covered. No persistent
  settings-write route exists.
- Sender reconnect coverage proves a failed initial connection keeps the
  service alive and that an established poll failure disposes the stale client
  and allows the monitor to open a fresh loopback controller session without
  resuming the interrupted job.
- CMYK package coverage proves manual mode parks Y, exposes only C, preserves
  registration, advances through singular pen-change confirmations, and
  preserves mode across reprint; automatic mode remains unchanged. Queue
  program duration/line metadata and phase-aware/package ETA helpers are
  covered by .NET and Node tests.
- HMI runtime proxy: fixed feed/hold/pause-after-stroke/resume/stop routes are
  disabled by default,
  require explicit `--allow-runtime-controls`, validate exact payloads, keep the
  bearer token server-side, and expose only a small read-only settings subset.
- Sender monitor: process stream IDs, monotonic sequences, active/latest job
  snapshots, persisted start/finish timestamps, optional duration, parsed
  `XYOnly`/`XThetaYTheta` motion mode, and authenticated SSE are covered.
- Toolpath preview: uploaded G-code produces a bounded, escaped SVG X/Y trace
  without exposing the sender token.
- Read-only grblHAL probe: parser/client tests cover Idle, Alarm, machine
  position, banner capture, status-only traffic, and automatic reconnect after
  a dropped fake controller connection.
- Reusable fake controller: loopback tests cover command-line `ok` responses,
  status sequences, custom error responses, request history, connection counts,
  and deterministic shutdown.
- Camera foundation: disabled-by-default ESP32-P4 endpoint uses official
  Waveshare control/stream ports and routes; contract tests verify endpoint
  composition, invalid-path rejection, and still-stream ownership.
- Probe-disabled service integration: `/healthz`, `/api/v1/status`, and
  authenticated `/api/v1/controller` all report the safety default while
  continuing to report `hasHardwareAuthority=false`.
- Self-contained Linux ARM64 publish and OTA deployment passed for
  `Sender.Service`.
- Pi4 live deployment: systemd service active/enabled, health
  `serviceMode=mock` and `hasHardwareAuthority=false`, listener
  `127.0.0.1:8767`, token `0600 root:root`, and HMI service still active.
- Pi machine Ethernet: one staged `converter-machine-eth0` profile at
  `10.10.10.10/24`, autoconnect false, no default route/DNS, IPv6 disabled.
  `eth0` remains inactive until switch installation; Wi-Fi remains the sole
  management/default route.
- OTA retention: the installer keeps active plus immediate rollback releases
  and prunes older versions only after service health passes. Pi cleanup raised
  root free space from about `214 MiB` to `1.32 GiB` without changing the active
  sender or zram swap backing.
- NuGet vulnerability and deprecation scans: clean, including transitive graph.
- HMI sender monitor: same-origin EventSource, token-isolated loopback proxy,
  automatic Run navigation on start/hold, registration-mode selection, disabled
  transport, and node/python proxy tests.
- HMI/settings OTA: checksummed versioned releases, atomic symlink activation,
  settings/HMI/SSE/systemd/kiosk/network health gates, active-plus-previous
  retention, and controlled automatic rollback are deployed on the Pi.
- WPF runtime self-test with the new Device controls: WPF started, shaders
  compiled, complete framebuffer, RGBA `31,199,235,255`, OpenGL `NoError`.

Evidence:

- [`render JSON`](../docs/research/assets/2026-12-11-converter-v2-production-render-evidence.json)
- [`pan/zoom screenshot`](../docs/research/assets/2026-12-11-converter-v2-production-pan-zoom.png)
- [`workflow Prepare screenshot`](../docs/research/assets/2026-12-11-converter-v2-workflow-prepare.png)
- [`workflow Device screenshot`](../docs/research/assets/2026-12-11-converter-v2-workflow-device.png)
- [`Python/C# baseline`](tests/ConverterV2.Tests/Fixtures/python-svg-baseline.json)

## Deliberate non-goals

- The native planner remains a bounded slice, not full Python parity. Bed
  compensation supports the raw measured field and row-locked Wave projection;
  coordinated four-angle projection sets, CMYK composite separation, CMYK image
  preparation/separation, and set audit/publication are native, together with
  rectilinear/lines/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave
  screens. A low-level native shared rotating-A parity generator remains, but
  the CMYK workspace always uses fixed cumulative parked angles. Image-tone
  patterns other than `sine_gradient` and theta-aware contour scheduling still
  use Python.
- The live CMYK preview is bounded page-space screen guidance. It is not a
  full-fidelity render, machine-motion projection, or substitute for export
  audit and physical overlay validation.
- No full ioSender migration, persistent controller-setting writes, or raw
  controller/macro route outside the typed Sender supervisor.
- Tailnet-only Serve is the authenticated Windows-to-Pi route; Funnel, Tailscale
  SSH, and subnet routing remain outside this boundary.
- No second controller connection, direct browser streaming, arbitrary macro,
  calibration, or motion path outside the guarded Sender supervisor.
- No changes to firmware, settings, Python production behavior, or machine
  interfaces.
