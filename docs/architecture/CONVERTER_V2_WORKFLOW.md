# Converter V2 Workflow Architecture

## Purpose

Converter V2 organizes host work around the sequence an operator actually
performs, while keeping planning, device review, and motion authority separate.
The workflow is intentionally similar to OrcaSlicer at the stage level:

```text
Prepare (Convert or CMYK) -> Preview -> Device
```

Prepare owns feature selection. CMYK is one available tool alongside Convert,
not a separate top-level workflow stage. Conversion tooling retains the wider
migration catalog internally, while the visible selector exposes only the
available Convert and CMYK entries.

The visual similarity does not redefine machine ownership. The existing Python
converter, grblHAL, P100, toolhead, ioSender, and future single motion supervisor
retain their documented responsibilities.

## Stage contracts

### Prepare

Prepare answers: what artwork is being plotted, which generator supplied it,
which process settings apply, and what plan will be produced?

Current implementation:

- Loads SVG into the typed domain model.
- Exposes the **Feature settings** selector with available Convert and CMYK
  tools. The wider migration catalog remains internal rather than appearing as
  a visible migration list.
- Keeps CMYK inside Prepare as a switchable tool with its own source, live
  four-ink preview, settings, presets, and publication status while the top
  stage bar remains Prepare, Preview, Device.
- Shows the shared OpenGL geometry viewport with persistent physical-reference
  guides: an 18.1-inch (`459.74 mm`) gray bed boundary and a 14.0-inch
  (`355.6 mm`) green draw-area boundary, plus a matching legend. Initial view
  fitting includes the full bed circle while content path/vertex statistics
  remain artwork-only. An `8 x 8` rotated-grid temporal sequence accumulates 64
  subpixel samples before presenting a settled frame, preserving the color
  coverage of thin high-frequency ink ribbons at fit zoom.
- Convert's Prepare scene is centered in the registered bed frame. Black source
  geometry is laid out with the active Fill bed/Fit inside/Manual scale and
  artwork X/Y offsets but remains unclipped. Left-drag moves the artwork and
  updates both typed offset fields/fingerprint; Shift-drag pans and the wheel
  zooms. Preview remains authoritative for clipping to the compensation- and
  pen-aware planning envelope.
- Splits Prepare into **Process settings** on the left and **Feature settings**
  on the right. The right panel owns the feature selector and source artwork or
  image. For Convert, the right panel also owns Geometry (13 controls) and Fill
  (21 controls), while the left panel displays the V2 production defaults,
  typed profile/fingerprint, planner backend and motion-authority summary, pen
  width, and the remaining Motion, Theta kinematics, Pen, Machine, and Preview
  settings groups (41 controls). Both panels render partitions of the same
  grouped editor and validation state. Valid edits rebuild the typed profile
  and fingerprint before planning.
- Keeps the shared upper-right header actions visible across stages:
  **Slice plate** with **Preview only**, and **Send to printer** with **Send
  and print**. Slice and Preview dispatch to the active Convert or CMYK
  feature. Convert Slice creates exact executable G-code in memory without a
  save dialog; CMYK retains its audited package publication action. The send
  actions set the existing upload-only or upload-and-print intent and retain
  all sender, profile, safe-state, and hardware-authority gates.
- Convert shows a **PRINT ORDER** ribbon directly below that header with five
  numbered, command-backed steps: Slice plate, Check sender, Home & Register,
  Pen Up & Park, and Send & print. Each card reports Complete, Current,
  Waiting, or Blocked plus freshness, while a compact Next instruction names
  the next operation. This is presentation over the existing guarded commands,
  not a second commissioning or sender path.
- Runs the capability-routed native planner with Python fallback through
  `IPlannerBackend`.
- Holds a Convert slice in memory for optional sending, while a separate
  **Export G-code...** action provides deliberate retained `.gcode` output.

Future implementation:

- Remaining native/bridged generator tabs from the original 20-tool Python
  surface.
- Side-by-side Python/native parity results during the planner port.
- Material/pen profiles and richer placement handles.

#### CMYK tool

The Prepare-stage CMYK tool answers: which raster image becomes four
independently screened, auditable machine programs?

Current implementation:

- Accepts one common raster image and shows an in-memory source preview.
- Exposes eleven production screen styles, always using fixed cumulative
  parked-angle motion, plus the core page, margin, spacing, pen, resolution,
  and seed controls. Production Wave styles default to row-locked
  compensation; ordinary patterns use the raw field.
- Defaults to native **Wave - equidistant color match** (`waves_color`) at `4 mm`
  paper pitch for the `0.95 mm` Tombow pen. Coverage-calibrated frequency,
  placement-aware floor compensation, and
  mean-preserving detail probes at each band's baseline and offsets reproduce
  separated color while recovering sub-row facial, clothing, and background
  features. Row geometry is strictly fixed: tone changes only winding
  frequency, never amplitude, centerline, or row membership. There is no
  tone-driven gating. C, M, Y, and K all use every fixed `4 mm` band; the
  former cyan `8 mm` two-band lattice was removed after color-reproduction
  tests showed it capped cyan and blocked a more balanced mix. Every channel
  row uses a constant clearance-bounded envelope capped at `1.44 mm`.
  A point is emitted only where that channel's raw separated coverage—at the
  baseline or a band probe—is at least the `0.06` ink floor and lies inside
  non-white artwork/planning clipping. Colors unnecessary for the local
  subtractive mix are skipped, which may split a fixed row into segments but
  never moves or phase-shifts it.
  Rows share one seeded carrier, and phase integrates from one global
  local-frame origin across masks, clipping, and channel-necessity breaks;
  visibility suppresses points but never resets phase. No random per-row
  offset or warp exists.
  The measured coverage curve supplies tone response directly; no additional
  dense-pitch gain is applied.
  `4 mm` is the accepted production minimum for this pen/photo recipe and
  `3 mm` remains rejected after striation review; `5 mm` through `8 mm`
  remain available for lighter output.
  Stipple dots is removed from the workspace and rejected by workspace
  presets/export; Single-line TSP remains available. The original
  Python-compatible Wave screens remain unchanged.
- Exposes typed artwork placement shared by preview and export: **Fit inside
  page** preserves the full image inside the page margins and is the default,
  **Fill page (center crop)** crops centrally to the margin aspect, and
  **Manual scale** multiplies the fitted screened artwork around page center
  from 10% to 1000%. Bounded `+/-1000 mm` placement offsets move the artwork,
  with positive Y north/up the page; registration crosses and physical pen
  offsets remain separate. Scaled artwork may extend beyond the original PNG/page box
  onto the white drawable paper disc and is clipped at the safe planning circle
  just inside the 14.0-inch drawable guide, not the page rectangle. Screen
  pitch is applied in final paper millimetres and does not stretch when artwork
  scale increases.
- Exposes native image-preparation controls for auto levels, percentile clip,
  saturation, contrast, brightness, and the paper-white cutoff (`0.50` to
  `1.00`, default `0.98`), plus GCR, ink gamma, C/M/Y/K weights, total ink
  limit, and solver iterations. Preview and export share one typed mapping into
  the native preparation and separation pipeline. The white-paper mask is
  evaluated from the final adjusted RGB luminance after those tone controls, so
  Wave screening treats pixels at or above the configured cutoff as bare paper
  in every ink channel. The cutoff persists in workspace presets; existing
  presets without the field load with the `0.98` default.
- Exposes optional luminance unsharp masking before separation and optional
  k-only neutral-shadow cleanup after separation. Both are off by default,
  persist in presets, and use the same native implementation for preview and
  export; k-only smoothing follows half the configured pen width.
- Converts opaque RGB images with embedded ICC profiles to sRGB before
  resampling and separation, using a bounded matrix/TRC path for common RGB
  profiles and a WIC `Rgba64` fallback for other profiles. The preview status
  reports when a profile converted; alpha-bearing RGB images retain the legacy
  unmanaged paper-composite branch.
- Imports versioned Converter V1 `cmyk-ink-profile` JSON measurements into
  typed separation settings. Measured RGB transmittances override nominal inks
  for separation, subtractive preview, saved presets, and publication manifest
  evidence; missing channels keep nominal values. **Use nominal inks** resets
  the overrides.
- Exposes bounded paper-space X/Y pen offsets for each CMYK ink. The same
  offsets flow into fixed-angle G-code and translate preview marks and
  registration crosses.
- Imports versioned `*.cmyk-alignment.json` measurements relative to yellow
  (production Y-C-M-K reference) or legacy cyan, validates the complete file
  before mutation, rotates the opposite A0 machine-frame tip displacement into
  each fixed parked bed frame, and refreshes the preview once.
- Saves and loads complete CMYK settings as strict versioned
  `*.cmyk-preset.json` documents. Presets can be captured without an image,
  validate every nested group before applying, and preserve the current image
  while replacing the recipe with one preview refresh.
- Exposes context-specific native tuning for crosshatch levels, dot/Wave
  scale, solid halftone dots, overdraw, maximum marks, field cells, Wave
  carrier/period/variation/depth/fidelity density, and Wave path tolerance.
- Generates a live four-ink preview from the same native screen path and
  registration-cross geometry as export, using a bounded 512-pixel and
  5,000-screen-mark-per-ink interactive budget. Subtractive multiply ink
  simulation over white paper is the default view, drawing physical-width
  triangle ribbons with nominal or measured process transmittances; opaque
  channel lines remain available. Operators can toggle each ink or switch back
  to the source raster; optional red pen-down draw lines are off by default.
  Regeneration is debounced and stale work is cancelled. Source/ink/motion
  view toggles reuse the cached scene synchronously and do not leave a false
  building status or enable Cancel preview without active work.
- Uses one initial parked tilt for every CMYK style. Every workspace program
  starts from the shared G54 `X0 Y0 A0` origin, performs its cumulative
  channel tilt once (`C45 / M67.5 / Y22.5 / K0`; Black has no tilt), then
  emits only X/Y travel, drawing, and park motion. `waves_color` uses
  machine-Y complementary screen angles so X carries amplitude and Y carries
  rows after the tilt. Wave row locking averages the full compensation vector
  across the perpendicular at each along-row position, reconstructs it to bed
  coordinates, and removes its common translation so P100 remains the center
  owner; removing that guard leaves a diagnostic raw field. **Corner registration fiducials (all inks)** starts
  unchecked; checking it includes the corner crosses in preview and output and
  enables the registration audit. Leaving it unchecked removes the crosses and
  records registration as not evaluated/unverified. Legacy shared rotating-A
  presets normalize to this
  fixed contract; shared-A remains an internal native parity API.
- Runs image preparation, native screening/planning, internal registration
  audit, and transactional four-file plus manifest publication off the UI
  thread.
- Reports named export stages with a monotonic progress bar: validation and
  image separation, per-ink screening and fixed-angle planning, internal and
  publication audits, staged writes, commit, and completion.
- Exposes **Cancel export** while work is active. Cancellation is honored by
  image preparation, native generation, audits, and staged publication before
  the atomic commit; existing output files remain unchanged and transaction
  staging is removed.
- Displays the published manifest and four program paths and can open the
  output folder.
- Has no sender, upload, registration, homing, or motion authority.

The live preview is page-space screen guidance, not saved-G-code playback or
machine authority. It enforces a `0.75 mm` minimum spacing, may reduce
resolution/mark count, and includes per-channel paper-space pen offsets and
registration crosses. It does not include the final bed rotation or
compensation transform. Export always uses the exact typed settings and
remains subject to the registration audit. Native CMYK screens map source
rows into the registered Y-up page frame, and the preview scene passes those
coordinates directly to OpenGL so screened images match the source photo and
exported G-code orientation.

### Preview

Preview answers: what exact motion does this artwork generate, and is the
current in-memory slice or retained export valid and ready for later device
gates?

Current implementation:

- The single-artwork **Preview only** action plans with the current typed profile
  into temporary storage, reads the result back, removes it, and reports
  “Preview only; no G-code file was saved.” It does not create a Planned job,
  populate the output path, or unlock upload.
- **Slice plate** uses `TransientGcodePlanner` to read strict UTF-8 executable
  G-code and the shared motion model from an isolated backend output, removes
  that output, and retains the executable text in memory. It sets
  `HasTransientSlice`, leaves `HasPlannedJob` and `GcodePath` empty, and
  unlocks upload without a file-save dialog.
- **Export G-code...** separately saves a selected output and records the
  retained Planned job. It is optional and is not required before Send to
  printer or Send and print. A successful Preview, Slice, or Export operation
  enters this stage.
- Shows plan status, line count, output size, elapsed time, and either the
  preview-only disposition, in-memory slice disposition, or saved output path.
- Reuses the same source-geometry viewport without re-uploading it.
- Shows the motion-authority gate and remaining migration boundary.
- Reads preview, slice, or exported G-code back into the shared motion model
  and provides read-only Play/Pause/Restart playback with current X/Y/A,
  progress, active strategy, and current command.
- Renders the single-pen viewport as white paper with black drawing marks,
  upright in the page/bed frame. Pen-up travel paths and the position marker
  are omitted; the surrounding UI theme and CMYK preview styling are unchanged.
- Keeps the bed/draw reference circles centered on the page/bed origin during
  playback so the inverse-projected image can be judged against the physical
  limits.

Future implementation:

- Planner warnings for reach, bed-step, A-rate, path tolerance, toolhead
  handshake, compensation, and registration identities.
- Layer/fill/generator inspection.
- Expected time, pen cycles, and parsed command summary.

### Device

Device answers: what does the operator console show, and which device actions
are currently permitted?

Current implementation:

- Lazily initializes WebView2 only when the stage opens.
- Loads a configurable HTTP/HTTPS HMI URL.
- Disables host objects, web messages, DevTools, and pop-up creation.
- Shows the real HMI in review-only mode.
- Provides a typed Windows sender client with bearer authentication, read-only
  controller settings, job-scoped runtime controls, owner-lease upload,
  validation, preflight, and lifecycle routes.
- Authenticates a configured sender during normal window startup using the
  same read-only checks as **Check sender**. The manual action remains the
  retry path after failure; missing credentials and render self-tests do not
  start a request.
- Accepts either a retained export or current in-memory slice directly into
  `SenderJobUploadPlan`, then enables Upload after one authenticated sender and
  a matching profile/fingerprint are present.
- Disables Start Print until hardware authority and fresh safe state exist.
- Parses sender safety rejection reasons without enabling motion, marks
  confirmed homing/registration when Preflight reports only missing toolhead
  evidence, and highlights the missing Pen Up & Park or other next checklist
  step. A failed combined Send & print displays an explicit dialog instead of
  leaving its error only in the Device sidebar.
- Shows grouped read-only controller settings, unknown IDs, freshness and
  fingerprint, and feed-override plus pause/resume/stop controls gated by the
  sender-reported runtime capabilities.
- Keeps HMI runtime mutations behind an explicit default-off proxy flag; the
  physical/local-vs-Tailscale authority split remains a deployment decision.

Future implementation:

- Add the authenticated persistent Windows-to-Pi transport.
- Surface Start, cancellation, recovery, and completed-park state through the
  same supervisor.
- Add persistent controller-setting writes as separate desktop-only Idle
  transactions with validation, readback, and rollback.

## Project boundary

| Project | Workflow responsibility |
|---|---|
| Domain | Immutable geometry and scene records |
| Svg | Source-artwork adapter |
| Workflow | Stage concepts, feature migration map, action-gate evaluation |
| Planning | Planner contract and Python process bridge |
| NativePlanning | Capability-routed native motion events and G-code, with Python fallback |
| Sender.Client | Authenticated sender HTTP client for read-only settings, job-scoped runtime controls, owner-lease upload/preflight/start, and diagnostics |
| Preview | GPU scene, camera, render, and readback |
| Host | WPF composition, file dialogs, stage views, WebView2, planner command |
| Camera.Abstractions | Separate ESP32-P4 status, full-resolution still, and live-preview contract; no motion authority |
| IoSender.Abstractions | Future status/session/job contracts, no implementation |
| Telemetry | Pi SignalR client boundary, no motion authority |
| Tests | Geometry, planner bridge, workflow gate, package, and render checks |

## Planner migration sequence

### Phase A - bridge the authoritative planner

- Keep `software/` unchanged.
- Invoke the existing `svg_to_gcode.pyw` entry point through a process boundary.
- Verify modal setup, `M3`/`M5`, units, and output-file creation.
- Treat Python output as the golden result.

### Phase B - migrate settings and feature adapters

- The migration scope and initial Python parity corpus are implemented under
  `v2/migration/`; see [`CONVERTER_V2_MIGRATION_PARITY.md`](CONVERTER_V2_MIGRATION_PARITY.md)
  and ADR-035.
- The grouped typed settings/profile model, validation, persistence, Python
  settings-file round-trip, and derived registration contract are implemented;
  see [`CONVERTER_V2_SETTINGS_PROFILES.md`](CONVERTER_V2_SETTINGS_PROFILES.md)
  and ADR-036.
- The Prepare Convert editor now exposes 75 V1 geometry, fill, motion, theta,
  pen, machine, compensation, and preview controls plus pen width. Valid edits
  update the typed profile/fingerprint, invalid edits block planning, and Reset
  restores the loaded production profile.
- Add named profile save/load selection and per-artwork restoration over the
  typed model.
- Add profiles for source artwork, fill, pen, motion, theta, compensation, and
  registration.
- Route settings through the Python bridge first and compare equivalent output.
- Inventory the 20 generator tabs by dependency and parity difficulty.

### Phase C - port geometry and planning incrementally

- The native planner now covers outline/fill geometry, fixed and
  rTheta/tangent motion, raw and row-locked compensation, motion events,
  compensated reach validation, M3/M5/P115, end park, progress, and
  cancellation. Coordinated four-angle projection sets, uniform Wave rows,
  multi-angle line fills, lattice families, and optimized rTheta/DP/greedy
  resolvers, concentric, gyroid, synthetic terrain, and rendered-tone
  `sine_gradient` are native. CMYK set identity, registration auditing,
  manifests, rollback publication, raster preparation, and composite-aware CMYK
  separation are native, together with
  rectilinear/lines/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave CMYK
  screens, sharpening/k-only cleanup, and a low-level shared rotating-A parity
  generator that is not exposed by the fixed-angle CMYK workspace; other
  image-tone fill and full theta-aware contour scheduling route to Python.
  Those screens can generate and audit a fixed-angle four-program set. See
  [`CONVERTER_V2_NATIVE_CONVERT_SLICE.md`](CONVERTER_V2_NATIVE_CONVERT_SLICE.md)
  and ADR-037.
- Compare path count, vertices, bounds, ordering, and final G-code digests with
  explicit tolerances.
- Port remaining fill and generator families behind the same
  `IPlannerBackend` contract.
- Keep the Python backend selectable until the complete corpus passes.

### Phase D - native planner default

- Require all preserved contracts and generated-file digests to pass.
- Retain a Python comparison backend for regression diagnosis.
- Remove the bridge from the default workflow only through a separate accepted
  decision.

## Motion-authority gate

The workflow gate is intentionally stricter than UI connectivity:

```text
current slice or retained export
    AND
planned settings fingerprint = active settings fingerprint
    AND
authenticated single sender
    AND
job/profile identity match
    =>
Upload + Validate + Preflight available

Upload capability
    AND
sender hardware authority
    AND
fresh safe-state acknowledgements
    =>
Start Print available
```

Upload is sender filesystem state only. Start remains fail-closed. The combined
Upload + Start action uploads, validates, performs a fresh preflight, and starts
only if that new preflight returns Ready. A loaded web page is never authority.

## Verification

- `PythonPlannerBridgeTests` executes the real Python converter on
  `sample.svg`.
- Workflow tests verify the plan and motion-authority gate combinations.
- Sender-client tests verify bearer auth, owner-lease reuse, exact upload
  identity, operation ordering, structured safety rejection, and zero requests
  for gated actions.
- Runtime render evidence continues to require an actual WPF/OpenGL context and
  offscreen readback.
- Interactive WPF verification covers the Prepare, CMYK progress/cancellation,
  and Device stages.
- The shared header exposes **Slice plate / Preview only** and **Send to
  printer / Send and print** split menus; cancellation remains a bottom-center
  viewport action shown only while preview work is active for Convert or CMYK.
  Preview cancellation is separate from export cancellation and is covered in
  both view models.
- Native Convert Preview runs CPU-bound planning off the WPF dispatcher,
  reports stage progress while active, and observes cancellation between
  geometry chunks. The same parsed SVG scene is reused until its file identity
  changes. Spatial join/routing acceleration preserves the complete routed
  traversal digest while reducing the dense `plotropolis` live preview from
  `15.66 s` to `1.73 s`.
- Motion Review exposes planner results in the right-hand Plan Status card as
  a fixed-height scrollable two-column label/value table. Its first rows show
  actual M3/M5 command counts from the reviewed motion program; structured rows
  then keep cache state, output metadata, motion geometry, lengths, and
  post-processing counts scannable. `PlanSummary` remains intact for other
  status surfaces.
- Preview tests verify exact 18.1-inch bed and 14.0-inch draw-area guide
  diameters, closed circle geometry, source/CMYK/playback centers, and
  `ViewBounds` that include the full outer boundary without changing artwork
  statistics.
- Native CMYK workspace tests cover stage navigation, Wave fixed-angle
  enforcement, settings validation, command gating, context-specific advanced
  controls, image/separation option propagation, Inside/Fill image prep,
  manual scale and placement clipping, fixed registration crosses, four-ink
  scene and visibility behavior, per-ink offset mapping/translation, strict
  preset round-trip and apply, backward-compatible preset defaults,
  measured-offset import and sign inversion, preview/native geometry parity,
  upright Y-up image sampling and fixed-angle G-code overlay,
  subtractive multiply simulation, measured ink profiles, luminance sharpening,
  k-only neutral cleanup, embedded ICC conversion/status, physical ribbon
  width, optional red motion overlay, preview coordinate preservation, preview
  cancellation and spacing bounds, fixed/shared option propagation, ordered
  export progress, Cancel command gating, publication, mid-publication
  cancellation with existing-file preservation, and output files.
  Production-default and editable pen-width tests cover typed profile
  propagation through native and Python paths. Color-match tests compare the
  new sine coverage screen with the prior fidelity Wave, verify seeded
  phase, full-row continuity with white-only breaks, strict fixed-angle
  G-code, removal of Stipple, and its 8,000-mark preview budget. View-model
  tests cover explicit Preview/Cancel preview state for both Convert and CMYK.

## Related authorities

- [ADR-019](../decisions/ADR-019-windows-desktop-v2-foundation.md)
- [ADR-020](../decisions/ADR-020-converter-v2-workflow-shell.md)
- [ADR-021](../decisions/ADR-021-iosender-fork-staging.md)
- [ADR-022](../decisions/ADR-022-pi-sender-service-staging.md)
- [ADR-023](../decisions/ADR-023-read-only-grblhal-probe.md)
- [ADR-024](../decisions/ADR-024-stationary-west-camera.md)
- [ADR-025](../decisions/ADR-025-atomic-persistent-sender-jobs.md)
- [ADR-026](../decisions/ADR-026-single-owner-safety-gate.md)
- [ADR-028](../decisions/ADR-028-non-motion-upload-before-start-gate.md)
- [ADR-038](../decisions/ADR-038-gcode-readback-planned-motion-playback.md)
- [ADR-063](../decisions/ADR-063-native-cmyk-desktop-export-stage.md)
- [ADR-068](../decisions/ADR-068-workflow-stages-and-preparation-tools.md)
- [ADR-071](../decisions/ADR-071-cmyk-export-progress-and-cancellation.md)
- [ADR-072](../decisions/ADR-072-tool-pen-defaults-and-production-motion-rates.md)
- [ADR-073](../decisions/ADR-073-subtractive-cmyk-preview-and-optional-motion.md)
- [ADR-074](../decisions/ADR-074-import-measured-cmyk-ink-transmittance-profiles.md)
- [ADR-075](../decisions/ADR-075-native-cmyk-sharpening-and-k-only-cleanup.md)
- [ADR-076](../decisions/ADR-076-native-cmyk-icc-color-management.md)
- [ADR-077](../decisions/ADR-077-native-cmyk-artwork-placement.md)
- [ADR-078](../decisions/ADR-078-color-matched-cmyk-sine-screening.md)
- [ADR-079](../decisions/ADR-079-continuous-tone-modulated-cmyk-sine-and-stipple-removal.md)
- [ADR-080](../decisions/ADR-080-shared-preview-apply-and-cancel-controls.md)
- [Integration interfaces](../integration/INTERFACES.md)
- [Sender supervisor API](../integration/SENDER_SUPERVISOR_API.md)
- [HMI current-state guide](../../hmi/README.md)
- [ioSender fork staging](../../v2/forks/ioSender/FORK.md)
- [Converter V2 guide](../../v2/README.md)
