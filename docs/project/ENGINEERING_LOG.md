# Engineering Log

<a id="elog-20261204-dark-tone-wave-amplitude-period-fix"></a>
### 🟨 2026-12-04 - WINDOWS SOFTWARE/IMPLEMENTED - Deepen and tighten dark CMYK Wave tone

- The owner supplied a zoomed preview in which all four ink families remained
  nearly straight through a dark region. Increasing Depth intensity alone
  could not fix it because `waves_fixed` pre-allocated only half of the
  remaining same-column clearance to each crest.
- A production regression at the saved `1.43 mm` paper pitch now requires
  every CMYK direction to use at least `28 %` of the row pitch as visible
  dark-field travel, flatten materially in the light field, and complete a
  dense local period. It originally failed all four channels at
  `0.209 mm` peak-to-peak.
- Fixed-baseline geometry now uses each CMYK plate's own separated tone field.
  The darkest visible row at each column drives that plate's shared carrier,
  with a bounded per-row phase warp of at most `0.9 rad` that re-anchors every
  two carrier wavelengths. Multiple dark levels therefore remain distinct in
  both amplitude and period instead of collapsing onto one shared scene
  carrier.
- The exact shortest-segment audit now damps local conflict columns before a
  whole row. In each conflict the smaller adjacent displacement receives the
  stronger reduction, preserving the larger dark crest; a global row fallback
  remains for residual conflicts. Fidelity keeps its separate antiphase
  density behavior.
- At the all-angle regression, dark-field peak-to-peak travel is now C/M/Y
  `0.412 mm` and K `0.634 mm` versus `0.209 mm` for every channel before the
  fix. A three-level dark-field test over tone `0.45/0.65/0.85` orders median
  amplitude `0.018/0.326/0.634 mm` and period `5.78/2.75/1.65 mm`.
- On the owner's 512-pixel portrait, median residual travel is C `0.351 mm`,
  M `0.904 mm`, Y `0.358 mm`, and K `0.343 mm`.
- Portrait structure metrics remain essentially stable while the waveform
  becomes visible: RGB MAE `0.248`, lightness MAE `20.79`, structure
  correlation `0.798`, and face luminance-spread ratios `1.20-1.41x`.
- The refreshed live Qt preview completes in `5.1 s` with `297,114` moves.
  Complete converter discovery passes `784` tests in `346.890 s` with one
  expected OpenGL-context skip.
- The set manifest records the darkest-row carrier mode, bounded phase-window
  constants, and localized offset-aware clearance damping. The saved sidecar
  remains `waves_fixed`, `1.30 mm` pitch, `4 x` period, `150 %` variation,
  and `200 %` depth intensity.
- `WSW-20261204-005` is superseded. Physical four-ink output is still required
  to verify paper colour, overprint, and actual pen separation.
- Evidence: `WSW-20261204-006`, `software/README.md`, and
  `docs/changes/windows-software/2026/2026-12-04-dark-tone-wave-amplitude-period-fix.md`.
- Category: windows-software, cmyk, wave-screen, fixed-baselines, dark-tone,
  amplitude, variable-period, clearance, all-inks, physical-validation-pending.

<a id="elog-20261204-variable-period-sinusoidal-portrait-recipe"></a>
### 🟨 2026-12-04 - WINDOWS SOFTWARE/IMPLEMENTED - Restore variable-period sinusoidal portrait tone

- The owner rejected the saved equidistant-row recipe because every sinusoid
  kept the same period. The requested tone depends on dark areas tightening
  the waveform and light areas stretching it; fixed period therefore does not
  satisfy the image style.
- The saved portrait now uses **Variable-depth Wave - fixed baselines** with
  `1.30 mm` source pitch (`1.43 mm` on paper), `4.0 x pitch` base period,
  `150 %` period variation, `200 %` depth intensity, and `100 %` dot size.
  Image controls remain brightness `105 %`, contrast `110 %`, ink gamma
  `0.75`, GCR `65 %`, and C/M/Y/K weights `100/80/80/25 %`.
- The previous `1.20 mm`, `100 %` fixed-baseline attempt did vary period in
  the model, but only `0.059 mm` median black-row travel survived the
  pen-clearance envelope. Its curves read as almost straight and hid the
  intended tone. The new recipe produces `0.125 mm` median travel while the
  UI reports a `5.72 mm` base period ranging from `3.27 mm` in dark areas to
  `22.88 mm` in light areas.
- At a 512-pixel software comparison, the new recipe improves low-pass facial
  luminance spread in the child, left-face, and right-face regions. It trades
  aggregate fidelity for visible waveform tone: RGB MAE changes
  `0.239 -> 0.249`, lightness MAE `19.87 -> 20.92`, structure correlation
  `0.817 -> 0.792`, and edge correlation `0.151 -> 0.090`.
- The live Qt preview completes with `297,110` moves in `6.3 s`. The saved
  sidecar contains `style: waves_fixed`, `dot_pitch_mm: 1.3`,
  `wave_period_pitches: 4.0`, `wave_period_variation_pct: 150.0`, and
  `wave_depth_intensity_pct: 200.0`.
- Rejected: `waves_even` (fixed periods), `waves_fidelity` (discontinuous
  row-density gaps), halftone/stipple (not sinusoids), and `1.60 mm` or wider
  fixed-baseline pitches (more visible waveform travel but materially poorer
  facial structure).
- `WSW-20261204-004` is superseded. Physical four-ink output remains required
  to verify paper colour, clearance, and pen spread.
- Evidence: `WSW-20261204-005`, `software/README.md`, and
  `docs/changes/windows-software/2026/2026-12-04-variable-period-sinusoidal-portrait-recipe.md`.
- Category: windows-software, cmyk, wave-screen, fixed-baselines,
  variable-period, sinusoids, portrait, facial-shading, saved-recipe,
  physical-validation-pending.

<a id="elog-20261204-sinusoidal-portrait-color-recipe"></a>
### 🟨 2026-12-04 - WINDOWS SOFTWARE/IMPLEMENTED - Retune the CMYK portrait as equidistant sinusoids

- The owner rejected a halftone prototype and required the screen to remain
  sinusoidal. The saved portrait recipe now uses **Wave screen - equidistant
  rows** at `1.20 mm` source pitch, instead of the fragmented
  `waves_fidelity` recipe.
- Image controls are brightness `105 %`, contrast `110 %`, ink gamma `0.75`,
  GCR `65 %`, and C/M/Y/K weights `100/80/80/25 %`. Dot size is `100 %` and
  the fixed K/Y/C/M bed-angle spread remains `0/22.5/45/67.5` degrees.
- At a 512-pixel software comparison, RGB MAE falls `0.261 -> 0.217`,
  lightness MAE `22.10 -> 16.13`, mean hue error `78.10 -> 40.25 degrees`,
  Delta-E 76 `49.26 -> 44.97`, and luminance MAE `0.237 -> 0.207`.
- Face-region luminance-spread ratios improve from `1.56-2.01x` to
  `1.17-1.26x`. Edge correlation rises `0.387 -> 0.488`; structure
  correlation falls `0.849 -> 0.819` and chroma MAE rises `30.63 -> 31.94`.
- The live Qt preview completes as a visible sinusoidal screen in `6.0 s`
  with `249,697` planned preview moves. The saved sidecar is outside the Git
  repository and was not overwritten by this documentation commit.
- Physical four-ink output remains unverified; felt-tip spread and overprint
  can change the result from the preview.
- Evidence: `WSW-20261204-004`, `software/README.md`, and
  `docs/changes/windows-software/2026/2026-12-04-sinusoidal-portrait-color-recipe.md`.
- Category: windows-software, cmyk, wave-even, sinusoids, portrait, color,
  face-gradient, saved-recipe, physical-validation-pending.

<a id="elog-20261204-fixed-angle-picture2plotter-layers"></a>
### 🟨 2026-12-04 - WINDOWS SOFTWARE/IMPLEMENTED - Apply fixed colour angles to Picture2Plotter layers

- The owner supplied a Picture2Plotter sinusoidal output and confirmed the
  desired difference: keep the image stationary and hold additional fixed bed
  angles of K `0`, Y `22.5`, C `45`, and M `67.5` degrees.
- The regular four-layer SVG action now plans each layer in the shared paper
  frame, pre-rotates its machine X/Y coordinates against the parked bed angle,
  and emits exactly one startup A command per file. The bed rotation restores
  the picture while changing only that ink's sinusoid direction.
- The set manifest advances to `kind: fixed-angle-layer-set`, version 2, with
  the fixed-angle map and one `fixed-bed-angle-<ink>-<angle>` identity per
  program.
- The production worker regenerated the four replacement Picture2Plotter SVGs
  at the existing `420 x 594 mm`, `0.95` scale, `2800 mm/min` recipe. Drawing
  moves are C `526`, M `89073`, Y `116395`, and K `81616`.
- All four files pass `check_gcode_motion.py --strict` with zero drawing A
  motion, zero drawing A rate, no pen-up rotation, and zero measured bed-path
  bow.
- Unit tests cover the exact motor angles, one A start per file, four distinct
  identities, and a common paper-space image centroid after inverse bed
  rotation.
- Focused layer-set tests pass `8 / 8`. Complete converter discovery passes
  `781` tests in `325.034 s` with one expected OpenGL-context skip.
- Evidence: `WSW-20261204-003`, `software/README.md`,
  `docs/integration/INTERFACES.md`, and
  `docs/changes/windows-software/2026/2026-12-04-fixed-angle-picture2plotter-layers.md`.
- Category: windows-software, picture2plotter, sinusoids, four-layer-svg,
  stationary-image, fixed-bed-angles, cmyk, sample-output.

<a id="elog-20261204-cmyk-channel-duty-guard"></a>
### 🟨 2026-12-04 - WINDOWS SOFTWARE/IMPLEMENTED - Guard Fidelity Wave colour quantity

- The owner reported that the tighter Wave lattice improved contrast but did
  not improve colour reproduction. The saved tight recipe used one shared
  scene-tone probability for every plate, so a weak cyan or black request could
  borrow almost the same physical row duty as a strong magenta or yellow
  request.
- Fidelity row retention now keeps scene tone as its upper gate and applies a
  channel-duty scale when one separated plate falls below `30 %` of that gate.
  Raw per-cell ink coverage drives the duty comparison; the longer smoothed
  coverage field remains the drawing mask. Strong mid-tone plates keep the
  previous scene response.
- The Wave manifest records
  `wave_density_mode: shared_scene_tone_with_channel_duty_guard` and
  `wave_channel_duty_full_ratio: 0.3`.
- The software oracle also now screens C/M/Y/K at the same prescribed parked
  bed angles as the CMYK tab (`45/67.5/22.5/0`). It previously evaluated every
  Wave plate at zero degrees, so its colour composite did not match the app.
- At the saved 1024-pixel `0.99 mm` recipe, scene-only versus duty-guard output
  changes structure correlation `0.799 -> 0.805`, edge correlation
  `0.179 -> 0.188`, luminance MAE `0.293 -> 0.283`, RGB MAE
  `0.303 -> 0.300`, mean hue error `77.4 -> 74.1 deg`, cyan mean bias
  `0.222 -> 0.182`, and black mean bias `0.313 -> 0.152`.
- Colour is improved but not solved: chroma MAE worsens `33.3 -> 36.3`,
  mean Delta-E `50.8 -> 52.7`, and cyan/magenta/yellow local coverage MAE
  remains above the gate. Luminance and depth-delta also remain red.
- Rejected approaches: channel-only duty made the portrait too light and lost
  scene contrast; scene × ink duty underprinted magenta/yellow; per-ink or
  four-row threshold phases created rainbow speckle and displaced row
  baselines. The accepted guard limits colour correction to weak plates.
- Focused Wave/oracle coverage passes `55 / 55`; CMYK-tab and saved-program
  coverage passes `162 / 162`.
- Complete converter discovery passes `780` tests in `350.101 s` with one
  expected OpenGL-context skip.
- Evidence: `WSW-20261204-002`, ADR-015, and
  `docs/changes/windows-software/2026/2026-12-04-cmyk-channel-duty-guard.md`.
- Category: windows-software, cmyk, wave-screen, fidelity, color-density,
  coverage-bias, parked-screen-angle, physical-validation-pending.

<a id="elog-20261204-cmyk-tight-nested-wave-lattice"></a>
### 🟨 2026-12-04 - WINDOWS SOFTWARE/IMPLEMENTED - Add a tight nested Wave lattice

- The owner requested approximately `1 mm` row separation, substantially
  higher dark-region density, row-local period variation from image tone, and
  a strict rule that adjacent Waves may touch but must never cross.
- Tight fidelity now uses a centerline-nonintersection contract with a
  `0.0 mm` reserve. The saved `0.90 mm` source pitch at `110 %` yields
  `0.99 mm` rows; a lower crest may meet the trough above it, but cannot pass
  through or above it.
- The tight allowance applies only to `waves_fidelity`. Other Wave modes retain
  the `0.25 mm` visual edge gap. Every fidelity row accumulates its own local
  period from scene tone on that row, and adjacent rows start in antiphase.
  Dark areas therefore tighten while light areas stretch without imposing one
  fixed carrier period.
- The first zero-reserve check exposed a skipped-row blind spot: comparing only
  consecutive visible entries missed crossings between rows separated by an
  omitted density row. The converter and saved-program checker now compare
  every visible row pair whose bounds can interact.
- High density now uses a mid-tone-centred smooth expansion after the bounded
  square-root lift. At `300 %`, dark cells fill much faster than highlights
  while density remains ordered. High-gain retention is capped at `72 %` so
  dark areas keep alternating gaps instead of flattening into a solid field.
- The saved detail recipe changes to `0.90 mm` source pitch, `0.99 mm`
  effective, `4 x` period, `100 %` variation, `300 %` density, `200 %`
  depth, `100 %` dot size, and `K 25 %`.
- Regressions verify the `0.99 mm` row separation, higher dark-row cycle count,
  tangent contact, rejection of a crossing, and saved-G-code ordering across
  density gaps.
- A headless fixed-bed witness produces `332,940` drawing moves across the four
  inks. The prior live `238,322` move / `3 h 1 m` estimate belongs to the
  superseded shared-carrier implementation and must be re-read after restarting
  the Qt app.
- The 1024-pixel production oracle reports structure correlation `0.730` and
  edge correlation `0.145`; both detail gates pass. Luminance, color, coverage,
  and one regional cycle gate remain open. The K witness retains `0.875 mm`
  median peak-to-peak and `18` median cycles. Fixed-bed angle metrics for C/M/Y
  remain unreliable in the aggregate oracle and are not used as amplitude
  evidence.
- Focused CMYK and saved-program coverage passes `216 / 216`. Complete
  converter discovery passes `779` tests in `234.018 s` with one expected
  OpenGL-context skip.
- Generated documentation indexes validate all `588` change notes.
- Evidence: `WSW-20261204-001`, ADR-015, and
  `docs/changes/windows-software/2026/2026-12-04-tight-nested-wave-lattice.md`.
- Category: windows-software, cmyk, wave-screen, fidelity, tone-density,
  nested-rows, clearance, preview.

<a id="elog-20261203-cmyk-normalized-scene-density"></a>
### 🟨 2026-12-03 - WINDOWS SOFTWARE/IMPLEMENTED - Make fidelity Wave density follow scene tone

- The owner reported that Wave density still did not respond to dark and light
  image areas. The live sidecar had `300 %` density, but the per-ink cutoff
  saturated at the ink floor, so most cells remained visible and the four
  separated plates collapsed into a dark cross-screen mesh.
- Fidelity row retention now follows shared scene darkness instead of a
  second per-ink coverage threshold. The visible 5th-95th percentile range is
  normalized before gating, and the Wave-density gain uses a bounded
  square-root response so increased density preserves shadow/highlight order.
- Per-ink coverage remains the draw mask. Density cells use `0.75 x` the row
  pitch, clamped to `0.8-1.6 mm`, with eight-cell threshold smoothing and the
  existing minimum-run and exact pen-plus-edge audits.
- The saved detail recipe is `1.50 mm` source pitch, `1.65 mm` effective,
  `3.5 x` Wave period, `65 %` period variation, `200 %` Wave density,
  `200 %` depth intensity, `100 %` Dot size, `K 25 %` weight, and source-white
  gating. It produces `108,377` preview moves and an estimated controller time
  of `1 h 39 m`.
- The raster oracle retains structure correlation `0.283` and edge correlation
  `0.116`; increasing the period to `3.5 x` raises those to `0.320` and
  `0.122`. The compressed `0.44-0.56` density regression retains more than
  twice the samples in its dark half.
- Luminance, color, and photographic-detail gates still fail: at the live
  `1.65 mm` pitch with a `0.95 mm` pen and four crossing screen angles, the
  composite can show portrait-scale tonal structure but not full facial
  detail. A finer pen, larger page, or continuous-tone screen is required for
  that goal.
- Focused CMYK coverage passes `219 / 219`. Complete converter discovery
  passes `774` tests in `195.849 s` with one expected OpenGL-context skip.
- Rejected approach: adding local contrast directly to row retention increased
  adjacent-row occupancy and failed the exact clearance regressions.
- Evidence: `WSW-20261203-007`, ADR-015, and
  `docs/changes/windows-software/2026/2026-12-03-normalized-scene-tone-density.md`.
- Category: windows-software, cmyk, wave-screen, fidelity, tone-density,
  row-retention, local-contrast, clearance, preview.

<a id="elog-20261203-cmyk-absolute-tone-wave-density"></a>
### 🟨 2026-12-03 - WINDOWS SOFTWARE/IMPLEMENTED - Restore tone-driven fidelity Wave depth and density

- The owner reported that dark regions still showed tiny ripples and that the
  Wave density did not visibly follow image lightness. The stale live instance
  was also running `1.32 mm` effective pitch with only a `0.66 mm` period,
  which steepened the carrier until the pen-envelope limiter removed most of
  its height.
- Fidelity amplitude now uses absolute smoothed scene darkness for broad depth
  and adds immediate adjacent contrast as local spikes. The previous
  contrast-only path made a uniformly dark region flat.
- Fidelity no longer shares one phase/frequency across all rows. Every row
  accumulates its own scene-tone period and alternates by half a cycle, so dark
  regions receive denser cycles, light regions receive longer cycles, and
  adjacent crests nest into troughs.
- Added an explicit **Wave density** control for fidelity row retention.
  Higher values keep more candidate rows without moving their baselines or
  changing pitch, so sparse light/mid-tone areas can be filled without
  maxing Period variation and Depth intensity.
- The exact clearance audit now retains short density fragments that would
  otherwise disappear entirely after endpoint trimming.
- The accepted full-color sidecar is `2.50 mm` source pitch, `2.75 mm`
  effective, `2.5 x` period, `65 %` period variation, `200 %` Wave density,
  `200 %` depth intensity, `100 %` Dot size, **Rows ascending**, fixed baselines, and source-white
  gating. Qt reports `59,427` preview moves.
- Black-layer isolation in the refreshed app shows an upright portrait, large
  nested waves and denser cycles in dark face/clothing regions, longer/sparser
  cycles in light regions, and no source-white marks. The restored four-color
  composite retains the prescribed K/Y/C/M angular families.
- A synthetic uniform-`0.80` field keeps `1.124 mm` median peak-to-peak after
  antiphase clearance. On a vertical tone gradient, the dark quarter measures
  `55` median zero crossings per row versus `29` in the light quarter.
- Wave geometry passes `25 / 25`; focused CMYK tab, fidelity, checker, and
  overlay coverage passes `191 / 191`.
- Complete converter discovery passes `772` tests in `183.128 s` with one
  expected OpenGL-context skip.
- Rejected approaches: contrast-only amplitude, higher contrast gain without
  opening pitch/period, and absolute depth with one shared row frequency. A
  physical four-pass coupon remains the acceptance gate.
- Evidence: `WSW-20261203-006`, ADR-015, ADR-009, and
  `docs/changes/windows-software/2026/2026-12-03-absolute-tone-wave-depth.md`.
- Category: windows-software, cmyk, wave-screen, fidelity, tone-density,
  antiphase, wave-depth, local-contrast, clearance, preview.

<a id="elog-20261203-cmyk-fixed-image-tilted-wave-screen"></a>
### 🟨 2026-12-03 - WINDOWS SOFTWARE/IMPLEMENTED - Keep CMYK image fixed while tilting Wave screens

- The owner clarified that the stationary bed angles must tilt only the
  sinusoid screen. The image itself must remain upright and in one common paper
  frame. The earlier `WSW-20261203-003`/`004` implementation rotated each whole
  ink plate in the preview and therefore satisfied the wrong interpretation.
- Stationary Wave now generates each ink screen at its prescribed paper angle,
  K `0`, Y `22.5`, C `45`, or M `67.5`, then pre-rotates that X/Y geometry
  into the parked bed frame. The bed restores the common image mask while
  retaining only the intended sinusoid direction.
- `parked_a_rotates_xy` is therefore true, while each file still emits exactly
  one startup A command and no later A word. Manifests record
  `shared_paper_frame_bed_rotated_xy`, the per-ink paper-screen angles, and the
  fixed bed-angle map.
- The fast preview now shows the final paper composition directly instead of
  rotating the portrait. The overlay audit receives the per-ink paper angles
  rather than assuming the ordinary screen angles.
- The contract also covers **Variable-depth Wave - fidelity (tone density)**.
  At `1.50 mm` source pitch and `110 %` (`1.65 mm` effective), isolation of the
  black layer shows the face and clothing upright while dark areas retain more
  horizontal rows and light areas skip rows.
- Focused CMYK, checker, and overlay tests pass `190 / 190`. Complete converter
  discovery passes `767` tests in `182.583 s` with one expected OpenGL-context
  skip; documentation validation passes for all `585` change notes.
- A physical four-pass sheet remains required to judge density, angular spread,
  registration crosses, overprint, and bare-paper quality.
- Evidence: `WSW-20261203-005`, `WSW-20261203-004`, ADR-009, and ADR-016.
- Category: windows-software, cmyk, wave-screen, stationary-a, fixed-image,
  tone-density, preview, gcode, registration.

<a id="elog-20261203-cmyk-equidistant-stationary-angles"></a>
### 🟨 2026-12-03 - WINDOWS SOFTWARE/IMPLEMENTED - Spread equidistant Wave plates with parked bed angles

- The owner asked for **Wave screen - equidistant rows** to use the same
  prescribed bed-angle spread already selected for Variable-depth Wave -
  fixed baselines: Black `0`, Yellow `22.5`, Cyan `45`, and Magenta `67.5`
  bed degrees. The requirement is one startup A rotation per file followed by
  X/Y-only drawing while A remains parked.
- `waves_even` now shares the fixed-baseline contract: one 0-degree
  machine-frame row family, one phase seed, a fixed A start per ink, and no A
  word on later travel or drawing moves. The fast paper preview rotates each
  plate by `-A`, and set preflight, manifests, and the Wave checker recognize
  both stationary-angle Wave styles.
- A saved-recipe pitch sweep compared effective pitches `1.76`, `2.20`, and
  `2.75 mm`. The `2.75 mm` result preserved recognizable source structure while
  opening enough space for the four angular families to read separately. The
  owner image sidecar now stores `waves_even`, `2.50 mm` source pitch at
  `110 %`, and **Leave white areas empty**.
- The current Qt preview reports a pass for the shared 0-degree family and
  K/Y/C/M parked bed angles, with `89,731` preview moves. A black-only layer
  isolation check retained horizontal tone-varying sinusoids; the restored
  four-ink composite showed the expected additional angular families.
- Focused CMYK tab coverage passes `148 / 148`. Complete converter discovery
  passes `767` tests in `234.505 s` with one expected OpenGL-context skip;
  documentation validation passes for all `584` change notes.
- A physical four-pass sheet remains necessary to judge angular spread,
  overprint, registration crosses, and bare-paper quality. This is an artistic
  spread mode, not a pointwise color-registration improvement.
- Evidence: `WSW-20261203-004`, ADR-009, and ADR-016.
- Category: windows-software, cmyk, wave-screen, equidistant-rows,
  stationary-A, angular-spread, white-paper, preview, gcode.

<a id="elog-20261203-cmyk-stationary-bed-angular-spread"></a>
### 🟨 2026-12-03 - WINDOWS SOFTWARE/IMPLEMENTED - Spread fixed Wave plates with stationary bed angles

- The owner rejected both the intersecting per-ink screen families and the
  later version that stacked every ink on one visible angle. The requested
  contract is one startup A angle per file, followed by X/Y-only drawing.
- Fixed-baseline Wave now starts Black at `0`, Yellow at `22.5`, Cyan at `45`,
  and Magenta at `67.5` bed degrees. The converter keeps all four wave screens
  in one shared machine-frame X/Y lattice; it does not rotate the X/Y geometry
  back into each parked bed frame. On the paper, the stationary bed angle
  spreads the four plates angularly.
- G-code emits one fed `G1 A<ratio-adjusted angle>` before ordinary X/Y
  motion, declares that A remains parked, and omits A from every later travel
  and drawing command. Motion parsing now carries the modal A value through
  those omitted-axis moves.
- Registration crosses remain bed-frame control geometry so they still overlay,
  while the wave screen itself is intentionally angularly spread. Row-lock
  compensation is prepared at each ink's actual bed angle.
- The fast CMYK preview writes separate paper-frame copies of the four layers
  rotated by `-A`; the saved layer files and G-code remain in the shared
  machine frame. The fidelity oracle uses the same paper-frame transform for
  its composite and G-code witness.
- `White paper -> Leave white areas empty` is enabled by default. Source
  luminance is captured before Auto levels, all ink channels are zeroed at
  source luminance `>= 0.995`, and the hard mask is reapplied after Wave
  coverage smoothing.
- A real CmykTab save from the owner's sidecar recipe, reduced to `1200 px`
  for this verification run, produced one A word per file at `0`, `270.7479`,
  `541.4958`, and `812.2437` motor degrees. The Wave checker passed all four
  inks at `2.200000 mm` pitch with zero baseline residual; all four strict
  motion checks reported zero drawing rotation and zero A rate.
- Focused software tests cover the single-A contract, modal A retention,
  prescribed angle maps, paper-frame preview rotation, per-angle row-lock
  compensation, source-white masking, and post-smoothing Wave suppression.
- Complete converter discovery passes `766` tests in `267.923 s` with one
  expected OpenGL-context skip. Python compilation of every changed module and
  both helper tools passes.
- The saved-sidecar fidelity oracle remains overall `FAIL` on color,
  luminance/detail, and per-ink coverage thresholds after the intentional
  angular shift; its fixed-angle Wave/G-code checks pass. Overall photographic
  color fidelity remains separate work.
- A physical four-pass sheet is still required to judge the spread, overprint,
  registration crosses, and bare-paper result.
- Evidence: `WSW-20261203-003`, ADR-009, and ADR-016.
- Category: windows-software, cmyk, wave-screen, fixed-baselines, stationary-A,
  angular-spread, white-paper, preview, gcode, registration.

<a id="elog-20261203-cmyk-nested-shared-wave-lattice"></a>
### 🟨 2026-12-03 - WINDOWS SOFTWARE/IMPLEMENTED - Nest fixed Wave rows on shared scene tone

- The owner reported that `waves_fixed` sinusoids still had long periods and
  that vertical image tone changed only how tall or flat each row looked. The
  saved controls were style `waves_fixed`, pitch `2.00 mm`, period `2 x
  pitch`, variation `100 %`, and depth intensity `200 %`.
- Root cause: fixed-baseline phase advanced from `shared_tone`, the average
  depth across every row at each X. It removed per-row tonal frequency
  response even though the UI, README, and ADR described row-local periods.
- A first row-local correction exposed the second defect: four CMYK screen
  angles and independent seeds produced intersecting color families instead
  of nested sinusoids. The owner rejected that woven-grid preview.
- Fixed-baseline Wave now uses one shared 0-degree row family, one phase seed,
  and one scene-luminance depth field for all four inks. Adjacent rows start
  in antiphase; each row accumulates local period from shared scene tone.
- Each ink's separated coverage remains its draw mask. GCR therefore changes
  where ink appears, not the wave lattice.
- Differing row phases can approach each other. The fixed branch now reserves
  at most half of the remaining same-column clearance for each crest, then
  keeps the exact finite-segment pen-plus-edge check as the final authority.
- A live-pitch vertical-gradient fixture requires a material cycle-count
  change, not amplitude alone. A second fixture requires equal-tone adjacent
  rows to start crest-to-trough.
- Focused verification: screening `66 / 66`, geometry `21 / 21`, and fidelity
  oracle `20 / 20` pass. The live `2.20 mm` preview at period `2`, variation
  `100 %`, and depth intensity `200 %` shows one horizontal nested lattice
  with no cross-angle weave. Complete converter discovery passes `756` tests
  with one expected OpenGL skip.
- The selected recipe was saved to the image sidecar. A physical nested-wave
  coupon remains the acceptance test.
- Evidence: `WSW-20261203-002` and ADR-009.
- Category: windows-software, cmyk, wave-screen, fixed-baselines,
  nested-rows, shared-scene-tone, antiphase, tone-frequency, sine, clearance.

<a id="elog-20261203-cmyk-shared-a-trajectory"></a>
### 🟩 2026-12-03 - WINDOWS SOFTWARE/IMPLEMENTED - Align all CMYK files to one A trajectory

- The CMYK tab shared a page frame but still planned A independently for the
  cyan, magenta, yellow, and black screen angles. A retained sample set began
  at `A-4.4`, `A-149.0`, `A0`, and `A-37.7` motor degrees.
- CMYK Save now evaluates the four screened SVG layers together, selects one
  least-demanding non-stationary
  trajectory, and samples it by paper X in every program. Per-ink screen and
  row-lock compensation angles remain in effect for ordinary CMYK styles;
  nested fixed Wave later uses one shared 0-degree lattice.
- Every file records one `shared-a-<fingerprint>`; save and the Wave checker
  reject mismatched identities. Set manifests advance to version 7 and record
  the trajectory fingerprint, peak, travel, maximum step, and angle.
- A real MainWindow `waves_even` run produced
  `shared-a-597dc4ac571a` for all four inks. Each file passed
  `tools/check_gcode_motion.py --strict`; emitted lower A bounds differed by
  `1.19` motor degrees and upper bounds by `3.91`, with no schedule outlier.
- Verification: complete converter discovery passes `754` tests with one
  expected OpenGL skip; documentation indexes validate.
- A fresh four-color physical overlay after one HOME + REGISTER remains the
  acceptance test. This entry makes no physical-alignment claim.
- Evidence: `WSW-20261203-001` and ADR-016.
- Category: windows-software, cmyk, shared-A, A-axis, registration,
  four-file-output.

<a id="elog-20261202-picture2plotter-cyan-rim-completion"></a>
### 🟩 2026-12-02 - WINDOWS SOFTWARE/IMPLEMENTED - Restore missing Picture2Plotter Cyan rim fill

- The physical Yellow/Cyan pass exposed that Cyan drawing stopped at machine
  Y `124.158 mm` while the other layers reached about `178 mm`.
- The optimized contour planner had retained only 142 of 167 clipped Cyan
  contours. Its spatial search used a one-bed-radius ring cap although the
  next path could be across the full bed diameter.
- Expanded the candidate search to the full bed diameter and added a 167-line
  clipped-rim regression, which failed at 148 retained contours before the fix
  and now retains all 167.
- Generated
  `Golden Sunset Winter Family Selfie-Cyan-FillCompletion.gcode`, containing
  the 25 omitted Cyan rows. It uses the issued set's frame, compensation,
  Xθ/Yθ mode, and shared-A identity `shared-a-c89aba93371f`.
- The first supplement-generation helper inherited a default `F700` instead of
  the issued set's `F2800`; the localized over-ink visible at its upper-left
  start matched that mismatch. Regenerated the identical path and A schedule
  at `F2800`. The committed completion file is the corrected version.
- The supplement spans drawing Y `125.4439..177.7583 mm`, passes the strict
  motion checker with a `0.041 mm` worst bow, and must run on the mounted sheet
  without another HOME/REGISTER.
- Verification: full converter suite passes 753 tests with one expected OpenGL
  skip; documentation indexes validate.
- Evidence: `WSW-20261202-004` and ADR-016.
- Category: windows-software, shared-A, contour-order, missing-fill,
  Picture2Plotter.

<a id="elog-20261202-picture2plotter-replacement-set"></a>
### 🟩 2026-12-02 - WINDOWS SOFTWARE/IMPLEMENTED - Replace the Picture2Plotter shared-A sample set

- Regenerated the five-file player set from the owner's newer
  `Golden Sunset Winter Family Selfie-pen1 (1)` through `pen4 (1)` SVGs,
  preserving the existing Manual `0.95`, `F2800`, Xθ/Yθ, tolerance, pen, and
  `f85ec410dbac` compensation settings.
- The new manifest is `shared-a-c89aba93371f` with page center
  `(199.5, 282.15)`. Every layer emits A `0.0000..0.8547` motor degrees.
- All four replacement programs pass `tools/check_gcode_motion.py --strict`;
  worst bed-path bows are `0.111`, `0.003`, `0.001`, and `0.013 mm` for
  Cyan, Magenta, Yellow, and Black respectively.
- A fresh physical four-color coupon after one HOME + REGISTER remains the
  final acceptance test.
- Evidence: `WSW-20261202-003`, ADR-016, and
  `docs/changes/windows-software/2026/2026-12-02-picture2plotter-replacement-set.md`.
- Category: windows-software, shared-A, sample-output, Picture2Plotter.

<a id="elog-20261202-picture2plotter-shared-a-output"></a>
### 🟩 2026-12-02 - WINDOWS SOFTWARE/IMPLEMENTED - Correct and publish the Picture2Plotter shared-A output

- Ran the current main Convert-page pipeline for the four Picture2Plotter
  `pen1`-`pen4` SVGs using Manual `0.95` scale, `F2800`, Xθ/Yθ, and the existing
  `f85ec410dbac` bed-compensation profile.
- The first write exposed a frame mismatch: the shared schedule was planned in
  raw page coordinates while emission sampled recentered contours, so all
  drawing moves held at `A0`. The schedule had a real `2.475 motor deg` span
  on the minimized regression but none reached the files.
- Fixed `layer_set.py` and `wave_rows.py` to plan in the shared page frame.
  Fixed `motion_check.py` to convert emitted machine points back into bed
  coordinates before measuring path bow.
- The corrected set has manifest kind `shared-a-layer-set`, identity
  `shared-a-4ddcba5cf66b`, common frame center `(199.5, 282.15)`, and
  Xθ/Yθ headers. A ranges are `-2.7304..0` Cyan, `-2.7349..0` Magenta,
  `-2.7353..0` Yellow, and `-2.7353..0` Black motor degrees; no layer is an
  outlier.
- Verification: every G-code passes `tools/check_gcode_motion.py --strict`;
  the full converter suite passes `752` tests with one expected OpenGL skip;
  documentation indexes validate.
- A fresh four-color physical coupon after one HOME + REGISTER remains the
  final overlay acceptance test. This entry makes no physical-success claim.
- Evidence: `WSW-20261202-002`, ADR-016, and
  `docs/changes/windows-software/2026/2026-12-02-picture2plotter-shared-a-output.md`.
- Category: windows-software, shared-A, sample-output, Picture2Plotter,
  path-tolerance, registration.

<a id="elog-20261202-shared-a-trajectory-layer-set"></a>
### 🟨 2026-12-02 - WINDOWS SOFTWARE/IMPLEMENTED - Share one A trajectory across four SVG layer files

- The owner established that Cyan and Yellow could print acceptably while
  Magenta failed from the same independently converted Picture2Plotter set.
  Magenta commanded roughly `-2541..+1945` motor degrees while drawing and
  produced `0.796 mm` worst bed-path bow at the center-hold boundary.
- Root cause: a common SVG page center and G54 frame did not make the four
  programs use the same A trajectory. Each file's ink geometry could seed a
  different rotating-bed plan.
- Added **Convert 4-Layer SVG Set...** on the Convert page. It validates one
  common SVG page size, derives one frame, selects one least-demanding
  non-stationary A trajectory from all four layers, samples it by paper X in
  every file, and writes four separate programs plus a shared manifest.
- Every program still passes the existing reach, ink-envelope, bed-step,
  A-rate, and path-tolerance checks. The real `pen1`-`pen4` smoke run produced
  one trajectory identity, maximum path radius `162.8 mm`, zero over-tolerance
  moves, and a `0.158 deg` trajectory peak.
- Verification: 750 converter tests pass with one expected skip; the shared-A
  synthetic and UI tests pass; documentation indexes validate.
- Evidence: `WSW-20261202-001`, ADR-016, and
  `docs/changes/windows-software/2026/2026-12-02-shared-a-trajectory-layer-sets.md`.
- Category: windows-software, cmyk, multi-file, A-axis, trajectory,
  registration, bed-boundary.

<a id="elog-20261127-visible-live-pitch-wave-contrast"></a>
### dYY" 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Make live-pitch contrast waves visibly wavy

- The owner reported that the saved `waves_fidelity` recipe still produced
  almost straight rows. The exact live-pitch synthetic edge measured only
  `0.144 mm` median peak-to-peak, matching the screenshot.
- Root cause: keeping every adjacent row at `1.265 mm` pitch left only
  `0.095 mm` nominal clearance headroom. The abrupt contrast flank made the
  perpendicular row distance smaller, and the global fallback reduced most
  rows to roughly one-fifth amplitude.
- Strong-contrast cells now retain alternating rows locally across a
  three-cell band. The waveform keeps per-row adjacent scene contrast while
  the local extra row gap prevents global flattening.
- The exact live-pitch regression now measures `0.485 mm` median
  peak-to-peak. The saved-sidecar oracle worst-region amplitude is `0.576 mm`,
  clearing its `0.50 mm` gate.
- Rejected attempts: larger contrast gain alone, local bridge only
  (`0.282 mm`), all-row no-clearance output (`~0.88 mm` but illegal), and
  broad flank smoothing.
- Wave geometry `19 / 19`, focused CMYK verification `217`, and complete
  converter discovery `744` tests pass with one expected OpenGL-context skip.
  Color/luminance/structure/coverage gates remain red because strong edges
  intentionally lose local row density.
- Evidence: `WSW-20261127-010`, ADR-015, and
  `docs/changes/windows-software/2026/2026-11-27-visible-live-pitch-wave-contrast.md`.
- Category: windows-software, cmyk, wave-screen, fidelity, live-pitch,
  local-contrast, row-thinning, clearance.

<a id="elog-20261127-wave-fidelity-contrast-spikes"></a>
### dYY" 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Make fidelity Wave amplitude follow immediate contrast

- The owner corrected the Wave model: uniform tone should remain flat, while
  a narrow light/dark edge should create a narrow amplitude spike proportional
  to the immediate adjacent difference. The prior fidelity path smoothed depth
  over `1.5` row pitches and seven rows and retained a `0.8` amplitude floor.
- `waves_fidelity` now uses unsmoothed shared scene-luminance contrast for
  amplitude and keeps separated per-ink absolute coverage for row density.
  The source-pixel window catches one-pixel edges without multiplying the
  output sample grid.
- A synthetic narrow stripe changed from about `1.81 mm` background motion to
  `0.004 mm`; the stripe produces a `0.971 mm` local response. Regressions also
  require monotone spike height with adjacent difference and preserve
  one-source-pixel lines.
- The first adaptive-edge-output implementation passed the one-pixel test but
  made the live oracle pass about four times slower; the bounded source-pixel
  window retained the behavior with the normal output lattice.
- The live-failed recipe remains red. Color/coverage gates, depth-delta, and
  regional wave-amplitude gates remain open; this change corrects the requested
  local-contrast response rather than claiming whole-composite fidelity.
- Verification: Wave geometry `18 / 18`, CMYK tab `142 / 142`, oracle unit
  tests `20 / 20`, and complete converter discovery `743` with one expected
  OpenGL-context skip. The `256 px` live-recipe oracle run remains `FAIL`.
- Evidence: `WSW-20261127-009`, ADR-015, and
  `docs/changes/windows-software/2026/2026-11-27-wave-fidelity-contrast-spikes.md`.
- Category: windows-software, cmyk, wave-screen, fidelity, local-contrast,
  edge-spike, source-pixel-sampling, clearance.

<a id="elog-20261127-cmyk-fidelity-integration"></a>
### 🟨 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Integrate the CMYK fidelity Wave pipeline

- Added a red-capable software oracle that measures source/composite structure,
  edge and luminance error, RGB/CIELAB colour, per-ink coverage correlation and
  bias, actual Wave amplitude/cycles/interior variation across six crops, and
  neutral-versus-high depth-intensity geometry. The owner's live failed recipe
  is the primary baseline; a saved sidecar is a separate comparison profile.
- Fixed two upstream fidelity defects: RGBA transparency was becoming black
  before separation, and complement-only separation did not optimize against
  the process-ink multiply response used by preview. Alpha now composites over
  paper white, color-managed loading is shared, and measured profiles reach
  both separation and simulation.
- Fixed the live-pitch flattening path with a per-column amplitude envelope and
  slope-aware clearance cap. At the live `1.265 mm` final pitch, direct final
  geometry changed from C/M/Y/K straight fractions of
  `69.8%/48.9%/10.7%/100%` to visible median waveforms around
  `0.58/0.58/0.58/0.51 mm`.
- Added **Variable-depth Wave - fidelity (tone density)**. It keeps the safe
  fixed baseline lattice but skips light candidate rows deterministically, so
  local ink density can fall below the continuous-row floor. Existing Wave
  recipes are unchanged.
- The integrated live recipe improved family-portrait structure correlation
  to `0.895`, edge correlation to `0.417`, and luminance MAE to `0.175`;
  RGB MAE is `0.176`. Seven oracle gates remain: M/Y/K local coverage MAE,
  worst-region Delta-E, depth-delta, one regional span/amplitude limit, and
  the documented single-pass density limit at the live pitch.
- Failed or rejected approaches: widening the period without changing
  amplitude made the waveform appear flat; independently phased rows required
  almost all amplitude to be damped at tight pitch; fixed-pitch continuous
  sine rows have a bounded density range; and parallel agent writes to the
  same test/source files had to be stopped and restored before integration.
- Evidence: `WSW-20261127-004`, `WSW-20261127-005`,
  `WSW-20261127-006`, `WSW-20261127-007`, and ADR-015.
- Category: windows-software, cmyk, wave-screen, color-management, alpha,
  fidelity-oracle, fixed-baselines, tone-density, clearance.

<a id="elog-20261127-wave-wavelength-proportional-amplitude"></a>
### 🟨 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Make fixed-baseline Wave amplitude follow wavelength

- The owner reported that the Variable-depth Wave preview was "not waves";
  most paths read as straight lines, and Depth intensity appeared inert. Root
  cause: fixed-baseline crest height was `0.5 * pitch` regardless of the Wave
  period, so the owner's `4 x pitch` period produced an amplitude-to-wavelength
  ratio of `0.125` - visually straight - and a tortuosity ink-density range of
  only about `1.15`.
- Fixed by sizing full-tone crest height as `min(pitch, 0.25 * wavelength)`
  times the Dot-size gain. On the source photo at the failure-state settings
  this doubles the full-tone crest from `1.61 mm` to `3.22 mm`; cyan/magenta/
  yellow rows now swing about `6.4 mm` peak-to-peak.
- The shared nested phase carrier and fixed equal baselines are preserved, so
  equal-amplitude adjacent rows stay exactly one pitch apart and the pen
  clearance contract is unchanged. The path-tolerance sample bound now uses
  the true fixed-baseline amplitude and wavenumber so longer periods stay
  within the facet budget.
- Black rows remain flat only because the current separation yields `0-0.15`
  black coverage; that is handed to the color-separation workstream, not a
  Wave-geometry defect.
- Moved the Wave screening machinery (constants, clearance helpers, tone
  smoothers, `_wave_rows`) from `cmyk.py` into `wave_rows.py` so the two
  workstreams stop sharing one file; `cmyk.py` re-exports the names.
- Verification: `test_cmyk_tab` passes `135` tests; the three Wave modules
  pass `19` tests; `test_shading` + `test_sine_gradient` pass `45` tests. The
  headless oracle composite SSIM stays `~0.014` at the failure-state settings,
  confirming color fidelity remains a separation problem.
- Evidence: `WSW-20261127-004`;
  `docs/changes/windows-software/2026/2026-11-27-wave-wavelength-proportional-amplitude.md`.
- Category: windows-software, cmyk, wave-screen, fixed-baselines, amplitude,
  wavelength, module-split, regression.

<a id="elog-20261127-cmyk-preview-triangle-ribbons"></a>
### 🟨 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Separate CMYK preview joins from Wave geometry

- The generator-side depth smoothing in `WSW-20261127-003` did not explain the
  repeating black-preview saw teeth. A high-resolution PIL raster of the same
  generated coordinates was smooth, while the live OpenGL preview produced a
  notch at each thick-line segment join.
- Replaced wide ink-simulation `GL_LINES` with an aggregated, multisampled
  triangle mesh. Adjacent segments share a normalized clamped miter edge;
  distinct contours remain separate and no transparent bridge is emitted.
- A `GL_LINE_STRIP` experiment was rejected. Its transparent bridge vertices
  cannot be hidden by multiply blending because source alpha is ignored, and
  the strip joins created larger rectangles and trapezoids. Increasing image
  sampling was also rejected because the source geometry was already smooth.
- Added regressions for a shared miter join, exact absence of cross-contour
  triangles, and multisampled triangle rendering.
- A live Black-only rerun with the owner's `2.00 mm` pitch, period `4`,
  period variation `40 %`, pen width `0.90 mm`, path tolerance `0.05 mm`, and
  Depth intensity `300 %` produced `142,387` moves in `3.9 s`. The fitted view
  and a six-level deep zoom retained smooth stroke joins with no repeating
  saw-tooth notches.
- Focused generator coverage passes `51` tests with one expected
  OpenGL-context skip; focused CMYK coverage passes `135` tests. Complete
  converter discovery passes `688` tests with one expected OpenGL-context
  skip.
- Evidence: `WSW-20261127-003`; `ADR-014`;
  `docs/changes/windows-software/2026/2026-11-27-wave-depth-contrast-and-texture.md`.
- Category: windows-software, cmyk, preview, opengl, triangle-ribbon,
  wave-screen, regression.

<a id="elog-20261127-wave-depth-contrast-and-texture"></a>
### 🟨 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Make Wave depth intensity decisive without nested tone ripples

- The black Wave layer showed a slow sine carrier with a second
  high-frequency wiggle riding on it. The depth field was smoothed across rows
  but still followed raw per-pixel ink texture along each row.
- Added along-row box smoothing over `1.5` row pitches while preserving the
  existing cross-row smoothing, row baselines, pen clearance, and A schedule.
- The first correction still used raw channel coverage to decide where a Wave
  row existed. A zoomed preview therefore broke each carrier at textured dark
  pixels and read as smaller waveforms inside the intended one. Ink presence is
  now a separate field, smoothed by `2.5` row pitches along each row and across
  three rows.
- Replaced the linear centered intensity mapping with a bounded smooth-step.
  `100 %` remains neutral; higher values narrow the light/dark decision band
  and make waveform changes abrupt without amplifying midtone pixel noise.
- The textured-depth regression measured a `0.294 mm` nested ripple before the
  fix and now requires less than `0.10 mm`.
- A second regression uses a narrow `16 %` depth difference at `2.2 mm` pitch;
  maximum intensity must produce more than `3.5x` the neutral light/dark
  amplitude contrast.
- A third regression feeds per-pixel coverage texture through the visibility
  mask and requires the generated carrier to span the solid region instead of
  fragmenting into repeated short waveforms.
- A fresh app preview at `2.00 mm` pitch, period `4`, period variation `40 %`,
  and Depth intensity `300 %` produced `142,387` moves in `3.7 s`. Its
  generator-side carrier tests passed, but the live black-only preview still
  showed segment-join saw teeth; the follow-up renderer event above identified
  and removed that separate display defect.
- Focused generator, CMYK, registration, and rotating-row suites pass `193`
  tests with one expected OpenGL-context skip.
- Complete converter discovery passes `685` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261127-003`;
  `docs/changes/windows-software/2026/2026-11-27-wave-depth-contrast-and-texture.md`;
  `ADR-009`.
- Category: windows-software, cmyk, wave-screen, fixed-baselines,
  depth-intensity, tone-smoothing, preview, regression.

<a id="elog-20261127-cmyk-registration-cross-photo-review"></a>
### 🟨 2026-11-27 - HARDWARE/MEASURED - CMYK paper crosses show sub-millimeter registration

- Reviewed four close-up physical photographs of the NE, SE, SW, and NW CMYK
  registration crosses.
- All four inks overlapped inside approximately one pen width at every corner;
  the previous approximately `10 mm` whole-program shift is absent.
- Using the black cross span as the local scale, colored-centre separations were
  about `4-9 %` of that span. Assuming the current maximum `10 mm` cross span,
  the rough separation is `0.4-0.9 mm`; ink spread and camera framing prevent a
  tighter number.
- SE was closest. NW showed the largest visible colored fringe; NE and SW were
  intermediate.
- The four photographs use different crops, zoom, and camera orientation. They
  cannot distinguish a page-frame translation from rotation, scale, or local
  bed error, and they do not replace a calibrated four-corner overhead image.
- Gross physical registration is confirmed, but the evidence is not sufficient
  to close the physical-overlay acceptance item or to claim the `0.10 mm`
  software limit physically.
- Evidence:
  `docs/report/lab-notes/2026-11-27-cmyk-registration-cross-photo-review.md`.
- Category: hardware, windows-software, cmyk, registration, physical-overlay,
  photo-review, sub-millimeter, measurement-caveat.

<a id="elog-20261127-cmyk-preview-registration-crosses"></a>
### 🟨 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Keep CMYK registration crosses visible after automatic fit

- Selecting **Corner crosses (all inks)** could produce a CMYK preview with no
  visible crosses. The preview worker returned zero registration contours.
- A manual 1:1 differential retained all `32` arms, identifying automatic fit
  plus the circular reach clip as the cause: rectangular page corners were
  scaled outside the round planning envelope and removed with ordinary artwork.
- Registration contours now bypass the artwork clipping pass. They are
  recentered into the bed frame, left unchanged when they already fit, and
  pulled onto a safe inscribed layout when automatic fit would clip them.
- The safe layout preserves all four IDs and quadrant order, caps arm
  half-length at `5 mm`, and keeps pen offsets as absolute paper-space
  corrections rather than multiplying them by bed fit.
- A blank `32 x 32` source on a `60 x 60 mm` auto-fitted CMYK page now produces
  four IDs for each ink. The furthest arm stays inside `98 %` of the planning
  radius, remains outside the inner half of the drawable field, and every arm
  is at least `1 mm` long.
- Focused generator, CMYK, overlay, identity, and rotating-row suites pass
  `195` tests with one expected OpenGL-context skip.
- Complete converter discovery passes `682` tests with one expected
  OpenGL-context skip.
- Preview and G-code now share the prepared cross layout. A fresh sparse print
  after one HOME + REGISTER remains required.
- Evidence: `WSW-20261127-002`;
  `docs/changes/windows-software/2026/2026-11-27-cmyk-preview-registration-crosses.md`;
  `ADR-013`.
- Category: windows-software, cmyk, preview, registration, fiducial, auto-fit,
  clipping, bug-fix, physical-validation-pending.

<a id="elog-20261127-cmyk-gcode-registration-gate"></a>
### 🟨 2026-11-27 - WINDOWS SOFTWARE/IMPLEMENTED - Gate CMYK release on pointwise G-code registration

- Reproduced the reported failure class with a red regression: the previous
  identity/reach audit reported PASS when the entire cyan registration
  geometry was translated by `10 mm`.
- CMYK artwork now emits four named corner crosses with stable IDs and
  horizontal/vertical arm metadata. The tags survive SVG serialization, flip,
  scale, page-frame placement, pen offsets, clipping, and planning.
- Added a final-G-code registration audit that parses each marked arm's
  pen-down moves, divides emitted motor-shaft `A` by the theta ratio, reverses
  the active compensation transform, and compares recovered bed-frame centres.
- The gate requires at least four non-collinear marks, identical IDs/counts
  across selected inks, one shared G54/compensation/planning-radius/final-scale/
  A-schedule identity, and exact single application of each pen offset.
- Software limits are `0.10 mm` maximum residual, `0.05 mm` RMS, and matching
  rotation/scale bounds derived at the corner radius. A `10 mm` shift fails
  unambiguously. The limit is tighter than the current physical compensation
  residual and is not a paper-overlay claim.
- Save audits planned program text before writing. After publication it
  re-reads all files and repeats the audit; post-write failure reports
  `Save verification FAILED` instead of success.
- Set manifests advance to version 6 and record each ink's matched count,
  centroid, translation, rotation, scale, RMS, maximum residual, pen-offset
  error, and pass/fail. PNG overlay diagnostics add mark centres and residual
  vectors.
- Regressions cover a `10 mm` translation, `0.10 deg` rotation, `0.1 %` scale,
  double-applied pen offset, missing marks, matching fixed-bed geometry,
  rotating-bed/common-frame recovery, pre-write blocking, post-write
  re-reading, and final-scale/A-schedule identity mismatches.
- The focused CMYK suite passes `132` tests. Complete converter discovery
  passes `681` tests with one expected OpenGL-context skip.
- A physical four-pen sheet after one `G65 P113` HOME + REGISTER remains
  required; no physical-overlay claim is made.
- Evidence: `WSW-20261127-001`;
  `docs/changes/windows-software/2026/2026-11-27-cmyk-gcode-registration-gate.md`;
  `docs/decisions/ADR-013-gcode-registration-gate.md`.
- Category: windows-software, cmyk, gcode, registration, fiducial, overlay,
  compensation-inversion, pen-offset, save-guard, manifest,
  physical-validation-pending.

<a id="elog-20261126-fixed-baseline-clearance-wavelength"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Control tonal Wave period with fixed baselines

- A `1.21 mm` effective-pitch / `0.90 mm` pen preview rendered as straight
  rows even though fixed-baseline spacing and row-lock were green. The saved
  yellow source had 2,167 wave rows with only `0.002-0.060 mm` vertical range
  and a `0.041 mm` median.
- Root cause 1: fixed-baseline amplitude was capped to half the `0.06 mm`
  clearance margin, or `0.03 mm`.
- Root cause 2: after removing the cap, the original two-pitch wavelength made
  steep row segments approach each other in Euclidean distance. The exact
  pair limiter then reduced entire rows to `0.02-0.04 mm`, recreating the
  straight-line symptom.
- The mode now exposes **Wave period** in row pitches and **Period variation**
  in percent. Local channel depth changes both period and amplitude: dark
  portions become shorter and deeper, light portions longer and flatter.
- Cyan, magenta, yellow, and black now use their own separated local coverage
  after GCR as waveform depth. The four layers therefore carry independent
  period/amplitude structures that combine in the print; changing GCR moves
  groove depth between black and CMY.
- Whole-row damping was replaced with column-local damping. Only offsets that
  would actually collide are reduced; the equal college-ruled baselines and
  unaffected portions of every waveform remain intact.
- Every row now shares one channel-level phase carrier, so waves nest within
  the fixed college-ruled baselines instead of forcing a large pitch for
  independent row phases. Row amplitude remains independent from local channel
  density. At `1.87 mm` pitch the regression keeps exact baselines and
  clearance with larger dark-row amplitude.
- Period and variation now persist through the image recipe, SVG row metadata,
  version-5 set manifest, and fixed-baseline G-code header. Save preflight
  warns when local clearance damping materially limits the requested depth.
- The reported `1.21 mm` geometry was too tight for the selected period and
  variation. It previously consumed more than 150 seconds on one 300 mm layer
  before returning a nearly straight result. An analytic minimum-pitch gate
  now rejects it immediately, and **Match pen** returns the safe value.
- Added **Depth intensity** (`0-300 %`, default `100 %`) to contrast-curve
  each ink's tonal drive before it changes amplitude and period. This allows
  much stronger separation between extreme light and dark portions without
  changing baseline pitch.
- Fixed the sidebar-width regression by moving the long effective-pitch
  explanation into its own wrapped row and preventing the row-status label
  from contributing its text width. Numeric spin buttons remain usable at the
  normal panel width.
- The focused CMYK, Xθ/Yθ, final-coordinate, coupon, and contour suites pass
  `160` tests.
- Complete converter discovery passes `673` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261126-014`;
  `docs/changes/windows-software/2026/2026-11-26-fixed-baseline-clearance-wavelength.md`.
- Category: windows-software, cmyk, wave-screen, fixed-baselines, period,
  amplitude, depth, clearance, user-interface, regression.

<a id="elog-20261126-fixed-baseline-variable-depth-wave"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Add variable-depth Wave with fixed row baselines

- Added the separate production style **Variable-depth Wave - fixed
  baselines** (`waves_fixed`). Every row keeps `baseline_i = y0 + i * pitch`;
  smoothed scene depth drives row-specific amplitude, phase, and winding rate,
  so visible instantaneous gaps vary by design.
- Equal rows remain safe through a half-pitch amplitude bound plus exact
  finite-segment pen-envelope checks. A failed pair is damped locally rather
  than reducing the complete image. Zero depth collapses every row onto its
  straight baseline.
- The style retains row-lock bed compensation and the explicit-row shared
  rotating-bed A schedule. Final scaled geometry is checked again before
  planning, and the fixed-baseline self-screened path avoids imported-outline
  pen-width shrink that could narrow the configured physical clearance.
- Wave rows now carry their baseline point and policy through SVG output,
  Y flip, artwork scaling, pen offsets, clipping, path reversal, planning,
  overdraw, and G-code emission. Fixed-baseline G-code records the final fitted
  pitch, origin, row count, screen angle, and per-contour row metadata.
- Set manifest version 5 separates the pre-fit tab pitch from the final
  measured baseline pitch. The regression reproducing the known `1.21 mm`
  recipe records the actual `2.129 mm` final pitch and `1.7595x` fit scale.
- `check_cmyk_wave_spacing.py` now validates fixed uniform baselines, varied
  row envelopes, final pen clearance, row-lock identity, and any shared A
  schedule while continuing to enforce exact instantaneous gaps for
  `waves_even`.
- Added the four-patch `cmyk-variable-depth-wave-coupon.gcode` comparison:
  XY-only and Xθ/Yθ at `3.36/4.20 mm` on a 0-degree screen. Physical
  inspection after one HOME + REGISTER remains the acceptance gate.
- The regenerated coupon strict motion check passes with `3,665` drawing
  moves, a `1.72 deg` maximum drawing-bed step, `500 motor deg/s` peak A
  rate, no rotated pen-up `G0`, and `0.015 mm` worst bounded bed path bow.
- Complete converter discovery passes `662` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261126-013`;
  `docs/changes/windows-software/2026/2026-11-26-fixed-baseline-variable-depth-wave.md`.
- Category: windows-software, hardware, cmyk, wave-screen, fixed-baselines,
  variable-depth, row-lock, x-theta, manifest, final-machine-coordinates,
  physical-validation-pending.

<a id="elog-20261126-wave-row-pitch-ui-preflight"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Block saves that do not guarantee Wave row pitch

- A printed legacy Wave layer visibly crowded although the selected bed mesh was
  active. The job used `waves_zero`, raw compensation, and planner-optimized
  rows, so no part of that configuration guaranteed equidistant paper rows.
- The old UI exposed only a muted pass-summary sentence, allowed Save, and then
  reported a green identity/reach overlay as `PASS`. That overlay never checked
  row spacing.
- The CMYK Screen group now has a full-width red/amber/green **Row-pitch
  status**. Unsafe Wave configurations are rejected before background planning;
  final-analysis and write-time preflight repeat the gate and require the
  row-lock and shared-A G-code headers when applicable.
- A controlled comparison can still be produced only after checking **Allow
  nonuniform Wave diagnostic output**. That permission turns the status amber
  and is not persisted in the image recipe.
- Preflight exposed a pen-offset defect: translating a Wave layer discarded its
  `data-wave-row` tags. Translation now preserves the contour type, so the
  offset ink retains the shared row schedule.
- The set manifest records `row_pitch_preflight`. The post-save overlay is now
  labelled identity/reach and records that narrower scope.
- New UI and output regressions cover red legacy blocking, explicit amber
  override, green equidistant output, missing final G-code headers, manifest
  status, and pen-offset tag preservation.
- The affected CMYK, overlay, rotating-row, and spacing modules pass `123`
  tests. Complete converter discovery passes `648` with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261126-012`;
  `docs/changes/windows-software/2026/2026-11-26-wave-row-pitch-ui-preflight.md`.
- Category: windows-software, cmyk, wave-screen, row-spacing, row-lock,
  preflight, save-guard, user-interface, pen-offset.

<a id="elog-20261126-direct-ethernet-host-address-recovery"></a>
### 🟩 2026-11-26 - RP23CNC-SOFTWARE/WINDOWS-SOFTWARE/HARDWARE/VERIFIED - Restore direct Ethernet after host-address loss

- ioSender had again opened with the zero-byte `App.config` warning. The
  validated 5,001-byte backup restored the target `10.10.10.2:23` and both
  macros with matching SHA-256.
- The sender then raised `CurrentDomainException` because the controller could
  not be reached. This was a transport failure, not a second configuration
  corruption.
- `Ethernet 3` remained physically connected at 10 Mbps full duplex, but the
  host lost its `10.10.10.0/24` address. A fresh `10.10.10.1/24` assignment
  reported `AddressState Invalid` and did not persist.
- Assigning `10.10.10.100/24` produced a `Preferred` address. The controller
  responded to ping at `10.10.10.2` in 1 ms over two of two packets, TCP port
  23 connected, and ioSender returned to `IDLE` with both macros visible.
- The controller address and persistent network settings were not changed.
  Host `.1` failed independently; `.1` did not answer ping afterward and had
  an incomplete neighbor entry.
- After the next reboot, verify that `.100` remains preferred. P100 macro
  upload and the repeat center-magnet check remain pending.
- Evidence: `RPSW-20261126-001`;
  `docs/changes/rp23cnc-software/2026/2026-11-26-direct-ethernet-host-address-recovery.md`;
  `docs/report/lab-notes/2026-11-26-direct-ethernet-host-address-recovery.md`;
  `firmware/grblhal/config/ethernet.md`.
- Category: rp23cnc-software, windows-software, hardware, ioSender,
  Ethernet, W5500, static-IP, network-recovery, App.config.

<a id="elog-20261126-save-cmyk-image-defaults"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Save CMYK defaults for the current image

- The tuned CMYK screenshots already mapped to the per-image version-2 layout
  sidecar, but that sidecar was written only on close or artwork switch.
- The CMYK Image group now has **Save defaults for this image**, which
  immediately writes the complete image-specific recipe and placement through
  the existing atomic layout writer.
- The recipe includes image controls and weights, screen/pitch/wave options,
  levels, overdraw, pen and tolerance controls, mark cap, seed, Row order,
  kinematics/center hold, pen and measured offsets, layer selections,
  calibration state, page/margin/Artwork scale, registration, and placement.
- Successful writes log the exact `.theta-layout.json` path. Reopening that
  image restores the stored settings automatically.
- A regression applies the screenshot values, saves with the new button,
  verifies the sidecar, mutates controls, restores, and checks the original
  values return.
- The complete generator and CMYK modules pass `153` tests with one expected
  OpenGL-context skip. Complete converter discovery passes `643` with one
  expected OpenGL-context skip, and Python compilation passes.
- Evidence: `WSW-20261126-011`;
  `docs/changes/windows-software/2026/2026-11-26-save-cmyk-image-defaults.md`.
- Category: windows-software, cmyk, image-defaults, artwork-layout, sidecar,
  recipe, restore, user-interface.

<a id="elog-20261126-post-save-cmyk-overlay-audit"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Add a post-save CMYK G-code overlay audit

- CMYK Save now reads the four selected G-code files back from disk after
  writing them and produces `<name>-overlay.png` plus
  `<name>-overlay.json`.
- The image places every pen-down path in one G54 machine frame, with raw reach,
  effective planning circle, center axes, and per-ink bounding boxes. The JSON
  records pass/fail, cross-file identity, errors, bounds, centers, maximum
  path/ink radii, row angles, and source paths.
- The post-save audit independently revalidates G54 center, compensation
  fingerprint, reach/reserves/planning radius, and expected Wave row angles.
  A mismatch renders a BLOCKED diagnostic overlay and reports the failure
  without deleting files already written.
- The CMYK set manifest includes the overlay audit. Dense paths are decimated
  only in the rendered bitmap; all parsed segments contribute to metrics.
- Tests cover a matching four-ink set, a mismatched frame diagnostic overlay,
  Save integration, and manifest linkage.
- The complete affected CMYK, generator, reach, identity, and overlay modules
  pass `162` tests with one expected OpenGL-context skip. Complete converter
  discovery passes `642` with one expected OpenGL-context skip, and Python
  compilation passes.
- Evidence: `WSW-20261126-010`;
  `docs/changes/windows-software/2026/2026-11-26-post-save-cmyk-overlay-audit.md`.
- Category: windows-software, cmyk, gcode, overlay, post-save,
  bounding-envelope, identity, audit, visualization.

<a id="elog-20261126-harden-cmyk-reach-and-set-identity"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Harden CMYK reach and set identity

- The audit found that clipping happened before bed compensation and on the
  tool centreline only. A valid `180 mm` boundary point could therefore reach
  about `180.64 mm` after compensation, with a further unguarded pen-radius
  extension.
- Planning now reserves the profile's maximum correction and half the physical
  pen width before clipping. The completed program text is re-read before
  release and rejected if the final path plus ink envelope exceeds the
  configured reach.
- G-code headers record the reach, compensation reserve, pen-radius reserve,
  effective planning radius, frame center, profile fingerprint, and Wave row
  angle where applicable.
- Preview Fit inside/Fill bed and the over-scale warning use that same reduced
  planning envelope, so the safety reserve is visible instead of appearing as
  unexplained clipping.
- CMYK planning validates the whole set before results are released. G54 frame
  center, profile fingerprint, reach guard, reserves, and planning radius must
  match across inks; Wave row-locked sets must also match the configured screen
  angle for every channel.
- The set manifest records each program identity with the output hashes. G53
  end-of-print park commands remain outside the G54 bed-envelope check.
- Focused reach and set-identity tests pass, including compensated edge
  artwork, uncompensated pen-envelope reservation, synthetic over-reach
  rejection, frame/profile/row-angle mismatch rejection, and worker-level
  failure before a mismatched set reaches Save.
- The complete affected CMYK, generator, compensation, placement, reach, and
  identity modules pass `211` tests with one expected OpenGL-context skip.
  Complete converter discovery passes `639` with one expected OpenGL-context
  skip, and Python compilation passes for the changed modules.
- Evidence: `WSW-20261126-009`;
  `docs/changes/windows-software/2026/2026-11-26-harden-cmyk-reach-and-set-identity.md`.
- Category: windows-software, hardware, cmyk, bed-compensation, machine-reach,
  pen-envelope, preflight, set-identity, g54, row-lock, safety.

<a id="elog-20261126-cmyk-match-pen-wave-clearance"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Make Match pen satisfy Wave clearance

- The screenshot showed the operator already at `0.90 mm` pen and `80 %`
  Artwork scale, with **Match pen** reporting `1.13 mm` Dot pitch. That is
  only `0.90 mm` on paper, while Wave rows require `1.15 mm` centre-line
  clearance including the `0.25 mm` edge gap, so Preview correctly rejected
  the geometry.
- **Match pen** now targets pen width for ordinary screens and pen width plus
  the Wave edge gap for Wave styles, divided by the active Artwork scale. The
  same screenshot configuration now resolves to `1.44 mm` pitch and `1.15 mm`
  on-paper clearance.
- The status and effective-pitch readout report the screen's actual clearance
  rather than describing every style as touching at one pen width.
- Preview build exceptions now open as **Preview failed** instead of the
  misleading **Preview needs artwork**.
- Focused regressions cover ordinary-target compatibility, Wave clearance, and
  a complete CMYK preview build from the matched setting.
- A screenshot-state regression confirms **Fit inside** contains the matched
  page inside the configured reach.
- The complete CMYK and generator modules pass `151` tests with one expected
  OpenGL-context skip. Complete converter discovery passes `631` with one
  expected OpenGL-context skip, and Python compilation passes.
- Evidence: `WSW-20261126-008`;
  `docs/changes/windows-software/2026/2026-11-26-cmyk-match-pen-wave-clearance.md`.
- Category: windows-software, cmyk, wave-screen, pen-clearance, dot-pitch,
  preview, error-message, regression.

<a id="elog-20261126-cmyk-scale-centering"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Keep CMYK artwork scale effective and centered

- The operator reported that changing CMYK **Artwork scale** had no visible
  effect after bed fit was enabled, and requested centered-by-default artwork
  with later placement edits still available.
- Bed fit had measured the already-scaled content bounds, so changing the local
  scale and fitting those new bounds cancelled the visual change. The fit also
  changed the global scale after the CMYK page-center anchor had been
  calculated, mixing scaled contours with an unscaled frame anchor.
- A generator can now expose a stable unscaled `fit_frame_mm`. CMYK uses its
  page rectangle and updates the matching page-center anchor whenever bed fit
  changes the global scale.
- New artwork without a saved layout now resets placement to `(0, 0)` instead
  of inheriting the previous file's offset. Valid layout sidecars still restore
  deliberate drag/offset adjustments.
- Focused regressions cover scale-independent page fitting, true page-center
  coordinates, and centered import after a prior nonzero placement.
- The complete generator, CMYK, and placement modules pass `154` tests with
  one expected OpenGL-context skip. Complete converter discovery passes `628`
  with one expected OpenGL-context skip, and Python compilation passes.
- Evidence: `WSW-20261126-007`;
  `docs/changes/windows-software/2026/2026-11-26-cmyk-scale-centering.md`.
- Category: windows-software, cmyk, artwork-scale, bed-fit, auto-center,
  placement, generator-tabs, regression.

<a id="elog-20261126-generator-fit-handoff"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Honor bed fits for generator artwork

- The operator reported that the processed image could not be fitted into the
  drawable area. `settings_for_source()` forced every generator page back to
  manual scale `1.0`, so the global **Fit inside** and **Fill bed** actions
  were discarded before Preview and Save.
- CMYK now opts into the global bed-fit policy by default. Other generator
  pages retain manual 1:1 unless the operator explicitly selects an auto fit
  while that generator is active; the opt-in is tracked per tab and clears
  when Manual is selected.
- A focused regression confirms the CMYK bounds scale inside the configured
  reach, Manual restores 1:1, and an explicit fit does not affect a different
  generator tab.
- The complete generator suite passes `42` tests with one expected
  OpenGL-context skip. Related CMYK, calibration-sheet, and preview modules
  pass `144`, and complete converter discovery passes `625` with one expected
  OpenGL-context skip. Python compilation passes.
- The restored safe default remains `180 mm` reach (`14.173 in` diameter).
  The `368.3 mm` / `14.5 in` stock-limited circle still requires the separate
  `184.15 mm` reach decision and live HOME + REGISTER verification documented
  in `ADR-012`.
- Evidence: `WSW-20261126-006`;
  `docs/changes/windows-software/2026/2026-11-26-generator-fit-handoff.md`.
- Category: windows-software, generator-tabs, cmyk, fit-inside, fill-bed,
  preview, printable-area, regression.

<a id="elog-20261126-revert-pre-reddit-converter"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Revert the converter to its pre-Reddit baseline

- The owner reported that the converter had been unstable since the attempt to
  reproduce the Reddit user's CMYK image and directed a return to the state
  before that work was mentioned.
- The first Reddit-inspired commit is `4c44fc5` (`Add edge-flow CMYK
  streamlines`), dated 2026-11-22. Its parent, `2a52202`, is the rollback
  boundary.
- `software/` and `tools/cmyk_calibrate.py` were restored to `2a52202`;
  `tools/export_cmyk_headless.py` was removed. Converter-facing sections of
  the handoff, interface, and CMYK calibration documents were restored to the
  same baseline.
- Unrelated P100 registration changes, firmware, hardware evidence, bed meshes,
  and pre-existing user files were not reverted.
- Focused CMYK, calibration-sheet, generator-tab, Plotterfun, and preview tests
  pass `186` with one expected OpenGL-context skip. The host's `python`
  command is a Microsoft Store stub, so verification used `py -3.13`.
- The complete restored converter discovery passes `623` tests with one
  expected OpenGL-context skip.
- Documentation indexing rebuilt five indexes from `556` notes. The first
  check found one historical link to the removed headless exporter; that link
  was converted to plain code and the final check passed.
- The rollback deliberately removes later converter work committed during the
  Reddit-era sequence, including post-compensation reach guarding,
  post-planner screen chaining, the adaptive CMYK workspace, and embedded
  Plotterfun Extended. Those remain recoverable from Git history and require
  separate reintroduction and validation if wanted.
- Evidence: `WSW-20261126-005`;
  `docs/changes/windows-software/2026/2026-11-26-revert-pre-reddit-converter.md`.
- Category: windows-software, rollback, cmyk, reddit-reference, edge-flow,
  app-stability, regression.

<a id="elog-20261126-cmyk-photo-fill-bed-default"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Fill the bed by default for CMYK Photo

- The machine circles were correct, but `settings_for_source()` forced every
  generator tab back to manual scale `1.0`. A 200 mm CMYK page therefore
  occupied only about half of the 368.3 mm stock-limited drawing circle.
- CMYK Photo now opts into the global generator bed-fit policy. Its default
  **Fill bed** scales generated bounds to the drawable diameter; **Fit inside**
  keeps the complete artwork inside; **Manual** remains 1:1. Other generator
  tabs retain their intentional page-specific behavior.
- A 250 mm Golden Sunset export now reaches `183.10-183.41 mm` maximum XY
  radius instead of `174.21-174.36 mm`. The four programs remain transactional
  and pass the strict motion checker.
- Complete converter discovery passes `759` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261126-004`;
  `docs/changes/windows-software/2026/2026-11-26-cmyk-photo-fill-bed-default.md`.
- Category: windows-software, cmyk, fill-bed, generator-tabs, printable-area,
  artwork-scale.

<a id="elog-20261126-bed-stock-tape-geometry"></a>
### 🟨 2026-11-26 - HARDWARE/WINDOWS SOFTWARE/IMPLEMENTED - Separate bed, stock, and tape geometry

- The project owner corrected the physical dimensions: the rotating bed is
  `18 in`, the round paper stock is `15 in`, and the intended drawing circle is
  `14.5 in`. The 0.5-inch diameter difference is a 0.25-inch tape border on
  every stock edge.
- The converter previously used the paper-stock diameter as `Bed dia`, so its
  outer Preview circle was 15 inches rather than the physical 18-inch bed. It
  also described 14.5 inches as rim-clear while the 180 mm cap reduced the
  actual drawing circle to 14.173 inches.
- `bed_diameter_mm` now means the physical bed (`457.2 mm`). New
  `stock_diameter_mm` means the paper (`381.0 mm`), and the shared margin field
  is labeled **Stock margin mm** (`6.35 mm`). Clipping uses the stock radius;
  the physical bed continues to own machine geometry and safe parking.
- Preview now draws three circles: the 18-inch bed, 15-inch stock, and
  reachable drawing area. With the new defaults the drawing circle is
  `368.3 mm` / `14.5 in`.
- The owner-specified reach is `184.15 mm`. Regenerated compensation profile
  `745e3d264cc5` retains all 728 measured samples and corrections from
  `18bfb4ed1c33` and changes only declared coverage from 180 to 184.15 mm.
  Maximum correction remains `1.141625 mm`; boundary correction at the new
  radius is `1.105188 mm`, below the 5 mm limit.
- The outer `19.05 mm` compensation annulus remains extrapolated. The wider
  default reach also exceeds the prior conservative 180 mm setting, so a
  production full-disc run requires a fresh HOME + REGISTER check of the live
  +Y envelope and physical tape/drag-chain clearance.
- Complete converter discovery passes `758` tests with one expected
  OpenGL-context skip. A real Golden Sunset CMYK export publishes all four
  files transactionally and passes strict motion checks; maximum drawing-step
  rotation is `6.80 deg` against the `15 deg` cap. Physical full-disc
  validation remains open.
- Evidence: `HW-20261126-001`; `ADR-012`;
  `docs/changes/hardware/2026/2026-11-26-separate-bed-stock-tape-geometry.md`.
- Category: hardware, windows-software, rotating-bed, paper-stock, tape-margin,
  printable-area, bed-compensation, gantry-reach, physical-validation-pending.

<a id="elog-20261126-continuous-precision-cmyk-strokes"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Chain precision CMYK cells into continuous strokes

- The precision process screen returned tagged `ScreenTrail` marks, so the
  conservative pre-planner joiner treated every cell mark as preserved tagged
  geometry and joined none of them. Only the later post-planner pass could
  reduce the path, leaving many marker dashes and M3/M5 cycles.
- Process-area marks are now converted to ordinary chain input for the local
  **Keep pen down** pass, then wrapped back as `ScreenTrail` for ink preview and
  post-planner chaining. Wave, TSP, and other tagged output remain unchanged.
- The precision recipe derives its connector radius as three resolved process
  cells and rounds to the control's `0.5 mm` step. At the controlled `0.98 mm`
  cell pitch this is `3.0 mm`; a different pen or scale changes it
  proportionally.
- On the Golden Sunset set, pre-planner chains reduce the raw C/M/Y/K plate
  marks from `13071/23285/26242/12406` to `738/707/656/840`. Exact programs
  emit `637/600/548/737` M3 sequences, `2522` total, versus the prior checked-in
  `19703`. The pen-cycle count falls `87.2 %`.
- The regenerated comparison retains the three faces, eyes, glasses, smiles,
  clothing, and tree/lantern structure as continuous linework rather than
  isolated cell dashes. Visible bridge ink increases local density, which is
  the intended speed tradeoff and remains controlled by **Keep pen down**.
- Four-program transactional export, manifest consistency, page bounds, and
  workflow validation pass. `check_gcode_motion.py --strict` passes all files;
  largest drawing-step rotation is `6.80 deg` against `15 deg`, largest A
  demand is `280 motor deg/s` against `500`, and there is no bare rotating
  `G0`.
- Focused general-CMYK verification passes `179` tests and complete converter
  discovery passes `757` with one expected OpenGL-context skip. Python
  compilation passes. Physical four-pass hue, density, registration, drag, and
  elapsed time remain unverified.
- Evidence: `WSW-20261126-003`;
  `docs/changes/windows-software/2026/2026-11-26-continuous-precision-cmyk-strokes.md`.
- Category: windows-software, cmyk, precision-screen, pen-down, path-chaining,
  continuous, toolpath-efficiency, physical-validation-pending.

<a id="elog-20261126-precision-cmyk-skin-and-teeth"></a>
### 🟨 2026-11-26 - WINDOWS SOFTWARE/IMPLEMENTED - Correct precision CMYK skin and facial detail

- The 2026-11-25 Golden Sunset precision set was rejected as a color candidate.
  The headless comparison mapped the C/M/Y/K transmittance matrix onto the
  Y/M/C/K print layers, so Yellow received Cyan's blue absorption and Cyan
  received Yellow's response. A representative face patch moved from
  `[207, 131, 104]` to `[147, 127, 173]`, approximately `-60 Red / +69 Blue`.
- The source comparison panel had also stretched across the page while the
  process render retained the `5 mm` margin. Both now share the same
  aspect-fit page geometry. This changed only evidence rendering; G-code
  registration, page placement, Y/M/C/K order, transactional publication, and
  bed compensation were preserved.
- Correcting color exposed a second failure: the precision recipe inherited
  auto levels and used brightness/saturation/contrast `112/92/118 %`, gamma
  `1.05`, GCR `28 %`, and M/Y/K weights `95/90/30 %`. The selected controls are
  now auto levels off, `100/106/122 %`, gamma `1.00`, GCR `65 %`, a `60 % /
  1.50 mm` unsharp mask, and all four weights at `100 %`.
- Precision marks now move toward each ink's local tone centroid within the
  cell. A cell can remain paper when a broad positive highlight covers at least
  `40 %` of its footprint with local detail `>= 0.16` and scene luma `>= 0.45`.
  This preserves eyes, glasses, smile boundaries, and tooth bands better than
  the prior center-only cell marks.
- Five representative skin patches improve from about `9.9` to `8.4` mean RGB
  levels of error after correct rendering. Mean eye/mouth gradient correlation
  rises from about `0.097` to `0.140`. A `387175`-byte three-face crop keeps
  the three smiles and white tooth bands visible without the violet cast.
- A blanket maximum-pixel highlight knockout removed `35-46 %` of marks and
  destroyed facial structure. Joint 16-state color quantization reduced Cyan
  coverage from about `19 %` to `7 %`; coherent and edge-streamline Black
  overlays darkened skin without recovering the child's tooth gaps. All were
  rejected in favor of the area-gated highlight and centroid shift.
- The regenerated set is deterministic. Y/M/C/K mark counts are
  `26250/23293/13079/12414` (`75036` total); the submitted `0.35 mm` pitch
  resolves to `0.987654 mm`; maximum XY radii remain below `174.41 mm`; and
  workflow validation reports no issues. Manifest and verification now retain
  the resolved pitch and detail settings.
- `tools/check_gcode_motion.py --strict` passes all four programs. Largest
  per-move bed rotation is `2.05 deg`; largest A demand is `269 motor deg/s`;
  every program has zero over-tolerance moves at `0.05 mm` and no bare `G0`
  rotation.
- Focused CMYK edge-flow, tab, and headless paths pass `111` tests. Physical
  paper validation remains unavailable, so hue, density, registration, drag,
  elapsed time, overprint texture, and sub-pen tooth separation remain open.
  The complete focused CMYK suite passes `177`; converter discovery passes
  `755` tests with one expected OpenGL-context skip; Python compilation passes.
- Evidence: `WSW-20261126-002`;
  `docs/changes/windows-software/2026/2026-11-26-precision-cmyk-skin-and-teeth.md`;
  `samples/gcode/fam-precision-2026-11-25/Golden Sunset Winter Family
  Selfie-cmyk-verification.json`.
- Category: windows-software, cmyk, precision-screen, color-rendering, skin,
  facial-detail, teeth, highlight-preservation, headless-export, deterministic,
  physical-validation-pending.

<a id="elog-20261125-headless-precision-cmyk-export"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/VERIFIED DIGITALLY - Export the precision CMYK milestone headlessly

- The visible Qt workflow was blocked at an approval gate. The new
  `tools/export_cmyk_headless.py` instead loads the real application module
  offscreen, selects **CMYK Photo**, applies the process workflow preset,
  calls `build_svg()` and `save_all()`, and publishes through
  `MainWindow.export_program_set`. No replacement SVG or G-code is synthesized.
- The Golden Sunset set uses a `250 mm` page, `5 mm` margin, `0.90 mm` pen,
  requested `0.35 mm` pitch, `0.05 mm` tolerance, seed `7`, and `800000`
  marks-per-ink cap. The pen floor resolves the process grid to `0.99 mm`
  spacing and `0.98765 mm` actual axis pitch over `240 mm`.
- The final set is
  `samples/gcode/fam-precision-2026-11-25/`. It contains numbered
  `01-yellow`, `02-magenta`, `03-cyan`, and `04-black` programs plus a
  version-8 manifest, verification report, and `544895`-byte comparison JPEG.
  Mark counts are `23923 / 23024 / 16271 / 1683`, `64901` total.
- All programs contain `G21/G90/G94/G17/G54`, end with `M2` after pen clear,
  share one frame/theta/feed/reach/compensation header, and report a complete
  transactional set with matching identity and successful motion preflight.
  Layer extents are `0.400 .. 249.600 mm`; maximum final G54 radius is
  `174.383 mm` against `180 mm`; over-tolerance moves are `0` at `0.05 mm`.
- Two complete application exports produced identical program bytes and
  identical manifests after excluding `created`. `check_gcode_motion.py
  --strict` passes all four files; the largest bed step is `2.06 deg` and the
  largest A rate is `269 motor deg/s`.
- The comparison preview now re-applies the complete precision recipe and
  changes only the screen style. Its verification records matching page,
  margin, placement, registration, pen order, scale, pen width, seed, image
  controls, and channel weights, so the visual difference is not confounded by
  a second auto-exposure recipe.
- Compared with the earlier coherent-flow Golden Sunset set, total marks increase
  from `9147` to `64901`, over-tolerance moves fall from `30` at `0.10 mm` to
  `0` at `0.05 mm`, and maximum per-move bed rotation falls from `9.434` to
  `2.060 deg`. The one inspected controlled contact sheet keeps all three
  faces, eyes, glasses, and hair readable; the coherent panel remains dense
  blue contour texture. Individual teeth are not yet distinguishable at this
  scale, so teeth visibility remains an explicit product decision rather than
  a claimed pass.
- The first headless wait assumed the tab's cached analysis key survived
  worker teardown. The save was complete while that check was already false.
  The driver now waits for the explicit saved result plus all five transaction
  targets. A `50 mm` smoke export caught the mistake before the full run.
- Focused CMYK separation, image, screen, wave, contract, tab, and headless
  tests passed `173` tests. Complete converter discovery passed `750` tests in
  `220.256 s` with one expected OpenGL-context skip.
- No paper set was run. Paper hue, density, overprint texture, registration,
  drag, and elapsed time remain physical validation work.
- Evidence: `WSW-20261125-013`;
  `docs/changes/windows-software/2026/2026-11-25-headless-precision-cmyk-export.md`;
  `samples/gcode/fam-precision-2026-11-25/Golden Sunset Winter Family
  Selfie-cmyk-verification.json`.
- Category: windows-software, cmyk, process-color, headless, deterministic,
  transactional-export, verification, facial-detail,
  physical-validation-pending.

<a id="elog-20261125-stabilize-process-color-area-screen"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Stabilize the precision process-color screen

- The uncommitted precision process renderer reduced a uniform `15 %`
  single-ink target to no marks because its 16-colour whole-cell RGB palette
  chose paper as the nearest state. Short angled marks also crossed the page
  edge by up to `0.0556 mm` in the isolated-channel probe.
- The original diffusion also processed a complete row before adding its
  horizontal errors, so errors created earlier in the row never affected later
  pixels. Independent per-plate coverage made that mistake visible immediately.
- C/M/Y/K coverage now uses deterministic channel-specific serpentine
  Floyd-Steinberg diffusion one pixel at a time. The resulting subset selects
  shared-tensor-oriented marks, Black edge structure can raise K, every
  endpoint is clipped to the page, and pitch growth enforces each plate's mark
  cap. Auto uses the flow-guided exposure window and treats process-cell
  coverage as the calibrated plate fields directly.
- Requested `15/35/55/25 %` plate levels now render at
  `14.44/34.56/55.00/24.75 %`. Pure-channel boundary cases remain within
  `[0, 40] mm` after `3x` overdraw, and a `100`-mark cap resolves to a
  `94`-mark maximum instead of truncation.
- A deterministic per-pixel threshold jitter decorrelates the four plate
  lattices. A three-ink `50 %` mixture now reproduces the continuous multiply
  model within `1.56/255` in its worst mean RGB channel; identical or
  complementary binary lattices were off by more than `25/255` before that
  change.
- Set manifests move to version 8 with process-cell pitch and edge-threshold
  fields. The stage is labelled **Screen geometry and spacing**, and flow styles
  now document the `1.10` pen-width minimum pitch. The marks control accepts
  the recipe's `800000` value, which previously clamped to `200000`, and the
  recipe uses the control's `0.05 mm` tolerance floor.
- Focused CMYK tests pass `170`; complete converter discovery passes `747`
  tests with one expected OpenGL-context skip. Python compilation passes.
  No paper contact sheet was created or inspected.
- Four-pass paper comparison remains required for process-screen hue, density,
  light tints, overprint texture, keylines, connectors, registration, and
  elapsed time.
- Evidence: `WSW-20261125-012`;
  `docs/changes/windows-software/2026/2026-11-25-stabilize-process-color-area-screen.md`.
- Category: windows-software, cmyk, process-color, error-diffusion,
  structure-tensor, fine-detail, mark-limit, geometry, manifest.

<a id="elog-20261125-expose-cmyk-flow-coverage-controls"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Expose coherent flow and coverage controls

- The adaptive CMYK requirement calls for independent geometric density,
  per-ink coverage, color continuity, Black keyline behavior, shadow-layer
  thresholds, tone-gap bridging, and adjacent chaining. The coherent renderer
  still held a `6 mm` ink-plane window, `72 %` secondary-ink threshold,
  `40/90 %` shadow boundaries, `25 %` color separation, and a bridge coupled
  to the adjacent chain gap.
- The flow stage now owns the first/final shadow thresholds. The ink stage owns
  **Ink-plane hold**, **Secondary ink mix**, and **Colour edge separation**.
  The path stage owns the independent **Tone-gap bridge** and the existing
  adjacent **Pen-down chain**.
- Shadow thresholds normalize into ascending order. Layer zero remains the
  coherent base network; the first/final values locate additional scene-depth
  families and remain disabled for styles that do not use that model.
- The tone bridge now follows only the same traced streamline and no longer
  inherits the adjacent path-chain distance. Recommended coherent defaults
  remain a `4 mm` local bridge, while comparison recipes explicitly select
  their historical topology.
- The layer cache key now includes keylines and all new controls. This also
  fixed the prior omission of the keyline toggle itself from the cache key.
- Artwork recipes persist every new field with backward-compatible defaults.
  Set manifests move to version 7 and record shadow thresholds, keyline
  separation, coherent hold/mix, and the independent tone bridge.
- Focused CMYK/workflow tests pass `112`; the broader CMYK/workflow/generator
  subset passes `225` in `37.861 s`; complete converter discovery passes `738`
  tests in `137.598 s`. Each broader run has the expected OpenGL-context skip.
- Legacy per-ink shadow thresholds were intentionally not rewritten: that mode
  uses a different historical ladder. Keyline confidence thresholds also
  remain internal. Physical four-pass evidence is still required to choose
  final continuity, density, and connector values.
- Evidence: `WSW-20261125-011`;
  `docs/changes/windows-software/2026/2026-11-25-expose-cmyk-flow-coverage-controls.md`.
- Category: windows-software, cmyk, coherent-color-flow, shadow-layers,
  color-continuity, keylines, tone-bridge, chaining, manifest.

<a id="elog-20261125-cmyk-stage-workspace"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Add the adaptive CMYK stage workspace

- The owner's adaptive-flow contract requires composition, image preparation,
  separation, direction-field, streamline, ink-assignment, path, motion, and
  export stages to expose their own settings, preview/diagnostic, validation,
  and cache identity. The prior guided page and Advanced tuner were complete
  but presented one long form and one undifferentiated cache key.
- CMYK Photo now has a persistent nine-stage rail. A stage filters the existing
  advanced groups instead of duplicating controls, shows its input/output/
  validation/cache contract, and provides **Reset stage** and **Lock auto**.
  Locked stages keep manually chosen values through Auto, recommended defaults,
  quick guided defaults, and complete recipe presets.
- Four complete recipes remain available from the rail: recommended coherent
  portrait, per-ink Edge-flow comparison, stochastic shared-flow experiment,
  and line-screen speed comparison. The one-click **Create 4 G-code files**
  path remains independent and immediate.
- The selected stage and locks persist in the artwork recipe. Set manifests
  move to version 6 and record current stage, lock list, per-stage settings
  SHA-256 hashes, and available diagnostics.
- The Direction stage now opens a rendered structure-field diagnostic. Hue is
  the undirected image tangent with a 180-degree repeat, brightness is
  guidance confidence, and white marks high-confidence keyline structure.
  Forced opposite-gradient input renders the same colours, providing direct
  coverage for eigenvector sign ambiguity.
- The stage split exposed that hiding groups reduced the advanced pane's
  minimum width and broke the established wide-control layout. The tab now
  keeps the full pre-filter width while showing one stage at a time.
- Focused stage/CMYK tests pass `108`; the broader CMYK/workflow/generator
  subset passes `221` in `35.323 s`; complete converter discovery passes `734`
  tests in `140.782 s`. Each broader run has the expected OpenGL-context skip.
- The renderer still uses one combined layer/analysis cache key. Stage hashes
  make dependencies explicit, but materialized per-stage caches and graphical
  diagnostics for every stage remain open roadmap work.
- No physical paper set was printed. Density, color, connector visibility, and
  registration remain physical-validation work.
- Evidence: `WSW-20261125-010`;
  `docs/changes/windows-software/2026/2026-11-25-cmyk-stage-workspace.md`;
  `docs/decisions/ADR-011-cmyk-stage-workspace.md`.
- Category: windows-software, cmyk, workflow, user-interface,
  stage-navigation, structure-tensor, diagnostics, parameter-locks, recipes,
  manifest.

<a id="elog-20261125-transactional-cmyk-set-export"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Publish CMYK sets transactionally

- The owner's adaptive-flow export requirement makes four programs plus one
  versioned manifest a single logical result. Sequential direct writes could
  leave a mixed old/new set or four programs without their calibration and
  hash record if a later write failed.
- All CMYK and generator multi-program targets now use a staged
  same-directory transaction. The exporter flushes every temporary file before
  replacing any target, backs up existing files, and restores them if a commit
  step fails. It returns success only after the complete set commits.
- Guided CMYK restores all four write checkboxes and requires Yellow, Magenta,
  Cyan, and Black. Program records now carry one canonical identity for
  artwork scale, placement, page frame, theta mode/ratio, feed contract, and
  full compensation profile; disagreements block the set.
- The companion manifest is part of the same transaction. Version 5 records
  hashes from the exact staged UTF-8 bytes, a process-ink calibration identity,
  the canonical set-identity hash, and explicit whole-set verification fields.
- Transaction regressions force both staging and commit failures and prove the
  prior set is restored byte-for-byte. Unsafe/duplicate labels, guided
  four-ink restoration, and mismatched ink contracts are rejected.
- The focused CMYK suite including the new exporter passes `168` tests in
  `29.397 s`; the expanded CMYK, exporter, and generator-shell subset passes
  `215` tests in `34.918 s`. Complete converter discovery passes `724` tests
  in `137.386 s`; each broader run has one expected OpenGL-context skip. No
  physical plot was run.
- An operating-system crash inside the per-file replacement window can still
  leave retained `.backup` files; cross-file atomicity is logical rollback,
  not a single filesystem primitive. The stage-owned workflow remains a
  separate roadmap milestone.
- Evidence: `WSW-20261125-009`;
  `docs/changes/windows-software/2026/2026-11-25-transactional-cmyk-set-export.md`;
  `docs/decisions/ADR-010-transactional-multiprogram-export.md`.
- Category: windows-software, cmyk, export, transaction, manifest, preflight,
  registration, reproducibility.

<a id="elog-20261125-guided-color-cmyk-photo"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Make native coherent CMYK the guided color path

- The owner reported that the Plotterfun CMYK result had the wrong hue,
  brightness, and contrast and also showed artwork beyond the expected
  14-inch visual boundary. Source review showed that Plotterfun traces each
  process ink independently, unlike the shared structure-tensor geometry
  requested for the reference color workflow.
- **CMYK Photo** now opens in a guided image-led screen with one primary
  **Create 4 G-code files** action. It selects coherent shared-geometry color
  flow, runs automatic color analysis with GCR, previews the four layers, and
  writes numbered `01-yellow`, `02-magenta`, `03-cyan`, and `04-black`
  programs. The complete existing CMYK tuner remains under **Advanced
  settings**.
- The guided page is `250 x 250 mm`; its `176.78 mm` corner radius is inside
  the `177.8 mm` radius of a 14-inch print circle. The shared preview displays
  the reach circles around the image instead of the bare square Plotterfun
  canvas.
- The first guided pass still looked sparse. The revised screen displays the
  source photo immediately in both the card and main canvas, hides the generic
  Preview/playback/fit chrome, and restores it only in advanced mode.
- The full native workflow was exercised on the supplied colorful photo. It
  emitted four nonempty programs with GCR `80 %`; maximum measured XY radius
  was `174.817 mm`. Yellow had `266,988` drawing moves, magenta `136,910`,
  cyan `130,937`, and black `106,191`; every program passed strict Xθ/Yθ
  motion preflight with no bare-rotation rapids.
- Plotterfun Extended remains available as an experimental independent-channel
  comparison and its dashboard description now points to **CMYK Photo** for
  color matching.
- Focused CMYK, guided-workflow, and generator-shell modules pass `121` tests
  with the expected OpenGL-context skip. Complete converter discovery passes
  `719` tests in `151.103 s` with that same skip. Physical hue, density, and
  registration validation remain open.
- Evidence: `WSW-20261125-008`;
  `docs/changes/windows-software/2026/2026-11-25-guided-color-cmyk-photo.md`.
- Category: windows-software, cmyk, color-match, gcr,
  coherent-color-flow, guided-ui, fourteen-inch-bounds, x-theta, y-theta.

<a id="elog-20261125-plotterfun-cmyk-simple-workflow"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Generate four registered CMYK G-code programs from Plotterfun

- The owner reported that Plotterfun Extended was cluttered and asked whether
  the page's blue **Download SVG** button produced four CMYK files. It did not;
  it emitted one combined SVG. The owner then clarified that the useful output
  is four ready-to-run G-code files, one per physical ink, with SVGs used only
  as background intermediates.
- Plotterfun Extended now defaults to a three-step workflow: use the current
  artwork, choose one of seven mark-making styles, then create the Y/M/C/K
  G-code set in one folder. The full upstream sidebar remains behind
  **Advanced controls**.
- The captured page is split by its `yellow`, `magenta`, `cyan`, and `black`
  groups. Internal cyan/yellow paint is normalized to black so the single-pen
  parser cannot discard those process colors as near-white artwork. Every layer
  keeps the page frame, defs, clip paths, and the same four registration
  crosses.
- All four layers use one Plotterfun-specific **Fit inside** transform, then run
  through the main `analyze_program` path. The selected folder receives
  `01-yellow.gcode`, `02-magenta.gcode`, `03-cyan.gcode`, and
  `04-black.gcode`, plus `*-cmyk-set.json`; it receives no SVG clutter. The
  split SVG set remains in the system temporary folder and is referenced by the
  manifest.
- Flow Field keeps its tone-dependent streamline spacing, and Plotterfun's CMYK
  separation keeps K enabled. A live run on the supplied colorful photograph
  produced black `6,311,363` bytes and `106,340` drawing moves versus CMY
  `682,047` / `606,359` / `2,089,190` bytes; this confirms the dark-area pitch
  and gray-component contribution are present in the final K program.
- The first live review exposed a dark-theme contrast failure and a cramped
  embedded preview beside the unused GL pane. The card now uses the application
  palette, simple mode uses the full workspace, and advanced mode restores the
  standard preview.
- The first page-capture bridge returned no JavaScript object through
  QtWebEngine. Returning JSON text fixed readiness and SVG capture. A second
  conversion issue treated Plotterfun's 800 x 600 viewBox as millimetres and
  clipped almost all paths; shared auto-fit corrected the scale.
- Focused Plotterfun split, G-code, and UI tests pass `21` tests. Complete
  converter discovery passes `714` tests in `135.680 s` with one expected
  OpenGL-context skip.
  All four live Flow Field programs pass `check_gcode_motion.py --strict`.
- No physical four-pass overlay has been printed, so registration and final
  color match remain bench-validation risks rather than accepted results.
- Evidence: `WSW-20261125-007`;
  `docs/changes/windows-software/2026/2026-11-25-plotterfun-cmyk-simple-workflow.md`.
- Category: windows-software, plotterfun-extended, cmyk, gcode, registration,
  user-interface, flow-field, tone, gcr, print-workflow.

<a id="elog-20261125-plotterfun-extended-tab"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Embed Plotterfun Extended

- The owner requested direct use of Plotterfun Extended after comparing its
  40-algorithm and CMYK workflows with the converter-native result.
- The production build from `msurguy/plotterfun-extended` commit
  `00bf56dd872db8797486e021c26345929463e985` is now vendored locally and
  exposed as a **Plotterfun Extended** tool at `Ctrl+7`.
- The existing Plotterfun tab and the extended tab share one QtWebEngine host.
  The extended build is served from an ephemeral loopback-only HTTP server
  because its ES-module workers cannot load from `file://`.
- **Use current artwork** exposes only the converter's selected image through
  a same-origin endpoint and injects it into the page's hidden file input. The
  page's current SVG can then be captured back into Convert with **Export SVG
  to plot**.
- The bundle adds about `32.3 MB`; its pinned MIT license and provenance are in
  `plotterfun_extended_NOTICE.md`. The optional Transformers depth runtime was
  removed and replaced by a local luminance-depth proxy, reducing the bundle to
  about `4.9 MB` and avoiding a false-positive Mistral key in generated
  runtime text. `npm audit --omit=dev` reports zero production vulnerabilities.
- An offscreen QtWebEngine load exposed the complete 40-algorithm React UI.
  A visible UI run selected the tool, loaded the Golden Sunset artwork through
  **Use current artwork**, and remained running.
- The first visible embedded run was blank and made export appear unresponsive.
  `qt_debug.log` reported that the top-level OpenGL window was incompatible
  with `QQuickWidget` composition and that no QRhi could be obtained.
- The app now sets `QSG_RHI_BACKEND=opengl` before Qt initialization, enables
  shared OpenGL contexts, and explicitly selects OpenGL for Qt Quick. The
  visible Extended UI then rendered correctly and the redirected Qt stderr was
  clean of QRhi errors.
- Export serialization now checks for an SVG before serializing and shows a
  warning when the page has not produced output.
- An ad-hoc teardown probe also exposed a shutdown access violation; the
  actual full-converter path was exercised after the RHI fix and remained
  stable.
- Complete converter discovery passes `699` tests in `177.008 s` with one
  expected OpenGL-context skip.
- Plotterfun Extended uses independent per-channel CMYK jobs. It remains a
  second workflow for direct comparison and algorithm exploration; it does not
  replace the shared tensor/ink-plane renderer.
- Evidence: `WSW-20261125-006`;
  `docs/changes/windows-software/2026/2026-11-25-plotterfun-extended-tab.md`.
- Category: windows-software, plotterfun-extended, webengine, cmyk,
  flow-field, depth, face-boundary, third-party.

<a id="elog-20261125-coherent-flow-scene-depth-layers"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Gate coherent dark layers by scene depth

- The owner supplied a live coherent-flow preview showing repeated nested
  color contours across bright faces. The renderer was using maximum channel
  coverage for both extra-layer activation and shade compression. Strong
  yellow/magenta coverage therefore made highlights behave like shadows.
- A red regression isolated the bug: at `0.12` scene depth and `0.82` yellow
  coverage, three coherent layers produced `3267.56 mm` of visible yellow
  against `1164.94 mm` for one layer.
- Coherent layer seeding, path acceptance, visible-run gating, and shade
  compression now sample common scene-depth luminance. Additional layers
  interpolate from a `40 %` to `90 %` depth threshold; per-ink Edge-flow keeps
  its existing channel-tone model.
- One- and three-layer output now match within `2 %` at `0.12` and `0.36`
  scene depth. An `0.88`-depth fixture requires more than `1.40x` three-layer
  ink, and compression at that depth grows beyond `1.30x`.
- The full-circle Golden Sunset comparison reduced coherent Black ink length
  from `20,240.4` to `15,412.9 mm`, magenta from `53,670.5` to
  `47,894.6 mm`, and yellow from `81,236.5` to `64,862.5 mm`.
- `msurguy/plotterfun-extended` at
  `00bf56dd872db8797486e021c26345929463e985` was inspected as an external
  cross-check. Its flow-field worker also derives density spacing from source
  brightness and masks transparent pixels, but its CMYK path invokes workers
  independently per channel and does not implement shared tensor-guided ink
  planes. It was used as design evidence only; no source code was copied.
- Focused CMYK Edge-flow, separation, photo, tab, and sheet modules pass `137`
  tests in `38.635 s` with the expected calibration CLI usage text.
- Complete converter discovery passes `694` tests in `154.523 s` with one
  expected OpenGL-context skip.
- Physical density and the best scene-depth thresholds remain unverified.
- Evidence: `WSW-20261125-005`;
  `docs/changes/windows-software/2026/2026-11-25-coherent-flow-scene-depth-layers.md`;
  `tmp/coherent-flow-compare.png`.
- Category: windows-software, cmyk, edge-flow, coherent-color-flow,
  scene-depth, dark-layers, pitch-compression, portrait,
  physical-validation-pending.

<a id="elog-20261125-coherent-color-flow"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Add coherent shared-geometry CMYK color flow

- The owner identified that the reference's long color strokes were not
  reproduced by the existing four independently seeded, path-gated networks.
  Source inspection confirmed the geometry was traced correctly but then
  converted into stochastic `4-8 mm` dashes per ink. On the open Golden Sunset
  selfie with its live layout, `46.6 %` of final paper-space marks were under
  `5 mm` and the mark-length 90th percentile was `16.24 mm`.
- The new **Coherent color flow** style traces one shared geometry per density
  layer. Channel coverage is smoothed over paper-space arc length, keeping a
  dominant ink and an optional close secondary ink as contiguous local color
  planes. Dark layers add offset geometry, and weak areas use cyan 15°,
  magenta 75°, yellow 0°, and black 45° layer fallbacks.
- Black keylines are gated by high tensor confidence and reduce ordinary Black
  weight so dark texture does not become a four-pen or black wash. A
  self-guided edge-preserving filter simplifies source texture before
  sharpening and separation.
- With the same scale, pitch, pen width, smoothing, layer count, and
  compression, the coherent render (with keylines) raised the 90th percentile
  mark length to `29.18 mm`, maximum to `378.80 mm`, and reduced marks below
  `5 mm` to `40.8 %`. The contact sheet is `tmp/coherent-flow-compare.png`.
- The circular PNG uses transparent black RGB outside its subject. The loader
  now composites alpha onto white paper; the prior conversion had been turning
  the entire surround into dense black ink.
- Focused CMYK Edge-flow, separation, photo, and tab tests pass `119`.
- Complete converter discovery passes `692` tests in `135.933 s` with one
  expected OpenGL-context skip.
- The old per-ink and stochastic shared modes remain available. The new style
  is software-selected by **Use recommended photo defaults**, but no physical
  four-pass sheet has selected its final pitch, keyline density, or color-mix
  ratio.
- Evidence: `WSW-20261125-004`;
  `docs/changes/windows-software/2026/2026-11-25-coherent-color-flow.md`.
- Category: windows-software, cmyk, edge-flow, coherent-color-flow,
  streamline, ink-planes, keylines, transparency, portrait,
  physical-validation-pending.

<a id="elog-20261125-edge-flow-density-pitch"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Compress Edge-flow pitch continuously in darker tone

- The owner identified the remaining visual difference: the reference tightens
  the spacing between individual streamlines through gradients and shadows,
  while the converter only added complete darker-tone layers at a fixed base
  pitch.
- Edge-flow now maps local ink tone to a continuous target pitch,
  `base × (1 - compression × tone)`, bounded at `0.9` pen widths. Accepted paths
  seed parallel neighbours normal to their curve at that local distance, and
  occupancy uses the same position-dependent separation.
- The new **Shade compression** control defaults to `60 %` in the
  recommended photo recipe and `65 %` in Fine detail. At `0 %`, candidate order
  is unchanged; the fixed-pitch mark counts exactly match the preceding render.
  Flow layers remain available for additional stepped shadow networks.
- On `IMG_0514.JPG`, `60 %` compression raised fixed-pitch mark counts from
  C/M/Y/K `2,912/2,932/4,837/1,931` to `3,542/3,502/7,113/2,157`. The visual
  comparison is `tmp/edge-flow-variants.png`.
- Focused Edge-flow/tab/sheet tests pass `100`; CMYK photo tests pass `17`;
  complete converter discovery passes `684` tests with one expected
  OpenGL-context skip in `159.951 s`.
- More marks mean more plotting time, and centerlines closer than pen spread can
  merge physically. The best compression for the reference print remains
  unverified until a physical four-pass overlay.
- Evidence: `WSW-20261125-003`;
  `docs/changes/windows-software/2026/2026-11-25-edge-flow-density-pitch.md`.
- Category: windows-software, cmyk, edge-flow, streamline, variable-pitch,
  density, portrait, physical-validation-pending.

<a id="elog-20261125-cmyk-multichannel-edge-flow"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Guide CMYK streamlines with a multichannel image field

- The owner again compared the CMYK render with the reference and reiterated
  the required method: image gradients, a blurred structure tensor, evenly
  spaced streamlines, extra dark-tone layers, and a fixed-angle fallback only
  where structure is unclear.
- The implementation already followed those steps, but its absolute tensor
  floor classified broad facial gradients as noise. On the supplied portrait,
  field diagnostics found a mean guidance weight of only `0.284`, with `14.0%`
  of positions above `0.90`; most broad planes therefore remained on four
  unrelated fallback angles.
- The guide now combines scene luminance with the existing C/M/Y/K tone
  gradients without allocating another full-resolution image. Moderate
  coherent colour and tonal structure keeps the shared edge-tangent direction;
  weak, flat, and incoherent texture still uses each ink's fixed angle.
- Per-ink networks now use shared scene depth to continue the traced form across
  temporary tone gaps while each channel's own tone gates its visible path
  intervals. The four independently saved pen networks, dark-tone layers, and
  experimental shared-coordinate mode remain intact.
- After the change the same portrait field measured mean guidance weight
  `0.681`, median `0.766`, and `42.3%` above `0.90`. Focused Edge-flow/tab tests
  pass `83`; CMYK photo tests pass `17`; complete converter discovery passes
  `683` tests with one expected OpenGL-context skip in `153.902 s`.
- Stronger guidance can bend lines across low-contrast texture, so `Flow
  smoothing` remains the detail/calmness control. Physical four-pass density,
  pen spread, registration, and paper response remain unverified.
- Evidence: `WSW-20261125-002`;
  `docs/changes/windows-software/2026/2026-11-25-cmyk-multichannel-edge-flow.md`;
  `tmp/edge-flow-variants.png`.
- Category: windows-software, cmyk, edge-flow, structure-tensor,
  multichannel, streamline, color-detail, portrait,
  physical-validation-pending.

<a id="elog-20261125-streamline-converter-test-suite"></a>
### 🟨 2026-11-25 - WINDOWS SOFTWARE/IMPLEMENTED - Split and streamline the converter test suite

- The CMYK tests occupied one `4,389`-line module with `147` tests spanning
  separation, image processing, screens, Wave geometry, and Qt UI behavior.
  The test count itself did not consume model context; loading that single file
  did.
- The file is now seven focused modules. A source comparison found all `147`
  original CMYK test names in the split set, with no missing or added names.
- Deterministic setup was reused where safe: one Wave coupon build, four cached
  angle-specific Wave SVG documents, and grouped Qt fixture scenarios. Eight
  fixture-heavy test methods became three subtest methods without dropping
  assertions, reducing discovery from `690` to `682` cases.
- The angle-pitch regression dropped from an instrumented `15.7 s` to `9.7 s`.
  Four preview fixture classes dropped from an instrumented aggregate `53.2 s`
  to `20.6 s`.
- The largest converter test module is now `1,706` lines instead of `4,389`;
  focused CMYK modules range from `108` to `1,069` lines.
- All `147` CMYK tests pass. Complete converter discovery passes `682` tests
  with one expected OpenGL-context skip.
- Quiet commands are documented so passing test names do not flood future agent
  sessions. Buffering the full suite took `185.1 s` and was rejected; the quiet
  unbuffered run took `147.4 s`, compared with `148.6 s` before the refactor.
- Evidence: `WSW-20261125-001`;
  `docs/changes/windows-software/2026/2026-11-25-streamline-converter-test-suite.md`.
- Category: windows-software, tests, performance, context-window, cmyk,
  unittest, maintainability.

<a id="elog-20261124-restore-cmyk-photo-highlight-density"></a>
### 🟨 2026-11-24 - WINDOWS SOFTWARE/IMPLEMENTED - Restore open highlight density in recommended CMYK photos

- The owner's four-pen Golden Sunset render had only `12.3 %` paper in the
  tested face region, with magenta/yellow overlap over `34.3 %` and `25.8 %`
  dark pixels. The 14-inch circular print used a `0.90 mm` pen at a
  `1.20 mm` effective pitch, only `1.33` pen widths between center lines.
- Edge-flow Auto moved that image to brightness `80 %`, contrast `220 %`,
  gamma `0.60`, GCR `90 %`, and `100 %` sharpening. Its coverage-model color
  error did not represent the visually saturated intersections of four
  independently seeded networks.
- The recommended pitch now targets two pen widths with the existing
  `1.2 mm` floor. At the owner's `0.90 mm / 200 %` layout it selects a
  `0.90 mm` source pitch and `1.80 mm` effective pitch. The 14-inch target is
  the existing approximately `360 mm` circular layout inside the `180 mm`
  reach radius.
- The one-click baseline now uses saturation `115 %`, contrast `150 %`,
  brightness `115 %`, gamma `1.10`, GCR `75 %`, and `60 %` sharpening.
  Edge-flow Auto is constrained to brightness `100-140 %`, contrast
  `120-180 %`, saturation `105-120 %`, gamma `1.00-1.30`, and GCR `60-80 %`.
- Adjacent keep-down chaining is limited to `1.0 mm` by the recommended
  action. Short connectors still reduce pen cycles, while endpoints several
  screen rows apart no longer draw long facial ink bridges.
- Two focused regressions failed on the old pitch and Auto behavior and pass
  after the change. All `147` CMYK tab tests pass; complete converter
  discovery passes `690` tests with one expected OpenGL-context skip.
- The fixed 14-inch-equivalent software render kept `42.0 %` paper in the same
  face region, reduced magenta/yellow overlap to `11.1 %`, and reduced dark
  pixels to `6.6 %`. Auto selected brightness `100 %`, contrast `180 %`,
  saturation `120 %`, gamma `1.00`, GCR `80 %`, and `60 %` sharpening.
- No machine motion or physical four-pass sheet was started. Felt-tip spread,
  registration, connector visibility, and elapsed time remain pending.
- Evidence: `WSW-20261124-006`;
  `docs/changes/windows-software/2026/2026-11-24-restore-cmyk-photo-highlight-density.md`.
- Category: windows-software, cmyk, edge-flow, photo-fidelity, ink-density,
  auto-exposure, pen-width, 14-inch, physical-validation-pending.

<a id="elog-20261124-cmyk-face-gradient-diagnosis"></a>
### 🟨 2026-11-24 - WINDOWS SOFTWARE/DIAGNOSED - CMYK face gradient differs through ink density and screen structure

- Compared the Golden Sunset source, the software multiply render of its four
  generated layers, and the public Reddit reference. The subjects and paper
  sizes differ, so exact pixel or colour matching is not a valid target; the
  screening behaviour is still directly comparable.
- In the current face region, the four rendered ink masks cover cyan `14.0 %`,
  magenta `50.6 %`, yellow `65.0 %`, and black `25.3 %`; magenta plus yellow
  overlap covers `34.3 %`. Only `12.3 %` of that region remains paper white.
- A cropped Reddit face region retains `24.8 %` near-white paper-like pixels
  and `14.2 %` dark pixels, versus `13.9 %` and `25.8 %` in the current
  software render. The current result is therefore both darker and more
  heavily overprinted.
- The current recipe uses a `0.90 mm` pen at `1.20 mm` effective pitch, or
  `1.33` pen widths. The reference was plotted on A4 with Stabilo fineliners,
  typically much narrower than the installed pen; the observed open hatching
  is closer to two or more pen widths between centre lines. The absolute
  `1.20 mm` recommended-pitch floor therefore becomes dense on the large pen.
- Auto selected saturation `90 %`, contrast `220 %`, brightness `80 %`, gamma
  `0.60`, GCR `90 %`, and `100 %` sharpening at `1.5 mm`. Its search scores a
  simplified per-pixel ink-area estimate using
  `min(1, pen/pitch) / sqrt(layers)`, not the visible interaction of the four
  independently seeded streamline networks. A low numerical colour error can
  still produce saturated crossing strokes, crushed facial midtones, and
  little white paper in the preview.
- The reference keeps broad paper-white facial planes and uses sparse
  form-following coloured strokes to carry shading. The current output fills
  most of those planes with separate cyan, magenta, yellow, and black networks;
  this is primarily a coverage/path-layout mismatch, not a missing RGB-to-CMYK
  conversion.
- No converter source or physical machine state changed during this diagnosis.
  The next decision is a fixed-image software sweep of effective pitch,
  sharpening, and exposure before changing the recommended preset or Auto
  scoring. Periodic streamlines and shared-network alternatives remain
  unverified comparisons.
- Evidence: `tmp/cmyk_gradient_comparison.png`,
  `tmp/converter_numeric_cmyk_preview.png`, `tmp/reddit_cmyk_reference.jpg`,
  `tmp/render_numeric_cmyk_preview.py`; `software/README.md`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-continuous-tone.md`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-strength-gated-shared-guide.md`;
  `docs/changes/windows-software/2026/2026-11-24-one-click-cmyk-photo-defaults.md`.
- Category: windows-software, cmyk, edge-flow, photo-fidelity, ink-density,
  auto-color, diagnostic, physical-validation-pending.

<a id="elog-20261124-one-click-cmyk-photo-defaults"></a>
### 🟨 2026-11-24 - WINDOWS SOFTWARE/IMPLEMENTED - Make Edge-flow CMYK photo defaults one-click

- The production Edge-flow workflow was implemented, but reaching it required
  manual coordination of style, pitch, layers, smoothing, continuity, colour,
  sharpening, and mark limits.
- The existing CMYK tab now opens with a **Recommended** group and one
  prominent **Use recommended photo defaults** action. It installs the full
  per-ink Edge-flow baseline, then runs the existing image Auto analysis.
- The action preserves page size, artwork scale, pen width, all X/Y pen
  offsets, and bed motion. The effective pitch targets `1.2 mm` on paper or
  `1.25` pen widths, whichever is larger.
- The successful status directs the operator to **Preview**, then **Save 4
  G-code files**. Advanced controls remain available and unchanged.
- The complete converter suite passes 688 tests with one expected
  OpenGL-context skip.
- Restarted runtime verification with Golden Sunset replaced its old
  `0.75 mm / 0.5 mm / 1 layer / seed 8` recipe with the recommended
  `1.20 mm effective / 2.5 mm / 3 layers / seed 7` recipe while preserving
  the `200 x 200 mm` page, `200 %` scale, `0.90 mm` pen, zero offsets,
  Xθ/Yθ motion, `59 mm` center hold, and `-0.910 / -4.490 mm` placement.
- Preview completed in `31.4 s`. All four saved G-code hashes match the set
  manifest; motion preflight passes the bed-step, A-rate, and no-bare-G0-
  rotation guards, with maximum XY radii below `180 mm`.
- The set reports small path-tolerance warnings: C/M/Y/K have
  `8/35/40/15` moves above `0.100 mm`, with worst bows up to `0.269 mm`.
  No machine motion was started; physical four-pass validation remains
  pending.
- Evidence: `WSW-20261124-005`;
  `docs/changes/windows-software/2026/2026-11-24-one-click-cmyk-photo-defaults.md`.
- Category: windows-software, cmyk, edge-flow, photo-defaults, auto-color,
  four-file-output, physical-validation-pending.

<a id="elog-20261124-record-cmyk-artwork-placement"></a>
### 🟨 2026-11-24 - WINDOWS SOFTWARE/IMPLEMENTED - Record artwork placement in CMYK outputs

- The printed cyan/black shoulders appeared shifted relative to the earlier
  yellow/magenta passes. Bed-frame comparison of the saved programs found the
  same approximately `3.5 mm X, 27.5 mm Y` translation on all four inks,
  matching omission of the saved `-3.17 mm / -28.74 mm` artwork placement.
- Non-zero placement is now written into every G-code header, and the set
  manifest records `artwork_placement_mm`. Focused tests failed on the missing
  fields and pass after the change.
- This makes the failure visible but does not replace the required physical
  test: regenerate all four plates, verify placement and bed-space alignment,
  then run them from one unchanged HOME + REGISTER.
- Evidence: `WSW-20261124-004`;
  `docs/changes/windows-software/2026/2026-11-24-record-artwork-placement-in-cmyk-outputs.md`.
- Category: windows-software, hardware, cmyk, artwork-placement, registration,
  manifest, physical-validation-pending.

<a id="elog-20261124-post-compensation-reach-guard"></a>
### 🟨 2026-11-24 - WINDOWS SOFTWARE/IMPLEMENTED - Guard reach after bed compensation

- The magenta pass exposed 132 points beyond the nominal 180 mm radius in the
  145,000-155,000 block window. Its maximum was `180.547 mm`, with X
  `180.5312 mm` beyond the controller's displayed `179.434 mm` maximum.
- The base artwork had been clipped at 180 mm before the profile's maximum
  `1.142 mm` correction was added, and preflight did not check final XY radius.
- Planning now reserves that correction and clips at `178.858 mm`; generated
  headers record the reach guard, and preflight rejects any final G54 point
  beyond 180 mm.
- The full converter suite passes 684 tests with one expected OpenGL-context
  skip. The existing pre-guard magenta file is rejected at `180.568 mm`.
- The four Ben3 programs were regenerated with the unchanged recipe. Preflight
  passes with maximum radii `179.373/179.241/179.255/179.275 mm` for C/M/Y/K;
  cyan and black are ready for the next physical passes.
- Evidence: `WSW-20261124-003`;
  `docs/changes/windows-software/2026/2026-11-24-post-compensation-reach-guard.md`.
- Category: windows-software, hardware, reach, soft-limits, bed-compensation,
  cmyk, physical-validation-pending.

<a id="elog-20261124-screen-chain-preview-tags"></a>
### 🟨 2026-11-24 - WINDOWS SOFTWARE/FIXED - Preserve screen-chain tags in CMYK previews

- The saved Ben3 yellow program already contained `456` M3 commands and `1,323`
  keep-down bridges, down from the prior `1,898` pen-down strokes, but the
  preview still reported approximately the pre-bridge M3 count and time.
- `tag_ink()` converted every preview contour to a plain `InkTrail`, discarding
  the `ScreenTrail` subtype used by the post-planner bridge decision.
- Ink tagging now preserves tagged contour subtypes and their attributes while
  adding the ink channel, so preview planning uses the same bridges as save.
- The GL renderer had also rejected all per-ink vertex colours whenever a
  keep-down bridge existed. Bridge moves now inherit the contour ink colour, so
  the preview remains a four-colour multiply image instead of collapsing to
  the default blue.
- Bridge vertices are also added to the parallel artwork color array, keeping
  its length aligned with the preview geometry so the multiply-simulation
  guard no longer falls back to ordinary line rendering.
- A focused regression covers the metadata path; full application restart,
  Preview, and Save are required for a running process to load the source fix.
- Evidence: `WSW-20261124-002`;
  `docs/changes/windows-software/2026/2026-11-24-preserve-screen-chain-preview-tags.md`.
- Category: windows-software, cmyk, preview, pen-up, metadata, physical-
  validation-pending.

<a id="elog-20261124-post-planner-screen-chaining"></a>
### 🟨 2026-11-24 - WINDOWS SOFTWARE/IMPLEMENTED - Chain screen contours after Xθ/Yθ planning

- The Ben3 CMYK files still required 1,899-2,118 pen-down strokes per ink even
  though 73-77% of the consecutive planner transitions ended within the
  configured 5 mm chain gap.
- Generated CMYK marks now carry a screen-chain tag through SVG serialization.
  After the existing Xθ/Yθ planner chooses order and direction, the emitter
  draws a same-ink connector when it is faster than lift, travel, and lower.
- Gaps above the limit, closed contours, ordinary SVG line art, and connectors
  slower than a pen cycle still lift.
- Replaying the current Ben3 order predicts `620/510/579/524` M3 strokes for
  K/C/M/Y instead of `1919/2118/1942/1898`.
- The full converter suite passes 680 tests with one expected OpenGL-context
  skip. Physical four-pass density and colour comparison remain pending.
- Evidence: `WSW-20261124-001`;
  `docs/changes/windows-software/2026/2026-11-24-post-planner-screen-chaining.md`.
- Category: windows-software, cmyk, edge-flow, pen-up, x-theta, y-theta,
  print-time, physical-validation-pending.

<a id="elog-20261124-p100-north-west-offset"></a>
### 🟨 2026-11-24 - RP23CNC SOFTWARE/IMPLEMENTED - Move P100 1.2 mm north and 1.0 mm west

- The operator reported another `HOME + REGISTER` placement error and requested
  a 1.20 mm north plus 1.000 mm west movement.
- P100's correction moves from X `2.30`, Y `0.31` to X `1.30`, Y `1.51`;
  increasing it moves the registered pen east/north.
- The unchanged `sensor_to_pen` vector produces
  `G10 L20 P1 X-1.30 Y-30.9992`.
- The P100/P115 safety validator and all 17 macro parsers pass. The 15,819-byte
  local macro has SHA-256
  `DABBA2E165B02A7752E1510C330DFDE0D1B9105BBAB3C31E628B5CE554C8AA8F`.
- Controller upload and physical repeat are pending: ports 21 and 23 on
  `10.10.10.2` were unreachable. Confirm the remote base before deploying,
  because the local delta was applied to the tracked `2.30 / 0.31` frame.
- Evidence: `RPSW-20261124-001`;
  `docs/report/lab-notes/2026-11-24-p100-north-west-offset.md`.
- Category: rp23cnc-software, hardware, p100, registration, pen-center, offset,
  deployment-pending.

<a id="elog-20261123-restore-independent-edge-flow"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Restore independent per-ink Edge-flow networks

- The owner supplied the reference print and the artist's explanation:
  gradients -> structure tensor -> blurred direction field -> evenly spaced
  streamlines -> extra dark-tone layers -> fixed fallback angle.
- `c3f07ed` had replaced that four-network workflow with one co-located
  network. `WSW-20261123-018` fixed the shared network's black overprint but
  left the reference workflow unavailable.
- The production `edge_flow` style now calls `screen_channel()` once per ink,
  with independent seeds and the C/M/Y/K fallback angles. Black-only keylines
  and non-Black edge quieting remain channel-specific.
- The corrected co-located renderer is retained as the explicitly labeled
  `edge_flow_shared` experimental style.
- A regression asserts four independent screening calls, four distinct layer
  files, the expected seed/angle pattern, and no shared-network call for the
  default style. The manifest records `edge_flow_path_network: per_ink`.
- A rendered live-portrait check produced `61.91 %` dark ink-union pixels,
  `0.10 %` four-ink overlap, and `0.304` mean luminance on the inked union,
  restoring independently coloured linework without the shared renderer's
  black mass.
- The CMYK tab suite passes `62` tests. Complete converter discovery passes
  `666` tests with one expected OpenGL-context skip.
- Evidence: `WSW-20261123-019`.
- Category: windows-software, cmyk, edge-flow, per-ink, structure-tensor,
  four-file-output, photo-reproduction, physical-validation-pending.

<a id="elog-20261123-edge-flow-tone-phase-penups"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Correct shared Edge-flow tone gating and penups

- A rendered check of the live `IMG_0514.JPG` recipe showed the new shared
  Edge-flow network was black-dominated: `95.4 %` of the inked union rendered
  below `0.2` luminance, `13.1 %` had all four inks, and the coverage-only Auto
  estimate still claimed `4.7/255`.
- The cause was correlated stopping: all four channels used the same path,
  layer, arc-length threshold, and therefore the same local ink runs whenever
  their tone fields were similar.
- A full revert was rejected after rendering the parent snapshot. It reduced
  four-way overlap to `0.59 %` and dark union pixels to `67.6 %`, but restored
  the independent rainbow/speckle path networks.
- Shared geometry is retained. Each ink now gets an independent deterministic
  phase salt and a normalized pen-width/pitch/layer occupancy budget. Auto uses
  the same occupancy factor and labels the result a coverage estimate.
- The existing `5 mm` adjacent chain is enabled for Edge-flow. On the live
  portrait it reduced corrected M3 sequences from `18,081` to `7,965` while
  raising ink area from `32.96 %` to `36.30 %`; dark union pixels stayed near
  `65 %` and four-way overlap stayed below `0.6 %`.
- The live `260 %` portrait has a `305.46 mm` radius against `180 mm` reach.
  The owner confirmed that this is an intentional circular crop that fills the
  bed, so production keeps manual `1.0 / 260 %` and offsets
  `-3.17, -28.74 mm`. **Fit inside** gives about `153.21 %` equivalent scale
  only when the whole uncropped image is wanted. A live UI check found
  generator sources reset explicit fits to manual `1.0`; that path now
  preserves an operator-requested fit and reports its effective radius.
- The CMYK test module passes `139` tests. Complete converter discovery passes
  `665` tests with one expected OpenGL-context skip.
- Evidence: `WSW-20261123-018`.
- Category: windows-software, cmyk, edge-flow, shared-path, tone-gating,
  black-overprint, auto-prediction, pen-down, toolpath-efficiency,
  physical-validation-pending.

<a id="elog-20261123-shared-edge-flow-paths"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Share Edge-flow paths across CMYK inks

- The owner prioritized photographic reproduction over the reference print's
  independent per-ink screen directions.
- The portrait preview exposed the spatial defect: process separation could
  predict a local CMYK mixture, but Edge-flow called the tracer separately for
  each ink. Cyan, magenta, yellow, and black landed on different paths, so the
  mixture appeared as separated coloured streaks rather than local overprint.
- Edge-flow now traces one common structure-tensor geometry and gates every
  channel along the same path coordinates and arc-length phase. Per-ink tone
  still chooses which segments receive each colour, and Black keylines remain
  channel-specific.
- The shared screen is generated once in the CMYK tab. The separate
  nearest-endpoint chain is skipped for Edge-flow because cross-path
  connectors would undo the geometric alignment; the existing `4 mm` bridge
  still follows the same shared streamline.
- A synthetic regression requires more than `90 %` shared point overlap. On
  the current portrait at reduced validation resolution, overlap against the
  smaller channel ranges from `54 %` to `97 %`.
- Focused Edge-flow tests pass `20`, and the complete CMYK tab suite passes
  `138`; complete converter discovery passes `663` with one expected
  OpenGL-context skip. Physical four-pass density, bleed, registration, and
  the common fallback direction remain unverified.
- Evidence: `WSW-20261123-017`.
- Category: windows-software, cmyk, edge-flow, photo-reproduction,
  color-management, shared-path, registration, physical-validation-pending.

<a id="elog-20261123-auto-process-color"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Auto fits the process-colour prediction

- The owner asked why CMYK Auto did not use the now process-aware ink model to
  choose the most accurate image controls.
- Auto keeps its previous detail/exposure result as a baseline, then evaluates
  nearby Auto-level, brightness, contrast, saturation, gamma, and GCR choices
  through the image curve, process separation, screen-area estimate, and
  multiply preview model.
- The objective combines predicted RGB error, chroma error, mean-tone drift,
  detail shortfall, and clipping. The selected status reports predicted RGB
  error in `0-255` units.
- Auto resets all ink weights to `100 %`; weights are deliberate output biases,
  and optimizing them independently made the whole print lighter to reduce
  error.
- For `IMG_0514.JPG` at `0.52 mm` effective pitch, the former heuristic
  predicted `33.9/255` RGB RMS. Auto now selects Auto levels off, brightness
  `140 %`, contrast `140 %`, saturation `90 %`, GCR `100 %`, gamma `0.75`,
  all weights `100 %`, and predicts `4.7/255`.
- A synthetic Edge-flow colour card verifies that the selected Auto result
  improves process-model RGB error over the detail-only baseline. Focused Auto
  regressions pass `12` cases; the CMYK tab passes `137` and complete converter
  discovery passes `662` with one expected OpenGL-context skip.
- Wave retains its exposure-preserving Auto path: applying the generic area
  estimate produced `56.5/255`, so row coverage needs its own validated model
  before Auto can honestly claim colour accuracy there.
- Evidence: `WSW-20261123-016`.
- Category: windows-software, cmyk, auto, color-management, process-inks,
  edge-flow, portrait, physical-validation-pending.

<a id="elog-20261123-process-ink-separation"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Use the process-ink response during CMYK separation

- The owner pointed out that a defined process-ink set should make output
  predictable rather than merely explain an approximate preview.
- The nominal Tombow colours already drove SVG layer colours and the OpenGL
  multiply preview, but separation still used only complementary RGB channel
  values. The software therefore knew how the inks combine without using that
  knowledge to choose C/M/Y coverage.
- `ink_transmittance_matrix()` now normalizes nominal or measured full-ink
  transmittances, and `predict_cmyk_rgb()` evaluates the same area-coverage
  multiply model used by the preview.
- Separation keeps the channel-complement estimate and GCR-selected Black,
  then refines chromatic pixels with a bounded, damped Gauss-Newton solve.
  The refined C/M/Y value is accepted only when its modeled RGB error is lower,
  so out-of-gamut or difficult colours retain the baseline.
- Nearly neutral pixels remain K-led at high GCR. This prevents a 100 % Black
  target from turning into a maximum-density four-pen stack.
- A loaded `*-profile.json` now reaches image preparation, the generic Auto
  screen model, the CMYK layer-cache key, separation, preview, and the saved
  set manifest. The calibration sheet deliberately keeps its raw GCR ladder
  so it measures requested splits rather than pre-correcting itself.
- Synthetic neutral prediction improves from RGB RMS `0.041` to `0.001`.
  A representative skin target improves from approximately `0.060` to below
  `0.001`.
- CMYK tab tests pass `136`, calibration-sheet tests pass `16`, tool-shell
  tests pass `42` with one expected OpenGL skip, and complete converter
  discovery passes `661` tests with the same skip.
- Ink weights and gamma remain deliberate post-match adjustments; values away
  from 100 % and 1.0 intentionally move the result away from the closest
  predicted colour. Nominal transmittances also do not replace a measured
  profile for the installed pen/paper combination.
- Evidence: `WSW-20261123-015`.
- Category: windows-software, cmyk, color-management, process-inks, tombow,
  calibration, ink-simulation, preview, physical-validation-pending.

<a id="elog-20261123-tombow-process-preview"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Use the Tombow process palette in the CMYK preview

- The owner uses Tombow Process Yellow, Process Blue, Magenta, and Black, and
  asked that the OpenGL preview mix those physical process inks. The old
  display values were unrelated generic approximations, and the yellow
  `#f0c400` darkened red and green as well as blue.
- `TOMBOW_PROCESS_COLORS` now defines blue `#00aeef`, magenta `#ec008c`,
  process yellow `#ffff00`, and black `#231f20`. The same palette drives CMYK
  SVG layer colours, the OpenGL preview, and the generic Auto colour model.
- A regression pins all four values. The existing measured `*-profile.json`
  path remains authoritative for the real pens and paper.
- A portrait software render now shows lemon process yellow instead of the
  previous brown/orange yellow.
- Complete converter discovery passes `657` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261123-012`.
- Category: windows-software, cmyk, tombow, process-blue, process-magenta,
  process-yellow, preview, ink-simulation, color-management.

<a id="elog-20261123-cmyk-color-profile-pen-down"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Color-manage CMYK inputs and reduce adjacent pen lifts

- The current portrait source carries a Display P3 ICC profile. The CMYK
  pipeline previously interpreted its raw channel values as sRGB, which
  shifted skin, foliage, and saturation before gray-component replacement.
- CMYK image loading and Auto analysis now apply EXIF orientation and convert
  embedded ICC profiles to sRGB with perceptual rendering. Unsupported or
  malformed profiles fall back without preventing conversion.
- The owner reported that pen-up cycles, not drawing distance alone, dominate
  plot time. The saved Edge-flow recipe contained about `23,500` open marks
  across four inks.
- Edge-flow now bridges up to `4 mm` of tone-off gap along one streamline. A
  separate nearest-endpoint chain joins open marks only within the operator's
  **Keep pen down** gap, default `5.0 mm`. Closed shapes and tagged Wave rows
  remain separate.
- With those adjacent settings, the recipe measured at the start of the work
  drops from `23,516` to `10,596` marks. A `12 mm` endpoint gap measures
  `3,832`, but visibly adds longer diagonals and was not made the default.
- The later active Fine-detail recipe drops from `120,676` raw marks to
  `13,533` after the default chain. Its exact four-channel G-code emits `7,884`
  M3 sequences and all four files pass
  `tools/check_gcode_motion.py --strict`.
- A new **Continuous row screen (adjacent joins)** joins nearest adjacent
  rectilinear row runs and measures `530` / `482` marks for the two recipes.
  It is a speed-oriented alternative, not an automatic replacement for
  Edge-flow.
- The focused CMYK/path-join suite passes `145` tests and complete converter
  discovery passes `656` tests with one expected OpenGL-context skip.
  Physical four-pass density, connector visibility, and pen-ink colour remain
  unverified.
- Evidence: `WSW-20261123-011`.
- Category: windows-software, cmyk, color-management, display-p3, icc,
  pen-down, path-chaining, continuous-screen, physical-validation-pending.

<a id="elog-20261123-cmyk-fine-detail-edge-separation"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Strengthen Fine detail edge separation

- Fine detail had reduced tensor blur and layer stacking, but C/M/Y
  streamlines still crossed directly beside the Black keylines. The resulting
  physical overprint risk is that neighboring color buries the single Black
  boundary.
- The normal path-local tone interval is `4-8 mm`, which is larger than the
  mouth and tooth region. A single acceptance interval could therefore fill
  or erase most of that detail.
- Fine detail now uses a one-pen-width pitch, smoothing near two pen widths,
  five low-offset layers, `2 mm` path-local tone intervals, and a mark cap near
  `12 mm`. Black keyline paths receive the same cap, while their high-confidence
  boost keeps local eye and lip boundaries continuous.
- The preset now enables a `60 %` unsharp mask at `1.5 mm` on paper. A
  software comparison showed slightly better facial contrast without noise
  severe enough to reject.
- When keylines are active, C/M/Y coverage is reduced by `25 %` beside the
  strongest coherent edges. Black alone receives the continuous keyline boost;
  color remains independently seeded and tone-gated away from those edges.
- Fine-detail active state now includes sharpening checkbox, amount, and
  radius. The reversible snapshot captures and restores all three.
- The keyline control is labeled **Continuous Black keylines (edge
  separation)** so the paired color quieting is visible to the operator.
- A synthetic edge regression verifies color ink length decreases under
  quieting. Per-plate capture verifies C/M/Y receive `0.25` quieting while
  Black does not.
- A short-mark regression verifies each capped mark remains bounded including
  integration overshoot. Per-plate capture verifies the `2 mm` tone interval
  and `12 mm` cap are converted into pre-scale units.
- A `600 px` comparison showed clearer eye, nostril, lip, tooth, and collar
  boundaries than keylines without sharpening or color separation, while the
  face retained its yellow/magenta density.
- All `128` CMYK tab tests pass. Complete converter discovery passes `648`
  tests with one expected OpenGL-context skip.
- Physical four-pass ink spread, opacity, and paper response remain unverified.
- Evidence: `WSW-20261123-010`.
- Category: windows-software, cmyk, edge-flow, fine-detail, keylines,
  sharpening, edge-separation, physical-validation-pending.

<a id="elog-20261123-cmyk-fine-detail-reversible-toggle"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Make Fine detail a reversible toggle

- The owner reported that the new Fine detail button remained checked after
  repeated clicks. The first implementation updated the indicator correctly,
  but every click still called the apply action, so it could never toggle
  off.
- Activation now snapshots the current style, calibration state, pitch,
  smoothing, layers, Path tolerance, and Black-keyline choice before applying
  the preset.
- A second click restores that snapshot and clears the checkmark. Manual edits
  still clear the active state first, and the next click records the edited
  layout as the new restore point.
- The prior-layout snapshot is stored as `fine_detail_previous` in the artwork
  recipe, so closing and reopening the image does not lose the reversible
  state.
- Recipes created before this change may already match Fine detail without a
  snapshot. Toggling those off uses the documented Edge-flow fallback:
  unchanged pitch, `2.5 mm` smoothing, three layers, `0.15 mm` tolerance, and
  keylines off.
- Applying Fine detail now also exits calibration-sheet mode so the button
  cannot appear inactive solely because the sheet mode overrides the artwork
  screen.
- New regressions cover exact control restoration, snapshot round-trip through
  the artwork recipe, and the legacy-recipe fallback. All `124` CMYK tab tests
  pass. Complete converter discovery passes `644` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261123-009`; supersedes `WSW-20261123-008` click behavior.
- Category: windows-software, cmyk, edge-flow, fine-detail, toggle,
  user-interface, recipe-persistence.

<a id="elog-20261123-cmyk-fine-detail-state-indicator"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Show Fine detail active state

- Superseded by `WSW-20261123-009`, which makes the checked state reversible.
- The owner observed that clicking **Fine detail** gave no persistent
  indication that the preset had been applied. Because the action changes
  several controls, the result was difficult to distinguish from a button
  that did nothing.
- The button is now checkable, reads **Fine detail ✓** while active, and its
  tooltip states active or not active.
- Active state is derived from the real controls rather than a remembered
  flag: Edge-flow style, calculated pitch, smoothing, layer count, acceptable
  Path tolerance, and Continuous Black keylines must all still match.
- Pen width, Artwork scale, pitch, smoothing, layers, tolerance, keylines,
  screen style, and calibration changes refresh the indicator. A manual edit
  therefore clears it without retaining a misleading "on" state.
- The button remains an apply action; clicking it while active reapplies the
  current pen-aware targets. It does not restore an unrelated previous recipe,
  because no prior-state snapshot is stored.
- Focused regressions cover application, clearing after a smoothing edit,
  clearing after disabling keylines, and successful reapplication. All `121`
  CMYK tab tests pass. Complete converter discovery passes `641` tests with
  one expected OpenGL-context skip.
- Evidence: `WSW-20261123-008`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-fine-detail-state-indicator.md`.
- Category: windows-software, cmyk, edge-flow, fine-detail, user-interface,
  state-indicator.

<a id="elog-20261123-cmyk-edge-flow-black-keylines"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Preserve Black portrait keylines

- The owner compared the portrait render with the source. The overall
  silhouette and wood/shirt color families were recognizable, but the mouth
  and teeth merged into a dark knot, small eye highlights vanished, and the
  collar seams were under-described. Skin also leaned too orange and the
  blurred background carried excessive yellow/black texture.
- The existing continuous-tone field was behaving correctly: path-local gating
  broke compact high-contrast boundaries into the same segments as ordinary
  facial tone.
- The structure tensor now returns a normalized edge-confidence field.
  Optional **Continuous Black keylines** raises coverage only on high-strength,
  high-coherence Black paths. C/M/Y remain tone-gated, avoiding a blanket
  four-color outline around every shadow.
- **Fine detail** enables Black keylines and persists the choice. Existing
  artwork recipes default the flag off until the preset is applied.
- A synthetic low-tone edge gained over `1.4x` continuous Black length while
  retaining the coherent direction. A software comparison showed improved
  eyes, nostrils, lip line, collar, and wood with about `17 %` more Black ink
  length; this is a moderate Black-detail addition, not a change to the color
  plates.
- Edge-flow Auto was retuned from brightness 100 %, contrast 235 %,
  saturation 120 %, GCR 85 %, gamma 0.70 to brightness 105 %, contrast 220 %,
  saturation 110 %, GCR 80 %, and gamma 0.75. The comparison retains facial
  density while reducing the red-orange cast.
- All `120` CMYK tab tests pass. Complete converter discovery passes `640`
  tests with one expected OpenGL-context skip.
- Physical four-pass opacity, pen spread, and the calibrated ink profile
  remain unverified. Focused background suppression is still a separate
  subject-mask problem.
- Evidence: `WSW-20261123-007`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-black-keylines.md`.
- Category: windows-software, cmyk, edge-flow, keylines, portrait,
  color-balance, physical-validation-pending.

<a id="elog-20261123-cmyk-edge-flow-fine-detail-preset"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Add an Edge-flow fine-detail preset

- The owner reviewed a `0.6 mm`-pen face render and asked for more precise
  eye, nose, and lip structure. The saved `260 %`-scale recipe used `4.0 mm`
  Flow smoothing, five Flow layers, and `0.45 mm` source pitch.
- Same-scale software renders separated the causes. Five-layer
  sub-pen-offset networks filled each dark region quickly, especially after
  the new Auto curve increased ink coverage rather than leaving sparse gaps.
  The `4.0 mm` tensor blur also merged compact facial boundaries.
- Reducing pitch alone was rejected: it adds seed density and can over-ink a
  dark face. The new explicit **Fine detail** preset instead uses `1.5`
  effective pen widths, smoothing near `2.5` pen widths clamped to
  `1.2-2.0 mm`, two layers for a `0.6 mm` pen, and Path tolerance at or below
  `0.10 mm`.
- At `0.6 mm` pen and `260 %` scale the preset selects `0.35 mm` source pitch
  (`0.91 mm` effective), `1.5 mm` smoothing, two layers, and `0.10 mm`
  tolerance. At `0.8 mm` pen and `150 %` scale it selects `0.80 mm` source
  pitch (`1.2 mm` effective), `2.0 mm` smoothing, and three layers.
- A `600 px` four-ink software comparison showed the eye, nose, and lip
  boundaries remaining more distinct than in the five-layer/`4.0 mm`
  smoothing render while preserving facial color separation.
- The new preset regression passes, and complete converter discovery passes
  `639` tests with one expected OpenGL-context skip.
- The action explicitly changes saved Edge-flow layout; Auto remains
  image-only. Pen spread, ink opacity, paper response, and the separate
  continuous Black-keyline treatment for the mouth remain unverified.
- Evidence: `WSW-20261123-006`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-fine-detail-preset.md`.
- Category: windows-software, cmyk, edge-flow, fine-detail, pen-width,
  portrait, physical-validation-pending.

<a id="elog-20261123-cmyk-edge-flow-auto-density"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Make Edge-flow Auto preserve portrait density

- The owner pressed **Auto (photo)** on `IMG_0514.JPG` and the portrait became
  a sparse sketch. The saved recipe was `0.31 mm` source pitch at `260 %`
  artwork scale, `4.0 mm` Flow smoothing, and five Flow layers; Auto changed
  the pitch to `0.45 mm` and selected brightness 115 %, contrast 140 %,
  saturation 115 %, GCR 75 %, and gamma 1.10.
- The first diagnostic compared the saved curve with exposure-only Auto at
  the same artwork scale. The two Auto renders were nearly identical, while
  the saved curve had roughly `52 %` mean channel coverage and the Auto curve
  about `32 %`. Pitch was not the primary failure.
- Edge-flow Auto now changes image controls only and leaves the persisted dot
  pitch and artwork scale alone. Its curve holds normal brightness, raises
  midtone contrast, lowers ink gamma, and uses enough black to retain local
  color density after path-local gating. For this portrait it selects
  brightness 100 %, contrast 235 %, saturation 120 %, GCR 85 %, and gamma
  0.70.
- The tab now passes its configured 1600 px resolution into Auto analysis
  instead of using the API's 256 px default.
- A software render with the saved five-layer, `4.0 mm`-smoothing geometry
  restored separate yellow, magenta, cyan, and black density through the face
  while retaining paper gaps. The old Auto render in the same comparison
  remained visibly washed out.
- New regressions verify the denser tone coverage and that Edge-flow Auto
  preserves a `0.31 mm` pitch at `260 %` scale. Complete converter discovery
  passes `638` tests with one expected OpenGL-context skip.
- Physical four-pass overlay, pen spread, ink opacity, the mouth treatment
  from `WSW-20261123-003`, and final pitch/layer tuning remain unverified.
- Evidence: `WSW-20261123-005`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-auto-density.md`.
- Category: windows-software, cmyk, edge-flow, auto-exposure, tone-density,
  non-destructive-layout, portrait, physical-validation-pending.

<a id="elog-20261123-cmyk-edge-flow-path-local-tone"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Remove block matrix from edge-flow tone

- The owner reviewed the first continuous-tone render and correctly identified
  a matrix of rectangular blocks. The cause was the new tone threshold's
  `4-8 mm` two-dimensional page cells: every crossing streamline inherited the
  same cell boundaries.
- Tone break positions now advance with arc length through each individual
  streamline. A deterministic path key mixes the seed, layer, and starting
  cell, so neighbouring paths have independent phases while local tone still
  controls the inked fraction.
- Whole-path acceptance was rejected because one path could cross from a
  highlight into shadow at full density. Smaller 2D cells were also rejected:
  they reduced block size but replaced it with speckle.
- Streamline direction, the shared strength-gated luminance guide, per-ink
  coverage and fallback angles, Flow layers, preview multiplication, and the
  four separate G-code files are unchanged.
- A new regression verifies that two paths have different threshold sequences
  at matching distances and that each sequence varies along its path. All
  `117` CMYK tab tests pass.
- An `800 px` software render at `1.2 mm` effective pitch shows irregular
  path-relative tonal breaks through the portrait without the square lattice.
- Complete converter discovery passes `637` tests with one expected
  OpenGL-context skip.
- Physical four-pass overlay, pen spread, ink opacity, final pitch, and layer
  count remain unverified on paper.
- Evidence: `WSW-20261123-004`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-path-local-tone.md`.
- Category: windows-software, cmyk, edge-flow, continuous-tone, path-local,
  block-artifact, portrait, physical-validation-pending.

<a id="elog-20261123-cmyk-edge-flow-continuous-tone"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Preserve continuous color tone in edge-flow CMYK

- The reference portrait and the `IMG_0514.JPG` software render still differed
  most clearly at the bright forehead: the reference carried a continuous
  yellow-to-magenta gradient, while the boy render collapsed broad regions
  into one dense orange/red hatched field.
- Tone measurements ruled out a missing source gradient. In the tested face
  crop, the `yellow - magenta` 10th-to-90th percentile span was `0.235`, and
  the two channel maps correlated at `0.901`. The loss happened after
  separation.
- The old edge-flow layer thresholds created wide density plateaus: every
  path above the ink floor was full density until the next discrete layer
  activated. The generic Auto search also treated edge flow like a sparse
  rectilinear row screen and selected `brightness 80 %` / `gamma 0.80` for the
  tested setup. At a `0.8 mm` pen and `0.31 mm` effective pitch, adjacent ink
  closed before tone could vary.
- Each traced streamline keeps a deterministic fraction of its path based on
  local channel tone in `4-8 mm` paper cells. Highlights leave paper gaps;
  shadows approach continuous strokes. The cell lattice was replaced by
  path-local segments in `WSW-20261123-004`. Deeper Flow layers activate in
  darker bands, increasing shadow density without making the lightest coverage
  binary.
- Edge-flow Auto now preserves normal photo exposure, retains more warm CMY,
  and limits black extraction. For the tested portrait it selects
  `brightness 115 %`, `contrast 140 %`, `saturation 115 %`, `GCR 75 %`, and
  `gamma 1.10`. It raises an effective pitch below `1.5` pen widths.
- Seed-only acceptance was rejected because paths crossed tone changes at full
  density. Fine `1-2 mm` dither cells produced speckle. Lower GCR or brighter
  exposure alone did not remove the layer plateaus.
- New regressions cover six tone levels with strictly increasing ink length and
  the warm-portrait Auto behavior. All `116` CMYK tab tests pass; complete
  converter discovery passes `636` tests with one expected OpenGL-context
  skip.
- An `800 px` software render at `1.2 mm` effective pitch and three layers now
  retains white forehead paper plus separate yellow, magenta, cyan, and black
  streaks. The manifest records
  `strength_gated_shared_luminance_structure_tensor_continuous_tone`.
- Physical four-pass overlay, pen spread, ink opacity, final pitch, and layer
  count remain unverified on paper.
- Evidence: `WSW-20261123-003`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-continuous-tone.md`.
- Category: windows-software, cmyk, edge-flow, continuous-tone, tone-response,
  auto-exposure, highlight-gradient, portrait, physical-validation-pending.

<a id="elog-20261123-cmyk-edge-flow-strength-gated-shared-guide"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Gate edge-flow guidance by structure strength

- Side-by-side owner screenshots showed the current edge-flow output still
  dominated by nested contour bands, while the reference used one image form
  with a fine multi-direction CMYK hatch.
- Tensor diagnostics found that approximately `92 %` of the portrait was
  treated as edge-guided. Coherence stayed high in low-gradient regions, so a
  coherence threshold alone could not distinguish form from weak tone.
- Per-ink tone guides were rejected because cyan, magenta, yellow, and black
  selected conflicting contours within the same face and clothing surfaces.
  The four plates now share one processed-luminance guide.
- Tensor trace scale and directional coherence jointly gate guidance. Strong
  edges turn the streamlines; weak tone and texture retain each ink's classic
  fallback angle. A minimum strength scale rejects low-amplitude noise.
- Independent ink masks, seeds, density layers, fallback angles, page
  registration, preview multiplication, and four separate G-code outputs are
  unchanged. The manifest records
  `strength_gated_shared_luminance_structure_tensor`.
- The strong diagonal-gradient regression remains guided. A new weak-gradient
  regression proves nearly flat tone falls back to the selected screen angle.
- All 114 CMYK tab tests pass. A 1200 px software render completed in 14.11 s
  with pen-down marks C 4024, M 4697, Y 5968, and K 5284. It shows
  cross-direction hatching in low-structure regions while retaining strong
  facial, hair, and clothing contours.
- Physical four-pass overlay, pen spread, final pitch, and layer count remain
  unverified on paper.
- Evidence: `WSW-20261123-002`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-strength-gated-shared-guide.md`.
- Category: windows-software, cmyk, edge-flow, structure-tensor, strength-gate,
  shared-luminance, per-ink-screen, four-file-output,
  physical-validation-pending.

<a id="elog-20261123-cmyk-edge-flow-independent-ink-networks"></a>
### 🟨 2026-11-23 - WINDOWS SOFTWARE/IMPLEMENTED - Restore four independent edge-flow ink networks

- Native-resolution crops of the reference CMYK print showed separate screen
  directions in flat regions and different tone-following networks per ink.
  The owner also confirmed the required output is four overlapping G-code
  files, matching the existing CMYK feature.
- The shared processed-RGB guide, union coverage, common streamline occupancy,
  and common 45 degree fallback were rejected. They reduced multicolor
  fringing but collapsed the reference's four-screen behavior into one
  contour-heavy mask.
- Each plate now derives its structure tensor from its own processed CMYK tone
  and keeps its classic fallback screen angle: cyan 15, magenta 75, yellow 0,
  and black 45 degrees. Per-ink seeds remain distinct.
- All four programs keep the same page frame, scale, registration crosses, pen
  offsets, preview, compensation, and preflight. Save continues to write four
  separate G-code files; the preview multiplies them only for display.
- Edge-flow retains the paper-space pen-envelope conversion for scaled
  artwork and the larger seed-candidate budget so a requested fine pitch is
  not silently coarsened by the mark cap.
- A flat-field regression proves the fallback direction changes the traced
  streamlines. Independent-mask, per-ink guide, scaled page-frame, and
  four-file save regressions pass.
- All 113 CMYK tab tests pass. Complete converter discovery passes 633 tests
  with one expected OpenGL-context skip.
- A 1200 px software render of `IMG_0514.JPG` completed in 18.61 s with
  pen-down marks C 4542, M 5307, Y 6295, and K 6137. It shows four separately
  colored networks, but remains software evidence rather than a physical print.
- Evidence: `WSW-20261123-001`;
  `docs/changes/windows-software/2026/2026-11-23-cmyk-edge-flow-independent-ink-networks.md`.
- Category: windows-software, cmyk, edge-flow, structure-tensor, per-ink-screen,
  streamline, four-file-output, portrait, physical-validation-pending.

<a id="elog-20261122-cmyk-edge-flow-shared-network"></a>
### 🟨 2026-11-22 - WINDOWS SOFTWARE/IMPLEMENTED - Share edge-flow streamline geometry across CMYK

- The color-aware structure tensor restored chroma-only detail, but each ink
  still used a different seed and tone-driven occupancy map. At enlarged
  preview scale the four plates occupied neighboring lines, producing strong
  rainbow fringes that made the portrait read like a clown.
- Edge-flow now uses one seed for all four plates and traces on the maximum of
  the separated CMYK masks. The common path reserves shared cells, then each
  ink masks or splits that same path with its own tone threshold.
- Other screen styles keep their per-ink seed offsets. Only edge-flow changes,
  and the existing four-file save, registration, offset, bed-compensation, and
  G-code contracts remain unchanged.
- A seed regression went from four distinct values to one. A new two-tone
  geometry test proves every magenta point lies on the cyan streamline path
  when both use the same coverage field.
- All 111 CMYK test-module tests pass. Complete converter discovery passes 631
  tests with one expected OpenGL-context skip.
- The live 1600 px portrait preview now renders mostly neutral mixed-ink
  contours with localized color accents, replacing the saturated rainbow
  fringe. Physical four-pen overlay and ink saturation still require a print.
- Evidence: `WSW-20261122-004`;
  `docs/changes/windows-software/2026/2026-11-22-cmyk-edge-flow-shared-network.md`.
- Category: windows-software, cmyk, edge-flow, streamline, registration,
  shared-geometry, portrait, physical-validation-pending.

<a id="elog-20261122-cmyk-edge-flow-color-detail"></a>
### 🟨 2026-11-22 - WINDOWS SOFTWARE/IMPLEMENTED - Preserve color-only detail in edge-flow CMYK

- The first edge-flow portrait used the scene luminance as its only structure
  guide. That discarded chromatic boundaries whose brightness is similar, so
  broad luminance isophotes replaced facial, clothing, wood, and background
  detail compared with the reference conversion.
- The processed RGB image is now retained during CMYK preparation and supplied
  to the structure-tensor builder. Each RGB channel contributes its own
  `Jxx/Jxy/Jyy` components, which are summed before the tensor is blurred.
- A synthetic equal-luminance red/green boundary reproduces the failure before
  the change: the direction field only had the horizontal fixed-angle fallback.
  After the change, streamlines at that boundary run vertically along it. All
  seven focused edge-flow tests pass.
- A 1000 px software render of the reported `IMG_0514.JPG` retained visible
  eye, mouth, shirt, pocket, wood, and background structure that the
  luminance-only guide lost. The result remains a software render.
- The live 1600 px converter preview then selected the balanced three-layer
  recipe now recorded in `software/README.md`: `0.31 mm` seed pitch,
  `2.0 mm` flow smoothing, three layers, and the tuned image/GCR controls.
  It retained the reference portrait's facial and clothing detail while the
  two-layer variant lost depth and the four-layer variant began to close
  nearby lines. This is a starting recipe, not a paper-verified optimum.
- The complete converter discovery suite passes `630` tests with one expected
  OpenGL-context skip.
- Documentation indexing and link validation pass for all 510 change notes.
- The manifest now identifies
  `shared_processed_rgb_structure_tensor`. Existing CMYK tone masks, density
  layers, four-file save, registration, and G-code contracts are unchanged.
- Physical edge-flow pitch, density, overlay, and pen saturation still require
  the pending four-pass bench sheet.
- Evidence: `WSW-20261122-003` and
  `docs/changes/windows-software/2026/2026-11-22-cmyk-edge-flow-color-detail.md`.
- Category: windows-software, cmyk, edge-flow, structure-tensor, color-detail,
  portrait, image-screening, physical-validation-pending.

<a id="elog-20261122-edge-flow-cmyk-streamlines"></a>
### 🟨 2026-11-22 - WINDOWS SOFTWARE/IMPLEMENTED - Add edge-flow CMYK streamlines

- The public r/PlotterArt CMYK portrait inspired a new continuous CMYK screen:
  gradients feed one shared, blurred structure tensor whose edge tangents
  guide evenly seeded streamlines; darker plate coverage adds density layers,
  and weak structure falls back to the ink's fixed screen angle.
- The method was rebuilt from the author's public explanation because the
  original script is not published. No third-party code was copied. The post,
  image, and complete method comment were retrieved through a public Redlib
  mirror after Reddit challenged anonymous access from this host.
- `converter_core/structure_tensor.py` keeps the tensor and tracing code
  separate from the CMYK orchestration. The direction field uses scene
  luminance across all four inks, while each channel keeps its own tone mask,
  threshold, density layers, angle fallback, and mark cap.
- The new **Edge-flow streamlines** style adds Flow smoothing (`2.5 mm` default)
  and Flow layers (`3` default), persists both in the CMYK recipe, records them
  in the print-set manifest, and remains available through the existing
  preview, four-file save, registration, offset, compensation, and G-code
  paths.
- The calibration sheet can match edge flow, and `tools/cmyk_calibrate.py`
  accepts the corresponding screen when rebuilding from a layout.
- Red-green tests cover diagonal structure alignment, flat-field fixed-angle
  fallback, dark-tone layer growth, UI recipe round-trip, and calibration
  matching. All 108 CMYK-tab tests and all 16 sheet/scan-tool tests pass.
- The complete converter discovery suite passes `628` tests with one expected
  OpenGL-context skip; documentation checks pass for all 509 change notes.
- A 900 px portrait software render completed in `1.69 s` at `1.2 mm` seed
  pitch, `2.5 mm` smoothing, and three layers and visibly followed facial and
  clothing form. This is not a paper result and does not establish final pitch
  or ink order.
- The shipped rectilinear default, existing recipes, row-lock compensation,
  and G-code contracts are unchanged. A four-pen physical sheet remains the
  next validation gate.
- Evidence: `WSW-20261122-002`;
  `docs/changes/windows-software/2026/2026-11-22-edge-flow-cmyk-streamlines.md`.
- Category: windows-software, cmyk, edge-flow, structure-tensor, streamlines,
  portrait, image-screening, calibration, physical-validation-pending.

<a id="elog-20261122-cmyk-shared-row-lock-translation"></a>
### 🟨 2026-11-22 - WINDOWS SOFTWARE/IMPLEMENTED - Normalize CMYK row-lock translation across inks

- Reproduced a cross-channel registration defect in the default row-lock
  transform: identical paper points and the same profile `f85ec410dbac`
  received different global machine-XY translations for the four screen
  angles. The G54 frame was already shared.
- A new emission regression failed before the fix with a `0.059483 mm`
  cyan-to-yellow centroid separation over the identical common-domain point
  set. With raw compensation or no compensation the separation was zero, but
  those approaches either altered row pitch or removed the intended profile.
- Row lock now samples each measured bed-angle slice on one deterministic
  common 65-by-65 bed-frame grid clipped to the coverage disk, subtracts that
  ink's own per-angle mean, and substitutes a shared `(0, 0) mm` translation.
  Zero avoids re-adding the common registration translation that the profile
  fiducial fit removed and P100 owns.
- The CMYK worker builds the complete four-angle projection set once before
  planning any ink. The immutable matching projection is passed through each
  layer plan and validated against the selected profile fingerprint and screen
  angle, so preview/save order cannot determine the offset.
- The constant translation leaves each along-row field and all adjacent-row
  differences unchanged. Both XY-only and Xθ/Yθ tests cover all four screen
  angles, both row orders, and compensated/uncompensated behavior; every row
  spread remains below `0.005 mm`.
- The fixed regression now holds the four emitted centroids within
  `0.0002 mm`, limited by three-decimal G-code quantization. Reversed projection
  input produces the same fingerprints, and raw shared-profile output remains
  identical across all ink angles.
- The normalized default fields still differ locally. Relative to yellow,
  software-domain RMS/max deltas are cyan `0.125914/0.443952 mm`, magenta
  `0.328551/0.753089 mm`, and black `0.219316/0.533614 mm`. This is not a full
  overlay correction and must not be described as one.
- Set manifests move to version 4 and record `shared_zero_mean`, the common
  domain, raw means by measured angle, and the zero shared vector.
- The focused bed-compensation, CMYK, rotating-row, and manifest suites pass
  `158` tests. The complete converter discovery suite passes `623` tests with
  one expected OpenGL-context skip. The documentation indexer validates all
  `508` change notes.
- A fresh four-file physical run with corner crosses after one HOME + REGISTER
  remains required. No P100, G54, controller, A-axis, or pen-geometry change
  was made.
- Evidence: `WSW-20261122-001`, ADR-009, and
  `docs/report/lab-notes/2026-11-22-cmyk-shared-row-lock-translation-software.md`.
- Category: windows-software, hardware, cmyk, registration, g54, p100,
  bed-compensation, row-lock, shared-translation, physical-validation-pending.

<a id="elog-20261121-systems-integration-paper"></a>
### 🟩 2026-11-21 - MIXED/DOCUMENTATION - Complete the Systems Integration in Robotics paper

- Built the standalone paper from the architecture, interface, test-plan,
  lab-note, roadmap, and engineering-log evidence record.
- Kept host planning and controller software outside the technical scope by
  treating each software system as a black box with an observable contract.
- Documented the main integration difficulties and corrections: measured
  rotating-bed ratio, short-measurement calibration error, magnetic center and
  angular registration, HX711 rejection and CS1238 calibration, M3/M5 polarity
  and timing, completion-handshake failure injection, drag-chain friction,
  angular rate limits, and compensated geometry.
- Separated verified capability from remaining qualification work, including
  the new 200 ms clearance value, the rare handshake timeout, the expanded
  extrapolated compensation field, and incomplete loaded electrical and
  thermal tests.
- Added an ABET Criterion 3 evidence map that identifies strong support for
  Outcomes 1, 2, 4, 6, and 7, qualifies the written-communication evidence for
  Outcome 3, and explicitly leaves Outcome 5 to separate team-process evidence.
- Added the editable DOCX, PDF export, Markdown source, reproducible figure
  generator, paper figures, and report README entry.
- Final Word render has 20 pages: a cover, a 15-page main body, references, and
  three appendices. Every rendered page was visually checked. The DOCX
  accessibility audit reports zero high, medium, or low findings.
- Evidence: `docs/report/System_Integration_Robotics_Paper.docx` and
  `docs/report/System_Integration_Robotics_Paper.pdf`.
- Category: windows-software, rp23cnc-software, hardware, documentation,
  report, test, safety.

<a id="elog-20261113-make-feed-override-persistent"></a>
### 🟩 2026-11-13 - RP23CNC-SOFTWARE/VERIFIED - Make feed override persistent with transport

- Owner review found that Feed Override remained a separate screen while the
  previous operator console kept feed and Start/Pause/Stop together.
- Added the 10–200% slider, current percentage, −10%, +10%, and 100% reset to
  the fixed bottom deck above Start/Resume, Pause, and Stop.
- Removed the duplicate Feed Override page and Run link. Legacy `#/feed` links
  redirect to Run, preserving bookmarks.
- Feed remains a commanded simulation value and is disabled with the transport
  controls outside demo mode.
- The smoke suite now covers 16 views, feed controls on every view, feed
  adjustment/reset, legacy redirection, and all prior UI behavior.
- A native 720×1280 screenshot confirms the 120-pixel two-row deck leaves the
  main page scrollable without horizontal overflow.
- Evidence: `RPSW-20261113-006`.
- Category: rp23cnc-software, firmware, test, hmi, touchscreen, feed-override,
  transport-controls, user-experience, navigation, documentation.

<a id="elog-20261113-group-machine-tools-by-operator-intent"></a>
### 🟩 2026-11-13 - RP23CNC-SOFTWARE/VERIFIED - Group Machine tools by operator intent

- Owner review found the seven-item Machine tools page difficult to scan as a
  flat list.
- Grouped the same destinations under Inspection & alignment, Machine setup,
  and Host & diagnostics. Each group has a concise intent description.
- Added no extra navigation level and changed no route, control availability,
  or safety behavior.
- The smoke suite verifies exactly three groups and the existing 17 views. A
  native 720×1280 screenshot confirms all seven large rows fit with the fixed
  DRO and transport strip.
- Evidence: `RPSW-20261113-005`.
- Category: rp23cnc-software, firmware, test, hmi, touchscreen, navigation,
  machine-tools, user-experience, information-architecture, documentation.

<a id="elog-20261113-restore-branded-startup-and-inactivity-splash"></a>
### 🟩 2026-11-13 - RP23CNC-SOFTWARE/VERIFIED - Restore branded startup and inactivity splash

- Owner review found that the browser HMI had dispensed with the previous CMY
  ring splash and replaced the timeout with a plain overlay.
- Restored the existing 620×620 cyan-magenta-yellow artwork as a static asset,
  with a six-second rotation around a stationary `XYθ` core and the original
  operator-console typography.
- The startup splash clears on touch/keyboard input or after four seconds. The
  inactivity splash uses the same design with explicit timeout and locked-motion
  messaging, then dismisses on touch and restarts the idle timer.
- Rotation is disabled when reduced motion is requested. The cover dims the UI
  without overwriting the configured panel brightness.
- Native 720×1280 startup and timeout renders were inspected. A one-minute
  virtual-time timeout test passed and the stored five-minute setting was
  restored afterward.
- Physical touch dismissal and long-duration animation stability remain open.
- Evidence: `RPSW-20261113-004`;
  `hmi/assets/cmy-ring-v12.png`.
- Category: rp23cnc-software, firmware, test, hmi, touchscreen,
  splash-screen, inactivity-timeout, branding, cmy, accessibility,
  documentation.

<a id="elog-20261113-restore-pi-settings-and-confirmed-power-controls"></a>
### 🟨 2026-11-13 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Restore Pi settings and confirmed power controls

- The browser HMI had omitted the old QML brightness, timeout, Wi-Fi, restart,
  and shutdown settings even though the loopback settings service still held
  the first three capabilities.
- Added Tools → Pi settings & power with real 1-31 brightness control, a
  touch-to-resume inactivity overlay, read-only network state, and confirmed
  Restart Pi / Power off Pi actions.
- Source-controlled and reinstalled the root settings service under
  `/home/rpi/xytheta-hmi/`. It remains loopback-only, accepts mutations only
  from the local HMI origins, and requires `RESTART` or `POWER OFF` in the
  destructive request body.
- Same-value brightness and timeout writes passed. Allowed-origin preflight
  passed, foreign-origin preflight was rejected, and a reboot request with the
  wrong confirmation returned 400 without invoking systemctl. Power-off also
  rejected a request without its exact confirmation.
- The inactivity timeout was temporarily set to one minute and restored to five
  afterward. A 65-second Chromium virtual-time render showed the full-screen
  touch-to-resume overlay.
- The valid reboot and power-off paths were not executed. They remain an
  approved maintenance-window test; powering off the Pi is not by itself proof
  of plotter idle or pen park.
- A 720×1280 Pi-settings render and 17-view smoke test passed. Wi-Fi connection
  entry remains omitted until a dependable on-screen keyboard is available.
- Evidence: `RPSW-20261113-003`; `hmi/pi/xytheta-settings-service.py`.
- Category: rp23cnc-software, hardware, firmware, test, hmi, touchscreen,
  display-brightness, inactivity-timeout, system-power, restart, poweroff,
  systemd, safety, documentation.

<a id="elog-20261113-restore-persistent-transport-controls"></a>
### 🟩 2026-11-13 - RP23CNC-SOFTWARE/VERIFIED - Restore persistent transport controls on every HMI screen

- Owner review found that the browser HMI lost the always-visible Start, Pause,
  and Stop deck during its move to hierarchical navigation.
- Added a fixed grid row for Start/Resume, Pause, and Stop on every screen. It
  is explicitly a machine-control surface, not a bottom navigation menu.
- The app-bar quick actions and the duplicate Run-card action row were removed
  so each state has one transport location. Pause maps to feed hold; Resume
  appears while held; Stop retains its confirmation.
- Controls remain disabled outside demo mode until a verified sender/supervisor
  is connected. Disabled transport contrast was improved for the light theme.
- The expanded dependency-free smoke test covers all 16 views, global start,
  Pause-to-Resume transition, and Stop cancellation from a non-Run screen.
- Native 720×1280 rendering was visually checked before deployment. Physical
  touch, cold boot, and acknowledged real-controller behavior remain open.
- Evidence: `RPSW-20261113-002`; `hmi/tests/smoke.cjs`.
- Category: rp23cnc-software, firmware, test, hmi, touchscreen,
  user-experience, transport-controls, start, pause, stop, documentation.

<a id="elog-20261113-deploy-ui-only-hmi-kiosk-to-touch-display-2"></a>
### 🟨 2026-11-13 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Deploy UI-only HMI kiosk to Touch Display 2

- RPI4-HMI now serves commit `a8ecec1`'s browser HMI at
  `127.0.0.1:8766` and runs it as a fullscreen Chromium kiosk on the active
  `720x1280` DSI display under Wayland/labwc.
- The original static-file deployment was not reachable: the earlier Python
  process exited with `Address already in use` because the existing
  `xytheta-settings.service` owns loopback port 8765. The settings API was
  preserved unchanged.
- Added a hardened system service for the static server and a restart-managed
  user service for Chromium. The labwc autostart now starts the singleton kiosk;
  the legacy QML launcher and files are retained as a manual fallback.
- The active legacy QML UI was stopped only after the Chromium kiosk was
  running. The kiosk held a Wayland connection and loaded the expected HMI URL.
- Verification covered HTTP `200 OK`, exact source hashes, all requested
  navigation paths, nested Back behavior, dialog cancellation, coordinate-level
  touch input, `720x1280` scale-1 layout, horizontal overflow, and touch-target
  sizes. The dependency-free repository smoke test also passed on the Windows
  Node.js host; Node.js was not installed on the Pi.
- A cold reboot and physical finger/multitouch mapping remain open. No sender,
  camera, calibration, or motion backend was connected, and no hardware motion
  command was sent.
- Evidence: `RPSW-20261113-001`; `hmi/deploy/`;
  `hmi/README.md`; `camera-inspection/touchscreen.md`.
- Category: rp23cnc-software, hardware, firmware, test, deployment, hmi,
  raspberry-pi, touch-display-2, systemd, wayland, labwc, chromium, kiosk,
  documentation, project management.

<a id="elog-20261104-background-gcode-save"></a>
### 🟨 2026-11-04 - WINDOWS SOFTWARE/IMPLEMENTED - Move exact G-code save off the Qt UI thread

- The operator reported that Save G-code appeared to freeze after importing an
  SVG. The window was not deadlocked: the complete exact save pipeline was
  running synchronously on Qt's GUI thread.
- On the active artwork and settings, parsing took `0.052 s`, planning took
  `0.161 s`, and exact compensated G-code generation took `14.108 s`.
  The synchronous save took `14.320 s` and wrote `25,586` lines.
- Single-file Save now snapshots its source, destination, and settings, then
  parses, plans, compensates, subdivides, and writes on a `ConvertWorker`
  background thread. The shared preview progress area reports the current save
  stage and elapsed time.
- Preview and Save cannot run concurrently. Closing requests save cancellation
  and delays shutdown until the worker exits. Cancellation before the write
  stage prevents a cancelled program from being emitted.
- A regression makes exact G-code generation deliberately slow and confirms
  that `convert()` still returns immediately, then verifies the worker writes
  the complete output.
- The complete converter suite passes `618` tests with one expected
  OpenGL-context skip. Exact G-code emission itself still lacks internal
  cancellation checks, so cancellation during that stage waits for generation
  to return even though the UI remains responsive.
- Evidence: `WSW-20261104-001`.
- Category: windows-software, converter, save, qt, ui-freeze,
  background-worker, exact-compensation, responsiveness.

<a id="elog-20261103-join-touching-contours"></a>
### 🟨 2026-11-03 - WINDOWS SOFTWARE/IMPLEMENTED - Join endpoint-touching SVG contours

- The operator asked for continuous pen-down operation unless travel truly
  requires a lift. The active cubic-space-division SVG contains many pieces of
  connected lines encoded as separate polylines.
- Added the opt-in **Join touching contours (keep pen down)** transform. It
  merges open contours whose endpoints touch within `0.02 mm` by default,
  including reversed endpoints and selecting the smallest turn at junctions.
- Larger gaps still force pen-up travel. Closed contours remain independent,
  and tagged Wave/Fill contours bypass the generic join.
- The current SVG parses to `53,693` open contours; exact joins reduce this to
  `38,389`, and the default `0.02 mm` tolerance reduces it to `38,001`,
  eliminating `15,692` potential pen cycles before clipping and planning.
- Focused path-join tests cover endpoint orientation, tolerances, closed loops,
  tagged rows, G-code headers, pen-cycle reduction, and UI availability.
- The complete converter suite passes 616 tests with one expected
  OpenGL-context skip.
- A complete preview and print-time comparison on the large source artwork
  remain required.
- Evidence: `WSW-20261103-002`.
- Category: windows-software, svg, path-planning, pen-cycle, contour-join,
  continuous-pen, performance.

<a id="elog-20261103-ironwood-turtletoy"></a>
### 🟩 2026-11-03 - WINDOWS SOFTWARE/VERIFIED - Add Ironwood Turtletoy woodcut

- Added a paste-ready Turtletoy creation that uses only `Canvas`, `Turtle`, and
  the required `walk(i)` entry point.
- The woodcut scene depicts a bearded flannel-clad lumberjack with one hand on
  a long axe planted in an end-grain chopping block, framed by pines and a
  geometric sunrise.
- The sketch produces `272` strokes and `1,734` points within Turtletoy's
  native `-100..100` canvas bounds.
- Added a local Turtletoy-compatible SVG capture utility and an execution
  regression that runs the sketch and checks its bounds and geometry counts.
- Evidence: `WSW-20261103-001`.
- Category: windows-software, generative-art, turtletoy, svg, plotter-art,
  woodcut, single-pen.

<a id="elog-20261102-m5-clearance-200ms"></a>
### 🟨 2026-11-02 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Raise M5 clearance pulse to 200 ms

- At the project owner's direction, `PEN_CLEAR_EXTRA_LIFT_MS` increased from
  `130` to `200` ms of full-drive UP after the M5 force-release point.
- At the E-09F measured rate of about `1.75 mm` per `100 ms`, the new pulse
  targets about `3.50 mm` above release, adding about `1.23 mm` to the prior
  130 ms setting.
- The existing sequence, GP2 stop guard, release debounce, 300 ms settle, and
  fresh clear-state tare are unchanged. `PEN_CLEAR_VALID` remains true because
  this increases clearance above the T-01H-accepted value.
- The physical gap, 30-cycle no-drag behavior, first-try M3 contact, GP2
  non-contact during ordinary M5, and warm-seek budget remain open.
- The toolhead firmware compiles successfully after the change.
- Evidence: `RPSW-20261102-001`.
- Category: rp23cnc-software, hardware, toolhead, pen-clear, m5, clearance,
  drag, owner-override.

<a id="elog-20261101-rotating-wave-row-lock"></a>
### 🟨 2026-11-01 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Preserve Wave row pitch under Xθ/Yθ

- The operator confirmed that the equidistant Wave screen fixes row pitch with
  XY-only motion and requested the same behavior with the rotating bed,
  including descending serpentine rows.
- Independent per-row A schedules made grblHAL's linear X/Y/A interpolation
  change paper-space row separation. A controlled coupon had a `0.0001 mm`
  XY-only gap spread but `0.06437 mm` under Xθ/Yθ.
- Explicit ascending/descending rows with the spacing guard now share one
  bed-angle schedule at each along-row position. Emitted and previewed draw
  moves receive spacing-aware interpolation subdivisions.
- The new regression covers both row orders and all four CMYK screen angles.
  Final paper-space gap spreads are `0.000638`, `0.002383`, `0.001970`, and
  `0.002153 mm`, below the `0.005 mm` bound. The shared schedules still sweep
  about `52-80°` of A.
- The set manifest and G-code now record the shared row-angle lock.
  `check_cmyk_wave_spacing.py` accepts XY-only and Xθ/Yθ sets, samples
  rotating interpolation, and rejects rotating manifests without the lock.
- The synthetic G-code move count rises from `1,824` to `2,735-2,982`.
  Physical print time and row quality remain to be measured.
- The complete converter suite passes 606 tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261101-007` and
  `docs/report/lab-notes/2026-11-01-m-13-x-theta-equidistant-row-audit.md`.
- Category: windows-software, hardware, cmyk, wave-screen, x-theta, y-theta,
  equidistant, serpentine, row-lock.

<a id="elog-20261101-rotated-wave-row-direction"></a>
### 🟨 2026-11-01 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Correct rotated Wave row direction after the SVG Y flip

- Descending Wave row order significantly improved the CMYK print through
  cyan, magenta, and yellow. Black still appeared to revisit row fragments in
  an unstable order badly enough that the operator stopped a multi-hour print.
- Black is the 45° screen. Row ordering projected runs onto the pre-`flip_y`
  angle even though SVG parsing mirrors Y, making the true paper-space row axis
  the opposite diagonal. At 45° that collapses the along-row projection to
  nearly zero, so contour sort and reversal depend on coordinate noise.
- The earlier stored Jeep set is ascending, not the later descending trial.
  Its black G-code begins with contour IDs `4,3,1,2,6,5` and mixed physical row
  directions, independently reproducing the defect.
- `planned_contours()` now negates the row-screen angle when `flip_y` is active.
  The 45° regression failed before the fix and now passes for both ascending and
  descending modes.
- The focused suites pass 125 tests. The complete converter suite passes 603
  tests with one expected OpenGL-context skip.
- A fresh four-pass physical print and elapsed-time record remain required
  before row ordering becomes the production default.
- Evidence: `WSW-20261101-006` and
  `docs/report/lab-notes/2026-11-01-m-13-cmyk-black-row-direction.md`.
- Category: windows-software, hardware, cmyk, wave-screen, contour-order,
  image-flip, 45-degree, striation.

<a id="elog-20261101-correct-15-inch-stock"></a>
### 🟩 2026-11-01 - WINDOWS SOFTWARE/HARDWARE/VERIFIED - Correct default stock to 15-inch media

- The project owner confirmed the round stock is 15 inches in diameter; the
  prior 14-inch default would unnecessarily clip the planner to a
  `342.900 mm` drawable diameter.
- The default stock is now `381.000 mm`. With the existing `6.350 mm` rim
  margin, the stock itself permits a `368.300 mm` (14.5-inch) rim-clear
  diameter, but the `180.000 mm` gantry-reach radius is tighter and makes the
  usable and compensation diameter `360.000 mm`.
- Derived profile `f85ec410dbac` retains centered dense-v3 profile
  `18bfb4ed1c33`'s measured samples and corrections, then extends its
  local-affine coverage from `165.100` to `180.000 mm`. The selected-angle
  maximum correction is `1.142 mm` and the extreme boundary correction is
  `1.057 mm`, below the 5 mm safety cap.
- Calibration generators now model 15-inch round stock. The focused
  bed-compensation, CMYK, rotation-calibration, and Wave diagnostic suites
  pass 167 tests.
- The complete converter suite passes 602 tests with one expected
  OpenGL-context skip.
- The outer `14.900 mm` annulus remains extrapolated and requires the
  stationary edge-band verification already tracked in the roadmap.

<a id="elog-20261101-persist-cmyk-artwork-recipe"></a>
### 🟩 2026-11-01 - WINDOWS SOFTWARE/VERIFIED - Persist each artwork's CMYK recipe across restarts

- Restarting the converter restored the Jeep image and placement but reset the
  CMYK controls because the sidecar stored only artwork offsets.
- The per-artwork `.theta-layout.json` format is now version 2 and stores
  opt-in generator-tab state. The CMYK hook captures image controls, screen
  geometry, carrier and row ordering, kinematics, page layout, pen offsets,
  measured alignment values, and preview/write selections.
- Restore invalidates plan caches so the next preview rebuilds from the saved
  recipe. Version-1 placement-only sidecars remain supported.
- The two-window artwork re-import regression and the legacy version-1
  restoration regression pass.
- The complete converter suite passes 602 tests with one expected
  OpenGL-context skip.
- Reopening the Jeep image in the restarted application restored the complete
  recipe and built a 242,067-move Preview.

<a id="elog-20261101-wave-row-order"></a>
### 🟨 2026-11-01 - WINDOWS SOFTWARE/IMPLEMENTED - Add monotonic row ordering for CMYK Wave output

- The operator localized the remaining striations to pen returns into an
  earlier Wave-row band to finish a disconnected image area.
- The CMYK Kinematics group now offers planner-optimized, rows-ascending, and
  rows-descending contour order. Row modes preserve each generated row's exact
  identity through SVG parsing, finish split fragments in that row, and
  alternate the along-row direction in a serpentine sweep.
- A controlled eight-contour grid reproduces the current problem:
  `planned_contours()` changes source order `0..7` into `0,6,5,3,1,7,2,4`.
  The new row modes emit ascending `0..7` and descending `7..0` exactly.
- Row modes bypass the generic nearest-endpoint/2-opt contour reorder while
  selecting the efficient direction for each row and fragment.
- A static contour-gap estimate for the current Jeep recipe changes predicted
  pen-up time by `-1.7` to `+4.6 minutes` per ink, or about ten minutes added
  across all four passes at `F3000`. Planner-optimized therefore remains the
  default; the row modes are an opt-in physical discriminator.
- The focused contour-order and CMYK-tab suites pass 111 tests.
- The complete converter suite passes 601 tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261101-003`.
- Category: windows-software, hardware, cmyk, wave-screen, contour-order,
  row-sweep, striation, planner.

<a id="elog-20261101-expand-printable-canvas-13p5in"></a>
### 🟨 2026-11-01 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Expand printable canvas to 13.5 inches

- The project owner requested a 0.5-inch larger printable diameter without
  changing the current Jeep CMYK recipe.
- The default 14-inch stock margin changed from 12.7 to 6.35 mm, increasing the
  drawable and compensation diameter from 330.2 to 342.9 mm.
- Profile `057313c41e21` retains the measured samples and corrections from
  centered dense-v3 profile `18bfb4ed1c33` and expands its declared local-affine
  coverage from 165.100 to 171.450 mm.
- A0 spatial error remains `0.518 / 0.890 mm` RMS/max, A0 control remains
  `0.353 / 0.783 mm`, and leave-one-station-out remains `0.274 / 0.760 mm`
  with `50.2 %` improvement.
- The extreme correction at the new declared boundary is 0.962080 mm, below
  the 5 mm safety cap. The added 6.35 mm annulus is extrapolated and still
  requires a physical edge-band verification.
- Forty-three bed-compensation tests and 101 CMYK-tab tests pass.
- Evidence: `WSW-20261101-002`.
- Category: windows-software, hardware, bed-compensation, printable-canvas,
  dense-v3, extrapolation, cmyk.

<a id="elog-20261101-legacy-wave-current-mesh-diagnostic"></a>
### 🟨 2026-11-01 - WINDOWS SOFTWARE/IMPLEMENTED - Add legacy Wave diagnostic on the current mesh

- The CMYK selector now exposes **Wave screen - legacy phase-locked depth
  (diagnostic)** alongside the production equidistant-row screen.
- The legacy option restores the pre-2026-10-29 `waves_zero` geometry while
  leaving the Machine-tab compensation path unchanged. With shipped defaults,
  it applies centered dense-v3 profile `18bfb4ed1c33` raw instead of the
  production row-locked projection.
- The option is intentionally non-production behavior: row-specific tone
  depth can alter adjacent paper-space row gaps.
- Focused tests confirm the legacy route passes
  `allow_variable_wave_spacing=True`, selects the dense-v3 profile, and plans
  with `row_locked_compensation=False`. The selector, all four layer builds,
  production row-lock behavior, and set-manifest test pass.
- The full converter suite passes `591` tests with one expected OpenGL-context
  skip.
- Physical old-Wave/new-mesh comparison remains pending.
- Evidence: `WSW-20261101-001`.
- Category: windows-software, hardware, cmyk, wave-screen, legacy,
  diagnostic, bed-compensation, dense-v3, striation.

<a id="elog-20261031-phase-modulated-wave-frequency"></a>
### 🟨 2026-10-31 - WINDOWS SOFTWARE/IMPLEMENTED - Vary Wave carrier frequency without moving row baselines

- The equidistant Wave screen previously used one fixed wavelength equal to
  twice the row pitch. Every row crest and trough therefore aligned in
  repeated vertical columns, which can create stripe-like moiré independently
  of row spacing.
- The carrier now varies frequency smoothly across the image using two
  non-matching modulation periods. Default instantaneous-frequency variation
  is `18 %`.
- Every row still receives exactly the same phase and vertical displacement at
  each X position. A synthetic `4 mm` pitch control measures crest intervals
  from `6.756-9.168 mm` while every adjacent row gap remains exactly
  `4.000000 mm`.
- **Vary Wave frequency across image (break banding)** is enabled by default
  for Wave screen and can be disabled for a constant-frequency comparison.
  Set manifests record the mode and percentage.
- Evidence: `WSW-20261031-001`.
- Category: windows-software, hardware, cmyk, wave-screen,
  variable-frequency, phase-locked, row-spacing, banding.

<a id="elog-20261030-row-locked-wave-bed-compensation"></a>
### 🟨 2026-10-30 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Row-lock Wave compensation instead of disabling the mesh

- The no-compensation guard from `WSW-20261030-002` proved the row failure but
  discarded the required bed correction. The raw profile changed Ben2
  final-machine adjacent gaps by `0.224830-0.323477 mm`.
- Wave jobs now keep profile `18bfb4ed1c33` and apply a row-locked projection.
  At each along-row coordinate, the full measured field is averaged across the
  perpendicular coordinate; that common displacement is applied to every
  parallel row. The discarded row-normal variation is the part that changes
  pitch by construction.
- The projected field retains `50.9-65.5 %` of raw correction energy depending
  on ink angle. It is a constrained transform, not the raw mesh unchanged.
- The canonical 199-column final-machine audit now measures
  `0.002432/0.002255/0.000115/0.001541 mm` spread for
  cyan/magenta/yellow/black, all below `0.005 mm`.
- All four programs identify the full profile fingerprint, projection maximum,
  full maximum, and per-ink row angle in the header. The set manifest records
  `row_locked_projection`; the spacing checker rejects raw compensated output
  and validates active-profile identity.
- The first application preview exposed a fingerprint formatter defect:
  the angle-list string was passed to `%d`, raising `TypeError` before
  planning. The format now uses `%s`, and the projection regression checks the
  generated 12-character fingerprint directly.
- The four canonical files pass macro parsing and strict motion checks with
  zero A motion. The complete converter suite passes `588` tests with one
  expected OpenGL-context skip. A physical four-ink comparison print remains
  required.
- Evidence: `WSW-20261030-003`,
  `docs/research/2026-10-30-row-locked-bed-compensation.md`, and
  `docs/report/lab-notes/2026-10-30-ben2-yellow-row-end-boundary.md`.
- Category: windows-software, hardware, cmyk, wave-screen, row-spacing,
  bed-compensation, projected-mesh, final-machine-coordinates, ben2.

<a id="elog-20261030-ben2-machine-space-wave-spacing"></a>
### 🟩 2026-10-30 - WINDOWS SOFTWARE/HARDWARE/VERIFIED - Bed compensation warped all four Ben2 row grids

- The earlier red-dot investigation measured the compensated lattice after
  inverse-decoding it back into paper space. That missed the acceptance plane:
  the rows physically execute from final machine `X/Y`, where compensation had
  compressed and expanded adjacent gaps by up to `0.323 mm`.
- A direct final-machine-coordinate audit at 199 columns found compensated
  ranges of cyan `1.807922-2.048475 mm`, magenta `1.819102-2.050997 mm`,
  yellow `1.731065-2.054542 mm`, and black `1.810685-2.035515 mm`.
- CMYK **Wave screen - equidistant rows** now has a default spacing guard that
  removes the displacement profile from the effective job. The same four
  canonical programs then measure spreads of `0.002476`, `0.002188`,
  `0.000100`, and `0.001555 mm`, all below the tightened `0.005 mm` bound.
- Other screen styles still inherit bed compensation. Unchecking the Wave
  guard explicitly opts back into positional correction and accepts that the
  exact row lattice is no longer guaranteed. The saved set manifest records
  the guard and effective compensation path.
- A dedicated dark-tone regression now proves that changing from 15 % to full
  tone increases the sampled common wave offset from `0.295` to `1.951 mm` at
  the same sine phase while all adjacent gaps remain exactly `4.000000 mm`;
  darkness cannot alter row baselines.
- Canonical Ben2 files and SHA-256:
  cyan `5CC24D7DD32F8DA43167A0DBC803109D51DBA6394E92FE2CDBD21352EA274290`,
  magenta `718706CD5E275D1D883C4B265440ECE353C6123807448B69C6B3BEFB6F028DC4`,
  yellow `590E9B4C60965EDF33255A2A22885029023C382BE780D675A8DB03A9D1A49563`,
  black `2789596CB5BADC4A0026726CCA773A67BF88E8B1C251DCAA035FE672A5F7683B`.
- All four pass macro parsing and strict motion checks with zero A motion.
  The converter suite passes `582` tests with one expected OpenGL-context skip.
- Evidence: `WSW-20261030-002` and
  `docs/report/lab-notes/2026-10-30-ben2-yellow-row-end-boundary.md`.
- Category: windows-software, hardware, cmyk, wave-screen, bed-compensation,
  final-machine-coordinates, row-spacing, ben2.

<a id="elog-20261030-ben2-row-end-boundary"></a>
### 🟥 2026-10-30 - WINDOWS SOFTWARE/HARDWARE/SUPERSEDED - Initial red-dot conclusion measured paper space

- The initial reconstruction inverse-decoded the latest yellow program from
  SHA-256 `9CC04A...D6F5C5` and sampled its planned paper paths at 19 columns.
  It found only the `1.9155 mm` base pitch or integer multiples in that frame.
- That frame concealed the compensation field's effect on the final machine
  commands. The complete correction and all-four-ink evidence supersede this
  conclusion.
- Image-mask row termination remains a separate real effect, but it is not a
  complete explanation of the observed spacing.
- Evidence: `docs/report/lab-notes/2026-10-30-ben2-yellow-row-end-boundary.md`.
- Category: windows-software, hardware, cmyk, wave-screen, row-ending,
  image-mask, ben2.

<a id="elog-20261030-photo-fidelity-wave-auto"></a>
### 🟨 2026-10-30 - WINDOWS SOFTWARE/IMPLEMENTED - Preserve photo fidelity in Wave-screen Auto

- The live CMYK landscape preview showed that Auto was selecting `240 %`
  contrast, `60 %` brightness, `0.60` ink gamma, `115 %` saturation, and
  `85 %` GCR. The blue sky and pale cloud field became a dense red, magenta,
  and black screen.
- Wave-screen Auto now uses an exposure-preserving path driven by source
  luminance percentiles, tonal span, and 90th-percentile chroma. It also opens
  the exact row pitch to at least `3.4` pen widths so dark regions do not become
  a fully inked stack. The loaded image now resolves to `120 %` contrast,
  `150 %` brightness, `1.40` gamma, `100 %` saturation, `35 %` GCR, and
  `1.20 mm` pre-scale pitch (`2.76 mm` on paper), with a `100 % / 1.5 mm`
  unsharp mask.
- The live preview comparison retained the blue sky region, separated the warm
  cloud highlights, and preserved the foreground without the previous
  all-over dense tint.
- This improves parameter selection within the fixed-pitch Wave screen; it
  does not turn the binary row mask into a continuous-tone photographic
  process.
- Evidence: `WSW-20261030-001` and
  `docs/report/lab-notes/2026-10-30-cmyk-wave-photo-auto-preview.md`.
- Category: windows-software, cmyk, auto-photo, wave-screen, image-fidelity.

<a id="elog-20261029-ben2-wave-spacing-classification"></a>
### 🟩 2026-10-29 - WINDOWS SOFTWARE/VERIFIED - Ben2 row-gap variation is in the saved G-code

- The printed Ben2 yellow file used `waves_zero` (phase-locked,
  variable-depth) even though the current requirement is exact row pitch.
  Decoding its X/Y/A commands back through rotation and compensation measured
  adjacent paper-row gaps from `1.791` to `2.049 mm`.
- An otherwise identical `waves_even` generation holds a nominal
  `1.91546 mm` gap across the page, with only `0.000216 mm` variation at
  off-centre sampled columns. Its frame centre, compensation, image source,
  ink processing, and scale match the original recipe.
- The normal CMYK selector now exposes only **Wave screen - equidistant rows**.
  The core promotes legacy `waves` and `waves_zero` requests to that geometry
  by default; only diagnostic tools can explicitly request variable spacing.
  Set manifests distinguish `identical_translated_rows`,
  `shared_zero_anchored`, and `bounded_row_depth`.
- Corrected file hash:
  `4BDE0728D6273F73CBA10159B210C8FE810202CFC2B3F4333B0B6E63EBCCCABD`.
  Macro parsing and strict motion checks pass.
- The complete corrected CMYK set now exists beside that file. Decoding all
  four layers into their effective paper-screen frames (Y flip makes the
  screen angles `-15/-75/0/-45 deg`) produced base pitches of
  `1.915506/1.915488/1.915457/1.915490 mm`; every observed row plane is an
  integer multiple of its layer pitch, with at most `0.001125 mm` residual.
- A later XY-only Ben2 print reproduced the unequal gaps because it was saved
  by a stale pre-fix converter process: its manifest still recorded
  `waves_zero`. The standard four Ben2 files have now been replaced with
  exact-pitch XY-only programs; A velocity and bed-step counts are zero in all
  four strict motion checks. The obsolete `waves_zero` files were backed up
  outside the repository under
  `%TEMP%\theta-ben2-waves-zero-xy-20261029-205329`.
- Focused CMYK/coupon regression coverage passes `98` tests, including legacy
  promotion and UI-selector guards.
- The full converter suite passes `576` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261029-008` and
  `docs/report/lab-notes/2026-10-29-ben2-yellow-row-spacing-classification.md`;
  physical print verification remains pending.
- Category: windows-software, cmyk, wave-screen, row-spacing, manifest, ben2.

<a id="elog-20261029-promote-centered-dense-v3"></a>
### 🟨 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/PROMOTED BY OWNER - Centered dense v3 becomes default

- The project owner explicitly selected candidate `18bfb4ed1c33` as the
  converter default despite its independent verification missing the formal
  maximum and improvement gates.
- The profile reduces aggregate RMS from `0.550` to `0.486 mm` and improves
  every angle-stage RMS, but its maximum is `1.171 mm` and improvement is
  `11.6 %`.
- Default coverage changes from the extrapolated `171.450 mm` radius to the
  measured `165.100 mm` radius. Default bed margin changes from `6.35` to
  `12.7 mm`; the prior 13.5-inch profile remains explicitly selectable.
- Promoted profile file:
  `samples/gcode/bed-error-compensation-2026-10-29-dense-v3-centered.json`.
  The correction maximum remains `1.142 mm`, below the 5 mm bound.
- Focused planner and CMYK inheritance tests pass.
- Evidence: `WSW-20261029-007`,
  `docs/changes/windows-software/2026/2026-10-29-promote-centered-dense-v3-profile.md`.
- Category: windows-software, hardware, bed-compensation, dense-mesh,
  default-profile, owner-override.

<a id="elog-20261029-centered-dense-v3-verification-failed"></a>
### 🟥 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/FAILED - Centered dense v3 profile fails verification

- The independent compensated v3 verification sheet was threshold-repeatable
  and improved every angle-stage RMS, but did not meet the promotion gates.
- Overall RMS changed from `0.550` to `0.486 mm`; maximum error changed from
  `1.163` to `1.171 mm`; improvement was `11.6 %`.
- The required limits are `0.35 mm` RMS, `0.90 mm` maximum, and at least
  `30 %` improvement. Candidate `18bfb4ed1c33` is rejected.
- The active profile remained `4bad792e35ad` at the time of this verification
  decision. The owner later chose to promote `18bfb4ed1c33` by explicit
  override. The verification is retained for principled refinement analysis,
  not as a replacement calibration sheet.
- Evidence:
  `docs/report/lab-notes/2026-10-29-m-12-dense-v3-centered-compensated-verification.md`.
- Category: windows-software, hardware, bed-compensation, dense-mesh,
  verification, failed-test.

<a id="elog-20261029-centered-dense-v3-calibration"></a>
### 🟩 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/CANDIDATE - Centered dense v3 calibration passes fitting gates

- The centered v3 auto sheet produced complete measurements across thresholds
  20/55/80 with identical station coordinates.
- A0 spatial error is `0.518 mm` RMS / `0.890 mm` maximum, A0 control is
  `0.353 / 0.783 mm`, and leave-one-out prediction is
  `0.274 / 0.760 mm`; the fitted profile improves the raw field by `50.2 %`.
- Candidate `18bfb4ed1c33` covers `165.100 mm` with a `1.142 mm` maximum
  correction. It is not active yet: the existing `4bad792e35ad` profile remains
  the default until the independent compensated verification passes.
- Generated the 91-station centered verification sheet with matching numbering;
  macro parsing and strict motion checks pass.
- Evidence: `WSW-20261029-006`,
  `docs/report/lab-notes/2026-10-29-m-12-dense-v3-centered-calibration.md`.
- Category: windows-software, hardware, bed-calibration, bed-compensation,
  dense-mesh, p100, candidate, verification-pending.

<a id="elog-20261029-p100-east-south-offset"></a>
### 🟨 2026-10-29 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - Shift P100 registration east and south

- The operator requested that the P100 registered pen move 2.3 mm east and
  0.7 mm south from the current parked frame, then reported that east
  overshot and requested successive west corrections of 1.0 mm and 0.45 mm.
- Because increasing the P100 axis-centre correction moves the pen east/north,
  the final source values are X `2.30 / Y 0.31`: a net 0.85 mm east and
  0.7 mm south from the prior frame.
  `sensor_to_pen` remains `(0.0, -29.4892)`.
- At the centroid, the registration write becomes
  `G10 L20 P1 X-2.30 Y-29.7992`.
- Verification: P100/P115 safety validation passes, all 17 repository macros
  parse safely, and all 20 rotation-calibration tests pass.
- Controller deployment is pending: TCP port 21 on `10.10.10.2` was
  unreachable and two pings timed out. The controller retains its old macro.
- Evidence: `RPSW-20261029-001`,
  `docs/report/lab-notes/2026-10-29-p100-east-south-offset-deployment-pending.md`.
- Category: rp23cnc-software, hardware, grblhal, p100, registration,
  pen-center, offset, deployment-pending.

<a id="elog-20261029-pen-clear-no-drag-diagnostic"></a>
### 🟨 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Add one-start pen-clear diagnostic

- Added `bed-error-map`-independent T-01H coverage:
  `samples\gcode\pen-clear-no-drag-30.gcode` draws 30 isolated witness strokes
  on ordinary paper and jogs between them at ten each of `F300`, `F1000`, and
  `F3000`.
- The program uses the normal `M3`/`M5` and `P115` handshakes, has no manual
  pauses, and finishes with the normal full retract and park. It needs one
  initial Cycle Start.
- Verification: macro parsing and strict motion checks pass. The generated
  program has 30 witness strokes and 30 same-height pen-up jogs.
- Evidence: `WSW-20261029-005`,
  `docs/changes/windows-software/2026/2026-10-29-pen-clear-no-drag-diagnostic.md`.
- Category: windows-software, hardware, toolhead, pen-clear, T-01H,
  diagnostic.

<a id="elog-20261029-dense-v3-auto-pen-up-drag"></a>
### 🟥 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/FAILED - Dense v3 auto sheet shows pen-up drag

- The first compact v3 auto-sheet photo contains intended station marks plus
  one visually confirmed long pen-up drag. An automated contrast check raised
  four additional candidates, but visual review did not confirm them.
- The confirmed travel is preceded by `M5` and `G65 P115 Q1 A1 W2`; this is
  not a missing converter command or planner displacement. Intermittent
  physical clearance remains the leading cause.
- The deployed toolhead build was not captured. Confirm whether the running
  firmware includes `PEN_CLEAR_EXTRA_LIFT_MS=130` and repeat the 30-cycle
  T-01H no-drag check before increasing the pulse again.
- The 1684 x 2236 photo initially exposed an extractor limitation: all
  fiducials were below the old 40 px/100-pixel floor. Compact fiducials are now
  accepted and ranked by their 4 mm/7 mm V-arm pattern.
- Proximity-only fiducial selection initially confused the bottom-left
  fiducial with a station mark, warping the field by about 10 mm. Per-mark
  template refinement then made all 819 station coordinates identical across
  thresholds 20/55/70/80.
- The corrected field still fails profile gates: A0 spatial is
  `0.594 / 1.705 mm`, A0 control is `0.297 / 0.655 mm`, and leave-one-out is
  `0.676 / 3.689 mm` with `42.1 %` improvement. Keep the sheet as unaccepted
  evidence.
- Verification: all `65` focused bed tests and all `575` converter tests pass
  with one expected OpenGL-context skip. Evidence and the reviewed travel
  overlay are in
  `docs/report/lab-notes/2026-10-29-m-12-dense-v3-auto-pen-up-drag.md`.
- Evidence: `WSW-20261029-004`.
- Category: windows-software, hardware, bed-calibration, dense-mesh,
  pen-clear, M5, T-01H, failed-test, photo-measurement.

<a id="elog-20261029-unattended-bed-calibration-dwell"></a>
### 🟨 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Add a one-start calibration mode

- The operator reports the installed pen dries immediately. The dense
  calibration can now replace its eight interactive `M0` stops with timed
  `G4` dwells while preserving the original manual program.
- `--pass-dwell-seconds 5` generated
  `bed-error-map-dense-91-v3-auto.gcode`: no `M0` stops, eight `G4 P5` dwells,
  and one required initial Cycle Start. The pen is cleared and the bed returns
  to A=0 before each dwell.
- The generator also accepts `0` for continuous pass changes and rejects
  negative, infinite, or NaN dwell values. Automatic output uses an `-auto`
  suffix.
- Verification: all `63` focused bed tests and all `570` converter tests pass
  with one expected OpenGL-context skip. Macro parsing and strict motion checks
  pass with the same 2,336 drawing / 1,069 travel moves as the manual sheet.
- Evidence: `WSW-20261029-003`,
  `docs/changes/windows-software/2026/2026-10-29-unattended-bed-calibration-dwell.md`.
- Category: windows-software, hardware, bed-calibration, dense-mesh,
  pass-control, unattended, drying-dwell.

<a id="elog-20261029-dense-bed-v2-rejected-v3"></a>
### 🟨 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Reject dense v2 and issue v3 extraction

- The completed `dense-91-v2` physical photo was not repeatable. Changing the
  station threshold across 55/60/70/80 moved extracted coordinates by
  `0.993-1.064 mm` RMS with maxima from `3.462` to `5.206 mm`.
- V2 failed every fit: at threshold 55, A0 control was
  `1.257 mm` RMS / `2.532 mm` maximum and leave-one-out was
  `0.639 / 3.089 mm`. Nearby thresholds produced the same failure. No profile
  was created or promoted.
- The dense layout now has immutable `dense-91`, `dense-91-v2`, and current
  `dense-91-v3` definitions. V3 changes only the lane offset from 5 mm to
  6 mm, raising the closest within-station edge separation from `0.5355` to
  `1.2426 mm`.
- Fiducial extraction now chooses the shared V junction from its two incident
  arms instead of the candidate nearest a seed prediction. A biased-seed
  regression failed before the fix, then recovered all four junctions and all
  819 synthetic v3 station marks afterward.
- Generated v3 calibration and verification programs have 7,694/7,696 lines,
  823-row companion CSVs, eight pauses, and accepted-profile fingerprint
  `4bad792e35ad`. Both pass macro parsing and strict motion checks.
- Verification: all `60` focused bed tests and all `567` converter tests pass
  with one expected OpenGL-context skip.
- Evidence: `WSW-20261029-002`,
  `docs/changes/windows-software/2026/2026-10-29-dense-bed-v3-measurement-hardening.md`,
  and `docs/report/lab-notes/2026-10-29-m-12-dense-v2-photo-rejected.md`.
- Category: windows-software, hardware, bed-calibration, dense-mesh,
  photo-measurement, fiducial, failed-test.

<a id="elog-20261029-dense-bed-label-clearance"></a>
### 🟥 2026-10-29 - WINDOWS SOFTWARE/HARDWARE/CORRECTED - Dense bed labels collided with pass lanes

- The first physical `dense-91` sheet showed marks crossing many station
  numbers. Exact geometry reproduced 13 lane/label intersections across the
  45/135/225/270 degree passes. Reference marks did not intersect labels, but
  merged components would make photo extraction unreliable.
- Preserved the issued `dense-91` layout and added corrected `dense-91-v2`.
  Pass lanes shrink from 7 mm to 5 mm and labels move from 10 mm to 14 mm
  inward. Minimum label-to-any-mark separation is now `3.790 mm`.
- Generated both `bed-error-map-dense-91-v2.gcode` and
  `bed-error-verify-dense-91-v2.gcode`, with matching 823-row CSVs and the same
  91 station numbers. The active profile remains `4bad792e35ad`.
- Verification: the new red-first clearance regression failed at zero distance
  before the change and passes afterward. All `56` focused bed tests and all
  `563` converter tests pass with one expected OpenGL-context skip; both G-code
  files pass macro and strict motion checks. The current v1 sheet cannot be
  repaired in place.
- Evidence: `WSW-20261029-001`,
  `docs/changes/windows-software/2026/2026-10-29-dense-bed-label-clearance.md`.
- Category: windows-software, hardware, bed-calibration, dense-mesh,
  station-label, layout-collision, photo-measurement.

<a id="elog-20261028-dense-bed-calibration-mesh"></a>
### 🟨 2026-10-28 - WINDOWS SOFTWARE/IMPLEMENTED - Add a 91-station dense bed mesh

- The accepted 37-station field leaves 45-65 mm radial and 22.5-45 degree
  angular gaps. Its verified residual reaches `0.591 mm`, while reconstructed
  Ben2 yellow motion has a `1.154 mm` minimum adjacent centerline against the
  `1.05 mm` envelope and no commanded crossing. The remaining `0.104 mm`
  margin makes repeatable mesh error a credible near-contact contributor.
- Added `--layout dense-91`: 91 stations at 30/60/90/120/148.5 mm radii with
  6/12/18/22/32 points per ring. The layout uses 3 mm L arms, 7 mm lanes,
  1.8 mm labels, and smaller fiducials positioned clear of the outer lanes.
- Generated `bed-error-map-dense-91.gcode` and its 823-row CSV. The sheet has
  819 station marks plus four fiducials, reaches 164.0 mm radius, and retains
  the original nine passes and eight drying pauses. Existing 37-station output
  and profile remain unchanged.
- Measurement CSVs now carry `layout_id`; photo extraction and analysis select
  the matching geometry automatically, while older CSVs still resolve to the
  standard layout.
- Verification: all `55` focused bed tests and all `562` converter tests pass
  with one expected OpenGL-context skip, including 91-station program, CSV,
  layout-mismatch, and fiducial-clearance regressions. Macro parsing and strict
  motion preflight pass. No physical dense sheet has been printed.
- Evidence: `WSW-20261028-002`,
  `docs/changes/windows-software/2026/2026-10-28-dense-bed-calibration-mesh.md`.
- Category: windows-software, hardware, bed-calibration, bed-compensation,
  dense-mesh, photo-measurement.

<a id="elog-20261028-cmyk-luminance-sharpening"></a>
### 🟨 2026-10-28 - WINDOWS SOFTWARE/IMPLEMENTED - Complete CMYK luminance sharpening

- Recovered the owner's unexposed luminance unsharp mask from its partial
  `prepare_image_tones` patch and finished the CMYK workflow around it. The
  tab now ships with **Sharpen** enabled at 70 %, a 1.5 mm on-paper radius,
  and editable amount/radius controls.
- The mask runs after auto levels and before the colour and ink curves. A
  common luminance-detail field is added to all RGB channels, avoiding
  channel-specific edge fringes. The physical radius is converted from the
  fitted on-paper millimetres per pixel, with Artwork scale removed before
  preparation so the entered radius stays physical after the shared scale.
  The calibration sheet remains unprocessed.
- Sharpening settings now invalidate the cached CMYK layers and are recorded
  in the version-3 print-set manifest. Existing version-2 manifests remain
  readable; the new field is additive.
- Verification: all `92` CMYK-tab tests and all `553` converter tests pass
  with one expected OpenGL-context skip, including a new soft-edge regression
  and manifest/cache checks. A visual comparison at 0/70/140 % showed facial
  detail improving at 70 % and halos appearing at 140 %, which fixed the
  shipped default. No physical print comparison has been made.
- Evidence: `WSW-20261028-001`,
  `docs/changes/windows-software/2026/2026-10-28-cmyk-luminance-sharpening.md`.
- Category: windows-software, cmyk, image-processing, sharpening, preview,
  manifest.

<a id="elog-20261026-adaptive-svg-curve-flattening"></a>
### 🟩 2026-10-26 - WINDOWS SOFTWARE/IMPLEMENTED - Flatten SVG curves adaptively

- Replaced the unconditional eight-step curve floor with de Casteljau
  subdivision driven by each Bézier control hull and the configured Tolerance.
- The old algorithm emitted `8,001` points for a synthetic sequence of 1,000
  shallow cubics where one chord per curve was sufficient; the adaptive path
  emits `1,001`. A self-loop cubic that exceeded a `0.05 mm` tolerance now
  stays within it.
- The dense 7,298-path mandala dropped from `560,957` to `60,762` planned
  drawing points at the same `0.25 mm` tolerance, an `89.2 %` reduction.
  Generated text fell from `605,725` to `105,604` lines and from `29.1 MB` to
  `3.6 MB`.
- The maximum measured difference from the previous dense approximation was
  `0.187 mm`, inside the configured `0.25 mm` tolerance. The regenerated
  compensated mandala passes strict motion preflight.
- `GEOMETRY_VERSION` is now `2.7-adaptive-curves`.
- Full converter discovery passes `551` tests with one expected OpenGL-context
  skip. No new physical print was made.
- Evidence: `WSW-20261026-004`,
  `software/tests/test_curve_flattening.py`.
- Category: windows-software, svg, curve-flattening, tolerance, performance,
  gcode-density.

<a id="elog-20261026-post-repair-bed-profile-verified"></a>
### 🟩 2026-10-26 - WINDOWS SOFTWARE/HARDWARE/VERIFIED - Promote post-repair bed profile

- The independent compensated sheet passed every M-12 gate. Overall RMS fell
  from `1.744` to `0.218 mm`, maximum from `2.965` to `0.591 mm`, and improvement
  was `87.5 %`; all seven rotated stages and both A0 controls improved.
- Extraction resolved 4 fiducials, 333 station Ls, and 74 labels with
  `3.450 / 6.427 / 9.943 px` assignment error. Threshold sweeps at `18/18`,
  `20/18`, and `22/18` all pass.
- The converter default is now `4bad792e35ad`, the post-repair map extended to
  the existing 13.5-inch `171.450 mm` coverage. Its `2.783 mm` boundary
  correction is below the 5 mm guard.
- The measured `165.100 mm` field is independently verified. The outer
  `6.350 mm` annulus remains extrapolated and the separate edge-band test stays
  open in the roadmap.
- Regenerated `bed-compensation-motion-test.gcode` with the new default; its
  strict motion check passes with `4,235` drawing moves and no bare rotating
  `G0`.
- Focused planner, CMYK, motion-test, and wave-isolation suites pass (`135`
  tests); full converter discovery passes `547` tests with one expected
  OpenGL-context skip.
- Evidence: `WSW-20261026-003`, M-12,
  `docs/report/lab-notes/2026-10-26-m-12-post-repair-compensated-verification.md`.
- Category: windows-software, hardware, bed-compensation, rotating-bed,
  verification, default-profile, M-12.

<a id="elog-20261026-post-repair-bed-calibration"></a>
### 🟨 2026-10-26 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Post-repair full-field bed calibration

- Added a configurable station-size floor to the bed-photo measurement tool.
  The new rotated photo makes 14 station-number glyphs exactly 16 px wide; a
  reviewed `17 px` floor resolves exactly 4 fiducials, 333 station Ls, and
  74 labels.
- Candidate `efe87c63b54d` passes every profile-fitting gate: A0 spatial error
  `0.324 / 0.626 mm`, A0 control `0.209 / 0.373 mm`, and leave-one-station-out
  `0.212 / 0.503 mm` with `87.8 %` improvement. Maximum correction is
  `2.988 mm`.
- Threshold/blur sweeps from `15/15` through `22/18` keep leave-one-out RMS at
  `0.211-0.213 mm`, maximum at `0.503-0.552 mm`, and improvement at
  `87.7-87.8 %`.
- The improved final A0 control and leave-one-out maximum are consistent with
  the reported NE drag-chain pillar correction, but the candidate is not
  active until independent compensated verification passes.
- Generated `bed-error-verify-2026-10-26-post-repair.gcode`; it identifies the
  candidate, has eight drying pauses, and passes strict motion preflight with
  no bare rotating `G0`.
- Evidence: `WSW-20261026-002`, `HW/M-12`,
  `docs/report/lab-notes/2026-10-26-m-12-post-repair-calibration.md`.
- Category: windows-software, hardware, bed-calibration, bed-compensation,
  photo-measurement, M-12, drag-chain, test-paper.

<a id="elog-20261026-ldo-2-8a-y-a-driver-settings"></a>
### 🟨 2026-10-26 - HARDWARE/PLANNED - Select 2.8 A LDO motors for Y and A

- The owner selected LDO `42STH48-2804AH` for both Y and A. The official
  specification lists 1.8 deg, 2.8 A/phase, 0.7 ohm/phase, 0.6 mH/phase, and
  4.2 kg-cm holding torque.
- Keep Y at 16x microstepping and A at 8x. Their existing X/Y and A
  steps-per-unit settings therefore remain unchanged.
- With drivers de-energized, both Y and A use `SW4 OFF`, `SW5 OFF`, `SW6 ON`
  for the TB6600 2.8 A / 2.9 A-peak row.
- The current B0FQ5GBNZ1 product images supersede the earlier repository
  transcription: `1.5 A = ON/ON/OFF`, `2.0 A = ON/OFF/OFF`, and
  `2.8 A = OFF/OFF/ON`.
- No motor has been installed or energized. Confirm each physical driver label,
  motor lead/coil map, direction, temperature, supply loading, and branch-fuse
  margin before plotting.
- Evidence: `HW-20261026-001`, `docs/hardware/BOM.md`,
  `docs/changes/hardware/2026/2026-10-26-ldo-2-8a-y-a-driver-settings.md`.
- Category: hardware, rp23cnc-software, stepper, TB6600, LDO,
  42STH48-2804AH, motor-current, microstep.

<a id="elog-20261026-phase-locked-wave-depth"></a>
### 🟨 2026-10-26 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Restore wave depth with a shared phase

- The original wave screen used one common sine phase, so crests and troughs
  aligned horizontally. The zero-anchored replacement accumulated phase
  independently per row, then shifted rows to preserve a `75 %` pitch floor.
  This consumed the amplitude budget and produced shallow, dense waves.
- On the same Ben1 source image, median visible wave range measured about
  `2.75 mm` for the original, `0.95 mm` for independent phase, and `1.93 mm`
  after the new shared-phase implementation.
- `waves_zero` remains the stored style key for compatibility but is displayed
  as **Wave screen - phase-locked depth**. Every row uses one carrier and scene
  depth scales only that row's amplitude.
- The fixed `75 %` same-column floor and independent phase accumulator were
  removed. The exact shortest-segment pen-envelope check remains and reduces
  amplitude only when the configured pen plus paper gap would be violated.
- New regression coverage confirms shared crest/trough positions, near
  full-pitch amplitude at full tone, amplitude scaling across `2.80/3.36/4.20
  mm`, and clearance without a fixed band fraction.
- Added `cmyk-wave-letter-test.gcode`: sixteen `50 x 50 mm` patches on portrait
  8.5 x 11 paper, with A parked. Rows cover phase-locked `2.80/3.36/4.20 mm`
  pitch and an equidistant `3.36 mm` control; columns cover C15/M75/Y0/K45.
- The letter test has `22,769` drawing moves and `287` travel moves, no pauses,
  no bed rotation, and passes strict motion preflight. Physical execution is
  pending.
- Full converter discovery passes `546` tests with one expected OpenGL-context
  skip.
- Evidence: `WSW-20261026-001`,
  `docs/report/lab-notes/2026-10-26-m-13-phase-locked-wave-depth.md`.
- Category: windows-software, hardware, cmyk, wave-screen, depth, amplitude,
  phase, clearance, test-paper.

<a id="elog-20261025-comprehensive-xy-a-tracking-matrix"></a>
### 🟨 2026-10-25 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Expand XY/A tracking test to a full one-sheet matrix

- Replaced the first five-case tracking coupon with eleven cases so one taped
  sheet can test compensation, feed, direction, axis dominance, radius, and
  repeatability without another setup cycle.
- Every case redraws the same path forward and backward at requested
  `F350/700/1200`. Paired cases cover normal and reverse sweeps, Y-dominant
  motion, and inner-radius motion with compensation off/on.
- Horizontal and vertical A-parked XY controls identify residual gantry or
  drag-chain errors. Case 11 repeats the highest-risk compensated case.
- Every rotating case includes coordinated pen-up travel from A0 to the sweep
  and back to A0. Initial/return witness crosses expose lost position.
- Four A0 frame crosses are drawn before and after the matrix to expose
  cumulative loss over the complete run.
- The one-file program has `4,235` drawing blocks, `0.62 deg` maximum
  drawing-block rotation, `211 motor deg/s` peak A rate, `18` fed rotating
  pen-up moves, and no bare rotated `G0`. Strict motion preflight passes.
- Nine focused generator tests and the full `544`-test converter suite pass
  (one expected OpenGL-context skip). Physical execution remains pending.
- Evidence: `WSW-20261025-004`,
  `docs/report/lab-notes/2026-10-25-m-06-compensation-sync-test-plan.md`,
  `docs/research/2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md`.
- Category: windows-software, hardware, rp23cnc-software, m-06,
  bed-compensation, rotary, feed-ladder, pen-up, backlash, test-paper.

<a id="elog-20261025-drag-chain-and-xy-a-tracking"></a>
### 🟨 2026-10-25 - HARDWARE/WINDOWS SOFTWARE/IMPLEMENTED - Identify drag-chain striation cause and isolate XY/A tracking

- The operator found the Y drag chain had to climb a stepped transition onto
  the northeast rail pillar. Replacing the pillar with a straight version that
  follows the 3030 extrusion made the XY-only version of the same print look
  flawless.
- This is the leading mechanical explanation for the historical striations.
  It is operator-reported visual evidence, not a measured before/after force,
  current, or rotating-bed pass.
- Exact grblHAL `1.1f.20260908` source confirms all X/Y/A words in one G1 block
  advance from one shared step-event count. Installed `$376=1` designates A as
  rotary and `$701=0` selects the converter's current legacy mixed-feed mode;
  `$701` does not select independent axis timing.
- Added one ordinary-paper black-Pigma test with identical bed-space geometry:
  XY-only at `F700`, rotating uncompensated/compensated at `F700`, then rotating
  uncompensated/compensated at `F350`. Each case includes rotating pen-down and
  pen-up motion plus return witness crosses.
- Generated `samples/gcode/bed-compensation-motion-test.gcode`: one file, no
  pauses, `0.19 deg` maximum drawing-block rotation, `54 motor deg/s` peak A
  rate, eight fed rotating pen-up moves, and no bare rotated `G0`.
- Bed compensation remains enabled and unchanged. No converter or controller
  motion setting was changed speculatively.
- Next: run `G65 P113`, then the new test at 100 percent override. Only
  compensated failures justify changing converter feed/subdivision planning;
  rotating-only failures point back to residual A mechanics.
- Evidence: `HW-20261025-001`,
  `docs/research/2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md`,
  `docs/report/lab-notes/2026-10-25-m-13-drag-chain-pillar.md`,
  `docs/report/lab-notes/2026-10-25-m-06-compensation-sync-test-plan.md`.
- Category: hardware, windows-software, rp23cnc-software, drag-chain, striation,
  bed-compensation, rotary, tracking, m-06, m-13.

<a id="elog-20261025-p100-final-y-1-01-deployed"></a>
### 🟨 2026-10-25 - RP23CNC SOFTWARE/HARDWARE/DEPLOYED - Refine P100 center to Y 1.01

- After Y `1.30` tested almost centered, the pen needed a final `0.29 mm`
  south correction. Final P100 values are X `1.45`, Y `1.01`.
- P100 now registers with `G10 L20 P1 X-1.45 Y-30.4992`.
- All macro checks pass. Binary FTP returned `226 Closing data connection`;
  the controller reports the final 15,244-byte P100 file.
- `G65 P113` and the physical center-magnet check remain pending.
- Evidence: `RPSW-20261025-006`,
  `docs/report/lab-notes/2026-10-25-p100-center-magnet-y-1-01-deployed.md`.
- Category: rp23cnc-software, hardware, grblhal, p100, registration,
  center-magnet, ftp, deployment.

<a id="elog-20261025-p100-final-y-1-3-deployed"></a>
### 🟥 2026-10-25 - RP23CNC SOFTWARE/HARDWARE/SUPERSEDED - P100 center Y 1.30

- After the P100 Y `0.30` macro was tested, the pen still needed another
  `1.000 mm` north. The final correction is X `1.45`, Y `1.30`.
- P100 now registers with `G10 L20 P1 X-1.45 Y-30.7892`.
- All 17 macros pass syntax validation and the P100/P115 homing contract
  passes.
- Binary FTP upload returned `226 Closing data connection`; the controller
  reports `P100.macro` at 15,228 bytes, matching the local file.
- `G65 P113` and the physical center-magnet/rotation check remain pending.
- Correction: Y `1.30` was approximately 0.29 mm north; the deployed final Y
  is `1.01`, recorded in `RPSW-20261025-006`.
- Evidence: `RPSW-20261025-005`,
  `docs/report/lab-notes/2026-10-25-p100-center-magnet-y-1-3-deployed.md`.
- Category: rp23cnc-software, hardware, grblhal, p100, registration,
  center-magnet, ftp, deployment.

<a id="elog-20261025-p100-final-center-correction"></a>
### 🟥 2026-10-25 - RP23CNC SOFTWARE/HARDWARE/SUPERSEDED - P100 center Y 0.30

- The controller listing showed the interim Y `-0.70` macro had already been
  deployed: remote P100 size 15,218 bytes matched the interim source.
- The observed requirement to move the pen 1.000 mm north therefore changes
  the final correction to Y `-0.70 + 1.00 = +0.30`. X remains `+1.45`.
- P100 now writes `G10 L20 P1 X-1.45 Y-29.7892`. Artwork offset and bed
  compensation are unrelated and unchanged.
- `tools\check_macros.py` and `tools\validate_homing_macro.py` pass.
- Final macro upload and physical `G65 P113` center check remain pending.
  Evidence: `RPSW-20261025-004`,
  `docs/report/lab-notes/2026-10-25-p100-center-magnet-final-y-0-3.md`.
- Correction: a second equal north step was requested after testing Y `0.30`;
  the deployed final Y is `1.30`, recorded in `RPSW-20261025-005`.
- Category: rp23cnc-software, hardware, grblhal, p100, registration,
  center-magnet, pen-center, offset.

<a id="elog-20261025-p100-center-magnet-north-correction"></a>
### 🟥 2026-10-25 - RP23CNC SOFTWARE/HARDWARE/SUPERSEDED - P100 north move started from wrong deployed baseline

- The operator clarified that the registered pen must move `1.000 mm` north,
  not south. From the previously deployed Y `0.30` correction, the new target
  is Y `1.30`; the required X movement remains 1 mm west, so X stays `1.45`.
- P100 now writes `G10 L20 P1 X-1.45 Y-30.7892`. Artwork placement and bed
  compensation are unchanged.
- The earlier source edit to Y `-0.70` was never deployed and is superseded by
  `RPSW-20261025-003`.
- Correction: the controller listing later showed Y `-0.70` *was* deployed.
  The final Y target is `0.30`, recorded in `RPSW-20261025-004`.
- `tools\check_macros.py` and `tools\validate_homing_macro.py` pass.
- Controller deployment remains pending: FTP to `10.10.10.2:21` still times
  out. Evidence: `RPSW-20261025-003`,
  `docs/report/lab-notes/2026-10-25-p100-center-magnet-north-1mm.md`.
- Category: rp23cnc-software, hardware, grblhal, p100, registration,
  center-magnet, pen-center, offset.

<a id="elog-20261025-p100-center-magnet-correction"></a>
### 🟥 2026-10-25 - RP23CNC SOFTWARE/HARDWARE/SUPERSEDED - Wrong Y direction for P100 center correction

- A center-magnet check after `G65 P113` found the pen parked `1.000 mm` east
  and `1.000 mm` north of the embedded magnet.
- P100's axis-center correction changes from X `2.45`, Y `0.30` to X `1.45`,
  Y `-0.70`. The G10 write subtracts these constants, so reducing each moves
  the registered origin 1 mm west and south.
- The artwork offsets are unrelated and were not changed.
- The Y direction was misread and corrected in the subsequent event; this
  source change was never deployed.
- `tools\check_macros.py` passes all 17 macros and
  `tools\validate_homing_macro.py` passes its pinned P100/P115 contract.
- Controller deployment remains pending: FTP connection to `10.10.10.2:21`
  timed out, so the remote P100 file was not changed.
- Evidence: `RPSW-20261025-002`,
  `docs/report/lab-notes/2026-10-25-p100-center-magnet-y-1-east-north.md`.
- Category: rp23cnc-software, hardware, grblhal, p100, registration,
  center-magnet, pen-center, offset.

<a id="elog-20261025-local-cmyk-wave-amplitude-budget"></a>
### 🟩 2026-10-25 - WINDOWS SOFTWARE/IMPLEMENTED - Use local CMYK wave amplitude budgets

- The over-damped 11:01 set still used one global slope budget. A small active
  tone patch reduced untouched-row travel from `1.187` to `0.741`, while a
  depth edge in blank paper reduced visible travel from `1.715` to `0.565`.
- The real screen also projected its exact `75 %` band floor as
  `0.7499999999999929`; strict comparison then invoked the global fallback
  despite a safe `1.53 mm` nearest segment distance.
- Each row now receives an independent slope/amplitude budget based only on
  adjacent samples that both carry ink. The exact band boundary receives the
  same `1e-9` tolerance as the segment test. Frequency gain is reduced from
  `2.0` to `1.0` to preserve visible wave height while retaining independent
  low/high frequency behavior.
- Real Ben1 yellow now passes clearance on its first attempt and has
  `1.142 mm` median / `1.354 mm` maximum peak-to-peak wave height, versus about
  `0.65 mm` median in the over-damped source. All four CMYK angles pass on
  their first attempt.
- Regenerated yellow has `88,467` drawing moves and passes strict motion at a
  `5.26 deg` maximum bed step and `269 motor deg/s` peak A rate. All four Ben1
  files and both black coupons pass strict motion and travel checks with
  compensation active.
- Full converter discovery passes `535` tests with one expected
  OpenGL-context skip. Physical coupon/yellow validation remains pending.
- The user's `11:33:14` application save reproduced the corrected source SVG
  exactly. Yellow SHA-256 is
  `EFD6150609F31D3EA09175B62D00E0B8DBDA5808443883E666EC3DF5D3BAAFB1`;
  its `94,601` drawing moves pass strict motion and all four files remain in
  the travel window.
- Reversing the yellow G-code through A rotation and compensation reproduced
  the photograph's large white regions, branch-shaped gaps, isolated arcs,
  and outer fields. The decoded 567 pen-down runs have a `1.649 mm` minimum
  adjacent centerline spacing and no pair below the `1.05 mm` envelope.
  Those macroscopic gaps are therefore commanded yellow content, not missing
  bed-synchronization blocks. The oblique photo cannot resolve reported
  sub-millimetre edge contact.
- Evidence: `WSW-20261025-003`,
  `docs/report/lab-notes/2026-10-25-m-13-independent-wave-depth.md`.
- Category: windows-software, hardware, cmyk, wave-screen, depth, amplitude,
  clearance, dot-pitch.

<a id="elog-20261025-independent-wave-depth-preview-failed"></a>
### 🟥 2026-10-25 - WINDOWS SOFTWARE/FAILED - Independent wave depth over-damped

- The restarted converter process PID `22648` saved a fresh Ben1 set at
  `11:01:08`. Its version-2 manifest, yellow hash, compensation header, strict
  motion check, and travel-window check all agree. This is new output.
- Regular-column source gaps remain safe at `2.218-3.338 mm`; the previous
  neighboring-row contact defect is absent in the generated geometry.
- The visual depth criterion failed. The new source's median/maximum row
  amplitude is about `0.298/0.333 mm`, versus `1.243/1.257 mm` in the failed
  source. Frequency density increased from `0.235-0.329` to
  `0.667-0.796` crossings/mm.
- A side-by-side rendering shows shallow dense ripples rather than broad waves
  combined with fine detail. The single global slope budget protects the most
  restrictive sample by shrinking every row.
- Decision: do not print the current yellow file. The next change must allocate
  the clearance/amplitude budget by row and local position so low-frequency
  rows retain visible height while high-frequency rows stay shallow.
- Evidence: `WSW-20261025-002`,
  `docs/report/lab-notes/2026-10-25-m-13-independent-wave-depth.md`.
- Category: windows-software, cmyk, wave-screen, depth, pitch, clearance,
  visual-failed.

<a id="elog-20261025-independent-cmyk-wave-depth"></a>
### 🟩 2026-10-25 - WINDOWS SOFTWARE/IMPLEMENTED - Make CMYK wave depth pitch-independent

- The latest full yellow print used effective pitch `2.80 mm`, not the black
  coupon's `3.36 mm`. Its file and running converter process predated the
  independent-row fix, and the prior zero-anchored code gave all rows one
  common phase carrier.
- A regression reproduced the exact symptom at `2.80`, `3.36`, and `4.20 mm`:
  light and dark rows had identical zero-crossing counts at every pitch.
  Independent per-row phase now makes dark rows at least `1.35x` faster than
  light rows at all three pitches.
- Rows now keep independent scene-tone amplitude/frequency, are ordered at
  least `75 %` of pitch apart, and receive a pitch-scaled slope limit for the
  `0.8 mm` pen plus `0.25 mm` edge gap before exact finite-segment verification.
  A pitch smaller than the physical pen envelope fails explicitly.
- All four regenerated Ben1 files pass strict motion checks with compensation
  `4c8270de8a74` active. The yellow file has `131,879` drawing moves, a
  `6.33 deg` maximum bed step, and a `268 motor deg/s` peak A rate.
- The set manifest now records source and output hashes, effective pitch,
  screen and image recipes, pen/tolerance, compensation path, and preflight.
  The new ordinary-paper black coupon covers C15/M75/Y0/K45 at
  `2.80/3.36/4.20 mm` in one rotating-bed program and passes strict motion
  checks.
- Full converter discovery passes `532` tests with one expected
  OpenGL-context skip. Physical reproduction of the multi-pitch coupon and
  yellow layer remains pending.
- Evidence: `WSW-20261025-002`,
  `docs/report/lab-notes/2026-10-25-m-13-independent-wave-depth.md`.
- Category: windows-software, hardware, cmyk, wave-screen, dot-pitch, depth,
  clearance, manifest.

<a id="elog-20261025-p116-macro-deployment"></a>
### 🟨 2026-10-25 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - Deploy P116 macro

- ioSender correctly transmitted `G65 P116`, but the controller returned
  `error:84 - Could not open file`.
- An FTP listing showed P100-P115 present and P116 missing. All 17 repository
  macros pass `tools\check_macros.py`.
- Uploaded the validated 2,543-byte P116 source over binary FTP. The controller
  returned status 226 and its post-upload listing shows the matching length.
- ioSender was reopened, reconnected at `10.10.10.2:23`, and reports `IDLE`
  with both toolbar macros present.
- The first retry exposed a second defect after P115: P116 contained the only
  nested comment parentheses in any macro. grblHAL ended the comment early and
  returned `error:1` for the trailing text. Rewrote the comment without nesting,
  strengthened `tools\check_macros.py`, and uploaded the corrected 2,537-byte
  file. Sent manual `M64 P0` to release Aux0 after the failed retry.
- The first clean P116 motion run remains pending. Required sequence:
  P115 clear proof, GP2 full retract, P111 home, and G53 park without alarm.
- Evidence: `RPSW-20261025-001`,
  `docs/report/lab-notes/2026-10-25-p116-macro-deployment.md`,
  `firmware/grblhal/macros/controller-manifest-2026-10-25.txt`.
- Category: rp23cnc-software, windows-software, hardware, iosender, p116,
  macro, deployment, error-84.

<a id="elog-20261025-iosender-config-recovery"></a>
### 🟩 2026-10-25 - WINDOWS SOFTWARE/IMPLEMENTED - Add ioSender configuration recovery

- A zero-byte ioSender `App.config` exposed that the sender had no independent
  backup; its failed XML load also kept the file locked until ioSender exited.
- Recreated the sender configuration, restored `HOME + REGISTER` (`G65 P113`)
  and `PEN UP + PARK` (`G65 P116`), and verified both toolbar buttons with the
  controller connected at `10.10.10.2:23`.
- Added validated backup/restore utilities, a committed `App.config` snapshot,
  and a Startup-folder backup that refuses to replace good copies with empty or
  invalid XML.
- Captured the complete live grblHAL `$$` settings and work offsets through
  ioSender's **Settings: Grbl > Backup** action. The recovered G54 values are
  `X-229.58 Y-193.733 Z0 A7003.02`.
- Five focused backup/restore tests pass; full converter discovery passes
  `526` tests with one expected OpenGL-context skip. Evidence:
  `WSW-20261025-001`.
- Category: windows-software, rp23cnc-software, iosender, configuration,
  backup, restore, macros, grblhal, offsets.

<a id="elog-20261025-full-sheet-wave-matrix-passed"></a>
### 🟩 2026-10-25 - HARDWARE/WINDOWS SOFTWARE/PASSED - Full-sheet wave matrix

- Program `549dacb` completed all 16 black-pen patches in one Cycle Start on the
  already-mounted 14-inch sheet: all four CMYK screen angles, zero-anchored
  depth above equidistant rows, and upper parked plus lower Xtheta/Ytheta
  matrices.
- Enlarged photo inspection found visible tonal frequency/depth variation and
  no adjacent-row crossings or connections in either motion mode.
- A few isolated pen start/end specks did not connect rows. The oblique photo
  cannot measure exact ink-edge separation.
- Result: visual black-pen geometry pass. Do not print another black coupon;
  proceed to one regenerated yellow Ben1 layer. Evidence:
  `docs/report/lab-notes/2026-10-25-m-13-full-sheet-wave-matrix.md`.
- Category: hardware, windows-software, cmyk, wave-screen, full-sheet,
  parked-control, rotating-bed, visual-pass.

<a id="elog-20261024-full-sheet-cmyk-wave-coupon"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Expand CMYK wave coupon to full-sheet motion matrix

- The two-patch coupon covered only the 75-degree magenta screen angle and did
  not make efficient use of an already-mounted 14-inch sheet.
- Replaced it with one sixteen-patch program covering C15, M75, Y0, and K45 in
  four columns, with zero-anchored depth above equidistant rows.
- The upper `y=-72..-10 mm` matrix is planned with A parked. The lower
  `y=10..72 mm` matrix uses production Xtheta/Ytheta planning. Preplanned job
  lists are combined behind one preamble and one `M2`, so one Cycle Start
  completes everything without intervention.
- The file contains 220 wave contours and 18,804 source drawing points at the
  production `3.36 mm` pitch, `0.8 mm` pen, `F700`, compensation, and
  `0.05 mm` Path tolerance.
- The complete file passes `check_gcode_motion.py --strict`: `5.18 deg` largest
  drawing step, `268 motor deg/s` largest A rate, and no pen-up rotation.
- Three focused coupon tests pass; full converter discovery passes `519` tests
  with one expected OpenGL-context skip. Evidence: `WSW-20261024-014`.
- Category: windows-software, hardware, cmyk, wave-screen, coupon, all-angles,
  parked-control, rotating-bed.

<a id="elog-20261024-zero-anchored-cmyk-wave-depth"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Add zero-anchored CMYK wave depth

- Upstream source review showed SquiggleDraw, SquiggleCam, Plotterfun, and the
  SquiggleDraw Inkscape CMYK rewrite all reset each row at its baseline zero
  point and let tone drive amplitude and phase rate. None provides an explicit
  adjacent-row clearance guarantee.
- Added `waves_zero`, displayed as **Wave screen - zero-anchored depth**. Every
  row starts at phase zero; tone changes both crest height and phase rate; a
  seven-row smoothing pass retains broad luminance.
- If sampled visible row centerlines approach closer than `75 %` of pitch, a
  seven-step search fades row-specific depth toward the common waveform until
  the clearance floor passes. The search also measures the actual shortest
  finite segment-to-segment distance, which catches steep diagonals that the
  matching-column check misses.
- Rows keep the `0.8 mm` pen plus a `0.25 mm` nominal paper gap. If the common
  waveform is still too steep, its amplitude is reduced; an impossible
  pitch/pen combination raises a planning error instead of emitting a
  knowingly unsafe screen.
- On the real Ben1 image at `280 %` scale, minimum shortest-segment distances
  were `2.102`, `2.224`, `1.925`, and `2.103 mm` for C/M/Y/K, against a
  required `1.050 mm` centerline envelope. Same-column minima were `2.543`,
  `2.537`, `2.764`, and `2.564 mm` against the `2.520 mm` band floor.
- A complete 49,719-line yellow validation program with 137,381 source points
  passes the strict motion guard with a `4.87 deg` largest drawing step,
  `268 motor deg/s` largest A rate, no pen-up rotation, and `0.080 mm` worst
  bounded path bow. Two moves exceed the configured `0.05 mm` tolerance because
  the subdivision cap binds; the checker still classifies the program within
  its strict cap.
- The black-pen coupon was refreshed to compare zero-anchored depth against
  equidistant rows on the same gradient. Its 20 wave runs and 886 source
  drawing points pass the strict parked-bed motion check.
- All `81` CMYK-tab tests and `3` coupon tests pass (`84` combined). Full
  converter discovery passes `519` tests with one expected OpenGL-context skip.
- Evidence: `WSW-20261024-013`,
  `docs/research/2026-10-24-wave-row-zero-points-and-clearance.md`.
- Category: windows-software, cmyk, wave-screen, zero-point, frequency,
  clearance, pen-edge-gap.

<a id="elog-20261024-wave-row-zero-point-research"></a>
### 🟨 2026-10-24 - WINDOWS SOFTWARE/RESEARCHED - Review upstream wave-row zero points

- Reviewed the primary source of SquiggleDraw, SquiggleCam, Plotterfun, and the
  SquiggleDraw Inkscape CMYK rewrite.
- SquiggleDraw and SquiggleCam explicitly reset phase to zero at every row and
  start from the row baseline. Plotterfun does the same, including its
  alternating-direction variant.
- The Inkscape CMYK rewrite resets every CMY row to its baseline and negates
  amplitude when reversing a row so direction does not alter the curve.
- None of the reviewed projects implements a general adjacent-row clearance
  check. SquiggleDraw caps frequency against pen width to avoid overcrowding
  within a row, but its amplitude controls can still be set high enough for
  inter-row contact.
- Conclusion: the zero point is the correct phase anchor but is insufficient by
  itself. The next candidate should combine zero-anchored per-row amplitude and
  frequency variation with an explicit minimum-clearance pass.
- Evidence:
  `docs/research/2026-10-24-wave-row-zero-points-and-clearance.md`.
- Category: windows-software, cmyk, wave-screen, zero-point, clearance.

<a id="elog-20261024-cmyk-wave-coupon"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Add compact CMYK wave coupon

- Added a 56 x 20 mm black-pen coupon that compares the original
  variable-depth Wave screen and the new equidistant-row mode on ordinary
  paper.
- Both patches use the real screener and planner at `3.36 mm` paper pitch,
  `0.8 mm` pen, `F700`, `0.05 mm` tolerance, and compensation with A parked.
- The coupon contains 20 short wave runs and 640 drawing points. The original
  patch spans approximately `3.177-3.515 mm` adjacent gaps; the equidistant
  patch measures exactly `3.360 mm`.
- The strict motion checker passes with no bed rotation or rotated pen-up
  rapid. This gives a low-paper, low-ink acceptance step before another full
  CMYK layer.
- Three focused coupon tests pass, and full converter discovery passes 514
  tests with one expected OpenGL-context skip.
- Evidence: `WSW-20261024-012`. Category: windows-software, cmyk, wave-screen,
  coupon, test-paper.

<a id="elog-20261024-equidistant-cmyk-wave-rows"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Add equidistant Wave-screen rows

- Repeated variable-depth prints could bring the same pair of rows close
  together. This is inherent: different row amplitudes necessarily change
  their separation.
- Added a separate `waves_even` style, displayed as **Wave screen -
  equidistant rows**. It applies one common luminance-derived displacement to
  every row at each horizontal position, making row-centre spacing exactly the
  configured pitch.
- The existing `waves` mode remains the variable-depth variant with bounded
  spacing.
- A regression with row-varying tone confirms exact `4.000 mm` gaps at multiple
  waveform phases while the shared waveform still varies across the page.
- The check also passes at all four screen angles. A real Ben1 render at
  `280 %` scale produced exact `3.360000 mm` adjacent spacing in every sampled
  wave region for cyan, magenta, yellow, and black.
- A complete real-image yellow validation program contains 35,765 lines and
  passes `check_gcode_motion.py --strict`; largest step is `3.93 deg`, largest
  A rate is `268 motor deg/s`, and worst bounded path bow is `0.053 mm`.
- The full CMYK suite passes 76 tests and converter discovery passes 511 tests
  with one expected OpenGL-context skip.
- Evidence: `WSW-20261024-011`. Category: windows-software, cmyk,
  wave-screen, equidistant, row-spacing.

<a id="elog-20261024-luminance-cmyk-wave-depth"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Drive CMYK depth from luminance

- The first bounded-depth yellow/magenta print had stable spacing but remained
  monotonous. Per-ink tone was acting as both the ink mask and the amplitude
  source.
- On the Ben1 source, the 5th-95th percentile ranges were `0.414` for magenta,
  `0.798` for yellow, and `0.776` for shared scene luminance. Locally flat ink
  coverage therefore produced nearly identical wave heights.
- `prepare_image_tones` now returns a luminance-derived `depth` field. The CMYK
  tab supplies it separately to every wave layer, while each C/M/Y/K channel
  remains only that layer's ink mask.
- The seven-row smoothing, `12 %` adjacent-height limit, tolerance-aware chord
  sampling, and blank-region behavior remain active.
- The operator's locally tight magenta pair was traced through bed rotation and
  compensation to the generated source within `0.00006 mm`; it was not a lost
  step at magenta startup. The next print must verify physical ink-edge
  clearance as well as restored depth.
- Focused luminance/depth tests and all 74 CMYK tests pass; full converter
  discovery passes 509 tests with one skip. Evidence: `WSW-20261024-010`,
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.
- Category: windows-software, cmyk, wave-screen, depth, luminance, amplitude.

<a id="elog-20261024-bounded-cmyk-wave-depth"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Restore bounded CMYK wave depth

- The full yellow print from `WSW-20261024-006` confirmed that the shared
  amplitude fixed crossings and runaway gaps, but the operator observed that
  individual waves barely changed height and the pattern lost its intended
  depth.
- The `1.2 mm` Dot pitch is not the cause. At `280 %` Artwork scale it becomes
  a `3.36 mm` on-paper pitch; the shared profile discarded vertical tone
  regardless of that scale.
- `_wave_rows` now uses a seven-row moving average of local tone to vary wave
  amplitude again. Adjacent rows are limited to a `12 %` pitch change, keeping
  their centerline gap inside `88-112 %` of pitch.
- A vertical-gradient depth regression failed on the shared profile with
  effectively zero amplitude range and now measures approximately
  `0.89 mm`. All-angle spacing remains bounded under row-frequency tone
  changes, and smooth-chord and blank-region regressions still pass.
- The full CMYK suite passes 72 tests, and full converter discovery passes 507
  tests with one skip. A fresh yellow print at the unchanged `1.2 mm` Dot
  pitch, `280 %` Artwork scale, `F700`, and `$123=6000` is still required for
  visual acceptance.
- Evidence: `WSW-20261024-009`,
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.
- Category: windows-software, cmyk, wave-screen, depth, amplitude,
  row-spacing.

<a id="elog-20261024-persist-artwork-placement"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Preserve artwork placement

- Closing the converter discarded artwork X/Y placement even though dragging
  had updated the visible placement fields. Reimport therefore recentred the
  image and disrupted regeneration.
- The placed yellow contour was matched between the existing G-code and its
  temporary source SVG after undoing the planner rotation and bed
  compensation. Both endpoints independently recovered
  `X=19.81 mm`, `Y=-29.65 mm`.
- The converter now stores placement in `<artwork-file>.theta-layout.json`,
  restores it on Browse/adopt, and updates it after drag, field edit, Fit, or
  close. Writes use a temporary file and atomic replacement.
- Added a reopen/reimport regression; the 39 generator-shell tests pass with
  one expected OpenGL-context skip, and full converter discovery passes 506
  tests with one skip.
- The recovered sidecar was created for `C:\Users\jacks\Downloads\IMG_0514.JPG`
  so reimporting that image restores the original placement.
- Evidence: `WSW-20261024-008`.
- Category: windows-software, artwork, placement, restart, reimport, cmyk.

<a id="elog-20261024-smooth-cmyk-wave-chords"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Smooth CMYK wave chords

- The first full yellow print produced with `WSW-20261024-006` is materially
  improved: the large overlap/wide-gap pattern is gone and the rows remain
  parallel, but the individual waves still show angular facets.
- The temporary yellow source SVG from that run has the same facets. Its
  median horizontal sample is `0.84 mm`, giving about eight straight segments
  per full sine at the current scaled pitch. This matches the paper and
  isolates the remaining rough shape to generator sampling.
- The selected `0.05 mm` Path tolerance previously controlled only planner
  subdivision. `_wave_rows` now also derives source sample spacing from the
  sine's maximum curvature and that tolerance.
- The CMYK tab divides the paper-space tolerance by Artwork scale before
  screening, so the final scaled chords remain inside the configured budget.
- A regression failed before the change at `0.0979 mm` chord error for a
  `4 mm` pitch and now passes below `0.05 mm`. A CMYK integration test guards
  the `280 %` artwork-scale handoff.
- At the print's `1.2 mm` source pitch and `280 %` scale, paper-space samples
  are now `0.5219 mm` apart, with `0.0498 mm` maximum chord error and about
  `12.9` segments per full wave. Full converter discovery passes `505` tests
  with one OpenGL-context skip.
- Evidence: `WSW-20261024-007`,
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.
- Category: windows-software, cmyk, wave-screen, waveform, path-tolerance.

<a id="elog-20261024-parallel-cmyk-wave-rows"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Keep CMYK wave rows parallel

- The completed full yellow print matched the rendered source SVG, including
  the large diagonal omissions and horizontal bands. Those macro shapes are
  generated image content, not printer errors.
- The eight-patch rotation/acceleration matrix was clean at `$123=6000` and
  `$123=600`. The operator confirmed all patches looked the same.
- The overlap and extra-wide-gap defect comes from tone changing each row's
  vertical wave amplitude independently. `WSW-20261024-004` reduced the
  row-frequency variation but could not make the curves parallel.
- `_wave_rows` now computes one mean-tone amplitude profile for each horizontal
  sample and shares it across every row. Local tone remains a mask for where
  ink exists, so image boundaries survive, but adjacent rows cannot converge
  or spread.
- Regressions reproduce the old failure at `0.87 mm` amplitude variation and
  now require less than `0.01 mm`; all four screen angles keep adjacent gaps
  below `0.15 mm`, and blank image bands still split the waves.
- Full converter discovery passes 503 tests with one OpenGL-context skip.
- The physical test is now a newly generated full yellow layer at `F700` with
  `$123=6000`. Before that, restart the converter so it loads this code.
- Evidence: `WSW-20261024-006`,
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.
- Category: windows-software, cmyk, wave-screen, row-spacing, overlap,
  all-inks.

<a id="elog-20261024-wave-fix-physical-failure"></a>
### 🟥 2026-10-24 - HARDWARE/WINDOWS SOFTWARE/FAILED - Wave tuning did not resolve physical striation

- The current-version Ben1 set was regenerated at 16:30 from a process
  started at 16:26. Every layer has `F700`, `0.15 mm` tolerance, the 60 mm
  centre hold, and `angular interpolation bed-frame`.
- The post-fix yellow source has fixed local wave-gap ranges of
  `0.03-0.10 mm`, versus `1.20 mm` before the change. The geometry defect
  targeted by `WSW-20261024-004` is removed.
- The motion checker reported 64 blocks over tolerance, but it was treating
  machine X/Y as bed coordinates. Decoding the saved compensation and rotation
  first gives zero over-tolerance blocks and a `0.123 mm` worst bow, within
  the `0.15 mm` budget.
- A post-fix physical print still shows the pattern. The operator reports that
  it concentrates where the pen is down and the bed performs a large rotation.
  This rules out the original wave-amplitude explanation as the complete cause.
- Added `WSW-20261024-005`: a compact one-sheet diagnostic matrix comparing
  parked A0 controls against `+5/+10/+14.5/-14.5 deg` pen-down rotations,
  `+14.5 deg` at `F350`, and `+14.5 deg` with `$123=3000`. The sheet stays
  mounted across both files.
- The generated base and low-acceleration programs pass the motion checker;
  the largest drawing step is `0.40 bed deg` and the largest A-rate demand is
  `108 motor deg/s`.
- The XY-only copy of the previous yellow path remains available, but the
  one-sheet matrix is now the primary next test because it separates parked,
  rotation, feed, and acceleration behavior without another paper setup.
- If the A-parked copy is clean, investigate loaded A-axis following/elastic
  error and bed runout versus angle. If it fails, investigate pen contact, ink
  flow, and X/Y carriage behavior.
- Evidence: operator-supplied `wtf2.jpg`; current Ben1 files dated 16:30; M-13
  lab note.
- Category: hardware, cmyk, striation, A-axis, rotation, failed-fix.

<a id="elog-20261024-wave-rotation-matrix-clean"></a>
### 🟩 2026-10-24 - HARDWARE/MEASURED - One-sheet rotation matrix does not reproduce wave bands

- The one-sheet matrix was completed with `$123=6000` for the base pass and
  `$123=600` for the second pass.
- The operator reports that all eight patches look the same. Neither increasing
  pen-down A rotation nor reducing A acceleration by 10x reproduced the
  spacing bands from the dense CMYK image.
- This rules out large A rotation in a short wave row as a sufficient cause
  and removes A acceleration as the leading cause.
- The remaining investigation must use the full-density path or a dense crop,
  focusing on long-contour lookahead, accumulated pen/ink/contact behavior,
  X/Y traversal, and adjacent-row interactions.
- Evidence: operator photo `cal.jpg`; M-13 rotation-isolation plan.
- Category: hardware, cmyk, striation, A-axis, rotation, acceleration,
  negative-result.

<a id="elog-20261024-wave-row-tone-aliasing"></a>
### 🟩 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK wave spacing bands traced to row-frequency tone aliasing

- The operator confirmed the spacing bands occur in all four CMYK layer files.
  The regenerated Ben1 set uses the current compensation code and `F700`, so
  stale output and acceleration were no longer confounders.
- The yellow source SVG placed row centres exactly `3.08 mm` apart.
  Reconstructing the compensated bed-space G-code produced a `3.0736 mm`
  row fit with `0.0082 mm` RMS and `0.0465 mm` maximum residual, proving the
  motion planner preserved the baseline grid.
- At fixed horizontal positions, independently tone-driven wave amplitudes
  changed the visible source gap from about `2.38` to `3.57 mm`. This was the
  visible striation: vertical image detail at the row pitch was aliasing into
  the waveform displacement itself.
- `_wave_rows` now averages displacement tone over four adjacent rows and
  limits row-to-row tone change to `0.04`. The unsmoothed mask still keeps
  image edges sharp, while broad shading remains represented by amplitude.
- Verification: the new regression covers CMYK screen angles `15/75/0/45`
  degrees and limits adjacent gap spread below `0.15 mm`; the old zero-degree
  fixture varied by `2.28 mm`. A smooth-gradient regression confirms dark-side
  amplitudes still exceed light-side amplitudes by more than `2.3x`.
  `test_cmyk_tab` passes 68 tests, `test_sine_gradient` passes 14, and full
  converter discovery passes 500 tests with one OpenGL-context skip.
- A current-version paper print remains pending. Regenerate all four layers,
  require `angular interpolation bed-frame`, and print yellow first at the
  failing feed and controller settings.
- Evidence: `WSW-20261024-004`,
  `docs/changes/windows-software/2026/2026-10-24-stabilize-cmyk-wave-row-spacing.md`,
  and
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.
- Category: windows-software, cmyk, wave-screen, row-spacing, amplitude,
  aliasing, all-inks.

<a id="elog-20261024-eight-angle-verification-failed"></a>
### 🟥 2026-10-24 - HARDWARE/WINDOWS SOFTWARE/FAILED - Eight-angle compensation failed independent verification

- The compensated verification program built from candidate `eda33445701f`
  was printed on a fresh sheet and measured with all 333 stations assigned
  (`5.961 px` median / `11.891 px` maximum assignment error).
- Overall RMS changed from `0.708` to `0.639 mm`, only `9.8 %` improvement, and
  maximum error rose from `1.453` to `1.574 mm`. The required gates were
  `0.35 mm` RMS, `0.90 mm` maximum, and `30 %` improvement.
- A45-A225 and the A0 control improved, but A0 reference, A270, and A315 became
  worse. The worst stage was A315 at `0.963 / 1.574 mm`; A270 moved from
  `0.540` to `0.684 mm` RMS.
- Threshold/blur sweeps at `10/10`, `15/15`, and `20/18` produced after RMS
  `0.65 / 0.64 / 0.64 mm`, maximum `1.62 / 1.58 / 1.57 mm`, and improvement
  `7.8 / 9.6 / 9.8 %`, so photo extraction is not the cause.
- Candidate `eda33445701f` is rejected. Default `4c8270de8a74` remains active.
  The next test should repeat A0/A270/A315 with a fixed-position A0 control to
  separate profile prediction from rotary/carriage run-to-run variation.
- The photo matcher now excludes multi-thousand-pixel paper-edge components
  from the fiducial group and chooses the largest qualifying component in each
  quadrant (`WSW-20261024-003`).
- Evidence:
  `docs/report/lab-notes/2026-10-24-m-12-eight-angle-compensated-verification.md`
  and
  `samples/gcode/bed-error-verify-2026-10-24-eight-angle-analysis.json`.
- Category: hardware, windows-software, bed, compensation, verification,
  calibration, angle, photo, failed.

<a id="elog-20261024-eight-angle-calibration-measured"></a>
### 🟨 2026-10-24 - WINDOWS SOFTWARE/HARDWARE/PARTIAL - Eight-angle calibration measured; candidate retained

- The supplied portrait photo was measured after fixing photo-rotation,
  extra-component, and L/V-corner matching. All 333 station marks assigned;
  assignment error was `7.565 px` median / `12.365 px` maximum.
- A0 spatial RMS/max was `0.306 / 0.540 mm`. The post-rotation A0 control was
  `0.684 / 0.901 mm`, and eight-angle leave-one-station-out was
  `0.297 mm` RMS / `1.032 mm` maximum with `58.0 %` improvement.
- The map failed the `0.90 mm` maximum gate and is not the default. A90 was the
  dominant angle (`1.043 / 1.375 mm`), pointing to rotary/carriage/height
  repeatability rather than a centre-only offset.
- Candidate `eda33445701f` and an independent verification program were
  generated for the next physical test.
- The photo matcher itself now handles rotated sheets, small numbers of extra
  components, orientation-independent L corners, and V-fiducial vertices
  (`WSW-20261024-003`). The full converter suite passes 496 tests with one
  OpenGL-context skip.
- Evidence: `docs/report/lab-notes/2026-10-24-m-12-eight-angle-calibration.md` and
  `docs/changes/windows-software/2026/2026-10-24-orientation-independent-bed-photo-matching.md`.
- Category: windows-software, hardware, bed, calibration, angles, cmyk,
  striation.

<a id="elog-20261024-bed-frame-angular-interpolation"></a>
### 🟥 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Bed compensation interpolation used the wrong rotating frame

- The operator reported that striations worsened after enabling compensation.
  A focused regression found that the profile blended machine-XY correction
  vectors across bed angles, even though those vectors rotate with the bed.
- A constant 1 mm bed-frame error sampled at 0/90 degrees produced a
  `0.500/0.500 mm` interpolation at 45 degrees instead of the correct
  `0.707/0.707 mm`, a `0.207 mm` residual. Across the installed profile,
  off-cardinal corrections changed by up to `0.485 mm` after the fix.
- Interpolation now converts neighboring corrections into the bed frame,
  blends them there, and rotates the result into machine XY. Exact measured
  angles remain unchanged, as do the JSON schema, profile fingerprint, and
  5 mm bound.
- New compensated G-code records `angular interpolation bed-frame` in its
  header. Previous compensated files must be regenerated.
- Verification: the failing regression and all 33 bed/photo tests pass; the
  full converter suite passes 495 tests with one OpenGL-context skip.
- The eight-angle calibration remains the immediate hardware test; it measures
  the missing angular fields directly rather than relying on interpolation.
- Evidence: `WSW-20261024-002`,
  `docs/changes/windows-software/2026/2026-10-24-bed-frame-angular-interpolation.md`.
- Category: windows-software, hardware, bed, compensation, angle,
  interpolation, frame, striation.

<a id="elog-20261024-eight-angle-bed-calibration"></a>
### 🟨 2026-10-24 - WINDOWS SOFTWARE/IMPLEMENTED - Full-field calibration expanded to eight angles

- The existing one-sheet bed calibration measured 0/90/180/270 only and
  interpolated all intermediate angles. Black and magenta wave-screen spacing
  defects occurred at 45/75 degrees and near center, outside that measured
  angular set.
- The generator now prints 45/135/225/315 passes on the same whole-bed sheet,
  retaining the 37 spatial stations, A=0 reference/control, and four
  fiducials. The result is 333 station marks over nine passes with eight drying
  pauses and one pen.
- Profile construction and verification now use every measured angle rather
  than hard-coded quadrants.
- Verification: all 32 bed/photo tests pass; the generated program is 3,136
  lines with a `163.754 mm` maximum ink radius inside the `165.100 mm` test
  field, and strict G-code motion checks pass.
- The existing default compensation profile remains unchanged until the
  expanded sheet is printed, analyzed, and independently verified.
- Evidence: `WSW-20261024-001`,
  `docs/changes/windows-software/2026/2026-10-24-eight-angle-bed-calibration.md`.
- Category: windows-software, hardware, rp23cnc-software, bed, compensation,
  calibration, angle, cmyk, striation.

<a id="elog-20261024-magenta-striation-at-low-feed"></a>
### 🟨 2026-10-24 - HARDWARE/PARTIAL - Magenta and black striation persist near center

- The compensated Ben1 magenta wave screen remained severely striated at a
  60 % controller override (`420 mm/min`), especially on the subject's
  right face. Yellow had appeared clean at 455 mm/min. Black also shows the
  striation near bed center; the black run's exact feed override was not
  recorded.
- The saved magenta file has 996 A-direction reversals versus yellow's 2,777,
  and its full-feed maximum A rate is also about `254 motor deg/s`. At 60 %
  that rate falls to about `152 motor deg/s`, so a file-wide rate or reversal
  overload does not explain the magenta result by itself. Black also passes its
  motion guard, with 11,481 hold moves and a `254 motor deg/s` full-feed peak.
- Center hold parks the bed within each contour, but it can select a different
  held A angle for different contours. The compensation profile is
  angle-dependent: verification RMS is `0.278 / 0.389 / 0.353 mm` at
  90/180/270 degrees. Adjacent center contours drawn at different held angles
  can therefore disagree by several tenths of a millimetre.
- The operator clarified that the defect is unequal spacing between adjacent
  wave-screen rows after compensation. A fixed-angle center sampling preserved
  a nominal `2.2 mm` row pair within about `0.04 mm`; the within-row map is not
  the leading error source. The per-contour held-angle change is.
- No calibrated magenta photo was captured. Center-hold angle inconsistency is
  now the leading software-side hypothesis; local bed height, pen/ink flow,
  and X/Y carriage behavior remain alternatives. The next discriminating run
  is the same magenta and black layers at the same slow feed in XY-only.
- A later black shoulder-edge photo showed ink crossing the blue tape. The
  Ben1 black G-code predates the rotating-frame interpolation fix, has no
  sudden coordinate jump, and clips in bed space at `171.450 mm`. Its largest
  old machine radius is `171.785 mm`; the corrected interpolation moves the
  corresponding shoulder-side boundary point to `171.476 mm`. Regenerate the
  compensated files before judging boundary containment.
- Evidence:
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.
- Category: hardware, cmyk, magenta, striation, feed-rate, kinematics,
  bed-compensation.

<a id="elog-20261023-cmyk-yellow-feed-sensitivity"></a>
### 🟨 2026-10-23 - HARDWARE/PARTIAL - Slow feed appears to remove CMYK yellow striation

- The compensated Ben1 yellow wave screen was printed at its programmed
  `700 mm/min`; the recurring striation was visible. Continuing with a 65 %
  feed override (`455 mm/min`) appears to eliminate it.
- Feed override changes motion rate, not the emitted compensation coordinates.
  Assuming uniform X/Y/A scaling, the saved file's maximum A rate falls from
  about `254` to `165 motor deg/s`, below the independent `500 motor deg/s`
  limit. This implicates rate-dependent bed/A dynamics rather than a static
  mesh application error.
- Keep `700 mm/min` as the nominal setting for now and use 455 mm/min for
  quality-critical Xθ/Yθ CMYK work. The exact override transition and a
  calibrated before/after image remain unrecorded.
- A planned bed/A motor replacement is reported to use the same model currently
  installed on Y. Acceptance will repeat the same layer at 700 mm/min after the
  change, with direction, current, temperature, A repeatability, bed ratio, and
  M3 contact recorded.
- Evidence:
  `docs/report/lab-notes/2026-10-23-m-13-cmyk-yellow-feed-sensitivity.md`.
- Category: hardware, a-axis, feed-rate, cmyk, striation, bed-compensation,
  motor.

<a id="elog-20261023-m5-clearance-130ms"></a>
### 🟨 2026-10-23 - RP23CNC-SOFTWARE/IMPLEMENTED - M5 pen clearance raised to 130 ms

- Request: the operator still observed insufficient pen clearance between
  moves after the current 90 ms M5 setting and selected 130 ms.
- Change: `PEN_CLEAR_EXTRA_LIFT_MS` 90 -> 130 ms of full-drive UP after the
  force-release point, estimated at about 1.55 -> 2.28 mm above release at the
  E-09F measured 1.75 mm/100 ms rate.
- The host `Pen up ms` value and P115 clear-ready wait were left unchanged;
  neither controls the physical lift height.
- Verification: the integrated toolhead sketch compiles for
  `rp2040:rp2040:sparkfun_promicrorp2350`. Bench verification remains open for
  the measured pen-tip gap, 30 no-drag cycles, first-try M3 contact, and the
  larger warm-seek travel.
- Evidence: `RPSW-20261023-001`,
  `docs/changes/rp23cnc-software/2026/2026-10-23-raise-m5-clearance-to-130ms.md`.
- Category: rp23cnc-software, hardware, toolhead, pen-clear, m5, clearance,
  drag.

<a id="elog-20261023-adaptive-compensation-probe"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/IMPLEMENTED - Adaptive compensation probe reduces exact planning cost

- The fixed 16-point bed-compensation curvature probe was the dominant cost.
  Across the exact 8,699-contour CMYK field, 15,694 sampled segments produced
  identical subdivision counts with 4 and 16 points.
- Exact planning now performs a four-point probe and exits with one
  subdivision when deviation is at most 25 % of Tolerance. Uncertain segments
  fall back to the original 16-point calculation.
- Probe time on the real-field sample fell from `8.838` to `2.673 s`, a
  `3.31x` speedup. A 100-contour exact move build fell from `4.891` to
  `2.423 s`, with the same 7,871 moves.
- Randomized varying-field tests retained the full probe's subdivision counts,
  and the fixed-sample path remains available as an oracle.
- The full converter suite passes 494 tests with one OpenGL-context skip.
- Evidence: `WSW-20261023-009`,
  `docs/changes/windows-software/2026/2026-10-23-adaptive-compensation-probe.md`.
- Category: windows-software, bed, compensation, performance, algorithm,
  subdivision.

<a id="elog-20261023-cmyk-shared-cancel"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/IMPLEMENTED - Shared Cancel now stops CMYK background planning

- Reproduced the screenshot state: the fast preview completed and disabled its
  Cancel button, then the CMYK tab automatically started exact per-ink
  planning. The visible status advanced through messages such as
  `Planning Cyan...` while the active worker was only cancellable from a
  separate, potentially off-screen button.
- CMYK planning start/finish now notify the host. The shared button changes to
  **Cancel planning**, routes to the active tab's `cancel_analysis`, and
  restores its normal disabled **Cancel** state when the worker finishes.
- Exact per-ink planning is now deferred until Save; successful preview no
  longer launches it. The save-time move estimate uses nominal X/Y while the
  emitted G-code remains fully compensated.
- Added regressions for the shared routing path and for CMYK planning state
  reaching both local and host controls.
- The full converter suite passes 491 tests with one OpenGL-context skip.
- Evidence: `WSW-20261023-008`,
  `docs/changes/windows-software/2026/2026-10-23-shared-cancel-tracks-cmyk-planning.md`.
- Category: windows-software, cmyk, planning, cancel, ui, background-worker.

<a id="elog-20261023-fast-nominal-preview"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Fast nominal preview separated from exact compensated G-code

- Reproduced the reported slowdown with the exact 8,699-contour / 740,846-point
  combined CMYK preview. `plan_program` took 4.5 seconds, but compensated
  `build_preview_moves` remained active after several minutes; the same full
  move build with compensation off took 2.6 seconds.
- A 100-contour comparison took 0.063 seconds with compensation off and
  4.891 seconds with it while producing almost identical move counts
  (`7,869` versus `7,871`). The cost was the fixed 16-point
  `compensation_step_count` probe and its local-affine lookups, not extra
  geometry.
- Interactive preview now uses nominal X/Y by default when a compensation
  profile is active. **Exact compensated preview (slow)** is an explicit
  Machine-tab option. Saved G-code always uses the selected compensation.
- Preview no longer generates the complete G-code listing. G-code generation
  remains in Convert and the CMYK/multi-file save path.
- The exact CMYK preview's measured stages now total about 7.4 seconds in the
  headless equivalent: 1.1 seconds read, 3.7 seconds planning, and 2.6 seconds
  fast preview moves. The status bar and log identify nominal versus exact
  preview.
- The bed-compensation/photo suite passes all 29 tests, and the full converter
  suite passes 488 tests with one OpenGL-context skip.
- Evidence: `WSW-20261023-007`, `ADR-009`,
  `docs/changes/windows-software/2026/2026-10-23-fast-nominal-preview.md`.
- Category: windows-software, hardware, bed, compensation, performance,
  preview, cmyk.

<a id="elog-20261023-bed-compensation-13p5in"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Bed compensation extended to 13.5-inch coverage

- The default profile is now `4c8270de8a74`, derived from the accepted
  `2cdf3731de4a` correction samples but declaring a `171.450 mm` radius
  (`13.5 in` diameter). The outer `6.35 mm` annulus is local-affine
  extrapolation from the `165.100 mm` verified field.
- The regenerated profile retains the accepted fit metrics and has a maximum
  extrapolated boundary correction of `1.054 mm`, below the 5 mm safety bound.
- The default stock is now 355.6 mm (14 in), so the existing 6.35 mm rim
  margin produces the same 171.45 mm planner clip radius. A CMYK artwork
  reaching 180 mm is clipped before the compensation coverage check.
- Added `--coverage-radius-mm` to the calibration analyzer so future coverage
  changes produce auditable profile files rather than a hidden runtime
  override.
- The bed-compensation/photo suite passes all 28 tests, the CMYK suite passes
  all 64 tests, and the full converter suite passes 486 tests with one
  OpenGL-context skip.
- Evidence: `WSW-20261023-006`, `ADR-009`,
  `samples/gcode/bed-error-compensation-2026-10-23-13p5in-extrapolated.json`.
- Category: windows-software, hardware, bed, compensation, coverage,
  extrapolation, cmyk.

<a id="elog-20261023-bed-compensation-default"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/IMPLEMENTED - Verified bed compensation enabled by default

- The main converter now initializes **Machine > Bed compensation JSON** with
  the accepted profile `2cdf3731de4a` instead of a blank path. Normal preview
  and saved G-code therefore include the measured correction without an
  extra selection step.
- The path remains editable. **Browse...** selects another measured profile,
  **Default** restores the shipped verified profile, and clearing the path
  explicitly restores uncompensated planning.
- The default path is resolved from the repository location rather than the
  process working directory. The command-line shim uses the same production
  defaults; low-level `Settings()` remains uncompensated so diagnostic tests
  can request raw planning explicitly.
- Added regression coverage for the application default and explicit disable.
  The bed-compensation/photo suite passes all 25 tests; the full converter
  suite passes 482 tests with one OpenGL-context skip.
- Evidence: `WSW-20261023-005`, `ADR-009`,
  `docs/changes/windows-software/2026/2026-10-23-enable-bed-compensation-by-default.md`.
- Category: windows-software, hardware, bed, compensation, defaults, planner.

<a id="elog-20261023-compensated-verification-pass"></a>
### 🟩 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/PASSED - Corrected bed compensation passes independent verification

- A final stationary compensated verification sheet was printed after the
  machine-frame correction and `G65 P113`. Seed-assisted extraction assigned
  all 185 station L corners with a `4.935 px` maximum assignment distance; the
  retained overlay places every measured corner on its printed station.
- Overall station RMS fell from `0.581` to `0.338 mm`, maximum from `1.309` to
  `0.752 mm`, and residual error by `41.9 %`. The 90/180/270 RMS values fell
  to `0.278/0.389/0.353 mm`, and every formal M-12 verification gate passed.
- Thresholds 18, 20, and 22 agreed within `0.001 mm` RMS and `0.010 mm`
  maximum, so the acceptance is not an extraction-threshold artifact.
- A localized residual remains at station 09/14 near A=270. Profile
  `2cdf3731de4a` is accepted for the current bed, carriage, toolhead, pen
  mounting, paper support, and P100 registration. P100 is unchanged.
- The verification sheet was not fitted back into a new profile. Doing so
  would turn independent validation into training data; tighter accuracy now
  requires physical plane/runout or carriage work.
- Evidence: `WSW-20261023-004`, `ADR-009`,
  `docs/report/lab-notes/2026-10-23-m-12-compensated-verification-pass.md`,
  `samples/gcode/bed-error-verify-pass-analysis-2026-10-23.json`.
- Category: windows-software, hardware, theta, bed, compensation,
  verification, repeatability.

<a id="elog-20261023-retaped-verification-invalid"></a>
### 🟥 2026-10-23 - HARDWARE/FAILED - Retaped verification sheet invalid

- The next calibration attempt was retaped during the workflow to address a
  paper bubble. The photo also contains long drag lines around multiple
  stations.
- Seed-assisted extraction found the fiducials but could not map all 185
  station markers within a safe 24 px local radius; some residuals exceeded
  40 px, far beyond the 10 mm lane separation.
- Tape changes after the first mark can move or non-rigidly stretch the paper.
  Visible fiducials cannot correct that because the first and later passes no
  longer refer to the same sheet geometry.
- The sheet is rejected for profile verification. No code or profile was
  changed from it. Corrected profile `2cdf3731de4a` remains provisional pending
  a stationary fresh-sheet run.
- Evidence: `docs/report/lab-notes/2026-10-23-m-12-retaped-verification-invalid.md`.
- Category: hardware, bed, calibration, paper-handling, failed-test.

<a id="elog-20261023-bed-compensation-frame-error"></a>
### 🟥 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/FAILED - First bed compensation verification exposes frame rotation defect

- The compensated `bed-error-map` sheet was printed from profile
  `911d2694c8c9`. Its overhead photo contains several long pen-up drag lines,
  but all 185 station markers remained attributable with the seeded photo
  matcher.
- Independent before/after comparison failed: overall raw station error rose
  from 0.581 to 1.169 mm RMS and from 1.309 to 2.928 mm maximum. A=0 stayed
  nearly unchanged while 90/180/270 worsened to 1.279/2.003/0.973 mm RMS.
- The 180-degree near-doubling identified the cause: the analyzer stored
  `-error_bed` directly as a machine correction. At a non-zero angle the
  required vector is `-R(theta) * error_bed`; applying the unrotated vector
  reverses/turns it in paper coordinates.
- The profile builder now rotates every correction into machine frame, with a
  regression test. Added independent baseline-versus-verification comparison
  using `--compare-to` instead of fitting the verification sheet back into
  itself.
- Profile `911d2694c8c9` is rejected. Corrected profile `2cdf3731de4a` and its
  regenerated `bed-error-verify.gcode` pass static checks and are ready for a
  fresh verification print.
- The complete suite now passes 480 tests with one OpenGL-context skip.
- Evidence: `WSW-20261023-004`,
  `docs/report/lab-notes/2026-10-23-m-12-bed-compensation-frame-error.md`,
  `samples/gcode/bed-error-verify-frame-error-analysis-2026-10-23.json`.
- Category: windows-software, hardware, theta, bed, compensation, verification,
  failed-test.

<a id="elog-20261023-full-field-bed-calibration-analysis"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/PARTIAL - Full-field bed calibration photo and profile

- The operator supplied a photographed `bed-error-map.gcode` sheet. The
  one-color layout completed with 37 station clusters and four large
  fiducials.
- Added `tools/measure_bed_error_photo.py`, which extracted exactly 4 fiducial
  components, 185 station L components, and 74 label glyphs from the
  2427 x 1828 photo. It fitted a projective fiducial transform and populated
  all 189 measurement rows. The maximum expected-to-detected location offset
  was 6.863 px, well inside the 10 mm lane separation.
- Results: raw station error 0.581 mm RMS / 1.309 mm maximum; A=0 spatial
  error 0.292 mm RMS / 0.537 mm maximum; A=0 control 0.176 mm RMS / 0.369 mm
  maximum. The 90/180/270 residual RMS values were 0.752 / 0.784 / 0.557 mm.
- Leave-one-station-out profile prediction was 0.197 mm RMS / 0.552 mm
  maximum, a 66.1 % improvement. The first fitted profile had fingerprint
  `911d2694c8c9`, 165.1 mm coverage, and a 1.331 mm maximum correction; it was
  later rejected by the compensated verification.
- Correlation with the existing bed mesh was mixed: A=0 Y error `r=-0.548`,
  90-degree magnitude `r=-0.574`, 180-degree `r=+0.341`, and 270-degree
  `r=+0.744`. This supports a combined position and rotation/height coupled
  field; the paper-inclusive mesh cannot separate paper from bed surface.
- P100 remains unchanged. The first verification profile was rejected by the
  compensated sheet; `samples/gcode/bed-error-verify.gcode` was regenerated
  from corrected profile `2cdf3731de4a` and passes
  `check_gcode_motion.py --strict`. The corrected sheet is the outstanding
  physical verification.
- The photo-extraction follow-up tests bring the full software suite to 477
  passing tests with one OpenGL-context skip.
- Evidence: `WSW-20261023-004`;
  `docs/report/lab-notes/2026-10-23-m-12-full-field-bed-calibration.md`,
  `samples/gcode/bed-error-map-2026-10-23.csv`,
  `samples/gcode/bed-error-analysis-2026-10-23.json`.
- Category: windows-software, hardware, theta, bed, calibration, compensation,
  fiducials, planner, repeatability.

<a id="elog-20261023-full-field-bed-compensation-calibration"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Full-field bed compensation calibration

- Two dense centre-calibration photographs showed that P100 registration was
  not the remaining dominant error: the centre-only model left about 0.37 mm
  RMS / 0.50 mm maximum while A=0 position spread reached 1.0-1.4 mm. Bench
  feedback also showed that closely spaced wet marks could not be attributed
  reliably.
- Added `samples/gcode/bed-error-map.gcode`: one 0.20 mm pen, 37 numbered
  stations on 50/95/150 mm rings, four pose fiducials, an A=0 reference,
  fixed-position 90/180/270 lanes, and an A=0 control after rotation. The lanes
  are 10 mm apart, the bed returns to A=0 at four drying `M0` pauses, and no
  pen swap or re-registration is required. Measured ink extent is 163.754 mm
  inside the 165.100 mm planned field on 177.800 mm round stock.
- Added `tools/analyze_bed_error_calibration.py`. It refuses incomplete or
  geometry-edited worksheets, removes common sheet pose with the fiducials,
  separates A=0 spatial error from control repeatability and angular response,
  performs leave-one-station-out validation, correlates with the bed mesh, and
  gates profile creation at 0.35 mm RMS / 0.90 mm maximum / 10 % improvement.
- Added optional `theta-bed-compensation-v2` planning. The host loads the
  profile once, leaves theta selection unchanged, then adds a bounded residual
  machine-XY correction after P100's registered rotation. Preview and G-code
  share corrected endpoints and combined polar/compensation subdivision.
  Coverage is enforced, each vector correction is limited to 5 mm, and a blank
  profile path leaves the old coordinate path and header unchanged.
- Added `--compensation` verification generation and a Machine-tab profile
  browser. The generator can now produce `bed-error-verify.gcode` from a fitted
  profile for a repeat measurement.
- Verification: 474 software tests pass with one OpenGL-context skip. Raw and
  synthetic compensated sheets pass `check_gcode_motion.py --strict` with no
  drawing A rotation, no A-rate violation, and no bare `G0` rotation. A
  synthetic full field recovered an accepted profile with 0.008 mm
  leave-one-out RMS / 0.018 mm maximum and 99.2 % improvement; CLI analysis
  against the existing bed mesh and compensated verification generation also
  completed.
- No paper result is claimed for the new sheet yet. The next gate is to print
  the raw sheet, measure all 189 marks, review A=0/angle/height correlation and
  the leave-one-station-out result, then print the compensated verification.
- Evidence: `WSW-20261023-004`, `ADR-009`;
  `docs/changes/windows-software/2026/2026-10-23-full-field-bed-compensation-calibration.md`.
- Category: windows-software, hardware, theta, bed, calibration, compensation,
  fiducials, planner, repeatability.

<a id="elog-20261023-dense-rotation-center-calibration"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Dense balanced rotation-centre calibration

- The first four-station photo produced a good A=0 control but did not explain
  the 90/180/270 errors with one centre vector. The calibration now uses 12
  stations in a 4x3 lattice: three spatially distributed repeats each of
  0/90/180/270.
- Every station has a 36 mm A=0 reference cross, 30 mm replay cross, L
  fiducial, and a 20 mm baseline. Printed `ANGLE-REPLICATE` labels identify
  each pair. A rendered layout check measured 13.9 mm minimum clear distance
  between segments from different stations.
- The generator now writes a companion measurement CSV. The fitter accepts all
  completed rows, subtracts the baseline, averages A=0 controls into a bias,
  removes that bias, and fits repeated angles together.
- Verification: 20 calibration-specific tests and the full 457-test suite pass
  (1 OpenGL-context skip); generated G-code passes the strict motion guard.
- **Bench run:** photo `PXL_20261023_202125801.jpg` produced 12 readings. The
  A=0 control Y gaps ranged `19.0388..20.4598` mm; after control-bias removal,
  repeated-angle means were only 0.1-0.3 mm while within-angle positional
  scatter was 0.2-0.45 mm. The centre fit left 0.385 mm RMS / 0.551 mm maximum
  residual. P100 is unchanged; position-dependent bed/pen geometry dominates.
- An independent second photo, `PXL_20261023_203657257.jpg`, reproduced the
  A=0 Y spread at `1.039 mm` and the centre-model residual at 0.366 mm RMS /
  0.501 mm maximum. The spatial conclusion is repeatable.
- Evidence: `WSW-20261023-003`;
  `docs/changes/windows-software/2026/2026-10-23-dense-rotation-center-calibration.md`,
  `docs/report/lab-notes/2026-10-23-m-12-dense-rotation-center-analysis.md`.
- Category: windows-software, hardware, rp23cnc-software, theta, center,
  calibration, repeatability.

<a id="elog-20261023-rotation-center-cross-calibration"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Rotation-centre cross calibration and P100 fit

- The operator reported opposite-quadrant portions of a rotating-bed print
  separating. The existing centre-offset model predicts exactly this at a
  half-turn: after the bed returns to A=0, its cross displacement is
  `e(theta) = C - R(-theta)C`, so A=180 exposes `2C` while 90 and 270 expose
  the two perpendicular components with opposite X signs.
- Added `samples/gcode/rotation-center-calibration.gcode` and its generator.
  The first all-at-one-centre version was rejected on bench feedback because
  closely spaced wet lines were hard to attribute and contaminated each other.
  The four separated stations now place 90 at S, 180 at E, 270 at N, and the
  control at W; each has a longer A=0 cross and shorter replay cross 20 mm
  away in both axes. W0/S90/E180/N270 text, a +X/+Y direction key, and
  L-shaped reference fiducials are emitted as actual pen strokes rather than
  comments. Fed travel carries the bed indexing, so the program has no bare
  `G0` rotation.
- Added `tools/fit_rotation_center.py`. Given raw `ANGLE,GAP_X,GAP_Y` readings,
  it subtracts the 20 mm baseline, fits the residual centre vector, reports
  model residual, reads the currently installed P100 constants, and prints
  replacement values. P100 remains the sole owner of the G54 correction; the
  converter does not add a second artwork-space offset.
- Verification: 16 dedicated tests and the full 453-test suite pass (1
  OpenGL-context skip), including baseline removal, synthetic exact recovery
  and rejection of a non-centre translation; the generated sample passes the
  strict motion guard (0 drawing A motion, 0 A rate, 0 bare rapids).
- First bench photo `PXL_20261023_194750580.jpg` resolved the printed stations
  through the reference crosses and L-fiducials. The W0 control was within
  ~0.1 mm, but raw 90/180/270 gaps of `20.7819/19.5908`,
  `20.0076/19.6381`, and `19.3944/19.6488` mm left 0.350 mm RMS / 0.412 mm
  max residual against a pure centre model. P100 is unchanged; the residual
  points to bed plane/runout or station-dependent structure.
- Evidence: `WSW-20261023-002`;
  `docs/changes/windows-software/2026/2026-10-23-rotation-center-cross-calibration.md`,
  `docs/report/lab-notes/2026-10-23-m-12-rotation-center-photo-calibration.md`.
- Category: windows-software, hardware, rp23cnc-software, theta, center,
  registration, calibration.

<a id="elog-20261023-cmyk-pen-offsets-preflight"></a>
### 🟨 2026-10-23 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK per-ink offsets, measured alignment and save preflight

- The CMYK tab now holds paper-space X/Y corrections for each ink. The
  **Use measured offsets** helper converts the measured cross displacement
  from `cmyk-pen-alignment.gcode` (relative to cyan) into the opposite
  correction. Offsets translate that ink's scaled marks and registration
  crosses while leaving the shared page frame untouched; the calibration
  sheet keeps its geometric layout.
- A **Pass summary** shows page, frame, bed motion, centre hold, crosses and
  offsets. The motion preflight now runs on each generated ink program and
  reports bed-step, A-rate, bare `G0`, and over-tolerance results; hard
  violations block Save. Artwork sets write `<name>-set.json`.
- The G-code analysis moved into `converter_core/motion_check.py`, so the
  app and `tools/check_gcode_motion.py` share it. The CLI now reads the
  tolerance stated in the file header; the real yellow bench file reports
  one 0.056 mm move against its 0.050 mm setting while the hard guards pass.
- Verification: new motion-check tests and CMYK tests for offsets, measured
  conversion, shared frame, calibration isolation, preflight blocking and
  set manifest; full suite 437 tests pass (1 skipped).
- Next: bench-verify the four-pen cross measurement and a CMYK set. The
  uncommitted sharpen work in `cmyk.py` was deliberately left untouched.
- Evidence: `WSW-20261023-001`;
  `docs/changes/windows-software/2026/2026-10-23-cmyk-pen-offsets-and-preflight.md`.
- Category: windows-software, cmyk, alignment, pen-offset, preflight.

<a id="elog-20261021-a-limit-table-correction"></a>
### 🟨 2026-10-21 - DOCUMENTATION/CORRECTED - A-axis settings table updated to 30000/6000; verify with `$$`

- `firmware/grblhal/config/machine-settings.md` still listed the
  2026-10-01 values (`$113=15000`) after the 2026-10-13 raise to
  30000/6000. The table, heading and rationale now record the raise and the
  F30000 r = 100 mm repeatability pass.
- The record is not fully consistent: the 2026-10-14 lab-note headers still
  quote `$113=15000`, likely copied from the old table. The installed
  `$$` dump is the authority; the converter currently assumes
  30000/6000 and prints that assumption in every program header.
- Category: documentation, grblhal, a-axis, settings.

<a id="elog-20261021-center-hold-diameter-60"></a>
### 🟩 2026-10-21 - WINDOWS SOFTWARE/IMPLEMENTED - Center hold is now a 60 mm diameter (30 mm radius)

- Operator request: "lets make it 60 instead - diameter". The centre hold is
  now specified as `theta_center_hold_diameter_mm`, default 60 mm, labelled
  **Center hold diameter mm** in the sidebar and **Center hold** on the CMYK
  tab (default 60, range 0-200). The planner compares each drawing point's
  radius against half the setting.
- Real yellow layer check: 1,190 segments fully inside r = 30; with the hold
  disabled 712 of them rotated the bed, with the 60 mm diameter all 1,190
  hold. Contour count unchanged at 640; total hold segments 13,504 ->
  14,354.
- Verification: tests updated for the diameter semantics (including the
  reversal-parking isolation test, which now disables the centre hold
  explicitly); full suite 425 tests pass (1 skipped).
- Note: the larger hold covers more of the centre, so it adds gantry travel
  there and changes default Xθ/Yθ plans; set 0 to disable. Bench print of the
  wave screen remains the acceptance check.
- Evidence: `WSW-20261021-001`;
  `docs/changes/windows-software/2026/2026-10-21-center-hold-diameter-60.md`.
- Category: windows-software, theta, kinematics, cmyk, center, precision.

<a id="elog-20261020-center-hold-radius"></a>
### 🟩 2026-10-20 - WINDOWS SOFTWARE/IMPLEMENTED - Center hold radius parks the bed for fine strokes near the centre

- Diagnosis: CMYK wave rows wobbled near the bed centre even at Path
  tolerance 0.05. The saved yellow file honours the tolerance (max per-move
  bow 0.043 mm inside r = 10 mm), but the A axis is saturated there: at
  r = 10 mm and 700 mm/min it would need ~48,000 motor deg/min against a
  30,000 limit, and 455 of 730 segments inside r = 20 rotated the bed (up to
  12.1 bed degrees in one move inside r = 10).
- Change: `theta_center_hold_mm` (default 20 mm) parks the bed for drawing
  points inside that radius, with the existing Max bed step gate applied when
  leaving. Exposed in the Theta kinematics sidebar and as **Center hold** on
  the CMYK tab; 0 restores the old behavior. Bed-frame artwork is unchanged.
- Verification on the real yellow layer: all 730 near-centre segments hold
  (was 455 rotating), contour count unchanged at 640, total hold segments
  13,504 -> 14,078. New planner tests and CMYK tab wiring test; full suite
  425 tests pass (1 skipped).
- Next: bench print of the wave screen to confirm the centre rows stay
  straight; XY only remains the whole-print precision mode.
- Evidence: `WSW-20261020-003`;
  `docs/changes/windows-software/2026/2026-10-20-center-hold-radius.md`.
- Category: windows-software, theta, kinematics, cmyk, center, precision.

<a id="elog-20261020-cmyk-shift-remains-physical"></a>
### 🟥 2026-10-20 - WINDOWS SOFTWARE/HARDWARE/DIAGNOSED - CMYK print still ~25 mm off: saved files verified frame-consistent; residual is physical

- Bench print: yellow displaced roughly 25 mm from magenta. Both saved files
  come from the fixed planner - identical headers
  `(frame center 100.000,100.000 mm, bed motion x_theta/y_theta)` and the
  same save time.
- Reconstructed bed-frame geometry by inverting the A rotation: magenta
  x [-176.75, 179.98], y [-180.00, 179.99]; yellow x [-180.00, 180.00],
  y [-179.39, 179.95]; both clipped at the 180 mm reach circle. The session
  layer SVGs have matching extents (within ~1.5 mm). Preview, layer SVGs and
  saved files agree, so the bench gap is not file framing.
- Scale: at r = 180 mm, 25 mm is about 8 deg of bed angle. A rotation about
  the bed centre - a different A reference between passes, or A slip - is
  the leading suspect. Pen seating and sheet movement would be translations.
  The artwork fills the reach circle, so the rim amplifies A error
  (1 deg is about 3.1 mm at r = 180).
- Next: run `samples/gcode/cmyk-pen-alignment.gcode` unchanged with magenta
  and yellow after one registration; also print the set with Bed motion =
  XY only. Rotated crosses -> A reference/slip; translated crosses ->
  pen/sheet. Record whether the visible gap grows toward the rim.
- Evidence: `samples/gcode/Ben1/IMG_0514-cmyk-magenta.gcode`,
  `...-yellow.gcode`; `WSW-20261020-001`, `WSW-20261020-002`.
- Category: windows-software, hardware, cmyk, alignment, a-axis.

<a id="elog-20261020-cmyk-pen-alignment-crosses"></a>
### 🟨 2026-10-20 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - CMYK pen-alignment crosses: same file run once per pen

- New `tools/make_cmyk_pen_alignment.py` and
  `samples/gcode/cmyk-pen-alignment.gcode`: five 10 mm crosses (centre and
  corners at +-75 mm), bed parked at A = 0, run unchanged once per CMYK pen.
- Purpose: CMYK layers are different screen angles and tone maps, so their
  strokes are not expected to coincide. Coincident crosses measure a shared
  pen tip offset; per-pen gaps measure the XY offsets the single stored P100
  pen offset cannot correct.
- Verification: generator self-checks pass (10 strokes, A constant 0, max
  radius 109.7 mm); `check_gcode_motion.py --strict` passes with 0 deg
  rotation and no pen-up rotation.
- Next action: bench run with the four pens on one sheet after a single
  registration; photograph/measure the crosses. If gaps are consistent,
  choose repeatable pen seating or add per-ink XY offsets.
- Evidence: `WSW-20261020-002`;
  `docs/changes/windows-software/2026/2026-10-20-cmyk-pen-alignment-crosses.md`.
- Category: windows-software, hardware, cmyk, alignment, pen-offset.

<a id="elog-20261020-cmyk-shared-page-frame"></a>
### 🟩 2026-10-20 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK four ink programs now share one page frame; Artwork scale works without changing overlay

- Fix for the per-ink bounding-box framing diagnosed the same day: the
  planner accepts an optional `frame_center_mm` anchor, and the CMYK tab
  sets it to the page centre in `apply_tab_settings`, so the preview, the
  four per-ink programs and the calibration sheet all recenter on the same
  point regardless of ink coverage.
- Reproduced before/after with an asymmetric quadrant image at 280 %
  Artwork scale and corner crosses off: layer anchors spread 131.61 x
  137.21 mm before; 0.00 x 0.00 mm after (all at x = 100.00, y = 100.00 mm).
- The Artwork scale control still sizes the print: the new CMYK test shows
  the drawn radius grows with 280 % vs 100 % while the anchor stays fixed.
- The generated G-code header now states `(frame center …, bed motion …)`.
  A CMYK file saved before this fix reads `(frame artwork bbox, …)`, so
  stale saves are immediately identifiable.
- Verification: new `test_artwork_placement.py` shared-anchor case, new
  `test_cmyk_tab.py` scaled-layer case; full suite 423 tests pass
  (1 skipped). Bench print of the four corner crosses is the remaining
  acceptance check for machine-level registration.
- Evidence: `WSW-20261020-001`;
  `docs/changes/windows-software/2026/2026-10-20-cmyk-shared-page-frame.md`.
- Category: windows-software, cmyk, planner, alignment, artwork-scale.

<a id="elog-20261020-cmyk-per-ink-frame-bug"></a>
### 🟥 2026-10-20 - WINDOWS SOFTWARE/DIAGNOSED - CMYK four-pass misalignment: each ink file is framed on its own bounding box

- Symptom: the four saved CMYK programs do not draw on top of one another;
  re-home/re-register and `G54` / `G0 X0 Y0 A0` do not change the relative
  offset.
- Root cause: each ink is written to its own SVG and planned separately.
  `plan_program` recenters every artwork on `contour_center(contours)` - the
  bounding box of THAT ink's marks. Different ink coverage means different
  bbox centres, so each file shifts its own coverage to the bed centre. The
  preview is one combined four-ink SVG, so it has one bbox and looks aligned.
- Reproduction (asymmetric quadrant image, page 200 mm, margin 6 mm, GCR
  95 %): layer anchors without the corner crosses (the shipped default)
  spread 47 x 49 mm at 100 % artwork scale and 132 x 137 mm at the shipped
  280 % scale. With the optional corner crosses the spread is 0.00 mm at
  100 %, but still 82 x 82 mm at 280 % because the scaled ink extends beyond
  the crosses' bounding box.
- The calibration sheet's symmetric patch layout gave the same anchor on
  all four channels (100.00 / 100.00 mm) in the same check, but that relies
  on layout symmetry rather than a shared frame.
- Current workaround: print the artwork at 100 % Artwork scale (size it with
  the Page fields instead) and tick **Corner crosses (all inks)** before
  Preview/Save - the crosses then define the same outermost bbox in every
  layer. Any scale above about 105 % cannot be anchored by the crosses.
- Planned fix: plan the CMYK preview and per-ink programs in one shared page
  frame (page centre rather than each ink's bbox), with a regression test
  using an asymmetric image. The crosses then measure only the real machine
  registration.
- Smaller contributors once framing is fixed: registration-centre residual
  (~0.5-0.6 mm class), A-axis slip/reversal (~0.5 deg bed per pass) and the
  bed-angle tilt term in Xθ/Yθ (~1 mm class; the XY-only bullet removes the
  latter two from the print).
- Evidence: code at `software/converter_core/gcode.py` (`plan_program`),
  `converter_core/geometry.py` (`contour_center`) and
  `software/generator_tabs/cmyk_tab.py` (`_build_artwork_layers`).
- Category: windows-software, cmyk, planner, alignment, bug.

<a id="elog-20261015-bed-motion-choice"></a>
### 🟨 2026-10-15 - WINDOWS SOFTWARE/IMPLEMENTED - Bed motion bullets: Xθ/Yθ or XY only, in the sidebar and on the CMYK tab

- Operator decision after the bed-tilt investigation: precision prints run
  XY only (no bed rotation), speed-first prints keep the Xθ/Yθ solver.
- The sidebar's raw "Theta mode" combo becomes a two-bullet **Bed motion**
  choice (stable ids `optimized` / `fixed`); the CMYK tab gains the same
  bullets and feeds them to its preview, its four ink programs and the
  calibration sheet. XY only parks the bed at the theta offset (0 default)
  and draws with the gantry; A words remain at one constant value.
- Docs realigned: README and HANDOFF previously said the converter had "no
  XY-only export mode"; both now describe the choice and the constant-A
  detail.
- Verification: new `test_kinematics_choice.py` (constant A, planned
  thetas, drawn points, bullets widget, sidebar) and CMYK tab tests
  (bullets override the settings, a real XY-only layer program holds A at
  0, cost line says `XY only`); full suite 421 tests pass; a generated
  XY-only program passes `tools\check_gcode_motion.py --strict` with 0 deg
  rotation.
- Evidence: `WSW-20261015-001`;
  `docs/changes/windows-software/2026/2026-10-15-bed-motion-kinematics-choice.md`.
- Category: windows-software, kinematics, theta, cmyk, ui.

<a id="elog-20261014-gap-map-rotation-first-scan"></a>
### 🟨 2026-10-14 - HARDWARE/MEASURED - Rotation gap map run: 1.18 mm spread at r=60, 0.63 at r=90; not a rigid tilt - warp/runout verdict

- The committed `gap_map_rot.gcode` scan was read start to finish (24
  stops; the `M0` pauses work on the installed build); readings in
  `samples/gcode/gap_map_rot.csv`.
- Result: r = 60 mean 9.01 mm, spread 1.18 (8.51 at index 60 .. 9.69 at
  index 0); r = 90 mean 9.24 mm, spread 0.63 (8.85 .. 9.48). Harmonics
  (index space): r = 60 two-lobe 0.31 mm plus 0.13 one-lobe and 0.14
  three-lobe; r = 90 one-lobe 0.18 with 0.11 two-lobe.
- `bed_tilt_map.py`: plane part only 0.078 mm per 100 mm; residual after
  the plane fit rms 0.241 mm (max 0.726) with the verdict "not a rigid
  tilt - expect warp/bearing runout" (r = 60 residual 0.308, r = 90
  0.147). The two rings are mutually inconsistent with one rigid tilt
  (rigid model rms 0.23; one-lobe phases ~106 deg off the rigid relation).
- Meaning: the remaining gap error is a surface-shape term of the same
  0.6-1.2 mm class as the pair splits, not a rail-plane tilt; rail-end
  trimming cannot remove it. Sheet/tape versus disc/hub attribution is
  open.
- Next: repeat the r = 60 ring for repeatability; re-run part of it on the
  bare disc (sheet removed); run the grid scan for the machine-frame
  plane. Gauge now recorded: hand-held digital caliper (~+/-0.1-0.2 mm
  class); the ring spreads and the 60 / 240 deg dips are outside that
  noise, the sub-0.15 mm harmonics are provisional. Prefer a clamped dial
  indicator for the repeat scans.
- Evidence: `docs/report/lab-notes/2026-10-14-tilt-pairs-first-run.md`;
  `samples/gcode/gap_map_rot.csv`.
- Category: hardware, bed, tilt, gap-map, measurement.

<a id="elog-20261014-tilt-pairs-direction-trim-recheck"></a>
### 🟨 2026-10-14 - HARDWARE/MEASURED - Direction-check trim recheck: pairs still split ~1.1-1.3 mm, not smaller; corner read spread 0.81 mm; bed-angle term suspected

- Operator re-read the four corner gaps with calipers and re-ran the pairs
  program after the direction-check trim plan; photo
  `PXL_20261015_004437657` (phone clock is UTC = 19:44:37 CDT). Which
  adjusters had been moved by that point is not yet confirmed.
- Corner gaps (pen retracted): (+50,+50) 8.68, (-50,+50) 9.30, (-50,-50)
  8.49 (control), (+50,-50) 8.94 mm; spread 0.81 mm; plane fit -0.09 mm per
  100 mm in X, +0.28 mm per 100 mm in Y, corner residuals +/-0.27 mm. Q2 is
  the worst corner at +0.81 mm over control. Against the earlier
  post-adjustment read the control corner moved -0.68 mm with no mount
  move, and the bed angle of each read was not recorded, so cross-read
  deltas are not piecewise reliable.
- Pairs (same photo method, +/-0.1 mm; the third-run photo re-measured the
  same way): control single; 90 deg ~1.26 mm (third run ~0.98); 180 deg
  ~1.09 mm (third run ~0.90); 270 deg single. The trim did not shrink the
  splits - they read 0.2-0.3 mm larger, and the plan's rule ("shrink ->
  finish, grow -> reverse") would point at reversing; confirm the applied
  adjuster moves first. Both photos place the pairs at the same
  paper-relative bands (top row ~62-64 mm below the sheet's top edge).
- Cross-check: the static corner differences cannot produce splits this
  large with any plane. A bed-angle-dependent term (disc plane not normal
  to the rotation axis, or surface warp) remains the leading candidate -
  the `HW-20261011-001` follow-up.
- Next action: record A with every gap read and average A / A+180 reads;
  run `gap_map_rot.gcode` (r = 60/90) for gap versus angle; add the four
  rail-end XY for `bed_tilt_map.py --rail-mounts`; verify the
  corner-to-adjuster mapping with one single-adjuster move before the next
  trim.
- Evidence: `docs/report/lab-notes/2026-10-14-tilt-pairs-first-run.md`.
- Category: hardware, bed, tilt, a-axis, measurement.

<a id="elog-20261014-tilt-pairs-post-adjust"></a>
### 🟨 2026-10-14 - HARDWARE/MEASURED - Post-adjustment pairs run: 270 deg pair collapsed; 90/180 deg still ~1 mm

- After the operator's bed-mount adjustment, the pairs test ran again
  (photo `PXL_20261014_235526094.jpg`; the sheet carries only this run's
  four labeled pairs).
- Result by tooth label, measured from the photo line profiles (px/mm about
  8.5, read precision about +/-0.1-0.15 mm): control single (<= 0.2 mm);
  90 deg ~1.0 mm steady; 180 deg ~0.9 mm with a slight taper; 270 deg
  collapsed to a single line (was a taper opening to ~0.7 mm). 270 deg is
  the first quadrant to come flat.
- Gap re-read after the adjustment (same four spots, pen retracted):
  Q1 9.55, Q2 9.48, Q3 9.17 (control), Q4 8.94 mm - relative to control
  +0.38 / +0.31 / -0.23 (was +1.12 / +0.72 / +0.68). Spread 1.12 -> 0.61 mm;
  Q4 crossed slightly past the control. All four gaps rose ~3.2-4.2 mm
  (~+3.6 mm mean). Resolved: the pen was replaced after the adjustment (its
  shorter tip protrusion seats the tip higher), so the rise is the pen, not
  the mounts; absolute gaps compare within one pen only. The three corner
  moves were applied as prescribed (Q1 +1.12, Q2 +0.72, Q4 +0.68 mm,
  control untouched).
- Remaining pairs: 90 deg and 180 deg both track one tilt of ~1 mm per
  100 mm along machine Y (the orthogonal component is at zero - hence the
  270 deg collapse). Next trim: the two +Y-side adjusters, a further
  ~1 turn (0.7 mm) each - the magnitude-only pair reads cannot sign the
  tilt, so this half-step doubles as the direction test (splits shrink ->
  finish with a scaled second step; grow -> reverse). It also brings the
  two +Y-side gap readings down level with the control. The committed
  sample is regenerated with `--station-shift-y 25` (fresh rows at
  y = -25 / +75) for the next run. Acceptance stays: every pair a single
  line, <= 0.15 mm.
- Evidence: `docs/report/lab-notes/2026-10-14-tilt-pairs-first-run.md`.
- Category: hardware, bed, tilt, a-axis, measurement.

<a id="elog-20261014-tilt-gap-check"></a>
### 🟨 2026-10-14 - HARDWARE/MEASURED - Four-spot pen-up gap check: clean 0.8 percent plane; pairs cross-check 1:1; rail-end moves set

- Setup: operator read the pen-up tip-to-paper gap at the four quadrant
  centres with the bed left at the print's stopping angle and the pen at full
  GP2 retract (absolute 5-6 mm; only the differences matter).
- Result: (X, Y) -50,-50 gap 5.01 mm (Q3 control, the constant quadrant);
  50,-50 5.69 (+0.68); -50,50 5.73 (+0.72); 50,50 6.13 (+1.12). Plane fit:
  +0.54 mm per 100 mm along +X and +0.58 mm per 100 mm along +Y (about
  0.8 percent, tilted toward the Q3-Q1 diagonal), residuals within +/-0.07 mm.
- Cross-check: each quadrant's drawn pair split (both ink runs) equals its
  static gap difference almost exactly (Q1 1.0-1.2 vs 1.12 mm; Q4 0.70-0.80
  vs 0.68; Q2 taper to ~0.7 vs 0.72) - two independent measurement paths
  agree 1:1, so correcting the heights should correct the drawings by the
  same amount.
- Direction: a larger gap = pen reference farther from the paper at that
  corner; the four adjusters move the rail ends, so bring the high-gap rail
  ends DOWN (toward the bed): Q1 ~1.1 mm, Q2 ~0.7 mm, Q4 ~0.7 mm (about
  1.6 / 1.0 / 1.0 turns if the screws are M4 at 0.7 mm per turn); Q3 is the
  constant and stays untouched. The amounts are those at the +/-50 mm spots -
  an adjuster farther from the centre scales with distance - so half first
  (0.55 / 0.35 / 0.35), re-read the same four spots at the same bed angle,
  and trim; exact per-adjuster numbers from `bed_tilt_map.py --rail-mounts`
  once the four rail-end XY coordinates are supplied.
- Next action: adjust, re-read the four gaps (same spots, same bed angle,
  pen fully retracted), iterate until the spread is within ~0.1 mm; then run
  the committed shifted pairs sample (`--station-shift-y -25`, fresh rows) on
  the sheet and compare - acceptance is the non-control pairs collapsing to
  the control (<= 0.15 mm).
- Evidence: `docs/report/lab-notes/2026-10-14-tilt-pairs-first-run.md`;
  `WSW-20261014-003`.
- Category: hardware, bed, tilt, a-axis, measurement.

<a id="elog-20261014-tilt-pairs-first-run"></a>
### 🟨 2026-10-14 - HARDWARE/MEASURED - Tilt-pair first run: 0.6/1.1 mm ladder with taper - frame ruled out, tilt signal found

- Setup: re-registered with the new P100 (Y 0.3) and magnet-verified that
  the pen parks at the magnet centre; the four labeled pairs were then drawn
  on the same sheet (photo `PXL_20261014_215907601.jpg`, front-camera
  mirrored; operator confirmed +X jogs image-right).
- Result: control pair on top of itself (<=0.15 mm); 90 deg ~0.6-0.7 mm
  lens-shaped; 180 deg ~1.0-1.2 mm with a slight taper; 270 deg ~0.3-0.6 mm
  opening to ~0.8-1.1 mm. The single/double ladder ratio repeats the pre-fix
  frame values - but the frame was freshly registered and magnet-verified,
  and every non-control pair tapers along the line, which a frame offset
  cannot do.
- Interpretation: the residual matches the bed-height-vs-angle mechanism
  through the pen carriage, roughly 1 percent along the NE-SW diagonal
  (consistent with the static ~1 mm map). The frame term is no longer the
  explanation.
- Change: `make_a_tilt_pairs_test.py` gains `--station-shift-y` (and
  `--station-rot`). The operator flipped the sheet after the run, so the
  committed sample keeps the original layout and the next run repeats it on
  the now-blank other side; the shift options serve later re-runs.
- Next action: feeler the tip-to-paper gap at the four spots, adjust the
  rail ends (raise where the gap is small, lower where it is large), re-run
  the pairs on the shifted stations and compare; caliper cross-check 180 deg
  ~1.0-1.2 mm and 90 deg ~0.6-0.7 mm.
- Second run the same day (flipped sheet, new pen; photo
  `PXL_20261014_224427293.jpg`): the same layout on the blank side
  reproduced every pair within ~0.05-0.1 mm - control single (<=0.15 mm),
  90 deg 0.70-0.80, 180 deg 1.00-1.20, 270 deg taper ~0.1-0.2 to ~0.7 mm.
  The tilt signature is stable across sheet side and pen. The operator
  marked +X/+Y arrows plus a stopped-print DRO coordinate with one value
  crossed out; the arrow frame needs a wording check before compass-based
  rail instructions. The committed pairs sample is set to
  `--station-shift-y -25` for the confirmation run.
- Evidence: `WSW-20261014-003`; `samples/gcode/a-tilt-pairs-test.gcode`;
  `docs/report/lab-notes/2026-10-14-tilt-pairs-first-run.md`.
- Category: hardware, windows-software, bed, tilt, a-axis, diagnostic.

<a id="elog-20261014-tilt-pairs-test"></a>
### 🟨 2026-10-14 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Bed-tilt quadrant pair test for caliper reading

- Request: "i want to do a drawing test ... the bed's tilt is what causes the
  line ... to either be drawn directly on top of the other line ... or
  offset ... i want to do several of these ... with an identifier that shows
  which quadrant is being measured ... one of the quadrants is the constant
  while the other 3 get measured ... i will measure their offset using
  calipers."
- Change: built `tools/make_a_tilt_pairs_test.py` +
  `samples/gcode/a-tilt-pairs-test.gcode`. Four separated pairs at the SW,
  SE, NE and NW spots; each pair draws the same paper segment at A=0
  (constant, 80 mm) and at that pair's angle (test, 66 mm); a zigzag label
  counts the angle (1/2/3/4 teeth = control/90/180/270) and the longer line
  of a pair is always the constant.
- Context: the offset between a pair's lines appears through the carriage
  runout coupling - a bed-height difference becomes a lateral shift - so the
  pair offsets are the right thing to minimize, with the control pair as the
  baseline; the gauge gap-map stays the direct Z measurement if the coupling
  turns out quiet.
- Verification: generator self-checks pass (12 strokes, A 0/90/180/270, max
  radius 110.1 mm, layout fits the sheet on the bed and clears the earlier
  ink); docs checks pass. Bench run and caliper readings pending.
- Next action: run on the same sheet, caliper each pair by tooth count
  (middle gap plus both end overhangs), make one rail-end adjustment, re-run,
  and compare.
- Evidence: `WSW-20261014-003`; `samples/gcode/a-tilt-pairs-test.gcode`.
- Category: windows-software, hardware, bed, tilt, a-axis, diagnostic.

<a id="elog-20261014-gap-map-sheet-run"></a>
### 🟨 2026-10-14 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Gauge gap-map set for the sheet-on-bed tilt scan

- Operator decision: the toolhead touch probe is out for the final tilt
  numbers - "im using a dc motor attached to a motor driver so i wont get a
  consistent measurement like i would with a stepper". The pulse-timed DC
  lift is a relative check at best; the mechanical gauge is the measurement
  of record, and it never touches the paper, so the sheet already on the bed
  carries every iteration unchanged.
- Change: `tools/make_bed_gap_maps.py` gains `--radii`, `--bed-step`, and
  `--dwell`, and writes a matching `gap_map_rot.csv`; the committed set was
  regenerated for the letter sheet - rings at r = 60 / 90 mm (a 120 mm ring
  would leave the paper), 30 deg steps, 12 stops per ring.
- Verification: programs regenerated (M0 and dwell variants), the CSV rows
  match the stops one-for-one, generator self-checks pass, docs checks pass.
  Bench measurement pending.
- Next action: read the 24 stops on the sheet already on the bed with the
  dial indicator or feeler gauges; send the filled CSV plus the four
  rail-end mount coordinates and the reference mount; adjust, re-scan, and
  compare the maps.
- Evidence: `WSW-20261014-002`; `samples/gcode/gap_map_rot.gcode`;
  `samples/gcode/gap_map_rot.csv`.
- Category: windows-software, hardware, bed, tilt, diagnostic.

<a id="elog-20261014-line-replay-test"></a>
### 🟨 2026-10-14 - WINDOWS SOFTWARE/HARDWARE/IMPLEMENTED - Bed-angle line-replay test: origin line as the constant, quadrant replays against it

- Request: "you could create a test for me that uses an origin line then
  marks a series of angles against it. i could use my finest pigma micron 003
  ... so that i can see how far offset each quadrant is from the 'original'
  line. it works the same way in bed tilt on 3d printers. one point is set as
  the constant against which each of the other 3 quadrants are measured."
- Context: the centre-test session left a displaced tick bundle. Ink cannot
  read bed height on this machine - the force loop holds contact force
  constant - so a marking test can only carry XY information; a full-length
  line separates a translation (parallel gap) from a rotation (end fan:
  0.5 deg spreads a 60 mm half-line by 0.52 mm).
- Change: built `tools/make_a_line_replay_test.py` +
  `samples/gcode/a-line-replay-test.gcode`. Draw order: origin line at A=0
  (half length 70 mm, the reference), two A=0 control passes, quadrant
  replays at 90/180/270 (half length 60), closing A=0 pass (A-reversal
  check). The origin's ends stick out so it is identifiable; every other
  pass must land on it. Same rotation mapping and P115 handshakes as
  `a-center-test.gcode`; `--angles` gives the 45 deg series or a single
  replay.
- Verification: generator self-checks pass (7 passes, 68 lines, A range
  0..3248.97 motor deg, max radius 70 mm, parentheses balanced; length code
  origin 140, control 120, replays 112/104/96, closing 128);
  `check_gcode_motion.py` reports 0.00 deg drawing-move rotation and 4
  pen-up repositions carrying A as `G0` rapids - by design, same pattern as
  the centre test.
- Follow-up the same day (operator question: "are there markings that
  distinguish which quadrant im looking at when measuring with my calipers?"):
  the replays now carry a stepped end-length code - 8 mm total per step,
  `--replay-step`, 0 disables - and the closing pass is 8 mm longer than the
  controls, so every line in the cluster is attributable without extra marks.
- First bench run the same day (photo `PXL_20261014_210030743.jpg`): operator
  calipers read the two X-direction lines long (origin 140.78 mm vs nominal
  140; the 180 deg replay 104.91 mm vs nominal 104). Photo analysis at
  11.635 px/mm resolves the reference group, a line at 0.602 mm and a line
  at 1.204 mm - 90 and 270 deg coincide at 0.602 mm and 180 deg sits at
  2 x 0.602, the signature of a residual registration-centre offset of about
  0.60 mm perpendicular to the line. Bench acceptance still open; see
  `docs/report/lab-notes/2026-10-14-line-replay-first-run.md`.
- Follow-up the same day (operator: "i dont know how to give you that
  information when lines are overwriting lines"): every pass now draws a
  4 mm perpendicular tag at both ends (`--tags` default on, `--tag-length`,
  `--no-tags` for bare lines), so each line remains attributable from its
  tag ladder even where cluster middles merge. Sample regenerated (7 passes,
  21 drawing moves); README and change note updated.
- Second run the same day (tagged build, `PXL_20261014_211653708.jpg`): all
  twelve end tags matched the ladder within ~1 mm, so attribution needed no
  tracing. Residuals reproduce the first run - reference tight to ~0.1 mm,
  90/270 at 0.62-0.65 mm and 180 at 1.16-1.22 mm, again 2 x the single step.
  Photo-scale spans read +0.3 percent on the X-direction passes and ~0
  percent on the Y-direction passes (scale uncertainty ~0.3 percent),
  keeping a small X-long anisotropy on the table. The ~0.6 mm registration
  residual is now reproducible and is the next constant-nudge candidate; the
  machine-frame direction still needs the origin's +X mark.
- Direction resolved (operator: "the direction that the line endmarks point
  is the +Y"): the replays sit opposite the tags, so the true axis sits about
  0.6 mm toward -Y of the registered origin. Applied
  `#<axis_center_correction_y>` 0.9 -> 0.3, X unchanged
  (`RPSW-20261014-002`), with the expected ~0.6 mm park shift off the magnet
  recorded as the open attribution datum; re-run the line replay to verify
  the collapse.
- Closed the same evening: the Y 0.3 `P100.macro` went onto the controller SD
  card and the operator confirms the result looks correct ("it looks fine
  now") - item closed with `RPSW-20261014-002` marked verified. The
  replays-collapse check rides along with the next line-replay run; the
  magnet-versus-chain attribution and the scale sheet stay open.
- Next action: confirm the sheet's +X orientation, caliper the 112/96 mm
  Y-direction lines, add a close-up photo next run, run the X/Y scale sheet,
  then apply a registration-constant nudge for the ~0.60 mm offset if
  confirmed. If a residual survives that, it belongs to the runout/warp fork
  (`HW-20261011-001`) and the polar probe is the separating measurement.
- Evidence: `WSW-20261014-001`; `tools/make_a_line_replay_test.py`;
  `samples/gcode/a-line-replay-test.gcode`.
- Category: windows-software, hardware, a-axis, bed, tilt, diagnostic.

<a id="elog-20261014-pen-centre-jog-correction"></a>
### 🟨 2026-10-14 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - Registered pen-centre jog sets the P100 correction to X 2.45, Y 0.9

- Request chain: "i want to modify my pen offset. where does this pen offset
  occur? p100?" -> "after registration can i jog it to the exact center, give
  you the number of the DRO and you adjust our pen offset based on the
  difference" -> operator supplied the park and post-jog DROs.
- Measurement: after `G65 P113`, the park read G54 `X-0.005 Y0.004`; the
  operator jogged the pen tip exactly onto the centre magnet and kept
  `X1.195 Y0.904`. These two readings are the operator-designated basis. Jog
  delta: +1.200 mm X east, +0.900 mm Y north.
- Change: `P100.macro` `#<axis_center_correction_x/y>` 1.25/0.0 -> 2.45/0.9.
  The registration write now produces `G10 L20 P1 X-2.45 Y-30.3892` at the
  centroid, so parked `G54 X0 Y0` moves by the full jog. The delta stays in
  the axis-centre constants, not `sensor_to_pen`, because the jog measures
  where the registered origin must sit; the pen-offset equivalent
  `(-1.200, -30.3892)` is within 0.3 mm of the historical `-30.100`
  measurement and remains the alternative attribution pending the Q5 A0/A180
  test.
- Sign: the jog *adds* to the correction because the registration write
  subtracts it from `sensor_to_pen`; the validator model
  (`origin = centroid - written`) and the 2026-10-01 `+1.25` update reproduce
  the direction.
- Conflict recorded: the 2026-10-13/14 jog-based deltas (2.0/1.44) and this
  10-14 jog (1.200/0.900) differ by about 1 mm, and the G54 form of the 10-13
  correction did not collapse the a-center-test tick bundle; the X/Y scale
  sheet reading is still pending, so a constant update alone may not collapse
  the plots.
- Verification: `python tools\check_macros.py` and
  `python tools\validate_homing_macro.py` pass. **Park confirmed on the
  machine (2026-10-14):** revised macro uploaded, `G65 P113` re-run, operator
  reports the parked pen lands centred on the centre magnet. Remaining
  acceptance: the magnet-under-pen rotation check, or the a-center-test tick
  bundle collapsing.
- Evidence: `RPSW-20261014-001`;
  `docs/report/lab-notes/2026-10-14-registered-pen-centre-jog.md`; operator
  ioSender DRO readings, 2026-10-14.
- Category: rp23cnc-software, hardware, grblhal, macro, registration,
  calibration.
- Next action: run the magnet/rotation acceptance check, then read the X/Y
  scale sheet before trusting a full fix.

<a id="elog-20261013-steps-per-mm-check-sheet-for-x-and-y"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - Steps-per-mm check sheet for X and Y

- Context: the centre-test bench result (clean control tick, displaced
  eight-angle bundle) matched a 2.46 mm registration-centre offset, but a
  G54 origin correction did not collapse the bundle. An error that grows
  with commanded position - rather than staying constant - is what
  remains: if `$100`/`$101` steps-per-mm are wrong, the machine's X and Y
  scales differ, fixed-bed and single-station diagnostics stay clean, and
  bed-turning plots smear by an amount that changes with bed angle. No
  sample measured commanded millimetres against real millimetres.
- Change: built `tools/make_xy_scale_check.py` +
  `samples/gcode/xy-scale-check.gcode` - a 200 mm ruler along machine X
  with marks every 50 mm, the same ruler along machine Y, and a 120 mm
  square in the +X/+Y quadrant. The program contains no A words, so the
  bed stays parked and the sheet isolates X/Y scale and squareness from
  the rotation drivetrain.
- Self-check: 117 lines; 1072 mm of drawing at F350 (~3.4 min, 13 pen
  cycles); every line's parentheses balanced; no A word in any motion
  line; maximum commanded radius 141.4 mm (inside the 165 mm bench
  limit); `check_gcode_motion.py --strict` passes.
- Reading guide: equal 50 mm intervals and a 200 mm end-to-end span on
  both rulers means the scales are correct. A uniform fraction long/short
  is the steps-per-mm error for that axis (new steps/mm = old x drawn /
  commanded). Unequal square diagonals (nominal 169.706 mm) mean skew or
  an X/Y scale difference.
- Registration-offset note (operator question: "does G10 write the
  permanent pen offset used post registration?"): `G10 L20 P1` writes the
  NVS-backed G54 offsets (`tmp/grblhal_gcode.c` line 4511,
  `settings_write_coord_data`), so a jog + `G10 L20 P1 X0 Y0` zero
  survives reset and power-down. It is **not** durable against
  registration: `G65 P113` -> `P100 Q0` rewrites G54 X/Y from the centre
  centroid plus `#<sensor_to_pen_x/y>` (0.0 / -29.4892) and
  `#<axis_center_correction_x/y>` (1.25 / 0.0), and rewrites G54 A.
  A correction meant to survive every registration belongs in those P100
  constants, not in G10.
- Next: plot the sheet, measure the intervals and the square with a steel
  rule; if an axis reads uniformly long or short, correct its steps/mm by
  the measured ratio and re-run the centre test. If the rulers measure
  true, scale is excluded and the residual belongs to the rotation-centre
  term.
- Evidence: `WSW-20261013-015`; `tools/make_xy_scale_check.py`.

<a id="elog-20261013-center-test"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - Rotation-centre offset: the last mechanism standing

- Operator: "we can rule out pen seating. it is pushed up against an inner
  cylinder of the pen carriage equally for all pens." - the carriage nests
  every pen identically, removing the seating confound from the two-pen
  results.
- The slow-replay overlay (blue = bed copy at 1/4 feeds, black = parked)
  still showed ~1.7 mm median divergence with a two-level pattern between
  the two strokes - i.e. rate did not change it. With seating, ratio,
  deadband, reversal loss, arc gaps, rotation and bed flatness all measured
  clean, the rotation-centre offset is the only mechanism that fits: a
  bed-turn plot mis-registered by C displaces marks by C - R(-theta)C -
  invisible at fixed theta, invisible to round trips, rate-independent, and
  different between strokes drawn ~600 deg apart in bed angle (max ~1.7|C|).
- Built `tools/make_a_center_test.py` + `samples/gcode/a-center-test.gcode`:
  one paper point ticked at 8 bed angles (45 deg steps, paper-aligned ticks)
  plus a 4-tick single-angle control. Coincident ticks = centre correct;
  spread ring = |C|, with opposite ticks exactly 2|C| apart and the pattern
  centre giving C's direction.
- **Operator measurement (2026-10-13):** after the current registration the
  pen commanded to X0/Y0 lands **2.46 mm off the centre of the bed circle**
  (2.0 mm east, 1.44 mm north correction). A 2.46 mm centre offset predicts
  ~1.2 mm of drift across a 30-degree bed-angle sweep - matching the measured
  1-1.5 mm heraldic outline errors - while being invisible to every
  wide-span-free diagnostic (soak +/-2 deg sees only 0.09 mm; the ratio test
  drew at one angle). Procedure agreed: jog the pen to the bed-circle centre
  using the 2.0/1.44 mm deltas, `G10 L20 P1 X0 Y0` to set the work zero
  there, then re-run the centre test to collapse the tick ring, then re-plot
  the heraldic in normal mode. A-index untouched.
- **Centre-test bench result (2026-10-14, photo PXL_20261014_001843798):**
  the four-pass control is a single clean line; the eight-angle group is a
  thick striated bundle displaced up-and-right of the control - the same
  offset and direction as the operator's 2.46 mm measurement. Two
  independent methods now agree: the registered origin is off the rotation
  centre. Apply the correction (jog +2.0 E / +1.44 N, `G10 L20 P1 X0 Y0`)
  and verify by collapsing the bundle.
- If confirmed: fix = G54 origin correction by -C (registration only, no
  rewiring; the A axis keeps its full role), and it would retro-explain the
  heraldic outline defects globally.
- Evidence: `WSW-20261013-014`.

<a id="elog-20261013-ratio-deadband-result"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - Ratio/deadband test result: calibration confirmed, direction-independent - hypothesis refuted

- Operator ran `a-ratio-deadband-test.gcode`; photo measured at ~12.85 px/mm.
  All five tick groups are single marks: 4.40 / 4.52 / 4.47 / 4.63 / 4.68 mm
  long - a 4 mm tick plus the pen width.
- A wrong ratio (12.000 vs the calibrated 12.03324) would stretch each
  turn group to ~6.4 mm; a deadband/hysteresis family would stretch them
  proportionally. Neither is present. So: one commanded revolution
  (A += 4332) is exactly one physical revolution at all four quadrants; the
  calibration is right and constant - the +0.28 % over the 720T/60T tooth
  count is a stable belt ride-height offset (~0.6 mm), and constant offsets
  fold into calibration. Directional deadband < ~0.08 bed deg,
  hysteresis < ~0.06 bed deg.
- Hypothesis status: refuted (in its wrong-calibration and
  direction-dependent forms). Measured-and-cleared list now: ratio +
  direction dependence (this test), cumulative reversal loss (soak),
  rate-dependent arc gaps, continuous rotation, bed static flatness.
  Remaining untested: the real program's streamed traffic - 87 blocks at
  ~10 Hz with junction acceleration demands up to 240,000 motor deg/s^2,
  40x the configured limit - which no smooth test can emulate.
- Next: the slow-replay overlay (`headback-test-bed-slow.gcode` at 1/4 feed
  versus `headback-test-parked.gcode`, two pens). If the slow copy lands on
  the parked copy, the smear is rate-driven and the fix lives in the feed
  schedule, with the A axis unchanged in role.
- Evidence: `WSW-20261013-013`.

<a id="elog-20261013-ratio-deadband-test"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - Ratio hypothesis: the 720T/60T tooth count is 12.000, the calibrated ratio is 12.03324

- Operator: "my intuition is telling me that the 12:1 ratio has something to
  do with this problem ... the bed has 720 teeth" (motor pulley is a 60T
  GT2). Tooth count says exactly 12.000; the machine's calibrated effective
  ratio is 12.03324 (+0.28 %).
- Arithmetic: if the calibration is wrong, one commanded revolution
  (A += 4332 motor deg) lands 1.0 bed degree off = 1.75 mm at r=100, and any
  direction-dependent belt seating adds an angular step at every tension
  flip. **Blind spot found in the earlier reversal diagnostic:** its soak
  ticks were both approached from the same direction, so a directional
  deadband cancels - which is why it read clean. The apparent ~1 px extra
  width on the slow arc pairs is consistent with a ~0.1 deg deadband, but
  ink-width confounding makes that inconclusive.
- Built `tools/make_a_ratio_deadband_test.py` +
  `samples/gcode/a-ratio-deadband-test.gcode`: (A) at r=100, four quadrants,
  tick / A+=4332 at F12000 / tick / A-=4332 / tick - reads the effective
  ratio per quadrant and hysteresis; (B) at r=70, ticks arriving at A=0 from
  + and from -, twice each - reads the reverse deadband.
- Readings planned: ticks coincide = calibrated ratio confirmed; ~1.75 mm
  per-turn offset at r=100 = true ratio is 12.000 (one-line converter fix,
  and would explain residual ~0.5 deg wrap-scale errors); tick1 != tick2 or
  + vs - family offset = direction-dependent belt seating (mechanical).
- Evidence: `WSW-20261013-013`.

<a id="elog-20261013-pencil-sweep-vs-runout"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - Pencil sweep shows a static plus/minus 1 mm bed map; the open question is height vs bed ANGLE

- Operator: mechanical pencil in the carriage, toolhead run across the bed:
  the pencil-to-bed gap stays within roughly +/- 1 mm over the whole map.
- Context recorded so this number is not over-read: the bed-fixed full plot
  (one bed angle) is flawless with this same bed, and the toolhead's contact
  seek per stroke absorbs static height variation - so the +/- 1 mm MAP is
  not the smear source. The untested state is **height as a function of bed
  angle** (rotational runout): the fixed plot holds one angle, the reversal
  diagnostic turns only +/-5 deg, real plots sweep the full circle.
- Next measurement (30 s manual or quantitative): keep the pencil at one
  point, rotate the bed in 45-90 deg steps through a full turn (A += 1083
  motor deg per 90 deg bed; a full turn is A += 4332), and watch/gauge the
  gap at each step. Or run `bed_mesh_probe.py --mode polar --radii 60
  --angles 24 --probes-per-point 3` for the quantitative ring.

<a id="elog-20261013-reversal-diag-result"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - A-reversal diagnostic result: the drivetrain is clean - runout becomes the prime suspect

- Operator ran `a-reversal-diagnostic.gcode`; all seven stations drew. Photo
  measured (~11.1 px/mm): single-pass line width 5.6-6.1 px at the fastest
  stations; the slow stations are ~1 px wider (ink flow - opposite of what a
  rate-dependent backlash gap would do). No separated out/back arc lines;
  per-reversal bed error bound ~0.1 mm at the rim.
- Soak ticks after 60 pen-up + 40 pen-down reversals coincide within <1 px
  (~0.09 mm at r=70) - cumulative loss < 0.08 bed degree over 100 reversals.
  **Backlash, lost steps and belt slip are ruled out as the smear source.**
- What remains different between the clean tests and the smeared plots: the
  bed angle. The fixed-bed plot (one angle, constant paper height) is
  flawless; the diagnostic turns only +/-5 deg; the real plots sweep the
  full circle. Prime suspect: **rotational runout - bed height varying with
  bed angle** (the operator's original hunch; static tilt was leveled, but
  runout is height-vs-angle and would modulate pen contact/drag throughout a
  turning plot).
- Next: ring scan of the bed surface vs angle with the existing toolhead
  probing (`bed_mesh_probe.py --mode polar --radii 60 --angles 24
  --probes-per-point 3`), or a dial indicator on the rim while hand-rotating;
  send the CSV/photo and the height-vs-angle curve decides.
- Note: the earlier two-pen overlay's "0.52 deg rotation" is now discounted
  as a mask/pen-seating artifact - today's direct measurements are tighter
  and clean.

<a id="elog-20261013-a-reversal-diagnostic"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - A-reversal diagnostic: separating play, lost steps, wind-up and drag

- Operator redirect: "i still want to use the A motor ... i need to find why
  the A motor is doing this" - the parking/Fixed workarounds are not the
  goal; root-cause the reversal error.
- Built `tools/make_a_reversal_diagnostic.py` +
  `samples/gcode/a-reversal-diagnostic.gcode`: out/back arc pairs at
  r=60 mm at 3000/6000/12000 motor deg/min (gap = lost motion per reversal;
  rate-dependent gap = elastic/driver, flat gap = mechanical play), the same
  at r=85 (radius scaling vs rim slop), a pen-up tick/30x +/-2 deg soak/tick
  (cumulative loss = lost steps or slip), and a pen-down soak (drag torque).
  Header instructs marking sharpie witnesses on the 60T pinion/motor face
  and bed rim/frame - which witness moves localises the fault.
- Self-check: 128 A moves, 120 reversals, A within 0..60.2 motor deg;
  standard preamble/pen/postamble.
- Follow-up: the first sample shipped with an unterminated header comment
  (a two-line note split mid-parenthesis) and ioSender refused it on load.
  The generator now paren-balance-checks every emitted line - which
  immediately caught a second instance during the fix - and the committed
  sample carries the corrected header. The repo file was locked by the open
  sender at the time, so the fixed blob went in via the git index; the
  working copy is regenerated once the sender releases it.
- Bench run pending; it is a few minutes and needs only the pen and a
  ruler/loupe (flat photo works too).
- Evidence: `WSW-20261013-012`.

<a id="elog-20261013-bedfixed-verdict"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - Verdict: the bed-fixed print is flawless - the outline defect is the A axis reversing

- Operator: "omfg the print looks flawless" - the full heraldic drawn with
  Theta mode `Fixed` (bed never turns, `heraldic-bedfixed.gcode`) came out
  clean all around, while every bed-turning print of the same geometry smears
  the outline. Same scale, feed, pen, paper and conversion.
- This confirms the two-pen A/B (`WSW-20261013-009`) at full-plot scale and
  convicts the bed motion - specifically its **reversing** behaviour, since
  smooth rotation was already proven clean (r=100 mark test at F30000 draws
  perfect circles). X/Y gantry, pen, artwork and conversion are exonerated.
- Also recorded: the 2.5 mm reversal-parking rule (`WSW-20261013-010`) only
  parked 12 of the 83 outer-outline moves in the defect zone at the
  operator's 350 settings (reversal spacing there ~3.6 mm), which is why the
  partial rule did not fix the plot.
- Consequences and next steps: **Fixed mode (Theta mode = Fixed) is a usable
  quality mode today.** The cure for normal mode is the A drivetrain
  reverse-end - 60T/720T pulley grub screws, belt tension, bed hub bolts,
  coupling, driver current - verified by re-plotting the two-pen headback
  pair (the two colours must coincide once the reverse play is gone). If
  preferred software-side, widen the park rule to ~4.5 mm; parked accuracy
  itself is already proven.
- Evidence: `WSW-20261013-011`; `samples/gcode/heraldic-bedfixed.gcode`.

<a id="elog-20261013-bedfixed-diagnostic"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - Bed-fixed full-plot diagnostic for the "outline all around" report

- Operator: "it didnt work ... the problem is the outline all around the
  lion" (the 22:32 photo is the heraldic plotted on top of the earlier A/B
  test sheet; the red/blue remnant at the mouth is that old test).
- Measured the photo with the new per-region pipeline: fit p90 is 1.35 mm on
  this shot (rougher registration than the 21:08 photo), local deviations
  concentrate at the zigzag fur/claw clusters all around (p90 1.0-1.6 mm per
  region, worst ~3 mm), consistent with the report. Also found the 2.5 mm
  reversal rule only parked 12 of the 83 outer-line moves in the head-back
  box at the operator's 350 mm/min settings, and the defect cluster's
  reversal pair is ~3.6 mm apart - between the rule's threshold and the next
  step, so the partial rule never covered it.
- Decisive artifact instead of more blind tuning:
  `samples/gcode/heraldic-bedfixed.gcode` - the full heraldic with Theta mode
  `Fixed` (A constant 0 for all 6242 draw moves, max radius 112.8 mm inside
  the reach, geometry identical). Print on a fresh sheet: clean everywhere
  convicts the bed rotation; still wobbly exonerates it and moves the search
  to X/Y and the pen (existing `y-repeatability-test.gcode` for the gantry).
- Evidence: `WSW-20261013-011`; `samples/gcode/heraldic-bedfixed.gcode`.

<a id="elog-20261013-reversal-parking"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - Bed reversals are parked on zigzag stretches

- Request: "im relying on the a axis to help make smooth round curves, is
  your change going to kill that?" - then "ok go".
- Change: new `theta_reversal_park_mm` setting (default 2.5 mm) plus a
  two-pass r-theta planner. `_reversal_park_mask()` marks every segment
  between bed-direction reversals closer than the setting; those segments
  run the existing parked plan (bed still, gantry X/Y). Smooth curves never
  reverse, so they keep the bed and plan exactly as before; artwork is
  unchanged because both strategies trace the same bed-frame points.
- Verification: 410 tests pass (7 new - mask logic, smooth-circle
  no-parking, the real 322-point head-area run parks with constant theta
  across holds, validator rejects out-of-range). Regenerated
  `samples/gcode/heraldic-revpark.gcode` (operator's settings, manual 0.5
  scale): geometry identical to their file except 9 near-centre points, and
  420 mm of the 4298 mm path (9.8%) parks - concentrated on fur/claw/scallop
  zigzags, 24 parked moves on the head-back stretch.
- Operator answer on smooth curves: the rule keys off reversal density, so
  every smooth arc keeps the bed; on this drawing the parked share is 9.8%
  of the path, dominated by the tiny scallop features.
- Bench plot of the regenerated file pending.
- Evidence: `WSW-20261013-010`; `software/tests/test_reversal_parking.py`.

<a id="elog-20261013-headback-ab-result"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - A/B overlay result: the bed-turning copy is the defective one

- The operator ran the split pair on one sheet with two Tombow pens (one
  colour per file, second print over the first) and sent the flat photo.
- Measurement (cyan vs magenta ink clouds in the photo, registration-free
  nearest-pixel): the two copies differ by **0.73 mm median / 1.14 p90 /
  1.41 mm max**. A best rigid fit (rotation -0.52 deg + 0.29 mm translation)
  removes only part of it - the residual is **0.50 mm median / 0.84 p90 /
  1.11 mm max**, i.e. genuine local shape difference along the scallop. The
  copy that coincides with the commanded geometry does so to **median
  0.07 mm** (fit score 0.10 px).
- Reading: the parked draw is exact; the bed-motion copy carries a net
  ~0.5 deg bed-angle error (roughly 6 motor degrees through the 21
  reversals) plus local reversal smearing. The A-axis reversal behaviour is
  confirmed as the source of the back-of-head outline defect. Feed rate was
  already shown not to be the lever.
- Next: converter strategy change - prefer the parked (gantry-only)
  strategy on stretches whose A-reversal density exceeds a threshold - so
  real plots stop drawing such stretches with a reversing bed. Mechanical
  cross-check meanwhile: A drivetrain preload (belt tension, pulley grub
  screws, 12:1 coupling).
- Evidence: `WSW-20261013-009`; photo PXL_20261013_215201549;
  `tmp/heraldic_diag/ab_rigid_fit.py`, `ab_rectified.png`.

<a id="elog-20261013-headback-parked-test"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - Bed-parked A/B test built for the back-of-head stretch

- Request: "ok do it" - build the promised test that draws the back-of-head
  scallop twice, once as printed and once with the bed parked, to prove the
  A-reversal-lag hypothesis.
- Change: `tools/make_headback_parked_test.py` extracts the two pen-down runs
  covering the stretch (inner line + outer scalloped line, with the pen-up
  travel between) from the heraldic program and writes
  `samples/gcode/headback-parked-test.gcode`: copy 1 replays the original A
  trajectory (21 direction reversals) at a translated paper position; copy 2
  draws the identical bed-frame points with A frozen, in pure X/Y.
- Self-check: four pen-down runs in the output; every reconstructed bed point
  of all four matches the source geometry to 0.0001 mm; copy 1 carries 21 A
  reversals, copy 2's A range is 0.000 deg; estimated drawing time 2.1 min
  (copy 1) + 0.6 min (copy 2).
- Follow-up same day ("wait i thought this was 2 separate gcode files"):
  `--split` now writes `headback-test-bed.gcode` and
  `headback-test-parked.gcode`, which draw the identical shape at the SAME
  spot for a two-pen overlay - run one per colour on the same sheet; the
  divergence between the colours is the kinematic error. Each split file
  self-checks to 0.0001 mm shape error; the bed file carries the 21
  reversals, the parked file an A range of 0.000 deg.
- Bench verification PENDING: plot on a fresh sheet. If copy 2 holds the
  2.5-2.8 mm band while copy 1 pinches toward the inner line, the A
  reversals are the cause and the converter fix is to prefer the parked
  strategy above a reversal-density threshold.
- Evidence: `WSW-20261013-009`; `tools/make_headback_parked_test.py`.

<a id="elog-20261013-head-back-reversal-lag"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - Back of the head: the printed outline really does collapse - reversal lag on the scalloped edge

- Operator: "look at the outline at the back of the lion's head... that
  whole backside has the inconsistent outline" - after the 350 mm/min print,
  on the flat photo. This is a real, measured defect, not an impression.
- Flat-photo measurement (fit p50 0.26 mm): along bed x 14-34, y 44-74 the
  **outer stroke (33) has no ink at its commanded position** - median paper
  dip at the command is 6 grey levels and 80 % of stations show no line
  within +-0.4 mm - while the neighbouring **inner stroke (28) prints
  exactly on its command** in the same window. The nearest ink to the outer
  command sits ~1.4 mm toward the inner line, so the printed band pinches
  from the commanded 2.5-2.8 mm to roughly 1 mm over a ~30 mm stretch.
  Controls: left-arm stretch dip 116 grey (perfect); top of head 61
  (partial).
- Toolpath of that stretch (stroke 33, arc 1319-1359 mm): **16 A-axis
  direction reversals in 40 mm** (87 y_theta / 27 x_theta moves), planned
  F 350-8156 (median 2140) even in the 350 file. A per-stroke rotation fit
  rules out a global frame shift (median <0.4 deg for every stroke), and a
  centre-offset/ratio fit explains only 10 % of the deviation variance.
- Interpretation: A-axis reversal lag / wind-up smears the scalloped outline
  inward wherever the mane edge zigzags; smooth stretches are clean. The
  700 -> 350 speed cut only slowed these tiny moves ~30 % (the acceleration
  cap dominates at 700), which is why the defect survived it.
- Next experiments agreed: (1) dedicated test drawing the same scallop with
  the bed parked (gantry-only) versus normal - proves the A reversals are
  the cause; (2) optional re-plot at tangential ~200 for a stronger rate
  cut. If confirmed, the converter fix is to prefer the parked strategy
  above a reversal-density threshold.
- Evidence: `tmp/heraldic_diag/head_strokes.png` (red = inner stroke on ink,
  blue = outer stroke on blank paper), `head_rectified_grid.png`,
  `head_back_error.py`, `step_loss_check.py`, `center_offset_fit.py`; no
  code change.

<a id="elog-20261013-flat-photo-gap-check"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - Flat photo of the 350 mm/min print: geometry holds to ~0.3 mm; per-rail gap still unprovable

- The operator re-printed the heraldic at 350 mm/min tangential and sent a
  flat (top-down) photo (PXL_20261013_210837703).
- Fit quality: with a fixed detector the global similarity fit reaches
  p50 2.0 px / mean 3.2 px at 7.73 px/mm -> **0.26 mm / 0.41 mm**. Central
  (r < 60 mm) median 0.30 mm; peripheral median 0.25 mm, p90 0.89/1.07 mm.
  The print tracks the commanded geometry; no multi-millimetre distortion.
- Detector lessons (for future photo work): the pen lines in this photo are
  warm-toned (r - b up to +18), so the blue-tape rejection must test `b - r`
  rather than `r - b`, otherwise half the drawing is deleted; a local
  z-score threshold fails in dense line areas because the lines themselves
  inflate the local sigma; and the reconstructed bed frame is mirrored
  relative to the paper, so the correct photo fit needs the mirror term.
- Per-rail gap measurement on the paws remains ambiguous: local scans
  disagree (+- 0.5..1.5 mm swings) in the paws AND in the tail control, so
  the swings are line-pairing ambiguity in a drawing whose lines run 1-3 mm
  apart, not machine evidence. Next step agreed: an on-paper caliper check
  of the wide band (commanded 2.5-2.8 mm mid-stroke; claw leaves 1.0-2.3 mm
  tapering to zero).
- Evidence: `tmp/heraldic_diag/fit_flat.npy`, `photo_overlay_flat.png`,
  `paw_montage_flat.png`, `ink_flat.py`; no code change in this event.

<a id="elog-20261013-paw-gap-check"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - Paw double-line gap: the command is constant; the photo check is inconclusive

- Request: "in paw regions png that is that consistent gap that SHOULD be
  happening but the print does not look that way."
- Commanded geometry, measured station by station on the regenerated file:
  every paw band stroke holds a ~2.3-2.8 mm rail gap mid-stroke and narrows
  only at the drawn folds/tips (claw leaves run 1.0-2.3 mm and taper to
  zero). The operator's reading of the map is correct: the wide band gap is
  constant in the file.
- Print side, three attempts on the 2026-10-13 hand-held photo (global-fit
  rails, wide perpendicular scans, per-station local rigid match): the local
  match reaches 2.5-6 px residual, but the measured printed-minus-commanded
  gap scatters +/-0.9 mm both in the paws and in a tail control window, and
  stations near folds are hyper-sensitive to along-stroke registration
  error. This photo cannot certify sub-millimetre gap error; the earlier
  "pinch points are artwork" statement stands only for the fold/tip
  locations that were visually verified.
- Unlock options proposed to the operator: (1) a flat photo (phone parallel
  to the bed) so a homography fit can map every rail to ~0.1-0.2 mm; or
  (2) a controlled double-line test pattern drawn at the paw radius and
  measured on paper with calipers. If a real deviation is confirmed, the
  leading suspect is the x_theta/y_theta strategy switches mid-band (their
      count runs 3-7 per 40 mm of arc on the paw strokes).
- Evidence: `tmp/heraldic_diag/paw_width.py`, `stations_scan.py`,
  `paw_gap_local2.py`, `crop_s8_pinch.png`; no code change in this event.

<a id="elog-20261013-heraldic-replot-paw-profile"></a>
### 🟨 2026-10-13 - HARDWARE/MEASURED - Heraldic re-plot: paws are not rate-limited; the cap now lives at the bed center

- Request: "i think it helped in spots, but look particularly at the all
  four paws. it's obvious that the outline is not staying a constant
  distance. what happens if i further drop the feedrate?"
- Profiled the regenerated program the operator ran (tolerance 0.05 mm, A
  limits 30000/6000; 6224 pen-down moves, 4.3 m of bed arc). The four paw
  regions sit at radius 30-80 mm and demand at most ~13-17 motor deg of bed
  rotation per mm of pen travel, so no paw move is rate-capped: 0 % of paw
  arc runs below 350 mm/min, 2-8 % per paw below 500, and the median tracks
  the commanded ~700.
- The only capped arc left is where the path crosses the bed rotation
  center: 16.3 % of the r < 25 mm arc cannot hold 700 mm/min, 8.0 % cannot
  hold 500, and 0.9 % still cannot hold 350 (worst move 137 deg/mm).
- Speed uniformity: consecutive emitted moves step F by ~15 % median /
  ~150 % p95; A reverses direction about twice per 10 mm of paw arc
  (backlash exposure).
- Photo check: a fresh similarity fit of the new photo to the commanded
  path aligns to about a line width; the paw pinch points coincide with the
  artwork's own tapered stroke widths (thick limb, thin fur, pointed claw
  tips), so part of the perceived "non-constant gap" is the source art, not
  the machine. Sub-line-width wobble cannot be separated from photo
  registration error with this method.
- Prediction for the operator: dropping to ~350 mm/min clears ~94 % of the
  remaining capping and roughly halves inertial/wind-up error, but cannot
  remove backlash or artwork width variation; below ~300 mm/min stick-slip
  risk rises again.
- Evidence: `tmp/heraldic_diag/paw_profile2.py`, `paw_gap.py`,
  `paw_speed.py`, `refit_newphoto.py`, `photo_overlay_1013.png`; no code
  change in this event.

<a id="elog-20261013-a-limits-30000"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - A limits raised to 30000/6000

- Request: "for 1, what do i need to increase this to for it to be within the
  demand" - then "so i set it to 30000 and 6000".
- Mathematics: the outer silhouette's tight stretches demand ~42 motor deg of
  bed rotation per mm of pen travel; at the 700 mm/min tangential target that
  is ~29,400 motor deg/min, twice the old 15,000 cap - exactly the pieces
  reported wobbly (tail bend, run to the butt, leg).
- Change: converter `ThetaControllerLimits` 15000/3000 -> 30000/6000 to match
  the controller's new `$113`; `a-repeatability-test.gcode` regenerated at
  F30000 (8.7 s/rev, 69.3 s plotted rotation); preamble test updated.
- Verification: 40 tests pass; hardware mark test at F30000 is PENDING and is
  the acceptance gate - fall back to 20000/6000 if the ticks do not coincide.
- **Mark test result (2026-10-13): partial pass.** r=100 mm station drew a
  perfect circle at F30000 (two revolutions out and back, pen down). r=160 not
  run - only 8.5 x 11 in paper on hand (needs ~12.6 in). The step-loss risk is
  radius-independent for the bed load, so r=100 is the primary gate; re-run
  the full program on a larger sheet for the r=160 confirmation.
- Evidence: `WSW-20261013-008`; `software/converter_core/settings.py`.

<a id="elog-20261013-effective-pitch-readout"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/IMPLEMENTED - Effective pitch readout; Auto stops touching Dot pitch

- Request: "the pitch that gets recommended doesnt seem right based on
  whichever pen width i choose"; then "make the changes".
- Cause: at the 280 % default artwork scale the Match pen value is
  pen/2.8 in field units (correct in effective terms, baffling in the field),
  and Auto re-applied that value after any manual spacing choice.
- Change: Dot pitch row shows "= X.XX mm on paper (touching/slight
  gap/separated rows/wide gaps)" live from pitch x scale vs pen width; Auto
  leaves Dot pitch alone and reports the suggestion in its status message.
- Verification: py_compile clean; 88 tests pass; the Auto test now asserts the
  pitch is untouched.
- Evidence: `WSW-20261013-007`; `software/generator_tabs/cmyk_tab.py`.

<a id="elog-20261013-tab-settings-reach-preview"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/IMPLEMENTED - Tab overrides reach the preview

- Request: "the pen width preview doesnt show the actual width that i set.
  this is also affecting the preview."
- Cause: the preview used `settings_for_source(tab)` only, which applies the
  generic generator overrides; the CMYK tab's Pen width / Path tolerance were
  applied later, on the save path alone. The ink simulation therefore drew the
  Geometry group's pen stroke, not the tab's field.
- Change: `settings_for_source` calls an optional `apply_tab_settings` hook;
  the CMYK tab uses it for `pen_diameter_mm` and `tolerance`, so preview,
  analysis and saved files share one settings object.
- Verification: py_compile clean; 88 tests pass; bench check is toggling Ink
  simulation and changing Pen width to see the stroke width change.
- Evidence: `WSW-20261013-006`; `software/qt_svg_to_gcode.pyw`;
  `software/generator_tabs/cmyk_tab.py`.

<a id="elog-20261013-save-routes-to-active-tool"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/IMPLEMENTED - Ctrl+S saves the active tool

- Request: "i thought we were building 4 gcodes?" - after Ctrl+S on the CMYK
  tab produced one combined IMG_0514.gcode instead of the four layer files.
- Cause: File > Save G-code was bound straight to `convert()`, which resolves
  the active tab's combined artwork and writes a single program; the four-file
  save only existed on the tab's own button.
- Change: `save_active_tool()` delegates to the active tab's `save_all` when
  it has one (CMYK does) and otherwise runs `convert()` unchanged.
- Verification: py_compile clean; 88 tests pass (test_generator_tabs,
  test_cmyk_tab); bench check is Ctrl+S on the CMYK tab.
- Evidence: `WSW-20261013-005`; `software/qt_svg_to_gcode.pyw`.

<a id="elog-20261013-cmyk-path-tolerance"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK tab gets a Path tolerance field

- Request: "but right now those values default to .25 when i go to cmyk" -
  the CMYK tab inherited the main Geometry Tolerance, which resets to the
  0.25 default every launch (settings are not persisted), so CMYK sets were
  always emitted at 0.25 regardless of the main tab's value.
- Change: the Screen group gains Path tolerance (default 0.15 mm, 0.05-1.0);
  `_effective_settings()` overrides `tolerance` for this tab's analyze and
  preview paths and is part of the preview cache key.
- Verification: py_compile clean; 88 tests pass (test_cmyk_tab,
  test_generator_tabs); bench check is regenerating one layer and confirming
  the preamble prints tolerance 0.15.
- Evidence: `WSW-20261013-004`; `software/generator_tabs/cmyk_tab.py`.

<a id="elog-20261013-gcode-destination-folder"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/IMPLEMENTED - G-code destination is a folder

- Request: "set gcode destination isnt letting me choose a folder".
- Cause: File > Set G-code Destination opened a save-a-*file* dialog, and the
  CMYK tab ignored the result (`export_program_set(..., base_path=None)`) and
  prompted for a file name on every save.
- Change: the command now uses `getExistingDirectory` and records
  `self.gcode_dir`; multi-layer exports derive `<folder>/<default_base>` with
  no per-save dialog. Single-file Ctrl+S keeps writing the field path
  (derived as `<folder>/<stem>.gcode`).
- Verification: `py_compile` clean; 88 unit tests pass across
  `test_generator_tabs` and `test_cmyk_tab`; UI walk-through pending app
  restart.
- Evidence: `WSW-20261013-003`; `software/qt_svg_to_gcode.pyw`.

<a id="elog-20261013-reach-radius-180-cmyk-preflight"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/HARDWARE - Reach radius 180, CMYK preflight

- Request: "is this issue fixed in converter?" - after a mid-plot Alarm 2 on
  the CMYK yellow layer forced a manual resume.
- Cause: the 185 mm reach default came from the 2026-09-29 registration
  (+Y reach 185.270). The live registration (machine -231.214, -193.629) gives
  +Y reach 183.629, so the auto-fitted layers sat 0.35-1.37 mm past the soft
  limit; the alarm targets the block ahead, so the machine stops looking mid-bed.
- Change: default `machine_reach_radius_mm` 185 -> 180 with both registrations
  recorded; new `tools/check_cmyk_set.py` preflights every layer file's machine
  bbox against the travel window from the live `--g54`.
- Verification: preflight fails black/magenta/yellow by ~1.37 mm and cyan by
  0.35 mm with tonight's G54; the generated resume file
  (`IMG_0514-cmyk-yellow_resume.gcode`, clipped at work Y 183.13) passes both
  the preflight and the motion guards.
- Evidence: `WSW-20261013-002`; `software/converter_core/settings.py`;
  `tools/check_cmyk_set.py`.

<a id="elog-20261013-cmyk-pen-width-6mm"></a>
### 🟨 2026-10-13 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK Pen width cap raised to 6 mm

- Request: "my pen diameter only goes up to 1.2, but i need to check that
  limitation against the tombow dual water based pen tips."
- Change: the CMYK tab's Pen width spinner range 0.1-1.2 -> 0.1-6.0 mm; the
  downstream model already clamped to 0.1-8.0, so only the control rejected the
  real tool width (Tombow fine nib ~0.8 mm, brush tip several mm at pressure).
- Verification: source inspection; no test asserts the spinner maximum. Bench
  check is the next brush-pen plot.
- Evidence: `WSW-20261013-001`; `software/generator_tabs/cmyk_tab.py`.

<a id="elog-20261013-m5-clearance-90ms"></a>
### 🟨 2026-10-13 - RP23CNC-SOFTWARE/IMPLEMENTED - M5 pen clearance raised to 90 ms

- Request: "i need the pen to lift slightly higher for m5".
- Change: `PEN_CLEAR_EXTRA_LIFT_MS` 70 -> 90 ms of full-drive UP after the
  force-release point (about 1.2 -> 1.55 mm at the measured 1.75 mm/100 ms
  drive rate). Single constant in `toolhead_config.h`; M3 warm-seek learning
  and the 100-pulse contact budget absorb the larger gap.
- Verification: source inspection; bench re-check pending per ADR-004 (release
  verification, first-try contact acquisition, no drag marks in pen-up travel).
- Evidence: `RPSW-20261013-001`;
  `firmware/pen_pressure/pro_micro_rp2350_toolhead/toolhead_config.h`.

<a id="elog-20261011-bed-mesh-probe"></a>
### 🟨 2026-10-11 - RP23CNC-SOFTWARE/IMPLEMENTED - Bed mesh probe from the toolhead M3 seek

- Request: "some kind of bed leveling like klipper has ... m3 time and pen
  pressure to dictate how the image of the round bed looks"; a service-UART
  reflash is acceptable, rewiring is not.
- Change: the toolhead's M3 contact seek now exports the travel it used
  (`last_seek_travel` in the snapshot/stream telemetry; weighted coarse/fine
  fine-pulse units), and `tools/bed_mesh_probe.py` drives the RP23NC plus the
  toolhead to run a polar or XY mesh, one M3 per point, writing the CSV that
  `tools/bed_tilt_map.py` renders as the Klipper-style map and screw report.
- Verification: `--simulate` end-to-end reproduced a synthetic 0.277 mm/100 mm
  tilt and produced the mount report; integer-EMA differencing was measured to
  quantize travel by up to ~0.3 mm, which is why the firmware export exists.
  Firmware is not compiled or flashed in this session; bench flash and shim
  calibration are the next actions.
- Correction the same day: the M5 clearance is relative to the last contact, so
  a warm M3 re-traverses a fixed gap and measures nothing about the bed. The
  probe must retract to the GP2 switch first (`M65 P0`, wait `lift_home`, `M64
  P0`, then `M3`), and the firmware now accumulates every seek pulse in
  fine-pulse equivalents so the cold-seek travel is linear in millimetres. One
  more flash of the same sketch is required.
- Second correction: the GP28/Aux0 arm line is dual-purpose (magnetic
  registration handshake vs end-of-print retract) and does nothing when the
  magnetic subsystem is faulted - the first bench probe died on exactly that
  (`mag=FAULT`, no retract). Added a dedicated toolhead service command `h`
  (full retract to GP2) that sets the retract-request flag directly; the probe
  tool uses `h` by default, `--retract-via-arm` restores M65 P0.
- Third correction: a seek can stop early on a force-noise spike and finish the
  approach with downward hold-correction pulses, which the per-seek export
  missed (one of five probes read 37 units instead of ~55). Added
  `probe_travel` (total travel since the retract, corrections included), and
  the host tool prefers it; median-of-repeats remains the fallback.
- Fourth correction (operator review): the conditioning pass re-ran the coarse
  cycle instead of a real two-touch probe. Added the `k` two-stage probe:
  coarse seek, eight 5 ms up-pulses of pen-up, then a fine-only measurement
  seek; `probe_travel` is net travel from GP2 so back-off cancels exactly.
- Operator follow-ups the same evening: a second fine touch per probe as a
  repeatability check (`PROBE_FINE_TOUCHES = 2`, host prints each fine seek's
  travel), a 10 x 10 grid option spanning +-150 mm with points beyond the
  180 mm reach skipped, and explicit `+X`/`+Y` direction markers on every map
  panel plus a Klipper-style gridded 3-D surface in `bed_tilt_map.py`.
- Next action: flash the toolhead, confirm `last_seek_travel` in `p`, calibrate
  `--mm-per-pulse` with a 0.5 mm shim, run the first polar mesh, and tram the
  four rail-end adjusters against it.
- Evidence: `RPSW-20261011-001`; `tools/bed_mesh_probe.py`;
  `firmware/pen_pressure/pro_micro_rp2350_toolhead/`.

<a id="elog-20261011-bed-gap-map-and-tilt-report"></a>
### 🟨 2026-10-11 - HARDWARE/IMPLEMENTED - Bed gap map and Klipper-style tilt report

- Request: "i need a 3d visual of the tilt map much like screws tilt
  calibration in klipper" - with a measure, adjust the mechanical tilt,
  re-scan loop, and no rewiring.
- Change: added `tools/make_bed_gap_maps.py` (pen-up grid and bed-rotation
  measurement programs, M0 and dwell variants) and `tools/bed_tilt_map.py`
  (CSV template, plane/bowl fit, per-mount shim report in mm and screw turns,
  3D surface + top-down + residual + ring-profile PNG).
- Context: the heraldic imprecision investigation verified the commanded path
  against the source SVG (mean 0.14 mm) and left an XY-dependent gap between
  the carriage reference and the bed surface as the leading mechanism, since
  feed, tolerance, tangential speed, and the 24 V Y/A rails did not remove
  the defect.
- Verification: synthetic demo (0.45 mm tilt + 0.10 mm warp + 0.01 mm noise)
  recovered as 0.247 mm/100 mm at 26 deg, residual rms 0.070 mm, mount shims
  +0.220/-0.493/+0.273 mm; `docs_index.py --check` passes. No machine motion.
- Next action: measure the real bed (grid + rotation programs), enter the hub's
  mount points and screw pitch, shim, re-scan, and compare PNGs; escalate to
  warp/bearing runout if the post-plane residual stays above ~0.15 mm.
- Evidence: `HW-20261011-001`; `tools/bed_tilt_map.py`;
  `tools/make_bed_gap_maps.py`.

<a id="elog-20261008-cmyk-brightness-and-gcr-limits"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Brightness reaches 20 % and GCR tops out at 100 %

- Request: "i am only able to drop the brightness to 50 % and i cant get any
  lower. also, the gcr value seems to have made a huge difference setting it
  to 99 %. when i set it to 100 % it seems like it breaks though".
- Change: Brightness spinner 50-200 -> 20-200; Black (GCR) 0-150 -> 0-100;
  `rgb_to_cmyk_tone` clamps gcr to 0..1. Above 1.0 the grey component
  exceeded the lightest ink, driving C/M/Y negative before clipping.
- Verification: 403 tests pass (1 skipped); measured K/C means on the owner's
  photo at 95/99/100 % (K 0.421/0.438/0.443, C 0.166/0.129/0.119), no NaNs.
- Note: at 100 % cyan reaches zero on warm skin, so those areas are drawn by
  K, M and Y; density is better raised with brightness, contrast or gamma.
- Evidence: `WSW-20261008-018`.
- Category: windows-software, cmyk, controls, gcr, brightness.

<a id="elog-20261008-cmyk-rectilinear-pitch-easing"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Rectilinear pitch follows the inked tone and eases between rows

- Request: "why are there striations" - rows sit one pen width apart, so tone
  is carried by row spacing, and the spacing stepped wherever the whole-row
  average tone changed.
- Change: `_line_runs` advances the pitch from the mean tone of the samples
  the row actually inks (at or above the ink floor) and eases that tone
  half-way per row; the largest gap-to-gap jump on an edge fixture falls from
  a step to 1.10x.
- Verification: 403 tests pass (1 skipped); new edge-banding test asserts the
  jump stays under 1.25x.
- Rejected: strictly local (per-run) pitch - the rows are straight lines, so
  it would bend them or seam the page into strips.
- Risk: discrete rows still quantise tone; crosshatch at a fixed pitch
  remains the uniform-screen alternative.
- Evidence: `WSW-20261008-017`; `software/README.md`.
- Category: windows-software, cmyk, screening, rectilinear, banding.

<a id="elog-20261008-cmyk-auto-models-the-screen"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Auto renders the screen before it picks the tone

- Request: "do it" - wire the actual screen (pen width x effective pitch)
  into Auto, after the corrected preview showed the print arriving pale
  (owner: "i ran auto again").
- Cause: Auto aimed the *tone* at the photo, but the rectilinear screen inks
  only ~1/5 of a light tone at one-pen-width rows, so the plot was washed
  out; and the grid could not go below brightness 100 / gamma 1.0, i.e. it
  could not ask for more ink at all.
- Change: `auto_photo_settings(..., pen_width_mm, effective_pitch_mm)` from
  the tab renders each candidate through the screen (row pitch, light-tone
  stretch, ink floor, display inks) and scores the rendered luminance; the
  screen-aware grid adds brightness 60-160 and gamma 0.6-1.6.
- Result: portrait C 270 / B 100 / gamma 0.60 (was C 120 / B 100 / 1.0);
  wisteria C 240 / B 60 / gamma 1.0; a screen finer than the pen now gets a
  lighter chain automatically.
- Verification: 402 tests pass (1 skipped); new sparse-vs-fine screen test.
- Risk: much more ink on sparse screens - longer runs, more pooling; judge
  the first plot on paper.
- Evidence: `WSW-20261008-016`; `software/README.md`.
- Category: windows-software, cmyk, automation, screening, density.

<a id="elog-20261008-cmyk-preview-subpixel-ink"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - The ink simulation stopped multiplying ink it cannot draw

- Request: "auto was way off on gamma. cranking it up got me closer to where
  i could at least see facial features, but it's still not great" - the owner
  had to lift gamma 1.0 -> 2.2 on the portrait, which prints 0.638 mean paper
  luminance against the photo's 0.434.
- Cause: at fit-to-window zoom a simulated stroke is thinner than a screen
  pixel but was drawn one pixel wide at full ink, so every light and mid tone
  read about twice as dark as the plot; raising gamma was compensating for
  the preview, not for the print.
- Change: `GLPreview.sim_ink_strength()` = `clamp(pen width x px/mm, 0, 1)`
  (quantised to 1/64); the simulation's vertex colours fade toward white by
  the remainder, and `paintGL` rebuilds the cache when the strength moves.
  Zoomed in past one pixel per pen the strokes are full strength again.
- Verification: 401 tests pass (1 skipped, headless shader compile); a new
  test pins 0.25 strength for a 0.30 mm pen at 1 px/mm, the faded vertex
  colour, and 1.0 after zooming in.
- Risk: dark areas lose a little ink too, so a saturated region reads
  slightly light at fit zoom; zoom in for full-strength strokes.
- Evidence: `WSW-20261008-015`; `software/README.md`.
- Category: windows-software, cmyk, preview, ink-simulation, fidelity.

<a id="elog-20261008-cmyk-auto-matches-tone"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Auto matches the printed tone to the photo

- Request: "auto just looks so bad on skin tones" on the owner's portrait,
  where Auto returned S 125 / C 180 / B 140 / GCR 90 / gamma 1.0.
- Measurement: that chain prints at 0.511 mean paper luminance against the
  photo's 0.434 (the detail-only search had drifted a stop light, and skin
  is where that shows first). The wisteria photo already matched
  (0.518 / 0.513).
- Change: `auto_photo_settings` subtracts the printed tone error from the
  detail score, aiming at the photo's mean clamped to a 0.30-0.75 printable
  window, so very dark photos keep their legibility lift. The portrait now
  returns B 100 / C 120 (printed 0.432); the wisteria is unchanged.
- Verification: 400 tests pass (1 skipped, headless shader compile); a new
  test pins the tone match on a bright low-contrast field where the old
  search printed 0.044 light; the dark/bright test keeps the lift and loses
  only its gamma expectation (1.5 -> 1.4).
- Struggle: a pure colour fit is degenerate - the ink model adds contrast,
  so the best `|print - photo|` is always the lowest-ink corner.
- Risk: Auto fits the built-in display inks, not a loaded profile; skin
  still carries the muted-image saturation boost, so drop Saturation 10-15
  points if it reads too pink.
- Evidence: `WSW-20261008-014`; `software/README.md`.
- Category: windows-software, cmyk, automation, tone, portraits.

<a id="elog-20261008-cmyk-ink-profile-button-crash"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - The Ink profile button killed the app

- Request: "the ink profile... button crashes the app".
- Cause: `clicked` hands the slot its `checked` flag, and
  `load_ink_profile(self, path=None)` took it as the path - the file dialog
  was skipped and the loader read file descriptor 0 instead of a profile.
  Python 3.13 warns "bool is used as a file descriptor" - the last line of
  `software/qt_debug.log` - and the press took the app down.
- Fix: a dedicated `choose_ink_profile(_checked=False)` slot opens the picker
  and calls `load_ink_profile(path)`, which now raises `TypeError` for
  anything that is not a path.
- Verification: 399 tests pass (1 skipped, headless shader compile); a new
  test clicks the real button with a stubbed dialog and asserts the measured
  colours reach the simulation; `open(False, "r")` was checked under both
  `python` and `pythonw` and opens fd 0 rather than raising, so the
  wrong-path read (not a JSON fault) is the verified defect. The exact way
  the Qt process then went down could not be reproduced outside the app.
- Evidence: `WSW-20261008-013`.
- Category: windows-software, cmyk, preview, crash, ink-profile.

<a id="elog-20261008-cmyk-auto-matches-pen-pitch"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Auto (photo) also matches the pen pitch

- Request: "is dot pitch being adjusted during the auto button press?" -
  it was not; Auto only reported the effective pitch as text advice.
- Change: `pen_pitch_mm()` (`clamp(pen width / artwork scale, 0.1, 8.0)`)
  backs both **Match pen** and Auto, so pressing Auto leaves the screen at
  one pen width on paper; the Auto status line states the chosen pitch
  instead of an advisory that can no longer be off.
- Verification: 398 tests pass (1 skipped, headless shader compile); the
  Auto test now presses Auto at 150 % scale with the 0.30 mm pen and reads
  Dot pitch 0.20 mm; `docs_index.py --write` / `--check` pass.
- Risk: Auto overwrites a deliberately chosen Dot pitch - tune the pitch
  after Auto if a coarser or denser screen is wanted.
- Evidence: `WSW-20261008-012`; `software/README.md`.
- Category: windows-software, cmyk, screening, automation, pitch.

<a id="elog-20261008-cmyk-preview-chroma-and-pitch"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/MEASURED - Where the preview's flatness comes from, and the Dot pitch rule

- Request: the wisteria preview still read flatter than the photo with
  Auto's S 120 / C 180 / B 100 / GCR 85 / gamma 1.0 result, and the owner
  asked whether Dot pitch should be 0.1 or 0.2 mm with a 0.30 mm pen.
- Measurement (owner's photo, exact tone chain then the multiply ink
  model): mean luminance matches the photo (0.518 vs 0.512) but mean
  chroma stays ~18 % low (0.186 vs 0.227). GCR swept 40 -> 85 % left
  chroma at 0.186 while moving luminance 0.477 -> 0.513; saturation
  120 -> 140 % moved chroma 0.186 -> 0.208 in step with the source.
  Chroma is set by ink coverage per area, not by where the grey sits.
- Decision: Auto keeps its saturation formula; GCR stays a pen-time and
  ink-load knob, not a colour knob. The linear coverage model renders
  about 0.82 x the source chroma because half-tone coverage mixes with
  paper white; the measured calibration profile remains the exact-match
  step.
- Pitch rule: printed row pitch is Dot pitch x Artwork scale, so the
  darkest rows want roughly one pen width on paper - 0.1 mm at the 280 %
  default with the 0.30 mm pen, which is also what Match pen sets.
  0.2 mm there spreads the darkest rows to 0.56 mm (about half ink in
  the deepest tone, roughly twice as fast).
- Scale check: at the 280 % default with the 200 mm page the photo's
  radius is 328 mm against the 185 mm reach (117 mm before scaling), so
  the plot is a clipped middle crop and much of the ink falls off an
  8.5 x 11 sheet (corners 177 mm). Page 216 x 280 mm at 100 % gives a
  202 x 268 mm print at 168 mm radius - inside the reach and on the
  paper - and Match pen then lands on 0.30 mm pitch.
- Check: the preview palette is full-ink strokes plus pairwise
  overprints (Y x M red, C x M blue, C x Y green), i.e. the multiply
  simulation is what the flatness numbers describe.
- Category: windows-software, cmyk, color-separation, measurement, defaults.

<a id="elog-20261008-cmyk-auto-chroma-quartile"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Auto reads the colour quartile for saturation and GCR

- Request: the owner's wisteria photo rendered washed out with Auto's
  S 110 / GCR 95 - a vivid purple/green subject over neutral branches and
  dirt, which the mean-chroma statistic under-counted.
- Change: `auto_photo_settings` now uses the 75th percentile of per-pixel
  chroma: saturation `clamp(110 + (0.35 - p75) * 80, 110, 145)`, GCR
  `clamp(90 - max(0, p75 - 0.20) * 120, 60, 95)` - vivid scenes keep more
  CMY and less K, muted ones keep the extra saturation and heavier black.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 398 tests (1 skipped, headless shader compile); a new vivid-vs-gray
  test checks the ordering; on the owner's photo Auto moves to S 120 /
  GCR 85; `docs_index.py --check` passes.
- Risk: GCR down to 60 % on very colourful images trades black for ink in
  C/M/Y; the measured calibration profile remains the exact-match step.
- Evidence: `WSW-20261008-011`; `software/README.md`.
- Category: windows-software, cmyk, automation, color-separation.

<a id="elog-20261008-cmyk-auto-detail-search"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Auto (photo) searches the tone chain for detail

- Request: "improve the automatic image-to-setting pipeline. i want to get
  the preview as close to the image as possible, right now details in the
  preview are very hard to make out."
- Change: `auto_photo_settings` now grid-searches the real tone chain (auto
  levels 1-99 % -> soft contrast -> brightness -> ink gamma; 245
  combinations) scoring mid tone-weighted gradient energy minus a clipping
  penalty, instead of fixed median/spread formulas. The contrast curve moved
  to a shared `_soft_contrast` so the search scores exactly what the plot
  runs. The Auto status line adds an effective-pitch advisory versus pen
  width.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 397 tests (1 skipped, headless shader compile); deterministic picks
  on synthetic textures (dark -> B180/C120/G1.6, mid -> C240, bright ->
  B120/G1.0), ~0.04 s per image; `docs_index.py --write` / `--check` pass.
- Struggle: the first implementation fed control percentages into the curve
  factor and every image picked the first grid point; flat test images were
  also useless (all scores tie by design).
- Risk: the metric favours legibility over punch - Auto may choose lower
  contrast than a hand-tuned look.
- Evidence: `WSW-20261008-010`; `software/README.md`.
- Category: windows-software, cmyk, automation, tone, defaults.

<a id="elog-20261008-cmyk-registration-and-pitch-helper"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK registration crosses and a pen-width pitch helper

- Request: "do what you can to improve our cmyk feature," following the
  open-source reconciliation; these are ranked improvements 3 and 4
  (pass alignment is the community's top failure mode; DrawingBotV3
  recommends "Rescale to Pen Width").
- Change: a Page-group **Registration** checkbox makes every ink layer draw
  the same four small margin crosses (appended after artwork scaling, so
  they stay at fixed page positions); a **Match pen** button beside Dot
  pitch sets `pitch = pen width / artwork scale`, putting full-tone rows
  about one pen width apart.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 396 tests (1 skipped, headless shader compile); new tests cover
  identical crosses across all inks (and their absence when off) and the
  0.15 mm result at 200 % scale with a 0.30 mm pen; `docs_index.py --write`
  / `--check` pass.
- Risk: the crosses verify alignment but do not correct it; margins under
  ~2 mm clamp the arms to 0.5 mm.
- Evidence: `WSW-20261008-009`;
  `docs/research/2026-10-08-cmyk-vs-open-source.md`.
- Category: windows-software, cmyk, registration, workflow, user-interface.

<a id="elog-20261008-cmyk-ink-profile-loading"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Measured ink profiles load into the simulation

- Request: "do what you can to improve our cmyk feature," following the
  open-source reconciliation; this is ranked improvement 1 (finish the
  calibration loop - every reference tool concedes its preview is only
  approximate).
- Change: an **Ink profile...** button in the preview panel loads the
  `*-profile.json` from `tools/cmyk_calibrate.py`; the Ink simulation then
  multiplies the pens' measured transmittances (`set_sim_ink_colors` feeds
  the solid colour buffer via a new `ink_colors` override in
  `ink_vertex_colors`). The log states the loaded values; the pale/drawn
  progress view keeps the display colours by design.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 394 tests (1 skipped, headless shader compile); new tests cover the
  colour override and a real temp-file profile driving the GL buffer;
  `docs_index.py --write` / `--check` pass.
- Risk: the profile lasts for the session; persistence and editable
  multipliers are follow-ups.
- Evidence: `WSW-20261008-008`;
  `docs/research/2026-10-08-cmyk-vs-open-source.md`.
- Category: windows-software, cmyk, calibration, ink-simulation.

<a id="elog-20261008-cmyk-svg-multiply-blend"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK layer SVGs blend multiplicatively

- Request: "do what you can to improve our cmyk feature," following the
  open-source reconciliation; this closes gap 2 (exported SVGs rendered
  opaquely in external viewers while `cmyk-splitter` sets
  `mix-blend-mode: multiply`).
- Change: `svg_document` writes `style="mix-blend-mode: multiply"` on every
  ink group, so Inkscape/browser previews of the combined SVG match the Ink
  simulation; the G-code path is untouched (contours are geometric).
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 392 tests (1 skipped, headless shader compile); the SVG group test
  asserts the style; `docs_index.py --check` passes.
- Risk: viewers without mix-blend-mode keep painter's-order rendering.
- Evidence: `WSW-20261008-007`;
  `docs/research/2026-10-08-cmyk-vs-open-source.md`.
- Category: windows-software, cmyk, svg, preview.

<a id="elog-20261008-cmyk-auto-photo-button"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK gains an Auto (photo) button

- Request: "is there a way we can add an 'auto' button to set it up as
  close to a good representation of the photo as possible? ... all i had to
  manipulate after 'auto' was gamma." Nothing removed; a starting point.
- Change: **Auto (photo)** in Image options runs `auto_photo_settings` on
  the artwork (256 px analysis): sets auto levels on, brightness 100-180 %
  from the median luminance, contrast 120-285 % from the inter-quartile
  spread, saturation 100-140 % and GCR 70-95 % from the mean chroma, and a
  starting gamma 1.0-1.6. The status line reports the values; all controls
  stay editable and gamma remains the lightness dial.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 392 tests (1 skipped, headless shader compile); new tests cover
  dark/bright synthetic images and the button applying the analyzer's
  values; `docs_index.py --write` / `--check` pass.
- Risk: conservative heuristics (brightness never darkens, saturation never
  lowers) - unusual images may need manual nudges.
- Note: the owner's uncommitted sharpen work in `cmyk.py` stays unstaged.
- Evidence: `WSW-20261008-006`; `software/README.md`.
- Category: windows-software, cmyk, user-interface, automation, defaults.

<a id="elog-20261008-cmyk-gamma-led-defaults"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK defaults adopt the gamma-led tuning

- Request: "these changes improved things quite a bit especially gamma."
  The owner's panel showed contrast 285 %, brightness 170 %, ink gamma
  1.40, GCR 95 %, weights 100/100/100/100 %, saturation 115 %.
- Change: those become the shipped defaults (rectilinear 0.10 mm pitch,
  scale 280 %, resolution 10000, auto levels on, hatch 8, 40000 marks/ink
  unchanged). Ink gamma is the key lever: `tone ** 1.4` lays roughly a
  third less ink in the mid tones, countering the four-ink overprint's
  natural darkening; brightness lifts the image and contrast 285 punches
  through the soft curve.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 390 tests (1 skipped, headless shader compile); the
  shipped-defaults test asserts the new values; `docs_index.py --write` /
  `--check` pass.
- Risk: gamma 1.40 suits a dark scene; well-exposed photos may want
  1.0-1.2.
- Evidence: `WSW-20261008-005`; `software/README.md`.
- Category: windows-software, cmyk, defaults, gamma, tone.

<a id="elog-20261008-cmyk-contrast-headroom-color"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Contrast headroom to 300 % and more colour in the mixes

- Request: "the problem is that contrast is maxed out, and the color
  contrast just still isnt good."
- Change: the Contrast control now runs to 300 % (the soft S-curve keeps
  steepening above 200 %, k 3 -> 6, instead of being ignored), and the
  defaults push colour into the separation: saturation 105 -> 115 %,
  black (GCR) 80 -> 65 %, K weight 120 -> 105 %. Luminance contrast alone
  cannot add chroma once the overprint multiplication flattens it; lower K
  and more CMY chroma do.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 390 tests (1 skipped, headless shader compile); a new test shows
  contrast 3.0 spreads the K range past 0.85 with finite shoulders where
  2.0 gives ~0.70; defaults tests updated; `docs_index.py --write` /
  `--check` pass.
- Risk: k=6 is nearly a threshold curve - back off toward 200-240 % if
  banding appears.
- Note: the owner's uncommitted sharpen work in `cmyk.py` stays unstaged.
- Evidence: `WSW-20261008-004`; `software/README.md`.
- Category: windows-software, cmyk, contrast, tone, defaults.

<a id="elog-20261008-cmyk-brightness-control"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK brightness lift, contrast restored to 200%

- Request: "yes the brighness is too low" and "maybe contrast too low as
  well" after the light-stretch fix made the night photo read dark.
- Change: new **Brightness** control in Image options (50-200 %, default
  130 %) - a gamma lift `rgb ** (100 / brightness)` before separation that
  brightens shadows and mid tones while keeping the black and white points.
  Contrast default returns to 200 %, now safe under the soft S-curve.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 389 tests (1 skipped, headless shader compile); a new test shows
  brightness 130 removes at least 0.05 mean K ink on a 30 % gray; the
  shipped-defaults test pins brightness 130 and contrast 200;
  `docs_index.py --write` / `--check` pass.
- Risk: brightness stacks with auto levels and contrast; high values lift
  shadows toward paper.
- Note: the owner's uncommitted sharpen work in `cmyk.py` stays unstaged.
- Evidence: `WSW-20261008-003`; `software/README.md`;
  `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, tone, brightness, defaults.

<a id="elog-20261008-cmyk-rectilinear-light-stretch"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Rectilinear light tones open instead of hatching

- Request: a night-photo simulation came back almost entirely black (image
  only, after the softened defaults). Diagnosis: the rectilinear adaptive
  pitch capped at 3x, so at 0.10 mm pitch x 280 % scale one ink could never
  cover less than ~36 % of an inked area (0.3 mm pen over a 0.84 mm gap);
  four films at >=36 % multiply to black in every mid and dark tone.
- Change: `_line_runs` gains `light_stretch` (default 2.0 keeps the line
  screen unchanged); the rectilinear fill passes 6.0, so its pitch factor is
  1 + 6*(1 - tone) and per-ink coverage spans roughly 15 %-100 % at the
  shipped density. Highlights keep paper, mid tones keep about half their
  former ink, full tones still fuse solid.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 388 tests (1 skipped, headless shader compile); a new test holds a
  20 % field below 70 % of the line screen's row count; chain, blank-band,
  sheet, and bounds tests still pass; `docs_index.py --write` / `--check`
  pass.
- Risk: light areas are sparser strokes and chains fragment more there, so
  M3 savings concentrate in mid and dark tones.
- Note: the owner's uncommitted sharpen work in `cmyk.py` stays unstaged.
- Evidence: `WSW-20261008-002`; `software/converter_core/cmyk.py`.
- Category: windows-software, cmyk, rectilinear, tone, screening.

<a id="elog-20261008-cmyk-soft-contrast-defaults"></a>
### 🟩 2026-10-08 - WINDOWS SOFTWARE/IMPLEMENTED - Soft CMYK contrast curve and rebalanced defaults

- Request: the tuned defaults "made it look like this" (posterized,
  over-saturated ink simulation of momandbennett.jpg), then "make changes
  that would make the drawing look better."
- Change: contrast above 100 % now blends toward a soft S-curve instead of
  the hard linear clamp (200 % used to map everything outside 0.25-0.75 to
  pure white/black); defaults move to saturation 105 %, contrast 110 %,
  GCR 80 %, weights C/M/Y 100 % and K 120 % (rectilinear, 0.10 mm pitch,
  scale 280 %, resolution 10000, auto levels on all stay).
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 387 tests (1 skipped, headless shader compile); a new regression
  test holds a contrast-2.0 gray ramp strictly inside 0.05-0.95 tone where
  the old math clipped to 0/1; `docs_index.py --write` / `--check` pass.
- Risk: previous contrast-200 % artwork renders softer at the same value.
- Note: the owner's uncommitted sharpen work in `cmyk.py` stays unstaged.
- Evidence: `WSW-20261008-001`; `software/README.md`;
  `software/converter_core/cmyk.py`.
- Category: windows-software, cmyk, tone, contrast, defaults, rectilinear.

<a id="elog-20261007-cmyk-owner-tuned-rectilinear-defaults"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK defaults adopt the owner's tuned rectilinear set

- Request: "these were all great settings, set these as defaults for
  rectilinear." The screenshots showed saturation 130 %, contrast 200 %,
  GCR 99 %, resolution 10000 px, weights C/M/Y 120 % and K 150 %,
  rectilinear style, hatch levels 8, pen 0.30 mm, overdraw 1, 40000
  marks/ink, page 200 x 200 mm at margin 6 mm, artwork scale 280 %.
- Change: those become the shipped defaults; the two screenshots disagreed
  on dot pitch (0.20 vs 0.10 mm), and the later 0.10 mm state was used.
  The every-tool artwork-scale convention test now expects 280 % for CMYK,
  the one tool whose tuned default is not 1:1.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 386 tests (1 skipped, headless shader compile); the
  shipped-defaults test asserts every value; `docs_index.py --write` /
  `--check` pass.
- Risk: 0.10 mm at 280 % scale with 150 % black weight is a very heavy ink
  load - multi-hour per-pen plots; watch paper wetness.
- Evidence: `WSW-20261007-025`; `software/README.md`;
  `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, defaults, rectilinear.

<a id="elog-20261007-cmyk-rectilinear-defaults"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK defaults tuned for the rectilinear fill

- Request: "change the settings to provide the best result for
  rectilinear."
- Change: the tab now defaults to **Rectilinear fill (joined rows)** at
  **0.20 mm pitch** with **Black (GCR) 75 %** (was crosshatch, 1.2 mm,
  100 %); artwork scale stays 100 %, auto levels on, pen 0.30 mm, overdraw
  1, 40000 marks/ink, 6000 px resolution, weights 100 %.
- Rationale: effective row spacing = pitch x scale x tone factor (1-3x);
  mid tones sit at 2x the set pitch, so 0.20 mm lands near one pen width
  (0.30 mm) and the inks genuinely overlap and mix, while dark tones fuse
  and light tones stay sparse by design. GCR 75 % keeps every CMY channel
  nonzero, so cyan no longer collapses into patches.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 386 tests (1 skipped, headless shader compile); the shipped-defaults
  test asserts the new style/pitch/GCR; `docs_index.py --write` / `--check`
  pass.
- Risk: roughly triples the draw length of the previous setup (multi-hour
  per-pen plans); 0.30 mm halves it if time matters more than density.
- Evidence: `WSW-20261007-024`; `software/README.md`;
  `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, defaults, rectilinear.

<a id="elog-20261007-cmyk-ink-sim-pen-width"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Ink simulation uses the real pen width

- Request: "colors are still not combining well in the preview."
- Diagnosis: mixing only happens where strokes overlap. The owner's 200 %
  Artwork scale doubled the 0.3 mm pitch to 0.6 mm+ (worse in light tones
  from the 1-3x adaptive factor), so rows covered ~half the paper and inks
  met mostly at crossings; the simulation also drew a fixed 1 px stroke,
  under-representing overlap when zoomed out.
- Change: the simulation pass draws at `pen_diameter_mm x px_per_mm`
  (1 px minimum); the Artwork scale and Ink simulation tooltips and
  `software/README.md` now state the effective-pitch chain and the overlap
  rule.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 386 tests (1 skipped, headless shader compile); the paint path is
  not unit-testable headless; `docs_index.py --write` / `--check` pass.
- Risk: sub-pixel pens clamp to 1 px when zoomed out.
- Evidence: `WSW-20261007-023`; `software/qt_svg_to_gcode.pyw`.
- Category: windows-software, cmyk, preview, ink-simulation.

<a id="elog-20261007-cmyk-ink-simulation-preview"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK preview gains an ink-simulation multiply mode

- Request: "colors dont appear to be combining well. inspect." Inspection:
  the preview paints each ink layer opaquely (last layer wins); at the
  owner's 0.30 mm pitch - one pen width - every layer covers everything, so
  the preview flattened toward the top inks while the real print multiplies
  the four films. The separation itself behaves as designed (max GCR, auto
  levels off, cyan collapsing in warm areas).
- Change: new **Ink simulation (multiply)** checkbox in the preview panel.
  Tagged CMYK artwork multiplies its solid ink layers over the paper white
  in plot order (`glBlendFunc(GL_DST_COLOR, GL_ZERO)`), hidden inks multiply
  by white (no-op), and the live layer checkboxes keep working. Other tools
  are unchanged.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 386 tests (1 skipped, headless shader compile); new tests cover the
  toggle plumbing and the multiply-neutral solid colour buffer;
  `docs_index.py --write` / `--check` pass.
- Risk: the simulation uses display ink colours until a measured calibration
  profile is loaded; overdraw and paper texture are not simulated.
- Evidence: `WSW-20261007-022`; `software/qt_svg_to_gcode.pyw`;
  `software/README.md`.
- Category: windows-software, cmyk, preview, opengl, ink-simulation.

<a id="elog-20261007-cmyk-rectilinear-stitch-fix"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Rectilinear stitching fixed for multi-dash rows

- Request: "something is wrong and making the serpentine nature of
  rectilinear not occur. it seems to be the case with each of the colors."
  Confirmed with a repro: the stitcher only compared the previous row's
  last dash, so rows broken into several dashes (every photo row) almost
  never joined - the rectilinear screen matched the plain line screen's
  polyline count.
- Change: `_stitch_runs` now matches each dash to the best-overlapping open
  chain of the previous row (one run per chain per row; uncontinued chains
  close at the end of the row), with the connector ink check unchanged.
- Numbers: `samples/png/Untitled.png` 396 -> 203 polylines and
  `samples/svg/fill2.jpg` 429 -> 214, longest chains ~1800 points; the new
  wave-tone test chains 24 line runs into one serpentine.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 384 tests (1 skipped, headless shader compile); `docs_index.py
  --write` / `--check` pass.
- Risk: chains still break at near-white gaps by design.
- Note: the owner's uncommitted sharpen work in `cmyk.py` remains unstaged.
- Evidence: `WSW-20261007-021`; `software/converter_core/cmyk.py`.
- Category: windows-software, cmyk, rectilinear, bugfix.

<a id="elog-20261007-cmyk-rectilinear-fill"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Rectilinear fill joins rows to cut M3/M5 cycles

- Request: "if it would help to reduce the number of m3s and m5s maybe we
  should have a rectilinear fill", then "i've tried to make it more dense,
  but this is as dense as the rectilinear lines will go."
- Change: new CMYK style **Rectilinear fill (joined rows)** - tone-driven
  rows stitched into serpentine chains joined over ink (nearest end first,
  so the stroke alternates direction), one M3/M5 per connected region. The
  Dot pitch floor drops 0.6 -> 0.1 mm (coverage is roughly pen width /
  pitch: 0.3 mm pen = ~25 % ink at 1.2 mm, ~50 % at 0.6 mm, solid below
  ~0.3 mm), and the sheet's pitch ladder sweeps 0.25-2.4 mm (sheet version
  7) with rectilinear in the sheet screens and the analyzer's `--screen`.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 383 tests (1 skipped, headless shader compile); new tests cover the
  single-chain join, the blank-band split, all-style layer builds, the sheet
  ladder, and the pitch floor; `docs_index.py --write` / `--check` pass.
- Risk: the pen never lifts at the 180-degree row turns, so dwell or lag
  there can speck; sub-0.3 mm pitches load a lot of ink.
- Note: the owner's uncommitted sharpen work in `cmyk.py` stays unstaged;
  only the rectilinear hunks are staged.
- Evidence: `WSW-20261007-020`; `software/converter_core/cmyk.py`;
  `software/generator_tabs/cmyk_sheet.py`.
- Category: windows-software, cmyk, screening, rectilinear, pen-cycles.

<a id="elog-20261007-cmyk-preview-m3-counts"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Preview data shows per-ink M3 counts

- Request: "in the preview data section i want to know the number of M3's
  for each of the colors C:# , M:#, Y:#, K:#".
- Change: CMYK previews show `M3s (pen down): C: n M: n Y: n K: n` under the
  time estimate, counted from the planned program's `pen_down` moves per
  tagged contour; the line hides for untagged artwork. Channel letters are
  C/M/Y/K (not the "B" of the Black label).
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 379 tests (1 skipped, headless shader compile); the new counter
  test covers two tagged inks and the untagged case; `docs_index.py
  --write` / `--check` pass.
- Risk: counts cover all four inks even when preview layers are hidden
  (the saved files still contain them).
- Evidence: `WSW-20261007-019`; `software/qt_svg_to_gcode.pyw`.
- Category: windows-software, cmyk, preview, user-interface.

<a id="elog-20261007-cmyk-live-preview-layers"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK preview layers toggle live

- Request: "is it not possible to uncheck and get an immediate removal of
  that color (CMY or K) with respect to the preview? Why is it having to
  render the entirety?"
- Diagnosis: the per-ink screening was already cached, but a checkbox change
  only took effect on the next Preview press, which rebuilt the combined
  SVG, re-ran the r-theta preview planner, and restarted the background
  four-ink planning.
- Change: all four layers now load into the shared preview once;
  `GLPreview.set_visible_inks` hides unchecked inks by zero-alpha filtering
  (artwork, drawn path, motion lines), and the new host hook
  `update_preview_visibility()` applies the checkbox set immediately.
  `start_analysis` also reuses a fresh analysis instead of re-planning when
  nothing changed.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 378 tests (1 skipped, headless shader compile); new tests cover
  alpha hiding, live GL filtering, the host hook, all-layer loading, and the
  toggle notification; `docs_index.py --write` / `--check` pass.
- Risk: the preview program always covers all four inks, so the progress
  slider spans hidden inks too (display-only).
- Evidence: `WSW-20261007-018`; `software/qt_svg_to_gcode.pyw`;
  `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, preview, opengl, user-interface.

<a id="elog-20261007-cmyk-artwork-scale"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK Artwork scale now scales the screen

- Request: "artwork scale in cmyk feature doesnt appear to do anything."
  Confirmed: `scale_pct` only entered the layer cache key; the screened
  marks were never scaled, unlike every other generator tab.
- Change: `_build_artwork_layers` applies
  `scale_polylines(marks, scale_pct/100, width, height)` per ink before the
  SVGs are written, so preview, planning, and G-code all see the scaled
  geometry. The calibration sheet stays 1:1 by design.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 375 tests (1 skipped, headless shader compile); the new test
  rebuilds at 50 % and asserts both mark spans halve about the page centre;
  `docs_index.py --write` / `--check` pass.
- Risk: >100 % can push marks beyond the page, as with other tabs (bed
  clipping still applies).
- Evidence: `WSW-20261007-017`; `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, bugfix, user-interface.

<a id="elog-20261007-cmyk-owner-defaults"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK defaults follow the owner's tuned workflow

- Request: "keep the settings you see in the image as defaults." The
  screenshot showed: crosshatch levels style, hatch level 5, pitch 1.2 mm,
  resolution 6000 px, max marks/ink 40000, dot size 100 %, solid dots off,
  auto levels on, GCR 100 %, weights 100 %.
- Change: the tab opens with exactly those values (dot size and solid dots
  are inert in crosshatch mode; they only affect the dot screens). README's
  shipped-defaults sentence and recommended-settings row match.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 374 tests (1 skipped, headless shader compile); the
  shipped-defaults test asserts the new set; `docs_index.py --write` /
  `--check` pass.
- Risk: new sessions start heavier (crosshatch 5, 6000 px, 40000 marks) -
  intended by the owner; the controls stay adjustable.
- Evidence: `WSW-20261007-015`; `software/README.md`;
  `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, defaults, crosshatch, user-interface.

<a id="elog-20261007-cmyk-max-marks-cap"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK max-marks cap raised to 200000

- Request: "im trying to sharpen the image, so far i had to increase to
  40000 and 5000 res, 40000 was the limit, but im wondering if it could be
  higher."
- Change: **Max marks/ink** now runs up to 200000 (was 40000). It caps the
  dot-style screens (halftone, stipple, TSP); line and crosshatch screens
  ignore it. Mark count sets the pen-cycle count, so plot time scales with
  it.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 374 tests (1 skipped, headless shader compile), including a new
  test that 80000 sticks; `docs_index.py --write` / `--check` pass.
- Risk: 200000 marks is a multi-day plot at the current pen-cycle timings.
- Evidence: `WSW-20261007-016`; `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, user-interface, screening.

<a id="elog-20261007-cmyk-crosshatch-levels"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Crosshatch screens extend past four families

- Request: "is there a reason it doesnt allow for higher crosshatch levels
  than 5?" The clamp was a 45-degree spacing assumption, not a machine
  limit: beyond four families the next direction would repeat.
- Change: crosshatch levels now run 2-9 (up to eight families). The first
  four families keep +45 degree spacing; further families spread evenly
  over the half turn (180/n). The calibration sheet's hatch ladder sweeps
  2-8 (sheet version 6) so the extended range stays measurable.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 373 tests (1 skipped, headless shader compile), including new
  tests for mark growth at level 9, the control range, and the sheet
  ladder labels; `docs_index.py --write` / `--check` pass.
- Risk: each family is a full-cell line pass, so marks and plot time scale
  linearly with the level count.
- Note: the owner's uncommitted sharpen work in `cmyk.py` is untouched; only
  the screen_channel hunks were staged for this milestone.
- Evidence: `WSW-20261007-014`; `software/converter_core/cmyk.py`;
  `software/generator_tabs/cmyk_sheet.py`.
- Category: windows-software, cmyk, screening, crosshatch.

<a id="elog-20261007-cmyk-resolution-cap"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK resolution control is effectively uncapped

- Request: "in cmyk feature im limited by the resolution i can increase to.
  i need to increase quite a bit, dont put a limit on it."
- Change: the **Resolution px** spin box range is now 200-100000 (was
  200-2000), with a tooltip explaining that the source is only ever
  downsampled, never upsampled, and that memory grows with the source size
  retained. `software/README.md` carries the same note.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 371 tests (1 skipped, headless shader compile), including a new
  test that a value of 8192 now sticks; `docs_index.py --write` / `--check`
  pass.
- Risk: keeping a very large source allocates memory in proportion; that is
  the operator's choice now.
- Evidence: `WSW-20261007-013`; `software/README.md`;
  `software/generator_tabs/cmyk_tab.py`.
- Category: windows-software, cmyk, resolution, user-interface.

<a id="elog-20261007-cmyk-dense-mix-cells"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Calibration mix cells join the dense spot spacing

- Request: "it just doesnt seem like this one gives you much information."
  Correct: on the line and crosshatch screens the mix patches screened at
  the artwork pitch, so each ink covered only ~25% of the cell and the
  quad's four-ink overlap was ~0.4%, while the single-ink spots used a tight
  spacing - the model check compared mismatched coverages.
- Change: sheet version 5 shares one dense definition for mixes and spots
  (`dot_scale` 1.40 for dots, dense pitch for lines, dense pitch + levels 4
  for crosshatch), so the mix row is dense color fields with a real
  overprint signal and the spot-based multipliers are consistent with it.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 370 tests (1 skipped, headless shader compile), including a new
  test that every mix patch matches its inks' spot pitch/levels/dot scale
  on all three screens; the default 200 x 180 mm line sheet is ~334-384
  marks per ink; `docs_index.py --write` / `--check` pass.
- Risk: crosshatch mix cells use three families per ink and add the most
  marks; v4 and older sheets must be reprinted.
- Evidence: `WSW-20261007-012`; `docs/testing/CMYK_CALIBRATION.md`;
  `software/generator_tabs/cmyk_sheet.py`.
- Category: windows-software, cmyk, calibration, test-print, ai-handoff.

<a id="elog-20261007-cmyk-calibration-quad-mix"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Calibration mix row gains the C+M+Y+K quad

- Request: "did you pack as much into that space as possible so i dont need
  to do multiple scans?" The audit found the one real gap: black appeared
  only in single-ink spots, so the multiply check never tested black over
  ink.
- Change: the mix row prints C+M, C+Y, M+Y, C+M+Y, and C+M+Y+K at full tone
  (sheet version 4). Five mixes plus four spots and paper keep the row at
  ten cells, so cell width matches the ladder rows and no space is added.
  The tool needed no change: validation multiplies however many channels a
  patch names.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 369 tests (1 skipped, headless shader compile), including the
  sheet census and the synthetic-scan recovery with five validation rows;
  `docs_index.py --write` / `--check` pass.
- Risk: v3 sheets must not be analyzed with a v4 rebuild; the manifest
  records the sheet version.
- Evidence: `WSW-20261007-011`; `docs/testing/CMYK_CALIBRATION.md`;
  `software/generator_tabs/cmyk_sheet.py`.
- Category: windows-software, cmyk, calibration, test-print, ai-handoff.

<a id="elog-20261007-cmyk-quiet-calibration-sheet"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Calibration sheet prints only the two header lines

- Request: "did you get rid of all of the extra text on the calibration
  sheet? only put what the ai needs to analyze it."
- Change: sheet version 3 keeps only the two-line identification header
  (`page 200x200 mm | margin 6 mm` and the `screen ...` line); all cell
  labels, captions, and the footer are removed because the analysis reads
  the manifest/layout, never the printed text. The freed space grows the
  patch cells (clamped at 26 mm) and the K pass drops from ~1,270 to ~355
  polylines on the default sheet.
- Detector: patch cells are now large and square-ish enough to compete with
  the corner marks, so fiducials are picked by distance to each image corner
  with distinct candidates and a size-consistency check; otherwise the tool
  asks for `--corners`. `--pitch`/`--levels` describe a rebuilt layout.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 369 tests (1 skipped, headless shader compile), including a new
  every-mark-inside-the-page test; the quiet line sheet was rendered and
  inspected; `docs_index.py --write` / `--check` pass.
- Risk: the sheet needs the manifest or the handoff doc to be interpreted by
  a human; the scan-only path needs the header to be legible.
- Evidence: `WSW-20261007-010`; `docs/testing/CMYK_CALIBRATION.md`;
  `software/generator_tabs/cmyk_sheet.py`; `tools/cmyk_calibrate.py`.
- Category: windows-software, cmyk, calibration, test-print, ai-handoff,
  line-screen.

<a id="elog-20261007-cmyk-calibration-ai-handoff"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK calibration is analyzable from a scan alone

- Request: the calibration documentation "should be within github so you can
  reference it later. i should only need to give you the scanned image."
- Change: the print-scan-analyze workflow is committed as
  `docs/testing/CMYK_CALIBRATION.md` (linked from `docs/README.md` and the
  CMYK section of `software/README.md`). The sheet header now prints the
  page size and margin on their own line, and `tools/cmyk_calibrate.py`
  rebuilds the deterministic layout from them when no manifest exists
  (`--layout 216x279 --margin 6 --screen crosshatch`); `build_sheet(...,
  marks=False)` produces the identical manifest without screening marks.
- Fix: measuring the Hershey text found real overflows (up to 175 mm of
  text on a 166 mm content box); the header is now four short lines and
  `build_sheet` derives the required width from the font metrics and raises
  a minimum-page hint instead of letting text run off the sheet.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 368 tests (1 skipped, headless shader compile). New tests cover the
  manifest-only build (same rectangles/labels/fiducials, empty layers), the
  CLI layout rebuild recovering known ink numbers from a synthetic scan, and
  the missing-source error. Line and crosshatch sheets were re-rendered and
  confirmed within the page; `docs_index.py --write` / `--check` pass.
- Struggle: the first header rewrite overflowed the page; the fix now guards
  against it by construction.
- Risk: the scan-only path needs the printed header to be legible; deep
  crops still need `--corners`.
- Evidence: `WSW-20261007-009`; `docs/testing/CMYK_CALIBRATION.md`;
  `software/generator_tabs/cmyk_sheet.py`; `tools/cmyk_calibrate.py`.
- Category: windows-software, cmyk, calibration, test-print, ai-handoff,
  tools.

<a id="elog-20261007-cmyk-calibration-line-screens"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Calibration sheet follows the screen style, lines included

- Request: "i dont want to do this with dots. my printer is not good with
  dots. it is good with straight lines though."
- Change: the CMYK calibration sheet's marks now follow a **Sheet screen**
  choice (Calibration group) that defaults to matching the art's Screen
  style: line screen, crosshatch levels, or halftone dots. The second ladder
  row adapts to the chosen screen - line pitch (0.6-3.0 mm at full tone),
  hatch levels (2-5 at 80% tone), or dot size (20-140% at 50% tone) - and
  dense single-ink spots use a tight mark spacing for line screens.
- Numbers: line screens draw continuous strokes, so the default 200 x 200 mm
  line sheet builds about 170/250/150 C/M/Y polylines versus roughly 2,600
  dot marks per ink, and the four plotted passes need far fewer pen cycles.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 365 tests (1 skipped, headless shader compile). New tests cover the
  line sheet's pitch ladder and lower mark count, the crosshatch level sweep,
  unknown-screen rejection, and the tab's match-the-style default plus the
  explicit override. The default line sheet was rendered to PNG and
  inspected, and `docs_index.py --write` / `--check` pass.
- Struggle: a builder attribute named `screen` shadowed the `screen()` method
  and had to be renamed; a single universal ladder was rejected because a
  dot-size ladder is meaningless to a line printer.
- Risk: the line sheet has not been plotted yet; ink mixing on paper remains
  the ground truth. `WSW-20261007-007` describes the earlier dot-only sheet;
  this change supersedes that behavior.
- Evidence: `WSW-20261007-008`; `software/README.md`;
  `software/generator_tabs/cmyk_sheet.py`.
- Category: windows-software, cmyk, calibration, line-screen, test-print.

<a id="elog-20261007-cmyk-calibration-sheet"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK gains a labeled calibration sheet and scan tool

- Request: "calibration sheet for cmyk feature" - tune the four pens against
  a real print, like a desktop printer's numbered test page, instead of
  guessing the ink mixing from the screen.
- Change: the CMYK tab gains a **Test sheet** checkbox. When checked, Preview
  and Save use a labeled page built from the same screening primitives:
  per-ink coverage (10-100%), dot-size (20-140% at 50% tone) and overdraw
  (1x/2x/3x) ladders, a GCR ramp on 50% gray (0-100%), full-tone pair mixes
  (C+M, C+Y, M+Y, C+M+Y), dense single-ink spots, blank paper, and four
  dense corner fiducials with all-ink cross arms. Saving writes
  `<name>-calibration-<ink>.gcode` plus `<name>-calibration.json`.
- Tool: `tools/cmyk_calibrate.py` detects the fiducials on a flat scan,
  maps the manifest rectangles onto the image, samples every patch, and
  reports paper-relative ink transmittances plus a measured-vs-predicted
  multiply check on the mix patches; the numbers feed a print-matching
  preview model.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes 361 tests (1 skipped, headless shader compile). New tests cover the
  block layout, GCR channel split, page bounds, small-page rejection,
  determinism, recovery of known transmittances from a synthetic rotated
  scan (within 0.06), the CLI profile write, the tab's sheet mode, and the
  manifest written next to the saved files. The default sheet was rendered
  to PNG and inspected for layout, and `docs_index.py --write` / `--check`
  pass.
- Struggle: the ladders, captions, ramp, mixes, and labels only fit the
  default 200 x 200 mm page with a computed cell height, so smaller pages
  are refused with a hint; corner-fiducial detection needed aspect and fill
  filters so dark K dot fields cannot outrank the fiducials.
- Risk: the sheet has not been plotted on paper yet. The multiply check may
  show real ink pairs deviate from the ideal model, and the preview still
  draws opaque per-ink colours until the measured profile feeds a multiply
  print simulation.
- Follow-up: the generated topic index currently links only the entries
  below the log's `---` separator; entries added at the top (this one
  included) are not listed there yet.
- Evidence: `WSW-20261007-007`; `software/README.md`;
  `software/generator_tabs/cmyk_sheet.py`; `tools/cmyk_calibrate.py`.
- Category: windows-software, cmyk, calibration, test-print,
  color-separation, tools.

<a id="elog-20261007-preview-motion-lines-toggle"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - Red motion lines toggle in the preview panel

- Request: "in the preview area i need an option to turn the red lines on and
  off" - the X/Y pen-down machine-path overlay was only toggleable from the
  sidebar Preview-settings group and the View menu.
- Change: the preview panel's bottom row (Fill bed / Fit inside) now carries a
  **Red motion lines** checkbox, two-way synced with the sidebar checkbox and
  the View > Pen-down Path action, so the overlay can be hidden where the
  clutter is visible. Default remains on.
- Verification: new tool-shell test asserts the checkbox lives in the preview
  panel, defaults on, and that toggling it (in either direction) keeps the GL
  flag, the sidebar checkbox and the menu state in step; full suite and
  `docs_index.py --write` / `--check` pass.
- Struggle: none; the GL state and menu sync already existed.
- Risk: none; behavior only gains a second, closer control.
- Evidence: `WSW-20261007-006`; `software/README.md`.
- Category: windows-software, preview, user-interface, opengl.

<a id="elog-20261007-cmyk-photo-defaults"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK defaults show faces on a real photo

- Request: "set up defaults for the cmyk options that should work with an
  image i open ... i imported PXL_20211205_011351426.PORTRAIT.jpg but i cant
  get any of these to show enough resolution as to show the faces."
- Diagnosis on that photo: the 3 mm pitch plus the 5000-mark cap screened only
  about 62 dots across the page; the night image's luminance spans 0.015-0.79
  so the screens collapsed into a flat mid-dark field; and halftone dots were
  drawn as ring outlines that read as rings instead of solid dots.
- Change: auto levels (luminance 1st-99th percentile stretch) is on by default
  before separation; halftone dots are drawn as two-turn spirals so each mark
  reads solid at pen width; shipped defaults are now 1.2 mm pitch, 75 % dot
  size, 15000 marks per ink, 1200 px resolution and 100 % C/M/Y/K weights,
  with **Auto levels** and **Solid dots** exposed as checkboxes. Both are part
  of the layer cache key and the background per-ink planning.
- Verification: the owner's photo rendered through the shipped tab defaults
  gives 1647 C / 13109 M / 13137 Y / 13572 K marks with both faces legible
  (previous defaults: 319/2621/2614/2937 marks, no legible faces); 349 tests
  pass (1 skipped shader compile on the headless platform), including new
  auto-levels, solid-vs-ring dot, and shipped-defaults tests; screening the
  default page takes ~1.25 s and one dense ink plans in 9-15 s, so the
  automatic four-ink background planning takes about a minute and remains
  cancellable.
- Struggle: contrast/gamma boosting clipped the highlights, CMY softening
  turned the page into a dark mass, and ring dots stayed mushy at any pitch;
  the percentile stretch plus solid dots plus the finer pitch won.
- Risk: a full-page photo screen is tens of thousands of pen cycles (many
  hours of dwell, consistent with community CMYK plots); raise Dot pitch or
  lower Max marks/ink for a faster pass. Not yet plotted on paper.
- Evidence: `WSW-20261007-005`; `software/README.md`.
- Category: windows-software, cmyk, defaults, auto-levels, halftone, photo,
  plotter-art.

<a id="elog-20261007-cmyk-background-planning"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK plans its four files automatically

- Request: "the cost analysis is something that is being performed to decide
  which to use - xtheta or ytheta. nothing more. it doesnt need a button
  because its a background process of the preview/saving the gcode to its 4
  files."
- Change: the Analyze cost button and its result table are gone. A successful
  CMYK Preview now calls the tab's new `on_preview_finished()` host hook,
  which plans the four per-ink programs on the existing worker thread; the
  tab reports one compact line plus a log line per ink (marks, x_theta/y_theta
  counts, coordinated draw length, estimate). **Save 4 G-code files** reuses
  those programs and only re-plans when a control changed. The window tracks
  `preview_succeeded` so the hook never runs after a cancelled or failed
  preview, and `closeEvent` stops background planning before exit.
- Verification: 347 tests pass (1 skipped: the shader-compile test skips on
  the headless offscreen platform); new tests cover the missing analyze
  button, the automatic hook, the success-only host trigger, and the one-line
  summary; an off-screen full-window dry run pressed Preview, saw the
  background planner start on its own and produce all four plans
  (`Cost: C x115/y199 3m20s, ...`), then wrote the four G-code files from
  those results. `docs_index.py --write` / `--check` pass.
- Struggle: starting planning from `build_svg()` would race the shared
  preview over the raw geometry cache; the host hook runs after the preview
  thread finishes instead.
- Risk: Preview now also pays for the four per-ink plans (cancellable worker
  thread); Save would need the same work anyway, and a cancelled or failed
  plan makes Save re-plan before writing.
- Evidence: `WSW-20261007-004`; `software/README.md`.
- Category: windows-software, cmyk, workflow, preview, cost, x-theta,
  y-theta, gcode.

<a id="elog-20261007-cmyk-ink-preview"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK preview draws each ink in its own colour

- Request: for the CMYK feature only, overlay the four layers in the shared
  preview in their ink colours to judge how the inks mesh.
- Change: CMYK contours now carry an `InkTrail` tag through scaling, pen
  compensation and bed clipping (`retag_contour` preserves the contour type
  and attributes). The preview loads each visible layer separately, tags its
  contours, and the OpenGL shader mixes a new per-vertex `ink_color`
  attribute with the existing uniform colour: not-yet-drawn marks show a pale
  ink tint and the drawn path shows the full ink (cyan, magenta, yellow,
  black). Layer checkboxes still select the visible inks; the red
  machine-motion overlay and every other tool keep the single-colour preview.
- Verification: 345 tests pass (1 skipped: the shader-compile test skips under
  the headless `offscreen` platform, which cannot create a GL context); the
  shaders compile and link cleanly against a real WGL context on this
  machine; an off-screen full-window dry run through the real pipeline
  produced a linked GL program, 175 contours / 2102 moves across inks
  {c, m, y, k}, and 2800 artwork colour vertices matching 2800 artwork
  vertices. `docs_index.py --write` / `--check` pass.
- Struggle: `retag_contour` used to rebuild every tagged contour as a plain
  `FillTrail`, discarding the ink tag; it now preserves the source type and
  attributes, and the GL colour buffers fall back to the old single colour
  whenever any contour is untagged.
- Risk: colour is display-only; keep-down bridges would disable the per-ink
  path (CMYK contours are never bridged), and paper meshing still depends on
  pen choice, overdraw and registration.
- Evidence: `WSW-20261007-003`; `software/README.md`.
- Category: windows-software, cmyk, opengl, preview, color-separation,
  generator-tabs, plotter-art.

<a id="elog-20261007-cmyk-mark-styles"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK gains six more mark styles and overdraw

- Request: after the first CMYK release, "what other besides dots and stipple
  can we use?" - then "do all of the lows" from the effort-ranked menu.
- Change: the CMYK Screen style list now offers line screen (line pitch
  follows tone), crosshatch levels (2-4 stacked families), wave screen
  (amplitude follows tone), interference/gyroid (tone-scaled field contours
  that flatten into blank paper), single-line TSP, and topographic contours of
  the tone, alongside halftone and stipple dots. A Hatch levels control sets
  the crosshatch depth and an Overdraw control redraws any mark 1-3 times with
  a sub-pen offset so ballpoint ink reads darker. All styles reuse the
  repository's own shading primitives (`tone_terrain_contours`,
  `stipple_points`, `greedy_single_line`), so the r-theta planner and M3/M5
  contract are untouched.
- Cost note: dot styles are many tiny closed contours; the new line, wave,
  TSP and contour styles are continuous marks with far fewer pen lifts, which
  is the faster option for large four-ink pages.
- Verification: `test_cmyk_tab.py` grows to 19 tests (line runs break in
  white, crosshatch and overdraw multiply the marks, TSP emits one path,
  contours trace a ramp and draw nothing flat, every style builds four layer
  groups through the tab); style smoke drew 11-289 marks per 80 mm page and 0
  on blank white for every style; full suite and `docs_index.py --write` /
  `--check` pass.
- Struggle: `tsp_region_contours` takes a scalar darkness for vector fills, so
  the TSP style reuses `stipple_points` + `greedy_single_line` directly;
  flat-tile contours correctly draw nothing, so their test uses a tone ramp.
- Risk: no new mark has been plotted on paper yet; gyroid/contour styles cost
  more compute (grid sampling capped at 60000 cells per ink) but far fewer pen
  cycles.
- Evidence: `WSW-20261007-002`; `software/README.md`.
- Category: windows-software, cmyk, color-separation, screening, line-screen,
  tsp, contours, gcode, plotter-art.

<a id="elog-20261007-cmyk-separation-tool"></a>
### 🟩 2026-10-07 - WINDOWS SOFTWARE/IMPLEMENTED - CMYK tool emits one G-code file per ink

- Request: add a converter feature that breaks a PNG/JPG into CMYK components
  and produces an individual G-code program for each ink, with the XY-theta
  cost-efficiency requirement carried over; first survey r/plotter and
  r/plotterart for open-source prior art.
- Prior-art survey: the user-facing Reddit endpoints are blocked (HTTP 403),
  so the r/PlotterArt archive was queried through PullPush (85 CMYK
  submissions, 89 CMYK comments) and cross-checked on GitHub. The community
  standard, DrawingBotV3, gates CMYK separation behind a closed premium tier;
  `ohnorobo/cmyk-splitter` (MIT, Python) provides reusable RGB->CMYK + GCR
  math, and `svenhb/plotterfun-color` (MIT web app) and
  `serycjon/vpype-flow-imager --cmyk` (GPL CLI) are the alternative routes.
  Report: `docs/research/2026-10-07-cmyk-separation-prior-art.md`.
- Change: a new **CMYK** tool page splits an image into C/M/Y/K with gray
  component replacement, per-ink weights (K defaults to 80 %) and gamma,
  screens each ink with the repository's halftone/stipple primitives at the
  classic 15/75/0/45 degree screen angles, and previews any combination of
  inks through the shared OpenGL panel's layer checkboxes. **Analyze cost**
  plans each checked ink through the real converter pipeline and reports the
  file's x_theta/y_theta draw split plus the calibrated time; **Save 4 G-code
  files** writes one complete program per ink from a single save dialog. The
  main window gained a headless `analyze_program` API and a batch
  `export_program_set` writer, and generator tabs can declare
  `SELF_SCREENED = True` so the Fill patterns do not hatch the dots twice.
- Verification: 334 tests pass, including the new `test_cmyk_tab.py` and the
  updated tool-shell tests; a headless end-to-end run through the real window
  screened a test image (41 K marks) and planned 494 moves (x_theta 147 /
  y_theta 168, 632 G-code lines) with the normal r-theta solver; the emitted
  K-ink file passes `tools\check_gcode_motion.py --strict` (largest bed
  rotation 14.75 deg under the 15 deg cap, no bare G0 rotation);
  `python tools\docs_index.py --write` / `--check` pass.
- Struggle: the first pipeline design had the CMYK dots flowing back through
  the Convert Fill pass, which would have hatched every dot outline a second
  time; the explicit `SELF_SCREENED` contract fixed it. DrawingBotV3 could
  not be reused because its CMYK feature is premium/closed.
- Risk: nothing has been plotted on paper yet; four-ink registration is
  mechanical, and the OpenGL preview uses one colour for all visible inks, so
  the layer checkboxes are the identification method.
- Evidence: `WSW-20261007-001`;
  `docs/research/2026-10-07-cmyk-separation-prior-art.md`; `software/README.md`.
- Category: windows-software, cmyk, color-separation, generator-tabs, gcode,
  cost, x-theta, y-theta, plotter-art.

<a id="elog-20261004-terrain-outline-thinning"></a>
### 🟩 2026-10-04 - WINDOWS SOFTWARE/IMPLEMENTED - terrain stops stacking on outlines

- Request: operator preview of a CAD-style drawing - "seems like its doing too
  much on outlines" - with every outline drawn as a thick band of near-coincident
  terrain contours.
- Change: the image-tone terrain's level ladder now spans the ink's own tone
  range with at least six bands (so thin strokes are never lost between rungs),
  and a separation pass drops any line that would come closer than half the
  requested `Fill spacing` to a line already placed, longest line first. A hard
  edge is traced once or twice; a soft gradient keeps its shading. A synthetic
  900 x 700 drawing now traces one contour per stroke instead of a band per
  stroke.
- Calibration effect: thinning removes ink, so the portrait's whole-image
  average gap at a 4 mm setting rises from 4.2 mm to 5.7 mm; the fill log now
  says lines closer than half the spacing are skipped instead of claiming the
  drawn average equals the setting.
- Verification: 205 tests pass, including a cliff case (a dark disc keeps <= 3
  lines where the unthinned extraction draws 6) and a thin-stroke case (four
  2 px strokes each keep 1-2 lines). The 4 mm portrait program (825 contours /
  22,834 lines) passes `tools\check_gcode_motion.py --strict`.
- Struggle: the first thinning compared a contour with itself and chopped lines
  into 8 mm dashes; darkest-first ordering let noise specks suppress real
  lines; and a self-calibrating separation measured from the undecimated length
  under-thinned drawings. The final rule is fixed half-spacing, longest-first,
  one level judged as a unit.
- Risk: thinning lightens photos and lightens outline-heavy art more; lower
  `Fill spacing` to compensate. Thin strokes are traced as narrow loops rather
  than single centrelines. Still not plotted on paper.
- Evidence: `WSW-20261004-004`; `software/README.md`; `docs/HANDOFF.md`.
- Category: windows-software, software, fill, shading, terrain, topographic,
  image-tone, plotter-art.

<a id="elog-20261004-terrain-follows-the-photo-shading"></a>
### 🟩 2026-10-04 - WINDOWS SOFTWARE/IMPLEMENTED - terrain follows the photo's shading

- Request: operator feedback on a real portrait - "compared to
  momandbennett.jpg it seems that the terrain mapping is verry random based on
  the shading" - with the plotted preview showing the synthetic field's swirls
  ignoring the faces.
- Change: on image tone the `terrain` fill's elevation is now the photo's own
  darkness, so the contour lines trace the picture (a topographic portrait);
  dark pixels are high ground, a blown-out sky stays blank, and flat SVG shapes
  keep the synthetic height field because they have no tone gradient inside an
  element to trace.
- Calibration: the level interval is sized from the image's mean tone gradient
  magnitude over its inked area, so `Fill spacing mm` means the average gap
  between lines. Measured 4.07 mm and 2.05 mm achieved for 4 mm and 2 mm
  requests on the portrait, and a linear ramp draws exactly `spacing` apart.
  `Terrain size mm` is the smoothing radius on image tone (0 = half the fill
  spacing); `Shade levels` does not apply.
- Implementation: a new `tone_terrain_contours` in `converter_core/shading.py`
  with shared marching-squares, grid-geometry, blur and chaining helpers; the
  Qt image-tone branch samples on pixel centres (the outer pixel row otherwise
  drew a rectangle of contours around the artwork). `GEOMETRY_VERSION` is
  `2.6-tone-terrain`.
- Verification: 204 tests pass, including new tone-terrain unit tests (ramp
  gaps, disc edge, flat field, smoothing, determinism) and a real Qt ramp test.
  The 4 mm portrait program (402 contours / 27,410 lines) passes
  `tools\check_gcode_motion.py --strict`.
- Struggle: the first gradient metric averaged `|dx|` and `|dy|` and buried a
  1.57x error in a fitted factor; a pure ramp exposed it. Normalising over
  sloped cells instead then made hard-edged art draw nothing, so the average
  is over the inked area.
- Risk: flat tone draws no contours by construction (a map plateau), and a hard
  tone edge stacks levels into a dense cliff band. Not yet plotted on paper.
- Evidence: `WSW-20261004-003`; `software/README.md`; `docs/HANDOFF.md`.
- Category: windows-software, software, fill, shading, terrain, topographic,
  image-tone, plotter-art.

<a id="elog-20261004-terrain-topographic-contour-fill"></a>
### 🟩 2026-10-04 - WINDOWS SOFTWARE/IMPLEMENTED - terrain (topographic contour) fill

- Request: "i want to use a propper terrain pattern for shading instead of the
  concentric fill."
- Change: a new `Fill pattern` value, `terrain`, fills a region with the
  contour lines of a deterministic fractal height field - a topographic map of
  hills - rather than `concentric`'s insets of the region's own outline.
  `Fill spacing` is the contour pitch (calibrated so the average line pitch
  equals it), `Terrain size mm` is the hill width (0 follows `Fill spacing x
  8`), and tone darkens the fill by tightening the contour interval through
  `Shade levels`, in both the vector path and the Qt image-tone path.
- Implementation: `converter_core/shading.py` grows the terrain field and a
  marching-squares extractor that chains its level sets into long polylines
  (one pen stroke per contour); `geometry.py` clips them to the region and
  dispatches the pattern; `settings.py` registers the value, label, aliases and
  the new `Terrain size mm` field; `qt_svg_to_gcode.pyw` draws one contour
  interval per shade layer in the photo path. `GEOMETRY_VERSION` is
  `2.5-terrain-fill`.
- Verification: 7 new `TerrainTests` cases plus an image-tone tone-following
  case; the full suite is 198 tests, all passing. On
  `samples/svg/kindergarten-house-sun.svg` at `Fill spacing 4`, the terrain
  clips to the house and sun in 0.33 s (154 contours / 7,071 G-code lines). A
  900 x 700 photo takes 3.0 s at 4 mm and 5.5 s at 2 mm (`Shade levels 4`).
- Struggle: the first ladder ignored the three-octave field's gentler slope and
  drew ~1.8x too sparse; the measured 0.55 calibration makes the average pitch
  match `Fill spacing` across hill sizes. A power-of-two nested ladder was
  rejected because it doubles density per shade level and paints the dark half
  of a photo solid. Profiling found the noise function's nested closure
  dominating the 2 mm photo build; inlining it and sharing per-axis grid
  coordinates (also making chaining keys bit-identical) cut 6.9 s to 5.5 s.
- Risk: on-screen geometry is verified, but the pattern has not been plotted on
  paper; the darkest tone at `Shade levels 4` draws at `Fill spacing / 2`, and
  the achieved ink density at that pitch is unmeasured.
- Evidence: `WSW-20261004-002`; `software/README.md`; `docs/HANDOFF.md`.
- Category: windows-software, software, fill, shading, terrain, topographic,
  image-tone, plotter-art, generative.

<a id="elog-20261004-gp27-handshake-and-recover-default-on"></a>
### 🟩 2026-10-04 - WINDOWS SOFTWARE/IMPLEMENTED - GP27 handshake and recover default on

- Request: "i am always using these two. make them default checked", showing
  the **Wait for GP27 toolhead ready** and **Lift pen and continue if the GP27
  handshake times out** Pen checkboxes.
- Change: `toolhead_status_handshake` and `toolhead_handshake_recover` default
  to `true` in both the core settings and the Qt checkbox seeds. A default
  program now emits `G65 P115 Q0/Q1` with the `W2`/`W1` recover arguments
  around every M3/M5 transition instead of the fixed `G4` dwells.
- Reason: the operator runs every job with both options armed; this reverses
  the 2026-09-27 opt-in restore now that F-05A has passed (2026-09-29,
  `RPSW-20260929-002`) and the owner accepts the residual risk.
- Verification: 26 `test_theta_feed.py` tests pass, including a new
  unchecked-fallback test; the full suite is 190 tests, all passing; a default
  program's four handshake lines are pinned exactly.
- Risk: default programs depend on `P115.macro`, the GP27/U3-to-`PRB` wiring,
  and the toolhead's `GP27_NORMAL_STATUS_ENABLED`/`GP27_TRANSITION_LOW_MS`. The
  roughly hourly `error[39]` seen in real printing is still unexplained; with
  recover on it becomes a lifted pen plus a console warning, and a missed `M3`
  draws that stroke in the air.
- Evidence: `WSW-20261004-001`; `software/README.md`;
  `docs/integration/INTERFACES.md`.
- Next action: keep watching the console for `P115 WARNING` during the next
  full sheet and record whether the intermittent timeout recurs.

<a id="elog-20261003-stipple-halftone-and-single-line-photo-shading"></a>
### 🟩 2026-10-03 - WINDOWS SOFTWARE/IMPLEMENTED - stipple, halftone and single-line photo shading

- Request: "implement some of the most popular ways of doing this ... several
  means of doing shading on images i import jpg, png", referring to
  reddit/r/plotterart.
- Change: three new `Fill pattern` values for imported photos - `stipple`
  (blue-noise dot density), `halftone` (variable dot radius), and `tsp`
  (stipple points walked nearest-neighbour into one continuous line). They
  share `Dot spacing mm` as the pitch and are deterministic, so the same photo
  marks identically on every preview and save.
- Implementation: a new image-agnostic `converter_core/shading.py` owns the
  generators (bounds + `inside(x, y)` + `darkness(x, y)`), reused by the vector
  fill path and the Qt image-tone path. Tone drives density/radius/path directly,
  so the three patterns ignore `Shade levels` the same way `sine_gradient`
  does.
- Verification: the new `test_shading.py` cases (17) plus image-tone
  integration coverage in `test_raster_import.py`, including a 1200 x 900 photo
  through the full fit-and-scale pipeline; the full suite is 189 tests, all
  passing.
- Struggle: the nearest-neighbour grid's first search-radius used the wrong
  sign and collapsed `tsp` to one point; corrected to the Chebyshev distance to
  the grid bounding box. The first stipple dots were dashes sized as a fraction
  of the fill spacing, so `apply_geometry_settings` dropped every one of them
  as a sub-pen-width sliver on a bed-filling photo (empty program); dots are now
  closed circles sized on paper (half the pen tip or 0.25 mm radius) and the
  vector path re-chains clipped dot edges before filtering.
- Risk: `tsp` is a greedy tour, not optimal, and none of the three has been
  plotted on paper yet. Stipple dots have a ~0.5 mm minimum size, so finer
  marks need a finer pen rather than a smaller pitch.
- Evidence: `WSW-20261003-001`; `software/README.md`.
- Category: windows-software, software, plotter-art, fill, shading, stipple,
  halftone, tsp, image-tone.
- Next action: plot one stipple, one halftone and one single-line test sheet and
  record the on-paper density reading.

<a id="elog-20261002-the-kaleidoscope-app-gains-an-independent-maps-tab"></a>
### 🟩 2026-10-02 - WINDOWS SOFTWARE/IMPLEMENTED - the kaleidoscope app gains an independent Maps tab

- Request: "i want to add github user piebro plotting-maps to my kaleidoscope
  app in a second tab", clarified as "a separate plotting function within the
  app, a separate tab" - not a kaleidoscope mode.
- Change: the window's central widget is now a `QTabWidget` with the existing
  **Kaleidoscope** tab and a new **Maps** tab. The map tool saves an ordinary
  SVG through its own save dialog and never touches the kaleidoscope source,
  design, settings or G-code.
- Vendoring: `software/plotting_maps/` pins upstream `b5a510d` (index.html,
  MIT licence, d3 7.9.0, proj4js 2.9.2). Three local changes make the page
  offline and private: `vendor/` script paths, Plausible analytics removed,
  and the 5.9 MB demo `map.osm` fetch dropped. Provenance, hashes and the
  update recipe are in `software/plotting_maps/README.md`.
- Why not the live site: the tab would stop working offline and would load the
  author's analytics into a desktop app. Why not a local HTTP server: the only
  origin-dependent feature is the demo fetch, which is not vendored; `file://`
  loads the page and its Blob download fine, without a listener or a possible
  firewall prompt.
- Verification: the full suite is 170 tests, all passing, including three new
  `test_maps_tab.py` cases (tab structure, lazy web view, no CDN/analytics in
  the page). An offscreen run of the real window loaded the page, rendered a
  synthetic four-node OSM way to one `<path>`, and round-tripped
  `downloadSVG()` through the save handler to a valid `300mm` SVG. `node
  --check` passed on the page script.
- Not yet verified: a real Overpass/osm.org export and a plotted sheet. The
  page needs the `<bounds>` element those exports carry.
- Risk: Qt WebEngine adds a Chromium runtime and helper process. It is created
  only when the tab is first opened, and the app degrades to an explanatory
  label when WebEngine is not installed.
- Evidence: `WSW-20261002-001`; `software/plotting_maps/README.md`.
- Category: windows-software, software, maps, openstreetmap, webengine,
  documentation.
- Next action: open the Maps tab on the machine, run one real OSM export end
  to end, and record the plotted result as a lab note if it is used on paper.

<a id="elog-20261002-fed-travel-for-the-heavy-axis"></a>
### 🟩 2026-10-02 - WINDOWS SOFTWARE/IMPLEMENTED - pen-up travel is fed, so the heavy axis never sees a rapid

- Prompt: "like i said, the weight on the y motor is SIGNIFICANTLY MORE than the
  other two motors, and requires somewhere on the neighborhood of 20x more
  torque". At 20x, the motion that matters is the one the converter did not
  control: `G0` pen-up travel. A rapid ignores the program's `F` word and runs at
  `$110`/`$111`, which was 20000 mm/min (333 mm/s) and is now 8000 (133 mm/s),
  while the preview, the time estimate and the `Travel rate` field all modelled
  3000 mm/min (50 mm/s). The end-of-program park was the same story, 250 mm of Y.
- Change: `plan_travel_move` now always returns a feed plan, and every pen-up
  move - the opening move, every between-contour travel and the park - is
  emitted as `G1 ... F<rate>`, never `G0`. Pure X/Y travel runs at `Travel rate`;
  a travel that also rotates the bed keeps the A cap as its limit, so its `F` is
  the coordinated rate over a path that counts A motor degrees as millimetres.
  The preview builder emits the same strings and durations, so the estimate and
  the file finally agree.
- Measured on the 461-contour kaleidoscope mandala: 461 travel moves, feeds 2890
  to 15000 (median exactly the 3000 travel rate), none below 100 mm/min, no bare
  `G0` motion line apart from the inert `G0 F3000` preamble, and the park now
  `G53 G1 X-10 Y-436 F3000`. On `ben.gcode`'s travel distances the change costs
  42 s -> 44 s of travel inside a 107-minute job.
- Bug found and fixed on the way: 454 of those 461 travels are zero-length (a
  contour that starts where the last one ended), which produced `F0` in the first
  cut. A zero-length travel now carries `Travel rate`, so the file never contains
  `F0`.
- Why it matters beyond the heavy axis: the 2026-09-30 gantry crash into the -Y
  end happened during a rapid. Every pen-up move now runs at a rate the operator
  chose and the preview predicts.
- Verification: 167 tests pass, including the updated preamble, opening-travel
  and park assertions.
- Evidence: `software/README.md`; `software/converter_core/kinematics.py`;
  `software/converter_core/gcode.py`.
- Category: windows-software, kinematics, gcode, heavy-axis, safety
- Next action: set `Travel rate` deliberately as the gantry's travel ceiling now
  that it is the rate the machine actually runs, and check on the next plot that
  the Y axis is no longer the loudest thing in the job.

<a id="elog-20261002-raise-the-m5-clearance-pulse-to-70-ms"></a>
### 🟨 2026-10-02 - RP23CNC SOFTWARE/IMPLEMENTED - raise the M5 clearance pulse to 70 ms

- Request: the operator reported concentric drag marks outside the print and
  attributed them to insufficient `M5` distance, asked for the current value,
  then directed "lets change to 70ms".
- Change: `PEN_CLEAR_EXTRA_LIFT_MS` 57 -> 70 ms in `toolhead_config.h`. The two
  stale "100 ms clearance" comments in `pressure_controller.cpp` now reference
  the constant. `PEN_CLEAR_VALID` stays true.
- Why: 70 ms targets about 1.2 mm at the E-09F 1.75 mm per 100 ms rate, between
  the reduced ~1 mm target and the larger 100 ms value the machine ran before
  2026-09-23. The T-01H measurement and the derivation disagree (1.75 mm vs
  ~1 mm for 57 ms), so the installed gap is the uncertain quantity.
- Safety: the clearance state stops immediately if GP2 asserts, and 70 ms is
  well inside the 1800 ms release timeout, so the longer pulse cannot reach the
  home switch. Release, debounce, and the fresh clear-state tare are unchanged.
- Verification: compiled for `rp2040:rp2040:sparkfun_promicrorp2350`;
  `python tools\docs_index.py --write` and `--check` pass. Hardware
  re-verification is open: no scale reading or no-drag print run was possible
  in this session, so the 70 ms gap is an estimate.
- Evidence: `RPSW-20261002-001`; `2026-09-25-t-01h-clearance-confirmed-across-print-runs`;
  `2026-09-23-reduce-m5-clearance-air-gap`.
- Category: rp23cnc-software, firmware, hardware, m5, pen-clear, clearance,
  toolhead, drag.
- Next action: re-run the T-01H-style no-drag check with the pen-tip gap
  measured directly, record it as a lab note, then keep 70 ms or adjust.

<a id="elog-20261002-tolerance-was-the-row-drift"></a>
### 🟩 2026-10-02 - WINDOWS SOFTWARE/MEASURED - the old programs were commanded to overlap their rows

- Request: "was the issue acceleration all along?" with a photograph of the new
  print, followed by "i also had set the tolerance to .15" - a sixth change in
  the same batch.
- Answer: no. Measuring the programs that produced the bad prints with
  `tools/check_gcode_motion.py` (worst commanded bed-path bow, from the file
  alone) gives `mom.gcode` 1.908 mm at 18 mm radius (`fallback` strategy),
  `kaleidoscope1.gcode` 1.599 mm at 165 mm, `mandala1.gcode` 1.232 mm at 100 mm,
  `washington.gcode` 0.310 mm, and a re-saved `ben.gcode` 0.020 mm. Against a
  2 mm row pitch those are 95 %, 80 %, 62 %, 16 % and 1 % of a pitch - the older
  prints were *commanded* to let rows wander most of the way into their
  neighbours, which is exactly the original complaint and is a converter
  setting, not the machine.
- Tolerance scaling on a kaleidoscope-style mandala: 0.690 mm bow at
  `Tolerance 1.0`, 0.345 at 0.5, 0.230 at 0.25, 0.148 at 0.15, 0.100 at 0.1, for
  18,479 -> 18,506 emitted moves - 0.15 % more. Tightening it is nearly free
  because only the moves that bow get split. The operator is now running 0.15.
- Failure modes now separated, each with its own number: rows drifting or
  converging = commanded bow, bounded by `Tolerance`; the fan at the bed centre =
  the huge sweeps the planner used to command there (46.6 deg inside one move at
  r < 9 mm), now parked by the bed-step guard; a whole-pattern shift = lost steps
  from the impossible A rate (1333 motor deg/s demanded), now capped at 15000
  motor deg/min and verified by the circle test. The A *acceleration* change
  (6000 -> 3000) remains precautionary: it addresses belt wind-up, whose symptom
  - distorted, asymmetric crests that recover - has never been observed here.
- Status of the batch, honestly: the new print is clean, but six things changed
  at once (the bed-step guard, the A rate, the A acceleration, the Y rate and
  acceleration, the axis-centre correction and the tolerance), so the clean sheet
  proves the batch, not any single change. The tolerance evidence above is the
  one attribution that does not need more paper, because it comes from the old
  files themselves.
- Evidence: `WSW-20261001-001` (extended with the table),
  `samples/gcode/{mom,kaleidoscope1,mandala1,washington}.gcode`.
- Category: windows-software, tolerance, fill, kinematics, diagnosis
- Next action: keep `Tolerance` at 0.1-0.15; if a single-change attribution is
  ever wanted, `Max bed step deg = 180` disables the parking guard in one field
  and one sheet, and the rate/acceleration changes can then be judged against it.

<a id="elog-20261001-axis-centre-correction"></a>
### 🟩 2026-10-01 20:05:12 -0500 - RP23CNC SOFTWARE/IMPLEMENTED - P100 gains an axis-centre correction (+1.25 mm X)

- Request chain: "my magnetic homing was off by 1.25mm too far to the -x, how do
  i fix this in perpetuity" -> "we need to add -1.25mm in the x direction for the
  offset" -> "oops. POSITIVE X not negative".
- Change: `P100.macro` gains `#<axis_center_correction_x> = 1.25` and
  `#<axis_center_correction_y> = 0.0`, applied as
  `G10 L20 P1 X[[#<sensor_to_pen_x> - #<axis_center_correction_x>]] Y[[#<sensor_to_pen_y> - #<axis_center_correction_y>]]`.
  The constants state how far the registered origin must move to sit on the
  bed's true rotation axis, and they are subtracted because the registered
  origin is the centroid minus the written value. They stay separate from
  `sensor_to_pen` so a future calibration does not enter a magnet error as pen
  geometry. `P103.macro` mirrors the initialization and carries them too.
- Sign gotcha: the first draft *added* the constant. Deriving from the
  validator's own model (`origin = centroid - written`) and the 2026-09-11
  registration evidence showed that would move the origin the wrong way. The
  write subtracts; if the cross test separates the crosses further, the
  constant's sign is inverted.
- Guards: `tools/validate_homing_macro.py` now requires the constants and the new
  write form. A new `tools/check_macros.py` parse-checks every macro - one-line
  comments with no nesting, balanced `[]` expressions, closed `if`/`while`/`sub`
  - and it immediately caught a nested-parenthesis comment written during this
  change, the same defect class that made ioSender refuse the repeatability file.
  Two stale validator expectations were also corrected: P112 `a_expected_spacing`
  4320 -> 4332 and `a_spacing_tolerance` 15 -> 10, both left over from before the
  2026-09-30 ratio work, which means the validator had not been re-run since.
- Acceptance: `G65 P113`, then `samples/gcode/center-registration-check.gcode` -
  a cross at `G54 X0 Y0`, half a bed revolution, the same cross again; the
  crosses must coincide, and a gap is twice the residual off-axis error. Pending
  on the bench. The attribution test (`G65 P100 Q5` at A0 and A180, comparing the
  centroids it prints) decides whether the 1.25 belongs in the axis-centre
  constant or in `sensor_to_pen_x`.
- Also recorded: the `sensor_to_pen` comment says "pen minus TMAG" while the
  verified frame behaves as "TMAG minus pen"; and
  `HOMING_AND_MAGNETIC_CALIBRATION.md` says `(0.000, -30.100)` against the
  macro's `-29.4892`. Both need reconciling with a fresh measurement.
- Evidence: `RPSW-20261001-002`;
  `docs/report/lab-notes/2026-10-01-axis-centre-correction.md`.
- Category: rp23cnc-software, hardware, grblhal, macro, registration, calibration
- Next action: upload the revised macros, run `G65 P113` plus the cross program,
  then the two-survey attribution test, and record which side of the chain owns
  the 1.25 mm.
- **Verified the same day, by a quicker equivalent.** Instead of plotting the two
  crosses, the operator put a magnet directly underneath the lifted pen and
  rotated the bed: it stayed perfectly centred ("im happy with those results").
  That is the same acceptance condition - a magnet at the pen's position rides
  the rotation axis only if that position is the axis - and it needs no paper, so
  it is now the recommended first check in the macros README. The two-survey
  attribution test was deliberately skipped; whether the 1.25 mm is an off-axis
  centre magnet or a wrong pen/TMAG X remains the only open item in this chain,
  and it matters only if the magnet is re-seated or the offset re-measured.
- A-rate settled at 15000: after the 8000 excursion the operator set `$113` to
  **15000 motor deg/min** (250 motor deg/s, 20.8 bed deg/s at the 12:1 bed) -
  inside the 27.7 bed deg/s that the circle test verified, with margin. The
  converter's matching assumption moved from 20000 to 15000 in the same session,
  so the preamble of every program now prints `(A limits assumed 15000 motor
  deg/min, 3000 motor deg/s^2)` and can be compared with `$$`. Cost: one bed
  re-registration spin is 17.3 s instead of 13.0 (about +2 minutes over the 30
  spins in a photo fill). The A repeatability sample was regenerated at F15000 so
  its label matches what the controller will actually run. Current controller
  values are recorded in `firmware/grblhal/config/machine-settings.md`:
  `$113=15000`, `$123=3000`, `$111=8000`, `$121=1000`, `$110=20000`,
  `$120=1500`.

<a id="elog-20261001-a-rate-limit-20000"></a>
### 🟩 2026-10-01 13:05:44 -0500 - RP23CNC SOFTWARE/HARDWARE - A max rate lowered to what the bed can hold

- Action: `$113` changed from `80000.000` to `20000.000` motor deg/min on the
  RP23CNC; `$123` left at `6000.000` motor deg/s^2.
- Reason: the retired value is 1333 motor deg/s = 110.8 bed deg/s through the
  12.03324:1 bed, about 21 m/min of pen surface speed at the 185 mm rim - as
  fast as the X/Y rapids, and far beyond what the bed holds. `ben.gcode` was
  asking for 1333 motor deg/s in single drawing moves at radii of 0.35-9.1 mm
  (up to 561 motor deg, 46.6 bed deg, in one move) and unwinding a whole bed
  revolution as a `G0` rapid at each `theta_wrap` re-registration. The stepper
  stalled, the stroke being drawn bent, and every contour after it rotated -
  the fan of rows around the bed centre in the reported print. The converter
  side of the fix is `WSW-20261001-010`; this closes the controller side.
- Verification (software/settings): a 109-key comparison of the `$$` dumps
  before and after shows `$113 80000.000 -> 20000.000` as the only difference,
  and the value survived a power cycle. `$103 = 4.44444` steps per A unit x
  4331.9664 motor deg per bed revolution = 19,253 steps per bed revolution,
  matching the documented A calibration. 165 converter tests pass.
- Open: the physical acceptance test - draw a reference line, run
  `G91 G1 A4331.9664 F20000` and back, redraw, and confirm the marks coincide -
  and the optional `theta-calibration.gcode` ratio check. The roadmap item stays
  unchecked until that passes.
- **Acceptance test passed (2026-10-01).** `samples/gcode/a-repeatability-test.gcode`
  (generated by `tools/make_a_repeatability_test.py`, which uses the converter's
  own pen, dwell, travel and park contract) ran on paper: a radial tick, then two
  bed revolutions out and two back with the pen down at `F20000`, then the tick
  again, at r = 100 mm and r = 160 mm. The operator reports both stations as
  **perfect circles** - the pen rejoined its own line after eight revolutions of
  bed travel at each radius, and the ticks coincide. The A axis holds position at
  20000 motor deg/min over 104 s of continuous rotation, so the settings change
  is verified and the first attempt at the file was fixed on the way: ioSender
  rejected a wrapped G-code comment, and the generator now keeps every comment on
  one line and validates the file before writing it.
- Boundary: every rapid that includes A is now slower (one bed revolution is
  about 13 s instead of about 2 s). If the bed still loses position at
  20000/6000, lower `$113` in steps and repeat the mark test.
- Kaleidoscope: "the most recent change needs to be applied to kaleidoscope.bat
  as well". It already is - that app builds its programs with
  `converter.Settings()` + `plan_program` + `contours_to_gcode` and has no
  kinematics of its own, so it inherits the guard. Verified on a generated
  461-contour design (seed 83382, intricacy 10): worst bed step 175.9 of an
  180.5 motor deg limit, worst A rate 333.3 of 333.3 motor deg/s, no bare `G0`
  carrying rotation. What was missing was visibility: the window now logs
  `Converter core <version>: A-axis guard active ...` at startup and writes the
  same line to `kaleidoscope_debug.log`, so an instance opened before a core
  change can be told from a current one. A regression test pins the contract.
- Follow-up on the step cap: "i think 15 degrees might be too much ... even
  though it's less than 15 degrees it still caused print defects. would it be a
  problem to change it to 10 degrees instead of 15?" Two things came out of it.
  The cap is now a **setting** (`Max bed step deg`, default 10, in the Theta
  kinematics group, `0` allowed) and a **hard limit** - previously it only made
  the parked bed a candidate, and a cheaper rotating option could still win, so
  the guarantee in the docs was not actually enforced. Measured on a 461-contour
  mandala: largest drawing step 14.62 / 9.92 / 5.00 deg at caps 15 / 10 / 5,
  with total bed rotation 30.1 / 51.6 / 31.9 revolutions - so lowering the cap
  bounds each move but does not monotonically reduce the bed's total motion.
  The main app now logs the worst commanded bed-path deviation, its radius and
  its strategy after each preview, which is the number that separates a
  tolerance-driven bow from a junction blob or a creeping sheet.
- Cap default settled back at **15** on the operator's request: "if the 15 degree
  was never running in the fix, put it back to 15 degrees so i can test that
  first". Correct - the earlier "defects under 15 deg" report came from a build
  where the cap was only a soft preference and the A rate was still 80000 motor
  deg/min, so 15 degrees with the guard enforced has never been on paper. 15 is
  also the cheaper setting (30 bed revolutions versus 52 on the test mandala),
  which makes it the right first test; 10 and 5 stay one field away. Conveniently
  the operator's existing `ben.gcode` already *is* a 15 deg, guard-active file
  (14.90 deg largest drawing step, 333 motor deg/s peak, 30 fed re-registrations,
  no rapids, 0.025 mm bow), so it can be plotted unchanged as the first test.
- Heavy-axis consideration: "the Y motor is the motor that has to move the most
  weight. like significantly more weight than the other two axes". That changes
  where to look for the rest of the drift. Numbers: the bed amplifies error by
  radius (one A microstep moves the paper 33 um at r = 100 mm, 60 um at the rim),
  while one X/Y microstep is 12.5 um at any radius - so A is the *sensitive*
  axis but Y is the *loaded* one, and on Y only a stall (not a step) is visible.
  Where Y is loaded hardest is the pen-up travel: the converter emits `G0`, and
  grblHAL ignores the `F` word on a rapid, so those travels run at `$111`
  (20000 mm/min = 333 mm/s) rather than the 3000 mm/min the preview models - a
  6.7x mismatch on the heaviest axis, and a slip there is silent at the time and
  shifts everything drawn after it, the same signature as the A stall. Also
  noted: parking the bed (the A guard) trades bed rotation for gantry travel, so
  a Y-limited machine pays more of the guard's cost than a bed-limited one.
- New measurement for it: `tools/make_xy_repeatability_test.py` writes
  `samples/gcode/y-repeatability-test.gcode` - a tick across the axis, five fed
  runs out and back at 3000 / 6000 / 12000 / 20000 mm/min with the pen up, and
  the tick again per rung. Ticks that coincide mean no slip at that rate; a gap
  along the axis is the lost motion, and the top rung reproduces what a real
  `G0` travel does today. Roadmap item: verify the heavy gantry axis under load.
- A acceleration, the third lever: "what about the a axis acceleration? is there
  a chance it is contributing?" Yes, plausibly, and it is a different failure
  mode from the rate one. `$123=6000` motor deg/s² is 8.7 rad/s² at the bed =
  ~1.1 N·m for a 5 kg platter (0.09 N·m at the motor) and 3.4 N·m for 12 kg
  (0.28 N·m) against a NEMA17's ~0.4 N·m holding torque and less at speed; a
  slack belt converts the leftover into wind-up *before* the motor stalls. Rate
  too high loses steps and shifts everything after (permanent); acceleration too
  high distorts the stroke under load and recovers (transient) - which is why
  the A repeatability test read clean, since an out-and-back cancels symmetric
  error. Operator is lowering `$123` to 3000 motor deg/s² together with
  `$111` to 8000 mm/min, on limited paper; the converter's matching
  `ThetaControllerLimits.max_acceleration_deg_s2` moves to 3000 in the same
  session so its feeds do not ask for more than the controller will give.
- Evidence: `RPSW-20261001-001`;
  `docs/report/lab-notes/2026-10-01-theta-a-rate-limit-lowering.md`;
  `firmware/grblhal/config/machine-settings.md`.
- Category: rp23cnc-software, hardware, grblhal, settings, theta, drift
- Next action: run the mark test, then plot the same artwork and check that the
  rows stay 2 mm apart and parallel through the bed centre.

<a id="elog-20261001-theta-centre-sweep-limits"></a>
### 🟩 2026-10-01 12:31:07 -0500 - WINDOWS SOFTWARE/HARDWARE - theta: no bed sweep the machine cannot follow

- Report chain: "the waveforms are supposed to be evenly spaced, but they're
  tending to overlap ... might have something to do with the theta"; "the bed
  rotated around 180 degrees as it approached the center of the bed, it was
  printing one of the sine waves and the straight path of the sine wave bent as
  the bed turned"; then the wide and close-up photographs of the finished plot
  showing the rows fanned around the bed centre.
- Diagnosis, from reconstructing all 321,587 cuts of `samples/gcode/ben.gcode`
  into bed coordinates: the rows are exactly 2.000 mm apart and never cross as
  commanded, so the file is even and the machine is being asked for motion it
  cannot execute. 64 drawing moves rotate the bed more than 60 motor deg each,
  up to **561 motor deg (46.6 bed deg) in one move**, all at radii 0.35-9.1 mm;
  the largest A rate demanded is **1333 motor deg/s (111 bed deg/s)**, which is
  the converter's assumed 80,000 motor deg/min cap being hit; and one pen-up
  move carries a **full 4332 motor deg revolution as a `G0` rapid**, which is
  `theta_wrap` re-registering the bed. A lagging bed bends the stroke being drawn
  and rotates every contour after it - the fan around the centre, and the drift
  into neighbouring rows before it.
- Change: (1) a parked-bed candidate is offered when a segment's axis-lock
  solution would rotate more than `MAX_BED_STEP_DEG` (15 deg) or when no
  axis-lock root exists at all - the bed-centre singularity - and the usual cost
  picks between it and the rotating options; (2) `max_rate_deg_min` drops to
  20,000 (27.7 bed deg/s, the 700 mm/min tangential limit at a 25 mm radius)
  from 80,000; (3) pen-up moves that rotate the bed are emitted as
  `G1 ... F... (travel)`, never a bare `G0`, so a whole-revolution
  re-registration is fed at a rate the A axis can hold.
- Measurement on a local reproduction (96 mm dark disc centred on the bed
  centre, `Fill spacing 2`, `sine_gradient`): worst drawing A rate 1333 -> 333
  motor deg/s, drawing moves over 200 motor deg/s 2051 -> 1933 (all at the new
  cap), moves rotating more than 30 motor deg in one `G1` 100 -> 37, and bare
  `G0` moves carrying rotation 1 -> 0.
- Verification: 165 tests pass, including a new centre-fill contract test (no
  move over one safe bed step, no move over the assumed A rate, no `G0` carrying
  rotation). The two M-06 diagnostic tests were rewritten: they now assert the
  same limits on the radius sweep and the XY-theta lettering, whose
  centre-crossing strokes park the bed by design.
- Rejected on the way: ranking candidates by estimated time everywhere - it
  parks the bed for nearly all in-disc artwork and silently switches the
  rotating-bed feature off, which the M-06 diagnostics exist to catch.
- Machine-side follow-up: lower `$113`/`$123` to match 20,000 motor deg/min, or
  controller rapids (jog, home, and pure-X/Y `G0` travel) keep the old rate.
  Recorded in the roadmap.
- Evidence: `WSW-20261001-010`;
  `docs/changes/windows-software/2026/2026-10-01-theta-centre-sweep-and-travel-limits.md`.
- Category: windows-software, hardware, theta, drift, safety
- Next action: re-plot the same artwork and check the bed centre - the rows
  there must stay 2 mm apart and parallel - then set `$113`/`$123` on the
  controller and repeat with the bed rotation forced (`Theta mode = x_theta`).

<a id="elog-20261001-squiggle-density"></a>
### 🟩 2026-10-01 11:31:05 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - sine gradient matches SquiggleDraw: tone drives the wiggle rate too

- Report: "these are just equally sized sine waves that ignore the gradient"
  with a preview of the traced SVG, then a pointer to
  `beardicus/awesome-plotters` and "squiggle draw does what im wanting".
- Source check: `gwygonik/SquiggleDraw` accumulates phase from brightness
  (`float df = z/xsmooth; phase += df;`) and takes the crest from the same value
  (`r = z/ystep*ymult;`), where `z` is the pixel's darkness. The converter only
  had the crest half, and only in the image-tone path, so a shape fill drew one
  wavelength at one amplitude - exactly the uniform lattice reported.
- Change: `sine_gradient_region_contours` accumulates phase per sample with a
  tone-scaled increment, and the vector path (`fill_region_pattern_contours`
  through `parse_svg_geometry`/`element_contours`) scales the crest by the
  element's own darkness. New `Gradient wave density %` setting: 0 keeps one
  wavelength (the previous behaviour), 100 makes the darkest areas wiggle twice
  as fast as the lightest, 400 five times. `Shade levels` deliberately does not
  tighten the pitch for this pattern, because tone would then be counted twice.
- Measurement on the 1000 x 1000-unit worst case: tone 0.2 -> 1.0 across the
  row gives a crest of 0.4 -> 2.0 mm and a wiggle-rate ratio of 1.00 at density
  0 and 3.1 at density 400. On the requested photo at `Fill spacing 4`, the same
  73,996-point program builds in 0.37-0.42 s of geometry time for densities
  0/100/300; render checks `samples/preview/photo-squiggle-density{0,100,300}.png`
  (scratch) show the range from a clean amplitude portrait to heavy texture.
- Verification: 164 tests pass, including the new
  `test_density_follows_tone_into_the_wiggle_rate` (phase-modulation contract)
  and `test_vector_fill_tone_is_amplitude_not_density` (the shapes path keeps
  the requested pitch and varies only the crest).
- Boundary: the traced SVG is still the wrong input for this look. It is 273
  flat black paths, so its element tone is 1.0 everywhere and the waves stay
  uniform however the settings are set; the photo has the tone.
- Evidence: `WSW-20261001-004`;
  `docs/changes/windows-software/2026/2026-10-01-sine-gradient-fill.md`.
- Category: windows-software, fill, gradient, plotter-art
- Next action: plot the photo at density 0 and 100 and choose the default from
  the paper.

<a id="elog-20261001-auto-fit-measures-before-filling"></a>
### 🟩 2026-10-01 11:06:18 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - auto fit measures the artwork before it fills it

- Report: the same stall a second time, sidebar correct (`Fill spacing 4`,
  `gradient waves (sine_gradient)`, `Wave size 0`) and the build at 10 % after
  `Parsing SVG geometry | 49.6 s`. The raster fix from `WSW-20261001-008` did
  not cover it: this was an SVG.
- Diagnosis: the preview's auto fit read the artwork twice, and the *first* read
  built a full fill at whatever scale the Scale box still held - often 1.0 on a
  fresh session - before the fit discarded it. On a 3000 x 2000-unit artwork at
  `Fill spacing 4` that discarded pass is 4.5 million points, which is the
  fifty-second stall. Cost is `12 x width x height / spacing^2`, so it grows
  with the artwork's user units, not with the paper it finally occupies.
- Change: `load_contours(..., fill=False)` returns outlines only (no hatch, no
  tone fill), the cache key includes that flag, and the worker now measures,
  fits, then fills once at the fitted scale. A manual fit fills once and skips
  the measuring read. If the measuring read returns no contours at all - an SVG
  that is only an embedded photo - the fit falls back to the viewBox, which
  `artwork_bounds_mm` now supplies for rasters and SVGs alike. The stage line
  reads `Measuring the artwork` then `Building fill geometry`.
- Measurement, worst case (Scale box at 1.0, `Fit = Fill bed`): a 3000 x 2000
  unit gradient SVG now fits at 0.1295 and builds 61,660 points in 3.67 s end to
  end, where the discarded first pass alone was 4.5 M points; the photo case is
  unchanged at 73,996 points / 4.24 s.
- Verification: 161 tests pass, including the new
  `test_the_measuring_pass_is_outlines_only` contract (under 20 points measured
  where the filled read returns over 100,000). `docs_index --write/--check`
  pass.
- Boundary: an auto fit still parses twice by design; the measuring pass is
  bounded by element count rather than fill density. Artwork with no measurable
  outlines now fits to its viewBox, which is the rule a photo already follows.
- Evidence: `WSW-20261001-009`;
  `docs/changes/windows-software/2026/2026-10-01-auto-fit-measures-before-filling.md`.
- Category: windows-software, fill, performance, fit, interface
- Next action: rebuild the reported artwork and confirm the first build no
  longer fills at the stale scale, then decide whether a second geometry cache
  slot is worth keeping the measuring pass out of repeat builds.

<a id="elog-20261001-photo-raster-input"></a>
### 🟩 2026-10-01 10:44:52 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - a photo imports directly and plots as sine-wave tone

- Request: "i want to be able to import this jpg, make it black and white and
  maintain the gradients by using the sine wave approach", sent with a portrait
  photo.
- Change: `Browse` accepts `.jpg/.jpeg/.png/.bmp/.webp/.tif/.tiff/.gif` as well
  as `.svg`. A raster has no vector regions, so `resolve_fill_source` returns
  `tone` whatever the field says, `load_contours` skips the SVG parse, and
  `raster_shade_contours` feeds a `QImage` straight to the tone path with one
  view unit per source pixel (exact sampling, no renderer, 2400 px cap). Tone is
  luminance - `1 - (0.2126 R + 0.7152 G + 0.0722 B)` times alpha - so a colour
  photo becomes grey by the same rule a monochrome print would use, and under
  `gradient waves (sine_gradient)` that grey is the wave amplitude.
- Sizing fix: an auto fit has no outlines to measure, so
  `fitted_settings_for_image` sizes the artwork from the image bounds and the
  preview thread applies it *before* the fill is generated. The fill spacing is
  millimetres, so without that the first pass read a 4000-pixel photo at the
  scale left in the field and either exploded or let the artwork creep. The
  worker skips its usual second parse for rasters because the fit is already
  final.
- Result on the requested photo (`IMG_0514.JPG`, 773 x 1031, `Fit = Fill bed`):
  `Fill spacing 4` gives scale 0.3517, 92 contours, 73,996 points and a
  272 x 363 mm drawing in 4.0 s / 68,428 G-code lines; `Fill spacing 3` gives
  131,132 points and 7.2 s. Render check
  `samples/preview/photo-sine-gradient-4mm.png` (scratch) shows the face, the
  log and the shirt reading through wave amplitude.
- Verification: 159 tests pass, including the new
  `software/tests/test_raster_import.py` for the extensions, the forced tone
  source, the image fit (independent of the stale scale in the field) and the
  points-versus-area-over-spacing-squared contract.
- Boundary: a photo has tone almost everywhere, so with the 0.04 ink floor very
  little paper stays blank - the check prints a dense mesh with the subject read
  from amplitude, not from blank space. There is still no tone curve; if the
  plots read washed out, `Image gamma`/contrast is the next control.
- Evidence: `WSW-20261001-008`;
  `docs/changes/windows-software/2026/2026-10-01-photo-raster-input.md`.
- Category: windows-software, fill, tone, raster, photo, interface
- Next action: plot a photo at `Fill spacing 3` and `4` and judge whether the
  linear luminance curve needs a gamma control.

<a id="elog-20261001-image-tone-fill-spacing-units"></a>
### 🟩 2026-10-01 10:12:37 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - image-tone fill spacing is millimetres on paper

- Request: "what settings do i need to use to provide a time-reasonable
  render", sent with the sidebar showing `Fill spacing 2`, `Wave size 2`,
  `Fill pattern gradient waves (sine_gradient)` and a build stuck at
  `Parsing SVG geometry | 49.8 s`.
- Diagnosis: the tone path rasterises in SVG user units and the pipeline scales
  the contours by `settings.scale` afterwards, but it read `Fill spacing mm` as
  user units. On a 1000 x 700 unit design the sine fill is
  `12 x width x height / spacing^2` points, so `Fill spacing 2` built 1.64
  million points for a lattice that was then shrunk - the reported hang, and a
  quadratic error rather than a linear one. The vector path already converts.
- Change: `raster_shade_contours` divides the requested spacing by
  `settings.scale` once, at the top, so every tone pattern (`dots`, `circles`,
  `diamonds`, `hexagonal`, `triangular`, `waves`, `sine_gradient`, `gyroid`,
  `concentric` and the line families) fills at the requested paper pitch. On
  the reported artwork at the fitted scale of 0.37, `Fill spacing 4` drops from
  411,060 points / 2.25 s to 55,974 points / 0.30 s, and `2` from 1,644,240 /
  7.73 s to 225,860 / 1.30 s. At `Scale 1.0` the conversion is the identity, so
  an artwork already authored in millimetres is unchanged.
- Operator guidance recorded in `software/README.md`: spacing is the one
  control that matters (points fall with the square), 4-6 mm is the practical
  starting range for a 1000-unit artwork, `Shade levels` does not apply to
  `sine_gradient`, and `Fit = Manual` avoids the auto fit's second parse.
- Verification: 154 tests pass, including the new
  `software/tests/test_tone_fill_scale.py` (rows land 4.0 mm apart on paper at
  `Scale 0.5`, halving the scale quarters the points, halving the spacing
  quarters them again). `docs_index --write/--check` pass.
- Boundary: a tone fill on a non-millimetre viewBox is now coarser on paper
  than before, so a spacing tuned against the old behaviour needs to come down.
  `Raster px/unit` still counts user units while its tooltip says millimetres;
  recorded in the roadmap with the render check it needs.
- Evidence: `WSW-20261001-007`;
  `docs/changes/windows-software/2026/2026-10-01-image-tone-fill-spacing-units.md`.
- Category: windows-software, fill, tone, performance, units
- Next action: rebuild the reported artwork at `Fill spacing 4` and confirm the
  build time, then decide whether the tone raster resolution needs the same
  units conversion.

<a id="elog-20261001-ornament-spacing-control"></a>
### 🟩 2026-10-01 09:50:37 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - ornament spacing is a control, not a constant

- Request: "i dont know where or how im supposed to modify the wallpaper-like
  items" - the sparse default from `WSW-20261001-003` was a constant in
  `generative.py`, which is not reachable from `kaleidoscope.bat`.
- Change: `random_pattern(ornament_pitch=...)` takes the multiplier (clamped
  to `MIN_ORNAMENT_PITCH` 1.0 and `MAX_ORNAMENT_PITCH` 8.0, `None` = the 2.0
  module default) and threads it to the ornament layers only - `_studs()`,
  `_dots()`, `_rim()`, `_rosette()` and, through the family dispatch, the bead
  family. The app gains an `Ornament spacing` spin box under `Region overlay`
  (1.0-8.0, 0.1 steps, default 2.0), wired to the rebuild and saved in
  `kaleidoscope_settings.json`. `_density()` was not reused: it also thins the
  hatching inside the shapes.
- Verification: `OrnamentPitchTests` (default equals the constant, 1.0 > 2.0 >
  4.0 in contour count, clamping at both ends, radius respected at the
  extremes); the settings round trip now covers `ornament_pitch`; a new sidebar
  test builds the real window and shows 1.0 draws more contours than 4.0. For
  seed 83382 at intricacy 10 the mirrored design is 12,064 / 7,248 / 5,032
  contours at pitch 1.0 / 2.0 / 4.0 while the path only falls from 150,633 to
  126,310 mm. Renders `samples\preview\gen_ornament_pitch_1|2|4.png`. All
  fourteen test modules pass; `docs_index --write/--check` pass.
- Boundary: the control only bites in random-pattern mode; it stays enabled
  beside an imported artwork exactly as `Intricacy` and `Region overlay` do.
- Evidence: `WSW-20261001-006`.
- Category: windows-software, kaleidoscope, generative, interface
- Next action: sweep `Ornament spacing` with `Seed` on the plotter PC and keep
  the value the operator settles on in `kaleidoscope_settings.json`.

<a id="elog-20261001-scrollable-kaleidoscope-sidebar"></a>
### 🟩 2026-10-01 09:38:47 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - the kaleidoscope control column scrolls

- Request: "this is getting very crowded, make it scrollable", over a
  screenshot of the control column running past the bottom of the window.
- Change: the four control groups (`Source`, `Kaleidoscope`, `Printable
  bounds`, `Output`) are wrapped in a `QScrollArea` stored as `self.sidebar`
  with `setWidgetResizable(True)` - the same pattern the main converter's
  sidebar uses. The column keeps its width and the preview keeps the rest, so
  the bed view is unchanged. The area's minimum width is the panel's own
  minimum size hint plus one scrollbar extent and the frame, which is what
  stops a horizontal bar appearing beside the vertical one.
- Verification: new `SidebarScrollTests` in `test_preview_view.py` builds the
  real window at 1100x420, asserts the groups live in a widget-resizable
  `QScrollArea`, that the vertical range is non-zero, and that both
  `Build preview` and `Save G-code...` are fully inside the viewport after
  scrolling to the bottom. Offscreen renders at 1100x720 and 1200x560: vertical
  range 0-513 and 0-673, horizontal range 0-0. All thirteen test modules pass.
  `docs_index --write/--check` pass.
- Boundary: the column is still the tallest thing in the window, so the build
  and save buttons start below the fold on a short window; a fixed footer for
  those two buttons is the follow-up if that annoys the operator.
- Evidence: `WSW-20261001-005`.
- Category: windows-software, kaleidoscope, interface, usability
- Next action: use the plotter PC at its real window size and decide whether the
  two action buttons want a fixed footer.

<a id="elog-20261001-sine-gradient-fill"></a>
### 🟩 2026-10-01 11:02:14 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - sine gradient: tone as continuous adjacent sinusoids

- Request: "in converter, for svg files with gradients, i need an option that
  deals with gradients by using continuous adjacent sinusoids much like in
  reddit/r/plotterart".
- Change: new `Fill pattern` value `sine_gradient`. Tone is read from the
  rendered image and carried by wave *amplitude* instead of hatch density, so a
  gradient swells the waves at its dark end and flattens them at its light end.
  Rows are in antiphase and are joined head to tail into one pen-down serpentine
  unless `Connect sine rows` is turned off. New controls: `Gradient wave
  amplitude %` (default 50 of the row spacing) and `Connect sine rows`.
  `sine_gradient_region_contours` in `converter_core/geometry.py` is pure
  geometry over a `darkness(x, y)` callable, so the Qt renderer supplies the
  tone and the look is unit-testable without Qt. An ink floor of 0.04 keeps
  white paper blank, and a join is only made when the tone continues across it.
- Chaining fix found on the way: the vector `waves` rows were arriving as one
  contour per clipped segment (`wave_region_contours` clips a segment at a
  time), so a 40 mm square filled at 4 mm produced 1,200 two-point contours. The
  wave rows now pass through `chain_segments_to_paths`: same point set, 19
  contours, one per row. `sine_gradient` uses the same path when `Fill source`
  is `SVG shapes` and there is no rendered tone to read.
- Verification: 143 tests pass (133 before), including the new
  `software/tests/test_sine_gradient.py` for amplitude-versus-tone, row
  adjacency, the single-stroke serpentine, the blank-paper rule and the vector
  fallback. Offscreen Qt run of the real `QSvgRenderer` -> `raster_shade_contours`
  path on the new `samples/svg/gradient-sine-demo.svg` at `Fill spacing 3`: 65
  passes, 18,016 points, one stroke per gradient region and no ink in the white
  area between regions. `docs_index --write/--check` pass.
- Boundary: render checks only, no plot on paper yet. Light gradient areas fade
  to flat hairlines rather than to nothing, the wavelength is fixed at twice the
  row spacing, and the row-end joins are up to two spacings long where two
  antiphase rows meet at full amplitude.
- Follow-up, same session: the option could not be found in the sidebar, so the
  `Fill pattern` combo now shows readable labels over the stored values
  (`gradient waves (sine_gradient)`) and `normalized_hatch_pattern` accepts
  either form. The resolver's supported-pattern set now comes from
  `HATCH_PATTERNS`, so the offered list and the accepted list cannot drift.
- Second follow-up: the option is still reported missing, and the cause is a
  window opened before the change - the sidebar is built at launch, and no
  converter process was running when this was checked. `sine_gradient` now sits
  third in `HATCH_PATTERNS` so it is visible without scrolling, and the log pane
  plus `qt_debug.log` print `Converter core 2.3-sine-gradient` at startup so the
  running build is readable at a glance.
- Evidence: `WSW-20261001-004`; `software/README.md`;
  `samples/svg/gradient-sine-demo.svg`.
- Category: windows-software, fill, gradient, tone, plotter-art
- Next action: plot the demo sample and judge the amplitude curve, the default
  50 %, and whether the row joins read as seams or as defects.

<a id="elog-20261001-sparse-ornaments"></a>
### 🟩 2026-10-01 09:21:41 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - sparse ornaments: the bead and stud rows stop carpeting the design

- Request: "in the context of kaleidoscope.bat i want to make this
  wallpaper-like imagery much more sparse. right now it appears everywhere",
  sent with a crop of a band whose neighbours are all beads and stud flowers.
- Change: new `ORNAMENT_PITCH = 2.0` in `generative.py`, a pitch multiplier for
  the ornament layers (bead rows, stud flowers, dotted rings). `_studs()` and
  `_dots()` divide their spacing by it, so every caller inherits it - the
  decoration rows `random_pattern` draws between the shape rings, the stud and
  dot rows in `_rim()`, and the dot ring in `_rosette()`. `_beadrow()` uses the
  same pitch for its row and bead pitch and caps its rows at `1 + level // 4`,
  on top of the staggering that was already sitting uncommitted in the worktree.
  `_density()` was deliberately left alone: it is the packing multiplier for the
  whole composition, so changing it also thins the hatching inside the leaves,
  scallops and feathers, which is a different look from the one reported.
- Verification: 133 tests across the thirteen `software/tests` modules pass,
  including the wedge/radius and per-family band contracts. The operator's own
  design (seed 83382, intricacy 10, 4 divisions, no motifs) drops from 1,570 to
  906 wedge contours (12,560 to 7,248 mirrored) while the path only shortens by
  11 % (150,626 to 133,929 mm), because the shade lines are untouched; seed 7 at
  the same settings drops 1,285 to 621. Render check at pitch 1.0 / 1.5 / 1.8 /
  2.0 on the reported band: 2.0 leaves clear paper between the beads, keeps the
  stud rows reading as a deliberate band and keeps the dotted rim legible.
  `docs_index --write/--check` pass.
- Boundary: a taste knob, not an accuracy one. Ornaments that belong to a shape
  rather than a band - lace scale eyes, the bead at the end of a starburst ray
  and the two bead rings in `_tulip()` - stay at their drawn pitch. No UI control
  was added for it.
- Evidence: `WSW-20261001-003`.
- Category: windows-software, kaleidoscope, generative, style
- Next action: plot a sparse seed and judge the density on paper before deciding
  whether it wants a per-design control next to `Region overlay`.

<a id="elog-20261001-region-overlay"></a>
### 🟩 2026-10-01 08:43:08 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - region overlay: neighbouring bands braid

- Request: "something that i want to be able to modify is how much one region
  overlays into another, this will help the image look complex", clarified with
  "i dont want them to stretch the overlaid region" and "i just want the regions
  to overlap".
- Change: new `band_layout(seed, level, radius, region_overlay)` in
  `generative.py` lays the shape rings out so neighbours share a strip. With
  `rings` bands over span `S`, the band height is
  `S / (1 + (rings - 1) * (1 - overlay))` and the pitch `height * (1 - overlay)`,
  so the bands overlap by exactly `overlay * height` and the disc still ends at
  the same outer edge. Every family draws inside its own band, so shapes keep
  their proportions - the rings grow and interpenetrate instead. The separator
  gap closes as `gap * (1 - overlay)`. `random_pattern` takes
  `region_overlay` (0-0.8, default 0.20), and the kaleidoscope app gained a
  `Region overlay` spin box that is saved with the rest of the settings.
- Fixed while building it: handing each family an enlarged band stretched the
  shapes (the operator rejected that immediately), and sliding a ring's content
  outward kept the size but displaced the ring from its own region. Both were
  replaced by the band-overlap layout.
- Verification: `band_layout` tiles edge to edge at 0 and overlaps exactly 30 %
  of the band height at 0.3 with an unchanged outer edge; values clamp to
  0-0.8; patterns stay inside the radius at overlay 0/0.4/0.8. Render check
  `samples\preview\gen_overlay2.png` (0 / 0.3 / 0.7 at seed 42, intricacy 8).
  App check: overlay 0.00 gives 24,792 contours, 0.60 gives 20,472 for the same
  seed, and the value survives a restart. All fourteen test modules pass;
  `docs_index --write/--check` pass.
- Boundary: heavy overlay makes the shapes larger, so the design darkens and the
  plot lengthens; above ~0.5 the engraving motif bands get busy quickly.
- Evidence: `WSW-20261001-002`.
- Category: windows-software, kaleidoscope, generative, interface
- Next action: browse a few seeds at 0.2 / 0.4 / 0.6 and pick a default worth
  shipping.

<a id="elog-20261001-tolerance-inner-imprecision"></a>
### 🟩 2026-10-01 08:25:27 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - the centre wobble was the Tolerance budget, now reported

- Request: the plot from `kaleidoscope1.gcode` is pleasing, but "the outer waves
  are not precise" and "in the center to the 4 inch radius the pen doesnt appear
  to print as exactly as it does elsewhere. search for the reason this could be
  occuring in software".
- Diagnosis: not drift. The session's saved settings show `tolerance: 1.0` -
  four times the 0.25 mm default - and tolerance is the budget for how far the
  *commanded* path may sit from the intended line on the bed. It binds hardest
  where the bed rotates most per millimetre of travel, which is the tight inner
  curves and the inner sweep of the wave band.
- Evidence: the exact design was reproduced from the saved session (seed 83382,
  intricacy 10, 4 divisions, no motifs, fitted to 181.3 mm). Reconstructing the
  commanded path from the G-code and comparing it with the intended bed lines,
  at tolerance 1.0 mm, gives: 0-25 mm worst 0.899 mm (10 moves over 0.3 mm),
  25-75 mm under 0.2 mm, 75-100 mm worst 0.677 mm (12 moves), 100-190 mm under
  0.06 mm - exactly the two regions reported. Re-emitting at 0.25/0.10/0.05 mm
  gives 0.245/0.100/0.050 mm worst deviation for 212,350/212,528/212,864 moves,
  i.e. 0.1-0.3 % more moves than the 212,296 at 1.0 mm.
- Change: `contours_to_gcode()` accepts an optional `stats` dict and records the
  worst commanded bed deviation, its radius and the strategy that produced it,
  reusing the deviation the subdivider already computes; the kaleidoscope app
  logs that summary whenever a program is saved, with the hint to lower
  `Tolerance`. New test asserts the stats exist, that a coarse tolerance leaves
  a larger deviation than a tight one, and that 0.1 mm keeps the worst
  deviation within 0.1 mm.
- Verification: all fourteen test modules pass; `docs_index --write/--check`
  pass.
- Boundary: the report is produced on save, not on every interactive rebuild,
  because emitting walks the whole plan. The operator's saved settings still
  hold `tolerance: 1.0`, so the next plot needs that value changed to see the
  improvement.
- Evidence: `WSW-20261001-001`.
- Category: windows-software, kaleidoscope, tolerance, kinematics
- Next action: set Tolerance to 0.1 mm, re-save, and re-plot the same design to
  compare the centre.

<a id="elog-20260930-theta-reregistration"></a>
### 🟩 2026-09-30 20:59:06 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - keep the commanded A near zero (bed re-registration)

- Request: "i wonder if the drift has anything to do with the A degrees seen in
  DRO on iosender. at higher values i see the drift is more pronounced, at
  values closer to 0 it looks perfect. is there any way to keep that value from
  getting too high in converter and kaleidoscope?"
- Diagnosis: that is the signature of an A-axis scale error - a feature's
  positional error grows with its *commanded* angle, so a program that winds the
  bed 19 revolutions accumulates 19 revolutions of error. The monotonic-theta
  ordering (on by default) deliberately accumulates rotation to avoid
  reversals, which is expensive on a real A axis.
- Change: `_reregister_thetas()` in `gcode.py` shifts each contour's bed angles
  by `-360 * round(first_theta / 360)` and `plan_program` applies it before
  storing the plan, so preview, time estimate and file agree; `previous_theta`
  becomes the re-registered value so the travel into the next contour carries
  the correction. New `theta_wrap` setting, default on, with a main-app
  checkbox "Re-register the bed each contour (keep A small)"; the kaleidoscope
  app inherits it. The shift is physically neutral - a whole bed revolution
  leaves every point where it was - so X/Y are unchanged and only A differs, by
  whole revolutions.
- Verification: realistic kaleidoscope design (334k moves) goes from
  A -8,246..76,127 (19.48 bed turns) to -2,486..2,519 (1.16 turns); 333,943 of
  333,992 X/Y pairs identical, the rest differing in the last decimal. New
  `test_theta_wrap.py` uses a two-turn spiral plus six marks: without
  re-registration the marks are commanded at ~8,800 motor degrees, with it at
  ~290, and it asserts X/Y equality plus whole-revolution A differences. All
  thirteen test modules pass; `docs_index --write/--check` pass.
- Boundary: the travel into a re-registered contour can contain up to a full
  bed revolution, so the plot may run slightly longer and reverse once per
  contour at most - `theta_wrap` turns it off if that is worse. It bounds the
  symptom; if drift scales with travel rather than commanded angle, or the
  calibration spiral does not close, the A axis itself still needs calibrating.
- Evidence: `WSW-20260930-023`.
- Category: windows-software, hardware, theta, drift
- Next action: re-plot the same design with the new default and compare the
  outer ring against the previous plot.

<a id="elog-20260930-pen-tip-diameter"></a>
### 🟩 2026-09-30 19:03:42 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - pen tip diameter: Pigma Micron 005 is 0.20 mm

- Request: "in kaleidoscope i dont see an option for pen tip diameter like we
  had in converter" and "im using a 005 pigma micron".
- Change: the shared `pen_diameter_mm` default drops from 0.30 to 0.20 mm with
  the pen named in the source; the Kaleidoscope Converter gains a
  `Pen tip diameter` field in its Output group (0-5 mm, 0.05 mm steps),
  initialised from that default, passed through `output_settings()` and saved
  with the other remembered numbers; the G-code header now records it
  (`(feed ..., tolerance ..., pen 0.20 mm)`); and `docs/hardware/BOM.md` lists
  the Micron 005 as toolhead hardware with a note to keep the converter value in
  step with the fitted pen.
- Why it matters: the value drives pen-width compensation for imported SVG
  artwork (the artwork shrinks by one tip width so the outside of the stroke
  lands on the intended outline), the gap fill bridging tolerates (`pen x 6`),
  and ink reporting. Generated patterns and traced images are not compensated -
  that is why the field looked absent.
- Verification: new `software/tests/test_pen_width.py` - default is 0.20 mm,
  compensation shrinks a 100 mm square by exactly 0.20/0.30/0.50 mm for those
  tips, compensation can be switched off, header records the width. A headless
  kaleidoscope run reads 0.20 mm in the field, passes 0.20 into the planner and
  writes `pen 0.20 mm` in the header. All twelve test modules pass;
  `docs_index --write/--check` pass.
- Boundary: a different tip (01 = 0.25, 03 = 0.35) needs the field and the BOM
  changed together; fills are off by default so the bridging tolerance stays
  inert for now.
- Evidence: `WSW-20260930-022`.
- Category: windows-software, hardware, pen, interface
- Next action: plot a small square on paper and measure the line width to
  confirm the 0.20 mm tip and the compensation.

<a id="elog-20260930-theta-drift-calibration"></a>
### 🟩 2026-09-30 18:50:42 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - theta drift: ratio recorded in the G-code, calibration plot shipped

- Request: "it appears that the change to 12.033 didnt work. i'm seeing the same
  artifacts/drift that i saw previous to the change" (photo of a plotted
  mandala, later clarified as produced through the converter).
- Finding: the change *is* in effect. `settings.theta_drive_ratio` = 12.03324 is
  applied by every A-axis calculation in `gcode.py` and `kinematics.py`, no app
  overrides it, and the file they plotted (`samples/gcode/kaleidoscope1.gcode`,
  written 17:53) postdates the ratio commit `f872f86` (04:47 the same day). The
  ambiguity is that nothing in a saved program said which ratio produced it, and
  the nominal hardware ratio is exactly 12.0 (720:60 GT2), so a wrong assumed
  ratio and a mechanical fault look identical in a finished plot.
- Change: `contours_to_gcode` now writes
  `(theta ratio ... motor deg per bed deg, offset ...)` and
  `(feed ..., travel ..., tolerance ...)` into the preamble. New
  `tools/make_theta_calibration.py` writes
  `samples/gcode/theta-calibration.gcode`: eight radial ticks, one full circle
  (one bed revolution) and a two-turn spiral (two more), through the production
  planner and emitter. A ratio error grows with the turns - twice the offset on
  the second lap - while backlash does not.
- Fixed while building it: marks written at bed angles 360 and 720 do nothing,
  because the bed angle follows the direction of travel and the planner picks
  the nearest wrap; only a path that winds accumulates rotation. Regressing A
  against `atan2(Y, X)` to read the ratio out of a file was tried and rejected -
  X/Y are machine-frame coordinates, so the relation does not hold.
- Verification: the calibration tool reports `A spans 13010.7 motor deg over
  3.00 bed revolutions` (3 x 4331.97). The preamble was checked on a two-point
  program and `test_theta_feed.py`'s preamble assertion updated. All eleven test
  modules pass; `docs_index --write/--check` pass.
- Boundary: the calibration result depends on measuring the spiral gap; if the
  spiral is right, the next suspect is the controller's A steps-per-degree
  (hardware), not the converter.
- Evidence: `WSW-20260930-021`.
- Category: windows-software, hardware, theta, calibration
- Next action: plot `samples/gcode/theta-calibration.gcode`, measure the spiral
  gap, and either correct the ratio or move to the controller's A calibration.

<a id="elog-20260930-fill-the-gaps"></a>
### 🟩 2026-09-30 17:43:59 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: close the empty bands in motif patterns

- Request: "i really like the outer waves but i dont like how much empty space
  there is, im seeing it in every seed".
- Cause: four independent rules were leaving paper blank - thin teardrop leaves
  (power 0.45-1.05) left a wedge beside each one, ring gaps were 1.0-2.4 % of
  the radius, the outer band stopped at 0.855-0.93 while the rim started at
  0.94, and motif mode used 3-5 thick rings instead of the drawn mode's 6-9.
- Change: leaves are fuller (power 0.32-0.77) and doubled per wedge in about two
  thirds of seeds; gaps are 0.5-1.5 % of the radius; the outer band reaches
  0.900-0.948 so the rim follows immediately; motif mode now uses the drawn
  mode's ring ladder; motif copies pack 0.85-1.25 instead of 0.75-1.10.
  `motif_plan` now returns one pool per ring with the inner rings empty, and the
  centre motif takes the first non-empty pool, which also fixed an IndexError
  when the ring counts changed.
- Verification: three seeds at intricacy 7 with the engraving folder
  (`samples\preview\gen_fill4.png`) give 19,824 / 25,032 / 18,384 mirrored
  contours with rings from the rosette to the rim and no white moat. All eleven
  test modules pass, including the updated motif-plan test; all eleven test
  modules pass; `docs_index --write/--check` pass.
- Boundary: level 7 with engravings is now roughly double the earlier contour
  count (a longer plot); a dark engraving crop can still dominate its band, and
  `New selection` is the escape hatch.
- Evidence: `WSW-20260930-020`.
- Category: windows-software, kaleidoscope, generative, style
- Next action: browse a dozen seeds and confirm no seed reintroduces a moat.

<a id="elog-20260930-engraving-motifs"></a>
### 🟩 2026-09-30 17:19:55 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - engraving motifs from Haeckel plates

- Request: "add some motifs that you think will help us toward our goal" - the
  goal being the reference mandala's hatched, organic look. The silhouette
  library was explicitly rejected earlier ("you downloaded silhouette icons and
  full mandalas").
- Change: `tools/fetch_engraving_motifs.py` pulls public-domain engraving plates
  from Wikimedia Commons (`Kunstformen der Natur`, engravings of plants,
  botanical and zoological illustrations), trims the scan border, thresholds
  the ink, finds the plate's drawing area between the widest white gutters,
  crops it on an overlapping 3x2 grid, filters cells by ink density and spread,
  and writes 512 px 1-bit black-on-white motifs with `CREDITS.md` and
  `manifest.json`. 147 crops were harvested and curated down to 88 in
  `motifs/nature-engravings/`, copied into `samples\png` so the app's remembered
  folder uses them at once. Motif tracing now accepts detailed line art
  (rejecting only above 4,000 contours / 60,000 points) and trims anything
  above 90 strokes to its largest ones, and motif mode uses the pool only in
  the outer two rings with drawn hatching inside.
- Fixed while testing: connected-component segmentation shattered the
  engravings (line art is many unconnected strokes), gutter splitting collapsed
  each plate to one block, and a plain grid picked up captions. Letting
  engravings fill every ring gave 143,832 contours and read as speckle; the
  outer-band rule plus the stroke budget brings it to 12,960-18,408.
- Verification: contact sheets `samples\preview\engraving_final.png`;
  designs `samples\preview\gen_engraved4.png` (seed 5 / intricacy 9 =
  18,408 contours, seed 23 / intricacy 10 = 12,960). All eleven test modules
  pass after updating the motif-policy test; `docs_index --write/--check` pass.
- Boundary: crops are automatic, so some carry a caption fragment or cut an
  organism; the stroke budget protects plotting time but there is no UI control
  for it yet.
- Evidence: `WSW-20260930-019`.
- Category: windows-software, kaleidoscope, motifs, assets
- Next action: browse seeds against the engraving folder and keep the crops
  that read best; re-crop or drop the rest.

<a id="elog-20260930-kaleidoscope-hatched-organic-shapes"></a>
### 🟩 2026-09-30 16:54:19 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: hatched, organic shapes

- Request: "this svg is a good example of what i ultimately want the
  kaleidoscope.bat to do. i just want it to be more random than this"
  (the 9,045-path reference mandala).
- Change: the reference's style is hand-drawn leaves hatched on the inside, so
  `_leaf_profile` now gives every leaf a normalised two-ripple irregular outline
  and `_leaf_ring` was rebuilt around it: irregular closed outline (outer and
  inner edge), nested interior arches, contour lines along the leaf, radial ribs
  across it every 2-4 mm and a centre vein. Spacings (ribs 5.6 - 0.26*level mm,
  contours 3.6 - 0.18*level mm, both scaled by the seed's packing density) keep
  the hatching open instead of filling the shape solid. No paths were changed in
  this turn.
- Verification: core render through the real mirror step
  (`samples/preview/gen_hatched3.png`): seed 3 / intricacy 9 = 447 wedge
  contours -> 10,728 mirrored, seed 17 = 285 -> 6,840, visibly different
  layouts. The leaf families still pass the band test (the wobble is normalised
  so an irregular tip cannot leave its band). All eleven test modules pass;
  `docs_index --write/--check` pass.
- Boundary: levels 9-10 are dense plots (~10.7k contours in the sample); only
  the leaf family has ribs so far, and tulips/lenses/bundles could take the
  same treatment. Motif mode is unchanged.
- Evidence: `WSW-20260930-018`.
- Category: windows-software, kaleidoscope, generative, style
- Next action: once the folder paths are settled, swap the flat silhouette
  library for engraving-style artwork, which is the same vocabulary as this
  reference.

<a id="elog-20260930-kaleidoscope-motif-selection-cap"></a>
### 🟩 2026-09-30 16:48:42 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: use a random set of ten motifs, not the whole folder

- Request: "in order to keep the bat from attempting to render all of the pngs
  simultaneously i want to limit it to 10, randomized within the folders
  options".
- Change: a motif folder is now a pool rather than a worklist. `Motifs in use`
  (spin box, default 10) caps how many images a design may draw on;
  `load_motif_folder` keeps the folder's full list in `all_motif_paths` and
  `select_motifs()` draws a `random.SystemRandom()` sample into `motif_paths`,
  which is the only list traced, cached and offered to the generator. A `New
  selection` button re-draws the set, the label reads `using 10 of 150: ...`,
  and `motif_limit` plus `motif_selection` are stored in the settings file so
  the same ten come back on the next launch. `KaleidoscopeWindow` also accepts
  an explicit `settings_file`, so tests no longer read the operator's real
  settings.
- Verification: new tests cover the ten-file cap on a 110-file folder, the
  limit control (3 -> three files, 200 -> the whole folder), re-rolling
  changing the set, and the selection surviving a save/apply round trip. A
  headless run against `samples\png` (40 files) starts in 4.5 s with `using 10
  of 40`, and limit 3 + reload restores the same three. All eleven test modules
  pass; `docs_index --write/--check` pass.
- Boundary: a ten-image selection narrows the palette, so the same animals recur
  across seeds until `New selection` is pressed; that is the intended trade for
  a bounded amount of tracing.
- Evidence: `WSW-20260930-017`.
- Category: windows-software, kaleidoscope, motifs, interface
- Next action: browse seeds with the default ten and press New selection when
  the palette feels stale.

<a id="elog-20260930-kaleidoscope-remembered-setup"></a>
### 🟩 2026-09-30 16:41:11 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: remembered setup and default motif folder

- Request: "make this the motif folder. im tired of setting it up
  C:\Users\jacks\Documents\Claude\converter\samples\png".
- Change: the app now persists its setup to `software/kaleidoscope_settings.json`
  (git-ignored) on close and whenever a motif folder is chosen, and restores it
  at startup: motif folder, source path, seed, intricacy, divisions, mirror,
  rotation, source size, image offsets, threshold, trace detail, every printable
  bound, tolerance, fill spacing, feed rates and the mode checkboxes. With no
  settings file the motif folder defaults to `samples\png` (else
  `motifs\nature`) and both `Use natural motifs in patterns` and
  `Generate a random pattern` start ticked, so the app opens on a pattern made
  from that folder. Motif tracing moved to `max_side=512`, and any motif that
  would trace into more than 200 contours or 4,000 points is skipped with a log
  line - that is a whole drawing, not a shape - with the ring falling back to
  the drawn families.
- Fixed while testing: the first guard (500 contours / 8,000 points) still let
  the folder's full-design renders through and produced a 199,176-contour
  design; the tighter limits plus 512 px tracing bring a first launch to 2.9 s.
  Change handlers are also suppressed with a `_loading` flag so restoring
  settings triggers exactly one build.
- Verification: new `SettingsPersistenceTests` (five tests) cover the default
  folder, a save/load round trip of the numbers and the folder, remembering a
  chosen folder with its file list, rejecting a 24x24 grid drawing as a motif,
  and accepting a single ellipse. Headless first run with no settings file:
  folder `...\samples\png`, both ticks on, 40 files listed, 6 candidate motifs
  traced and all six skipped as artwork, design built in 2.9 s. All eleven test
  modules pass; `docs_index --write/--check` pass.
- Boundary: settings are per-user and per-checkout (a readable JSON file in the
  project rather than the registry); a folder of full-page artwork still costs
  one trace per used file before the guard rejects it.
- Evidence: `WSW-20260930-016`.
- Category: windows-software, kaleidoscope, interface, motifs
- Next action: drop real motif PNGs into samples\png and confirm the app comes
  up using them without any setup.

<a id="elog-20260930-kaleidoscope-non-destructive-autofit"></a>
### 🟩 2026-09-30 16:33:02 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: auto-fit no longer overwrites typed numbers

- Request: "every time i make a change, for example new seed or intricacy or
  divisions the numbers all go back to defaults ... i want to be able to change
  those but keep the number changes that i made".
- Cause: `rebuild(refit=True)` wrote the fitted size straight into the Source
  size spin box, and auto-fit is on by default, so every seed, intricacy or
  division change replaced a hand-typed source size with the fitted value.
- Change: auto-fit now keeps a `fit_scale` for the build and multiplies the
  source size by it instead of touching the widget (reset to 1.0 on every
  rebuild). The log and bounds note report the active scale; the auto-fit
  tooltip says it scales without rewriting numbers; `on_bounds_changed` refits
  when auto-fit is on so the fit radius scales rather than crops; the
  `Fit design to bounds` button remains the one action that writes a fitted
  size into the field.
- Verification: new `TypedNumberTests` in `software/tests/test_preview_view.py` -
  rolling the seed and changing intricacy and divisions leave source size, feed
  rate, theta speed, tolerance, fill spacing, threshold, trace detail, bed
  diameter, bed margin, reach radius and fit radius untouched; a 777 mm source
  keeps its number while the design still lands on the 120 mm fit radius; and
  the Fit button is the only path that rewrites the size. All eleven test
  modules pass; `docs_index --write/--check` pass.
- Boundary: a design is now described by Source size plus the current fit scale,
  so the same seed can look different under a different fit radius; the scale is
  printed in both the log and the bounds note.
- Evidence: `WSW-20260930-015`.
- Category: windows-software, kaleidoscope, interface, bounds
- Next action: set a source size by hand, change seed, intricacy and divisions
  in one sitting, and confirm the number never moves.

<a id="elog-20260930-realistic-nature-motifs"></a>
### 🟩 2026-09-30 16:19:26 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - realistic nature motifs and deeper motif rings

- Request: "these are not 'natural' pngs i meant realistic things from nature.
  so good pngs" and, again, "the goal is to make something akin to the
  complexity of this and as beautiful with natural shapes" (the 9,045-path
  reference mandala).
- Change: `motifs/nature/` now holds 150 real organism silhouettes pulled from
  PhyloPic - birds, cats, elephants, fish, dolphins, spiders, ants, jellyfish,
  butterflies, crabs, tortoises and plants - each with taxon, contributor and
  licence in `CREDITS.md` and `manifest.json`; the earlier code-drawn set moved
  to `motifs/nature-drawn/`. New `tools/fetch_phylopic_motifs.py` samples the
  PhyloPic index, keeps only freely licensed images, rasterises the vectors with
  Qt and normalises them to 512 px 1-bit black-on-white. New
  `tools/fetch_nature_motifs.py` does the same from Wikimedia Commons
  silhouette categories and pressed-leaf collections, with throttling and a
  largest-component filter. In motif mode each copy now carries up to two
  nested copies from the ring pool at 0.70 and 0.46 scale, so real outlines read
  as engraved shading; copies per ring dropped to at most three so shapes stay
  legible.
- Fixed while testing: the first conversion shipped white-on-black (threshold
  polarity), the first Commons run pulled human silhouettes and carvings
  (keyword search is not enough - silhouette categories plus a clean-border
  test fixed it), and two density experiments were removed because they made
  the design worse: a concentric shading band per gap painted heavy black
  rings, and up to six overlapping copies per ring turned animals into texture.
  Wikimedia also rate-limited the bulk run (HTTP 429), so the Commons tool now
  throttles with backoff.
- Verification: contact sheet `samples/png/phylopic_all.png` reviewed (150
  recognisable organisms); designs rendered through the app path in
  `samples/png/gen_real_motifs3.png` (seed 7 / intricacy 9 and seed 12 /
  intricacy 10; 3,744 and 4,248 mirrored contours); all eleven test modules
  pass; `docs_index --write/--check` pass.
- Boundary: PhyloPic is animal-heavy, so plants and shells are thin; shapes are
  still scaled to their band, so a wide animal in a thin ring looks squat - a
  `Motif scale` control is the next knob.
- Evidence: `WSW-20260930-014`.
- Category: windows-software, kaleidoscope, motifs, assets
- Next action: pick a favourite seed at intricacy 9 and plot it to judge the
  real line weight of the nested outlines.

<a id="elog-20260930-kaleidoscope-uncapped-sizes"></a>
### 🟩 2026-09-30 15:42:04 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: no cap on source size or typed bounds

- Request: "why is 400 mm the max for source size. let me go as high as i want".
- Change: the 400 mm `Source size` cap and the 300-1000 mm bound caps were
  arbitrary guards inherited from the main converter's bed assumptions, so they
  are gone: source size 0.1-1,000,000 mm, image offsets +/-100,000 mm, bed
  diameter 10-100,000 mm, bed margin to 10,000 mm, reach and fit radius to
  100,000 mm. The two auto-fit paths clamp to the spin-box minimum instead of a
  hard 400. The source-size tooltip now says the fit radius is what keeps the
  plot on the bed, and the planner still clips the saved program at the real
  printable limit with its existing warning.
- Verification: new `SourceSizeTests` in `software/tests/test_preview_view.py` -
  the maximum is at least 100,000 mm, and a random pattern at 250,000 mm with
  auto-fit lands at the 181.3 mm fit radius to within 1 %. All eleven test
  modules pass; `docs_index --write/--check` pass.
- Boundary: with auto-fit off, a source far larger than the frame is simply
  clipped; the log still reports outer radius versus bound, so an empty-looking
  preview is explained there.
- Evidence: `WSW-20260930-013`.
- Category: windows-software, kaleidoscope, interface, bounds
- Next action: try a source at 1000 mm with auto-fit on and confirm the fitted
  design plots identically to the 300 mm default.

<a id="elog-20260930-kaleidoscope-preview-zoom-pan"></a>
### 🟩 2026-09-30 15:31:12 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: zoom and pan the preview

- Request: "i want to be able to zoom and pan like i could in converter" - the
  main app's preview already zooms with the wheel and pans on Shift/middle/right
  drag; the kaleidoscope preview had no camera at all.
- Change: `DesignPreview` keeps a camera (`zoom` 0.1-20x and `pan` in design
  millimetres) with `to_screen` / `to_design` / `screen_delta_to_mm`, and the
  bed, reach, fit-bound circles, wedge lines and design all paint through it.
  The wheel zooms 1.15x per notch anchored on the cursor; Shift-drag and
  middle/right drag pan; plain drag still moves the image inside the frame and
  is scaled by the zoom so it stays accurate. `KaleidoscopeWindow` gained a
  Preview view row (-, +, Reset view, zoom label), Ctrl +/-/0 shortcuts and a
  startup hint; the preview draws faint origin axes plus a status line with the
  zoom percentage.
- Verification: new `software/tests/test_preview_view.py` (7 tests, skipped
  without PySide6) covers the coordinate round trip at three zoom/pan
  combinations, cursor-anchored zoom, clamping, zoom-scaled image drags,
  panning, reset and the `viewChanged` signal. All eleven test modules pass.
  Headless run: 4x zoom keeps (-114.956897, 162.171336) fixed under the pointer;
  a 100 px drag is 25.7 mm at 4x against 102.6 mm at 1x; the label reads 400 %;
  reset returns to 100 %. Render checked at 6x in
  `samples/png/preview_zoom.png`; `docs_index --write/--check` pass.
- Boundary: zoom is view-only and does not affect saved G-code; panning takes a
  modifier because a plain drag was already taken by the image-move feature.
- Evidence: `WSW-20260930-012`.
- Category: windows-software, kaleidoscope, preview, interface
- Next action: zoom in on a motif seam in the app and confirm the drag still
  lands the image where intended at 8x.

<a id="elog-20260930-nature-motif-library"></a>
### 🟩 2026-09-30 15:25:10 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - nature motif library for the kaleidoscope generator

- Request: "create a motif folder with something like 100 black and white pngs
  of nature" for the motif mode added earlier the same day.
- Change: `tools/make_nature_motifs.py` draws a catalogue of nature silhouettes
  from code - leaves (simple, oak, maple, ginkgo, fern, palm, heart, clover),
  flowers (daisy, sunflower, tulip, lotus, bell, hibiscus, dandelion,
  lavender), trees, sea life (fish, jellyfish, starfish, nautilus, fan shell,
  cowrie, crab, seahorse, octopus, whale, coral, waves), birds and insects,
  small animals (snail, turtle, rabbit, cat, elephant, hedgehog) and loose
  nature (mushroom, acorn, pinecone, mountain, sun, moon, snowflake, grass,
  water drop). Each is drawn at 4x, downsampled and thresholded to 1-bit, and
  written to `motifs/nature/`; 110 files, about 125 KB. `motifs/README.md`
  documents pointing the app at it and adding shapes.
- Fixed while shipping: motif-mode separator bundles used the full intricacy
  level and grew into heavy rings that swallowed the natural shapes; they now
  use `level // 3`. The first-pass silhouettes also needed rework - ginkgo,
  bell, lavender and maple were redrawn, and deer/fox/turtle were replaced with
  mushroom, heart leaf, cowrie shell and water drop because their silhouettes
  never read at motif scale.
- Verification: contact sheet `samples/png/motif_sheet.png` (all 110) plus
  focus sheets reviewed and iterated. Headless app against the shipped folder:
  seeds 4/11/23 at intricacy 8 and 4/11/42 at intricacy 10 build in 0.4-0.9 s,
  trace 9-18 of 110 images (only those the seed places) and produce
  2,400-5,800 mirrored contours; render in
  `samples/png/gen_nature_motifs2.png`. All ten test modules pass;
  `docs_index --write/--check` pass.
- Boundary: shapes with fine detail can still read as texture when a seed packs
  them tightly; a motif scale control would help. Committing 110 binaries adds
  ~125 KB, but they rebuild from the tracked script.
- Evidence: `WSW-20260930-011`.
- Category: windows-software, kaleidoscope, motifs, assets
- Next action: run a real seed through the plotter with a motif folder and
  judge which shapes read best in ink.

<a id="elog-20260930-kaleidoscope-natural-motifs"></a>
### 🟩 2026-09-30 15:13:45 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: natural PNG motifs as the source of diversity

- Request: "i want to use natural (i.e. shapes in nature) black and white png
  files to be the source of the diversity", then "i want the seed to randomly
  combine the natural shapes" and "shapes should overlap".
- Change: `random_pattern(..., motifs=[...])` now fills every shape ring from a
  pool of traced motif images. `motif_plan(seed, intricacy, count)` returns the
  per-ring pools (1 + intricacy // 4 motifs, same seed choices as the
  generator) so callers trace only what a design will use. Copies step along
  the ring picking from the pool, about 45% overlay a smaller second motif to
  form a hybrid, alternating copies can mirror, and `_radial_support` sizes
  each copy by how far the shape actually reaches outward - 0.62-0.80 of the
  band height with at most 0.10 span of drift - so radial overlap is structural
  rather than accidental. Motif mode uses fewer, thicker rings
  (`2 + intricacy // 3`) so the shapes stay recognisable. The app gains
  `Motif folder...` and `Use natural motifs in patterns`, traces with the
  existing threshold/invert/detail controls, caches per file and setting, and
  shows the motif count beside the seed and style.
- Fixed while testing: the first size rule used the circumradius, so a wide
  shape turned across a band reached sideways and never overlapped; scaling by
  the radial support fixed it. Separately, a motif test that compared two full
  designs with `assertEqual` looked like a hang - the designs genuinely differ
  because motif mode changes the ring count, and unittest built a difflib
  report over a 200 KB repr. Tests now compare fingerprints or counts.
- Verification: new motif tests (replace, overlap while inside bounds,
  deterministic pool plan, empty-list fallback, seed variation); all ten test
  modules pass. Headless runs with a three-file folder (leaf/shell/fish PNGs):
  seeds 4/11/23 at intricacy 8 and 4/11/42 at intricacy 10 build in
  0.15-0.68 s with 2,400-6,408 mirrored contours and pools of one to three
  motifs. Visual check `samples/png/gen_motifs_overlap.png`;
  `docs_index --write/--check` pass.
- Boundary: results depend on the source artwork; motif mode changes the ring
  count, so reproducibility needs the same folder and tracing settings; there
  is no switch to turn the overlap off.
- Evidence: `WSW-20260930-010`.
- Category: windows-software, kaleidoscope, motifs, generative
- Next action: run a real folder of natural silhouettes through the app and
  judge which source images read best at ring scale.

<a id="elog-20260930-kaleidoscope-seed-diversity"></a>
### 🟩 2026-09-30 14:52:48 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: seeds choose a design, not just its phases

- Request: "the seeds are not unique enough. there needs to be more diversity
  added to the seeds" - seeds previously drew the same skeleton with the
  textures swapped.
- Change: the seed now controls structure. New `STYLES` / `style_for(seed)` -
  floral, geometric, woven, beaded, mixed - pick the family pool, and the ring
  order is a deterministic shuffle instead of a fixed stride. Seed-driven
  parameters now include the ring count (+/-1), the band-width ladder exponent
  (0.60-1.20), centre/gap/outer fractions, rim scallop density and line count,
  starburst presence and spoke spacing, rosette depth, per-layer packing
  density (0.80-1.30), one-or-two shape repeats per wedge, barb fork rate, mesh
  slant direction and per-gap dressing (plain/studs/dots/both). The app shows
  the style beside the seed.
- Fixed while testing: the first choice function used a Weyl sequence directly
  in the seed; a constant step can only reach a few bins of a small choice, and
  seeds 0-9 hit just three of five styles. Replaced with a SplitMix-style
  scrambled hash (`_roll`), still fully deterministic. The stray-chord
  regression also needed a third refinement: deliberate slanted mesh strokes
  are long two-point contours too, so it now only flags a chord with one end on
  the clip frame and the other more than 5 mm inside at a different angle.
- Verification: seeds 0-9 at intricacy 8 span four of five styles, 258-585
  wedge contours and 6,524-14,287 points with ten distinct values in each;
  level 10 across sampled seeds keeps 351-509 wedge contours and 8,424-12,216
  mirrored contours. New seed-diversity test (>=3 styles, >=6 distinct contour
  counts and point counts, >1.3x volume spread). All ten test modules pass.
  Visual check `samples/png/gen_seed_variety.png` (seeds 0-11 at intricacy 9);
  `docs_index --write/--check` pass.
- Boundary: two seeds can still pick the same style (acceptable by design);
  seeds at one intricacy now differ noticeably in plot weight, and there is
  still no plot-time estimate in the UI.
- Evidence: `WSW-20260930-009`.
- Category: windows-software, kaleidoscope, generative, seeds
- Next action: browse a hundred seeds in the app and note any style that reads
  as a repeat before adding more pools.

<a id="elog-20260930-kaleidoscope-complex-layers"></a>
### 🟩 2026-09-30 14:46:08 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: complex multi-layer random patterns

- Request: "at the highest intricacy im still nowhere close to impressed. it
  needs to be way more complicated" - the target is a 9,045-path engraving.
- Change: element counts are now spacing-driven (`_count(length_mm, spacing)`)
  so contour fills, studs, dots, barbs, scale rows and hatch lines are placed
  one every few millimetres wherever there is room, with spacings tightening as
  intricacy rises. Three dense families were added - diamond `mesh`, `lace`
  scale rows with bead eyes, and multi-row `beadrow` - and `random_pattern`
  now lays out 3-9 shape rings with a separator bundle after each, stud rows in
  every gap, and a rim with several lines, a stud row and a dot row. The centre
  is a layered stack of nested rosette leaves, bead dots and a ray ring.
- Fixed while testing: the first spacing pass turned whole bands solid black
  under `2 * divisions` mirroring, so mesh spacing widened to 3.2 mm and lace
  rows to 2.9 mm at level 10 and separator bundles tightened to 0.8 mm; bead
  eyes and feather tip beads were pulled inside their bands by their own radius
  after the band test flagged 1.5 mm overshoot.
- Verification: seed 4 / intricacy 10 / 12 divisions / 181.3 mm gives 13,488
  mirrored contours / 308,232 points, max radius exactly 181.30 mm; headless Qt
  build 0.55 s, preview paint 0.38 s, plan 13.3 s, emit 5.9 s, 391,320 G-code
  lines and 13,680 pen cycles. Seed 11 gives 15,480 contours. Points rise at
  every intricacy step for seeds 0/4/7/11/33 (e.g. seed 11: 7,093 -> 7,347 ->
  9,014 -> 13,370). All ten test modules pass; visual checks
  `samples/png/gen_progression.png`, `gen_complex_tuned.png`,
  `gen_preview_complex2.png`; `docs_index --write/--check` pass.
- Boundary: level 10 is a multi-hour plot (391k lines, 13,680 pen cycles) with
  no warning in the UI yet; dragging the image at level 10 repaints more
  slowly; a design is still tied to its division count.
- Evidence: `WSW-20260930-008`.
- Category: windows-software, kaleidoscope, generative, density
- Next action: plot an intricacy-10 pattern and check ink load, pen-cycle wear
  and seam alignment before advertising it as a usable default.

<a id="elog-20260930-kaleidoscope-engraving-density"></a>
### 🟩 2026-09-30 14:38:56 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: engraving-density random patterns

- Request: max intricacy was not impressive - "i want a lot more going on" -
  with a 9,045-path Illustrator mandala supplied as the target.
- Change: the generator was recomposed from flat texture bands into an engraved
  mandala. Families are now shape rings - shaded leaf, tulip, lens, topographic
  bundle, feather (spine + radial barbs), scallop, chevron, rayed fan - each
  filled with nested contour lines whose count grows with intricacy.
  `random_pattern` lays out `2 + intricacy // 3` shape rings on a geometric
  ladder, puts 2-4 line separators with flower studs between them, and closes
  with a scalloped beaded rim; the centre is a shaded rosette plus a ray ring.
  The old wicker/beads/hatch/scales/sawtooth bands were removed - as whole-band
  textures they read as scribble.
- Fixed while testing: the first density pass turned the centre into an inked
  blob, because starburst spokes reaching to 0.10 of the rosette radius overlap
  once the wedge is mirrored `2 * divisions` times. Spokes now start at half
  the rosette radius, 3-5 per wedge. The stray-chord regression test was also
  refined: deliberate radial spokes and circle facet edges are straight lines
  too, so only a diagonal jump (different radius *and* angle) counts as a
  clipped-gap artefact.
- Verification: seed 4 / intricacy 10 / 12 divisions / 181.3 mm gives 4,056
  mirrored contours, 96,096 points, max radius exactly 181.30 mm; headless Qt
  build 0.11 s, `plan_program` 2.25 s, emit 1.85 s, 120,460 G-code lines and
  4,056 pen cycles. Nine tests in `test_generative.py` (including a new density
  floor) and all ten test modules pass. Visual checks: `samples/png/gen_dense4.png`,
  `gen_l10.png`, `gen_div.png` (8 and 24 divisions). `docs_index --write/--check`
  pass.
- Boundary: max intricacy is a multi-hour plot by design and there is no
  line-count warning yet; a design is still tied to its division count; the
  result is more regular than the hand-drawn reference.
- Evidence: `WSW-20260930-007`.
- Category: windows-software, kaleidoscope, generative, density
- Next action: plot one intricacy-8 pattern and check seam cusps, stud rows and
  the scalloped rim against the preview.

<a id="elog-20260930-kaleidoscope-random-pattern"></a>
### 🟩 2026-09-30 14:22:38 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: deterministic random-pattern generator

- Request: add a randomizer to the Kaleidoscope Converter that "spits out a
  random pattern into the divisions", with an adjustable intricacy, randomised
  through mathematical sequences - and make the output beautiful.
- Change: new `converter_core/generative.py` builds a pattern in a single wedge
  from sequence-driven helpers (golden angle, Weyl, van der Corput, Fibonacci,
  primes) and seven band families - scallop, petals, wicker, rays, beads,
  chevron, spiral - composed as a central rosette, a geometric ladder of
  `2 + intricacy // 3` bands and a beaded rim. Band curves reach both seam
  angles, so the existing clip-and-mirror step turns them into continuous rings.
  `qt_kaleidoscope.pyw` gained a `Generate a random pattern instead of artwork`
  mode with `Seed`/`New seed` and `Intricacy`, routed through the same offset,
  fit, clip, mirror, preview and save pipeline as an imported image.
- Fixed while testing: a call-site bug passed the band edge where `_rosette`
  expects the wedge angle, so the centre rosette was drawn as a five-turn ring
  at exactly the clip radius and the disc clipper chopped it into long straight
  chords across every wedge. Found by scanning the mirrored output for two-point
  contours over 10 mm; the scan is now a regression test. The first draft
  (independent scattered motifs) was rejected as noisy before shipping.
- Verification: new `software/tests/test_generative.py` (8 tests) covers
  determinism, seed variation, intricacy monotonicity, radius and wedge bounds,
  band containment and the chord regression; all ten test modules pass.
  Headless Qt: pattern mode with no artwork builds 384 contours fitted to
  181.3 mm, intricacy 5 -> 9 grows 10,248 -> 22,824 points, `New seed` changes
  the design, and saving emits 33,852 lines / 1,008 pen cycles. Visual checks:
  3x3 seed/intricacy render grids plus the offscreen app preview
  (`samples/png/gen_grid3.png`, `gen_preview.png`). `docs_index --write/--check`
  pass.
- Boundary: family geometry is composed for the current wedge, so a design is
  only reproducible with the same `Divisions`; intricacy 9-10 is roughly 34k
  G-code lines with no warning yet.
- Evidence: `WSW-20260930-006`.
- Category: windows-software, kaleidoscope, generative, interface
- Next action: plot one generated pattern at intricacy 5 and check that the
  mirrored seams and bead strings land as drawn.

<a id="elog-20260930-kaleidoscope-typed-bounds-drag"></a>
### 🟩 2026-09-30 13:56:48 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - kaleidoscope: typed printable bounds and a draggable image

- Request: fit the design to the printable bounds already measured, type those
  numbers instead of accepting built-in constants, and drag the image within its
  division while the kaleidoscope and its bounds stay put.
- Change: `clip_to_wedge` and `kaleidoscope` take an optional `radius` that
  becomes a fixed design frame. The app gained a **Printable bounds** group
  (typed bed diameter, bed margin, reach radius and fit radius, a fit button and
  an auto-fit option), and dragging in the preview now shifts `Image offset X/Y`
  in millimetres of the finished design and rebuilds without re-fitting, so the
  frame is untouched.
- Fixed while testing: the half-plane clipper dropped the piece that wraps
  around the start point of a closed loop, so dragging an image whose outline
  loop started outside the wedge emptied the design. Closed loops are now opened
  at a boundary crossing first, degenerate pieces are dropped, and the boundary
  bisection returns the bracket midpoint instead of whichever end was "kept".
- Verification: all nine test modules pass, including a 200 mm bar trimmed into
  a 120 mm frame and a closed loop starting outside the wedge that keeps both
  boundary crossings. Headless Qt: a 180 mm fit radius clips at exactly 180.0,
  a (-60, +25) drag keeps the design at 117.7 mm in the same frame, and typing
  a 140 mm fit radius clips at 140.0. `docs_index --write/--check` pass.
- Boundary: a drag can move the image far enough that the wedge samples nothing;
  only the preview and log show it (roadmap follow-up). Typed bounds are inputs
  to the preview and planner; the planner still clips to the real printable
  limit.
- Evidence: `WSW-20260930-005`.
- Category: windows-software, kaleidoscope, bounds, dragging, interface
- Next action: drag a real image in the app and confirm the frame stays fixed;
  add an explicit empty-wedge warning.

<a id="elog-20260930-kaleidoscope-converter"></a>
### 🟩 2026-09-30 13:46:09 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - added the Kaleidoscope Converter app

- Request: import a PNG, SVG or JPG, choose a kaleidoscope division count,
  build a design and save G-code, as a separate app with its own launcher that
  reuses what the main converter already learned.
- Change: new core module `converter_core/kaleidoscope.py` - marching-squares
  raster tracing with an iterative Douglas-Peucker simplify, half-wedge clipping
  by bisection, `2 * divisions` mirrored placements, and source normalisation -
  plus the PySide6 app `qt_kaleidoscope.pyw`, its flat bed-frame preview, and
  `kaleidoscope.bat`. SVG sources keep the main app's two-pass fill-at-final-
  scale behaviour; rasters trace to closed contours so the normal fill can still
  shade them. The planner, polar kinematics, clipping and emitter are reused
  unchanged.
- Verification: new `test_kaleidoscope.py` (tracing, wedge clipping, mirror
  symmetry, clean G-code) and all nine test modules pass. Headless Qt run with
  `QT_QPA_PLATFORM=offscreen`: a traced circle gives 24 contours at 12 divisions
  and 16 at 8 divisions, saving 227 G-code lines with 16 pen cycles and no
  bridges; the spirit-logo SVG gives 400 contours and 33,675 lines with no
  bridges. `py_compile` and `docs_index --write/--check` pass.
- Boundary: raster import is a threshold trace, not photo-tone shading; the apex
  is typed rather than dragged; the preview has no playback.
- Evidence: `WSW-20260930-004`.
- Category: windows-software, kaleidoscope, raster, tracing, application, design
- Next action: plot a real design, tune `Image threshold` and `Trace detail`;
  photo-tone shading and a draggable apex are the roadmap follow-ups.

<a id="elog-20260930-outlines-only-default"></a>
### 🟨 2026-09-30 09:07:14 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - outlines-only fill default and closed-loop fill regions

- Problem: the 2026-09-30 mandala print carried short stray marks ("random
  dashes") in blank space. Reproduction from the source SVG
  (`1013896_OJ8XYA1.svg`, fill 4 mm, tolerance 1, four shade levels, Fit inside)
  matched `mom.gcode` within 0.01% and attributed them to the fill: 2,806
  fragments of 3 mm or less at 4 mm spacing, none at spacing 0. The operator had
  always run this artwork at 0. My earlier advice to set 4 mm caused it.
- Second defect found while measuring: 338 of 10,704 fill regions were open
  subpaths, which SVG implicitly closes but the pen never draws, so their fill
  floats in blank space.
- Change: `hatch_spacing_mm` default `4.0` -> `0.0` (outlines only), and the
  fill branch now requires a genuinely closed loop
  (`closed_outline_regions`) instead of any contour with three or more points.
  The app's tone starter (4 mm for embedded images/gradients) is unchanged,
  since outlines only would draw nothing for a photo.
- Verification: all eight test modules pass, including a new assertion that the
  default is `0` and that an open filled path is not filled while the same path
  with `Z` still is. On the operator's SVG: spacing 0 -> 5,448 contours and 0
  fill fragments; spacing 4 -> 8,545 contours with 197 fewer open regions and
  2,614 fill fragments. `docs_index --write/--check` pass.
- Not done: no print has been made from a regenerated file yet.
- Evidence: `WSW-20260930-003`.
- Category: windows-software, infill, defaults, correctness, fill-regions
- Next action: regenerate the artwork with the new default (spacing 0) and print
  to confirm the dashes are gone.

<a id="elog-20260930-park-macro-rammed-negative-y"></a>
### 🟥 2026-09-30 07:09:09 -0500 - RP23CNC SOFTWARE/FAILED-CORRECTED - the park macro rammed the gantry into -Y, so it now homes first

- Problem: the first `PEN UP + PARK` press (`G65 P116`) drove the gantry into
  the `-Y` end of travel. The macro ended with `G53 G0 X-10 Y-436` and had no
  homing step, so the park was an absolute machine-coordinate move issued
  without a machine frame.
- Mechanism: `G53` is only meaningful once the machine has a machine position,
  and grblHAL builds the X/Y work envelope only for homed axes. Unhomed - after
  a power-up and an unlock - there is no frame and no soft limit to reject the
  move, so the same line commands a little over 436 mm in `-Y` from wherever
  the gantry physically is. The registered bed centre is machine `Y -195.270`
  and the enforced Y end is `Y -441`, so only about 246 mm of travel exists
  below the bed centre. `WSW-20260929-003` and its same-day correction supply
  the envelope numbers (`$130=455`, `$131=451`, `$27=10`, `$21=1`).
- Second defect found while investigating: the arm handling used
  `M64 P0` / `G4 P0.20` / `M65 P0` to force a clean rising edge. With the pen
  already parked at GP2 the toolhead's readiness prerequisites are met, so that
  pair is exactly the two-phase magnetic arm: the first assertion is a
  `READY_ACK` and the second, inside the 3.0 s `MAG_REARM_WINDOW_MS`, moves the
  magnetic state into `SCAN_ACTIVE`.
- Change: `P116` now runs `G65 P111` - the reviewed single-owner X/Y home -
  between the GP2 full retract and the park, so the park happens with a known
  frame and under the controller's own soft limits; an out-of-envelope target
  is now refused as `Alarm:2` instead of being driven. The arm gap widened to
  `G4 P3.5`, longer than the rearm window, so a single assertion is a
  full-retract request again. The pasteable ioSender form, `firmware/README.md`,
  `firmware/grblhal/README.md`, `firmware/grblhal/macros/README.md`, and
  `docs/integration/INTERFACES.md` now carry the homed-frame precondition.
- Verification: not re-run on the machine; the corrected sequence has no bench
  evidence yet. Envelope arithmetic checked against the recorded `WSW-20260929-003`
  numbers, and the magnetic-arm collision read out of `toolhead_config.h` and
  `magnetic_homing.cpp`. `python tools\docs_index.py --write` and `--check`
  pass.
- Not verified: whether the controller was homed when it rammed. If it was, the
  home-then-park order still applies (it is what puts the move under the soft
  limit check) but the accepted park target itself must be re-derived before it
  is trusted again.
- Risk: the park target sits 5 mm inside the enforced Y end and exactly on the X
  pull-off edge, so setting drift makes the converter's own program-end park
  alarm too; recorded as roadmap technical debt. Homing inside the button also
  re-zeroes the frame, so re-register with `G65 P113` before the next job.
- Evidence: `RPSW-20260930-004`; `firmware/grblhal/macros/P116.macro`.
- Category: rp23cnc-software, windows-software, hardware, iosender, macro, p116,
  p111, park, g53, soft-limit, homing, safety, failed-approach
- Next action: with the pen at contact and the controller cold, press
  `PEN UP + PARK` and record the console output, whether the home runs before
  any park motion, the final `MPos`, and whether the park ends 5 mm short of the
  Y end with no alarm.

<a id="elog-20260930-manual-pen-up-and-park-macro"></a>
### 🟨 2026-09-30 06:59:01 -0500 - RP23CNC SOFTWARE/IMPLEMENTED - add a manual pen-up-to-lift-home and park macro

- Problem: the end-of-print clear -> GP2 full retract -> `G53` park sequence
  existed only inside a saved program. Between runs the owner could not lift the
  pen to the lift-home switch and clear the bed without starting another
  program, homing, or jogging by hand.
- Change: added `firmware/grblhal/macros/P116.macro` and documented the ioSender
  button `PEN UP + PARK` (`G65 P116`). It runs the self-contained modal
  preamble, `M5` plus `G65 P115 Q0` to prove the clearance before any gantry
  move, `M64`/`M65` to request the GP2 full retract inside the toolhead's 3.0 s
  `BOOT_LIFT_TIME_MS` bound, `M64` to release the arm, and `G53 G0 X-10 Y-436`
  to park off the bed. It contains no `$H` and does not home. The pasteable
  ioSender form is in `firmware/grblhal/macros/README.md` for a controller
  without the file.
- Verification: the packaged macro has not been run. Its retract half
  (`M64 P0`, `M5`, `M65 P0`, `G4 P3.0`, `M64 P0`) ran on the installed hardware
  during the 2026-09-29 F-05A session. Reviewed against Core 1's
  `STATUS_FULL_RETRACT_REQUESTED` rising-edge path and Core 0's `LIFTING` and
  retract-fault code; `python tools\docs_index.py --write` and `--check` pass.
- Not verified: the button has never been pressed. `P115 Q0` also inherits the
  unexplained roughly hourly `error[39]` from real printing, which here fails
  safe by leaving the gantry in place.
- Risk: `G53` needs a known machine position, and the park target and 3.0 s
  bound are duplicated between the macro and the converter's park settings.
- Evidence: `RPSW-20260930-003`; `firmware/grblhal/macros/P116.macro`.
- Category: rp23cnc-software, windows-software, iosender, macro, p116, p115,
  lift-home, gp2, park, g53, safety
- Next action: press `PEN UP + PARK` from `IDLE` with a registered G54 at
  contact and record the console output, the retract behaviour, and the final
  `MPos` against `G53 X-10 Y-436`.
- Correction, same day: the "contains no `$H` and does not home" design was
  wrong, and the first press rammed the gantry into `-Y`. See the earlier
  2026-09-30 07:09:09 entry and `RPSW-20260930-004`: `P116` now homes X/Y with
  `G65 P111` before the park, and the arm gap is 3.5 s rather than 0.20 s so a
  pen already at GP2 cannot start the two-phase magnetic arm.

<a id="elog-20260930-tag-fill-trails-for-bridging"></a>
### 🟨 2026-09-30 06:54:17 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - keep-down bridging is off by default and only joins generated fill trails

- Problem: the 2026-09-30 mandala print showed the pen dropping in blank space
  and zig-zagging across white paper. `mom.gcode` had 1,687 `(keep-down bridge)`
  moves in 367 chains (largest 13 bridges over 23 mm); the pre-fit generation
  had none. The 2026-09-24 "only between infill trails" rule was enforced as
  "both contours are open", which cannot tell a fill trail from the mandala's
  own open strokes, and the 0.964 fit rescale pushed those stroke gaps under the
  3.4 mm guard.
- Change: added `FillTrail`, a marker on contours produced by the fill code,
  preserved across element transforms, Y flip, scaling, pen-width compensation,
  bed clipping, plan placement, filtering and path reversal. `bridge_motion`
  now requires the new `keep_down_bridges` setting (default off) and both
  contours to be fill trails; the checkbox is in the Fill group and the preview
  uses the same rule. The tag is metadata and draws nothing.
- Verification: all eight test modules pass, including new tests that bridging
  is off by default and that two artwork strokes 2 mm apart are never bridged.
  On `samples/svg/spirit-logo-purple-rgb.svg`: fill off + option on -> 0
  bridges; fill on + option on -> 68 bridges / 569 M3, versus 0 bridges / 637 M3
  with the option off. `py_compile` and `docs_index --write/--check` pass. No
  print has been made with the new build yet.
- Not done: bridging ships off, so the mandala job pays roughly 48 minutes of
  extra pen cycles until a print verifies the tagged path; tracked in the
  roadmap.
- Evidence: `WSW-20260930-002`.
- Category: windows-software, infill, bridge, pen-up, correctness, preview
- Next action: regenerate and print a fill-heavy job with the option off, then
  optionally with it on to verify no connector appears outside a filled region.

<a id="elog-20260930-pen-force-band-15g"></a>
### 🟨 2026-09-30 06:27:19 -0500 - FIRMWARE/IMPLEMENTED - widened the 40 g pen-force band back to ±15 g

- Decision: keep the 40 g target set earlier the same day
  (`RPSW-20260930-001`) but return the target-ready band from ±10 g to ±15 g,
  so the hold band is 25-55 g rather than 30-50 g.
- Why: ±10 g is the tolerance that was widened to ±15 g on 2026-09-25 after
  high-speed friction lifted the pen, and a 2026-09-29 ±10 g trial had already
  been rejected; the lighter target was wanted, a third narrow-band experiment
  was not.
- Change: `CONTACT_READY_TOLERANCE_RAW` 50,388 -> 75,582 raw. The target
  constants stay 201,551 raw (40 g), the 75 g hard limit stays, and the 20 g
  relief offset stays, so relief still trips at 60 g - now exactly 5 g beyond
  the band top and 15 g below the hard limit.
- Verification: `arduino-cli compile` passed for
  rp2040:rp2040:sparkfun_promicrorp2350; `python tools\docs_index.py --write`
  and `--check` passed. No bench test, and the toolhead must be re-flashed.
- Risk: the light edge is now 25 g, 5 g below the previously validated 30 g
  bottom, so T-02/T-03 must confirm acceptable marking near the band's lower
  edge as well as no lift near the top.
- Evidence: `RPSW-20260930-002`;
  `firmware/pen_pressure/pro_micro_rp2350_toolhead/toolhead_config.h`.
- Category: firmware, hardware, toolhead, force-control, calibration, safety
- Next action: re-flash the toolhead, then run T-02/T-03 and record the achieved
  band, relief count, marking quality, and whether the pen stays down on fast
  strokes.

<a id="elog-20260930-pen-force-40g-band-10g"></a>
### 🟨 2026-09-30 06:24:53 -0500 - FIRMWARE/IMPLEMENTED - set the pen force target to 40 g with a ±10 g band

- Problem: after the 2026-09-29 38 g / ±10 g trial was rejected and 45 g /
  ±15 g restored, the operator decided the marking force should still come down,
  choosing 40 g with a ±10 g band (30-50 g) instead of the old 30-60 g.
- Change: `TARGET_FORCE_RAW_DELTA` and `CONTACT_RAW_DELTA` 226,745 -> 201,551
  raw (45 -> 40 g at 5,038.77 raw/g) and `CONTACT_READY_TOLERANCE_RAW`
  75,582 -> 50,388 raw (±15 -> ±10 g). The 75 g hard limit and the 20 g relief
  offset are unchanged, so the urgent-relief trigger moves from 65 g to 60 g:
  10 g beyond the band top and 15 g below the hard limit.
- Kept: the band bottom stays at 30 g, so the change only removes the heavier
  half of the old band.
- Verification: `arduino-cli compile` passed for
  rp2040:rp2040:sparkfun_promicrorp2350 (force-envelope `static_assert`
  evaluated); `python tools\docs_index.py --write` and `--check` passed. No
  bench test.
- Risk: ±10 g is the tolerance widened to ±15 g on 2026-09-25 after high-speed
  friction lifted the pen; the lower band top (50 g) may reduce that, but it is
  unproven. Re-verify on T-02/T-03, and adjust the band or hold cadence rather
  than reverting silently.
- Evidence: `RPSW-20260930-001`;
  `firmware/pen_pressure/pro_micro_rp2350_toolhead/toolhead_config.h`.
- Category: firmware, hardware, toolhead, force-control, calibration, safety
- Next action: re-flash the toolhead, then run T-02/T-03 and record the achieved
  band, relief count, and whether the pen stays down on fast strokes.

<a id="elog-20260930-mom-print-was-fitted-not-clipped"></a>
### 🟩 2026-09-30 05:03:53 -0500 - WINDOWS SOFTWARE/VERIFIED - the printed mom.gcode was auto-fitted, not clipped

- Problem: the 2026-09-29 entry predicted that the 189.81 mm `mom.gcode`
  artwork "will be clipped" by the new 185.0 mm reach cap, and a later
  diagnosis repeated that the printed fan tips were cut off. Both statements
  were wrong.
- Measurement: comparing the printed `mom.gcode` against
  `mom_resume_56877.gcode` (an unfitted slice of the earlier generation) in
  bed-local coordinates gives a bounding box of 376.814 x 376.819 mm for the
  resume versus 363.217 x 363.222 mm for the printed file - a uniform 0.96392
  scale on both axes - with the centre moved (1.570, -1.590) mm. Maximum radius
  189.812 -> 185.0000 mm, points beyond the cap 15,987 -> 0, and only 8 contour
  endpoints on the cap circle, so the cap removed essentially nothing.
- Conclusion: the printed program is the complete artwork at 96.4% scale with a
  small placement offset, produced by the default Fill-bed auto-fit. The fit
  rescales before the planner clips, so an over-size artwork is reduced rather
  than truncated. There is no content loss to fix.
- Boundary: a 1:1 print of a 189.81 mm artwork is not possible while the +Y work
  limit is 185.27 mm from the bed centre unless the planner becomes
  envelope-aware (choosing the bed angle so out-of-circle points face the
  roomier -Y and +X directions).
- Evidence: `docs/report/lab-notes/2026-09-30-mom-print-reach-fit-verification.md`.
- Category: windows-software, documentation, converter, reach, clipping,
  registration
- Next action: none required for this print; decide separately whether a 1:1
  size path (envelope-aware planning) is worth pursuing.

<a id="elog-20260930-calibrated-bed-ratio"></a>
### 🟩 2026-09-30 04:46:10 -0500 - WINDOWS SOFTWARE/IMPLEMENTED - calibrate the bed ratio to 12.03324 from three P112 surveys

- Problem: the 2026-09-30 mandala print drifted. Three independent outer-index
  surveys measured one bed revolution at `4331.818` (2026-09-11), `4331.930`
  (2026-09-24) and `4332.153` (2026-09-30) A motor-degrees against a converter
  that emitted 4320 for every commanded revolution: a +0.277% scale error that
  rotated the drawing by up to 0.95 degrees over that print's 341.3 degrees of
  accumulated bed winding, about 3 mm at the outer radius.
- Measurement: the 2026-09-30 `G65 P112` run captured entry/exit A
  `21529.373/21635.123` and `25861.976/25966.826` (widths 105.750/104.850),
  giving centres `21582.248` and `25914.401` and a spacing of `4332.153`.
  Three-run spread 0.335 motor-degrees. A `$103`, microstep, or motor
  step-angle error was ruled out: it would scale the count by about 2x or 0.5x,
  not 1.0028x.
- Change: converter `theta_drive_ratio` `12.0` -> `12.03324`, so the radius-aware
  A feed constant becomes 4331.97 motor-degrees per bed revolution
  automatically. The P100/P112/P103 outer-index gate moves from
  `4320 +/- 15` to `4332 +/- 10`. Current-state docs and the roadmaps' bed-ratio
  items were updated; the nominal 60T:720T hardware description stays nominal.
- Verification: all 72 unit tests pass; `docs_index.py --write/--check` pass. No
  print and no magnet-independent pointer check has been run with the new ratio
  yet, so this is implemented, not verified.
- Important: existing G-code files (including `samples/gcode/mom.gcode`) were
  emitted with the old ratio and must be regenerated before reprinting.
- Evidence: `WSW-20260930-001`;
  `docs/report/lab-notes/2026-09-30-p112-a-index-spacing-repeat.md`.
- Category: windows-software, rp23cnc-software, theta, kinematics, a-axis,
  calibration, registration, drift
- Next action: run the pointer check and a first test print with the new ratio,
  then record both.

<a id="elog-20260929-revert-pen-force-target"></a>
### 🟨 2026-09-29 20:01:40 -0500 - FIRMWARE/REVERTED - restored the pen force target to 45 g after a print run

- Problem: the 38 g target with a ±10 g band from `RPSW-20260929-004` was
  rejected after the operator watched a print run, so the setting had to go
  back before the next drawing.
- Change: restored `TARGET_FORCE_RAW_DELTA` and `CONTACT_RAW_DELTA` to 226,745
  raw (45 g) and `CONTACT_READY_TOLERANCE_RAW` to 75,582 raw (±15 g, a 30-60 g
  band). The 75 g hard limit is unchanged and the urgent-relief trigger returns
  to 65 g. The current-state documents were restored to match.
- Kept: the 10 ms coarse-pulse width, the 2:1 fine-pulse credit, and the 75 g
  hard-limit text that `RPSW-20260929-004` corrected. Those were documentation
  defects against the installed code, not part of the force decision.
- Failure history: ±5 g failed on 2026-09-23, ±10 g was widened to ±15 g on
  2026-09-25 for the same reason, and the 2026-09-29 ±10 g retry was rejected
  during printing. Do not narrow the band again without fixing the drift source
  and collecting per-stroke evidence.
- Verification: `arduino-cli compile` passed for
  rp2040:rp2040:sparkfun_promicrorp2350; `python tools\docs_index.py --write`
  and `--check` passed. No bench measurement, and the toolhead must be
  re-flashed with the restored build.
- Missing evidence: the exact failure mode seen in the print run (lighter
  marking versus the pen lifting) is not recorded yet; add it to T-02/T-03.
- Evidence: `RPSW-20260929-005` (implemented); `RPSW-20260929-004` (superseded).
- Category: firmware, hardware, toolhead, force-control, test
- Next action: re-flash the toolhead, then record the observed failure mode and
  re-run T-02/T-03 to confirm the restored 45 g / ±15 g behavior.

<a id="elog-20260929-lower-pen-force-target"></a>
### 🟨 2026-09-29 18:02:49 -0500 - FIRMWARE/IMPLEMENTED - lowered the pen force target to 38 g with a ±10 g band

- Problem: the operator judged the installed pen's marking force slightly too
  heavy. The integrated toolhead was holding a 45 g target with a ±15 g
  target-ready band, so the loop could legitimately sit anywhere in 30-60 g.
- Change: `TARGET_FORCE_RAW_DELTA` and `CONTACT_RAW_DELTA` 226,745 -> 191,473
  raw (45 -> 38 g at the E-09C 5,038.77 raw/g scale) and
  `CONTACT_READY_TOLERANCE_RAW` 75,582 -> 50,388 raw (±15 -> ±10 g). The 75 g
  hard limit and the 20 g urgent-relief offset are unchanged, so the new relief
  trigger is 58 g with 17 g before the hard limit.
- Assumption: the request did not name a band, so ±10 g was chosen as the
  narrowest band with prior bench history. ±5 g had already failed on
  2026-09-23 and ±10 g was the tolerance that lifted the pen on 2026-09-25, so
  this deliberately re-enters a known risk that T-02/T-03 must re-check.
- Documentation: corrected the force, pulse-width, and pulse-ratio values that
  had gone stale against the code in `firmware/README.md`,
  `firmware/pen_pressure/README.md`, `firmware/pen_pressure/CONTROL_STRATEGY.md`,
  `docs/integration/INTERFACES.md`, and `docs/testing/TEST_PLAN.md` (T-02/T-03).
  `firmware/pen_pressure/README.md` also still described 25 ms coarse pulses and
  a 13:1 coarse-pulse credit against the installed 10 ms / 2:1 constants.
- Verification: `arduino-cli compile` passed for
  `rp2040:rp2040:sparkfun_promicrorp2350` (82,600 bytes program, 16,236 bytes
  globals); the force-envelope `static_assert` is compile-time, so the new
  constants are accepted. `python tools\docs_index.py --write` and `--check`
  passed.
- Boundary: no bench measurement. The Pro Micro must be re-flashed, and the
  38 g / ±10 g combination is unverified until T-02 and T-03 run on the
  installed pen.
- Evidence: `RPSW-20260929-004`;
  `firmware/pen_pressure/pro_micro_rp2350_toolhead/toolhead_config.h`.
- Category: firmware, hardware, toolhead, force-control, test
- Next action: re-flash the toolhead, then run T-02 and T-03 and record the
  achieved band, relief count, and whether the pen stays down on fast strokes.

<a id="elog-20260929-level-1-system-decomposition"></a>
### 🟩 2026-09-29 14:31:39 -0500 - DOCUMENTATION/IMPLEMENTED - define the level-1 system decomposition

- Problem: the architecture document grouped the machine by folder and physical
  assembly, so cross-subsystem review could not name which system owns each side
  of a contract, and the Systems Integration in Robotics report had no stated
  level-0/level-1 decomposition.
- Decision: cut the top level along integration seams. Level 0 is the plotter
  system of interest. Level 1 is five mission-chain systems (1 host planning and
  operator, 2 motion control, 3 motion and actuation, 4 toolhead and tool,
  5 sensing and feedback) plus three cross-cutting systems (6 power and energy,
  7 safety and fault handling, 8 structure, cabling, and EMC). Components such
  as the TB6600, CS1238, and TMAG5273 remain level-2 items inside a system.
- Change: rewrote the Subsystems section as the level-0 statement, level-1
  tables with seams and integration evidence, and a worked
  bed-rotation-versus-cable-wrap tradeoff; retained the former table as the
  physical realization view and corrected its force sensor from HX711 to CS1238.
  Added the seam-ownership table to `docs/integration/INTERFACES.md`, pointed the
  report outline at the architecture document, and recorded `ADR-008`.
- Verification: documentation-only; every retained statement was compared with
  the previous revision; `python tools\docs_index.py --write` and `--check`
  passed; the scoped `git diff` was reviewed.
- Boundary: boundary names and seams changed only. No code, wiring, firmware, or
  configuration behavior changed, and no test evidence is newly claimed.
- Known issue: this entry sits above the log separator like the previous 87
  entries, so it is not reachable from the generated topic index; the roadmap's
  Known technical debt item covers the repair.
- Evidence: `RPSW-20260929-003`;
  `docs/architecture/SYSTEM_ARCHITECTURE.md`;
  `docs/decisions/ADR-008-top-level-system-decomposition.md`.
- Category: documentation, decision, project management, software, firmware,
  hardware, system-architecture, interfaces
- Next action: use the level-1 names in the report and in new impact
  investigations, and name the owning system when a subsystem document is next
  edited.

<a id="elog-20260929-reach-radius-drift-margin"></a>
### 🟨 2026-09-29 - WINDOWS SOFTWARE/IMPLEMENTED - re-derive the reach radius and give it a drift margin

- Problem: a `samples/gcode/mom.gcode` run stopped partway through contour 8713
  reversed with `Alarm:2 - Soft limit`, leaving the pen down. The program's own
  geometry measures 189.81 mm maximum radius - inside the 191.4 mm cap the
  converter had clipped to - so the file could not explain the alarm by
  itself, and a scan of every `G0`/`G1` target found nothing outside the
  configured envelope.
- Cause: the cap was a literal derived once from a bed center at machine
  `Y = -191.4`. HOME + REGISTER moves that center every session, and the
  recorded G54 `Y` offset has been `-189.980` (2026-09-24) and `-195.270`
  (2026-09-29) - a spread of more than 5 mm. The +Y edge is the machine's home
  position, so the margin to it *is* the drawable radius and a few millimetres
  of drift consumes the whole allowance.
- Change: `machine_reach_radius_mm` default `191.4 -> 185.0`, being the binding
  +Y margin from the 2026-09-29 registration (`$130=455`, `$131=451`, bed
  center `-232.449, -195.270`; +X 232.449, -X 222.551, +Y 195.270, -Y 255.730)
  less a 10 mm drift margin. The derivation, the four margins, and the
  instruction to re-derive after every registration are recorded in the
  settings comment and in `software/README.md`.
- Verification: 72 unit tests pass; the re-derivation was checked against the
  controller's `$$` and G54 readout. Nothing has been plotted from the new
  default yet. The immediate evidence is that this artwork at 189.81 mm now
  falls outside the cap and will be clipped.
- Not done: the cap is still a literal. Exposing `$130`/`$131` and the
  registered bed center in the converter, computing the cap from them, naming
  the binding direction in the UI, and warning when the artwork radius comes
  within a few millimetres of the cap is the durable fix and remains open.
- Category: windows-software, rp23cnc-software, converter, clipping, soft-limit,
  reachable-area, g54, alarm-2
- Risk: 10 mm is a judgement covering the 5.3 mm registration spread observed
  so far; tighten or widen it only against recorded registration data.
- Next action: regenerate the interrupted artwork with the new default and
  confirm it runs to completion, or continue with
  `samples/gcode/mom_resume_56877.gcode` first.
- Correction, same day: the 10 mm was first justified as a drift allowance. It
  is not drift. grblHAL builds a homed axis's soft-limit envelope in
  `limits_set_work_envelope()` as `[max_travel + pulloff, -pulloff]` when hard
  limits are enabled, so `$27 = 10` shortens the homed end of X and Y by 10 mm.
  The enforced work limits are X `-212.551..222.449` and Y
  `-245.730..185.270`, so +Y is 185.270 mm from the bed center, not 195.27.
  `mom.gcode` reaches work Y 189.544 - 4.27 mm outside - which is the alarm.
  The chosen 185.0 stands; the derivation text was corrected in settings.py,
  `software/README.md` and WSW-20260929-003.
- Evidence: `docs/changes/windows-software/2026/2026-09-29-reach-radius-re-derived-with-drift-margin.md`;
  `WSW-20260929-003`.

<a id="elog-20260929-f05a-gp27-prb-acknowledgement"></a>
### 🟩 2026-09-29 - RP23CNC SOFTWARE/VERIFIED - F-05A passed on the installed GP27/PRB handshake

- Problem: `P115` had been source-ready since 2026-09-21 and the toolhead had
  published contact- and clear-ready on GP27 since 2026-09-25, but no bench
  session had demonstrated the two working together, so the converter's
  handshake option stayed off and every generated program used fixed `G4`
  dwells.
- Measurement: with the pen parked at GP2, `Q0` accepted the verified initial
  clear and the controller read `Pn:ZAP`; a streamed `M3` + `G65 P115 Q7 B12`
  returned `release observed` then `completion observed` with
  `Pn:ZAP -> ZA -> ZAP`. The streamed strict pass gave three
  `P115 toolhead completion acknowledged` lines and no error 39. Both failure
  paths raised `error:39 - Value out of range`: a held-high level returned
  `P115 command completion did not clear its prior ready state`, and a
  disconnected `PROBE SIG` conductor returned
  `P115 toolhead ready acknowledgement timed out`. The controller input was
  independently proven by dry-contacting `PROBE SIG` to `PROBE GND`
  (`Pn:ZA -> ZAP`), and `U3` measured 0.147 V and 0.172 V asserted to
  `CTRL_GND`, matching the recorded ~0.2 V bench figure.
- Change: no production behaviour changed. Two streamed helper programs were
  added because a single-line send cannot capture a transition edge - the seek
  finishes before the next line is sent, so the macro only ever sees the
  settled state.
- Also resolved: an early `0 V` meter reading at `PROBE SIG` was a misreading
  and briefly misdirected the session toward the return wiring. The path was
  never faulty; several `Pn:ZA` samples that looked like a stuck-low fault were
  simply taken during seeks and other non-ready states.
- Not verified: the intermittent `error[39]` seen in real printing, roughly
  once an hour, was not reproduced. The contact-ready release hysteresis in
  `RPSW-20260929-001` is the targeted mitigation and still needs a real print
  run.
- Category: rp23cnc-software, windows-software, p115, gp27, prb, handshake,
  f-05a, commissioning
- Risk: the converter's **Wait for GP27 toolhead ready** default deliberately
  stays off pending the owner's decision, since the hourly miss is unexplained.
  Separately, the controller settings have drifted from the documented
  snapshot (`$21=1`, `$24=1000.0`, `$25=4000.0`, `$110=$111=10000.000`,
  `$131=451.000`); recorded as an open discrepancy, not a verified change.
- Next action: run a real print with the handshake enabled and the recover
  option on, with the toolhead live stream running, and record what the
  toolhead is doing when an `error[39]` occurs.
- Evidence: `docs/report/lab-notes/2026-09-29-f-05a-gp27-prb-acknowledgement-pass.md`;
  `samples/gcode/f05a-q7-edge-check.gcode`;
  `samples/gcode/f05a-p115-strict-pass.gcode`; `RPSW-20260929-002`.

<a id="elog-20260929-hold-contact-ready-hysteresis"></a>
### 🟨 2026-09-29 - RP23CNC SOFTWARE/IMPLEMENTED - hold the published contact-ready level through hold corrections

- Problem: preparing F-05A, the owner watched the controller status stream
  across `m5` and `m3`. `Pn:P` (the GP27/U3 `PRB` pen-transition level) stayed
  steady after `M5` but toggled between asserted and released during the `M3`
  contact hold while the machine sat at `MPos:0,0,0,0`. That violates the
  contract that the only LOW is the seek/lift transition, and it makes a
  `P115 Q1` acknowledgement able to take a momentary high as a completion edge
  or miss the level entirely.
- Cause: `STATUS_CONTACT_READY` asserted after three filtered CS1238
  conversions (about 4.7 ms at 640 SPS with the 16-sample average) but reset
  on any single conversion outside the ±15 g band. The hold loop that corrects
  an excursion is deliberately slow - three trend windows plus a 250 ms
  correction cadence - so the published level chattered whenever the held
  force touched the band edge.
- Change: release hysteresis in `updateReadyState()`. An established ready
  level survives any excursion inside the 20 g urgent-relief bound and is
  released only after the force stays beyond it for `CONTACT_READY_LOST_MS`
  (500 ms, two correction cadences). The assert side, the state changes, the
  fault paths, and the independent 75 g hard guard are unchanged.
- Verification: `arduino-cli compile --fqbn
  rp2040:rp2040:sparkfun_promicrorp2350` builds cleanly. Nothing has run on
  the toolhead yet.
- Not verified: the bench must repeat the `M3` observation and show a steady
  `Pn:P` plus `ready=[contact:1 ...]` through `HOLD_FORCE`. If the toolhead
  reads steady but `Pn:P` still toggles, the remaining fault is in the
  GP27 -> U3 -> `PRB` electrical path, not the firmware.
- Category: rp23cnc-software, toolhead, gp27, contact-ready, handshake, p115,
  f-05a
- Risk: `CONTACT_READY_LOST_MS = 500` is a supervised bench value; F-05A must
  also show that a genuinely lost hold still releases the level.
- Next action: flash this build, repeat the `m3` + `Pn:` capture with the
  toolhead `v` stream running, then continue the F-05A `Q0`/`Q1` sequence.
- Evidence: `docs/report/lab-notes/2026-09-29-f-05a-gp27-contact-state-flap.md`;
  `RPSW-20260929-001`.

<a id="elog-20260929-auto-fit-and-scale-aware-fill-cache"></a>
### 🟩 2026-09-29 - WINDOWS SOFTWARE/IMPLEMENTED - auto-fit to the bed, and a fill cache that follows the scale

- Problem: the owner asked for "an auto-fit option ... to scale the image to
  exactly within the bounds of the printable area". The two fit buttons already
  produced that size but only when pressed, and settings are not persisted, so
  the scale had to be re-derived every session.
- Defect found while building it: `raw_geometry_key()` omitted `scale`, but
  `parse_svg_geometry` is called with `scale=` and bakes the on-paper fill
  resolution for that scale into the parsed contours. Changing only Scale
  reused the previous fill and multiplied it by the new scale. On
  `samples/svg/kindergarten-house-sun.svg`, a `Scale 0.25` build following a
  `Scale 1.0` build gave 122 contours instead of 48 - roughly four times denser
  fill on paper than `Fill spacing mm` asked for. Every fit action changes only
  the scale, so this was the normal path.
- Change: `fit_mode` (`Fill bed (auto)` default, `Fit inside (auto)`,
  `Manual (use Scale)`) with the `Scale` field read-only while an auto fit is
  active and showing the scale the last build used. `fitted_settings()` applies
  the fit before planning; `PreviewWorker.run()` re-reads the geometry once when
  the scale changes, and a second build starts from the fitted scale so the
  extra read happens once per file. `fit_scale_to_radius()` now sizes exactly
  instead of shrinking only, so "fit inside" means the same thing in both
  directions. The preview buttons adopt their fit as the standing mode. The
  cache key now includes `scale` and `fit_mode`.
- Verification: 72 unit tests pass. The cache probe now reports 48 contours for
  both the cached and the fresh `Scale 0.25` build (was 122 for the cached one).
  An offscreen `MainWindow` probe confirmed the fill/inside/manual sizing, the
  once-per-file re-read, the read-only `Scale` field, and the `Scale` value
  written back after a build. An end-to-end `PreviewWorker` run on the sample
  logged `Auto-fit (Fill bed): Scale 1 -> 1.9672` and rebuilt 215 hatch passes
  at the corrected density.
- Rejected: defaulting `Fit` to `Manual` (settings do not persist, so the owner
  would re-select it every launch), re-fitting after planning (the fill is built
  during the geometry read), and keeping `fit_scale_to_radius()` shrink-only
  while the auto fit sized exactly.
- Category: windows-software, converter, ui, scale, reach, fill, cache
- Risk: auto-fit resizes artwork that was authored at a physical size; `Manual`
  restores literal document sizes. Recorded in WSW-20260929-002.
- Evidence: `WSW-20260929-002`.
- Next action: re-plot the owner's pattern file with the default auto-fit and
  judge the size and fill density, then decide on pen-relative fill density.

<a id="elog-20260929-fill-bed-and-recenter-fits"></a>
### 🟩 2026-09-29 - WINDOWS SOFTWARE/IMPLEMENTED - Fill bed sizes the bounds to the bed and both fits recenter

- Problem: the owner reported that Fit to bed "shrinks the image down within the
  bed way smaller than the bounds", that "the image bounds should touch the
  printable bounds", and that the fit "should center it".
- Cause: `fit_scale_to_radius()` sizes the circumscribed circle of the bounding
  box, so the corners land on the ring and the edges sit inside it. On the
  owner's `1157957 (1).svg` that is 300 x 225 mm inside a 382.8 mm-wide drawable
  circle - correct for "nothing clipped", but it reads as undersized. The fit
  also changed the size without clearing a dragged placement offset.
- Change: the single button is replaced by **Fill bed** (`fit_scale_to_span()`,
  bounding box sized to the drawable diameter, corners clipped, sizes both ways)
  and **Fit inside** (`fit_scale_to_radius()`, shrink only, nothing clipped).
  Both now clear `artwork_offset_x_mm` / `artwork_offset_y_mm`, so a fit places
  the drawing at the bed center. Each button is enabled only while it would
  change something, and the notice names both actions.
- Measurement on that file: Fill bed lands at `Scale 0.2605` (375 x 281 mm,
  corner radius 234.2 mm against the 191.4 mm reach, roughly 9% of the image
  area clipped at the corners); Fit inside lands at `Scale 0.2085`
  (300 x 225 mm, radius 187.4 mm).
- Verification: 72 unit tests pass, with new `artwork_span()` /
  `fit_scale_to_span()` cases in `software/tests/test_fit_to_bed.py`. An
  offscreen probe against the real `MainWindow` confirmed both fits, the
  recentring from offsets of 12.5 / -8.0 mm, the enable/disable states, and the
  red-to-green guide transition.
- Rejected: making the single button fill the bed (clipping is right for
  full-bleed artwork and wrong for a logo, so both behaviours stay named), and
  reporting a clipped-area percentage the notice cannot compute from the radius.
- Category: windows-software, converter, ui, scale, reach, placement
- Risk: Fill bed clips the four corners by design; the guide stays red after it
  and Fit inside is one press away to undo. Recorded in WSW-20260929-001.
- Evidence: `WSW-20260929-001`.
- Next action: re-plot the owner's pattern file with Fill bed and judge the
  clipped corners, then decide on pen-relative fill density.

<a id="elog-20260928-call-out-overscale-artwork-and-stale-previews"></a>
### 🟩 2026-09-28 - WINDOWS SOFTWARE/IMPLEMENTED - over-scale artwork and stale previews are now visible in the preview

- Problem: the owner reported that "the infill still looks terrible" with a
  screenshot whose `Fill spacing mm` read `0` while the plot clearly carried
  fill, on artwork that was silently cropped. Two planning mistakes were
  invisible in the window: artwork too large for the reach cap, and a preview
  that no longer matched the settings beside it.
- Measurement: the owner's `1157957 (1).svg` (VTracer export of a 1440 x 1080
  bitmap) is 1440 x 1080 mm at `Scale = 1.0`, radius 899.8 mm against a 191.4 mm
  reach cap - 4.7x too big, so only 7.4% of the image area was inside the
  circle, and that fragment alone was a 24.7 m pen-down path (~35 min). At
  `Scale = 0.25` the same file fits and the fill renders as a shaded drawing;
  Fit to bed lands it at `Scale 0.208`.
  The clipped plot still looked like a finished drawing, which is why the
  problem went unnoticed.
- Change: `artwork_radius()` and `fit_scale_to_radius()` in
  `converter_core/geometry.py`; the reach guide turns red while the artwork is
  clipped, the preview states the radius ratio, and a **Fit to bed** button sets
  `Scale` so the drawing fits with a 2% margin (it never enlarges). Every
  plan-affecting field and checkbox now marks the preview
  `Settings changed since this preview - press Preview to rebuild it.`;
  `install_preview()` clears the mark, and playback/estimate/display toggles are
  excluded on purpose.
- Verification: 67 unit tests pass, including 8 new cases in
  `software/tests/test_fit_to_bed.py`. An offscreen probe against the real
  `MainWindow` showed the warning text, the red guide, `1.0 -> 0.1842` after Fit
  to bed, the no-op path when the artwork already fits, and stale marking for
  field, combo, and checkbox edits but not for the display-only toggles.
  `samples/svg/kindergarten-house-sun.svg` still converts end to end.
- Not fixed here: fill density is still a manual millimetre guess. Pen-relative
  shading (`spacing = pen_diameter / coverage`), the owner's recorded next
  request, is untouched.
- Rejected: auto-fitting the scale on file selection (size is unknown until the
  geometry is parsed, and silently rewriting a user's field is worse than an
  explicit button), and reporting a clipped-area percentage instead of the
  radius ratio the clipping actually uses.
- Category: windows-software, converter, ui, scale, reach, clipping, preview
- Evidence: `WSW-20260928-002`.
- Next action: have the owner re-plot `1157957 (1).svg` after Fit to bed, then
  decide whether the fill still needs pen-relative density control.

<a id="elog-20260928-automatic-fill-and-settings-regroup"></a>
### 🟩 2026-09-28 - WINDOWS SOFTWARE/IMPLEMENTED - fill resolves its own source and the sidebar follows function

- Problem: the owner reported that unchecking raster shading left "only
  outlines but no fills on the svg images", and that the app is "much too
  complicated" to use. Both traced to the fill model, not to one wrong value:
  vector fill and raster shading were two competing mechanisms whose result
  depended on what the SVG happened to contain; an element with `fill="none"`
  contributed no fill region at all; and `Fill spacing mm` defaulted to `0`,
  which means disabled, so a fresh session produced no fill and no explanation.
- Change: `Fill spacing mm` defaults to `4` mm. The `Raster shading` checkbox
  became `Fill source` with `Auto` (default), `SVG shapes`, or `Image tone`.
  Auto hatches the SVG's own regions and switches to image tone only for an
  embedded `<image>` or a `url(#...)` paint server. Stroke-only elements now
  contribute the regions their *closed* outlines enclose, so line art fills
  inside its own outlines while open subpaths still contribute nothing. The
  `Shading` group became `Fill`, and settings that change the emitted program
  moved out of `Preview settings`: pen stroke width to `Pen`, bed
  diameter/margin and the gantry reach cap to a new `Machine` group with the
  G53 park, and the artwork offsets to `Geometry`.
- Result: the owner no longer chooses between mechanisms, and the log explains
  each build (`Fill: 4 mm crosshatch, 172 hatch passes inside the SVG's own
  regions.`) instead of silently doing nothing. `theta_mode` and
  `theta_resolver` are combos of implemented strategies, so a typo can no
  longer fall back to a different planner silently.
- Measurement: `samples/svg/kindergarten-house-sun.svg` through the real
  `PreviewWorker` offscreen at scale 0.8 - before: 150 clipped contours and
  1302 G-code lines with no interior fill; after: 190 contours and 2973 lines
  with 172 hatch passes inside the house, door, windows, and sun. A traced
  bitmap (`3383795.svg`, 823 filled paths) resolved to `shapes`: 11870 hatch
  passes, 76876 G-code lines, 9.6 s. The open-segment Calder Hall plotter
  export gained only 164 passes from closed glyph counters and renders
  unchanged at plot scale.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes, 59 tests, including the new `test_fill_source.py` and the narrowed
  line-art rule in `test_svg_style_inheritance.py`.
- Rejected: implicitly closing every subpath (the behaviour removed by
  WSW-20260927-001 after the owner reported leaked solid fill); detecting
  fillability by parsing the file on selection (minutes on a 1.9 MB trace, on
  the UI thread); and keeping the raster checkbox with only a better label.
- Category: windows-software, converter, ui, fill, hatch, line-art
- Risk: fill is now on by default, so outline-only plotting needs
  `Fill spacing mm = 0`. Recorded in WSW-20260928-001.
- Evidence: `WSW-20260928-001`.
- Next action: run a real plot of a filled trace and a line-art sample to
  confirm on-paper density before changing the 4 mm default again.

<a id="elog-20260928-direct-ethernet-link"></a>
### 🟩 2026-09-28 - HARDWARE/RP23CNC SOFTWARE/VERIFIED - direct host-to-controller Ethernet link at 10 Mbps

- Objective: reach the RP23CNC over Ethernet with no router, so a second client
  can read the controller while ioSender owns the USB port.
- Result: link is up and verified. Host adapter `Ethernet 3` at `10.10.10.1/24`
  with DHCP disabled and `*SpeedDuplex=2` (10BaseT Full_Duplex); controller at
  `10.10.10.2` via `$301=0`, `$302=10.10.10.2`, `$303=10.10.10.1`,
  `$304=255.255.255.0`. `ping 10.10.10.2` returns 2/2 replies at 1-3 ms, TTL
  255, and Telnet 23, HTTP 80, and FTP 21 all accept connections.
- Key finding: this adapter and the W5500 only link at **10 Mbps full duplex**.
  Four other combinations failed with the adapter reporting `Disconnected`,
  0 bps, zero bytes received, and the module's LEDs showing green for about a
  second then a brief orange flash: AutoSense/straight, 100 Mbps/straight,
  100 Mbps/crossover, and AutoSense/crossover. Both devices link normally to a
  router on their own - the adapter at 1 Gbps, the module with a solid green LED
  - so neither a bad cable nor a faulty device explains it.
- Also confirmed: the W5500 has no auto-MDIX, so a direct connection needs a
  crossover cable, while a switch port crosses internally and does not.
- Concurrent access: a Telnet session succeeded while ioSender held the USB
  port, and a second serial client was denied `COM9` at the same moment, so the
  host now has two independent paths to the controller.
- Verification: `docs/report/lab-notes/2026-09-28-direct-ethernet-link-bring-up.md`;
  `firmware/grblhal/config/machine-settings.md` (new Network section);
  `docs/hardware/WIRING_TABLE.md` COM-002 revised to version 0.8.
- Rejected: routing through the house network (a router in the path was
  undesirable), and replacing the adapter before checking whether the pair would
  agree at a lower speed.
- Category: hardware, rp23cnc-software, ethernet, network, telnet
- Next action: build the live progress tracker against the Telnet port, which is
  what this link was established to unblock.
- Evidence: `RPSW-20260928-001`.

<a id="elog-20260928-resume-from-actual-stop-17054"></a>
### 🟨 2026-09-28 - RP23CNC SOFTWARE/OPEN - corrected the plane.gcode stop to block 17054 and rebuilt the resume there

- Problem: the earlier recovery resumed at block 79297 because that was the row
  highlighted in ioSender, but the coordinates at 79297
  (X-38.7076 Y116.7914 A1159.0873) are nowhere near the machine. The reported DRO
  (X-5.766 Y86.401 A5683.616) matches exactly one line in `plane.gcode`: block
  17054, `G0 X-5.7699 Y86.4029 A5683.5875`, whose next calls are `M3` and then the
  `G65 P115 Q1` that timed out.
- Measurement: that is the signature of an M3 completion timeout - the pen was left
  up at the rapid and never engaged. Block 79297 is about 62,000 lines later, so the
  79301 resume skipped most of the plot and then ran the program's own ending (full
  retract plus `G53` park), which is why the pen went to park.
- Change: added `samples/gcode/plane_resume_17054_dwell.gcode`. It lifts, returns to
  the block-17054 point, re-issues the `M3` that timed out with a fixed dwell, then
  runs blocks 17057-79315 with every `G65 P115` wait replaced by the fixed `G4` dwell
  (0.8 s M5, 10.0 s first M3, 2.5 s later M3, 3.0 s full retract). Removed
  `samples/gcode/plane_resume_79297_dwell.gcode`, which resumed at the wrong point.
- Verification: 62,278 lines; no executable `G65 P115` call remains; all 36,679
  motion lines match `plane.gcode` 17055-79315 verbatim.
- Not verified: not run on the machine. The failed M3 left the pen up, so confirm
  PRB is inactive before Cycle Start.
- Category: rp23cnc-software, windows-software, gp27, p115, error-39, f-05a,
  recovery
- Next action: run this resume, then upload the updated `P115.macro` and run the
  `Q7`/F-05A bench sequence, because the M3 completion timeout is still the failure
  to explain.
- Evidence: `samples/gcode/plane_resume_17054_dwell.gcode`; `plane.gcode` block
  17054.

<a id="elog-20260928-plane-79297-p115-completion-timeout"></a>
### 🟨 2026-09-28 - RP23CNC SOFTWARE/OPEN - plane.gcode aborted on the P115 completion phase at block 79297

- Problem: the `plane.gcode` production run stopped near the end of the sheet at
  block 79297 with `[MSG:P115 toolhead ready acknowledgement timed out]` and
  `error:39 - Value out of range` (`Ln:29`, MPos
  -238.200,-108.725,21828.171 / DRO -5.766,86.401,5683.616).
- Measurement: that message is P115's **completion** branch, not its release
  branch, so GP27/PRB did go inactive inside the 0.50 s release bound and then
  never re-asserted ready. The 2026-09-25 `GP27_TRANSITION_LOW_MS` floor is not
  the failing step here; the toolhead did not reach contact-ready or clear-ready
  inside the completion bound. The reported DRO does not match the block-79297
  endpoint (X-38.7076 Y116.7914 A1159.0873) or any block start in the file, so
  the machine was not left at the fault point.
- Change: added `samples/gcode/plane_resume_79297_dwell.gcode`. It skips the
  failed call at block 79300 and does not re-run 79297-79300 (79297 was already
  drawn), lifts the pen, positions to block 79301's point (X-39.1911 Y115.9621
  A1159.0873), then runs blocks 79301-79315 with the fixed `G4` dwells instead of
  `G65 P115`, with A shifted +4320 motor degrees so the lead-in is about 208
  degrees instead of a one-turn spin. No controller, macro, or converter
  behaviour changed.
- Verification: the recovery file's motion lines match `plane.gcode`
  79301-79315 exactly apart from the A shift, its two pen transitions and the
  full retract are dwells, and the body contains no `G65 P115` call.
- Not verified: the recovery has not been run on the machine, and F-05A remains
  open. A completion timeout on a pen clear also means the pen was never proven
  clear, so confirm PRB is inactive before Cycle Start.
- Category: rp23cnc-software, windows-software, gp27, p115, error-39, f-05a,
  recovery
- Next action: run the recovery, then upload the updated `P115.macro` and run the
  `Q7` measure pass with F-05A to record which phase, and how long, the installed
  toolhead actually needs.
- Evidence: `samples/gcode/plane_resume_79297_dwell.gcode`;
  `firmware/grblhal/macros/P115.macro`; `RPSW-20260927-002`.
- Correction: the stop was later identified as block 17054, not 79297. That
  artifact was removed and replaced by `plane_resume_17054_dwell.gcode`; see the
  2026-09-28 correction entry above.

<a id="elog-20260927-add-p115-recover-mode"></a>
### 🟨 2026-09-27 - RP23CNC SOFTWARE/IMPLEMENTED - add a lift-and-continue recover mode to the P115 handshake

- Problem: the warn-only `P115` fallback still risked dragging the pen when the
  missed transition was an `M5` lift. The operator wants an `error[39]` miss on
  a complex print to lift the pen and resume at the next command rather than
  abort the sheet.
- Change: `P115.macro` gains `W2` recover. On a timeout it warns, issues `M5`
  to lift the pen to the fail-safe state, dwells for the pen-up clearance, and
  returns without `error[39]`. The converter's `toolhead_handshake_warn_only`
  setting becomes `toolhead_handshake_recover`: normal M3/M5 transitions emit
  `A<pen-up dwell> W2`, while the end-of-print full-retract wait stays `A3 W1`
  (warn + dwell, no lift) because the Aux0/GP28 arm drives that retract.
- Verification: `python tools\validate_homing_macro.py` passes with exactly two
  guarded `M5` recover lifts and no axis/Aux0 command; the converter test suite
  passes with the recover emission sequence `Q0 A0.8 W2` / `Q1 B12 A0.8 W2` /
  `Q1 A0.8 W2` / `Q0 A3 W1`.
- Not verified: nothing has run on the controller; `W2` argument delivery and
  the `M5`-then-continue path need the motorless macro checks and F-05A.
- Category: rp23cnc-software, windows-software, p115, gp27, handshake,
  error-39, recover
- Next action: upload the updated `P115.macro`, run `G65 P115 Q7` in each pen
  state, then run F-05A with the recover checkbox ticked.
- Evidence: `RPSW-20260927-002`.

<a id="elog-20260927-parameterize-p115-bounds"></a>
### 🟨 2026-09-27 - RP23CNC SOFTWARE/IMPLEMENTED - parameterize the P115 handshake bounds and add a warn-only mode

- Problem: the fatal `G65 P115` guard aborted healthy programs because its
  bounds were constants. The program's first `M3` seeks from the GP2 lift-home
  switch and is measured at about 7 s against a fixed 5.00 s completion bound,
  and any genuine miss aborted the whole sheet.
- Change: `P115.macro` snapshots the `G65` arguments into numbered locals and
  accepts `B<seconds>` (completion), `C<seconds>` (release), `D<seconds>`
  (poll), `A<seconds>` (fallback dwell), and `W1` (warn-only), all defaulting to
  the commissioned values. `Q7` measures both phases and reports them without
  raising `error[39]`. The converter passes a `B` bound derived from
  `pen_down_first_ms` on the first `M3` only, and warn-only mode emits the
  fixed-dwell equivalent as `A` plus `W1`.
- Verification: `python tools\validate_homing_macro.py` passes with the new
  required tokens and the unchanged "observe GP27 only" scan; 51 converter
  tests pass, including the first-down bound (`B7`/`B12`) and the exact
  warn-only emission sequence.
- Not verified: nothing has run on the controller. Macro argument delivery,
  the `Q7` prints, and the warn-only fallback need the motorless macro checks
  and the F-05A bench session; the strict guard still needs the flashed
  `GP27_TRANSITION_LOW_MS` firmware before the converter checkbox can be
  re-defaulted on.
- Category: rp23cnc-software, windows-software, p115, gp27, handshake,
  error-39, warn-only
- Next action: upload the updated `P115.macro`, run `G65 P115 Q7` in each pen
  state, record the phases, then run F-05A with the converter checkbox ticked.
- Evidence: `RPSW-20260927-001`.

<a id="elog-20260927-restore-dwell-default"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - restore the fixed-dwell default until F-05A passes

- Problem: the converter defaulted **Wait for GP27 toolhead ready** on
  (2026-09-25), so every generated program wrapped each M3/M5 in a fatal
  `G65 P115`. One missed GP27 completion edge raises `error[39]` and aborts the
  streaming job mid-print; `F-05A` is still open, and the interface contract
  still requires the fixed-dwell default until the force, clear, and GP27 tests
  pass.
- Change: `toolhead_status_handshake` and its Qt checkbox seed default to
  `False`. The `G65 P115` path is unchanged and stays available as an explicit
  opt-in for a commissioned handshake.
- Verification: the new regression test
  `test_default_program_avoids_the_uncommissioned_gp27_handshake` failed first
  against the old default (`AssertionError: True is not false`) and passes after
  the change; a default program emits no `G65 P115` line and still emits the
  `G4` dwells; `python -m unittest discover -s software\tests -p "test_*.py"`
  passes, 49 tests.
- Category: windows-software, converter, gp27, p115, error-39, dwell
- Next action: flash the 2026-09-25 `GP27_TRANSITION_LOW_MS` firmware to the
  toolhead and complete the F-05A bench record, then re-default the checkbox on.
- Evidence: `WSW-20260927-008`.

<a id="elog-20260927-drag-artwork-placement"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - drag the artwork on the bed to place it

- Problem: `plan_program` centres the artwork's *bounding box* on the registered
  bed centre, which is not its visual centre for artwork with stray marks or an
  asymmetric outline. The F15 cutaway lands visibly down and to the left of the
  bed centre for that reason, and there was no way to correct it.
- Change: new signed settings `artwork_offset_x_mm` and `artwork_offset_y_mm`
  (Preview settings). `plan_program` places the artwork centre at that offset
  from the bed centre; the reachable disc is fixed on the bed, so the clip is
  expressed in artwork coordinates about `source_center - offset` and the
  placement is applied when the contours move into the bed frame. With `(0, 0)`
  the behaviour is unchanged.
- Preview: the vertex shader takes a `shift` uniform. Left-drag moves the
  artwork and Shift+left, middle, or right drag pans; a `placementChanged`
  signal writes the drag into the two settings fields. The bed and reach circles
  stay pinned to the bed centre - they mark fixed machine geometry - and only the
  artwork and its tool path shift.
- Verification: planner offset `(0,0)` on `stripe_stroke_test.svg` gives
  x[-36.765, 36.765] y[-19.350, 19.350]; offset `(10, -5)` gives
  x[-26.765, 46.765] y[-24.350, 14.350], an exact translation with the contour
  count unchanged. Offscreen, `set_planned_offset((10,-5))` yields delta
  `(0,0)` and a following `set_placement((25,-5))` yields delta `(15,0)`.
  `python -m unittest discover -s software\tests -p "test_*.py"` passes, 48 tests
  including 5 new placement cases.
- Not verified: the GLSL change. Compiling the vertex shader needs a real
  OpenGL context, which this environment does not provide, so the shader was
  reviewed by eye and everything around it tested offscreen. Confirm the preview
  still draws on first run.
- Rejected: moving the bed and reach circles with the drag. They mark fixed
  machine geometry; no change was needed because `preview_center` is already
  `plan["center"]`, the bed centre.
- Category: windows-software, converter, preview, placement, bed
- Next action: confirm the preview renders after the shader change, and check
  that dragging a part past the green circle plus Preview trims it as expected.
- Evidence: `WSW-20260927-007`.

<a id="elog-20260927-preview-keep-down-connectors"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - show keep-down connectors in the preview

- Problem: line-family infill began chaining passes, but the preview still drew
  them as separate strokes, so a solid fill did not look like the continuous
  serpentine the G-code produces.
- Cause: the connector was already emitted as a draw move with
  `strategy: "keep_down_bridge"`, but both of its bed endpoints were set to the
  destination (`bed_start: path[0], bed_end: path[0]`), making it a zero-length
  segment in the bed frame. The blue base layer and the drawn-path layer are
  built from bed coordinates, so neither could show it.
- Change: `software/converter_core/gcode.py` sets the bridge move's `bed_start`
  to the previous path's last point; `software/qt_svg_to_gcode.pyw` appends each
  keep-down connector to the base `artwork` layer, since connectors are not part
  of the clipped contour set.
- Verification: dense linear fill, 20 x 20 mm square at 0.3 mm spacing - 86
  bridge moves with 0 zero-length bed segments, and 179 draw moves drawn as 6
  strokes with 5 pen lifts and 0 discontinuities inside a down-stroke. The base
  layer gained exactly 86 segments, matching the bridge count.
  `python -m unittest discover -s software\tests -p "test_*.py"` passes, 43 tests.
- Rejected: rebuilding the base layer from the draw moves. It would include the
  connectors for free, but the moves are subdivided into sub-millimetre steps, so
  the base layer would grow by an order of magnitude in vertices for no visual
  gain.
- Category: windows-software, converter, preview, infill, serpentine
- Next action: none. The red machine-frame pen-down overlay is unchanged and
  still diverges from the bed-frame base layer when the bed is rotated.
- Evidence: `WSW-20260927-006`.

<a id="elog-20260927-chain-line-family-infill-passes"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - chain line-family infill passes instead of lifting between them

- Problem: `line_region_contours` already emits consecutive hatch rows
  head-to-tail - it reverses every other row for that reason - but `bridge_motion`
  only let the pen stay down for `concentric`, `triangular`, `diamonds`, and
  `hexagonal`. Every `linear`, `crosshatch`, `diagonal`, `diagonal_crosshatch`,
  and `cubic` pass therefore paid its own M5 / handshake / G0 / M3 round trip.
- Measurement: a 40 x 40 mm filled square at 0.3 mm spacing produced 183 passes,
  184 pen cycles, 0 bridges, and a 0.424 mm connector between consecutive passes -
  narrower than the 0.3 mm pen tip it refused to draw. Drawn path length was
  already optimal at 5,256 mm against an ideal `area / spacing` of 5,333 mm, so
  the whole loss was pen cycles.
- Change: `software/converter_core/gcode.py` adds those five line-family patterns
  to `bridge_patterns`. The existing gap guards decide whether a connector is
  worth drawing, which makes the change self-limiting: a line-family connector
  measures `spacing / cos(angle)`, so it exceeds `max(spacing x 0.85, pen x 6)`
  at shading spacing and is rejected, while at fill spacing it is a fraction of a
  millimetre and is drawn.
- Result on `spirit-logo-purple-rgb.svg` at `Fill spacing 3`, crosshatch:
  planned jobs 1,260 unchanged, pen cycles 1,260 -> 227, and draw length
  53,317 -> 54,326 mm (+1.86%). Connectors total 1,009 mm, median 0.98 mm. At the
  measured 1.2 s seek plus 0.46 s clear, that removes about 29 minutes of pen
  actuation for about 1.4 minutes of extra drawing.
- Verification: sparse fills are unchanged where the guard rejects the connector -
  `linear` at 3.0 mm spacing gives 19 passes, 20 pen cycles, 0 bridges, and
  `diagonal` at 3.0 mm gives 13 passes, 14 cycles, 0 bridges.
  `python -m unittest discover -s software\tests -p "test_*.py"` passes, 41 tests
  including 4 new bridging cases.
- Rejected: a second, tighter gap rule for line families specifically. The
  existing guard is the converter's single criterion for "short enough to draw",
  and a per-family rule would be harder to predict.
- Category: windows-software, converter, infill, pen-cycle, print-time
- Next action: judge the connectors on a plot. They are drawn ink, capped at
  `max(spacing x 0.85, pen x 6)`; invisible on dense fills, small serrations on
  sparse shading, and the lever is the `pen x 6` floor.
- Evidence: `WSW-20260927-005`.

<a id="elog-20260927-preview-machine-reach-guide"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - draw the gantry reach in the preview and report the artwork radius

- Problem: choosing a scale required guessing whether the artwork stayed inside
  the area the gantry can reach. `plan_program` already clipped to
  `machine_reach_radius_mm`, so the limit was enforced but invisible - over-scale
  artwork was trimmed silently rather than shown.
- Prompt: ioSender's **Program limits** panel was being read as a machine
  envelope check. It is not one. It reads every coordinate literally, so the
  closing `G53 G0 X-10 Y-436 (park home)` line - machine coordinates, outside
  the work frame by design - is counted as a work coordinate and made the panel
  claim a 597 mm Y span on a 451 mm machine. Parsing the file directly gives work
  extents X -125.139..92.723 and Y -161.883..161.151, which with the recorded G54
  of `-232.478, -190.154` land at machine X -357.6..-139.8 and Y -352.0..-29.0,
  both inside the `$130=455` / `$131=451` envelope at about 78% of travel.
- Change: `software/qt_svg_to_gcode.pyw` builds a `reach_circle` buffer of radius
  `machine_reach_radius_mm` about the preview center, drawn in green and toggled
  by **Show machine reach guide**. `MainWindow.reach_summary()` reports the
  artwork radius about its own center against that reach, measured from
  `raw_contours` before clipping, and prints the result to the preview log and
  status line.
- Verification: offscreen smoke test - the guide holds 480 vertices and every one
  sits exactly 191.4000 mm from the preview center; the summary reads "artwork
  radius 200 mm exceeds 100 mm by 100 mm; the excess is clipped" for an
  over-scale fixture and "artwork radius 40 mm is inside 100 mm" for an in-scale
  one. `python -m py_compile software\qt_svg_to_gcode.pyw` passes and
  `python -m unittest discover -s software\tests -p "test_*.py"` passes, 37
  tests.
- Rejected: reading the envelope from the controller (`$130`, `$131`) and the
  work offset. The converter drives neither, so it would need new settings and
  would guess at a G54 that P100/P113 owns.
- Category: windows-software, converter, preview, gantry-reach, soft-limit
- Next action: none. The guide is a scaling aid only; it does not model G54, and
  the roadmap already tracks recomputing the reach radius if the bed center moves.
- Evidence: `WSW-20260927-004`.

<a id="elog-20260927-fill-margin-pull-back"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - apply the fill bleed margin by pulling back clipped passes

- Problem: vector shading on the F15 cutaway trace put 3,342 of 10,518 hatch
  endpoints outside the fill region, some by 10.3 mm. The clipping was correct -
  every endpoint sat inside the region it was handed. The region was wrong:
  `_inset_fill_region` reported 7,400 mm^2 against a true region of 10,110 mm^2,
  adding 1,337 mm^2 outside the fill and removing 4,047 mm^2 of it.
- Cause: that helper offset each subpath independently and chose the direction
  from a centroid-containment guess. That is only valid for disjoint or strictly
  nested subpaths. A bitmap trace is thousands of mutually overlapping subpaths,
  and offsetting them independently cannot preserve even-odd parity - growing
  one flips parity in the ring around it, so the errors compound over 4,875
  subpaths.
- Ruled out: a wrong fill rule. A nonzero winding test agreed with even-odd on
  every sampled endpoint (0/120 and 120/120), so the region was genuinely being
  computed wrongly rather than under the wrong rule.
- Change: `software/converter_core/geometry.py` clips hatch to the fill region
  exactly as drawn and applies the margin by shortening the ends the clip
  created (`clip_segment_to_region(..., pull_back=...)`). A pass can therefore
  only be shortened, never moved outward. `_inset_fill_region` was removed;
  `inset_polygon_simple` remains in use by `concentric_region_contours`.
- Result: endpoints outside the true fill region `3342 / 10518` -> `0 / 4440`,
  and the geometry stage got faster rather than slower: 1.83 s -> 1.54 s.
- Verification: well-behaved artwork barely moves - total hatch length is
  unchanged on `kindergarten-house-sun`, `m06-xy-theta-lettering`, and the
  Constitution preamble, and within +0.04% to -0.25% on
  `center-magnet-raster-math`, `raster-shading-math`, and
  `spirit-logo-purple-rgb`.
  `python -m unittest discover -s software\tests -p "test_*.py"` passes, 37
  tests including 2 new pull-back cases;
  `python -m py_compile software\qt_svg_to_gcode.pyw` passes.
- Rejected: keeping the offset where the centroid guess is valid and falling back
  only when a self-check detects corruption. Detecting it soundly means
  comparing two even-odd regions, which costs more than the fix.
- Category: windows-software, converter, fill, hatch, correctness
- Next action: judge the first plot of a corrupted-region file from scratch,
  because the tone changes wherever the old region was wrong. Shape patterns
  (`dots`, `circles`, lattice tiles) no longer get a boundary margin at all.
- Evidence: `WSW-20260927-003`.

<a id="elog-20260927-fill-region-spatial-index"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - accelerate fill generation with a polygon spatial index

- Problem: converting `F15_cutaway_black_white_clean_vector.svg` (one compound
  path with 4,875 subpaths) spent 134 s in the geometry stage and 2 s in motion
  planning, so the progress bar stalled before the work that its label named.
  Two quadratic costs dominated: `_inset_fill_region` ran 23.8 M containment
  tests (17 s) to classify outer boundaries from holes, and
  `line_region_contours` clipped each of ~230 hatch rows against all 31,817
  polygon edges (31 s per shade level). `spirit-logo-purple-rgb.svg` hit the
  same code for 79.6 s.
- Change: `software/converter_core/geometry.py` gains `_PolygonGrid`, a uniform
  bounding-box grid over the fill polygons that also caches each polygon's
  closed edge list. `_inset_fill_region` and `line_region_contours` build one
  grid per region and pass it into `clip_segment_to_region` and
  `_point_in_polygons_even_odd`, which still run the original exact predicates.
  Below 8 polygons the grid is skipped so small regions are unaffected.
- Result: F15 geometry 134.19 s -> 1.83 s; spirit logo 79.60 s -> 45.10 s.
- Verification: geometry output is provably unchanged. The serialised contour
  lists for every `samples/svg/*.svg` plus the F15 file hash to
  `b8f6a5d8...b603e9e3` both before and after, and a per-file normalised
  comparison reports ALL MATCH.
  `python -m unittest discover -s software\tests -p "test_*.py"` passes, 36
  tests including 5 new index-identity cases;
  `python -m py_compile software\qt_svg_to_gcode.pyw` passes.
- Rejected: swapping the exact containment and intersection predicates for
  approximations. Keeping them makes the identity check meaningful.
- Category: windows-software, converter, performance, fill, hatch
- Next action: index at edge level for regions built from a few very large
  polygons - the spirit logo is 105 polygons but 83,233 points, so the grid
  cannot narrow anything and it remains 45 s.
- Evidence: `WSW-20260927-002`.

<a id="elog-20260927-resolve-inherited-svg-presentation-attributes"></a>
### 🟨 2026-09-27 - WINDOWS SOFTWARE/IMPLEMENTED - resolve inherited SVG presentation attributes

- Problem: enabling shading hatched the interior of every outline path instead
  of only the regions the artwork meant to shade. `style_value()` read
  presentation values from the element alone, so the `fill="none"` and stroke
  declared on a wrapping `<g>` never reached any child, and each child fell back
  to the SVG initial fill of black. `_element_is_visible()` then accepted that
  phantom fill as proof of visibility, so one defect both drew and hatched the
  elements.
- Change: `software/converter_core/geometry.py` resolves `fill`, `fill-opacity`,
  `stroke`, `stroke-opacity`, `stroke-width`, `visibility`, and `opacity`
  through the element tree, honours `display="none"` as a subtree suppression,
  and threads the resolved mapping through `parse_svg_geometry()`'s `walk()` into
  `element_contours()`. The SVG initial value of black still applies when
  nothing declares a fill, so implicit-fill artwork is unchanged.
- Measurement: `samples/svg/kindergarten-house-sun.svg` with `Fill spacing 4` and
  `crosshatch` produced 346 contours / 335 hatch segments before the change and
  20 / 9 after - identical to the same file with shading disabled.
- Verification: `python -m unittest discover -s software\tests -p "test_*.py"`
  passes, 31 tests including 6 new inheritance cases;
  `python -m py_compile software\qt_svg_to_gcode.pyw` passes.
- Rejected: treating "has a stroke and declares no fill" as stroke-only. It fixes
  the reported file but silently drops artwork that relies on the implicit black
  fill.
- Category: windows-software, converter, svg, shading, fill
- Next action: pen-relative shading (`spacing = pen_diameter / coverage`), which
  was deferred until the fill regions could be trusted.
- Evidence: `WSW-20260927-001`.

<a id="elog-20260925-auto-clear-fault-on-pen-up"></a>
### 🟨 2026-09-25 - RP23CNC SOFTWARE/IMPLEMENTED - auto-clear a latched fault on pen-up

- Evidence: the machine needed the Arduino IDE serial console (`c`, then `a`)
  whenever the toolhead latched a fault, including at startup, because the
  controller had no way to clear it. The controller already sees the fault via
  the dropped GP27 ready signal, so the serial step was redundant for recovery.
- Change: a latched `FAULT` now auto-clears when GP29 is released (M5) for
  `FAULT_AUTO_CLEAR_MS` (500 ms): retract to GP2 and hand control back to GP29.
  A persistent fault re-latches on the next M3, and the serial `c`/`a` path is
  unchanged for bench work.
- Verification: `arduino-cli` compile passes. Behavioral confirmation is
  outstanding.
- Category: firmware, toolhead, fault, recovery
- Evidence: `RPSW-20260925-006`.

<a id="elog-20260925-raise-hold-band-35-55g"></a>
### 🟨 2026-09-25 - RP23CNC SOFTWARE/IMPLEMENTED - move the hold band to 35-55 g

- Change: `TARGET_FORCE_RAW_DELTA` and `CONTACT_RAW_DELTA` 201551 -> 226745
  (40 g -> 45 g), moving the +/- 10 g hold band from 30-50 g to 35-55 g. Band
  width and the 75 g hard limit are unchanged.
- Verification: `arduino-cli` compile passes; the target stays under the safety
  clamp (max target 55 g) and the hard-limit assert still holds.
- Finding: urgent relief (target + 15 g) moves to 60 g, leaving 15 g of headroom
  to the 75 g ceiling instead of 20 g.
- Category: firmware, force, hold-band
- Evidence: `RPSW-20260925-005`.

<a id="elog-20260925-lower-pen-down-dwell"></a>
### 🟨 2026-09-25 - WINDOWS SOFTWARE/IMPLEMENTED - lower the pen-down dwell default

- Change: `pen_down_ms` default 3500 -> 2500 ms, matching the faster warm seek.
- Verification: the 24 converter tests pass.
- Category: software
- Evidence: `WSW-20260925-002`.

<a id="elog-20260925-default-gp27-handshake"></a>
### 🟨 2026-09-25 - WINDOWS SOFTWARE/IMPLEMENTED - default the GP27 handshake on

- Evidence: the handshake was validated on the commissioned machine, so keeping
  it opt-in required ticking a checkbox every session for no reason.
- Change: `toolhead_status_handshake` defaults to true, so generated programs
  emit `G65 P115` instead of the fixed `G4` dwells without an extra step.
- Verification: the 24 converter tests pass; a default `Settings()` program
  emits `G65 P115 Q0`/`Q1`. Two M-06 pen-free tests were updated to opt out
  explicitly.
- Category: software, gp27, handshake
- Evidence: `WSW-20260925-001`.

<a id="elog-20260925-raise-hard-force-limit-75g"></a>
### 🟨 2026-09-25 - RP23CNC SOFTWARE/IMPLEMENTED - raise the hard-force limit to 75 g

- Evidence: the operator wanted more headroom above the 40 g target. The urgent
  relief fires at 55 g (target + 15 g) and the ceiling was 65 g, leaving only
  10 g of headroom.
- Change: `HARD_FORCE_RAW_DELTA` 327520 -> 377908 (65 g -> 75 g). Target and
  band unchanged, so the 55 g relief now has 20 g of headroom below the ceiling.
  75 g remains inside the E-09C 0-90 g calibration.
- Verification: `arduino-cli` compile passes; the hard-limit static assert and
  the target clamp (max target now 55 g) still hold.
- Category: firmware, force
- Evidence: `RPSW-20260925-004`.

<a id="elog-20260925-enable-gp27-normal-print-status"></a>
### 🟨 2026-09-25 - RP23CNC SOFTWARE/IMPLEMENTED - enable the GP27 normal-print status

- Evidence: with T-01H accepted and F-08's endpoint items verified by the P113
  runs, the only remaining piece of the normal-print handshake path was the
  master switch plus the on-bench P115 validation.
- Change: flipped `GP27_NORMAL_STATUS_ENABLED` true, so the toolhead asserts GP27
  with contact-ready (M3) and clear-ready (M5) while the magnetic protocol is
  disarmed. Marked F-08 passed; F-05A remains as the P115 on-bench check.
- Verification: `arduino-cli` compile passes. The flag alone does not change
  generated programs until `P115.macro` is installed and the converter box is
  ticked.
- Category: firmware, toolhead, gp27, handshake
- Evidence: `RPSW-20260925-003`.

<a id="elog-20260925-accept-t-01h-and-recover-implausible"></a>
### 🟨 2026-09-25 - RP23CNC SOFTWARE/HARDWARE/VERIFIED - accept T-01H and recover from implausible readings

- Evidence: T-01H was accepted on a measured 1.75 mm pen-tip gap and a
  four-cycle capture (contact ~40-47 g, release to ~0 g), on top of production
  prints each running hundreds of M3/M5 cycles. Separately, a CS1238 glitch
  burst had produced a `CS1238 reading implausible` fault that latched and
  dragged the pen, which the operator wanted to auto-recover like the
  hard-limit overshoot.
- Change: flipped `PEN_CLEAR_VALID` true (T-01H accepted) and extended the
  bounded auto-recovery to the implausible-reading burst (reset streak, lift via
  `CLEARANCE_LIFT`, re-seek, capped by `HARD_LIMIT_RECOVERY_MAX`). The dead
  sensor read-timeout path still latches.
- Verification: `arduino-cli` compile passes for `rp2040:rp2040:sparkfun_promicrorp2350`.
  Behavioral confirmation of the implausible recovery is outstanding.
- Category: firmware, hardware, toolhead, test
- Evidence: `RPSW-20260925-001`; `RPSW-20260925-002`;
  `docs/report/lab-notes/2026-09-25-t-01h-clearance-confirmed-across-print-runs.md`.

<a id="elog-20260925-t-01h-clearance-across-print-runs"></a>
### 🟨 2026-09-25 - HARDWARE/VERIFIED - confirm the 57 ms clearance across print runs

- Evidence: the operator reported that across several complete letter prints
  the pen settled clearly above the paper after every 57 ms `M5` clearance
  pulse, with no drag, marking, or stray contact. Each print is hundreds of
  `M3`/`M5` cycles, well past the 30-cycle T-01H requirement.
- Change: documentation only. Recorded the production-print evidence for T-01H,
  confirming the clearance pulse behaviorally. The measured pen-tip gap and a
  force trace with `F_contact_on`/`F_release_off` remain the only formal items.
- Verification: behavioral (operator-reported, production runs). The 57 ms
  value is `PEN_CLEAR_EXTRA_LIFT_MS` in `toolhead_config.h`; `PEN_CLEAR_VALID`
  stays false until the measured record exists.
- Category: hardware, test, toolhead
- Evidence: `docs/report/lab-notes/2026-09-25-t-01h-clearance-confirmed-across-print-runs.md`.

<a id="elog-20260924-raise-force-envelope-5g"></a>
### 🟨 2026-09-24 - RP23CNC SOFTWARE/IMPLEMENTED - raise the force envelope 5 g

- Evidence: the operator reported the pen losing contact with the paper during
  printing. The target (35 g) sat in a +/- 10 g band with a 60 g ceiling, and
  the pen was seen to lift off mid-stroke.
- Change: raised the contact reference, target, and hard limit together by 5 g
  (35 -> 40 g, 35 -> 40 g, 60 -> 65 g; 201551 / 201551 / 327520 raw). The band
  and headroom are unchanged, so the held band is now 30-50 g.
- Verification: `arduino-cli` compile passes; the target no longer hits the
  safety clamp (max target is now 45 g). Bench confirmation outstanding.
- Category: firmware, force
- Evidence: `RPSW-20260924-004`.

<a id="elog-20260924-clean-preview-artwork-only"></a>
### 🟨 2026-09-24 - WINDOWS SOFTWARE/IMPLEMENTED - show the artwork alone in the preview

- Evidence: on a polar plot the gantry's machine-frame path is a tangle of short
  jogs, and the preview drew that path (plus pen-up travel, a crosshair, and a
  tool marker, all in machine coordinates) on top of the artwork, while also
  rotating the artwork by the bed's final angle. The operator reported it as
  "chickenscratch lines over the text" even though the artwork itself was
  correct.
- Change: `paintGL` now draws the bed-frame artwork upright (theta = 0) and no
  longer overlays the machine-frame motion/travel or the dynamic machine-frame
  marker lines. Playback progress still shows as strokes filling in.
- Verification: `py_compile` passes and the 24 converter tests pass (UI-only).
- Category: software, preview
- Evidence: `WSW-20260924-015`.

<a id="elog-20260924-fill-wide-strokes-instead-of-outlining-thin"></a>
### 🟨 2026-09-24 - WINDOWS SOFTWARE/IMPLEMENTED - fill wide strokes instead of outlining thin ones

- Evidence: turning "Expand strokes to outlines" on for 0.5 mm text turned one
  stroke into two edges and, because `stroke_expanded_contours` emits a closed
  rectangle per segment, a multi-segment polyline became many contours with a
  pen-up/down cycle each, exploding print time.
- Change: added `Fill wide strokes` (`fill_wide_strokes`) and
  `Stroke fill ratio` (default 2.0). When on, a stroke is a single centerline
  unless its width is at least ratio x pen diameter; a wide stroke is rendered
  as `ceil(width / pen_diameter)` parallel passes spaced one pen diameter apart.
  Outlining is bypassed because it leaves the stroke interior empty — a cutter
  workflow, not pen line weight.
- Verification: 23 converter tests pass (one new). 0.5 mm stroke -> 1 contour;
  2 mm stroke -> 7 passes; feature off -> 1 contour.
- Category: software, stroke-fill
- Evidence: `WSW-20260924-014`.

<a id="elog-20260924-bound-coarse-seek-recover-hard-limit"></a>
### 🟨 2026-09-24 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - bound the coarse seek step and recover hard-limit overshoot

- Evidence: post carriage-swap print tripped `hard force limit exceeded` at
  `force_norm_raw=303061` vs `hard_limit_raw=302326`, `home_seek_pulses=2/100`,
  `warm_ema=33`. A 2-pulse coarse budget, with each 25 ms full-drive pulse worth
  more than the whole 60 g envelope, overshot before the 3 g gate could act.
  The latched `FAULT` also froze the pen down while grblHAL kept moving X/Y/A,
  and recovery required `c` (full GP2 retract) then `a`, losing print time.
- Change: `HOME_SEEK_COARSE_PULSE_MS` 25 -> 10 and `SEEK_WARM_COARSE_RATIO`
  13 -> 2 (the 10 ms / 5 ms time ratio), so one coarse step lands near the 35 g
  target instead of through the 60 g limit. Added bounded hard-limit recovery:
  up to `HARD_LIMIT_RECOVERY_MAX = 3` consecutive over-force trips lift through
  the normal M5 clearance and re-seek (the held M3 restarts) instead of latching
  `FAULT`; the count resets on successful contact and is reported as
  `recoveries=` in telemetry.
- Verification: `arduino-cli compile --fqbn
  rp2040:rp2040:sparkfun_promicrorp2350` builds cleanly. Bench confirmation is
  outstanding (re-flash and print).
- Rejected: fine-only warm seek (operator rejects the slower M3) and a
  force-gate-only change (a single coarse pulse can jump below-gate to above
  hard limit).
- Category: firmware, hardware, test, toolhead, force-control
- Evidence: `RPSW-20260924-003`.

<a id="elog-20260924-first-pen-down-cold-seek-dwell"></a>
### 🟨 2026-09-24 - WINDOWS SOFTWARE/RP23CNC SOFTWARE/IMPLEMENTED - dwell the program's first pen-down for the cold seek

- Evidence: the operator reported that at plot start a large part of the
  first stroke is drawn before the pen reaches the paper. The toolhead parks
  on GP2 (`BOOT_LIFT_TIME_MS` 3000 ms on power-up; `CLEARANCE_LIFT` short-cuts
  to `LIFTED` when GP2 is already active), so the first `M3` runs the cold
  seek - coarse pulses, a 1000 ms release-tare wait, a 64-sample tare - and
  takes about 7 s. The converter dwelled a flat 3500 ms after every `M3`, so
  grblHAL expired it 3-4 s early and drew roughly 40-50 mm of the first stroke
  in the air at the 700 mm/min default feed.
- Change: added `Pen down first ms` (`pen_down_first_ms`, default 10000) and
  applied it to the program's first `M3` only; every later pen-down keeps
  `pen_down_ms = 3500`. The GP27 `P115` handshake path is unchanged.
- Verification: the 22 converter tests pass; a two-contour default program
  emits `M3` / `G4 P10` for the first stroke and `M3` / `G4 P3.5` for the
  second; `build_preview_moves` reports matching 10000/3500 ms pen-down
  durations. Bench confirmation of the first stroke is outstanding.
- Rejected: raising `pen_down_ms` for the whole program (adds the margin to
  every stroke of a filled drawing) and a program-opening `M3`/`M5` warm-up
  pair (same wall time, two extra transitions).
- Category: software, firmware, test, first-plot
- Evidence: `WSW-20260924-013`.

<a id="elog-20260924-verify-the-integrated-p113-magnetic-registration"></a>
### 🟨 2026-09-24 - RP23CNC SOFTWARE/HARDWARE/VERIFIED - verify the integrated P113 magnetic registration

- Evidence: `RPSW-20260924-001` enabled `MAGNETIC_CALIBRATION_VALID` on the
  production toolhead but was still `implemented`, not verified. The integrated
  arm/scan path had never been exercised end to end, so every `G65 P113` on the
  shipped firmware had aborted with `P100 READY acknowledgement missing`.
- Change: no source change. This entry records the run that closes the flag's
  PENDING verification on commit `61549e1`.
- Verification: the toolhead stream reported
  `commission=[dir:1 pressure:1 lift:0 mag:1]`, proving the gated build was
  running. `G65 P113` then completed with
  `P100 outer magnet registered as G54 A0`,
  `P100 center registered so G54 X0 Y0 is pen-at-center`,
  `P100 HOME + REGISTER complete`, and
  `P113 HOME + REGISTER wrapper complete`, with no alarm and no rejected
  validation.
- Measurement: center centroid `MPos:-232.138,-219.475`; G54 work offset
  `-232.136,-189.980,0.000,5649.193`; outer A footprints `1264.951/1369.576`
  and `5597.106/5701.281`, spacing `4331.930` A motor degrees against the
  `4320 +/- 15` gate. The A spacing reproduced the 2026-09-11 measurement
  (`4331.818`) to 0.112 motor degrees and the X centroid to 0.013 mm.
- Confirmation: the operator reported the parked pen tip perfectly centered
  over the center magnet at the final `G54 G0 X0 Y0`, giving the automated
  registration the same physical acceptance the 2026-09-11 manual reference
  had and removing the last manual re-referencing step from startup.
- Finding: an earlier attempt in the same session faulted at exactly
  `MAG_MAX_ARM_TIME_MS` (300000 ms) after `SCAN_ACTIVE` began, because the
  raster needed about 172 s just to reach the magnet. The arm watchdog, not a
  P100 validation, was the abort.
- Finding: the A spacing gate consumed 79.5% of its `+/- 15` degree budget on
  both recorded runs, leaving about 3 degrees of margin before
  `P100 A index spacing validation failed`.
- Category: firmware, hardware, test, magnetic homing, P113
- Evidence: `RPSW-20260924-001`;
  `docs/report/lab-notes/2026-09-24-e-18-m-08-p113-integrated-registration.md`.

<a id="elog-20260924-speed-up-theta-planning"></a>
### 🟨 2026-09-24 - WINDOWS SOFTWARE/IMPLEMENTED - deduplicate axis-locked theta candidates for faster preview

- Evidence: profiling showed theta planning was ~85% of parse/plan/preview time.
  `axis_locked_theta_candidates` emitted 17 winding copies of each root, all
  collapsing to the same `unwrap_angle` value, so `candidate_cost` ran ~17x on
  duplicates.
- Change: return each principal root unwrapped once.
- Verification: `raster-shading-math.svg` parse/plan/preview 0.049 s -> 0.012 s
  (cProfile 0.205 s -> 0.057 s); a 2,000-contour synthetic file parses in
  ~0.46 s; the 22 converter tests pass. Output is unchanged.
- Evidence: `WSW-20260924-001`.

<a id="elog-20260923-curve-roundness-sample"></a>
### 🟨 2026-09-23 - WINDOWS SOFTWARE/IMPLEMENTED - add a curve-roundness test sample and note the arc limitation

- Evidence: the house-and-sun's sun is a 12-sided polyline and plots facetted;
  there was no sample separating a polygon from a real curve element.
- Change: added `samples/svg/curve-roundness-test.svg` with a 12-gon, a
  `<circle>`, a 36-gon, an `<ellipse>`, and a cubic-bezier path, all
  stroke-only.
- Verification: it converts to 5 contours (12-gon 13 points, `<circle>` 361,
  36-gon 37, ellipse 361, bezier 241), so curve elements flatten finely and
  polygons do not. Bench plot required.
- Finding: `<path>` arc commands (`A`) are parsed as a straight line to the
  endpoint, so arc-based circles would plot as chords. Not fixed here.
- Evidence: `WSW-20260923-004`.

<a id="elog-20260923-converter-defaults-for-toolhead"></a>
### 🟨 2026-09-23 - WINDOWS SOFTWARE/IMPLEMENTED - default the converter to the installed toolhead

- Evidence: the shipped defaults produced a file that did not draw. `pen_down_ms`
  (600 ms) was shorter than the toolhead's M3 seek (~1.2 s warm, ~2.9 s from
  GP2), so the drawing move started with the pen still descending; `pen_up_ms`
  (300 ms) was shorter than the ~0.46 s M5 clear; and a 1200 mm/min feed
  disturbed the force hold on long strokes.
- Change: set `feed_rate` 1200 -> 700, `theta_tangential_speed_mm_min`
  1200 -> 700, `pen_up_ms` 300 -> 800, and `pen_down_ms` 600 -> 3500 in both the
  `Settings` dataclass and the UI field defaults.
- Verification: a fresh `Settings()` reports the new values and the generated
  program uses `G4 P0.8` / `G4 P3.5`; the 22 converter tests pass. Bench re-plot
  required. The probe-based GP27 `P115` handshake would replace the fixed dwells.
- Evidence: `WSW-20260923-003`.

<a id="elog-20260923-subdivide-polar-draw-moves"></a>
### 🟨 2026-09-23 - WINDOWS SOFTWARE/IMPLEMENTED - subdivide draw moves so bed rotation traces straight lines

- Evidence: the first real plot drew the house's straight roof and walls as a
  dome. The converter emitted one G-code move per SVG segment, and because
  grblHAL interpolates X/Y/A linearly while the bed rotates, single moves
  spanned up to 106° of bed rotation and bowed the pen up to 25 mm off the
  intended straight bed line.
- Change: added `polar_segment_steps`, which measures each move's bed-frame bow
  and splits it so every sub-chord stays within the `tolerance` setting;
  `contours_to_gcode` now emits those sub-moves.
- Verification: within-stroke deviation from a straight line is now 0.24-0.25 mm
  for every theta mode (versus ~25 mm), the sample still emits 20 pen-down
  strokes, and the 22 converter tests pass. Bench re-plot required.
- Note: an early measurement paired G1 lines across pen-up travels and reported
  meaningless 25-113 mm bows at contour boundaries; the corrected measurement
  only compares moves within one pen-down stroke.
- Evidence: `WSW-20260923-002`.

<a id="elog-20260923-first-print-tuning"></a>
### 🟨 2026-09-23 - RP23CNC SOFTWARE/WINDOWS SOFTWARE/IMPLEMENTED - widen the hold band and draw stroke centerlines

- Evidence: the first-print run held the pen but kept tripping the hard-force
  guard on short strokes and entering retract/re-approach cycles on long ones.
  The ±5 g band was too tight for the mechanism's friction/noise. Separately,
  the converter outlined every 0.7 mm stroke into segment rectangles, turning
  20 polylines into ~150 contours and ~150 M3/M5 cycles.
- Change: widened the hold band to ±10 g (25–45 g) and moved the relief trigger
  to 15 g above target so it still clears the band top. Added an opt-in
  "Expand strokes to outlines" converter setting, off by default, so a pen
  draws each stroke's centerline once. The desktop app's own contour loader
  (`MainWindow.load_contours`) also hard-coded the old expand behavior; it is
  now wired to the setting. That path — not the shared `read_svg` — is what the
  app actually uses, so the first attempt at this fix appeared to do nothing.
- Verification: firmware compiles (81960 bytes); the house-and-sun sample drops
  from 150 to 20 M3 cycles; the 22 converter tests pass. Bench re-test of the
  hold band and a regenerated drawing remain required. The gentle-landing seek
  (bounded low-PWM creep) and per-tool force profile are still open.
- Evidence: `RPSW-20260923-016`; `WSW-20260923-001`.

<a id="elog-20260923-t01h-clearance-no-drag"></a>
### 🟨 2026-09-23 - HARDWARE/VERIFIED - pen clears on M5 without drag over repeated cycles

- Evidence: with the pen installed and paper under the tip, roughly 10-20
  `M3`/`M5` cycles were commanded through ioSender with X/Y jogs between
  strokes. Every `M5` cleared the pen enough that the jog made no mark, every
  `M3` re-contacted, and no cycle faulted.
- Change: none; this validates existing staged behavior. The 57 ms clearance
  was already active in the supervised bench build.
- Verification: behavioral only. The measured pen-tip gap, the force trace with
  `F_contact_on` / `F_release_off`, the exact cycle count, and the 30-cycle
  formal record remain open, so `PEN_CLEAR_VALID` stays `false`. See
  `docs/report/lab-notes/2026-09-23-t-01h-clearance-no-drag.md`.

<a id="elog-20260923-f05-spindle-enable-polarity"></a>
### 🟨 2026-09-23 - RP23CNC SOFTWARE/HARDWARE/VERIFIED - invert spindle enable for the toolhead M3/M5 path

- Evidence: with the RP23CNC powered, the pen drove down with no `M3` issued.
  Disconnecting the `ENA` wire stopped it, and the toolhead telemetry showed a
  permanent `cmd=M3` at rest, then a home-seek fault at 100/100 pulses. The
  controller's spindle `ENA` is active-high by default, so at idle it held the
  toolhead's active-low optocoupler on.
- Change: set `$16=1` (invert spindle enable) on the controller; it is
  reboot-required. No optocoupler change. Flipping the toolhead flag would have
  inverted the fail-safe, so the fix belongs on the controller.
- Verification: `$16` reads back `1` after a reset; at controller power-up the
  toolhead stays `LIFTED`/`cmd=M5`; `M3` drives the pen down and `M5` lifts it.
  Not yet recorded: the `ENA` meter levels and an unexplained mid-session power
  event on the RP23CNC. See `docs/report/lab-notes/2026-09-23-f-05-spindle-enable-polarity.md`.

<a id="elog-20260923-implausible-streak-window"></a>
### 🟨 2026-09-23 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - require a full filter window before the implausible fault

- Evidence: after the warm-seek stabilization build, the machine held cleanly
  11 times in a row then raised `CS1238 reading implausible` on a short burst of
  garbage. `cs1238_last_reject` showed 2,920,287 and 4,218,117 raw, the same
  large intermittent signature as the earlier header incident, arriving while
  the toolhead was otherwise in band. Three consecutive rejects is only about
  4.7 ms at 640 SPS, so a momentary burst faulted a working hold.
- Change: the implausible fault streak is raised from 3 to 16 consecutive
  conversions (one full 16-sample filter window, about 25 ms), so isolated
  glitch bursts are absorbed. A dead or disconnected sensor still faults via
  the read-timeout/online path.
- Verification: exact SparkFun Pro Micro RP2350 sketch compilation passed
  (81960 bytes program, 16220 bytes dynamic). Bench confirmation required:
  expect isolated reject bursts to no longer fault. Re-seat the CS1238 header
  if `cs1238_rejects` climbs again.

<a id="elog-20260923-stabilize-warm-seek"></a>
### 🟨 2026-09-23 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - stabilize warm-seek travel and gate motor-driven sensor noise

- Evidence: the 2026-09-23 split-settle bench log alternated warm seeks between
  17 fine-only pulses and 5 coarse-assisted pulses, with `warm_ema` pinned near
  12-13, then faulted `CS1238 reading implausible` on three rejects during the
  first seek pulse while the last valid reading was clean. The same ~1 mm
  clearance measured 17 fine pulses fine-only but only 1 coarse + 3-4 fine
  pulses, so one 25 ms coarse pulse covers ~13-14 fine pulses, not the assumed
  5.
- Change: the warm coarse budget is rounded to the nearest pulse instead of
  truncated, `SEEK_WARM_COARSE_RATIO` is corrected to 13 with a 4-fine-pulse
  reserve, and implausible conversions taken while the motor is PWM-driving no
  longer count toward the three-sample fault streak. `t_ms` and
  `cs1238_last_reject` were added to telemetry so pen-up-to-band latency and
  dropped raw values are visible in the log.
- Verification: exact SparkFun Pro Micro RP2350 sketch compilation passed
  (81960 bytes program, 16220 bytes dynamic). Bench confirmation is required:
  expect `warm_ema` to converge and normal seeks to stop raising the
  implausible fault. Re-measure the coarse ratio after the carriage/bearing
  swap.

<a id="elog-20260922-clear-state-tare"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - refresh tare after normal M5 clearance

- Evidence: repeated normal M3/M5 cycles showed 158,000–256,000 raw apparent
  contact responses immediately after an otherwise mechanically clear M5.
  The 100 ms clearance move changes the unloaded mechanism/load-cell baseline,
  so a persistent trend can still be false paper contact when measured against
  the prior-stroke tare.
- Change: after the ordinary 100 ms clearance lift, the controller stops and
  sleeps for 50 ms, takes a new 64-sample clear-state tare, then reaches
  `LIFTED`. A following normal M3 uses that current baseline and still requires
  fine-pulse trend-confirmed contact. GP2 full home remains invalid and keeps
  the longer release-transition tare.
- Verification: exact SparkFun Pro Micro RP2350 sketch compilation passed.
  Repeat normal M3/M5 cycles remain required before any drawing claim.

<a id="elog-20260922-trend-gated-hold"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - trend-gate force-hold corrections

- Evidence: after repeated M3/M5 re-contact tests, the pen kept making
  corrective probing movements instead of resting at a usable force. The hold
  loop allowed an UP correction on one rolling-average high reading, making it
  sensitive to mechanical stiction/noise.
- Change: both UP and DOWN hold corrections now require three same-direction
  out-of-band observations separated by 25 ms and then share a 250 ms cadence.
  Each 5 ms motor pulse resets the evidence, so a fresh later trend is needed.
- Verification: exact Pro Micro RP2350 compilation remains required; T-03
  stationary hold must confirm reduced hunting before drawing claims.

<a id="elog-20260922-bound-contact-envelope"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - bound trend contact to a usable force envelope

- Evidence: repeated normal M3/M5 cycles completed, but accepted contact
  references ranged from 45,706 to 195,497 raw. The last reference produced a
  `HOLD_FORCE` state at 346,717 raw, approximately 69 g by E-09C, because the
  prior relative hard guard had expanded with the reference.
- Change: retain trend-based contact, but reject an accepted reference above
  the provisional 20 g low-force envelope. The hard-force guard is restored
  to an absolute 60 g ceiling; a touch reference can shift the target but
  cannot increase that safety ceiling.
- Verification: the exact SparkFun Pro Micro RP2350 sketch compiles. The
  20 g envelope is a supervised T-02 candidate, not a precision requirement.

<a id="elog-20260922-normal-m3-recontact"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - re-acquire contact after normal M5 clearance

- Evidence: the first trend-confirmed home M3 successfully held a visibly
  drawing pen. Its following M5 cleared, but the next M3 used the prior
  contact reference, made the old fixed 100 ms down move, entered
  `HOLD_FORCE` at only 5,235 raw, and faulted after its force-acquisition
  timeout.
- Change: normal M5-to-M3 now resets the old touch reference and uses the
  existing stopped-pulse trend confirmation before it backs off and tunes.
  It starts with 5 ms pulses only because normal M5 leaves a small gap.
- Verification: the exact SparkFun Pro Micro RP2350 sketch compiles. Repeat
  M3/M5 bench cycles are still required before any drawing claim.

<a id="elog-20260922-trend-confirmed-contact"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - confirm contact response before tuning preload

- Evidence: the extended two-touch trace reached `HOLD_FORCE` at 151,654 raw,
  near the old absolute 30 g edge, but the pen remained about 0.5 mm clear of
  paper. Absolute CS1238 raw includes actuator preload/friction.
- Change: first touch now requires a response about 10,000 raw above the
  pre-pulse value in three filtered windows spaced 25 ms apart after the motor
  stops. The accepted response becomes the dynamic contact reference; tuning
  target and hard-force guard are calculated relative to it.
- Verification: the integrated sketch compiled with installed CS123x 2.0.3.
  The former `forceRead()` API was replaced with its raw `read()` equivalent.
  Hardware T-02 remains required; no drawing claim is made.

<a id="elog-20260922-extend-fine-tune-budget"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/PARTIAL - extend bounded fine-tune travel

- Evidence: post-release tare was `117 raw` and the first touch detected at
  `25,589 raw`, validating the GP2-release tare and approximately 5 g surface
  threshold. The 30-pulse force tune ended safely at only `48,185 raw`
  (about 9.6 g), below the lower 30 g edge.
- Change: retain the validated 5 ms tune pulse and all force limits; extend
  only the tune budget to 100 pulses/7 seconds. Snapshot telemetry now reports
  tune pulses separately from total home-seek pulses.
- Verification: exact RP2350 source compilation remains required before flash;
  the next T-02 run must confirm target arrival or a driver-asleep fault.

<a id="elog-20260922-gp2-release-tare"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/PARTIAL - tare only after GP2 release

- Evidence: the first flashed two-touch run began at `force_norm_raw=59,825`
  while `lift_home=1`, exceeding the approximately 5 g surface threshold.
  It consequently skipped meaningful first-touch detection and exhausted the
  30-pulse force-tune budget at 85,713 raw.
- Diagnosis: GP2 pressed changes the installed mechanism/load-cell preload;
  even a settled GP2 reading is not an unloaded force reference.
- Change: M3 from GP2 now ignores force until a DOWN pulse first releases GP2,
  stops/sleeps for one second, and takes the 64-sample live tare at that
  released clear-of-paper state. Surface and force tuning then continue
  automatically. Full-home snapshots correctly show `tare_valid=0`.
- Verification: exact RP2350 source compiled successfully. The next T-02
  attempt must confirm the transition and a valid post-release tare.

<a id="elog-20260922-two-touch-home-approach"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - separate surface touch from drawing-force tune

- Evidence: with a valid GP2-home tare, the revised home seek traversed the
  full gap and reached physically appropriate drawing contact. The remaining
  risk is asking its final approach to establish both surface position and
  preload in one motion.
- Decision: use a printer-style two-touch sequence: light approximately 5 g
  surface detection, one bounded 10 ms UP back-off, then a 5 ms-only tune to
  the lower 30 g edge of the 30–40 g hold band.
- Safety: surface seek remains bounded at 100 pulses/8 seconds/30 GP2-active
  pulses; force tune is separately bounded at 30 pulses/3 seconds. Both keep
  CS1238, driver, and 60 g hard-force faults active.
- Verification: the exact RP2350 sketch compiled successfully. Bench T-02/T-03
  is still required before production M3/M5 or drawing use.

<a id="elog-20260922-bounded-moving-average-hold"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/PARTIAL - bound moving-average force-hold pulses

- Evidence: after the post-home tare passed (`force_norm_raw=-369` at GP2),
  the two-stage seek released GP2 and entered `HOLD_FORCE` at `177,917 raw`,
  essentially the 176,357 raw 35 g target. A subsequent filtered reading was
  302,620 raw—only 294 raw above the 60 g guard—and correctly faulted.
- Diagnosis: the seek reached appropriate physical contact. The prior hold
  loop could leave a PWM drive command energized until its next 250 ms sample
  cadence, which is not a bounded motion unit for this N20 mechanism.
- Change: `HOLD_FORCE` now sleeps inside the 30–40 g moving-average band. It
  uses one full-drive 5 ms UP pulse immediately above band, or one 5 ms DOWN
  pulse only at the 250 ms cadence below band; every pulse stops and sleeps
  before another filtered decision. The 60 g force guard remains unchanged.
- Verification: exact RP2350 sketch compile passed. The source requires a
  supervised T-02/T-03 stationary bench check before any drawing claim.

<a id="elog-20260922-tare-after-home"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - defer live tare until GP2 home

- Evidence: the first clear snapshot had `cs1238_tare=249630` and normalized
  force near zero. The later fast-seek trace had `cs1238_tare=301607` and
  began at 38,281 normalized raw even though `lift_home=1`.
- Diagnosis: the integrated firmware began its 64-sample tare during boot,
  before it had completed its lift-to-GP2 motion. A transient loaded condition
  could therefore be accepted as the live force zero.
- Change: boot and fault recovery now reach GP2 first, then request the live
  tare. M3 faults rather than seeking if `tare_valid=0`.
- Status: updated sketch compiled/linked to ELF/BIN/UF2 artifacts; the Arduino
  CLI process hung after artifact generation and was stopped without a compiler
  error. A supervised post-flash `p` check must show GP2 home and valid tare
  before another T-02 attempt.

<a id="elog-20260922-two-stage-home-contact-seek"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/PARTIAL - add fine home-contact approach

- Evidence: the 25 ms/50 ms home-seek candidate entered `HOLD_FORCE` at
  177,470 normalized raw, essentially the 176,357 raw 35 g target, after
  three pulses. Its next filtered sample was 305,811 raw, only 3,485 raw
  (about 0.7 g) above the 302,326 raw 60 g hard limit, so the controller
  correctly entered `FAULT` and stopped. The operator reported correct
  physical paper contact before the fault.
- Diagnosis: the 25 ms pulse is useful for unloaded travel but too coarse for
  the final contact approach; filter/mechanical response continued after the
  target sample, producing a small hard-limit transient.
- Change: retain all calibrated force limits. Use 25 ms pulses only until
  normalized force reaches one-fifth of the contact threshold, then use 5 ms
  pulses. Preserve the dedicated 50 ms seek settle, 100-pulse/8-second bound,
  30-pulse GP2-release guard, motor sleep, and fault recovery.
- Status: updated sketch compiled/linked to ELF/BIN/UF2 artifacts; the Arduino
  CLI process hung after artifact generation and was stopped without a compiler
  error. The two-stage source is not flashed; T-02 hardware validation is
  still required.

<a id="elog-20260922-revise-home-seek-pacing"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/PARTIAL - revise home-origin seek pacing

- Evidence: after `e` from `LIFTED`, the first supervised configuration safely
  reported `M3 home contact seek pulse budget exhausted` at 160/160 pulses.
  The pen remained about 4.5 mm above paper; CS1238 normalized force was
  80,626 raw (about 16 g), below the 176,357 raw 35 g contact threshold and
  302,326 raw 60 g hard limit. GP2 had released (`lift_home=0`).
- Diagnosis: 160 × 5 ms supplied only 800 ms total drive and covered about
  7.5 mm, not the roughly 12 mm home-to-paper gap. The 250 ms inter-pulse wait
  made the failed attempt take roughly 40 seconds even though motion was safe.
- Change: retain the calibrated force values and all hard/switch safeguards;
  change only `HOME_SEEK_CONTACT` pacing to 25 ms full-drive DOWN pulses with
  a dedicated 50 ms sensing settle. Set a conservative 80-pulse/8-second
  ceiling, equivalent to about 18.75 mm using the observed response.
- Status: Arduino RP2350 compile passed; the next supervised T-02 hardware
  attempt remains pending. This does not qualify normal plotting.

<a id="elog-20260922-bounded-home-origin-contact-seek"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - bound home-origin M3 contact seek

- Observation: the user's status snapshot showed `pressure=LIFTED`,
  `lift_home=1`, and a valid tare; they estimated the installed pen was about
  12 mm above paper. The staged 100 ms M3 motion only restores the much
  smaller normal clearance gap, so this full-retract start could not be served
  by that path.
- Decision: create a distinct `HOME_SEEK_CONTACT` path only when M3 begins at
  GP2. It applies 5 ms full-drive DOWN pulses, sleeps and waits 250 ms between
  decisions, and stops when the configured 35 g contact threshold is met.
  Bound the attempt at 160 pulses, 45 seconds, and 30 pulses with GP2 still
  pressed; retain the independent 60 g hard-force trip and the quick 100 ms
  path after normal M5 clearance.
- Observability: add `home_seek_pulses=<completed>/<limit>` to one-shot and
  optional live snapshots so the operator can inspect progress without
  enabling a constantly scrolling monitor.
- Recovery: after the operator inspects a force fault, `c` may run the
  bounded UP-to-GP2 recovery even while measured force remains above the hard
  threshold; the guard continues to block down/hold operation. Fault clear
  latches manual M5 to prevent a held GP29 M3 from auto-restarting the seek.
- Verification: Arduino RP2350 build and both documentation-index checks pass;
  deterministic compile-time decision cases are included. No new firmware has
  been flashed and no motor movement was performed for this change.
- Risk: pulse travel and switch-release timing are provisional extrapolations,
  not a universal mechanical limit. T-02/T-01J supervised bench validation is
  required before plotting; a fault must be inspected before sending `c`.
- Next action: flash and run the bounded seek with a clear reachable cutoff
  and observe pulse count/state via `p`.

<a id="elog-20260922-quiet-toolhead-service-console"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - make service telemetry event-driven

- Observation: the supplied 209-line console capture contained only repeated
  latched `pressure=FAULT` records; all displayed signed CS1238 deltas were
  30,218–39,785 raw counts, and the capture began at `samples=9493` (the
  magnetometer sample counter in that firmware version). The user confirmed
  no UART commands were sent. It therefore omitted the initial boot/first-fault
  transition needed to identify the triggering sample.
- Change: disable periodic output by default; emit state changes once, and
  print one detailed FAULT event at the transition. Add `p` one-shot snapshot
  and `v` toggle for optional one-second streaming.
- Fault record now includes the boot tare and validity, signed and normalized
  force deltas, and configured hard limit. Rename `samples` to `mag_samples`
  to clarify that it counts TMAG samples, not CS1238 samples.
- Limit: this improves observability but does not establish the cause of the
  autonomous fault; no startup-to-fault trace is yet available.
- Next action: flash the quiet-telemetry build and capture from power-on. If
  the fault recurs, preserve its single `FAULT_EVENT` record before clearing.

<a id="elog-20260922-integrated-force-target-35g-limit-60g"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - set 35 g target and 60 g force limit

- Decision: change the supervised integrated toolhead target from 50 g to
  35 g and lower its hard-force trip from 70 g to 60 g.
- Conversion: retain the E-09C fit of 5,038.77 raw/g; set target to 176,357
  raw and hard limit to 302,326 raw. The ±5 g target-ready window is now
  approximately 30–40 g. This changes operating settings, not calibration data.
- Unchanged behavior: fresh boot tare, 16-sample moving average, 250 ms
  correction interval, fixed 100 ms mechanical M3 preload, and GP2 retract
  stop remain as before. The hard limit is a software safeguard, not a
  precision measurement or substitute for the physical cutoff.
- Scope: applies to `pro_micro_rp2350_toolhead`; the standalone E-09F
  diagnostic sketch retains its separate 70 g limit.
- Verification: integrated sketch compiled for
  `rp2040:rp2040:sparkfun_promicrorp2350` (79,512 bytes program storage,
  16,160 bytes global memory); docs-index checks passed. No hardware test has
  yet exercised the revised setpoint.
- Next action: flash the integrated sketch, then make one guarded M3 test
  while watching telemetry and keeping the physical cutoff reachable.

<a id="elog-20260922-integrated-gp2-boot-retract-pass"></a>
### 🟩 2026-09-22 - RP23CNC SOFTWARE/VERIFIED - integrated boot reached GP2

- Evidence: after the new `Theta toolhead service UART ready` startup marker,
  telemetry reported `pressure=LIFTING, lift_home=0`, then on the next sample
  `pressure=LIFTED, lift_home=1, fault=none`; subsequent records stayed there.
- Result: supervised integrated boot retract reached the GP2 maximum-UP
  switch after extending the timeout to 3000 ms.
- Limit: `commission=[dir:1 pressure:1 lift:0 mag:0]` still shows the formal
  lift-reference gate unset; this records the observed boot behavior only.
- Next action: perform one supervised `e` M3 cycle and observe the timed DOWN
  preload and moving-average CS1238 force response, then use `l` to lift.

<a id="elog-20260922-set-integrated-lift-timeout-3000ms"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - extend GP2 retract timeout

- Decision: set the boot/fault-recovery UP timeout to 3000 ms. In `LIFTING`,
  firmware continues driving UP and checks GP2 each service loop; GP2 pressed
  (`lift_home=1`) stops the motor immediately.
- Reason: the prior 700 ms bound expired with `lift_home=0` during the
  supervised integrated boot attempt.
- Safety behavior: the 3000 ms limit remains a runaway bound if GP2 never
  activates. It does not alter the normal M5 100 ms air-gap move.
- Verification: integrated sketch compiled successfully for
  `rp2040:rp2040:sparkfun_promicrorp2350`; documentation-index checks passed
  for 187 change notes.
- Next action: flash, observe whether GP2 asserts before 3000 ms, then share
  the first `pressure=` telemetry line.

<a id="elog-20260922-integrated-lift-drive-too-low"></a>
### 🟥 2026-09-22 - RP23CNC SOFTWARE/FAILED-CORRECTED - integrated lift drive

- Observation: after the phase-polarity correction, the integrated build still
  timed out at `GP2 lift-home not reached during retract` with `lift_home=0`.
  The DRV8833 fault input remained clear.
- Diagnosis: the integrated lift command used PWM 70/255, while the validated
  E-09E UP pulses use full phase drive; static friction may prevent motion at
  the lower duty cycle.
- Correction: set `PWM_LIFT=255` to match the validated E-09E drive level and
  compile the integrated sketch successfully.
- Next action: flash the full-drive build and retry one guarded boot; do not
  increase the timeout until motion is confirmed.

<a id="elog-20260922-integrated-direction-polarity-fault"></a>
### 🟥 2026-09-22 - RP23CNC SOFTWARE/FAILED-CORRECTED - integrated lift polarity

- Observation: the first supervised integrated boot reported
  `GP2 lift-home not reached during retract` after its bounded 700 ms lift;
  `lift_home=0` and `fault=0` on the driver input were reported.
- Diagnosis: E-09E had already established IN1 HIGH/IN2 LOW as DOWN and IN1
  LOW/IN2 HIGH as UP, but the integrated `LIFT_USES_IN1_PWM` and
  `SEEK_USES_IN1_PWM` selections were reversed.
- Correction: swapped those two phase-selection constants, compiled the
  integrated sketch successfully, and kept the old binary out of service.
- Next action: flash the corrected build and run one supervised boot followed
  by one `e`/`l` cycle.

<a id="elog-20260922-t01g-switch-transition"></a>
### 🟨 2026-09-22 - HARDWARE/IMPLEMENTED - T-01G GP2 switch transition

- Evidence: motor-safe `t01g_lift_home_uart` telemetry changed from
  `lift_home=0` to repeated `lift_home=1` samples and back to `0` while the
  actuator flag traversed the switch.
- Interpretation: the GP2 normally-open wiring and active-low raw input are
  functioning; telemetry reports `lift_home=1` pressed/home and `0` released.
- Gate status: this is only the electrical transition portion of T-01G;
  `LIFT_REFERENCE_VALID` remains false until ten slow powered retract cycles,
  trigger/release positions, backstop margin, and missing-trigger behavior are
  recorded.
- Next action: complete those guarded cycles with the actuator unloaded.

<a id="elog-20260922-stage-mechanical-preload-m3m5"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - staged mechanical-preload M3/M5 path

- Decision: add a separate `MECHANICAL_PRELOAD_MODE` to the integrated Pro
  Micro controller for the current non-precision plotter. It uses the measured
  100 ms DOWN/UP travel pair after the operator seats an installed pen at an
  approximate drawing preload.
- Evidence: E-09F bench testing recorded about 1.75 mm clearance after twenty
  guarded 5 ms UP pulses; twenty matching DOWN pulses restored acceptable
  paper resistance.
- Safety: the source initially kept the mode disabled while the travel and
  switch evidence were recorded. The current supervised bench build now
  enables only the mechanical-preload, actuator-direction, and pressure-fit
  gates; production clear, magnetic, and GP27 gates remain disabled. After the
  timed preload, the CS1238 moving average provides bounded force corrections;
  it is not used to seek initial paper contact, and GP2 remains the maximum-UP
  limit.
- Next action: compile-check the integrated sketch, then commission direction
  and lift reference before any deliberate enablement or flashing.

<a id="elog-20260922-e09f-manual-down-setup"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - E-09F manual down setup

- Status: post-flash manual down/up test passed for this pen installation.
- Decision: E-09F now offers one 5 ms `d` / `DOWN` setup pulse so an operator
  can set mechanical pen preload on actual paper without using raw force as a
  false contact detector.
- Evidence: after manually setting approximate drawing preload, twenty guarded
  5 ms UP pulses produced about 1.75 mm physical clearance. Retain 100 ms as
  the staged mechanical clear value. The paper-pull check had noticeable but
  operator-judged acceptable resistance; twenty guarded `d` pulses returned
  the same practical resistance.
- Safety: `d` remains supervised, one pulse at a time, ULT-protected, and
  asleep after each pulse. It is not production M3/M5 behavior.

<a id="elog-20260922-e09f-delayed-air-gap-telemetry"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - E-09F delayed air-gap telemetry

- Status: post-flash state-machine clear completed; calibrated repeat cycle is
  pending because the trace revealed a loaded tare.
- Observation: clear was proven at `tare_delta=-2728`, then the 100 ms UP
  motion visibly left about 1.75 mm gap, but a same-millisecond CS1238 read
  returned `-25545` and falsely faulted `air_gap_not_clear`.
- Result: E-09F now waits 500 ms after the air-gap pulse and reports a final
  `AIR_GAP_SETTLED` telemetry record before `CLEAR_COMPLETE`. That record does
  not retroactively reject the mechanically completed, pre-gap-proven clear.
- Verification: the post-flash stream reached `tare_delta=1020` before its
  100 ms gap pulse, then printed `AIR_GAP_SETTLED,tare_delta=93479` and
  `CLEAR_COMPLETE,driver_asleep=1`; the pen was physically clear. Later
  trace review found that the preceding `t` occurred after an earlier
  `HOLD_COMPLETE`, so it was a loaded baseline and cannot qualify the force
  thresholds.
- Result: later attempts also stopped safely on bounded down/clear pulse
  budgets. They do not diagnose firmware or mechanics until the strict
  clear-state-tare procedure is followed.
- Next action: physically clear and settle, then run one uninterrupted `t`,
  `a`, `s`, `a`, `c` cycle; repeat only after the next clear state.

<a id="elog-20260922-e09f-release-hard-limit-fix"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - E-09F release hard-limit fix

- Status: source compiled; post-fix powered clear is pending.
- Observation: `CLEAR_START` received an anomalous `tare_delta=967934` and
  faulted `hard_force_limit` while the driver was asleep, before its first UP
  correction.
- Result: the hard-force gate now applies only to downward seek/hold and
  confirms its input with a second immediate read. Upward release remains
  bounded by pulse count, timeout, ULT, GP2, and sleep rules.
- Next action: reflash E-09F, fresh-tare/arm, and repeat `s` then `c`.

<a id="elog-20260922-e09f-manual-retract-recovery"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - E-09F manual retract recovery

- Status: source compiled; post-flash physical recovery is pending.
- Result: `u`/`UP` now cancels the automatic state, runs one guarded 5 ms UP
  pulse even after a fault, and sleeps the driver. ULT and GP2 checks remain.
- Safety boundary: use the physical cutoff for an emergency; use repeated `u`
  only to withdraw from the fixture, then fresh-tare before a new test.

<a id="elog-20260922-e09f-guarded-force-hold-source"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/IMPLEMENTED - E-09F guarded force-hold source

- Status: source compiled; no powered E-09F run is claimed.
- Category: rp23cnc-software, hardware, CS1238, N20, force hold, pen clear.
- Decision: use the accepted E-09C precision-weight raw profile as the force
  authority. Kitchen-scale readings only check installed force sign/range.
- Result: a separate service-UART sketch uses 5 ms corrections, 500 ms settle,
  30-pulse per-direction budgets, 30 s timeout, 70 g raw hard limit, ULT/GP2
  checks, and driver sleep. It holds the 40–60 g raw band then separately tests
  the 100 ms candidate air-gap pulse. It owns no M3/M5, GP27, or magnetic I/O.
- Next action: run `t`, `a`, `s` with a scale under the pen, record the result,
  then `a`, `c` to inspect the clear/air-gap result before production gates.

<a id="elog-20260922-e09f-force-hold-result"></a>
### 🟨 2026-09-22 - HARDWARE/PARTIAL - E-09F force-band hold

- Status: first guarded automatic force-hold check passed its requested practical 40–60 g range; clearance remains untested.
- Measurement: two independent `t`, `a`, `s` runs reported 40.0 g and 40.4 g on the kitchen scale while holding.
- Result: the precision-weight raw profile and 5 ms bounded corrections reach a repeatable lower edge of the intended band. E-09F intentionally stops when it enters that band, so it does not yet claim a centered 50 g hold.
- Next action: run `a`, `c`, record `CLEAR_COMPLETE` plus visible gap/GP2 behavior, then decide whether a centered target/deadband controller test is necessary before production integration.

<a id="elog-20260922-e09f-air-gap-result"></a>
### 🟨 2026-09-22 - HARDWARE/PARTIAL - E-09F one-cycle air-gap result

- Status: the staged 100 ms air-gap pulse passed one installed-pen physical check; normal M5 repeatability remains unproven.
- Measurement: after `a`, `c`, the reported pen-tip clearance above the scale was approximately 1.75 mm and the carriage was nowhere near GP2 LIFT_HOME.
- Result: retain 100 ms as the staged M5 air-gap candidate. The exact terminal `CLEAR_COMPLETE` record was not retained, so this is physical one-cycle evidence rather than a complete serial-trace acceptance record.
- Next action: repeat normal clear cycles with the production-path equivalent before enabling `PEN_CLEAR_VALID`, GP27 completion, or drawing behavior.

<a id="elog-20260922-e09e-installed-pen-direction-result"></a>
### 🟨 2026-09-22 - HARDWARE/PARTIAL - E-09E installed-pen force-direction result

- Status: the first 5 ms load/unload cycle confirms the installed sign, working range, and clear return. It is not a replacement calibration.
- Category: hardware, E-09E, E-09C, CS1238, load cell, kitchen scale.
- Measurement: raw/tare deltas were `-59087/-312723` at `40.7 g`, `5999/-247637` at `62.5 g`, and `187766/-65870` at `2.2 g`. A fault-free 10 ms UP pulse reduced the displayed force from `35.5 g` to `2.2 g`. The later 5 ms trace reached `-327855`, `-335896`, `-340258`, `-349022`, `-352240`, and `-355688` raw delta across 64.1–70.0 g; an isolated `-605540` at 67.3 g was excluded because the subsequent 68.1 g record returned to trend. The 5 ms unloading trace returned to `+13006` then `+11146` raw delta at 0.0 g.
- Result: raw moved negative relative to the `253,636 raw` clear tare, confirming the E-09C opposite-direction selection. The non-outlier 64.1–70.0 g trace has a local 4,717 raw/g slope, close to the 5,038.77 raw/g precision-mass result, and the 69.5–63.6 g unload segment overlaps it. The precision-mass fit remains the raw calibration authority; kitchen-scale hysteresis is controller-tuning evidence, not a reason to refit the slope. Ten milliseconds is too coarse near target; E-09E now provides 5 ms increments. The staged M5 air-gap candidate is reduced from 500 ms to 100 ms based only on observed motor speed; it remains gated by T-01H.
- Next action: use the accepted precision-weight raw profile for the bounded controller-dynamics and pen-clear tests; only verify that kitchen-scale force remains approximately 40–60 g.

<a id="elog-20260922-e09e-serial-monitor-shortcuts"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/HARDWARE/IMPLEMENTED - E-09E Arduino Serial Monitor operation

- Status: E-09E now accepts immediate manual serial shortcuts at 115200 baud;
  no powered N20 pulse or new scale result is claimed.
- Category: rp23cnc-software, hardware, E-09E, UART, Arduino IDE, kitchen scale.
- Reason: the optional Windows app did not complete its adapter-COM connection.
  The bounded manual check does not require host-side automation.
- Result: Arduino IDE Serial Monitor can use `t` tare, `a` arm, `d`/`u` one
  selected-duration down/up pulse, `r` raw read, `x` stop, `[`/`]` 10 ms
  duration adjustment, and `?` help/status. The 10–100 ms bounds, 30-pulse
  down budget, ULT check, GP2 lift block, and sleep-after-every-pulse rule are
  unchanged.
- Safety boundary: only Serial Monitor may own the adapter COM port. USB-C
  remains flash-only with external toolhead power disconnected; runtime remains
  the 3.3 V GP20/GP21 adapter with adapter VCC disconnected. Start at 10 ms.

<a id="elog-20260922-e09e-service-uart-runtime"></a>
### 🟨 2026-09-22 - HARDWARE/RP23CNC SOFTWARE/WINDOWS SOFTWARE/IMPLEMENTED - E-09E service-UART runtime

- Status: E-09E runtime now uses the bench-verified GP20/GP21 USB-to-TTL
  adapter path instead of USB-C; no powered pulse was issued.
- Category: hardware, rp23cnc-software, windows-software, UART, power safety,
  E-09E.
- Decision: USB-C is flash-only with the external toolhead rail disconnected.
  During the powered scale test, the app opens the adapter COM port at 115200;
  adapter RXD ← GP20, TXD → GP21, GND → TOOL_GND, VCC disconnected, 3.3 V
  logic selected.
- Reason: the external 5 V rail is hardwired to the Pro Micro, so concurrent
  PC USB VBUS was not accepted without verified power isolation.

<a id="elog-20260922-e09e-adjustable-pulse-duration"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/WINDOWS SOFTWARE/IMPLEMENTED - E-09E bounded adjustable pulse duration

- Status: the operator can now choose a 10–100 ms E-09E pulse duration in the
  Windows pen-scale interface; no hardware pulse result is claimed.
- Category: rp23cnc-software, windows-software, N20, E-09E, safety.
- Result: both UI and firmware reject values outside 10–100 ms. The existing
  explicit arm budget, one-pulse-at-a-time behavior, fault check, GP2 lift
  block, and post-pulse driver sleep remain unchanged.
- Safety boundary: start at 10 ms and wait for a settled scale after every
  pulse; this does not authorize automatic force seeking or production motion.

<a id="elog-20260922-e09e-installed-pen-scale-pulse-source"></a>
### 🟨 2026-09-22 - RP23CNC SOFTWARE/WINDOWS SOFTWARE/IMPLEMENTED - E-09E installed-pen scale pulse source

- Status: dedicated source now supports a bounded, supervised N20 approach to
  the kitchen-scale fixture; no pulse was issued and no new physical result is
  claimed.
- Category: rp23cnc-software, windows-software, hardware, CS1238, N20,
  kitchen scale, E-09E.
- Result: the E-09E sketch requires clear tare and explicit arm, limits motion
  to individual 10–100 ms pulses, reports driver faults, sleeps after each pulse,
  prevents lift at GP2 home, and keeps raw CS1238 capture. Its GUI controls are
  enabled only after the firmware explicitly identifies its mode.
- Safety boundary: no continuous/automatic approach, force seek, M3/M5,
  GP27, or production-control gate is present. The operator reads the scale
  and stops manually because the scale is not electronically connected.
- Next action: flash E-09E, verify its initial direction with clear travel and
  current-limited 6 V, then use settled individual pulses to stop near 50 g
  and capture the scale/CS1238 point.

<a id="elog-20260922-e09c-cap-free-repeat"></a>
### 🟨 2026-09-22 - HARDWARE/RP23CNC SOFTWARE/PARTIAL - E-09C cap-free repeat replaces staged profile source

- Status: a cap-free 0–90 g loading/unloading CS1238 repeat is the active
  source for the still-inactive staged toolhead force profile. No actuator or
  closed-loop test occurred.
- Category: hardware, rp23cnc-software, CS1238, load cell, force calibration,
  E-09C.
- Result: 20 1,000 ms captures produced `0.000198461271 g/raw` (5,038.77
  raw/g), `R²=0.999978`, and `0.132 g` RMS residual. The raw zero is 248,497.
  Under the explicitly selected opposite-direction assumption, source now
  stages 176,357 raw contact, 251,938 raw target, 352,714 raw hard limit,
  25,194 raw target-ready tolerance, and 15,116 raw clear tolerance.
- Decision: the earlier cap-included run remains preserved as historical raw
  evidence but is not used for staged profile values.
- Safety boundary: all actuator, force-control, pen-clear, and GP27 gates
  remain false. The upward pen-force sign remains an unverified assumption.
- Next action: record the cap-free installed-pen kitchen-scale raw-direction
  observation near 50 g, then continue guarded T-01 actuator and M5-clearance
  characterization.

<a id="elog-20260922-e09c-known-mass-result-staged"></a>
### 🟨 2026-09-22 - HARDWARE/RP23CNC SOFTWARE/PARTIAL - E-09C known-mass result staged in toolhead source

- Status: a 19-capture 0–90 g precision-weight loading/unloading run is
  recorded and its approximate signed candidate profile is now present in
  source. No actuator or closed-loop force test occurred.
- Category: hardware, rp23cnc-software, CS1238, load cell, force calibration,
  E-09C.
- Result: the first downward motor-mount fit was `0.000200466998 g/raw`
  (4,988.35 raw/g), `R²=0.999231`, and `0.705 g` RMS residual. A 2.5 g pen
  cap was later identified on every capture; it must be added to the physical
  mass labels, moving the recorded no-load extrapolation from 263,659 to
  251,188 raw while leaving the slope and raw force deltas unchanged. The
  selected opposite upward-pen-reaction assumption stages `-1` sign, 35 g
  contact, 50 g target, 70 g hard limit, ±5 g target ready, and 3 g clear
  values. Clear detection now compares against the fresh boot tare, retaining
  the fitted raw zero only as a calibration record.
- Safety boundary: every actuator, force-control, pen-clear, and GP27 gate
  remains false. The result is an initial non-precision profile, not proof of
  the physical pen-tip reaction or authority to energize the N20.
- Verification: the saved app summary and loading/unloading figures were
  reviewed; RP2350 compilation and source checks remain required after staging.
- Next action: record the fixture correction with the Windows app, then use
  its installed-pen kitchen-scale check near 50 g to confirm raw direction.
  Complete T-01 actuator direction/response and T-01H M5-clearance evidence
  before enabling any controller gate.

<a id="elog-20260921-known-mass-force-direction-projection"></a>
### 🟨 2026-09-21 - WINDOWS SOFTWARE/RP23CNC SOFTWARE/IMPLEMENTED - Direction-aware known-mass result projection

- Status: the one-COM-port CS1238 calibration application now records its
  downward motor-mount fixture direction and separately projects an approximate
  upward pen-tip force result; no hardware measurement is claimed.
- Category: windows-software, rp23cnc-software, hardware, CS1238, load cell,
  calibration, force direction, E-09C.
- Result: every run metadata/point CSV records the fixture interpretation. The
  measured downward-weight OLS fit remains unchanged. The selected default
  relation, **Opposite: upward pen-tip reaction**, negates that signed fit to
  report candidate raw values for the initial 40–60 g printing range, with a
  separate projection graph and explicit warning. A run cannot mix relations.
- Safety boundary: the projection is a practical approximation, not evidence
  that motor-mount loading and pen-tip reaction are mechanically identical.
  `CS1238_CONTACT_FORCE_SIGN`, force parameters, and all controller gates
  remain unset/false until the installed pen confirms raw direction.
- Verification: deterministic unit tests cover same/opposite signed fit
  projection. No USB device, actuator, paper, load cell, or power rail was
  energized for this source-only update.
- Next action: run the downward weight calibration, then press the installed
  pen gently against paper/scale once to confirm the selected raw direction
  before using the approximate 40–60 g target band.

<a id="elog-20260921-post-release-pen-clear-air-gap"></a>
### 🟨 2026-09-21 - RP23CNC SOFTWARE/IMPLEMENTED - Post-release normal-M5 air-gap pulse

- Status: source now separates normal M5 release detection from an explicit
  post-release N20 clearance lift; no hardware behavior is enabled or claimed.
- Category: rp23cnc-software, hardware, N20, CS1238, pen clear, air gap,
  T-01H.
- Result: an M5 request from seek/hold enters `RELEASE_TO_CLEAR`, retracts
  until the existing filtered no-contact tolerance/debounce windows pass, then
  enters `CLEARANCE_LIFT` for a temporary 500 ms extra retract. It rechecks
  clear before `LIFTED`/possible `CLEAR_READY`. Boot and recovery retain their
  independent bounded lift sequence.
- Safety boundary: release timeout faults before the clearance pulse; all
  actuator-direction, CS1238 calibration, lift-reference, normal-M5, and GP27
  gates remain false. The 500 ms pulse is a requested bench starting point,
  not a measured or authorized clearance setting.
- Verification: RP2350 source compilation passed; no N20, paper, load cell,
  controller, or toolhead supply was energized.
- Next action: T-01H must measure actual tip gap and perform 30 M3/M5 cycles
  before selecting an accepted per-tool clearance value or enabling a gate.

<a id="elog-20260921-bounded-gp27-pen-ready-wait"></a>
### 🟨 2026-09-21 - RP23CNC SOFTWARE/WINDOWS SOFTWARE/IMPLEMENTED - Bounded GP27 pen-ready acknowledgement source

- Status: source support now exists for a controller-resident `P115` PRB wait
  after M3/M5, but it is not installed, enabled, or hardware-qualified.
- Category: rp23cnc-software, windows-software, hardware, GP27, PRB, M3/M5,
  pen synchronization, F-05A.
- Decision: ADR-007 retains the existing fixed G4 delays as the default. The
  opt-in converter setting emits `P115 Q0` only after the initial M5 and `P115
  Q1` after every later M3/M5 transition. Q1 requires an observed inactive
  state followed by a fresh active state, rather than accepting a stale ready
  signal. P115 has 0.50 s release and 5.00 s ready bounds and fails with
  `error[39]` before the next motion block.
- Safety boundary: P115 only polls PRB and dwells; it contains no motion,
  M3/M5, Aux0, or actuator output. GP27 normal status is restricted to fully
  `DISARMED` magnetic state. `GP27_NORMAL_STATUS_ENABLED` and all force/
  actuator gates remain false; no wiring or controller configuration changed.
- Verification: converter unit tests (19), macro static safety validation,
  and integrated RP2350 source compilation passed. Installed grblHAL macro
  loop semantics, PRB polarity, timeout behavior, and no-motion behavior are
  unverified and are explicitly F-05A work.
- Next action: copy P115 only to the candidate controller filesystem and
  complete F-05A with an isolated PRB dry-contact fixture before considering
  the firmware or converter opt-in gates.

<a id="elog-20260921-integrated-cs1238-backend"></a>
### 🟨 2026-09-21 - RP23CNC SOFTWARE/IMPLEMENTED - Integrated toolhead CS1238 backend

- Status: the integrated Pro Micro RP2350 controller now compiles against the
  CS123x CS1238 driver rather than HX711 source. No CS1238 board, load cell,
  pen force, motor, or DRV8833 output was energized or measured during this
  source-only milestone.
- Category: rp23cnc-software, hardware, CS1238, load cell, force control,
  E-07C, E-08C, E-09C.
- Result: Core 0 configures CS1238 channel A/gain 128/640 SPS, samples only
  after `DT`/`DRDY` is ready, and computes a 16-sample raw moving average.
  Magnetic scans power down that ADC path as before. Telemetry and online
  status now identify CS1238 instead of HX711.
- Safety boundary: `PRESSURE_CALIBRATION_VALID` remains false; the calibrated
  raw sign is zero; all contact, target, hard-limit, release, and readiness
  raw thresholds are reset to zero; a compile-time assertion prevents force
  control from being enabled until those values are populated. Motor direction,
  lift reference, and magnetic gates also remain false.
- Verification: `arduino-cli compile --fqbn rp2040:rp2040:sparkfun_promicrorp2350
  firmware\\pen_pressure\\pro_micro_rp2350_toolhead` passed. This is a source
  compilation result, not bench qualification.
- Next action: complete E-07C/E-08C/E-09C, review the known-mass calibration,
  establish raw polarity and 40–60 g thresholds, then run a separately guarded
  actuator-response test before considering any gate change.

<a id="elog-20260921-pro-micro-known-mass-calibration-app"></a>
### 🟨 2026-09-21 - WINDOWS SOFTWARE/RP23CNC SOFTWARE/IMPLEMENTED - Pro Micro known-mass calibration application

- Status: source for a one-device Windows capture/fit application is complete;
  no device, load cell, precision mass, or actuator has been connected during
  this software milestone.
- Category: windows-software, rp23cnc-software, hardware, CS1238, load cell,
  known-mass calibration, E-09C.
- Decision: ADR-006 supersedes the unbuilt Pico 2/INA101 reference-sensor
  fixture for the active calibration plan. The Pro Micro remains the sole ADC
  owner; the PC app sends only E-07D's safe sensor commands over one native-USB
  COM port and has no actuator-control code.
- Result: each capture immediately retains the unmodified timestamped raw CSV;
  the separate point table, OLS fit, 40–60 g proposed raw window, residual
  graph, and raw-trace graph make the analysis reviewable without discarding
  transients or hiding loading/unloading behavior.
- Verification: Python syntax compilation and deterministic linear-fit checks
  passed. No physical result is claimed.
- Safety boundary: the 6 V actuator rail remains disconnected throughout
  E-09C. A fitted static sensor equation does not enable M3/M5, motion,
  contact seek, moving average, or force control.
- Next action: complete E-07C and E-08C, then record three loading and three
  unloading known-mass passes with the application and add the resulting lab
  evidence.

<a id="elog-20260919-guided-force-calibration-analysis"></a>
### 🟨 2026-09-19 - WINDOWS SOFTWARE/IMPLEMENTED - Guided temporary force-calibration analysis

- Status: the temporary Windows fixture application now stores known-mass
  reference calibration, retains raw dual-sensor runs, and produces a proposed
  CS1238-to-reference-force transfer fit plus plots. No hardware is connected
  or qualified by this source change.
- Category: windows-software, hardware, rp23cnc-software, Pico 2, CS1238,
  INA101, force calibration, E-09C.
- Decision: raw acquisition remains unfiltered and immutable. The fit uses
  only the shared post-settling sample region; time-trace, transfer, and
  residual plots retain the information needed to detect transient behavior
  and up/down hysteresis before accepting a linear production coefficient.
- Verification: Python syntax, synthetic settle/fit checks, documentation
  index validation, and whitespace validation passed. Matplotlib is installed
  by the Windows batch launcher on first use; no live serial, ADC, or actuator
  run has been performed.
- Evidence: `WINSW-20260919-001`; `force_calibration_test/pc_logger/`.
- Next action: perform the required de-energized wiring and INA101 output-span
  checks, then record reference known-mass points before any loaded pulse.

<a id="elog-20260913-fast-force-trace-method-passed"></a>
### 🟩 2026-09-13 - HARDWARE/RP23CNC SOFTWARE/PASSED - E07B fast force-trace method

- Status: the first bounded `r` bench trace completed within the external
  scale's auto-off interval.
- Category: hardware, rp23cnc-software, toolhead, E-07B, force calibration.
- Evidence: a 26-second attached video, `TimeVideo_20260913_134622.mp4`,
  shows the trace start followed by a continuous approximately 59--75--0 g
  scale excursion. The driver sleeps between fixed 10 ms pulses and no
  per-pulse operator round trip occurred. A manual 20 ms DOWN after tare but
  before `r` means this was a loaded-cycle test, not a clear-start force map.
- Decision: retain `r` as the required evidence-collection method for the
  remaining transfer/hysteresis work; do not return to the manual
  pulse/report/review workflow that makes the scale time out.
- Constraint: this validates timing and bench motion only. Full retained
  `TRACE phase` records from a run are still required before pairing HX711
  values to scale grams or selecting any force-control limit.
- Evidence detail: `docs/report/lab-notes/2026-09-13-e-14c-drv8833-label-mapping-correction.md`;
  `RPSW-20260913-005`.

Follow-up result: the retained full serial trace and synchronous clear-start
video have now provided that pairing. A 10 ms DOWN trace reached 59.3 g, but
DOWN 1--3 were 0.0 g with deltas from -223595 to -246190, while DOWN 4 was
25.0 g at -234595. On the way up, the scale was 0.0 g at UP 4 while HX711
remained -500683. The actuator/pen force path works mechanically, but the
present HX711 measurement fails E-07 and cannot enter force control. Next
diagnosis must isolate mechanical force-path bypass/side-load versus load-cell
mounting or signal-path artifacts with the actuator stationary.

<a id="elog-20260913-added-nonmotion-drv8833-meter-mode"></a>
### 🟨 2026-09-13 - HARDWARE/RP23CNC SOFTWARE/OPEN - Added non-motion DRV8833 meter mode

- Status: compiled E07B diagnostic extension; owner measurement is pending.
- Category: hardware, rp23cnc-software, toolhead, DRV8833, E-14C.
- Trigger: corrected mapping and continuity checks did not restore N20 motion
  during three 100 ms UP pulses. The service-UART trace had no fault report.
- Decision: do not lengthen an energized motor test for a slow meter. The
  `v` command holds GP4/GP5 logic while asleep, then GP6/EEP enabled while
  both direction pins are low, for thirty seconds each.
- Next action: reflash E07B and record GP4, GP5, and GP6/EEP voltages relative
  to driver ground; use those results to isolate driver-input versus output
  failure.
- Evidence: `HW-20260913-002`; `2026-09-13-e-14c-drv8833-label-mapping-correction.md`.

Update: E07B `v` mode measured GP4=3.3 V, GP5=0 V, and GP6/EEP=3.3 V relative
to driver ground. Controller-side logic and the corrected harness pass; the
remaining isolated test is DRV8833 OUT1/OUT2 switching with the motor removed.

Update: the two N20 leads were disconnected. E07B now provides a guarded `o`
mode that holds each bridge-output polarity for 30 seconds only in that isolated
configuration. Output voltage evidence remains pending.

Result: the owner reported all four expected `o` output readings. The DRV8833
and its corrected control harness pass. Because the N20 also ran directly at
6 V while installed pulses did not move it, repair is confined to the physical
OUT1/OUT2-to-N20 pair; do not alter GP4–GP7.

Follow-up: the existing E07B sketch checked ULT only before enabling the
loaded bridge. It now samples after enable and during the 20 ms motor pulse,
so the next repeat can distinguish an immediate loaded protection trip from an
inert current path without a risky long command.

Result: a 100 ms connected-N20 UP pulse reported `fault_during_drive=0 raw=1`
with no motion. The command remained active and ULT remained inactive. Code,
control wiring, and reported driver protection are not the observed blocker;
measure the source/current capability under the 1000 RPM motor load next.

Decision: the prior 100 ms E07B manual-pulse ceiling was not a measured safe
limit and may be below the replacement motor's breakaway duration. E07B now
allows 100–1000 ms in 100 ms steps, retaining a one-second guard because it does
not yet stop on LIFT_HOME. First bracket the shortest effective pulse with
clear travel; do not use automatic approach.

Decision: preserve the exact historical E-05 source in a separate sketch for
an owner-requested A/B test before invasive driver/perfboard rework. It retains
GP7-high/GP6-`INPUT_PULLUP` roles and both automatic 500 ms directions from
commit `03f6c00`; it does not overwrite current diagnostic firmware.

Update: a separate manual E-05 derivative now preserves those same historical
GPIO roles while exposing a `Serial2` duration control: 100--1000 ms in 100 ms
steps, with one explicitly selected direction per command and no automatic
reverse. The verbatim `03f6c00` source remains unchanged. This is the next
physical A/B discriminator; a movement result cannot by itself identify GP7 as
sleep because legacy GP6 `INPUT_PULLUP` may already enable EEP.

Result: the owner located a DRV8833 pin with no solder connection to the board,
then reflowed it with power removed. Corrected E07B `u` and `d` commands now
move the installed 1000 RPM N20 in both directions. The historical no-motion
behavior was therefore a loaded output solder fault, not UART, pulse duration,
GP4--GP7 mapping, or a proven failed DRV8833 IC. Continue with guarded travel
and force characterization; bidirectional motion is not yet a force-control
qualification.

Direction result: before final command-polarity correction, E07B `u` moved the
carriage down and `d` moved it up. The installed motor wires remain in place;
E07B now maps `u` to the observed lift polarity and `d` to the observed lower
polarity. Reflash and guarded confirmation are required before scale contact.

Force-response result: with the blunt pen end on a paper-covered scale, two
net 100 ms down pulses reached 43.4 g (`hx_delta=-503592`); one 100 ms up
pulse released to 0.5 g (`hx_delta=-5984`). The repaired 1000 RPM N20 has
sufficient down-force and retract capability, but a 100 ms minimum is too
coarse for writing-force control. E07B now starts at 20 ms and has 10 ms
increments below 100 ms, retaining 100 ms increments above it for travel
diagnostics. Fine response mapping remains the next gate.

Measured E07B force response, recorded in the E-14C lab note: from a clear
tare of 233439, one 20 ms down pulse reached 19.6 g at
`hx_delta=-349534`; one 20 ms up pulse then returned the scale to 0.0 g at
`hx_delta=-8217`. From a later clear tare of 218958, two 10 ms down pulses
reached 22.8 g at `hx_delta=-337484`; the individual first-pulse result was
not sampled. One 10 ms up pulse then reduced that state to 11.3 g at
`hx_delta=-51311`, a measured 11.5 g correction without clearing. These are
bench observations, not an approved force profile. A second 10 ms up pulse
cleared the scale to 0.0 g at `hx_delta=19079`.

Failure: from a fresh clear tare of 232452, one 10 ms down pulse produced
`hx_delta=-325671` while the physical scale remained 0.0 g. The force sensor
is therefore not yet a validated measurement of pen force; it reacts strongly
to actuator/mechanical state without verified paper force. Pause T-01E force
mapping and do not choose force thresholds or enable automatic approach until
the load-cell force path versus motion artifact is isolated.

Repeat evidence strengthened that stop: a fresh 10 ms down trial reached
53.4 g at `hx_delta=-95958`, while a later fresh 10 ms down trial reached
31.1 g at `hx_delta=-364221`. One 10 ms up pulse cleared the latter to 0.0 g
at `hx_delta=-18012`. Retract capability is repeatably demonstrated, but the
same commanded down pulse and incompatible HX711 responses cannot be used as
a force-control calibration.

Mechanical observation: after the variable-force trials, the owner saw the
leadscrew briefly hang up on the spring inside its housing before it appeared
to release. This plausible spring/screw interference can create both variable
contact force and load-cell side-load offsets. It is the active T-01 mechanical
blocker; with power removed, inspect clearance, concentricity, spring seats,
and guarded travel before any further powered force pulse.

Post-observation verification: after the owner reported the screw/spring
hang-up resolved, a clear tare of 226681 followed by one 10 ms down pulse
reached 11.8 g at `hx_delta=-243394`. This is a low-force point, not proof of
repair or calibration; complete the paired 10 ms release and repeat cycles.

The paired 10 ms up pulse released that 11.8 g point to 0.0 g and returned
HX711 near tare at `hx_delta=6271`. This is the first clean post-interference
down/clear pair; repeat it before treating the mechanical fix as verified.

Repeat result: from a fresh tare of 227032, the same 10 ms down pulse reached
27.8 g at `hx_delta=-333375`, versus 11.8 g in the preceding post-interference
cycle. One 10 ms up pulse cleared to 0.0 g at `hx_delta=642`. The release path
is repeatable, but down-force response is not. This open-loop variability is
consistent with gearbox friction, backlash, and clearance take-up; it is not
alone evidence that the observed spring/screw fault persists. Force control
must use settled load-cell feedback, a bounded pulse, a deadband, and a dwell
rather than a fixed force-per-pulse assumption.

Settled-feedback evidence: after two 10 ms down pulses from clear, the scale
read 31.5 g. Three stationary HX711 deltas over about six seconds were
`-186392`, `-185420`, and `-184008` (2384-count span). This is sufficiently
stable to continue evaluating a dwell/filter-based feedback strategy, while
force transfer and limits remain uncalibrated.

Failed zero-reference result: after release from the 31.5 g point, the physical
scale read 0.0 g but HX711 remained at `hx_delta=166043`. Three no-motion
samples over 16 seconds at 0.0 g were `168245`, `164697`, and `163794`. This
stable history-dependent offset is not ordinary settling and prevents an
absolute raw-force reference. Gearbox friction may explain variable open-loop
pulse displacement, but not this zero-force sensor state; pause closed-loop
force implementation pending mechanical load-cell force-path isolation.

Lubrication retest: the owner greased the toolhead motion path after the
observed screw/spring interference. From tare raw 215937, one 10 ms down pulse
reached 33.7 g; three stationary HX711 deltas over about five seconds were
`-323079`, `-322781`, and `-322551` (528-count span). Stationary stability
improved, but the post-release zero-reference test remains the gating result.

Lubricated release result: one 10 ms up pulse reduced the 33.7 g contact to
0.4 g, then 1.2 g on a later stationary sample. HX711 deltas were `-21011`,
`-22650`, and `-26409`, a substantial improvement over the earlier persistent
approximately +166k zero-force offset. Treat this as promising evidence, not
an approved clear threshold or completed force calibration.

One additional 10 ms lift pulse held the scale at 0.4 g with
`hx_delta=10956`. Do not continue retracting toward the unverified endpoint
solely to chase sub-gram scale indication; verify a visible gap and define a
bounded clearance reserve instead.

Physical clearance observation: after the second bounded 10 ms lift, one sheet
of paper could just barely slide beneath the blunt pen end. This proves
separation but only a minimal gap; it is not a production `PEN_CLEAR` reserve.

With no additional actuator motion, two stacked sheets also passed beneath the
blunt pen end, but with friction. The gap is at least two paper thicknesses but
has no demonstrated third-sheet margin; treat it as a bench bracket rather
than a calibrated clearance distance.

Folding those sheets to make four layers allowed insertion only with force.
The static gap is therefore bounded between the two-sheet and four-sheet cases;
no further lift was commanded.

The operator selected one additional conservative 50 ms lift pulse above that
bracket and reported the result satisfactory for bench pen-clear use. It remains
a provisional setting pending actual-bed and force-calibration validation.

First guarded descent from that clear state: at 10 ms, ten consecutive down
pulses were issued after a fresh raw tare of 226834. The only paired scale
reading was the final state: 20.7 g at `hx_raw=-116095`,
`hx_delta=-342929`. Intermediate deltas (-201956, -189941, -212857, -232336,
-299905, -205654, -203939, -195017, -207575) have no paired scale readings and
are not a force map. This is a guarded endpoint, not an accepted force target.

One additional 10 ms down pulse from the 20.7 g endpoint settled at 39.8 g on
the scale with `hx_raw=-235544` and `hx_delta=-462378`. This is the second
paired force point on the same loaded path and remains below the initial 100 g
E-07B ceiling.

A further 10 ms down pulse settled at 41.1 g with `hx_raw=-250016` and
`hx_delta=-476850`. The pulse changed force by only 1.3 g from the preceding
39.8 g point, compared with 19.1 g in the prior step; duration cannot be used
as a fixed force increment, so scale/HX feedback remains the control authority.

The next 10 ms down pulse reached 48.0 g with `hx_raw=-239949` and
`hx_delta=-466783`. The 6.9 g rise came with a filtered reading nearer the
previous values, reinforcing that command time is not a force authority.

After 48.0 g, eight 10 ms down pulses were issued without intermediate scale
readings. The final sample was `hx_raw=-347582`, `hx_delta=-574416`, and the
subsequently checked scale load was 60 g. It was below the 100 g guard, but is
one unpaired 48-to-60 g segment, not eight calibration points.

Partial unload from 60 g: three separate 10 ms up pulses measured 59.4 g
(`hx_delta=-558085`), 58.8 g (`hx_delta=-498766`), and 58.5 g
(`hx_delta=-481601`). The scale timed out and powered off, ending the pass.
This is valid evidence of directional stiction/backlash, not a full release
curve.

Test-method correction: manual pulse/report/review delays outlasted the scale's
auto-off interval. E-07B now has `r`, a bounded clear-state-tared 12-down/12-up
trace using fixed 10 ms pulses, 500 ms settles, timestamped three-sample HX711
records, fault/sample-stop behavior, and `x` abort during settles. A short
scale-display video supplies external-force points aligned to the serial trace.
The sketch compiles; reflash and hardware validation remain pending.

<a id="elog-20260913-corrected-drv8833-sleep-fault-label-mapping"></a>
### 🟨 2026-09-13 - HARDWARE/RP23CNC SOFTWARE/OPEN - Corrected DRV8833 sleep/fault label mapping

- Status: source and canonical wiring records corrected; powered reflash and
  E-14C function re-test remain open.
- Category: hardware, rp23cnc-software, toolhead, DRV8833, E-14C.
- Evidence: the owner confirmed that the installed module labels pin 1
  `SLEEP`/`EEP` and pin 6 `FAULT`/`ULT`. The retained harness is GP6→EEP and
  ULT→GP7.
- Decision: do not resolder. Firmware now drives GP6/EEP high to enable and
  reads GP7/ULT as an active-low fault. The former opposite mapping is
  superseded.
- Result: the previous no-motion E07B result cannot qualify the 1000 RPM N20;
  repeat a guarded pulse after reflash.
- Evidence: `HW-20260913-001`; `2026-09-13-e-14c-drv8833-label-mapping-correction.md`.

This is the rolling chronological record of project work. It answers: what
changed, when it changed, why it changed, what evidence exists, and what should
happen next.

This log must include unsuccessful work as well as successful work. Record:

- Failed experiments and approaches that were abandoned.
- Bugs that were difficult to diagnose.
- Incorrect assumptions and misleading source data.
- Tooling failures, blockers, and workarounds.
- Rejected components or architectures.
- Conditions that would justify retrying a rejected approach.

Do not rewrite a failed attempt as if the successful result was reached
directly. The struggle, evidence, and recovery are part of the engineering
record and are useful report material.

## Visual status

VS Code Markdown Preview renders these markers consistently:

- 🟩 **SUCCESS** - completed implementation or verified result.
- 🟥 **STRUGGLE** - failed attempt, bug, blocker, or rejected approach.
- 🟨 **MIXED/OPEN** - useful progress with unresolved risk or required testing.

Every event belongs in this one chronology. A struggle and its later resolution
should normally be separate entries at their actual times. If the exact time of
an older struggle is unknown, use `Time not recorded` and place it before the
first event known to have occurred afterward. Never invent a timestamp.

Use Central Time and include the UTC offset in every timestamp:

```text
YYYY-MM-DD HH:MM:SS -0500
```

Git commit timestamps are authoritative for repository events. Bench events
should use the time the work was performed or recorded and link to a lab note,
photo, measurement, test ID, or source document.

## Browse by topic

<!-- BEGIN GENERATED TOPIC INDEX -->
The links below are alternate views of the single chronological log.
Entry details remain only in the chronology.

### Windows software
- [2026-09-05 21:20:18 -0500 - SOFTWARE/SUCCESS - Shared the preview motion plan](#elog-20260905212018)
- [2026-09-05 21:06:43 -0500 - SOFTWARE/SUCCESS - Made the production preview safe and complete](#elog-20260905210643)
- [2026-09-05 - DOCUMENTATION/SUCCESS - Consolidated current documentation](#elog-20260905-consolidated-current-documentation)
- [2026-09-05 - SOFTWARE/SUCCESS - Corrected converter startup contract](#elog-20260905-corrected-converter-startup-contract)
- [2026-09-05 - SOFTWARE/TEST - ioSender-to-converter compatibility review](#elog-20260905-iosender-to-converter-compatibility-review)
- [2026-09-05 - WINDOWS SOFTWARE/SUCCESS - Implemented radius-aware A-axis feed](#elog-20260905-implemented-radius-aware-a-axis-feed)
- [2026-06-07 14:02:21 -0500 - SUCCESS - Animated pen-up preview travel](#elog-20260607140221)
- [2026-06-07 13:16:27 -0500 - SUCCESS - Added cooperative preview cancellation](#elog-20260607131627)
- [2026-06-07 11:51:28 -0500 - SUCCESS - Added categorized change documentation and preview progress](#elog-20260607115128)
- [2026-06-06 15:46:05 -0500 - SUCCESS - Organized hardware integration and expanded converter behavior](#elog-20260606154605)
- [2026-06-05 10:56:12 -0500 - SUCCESS - Updated sparse-infill handoff notes](#elog-20260605105612)
- [2026-06-05 09:23:07 -0500 through 10:50:32 -0500 - MIXED/OPEN - Developed sparse fill patterns](#elog-20260605092307)
- [2026-06-05 09:09:40 -0500 through 09:15:25 -0500 - SUCCESS - Added preview navigation](#elog-20260605090940)
- [2026-06-05 08:28:30 -0500 - SUCCESS - Established project repository](#elog-20260605082830)
- [Before 2026-06-05 - Time not recorded - STRUGGLE - OpenGL preview type and binding bugs](#elog-20260605-opengl-preview-type-and-binding-bugs)
- [Before 2026-06-05 - Time not recorded - STRUGGLE - Theta DP winding reference failed](#elog-20260605-theta-dp-winding-reference-failed)
- [Before 2026-06-05 - Time not recorded - MIXED/OPEN - Hold-steady theta grid tradeoff](#elog-20260605-hold-steady-theta-grid-tradeoff)
- [2026-09-04 15:22:39 -0500 - MIXED/OPEN - Moved pen/TMAG XY offset ownership to P100](#elog-20260904152239)
- [2026-09-06 - WINDOWS SOFTWARE/SUCCESS - Centered converter G54 output and corrected M-06 sample](#elog-20260906-centered-converter-g54-output-and-corrected-m-06-sample)

### RP23CNC and machine software
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Enable verified P100 Q0 registration](#elog-20260911-enable-verified-p100-q0-registration)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Complete first automated P100 Q0 registration](#elog-20260911-complete-first-automated-p100-q0-registration)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verify P100 Q0 fast center return](#elog-20260911-verify-p100-q0-fast-center-return)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verify P113 one-command registration wrapper](#elog-20260911-verify-p113-one-command-registration-wrapper)
- [2026-09-10 13:30:00 -0500 - RP23CNC-SOFTWARE/VERIFIED - Corrected P100 installed Aux0 polarity](#elog-20260910133000)
- [2026-09-05 - DOCUMENTATION/SUCCESS - Consolidated current documentation](#elog-20260905-consolidated-current-documentation)
- [2026-09-05 - SOFTWARE/SUCCESS - Corrected converter startup contract](#elog-20260905-corrected-converter-startup-contract)
- [2026-09-05 - SOFTWARE/TEST - ioSender-to-converter compatibility review](#elog-20260905-iosender-to-converter-compatibility-review)
- [2026-08-06 12:30:00 -0500 - MIXED/OPEN - Corrected PC817 active-low contract and PCB review file](#elog-20260806123000)
- [2026-07-31 11:03:49 -0500 - SUCCESS - Added RP2350 toolhead prototype firmware](#elog-20260731110349)
- [2026-07-04 12:30:00 -0500 - MIXED/OPEN - Added electronics layout wiring HTML](#elog-20260704123000)
- [2026-07-04 12:00:00 -0500 - MIXED/OPEN - Planned magnetic homing calibration](#elog-20260704120000)
- [2026-06-09 13:03:34 -0500 - MIXED/OPEN - Planned RP23U5XBB Ethernet bring-up](#elog-20260609130334)
- [2026-06-06 21:09:16 -0500 - MIXED/OPEN - Identified exact purchased RP23CNC kit](#elog-20260606210916)
- [2026-06-06 18:54:01 -0500 - SUCCESS - Promoted RP23CNC upstream reference](#elog-20260606185401)
- [2026-06-05 09:04:15 -0500 - SUCCESS - Chose RP23CNC and grblHAL](#elog-20260605090415)
- [2026-09-04 15:22:39 -0500 - MIXED/OPEN - Moved pen/TMAG XY offset ownership to P100](#elog-20260904152239)

### Hardware and wiring
- [2026-09-11 - Time not recorded - RP23CNC-SOFTWARE/HARDWARE - P100 Q5 executed hidden system homing](#elog-20260911-p100-q5-executed-hidden-system-homing)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Add P112 outer-index survey](#elog-20260911-add-p112-outer-index-survey)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/MIXED - Measured P112 outer-index spacing](#elog-20260911-measured-p112-outer-index-spacing)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Retune P100 Q5 raster density](#elog-20260911-retune-p100-q5-raster-density)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Complete non-registering P112 survey](#elog-20260911-complete-non-registering-p112-survey)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Register verified index as G54 A0](#elog-20260911-register-verified-index-as-g54-a0)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Complete manual magnetic G54 registration](#elog-20260911-complete-manual-magnetic-g54-registration)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Enable verified P100 Q0 registration](#elog-20260911-enable-verified-p100-q0-registration)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Complete first automated P100 Q0 registration](#elog-20260911-complete-first-automated-p100-q0-registration)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verify P100 Q0 fast center return](#elog-20260911-verify-p100-q0-fast-center-return)
- [2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verify P113 one-command registration wrapper](#elog-20260911-verify-p113-one-command-registration-wrapper)
- [2026-09-11 14:30:00 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Isolated first Q5 G38 raster row](#elog-20260911143000)
- [2026-09-11 14:00:00 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Combined Q5 stages before raster](#elog-20260911140000)
- [2026-09-11 13:30:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Isolated Q5 readiness handshake](#elog-20260911133000)
- [2026-09-11 13:00:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Isolated unexpected Q5 limit approaches](#elog-20260911130000)
- [2026-09-11 12:00:00 -0500 - RP23CNC-SOFTWARE/VERIFIED - P100 Q5 center-magnet centroid survey](#elog-20260911120000)
- [2026-09-11 11:30:00 -0500 - RP23CNC-SOFTWARE/IMPLEMENTED - Added P106 manual magnetic survey](#elog-20260911113000)
- [2026-09-11 11:00:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Recorded P100 Q3 candidate scan parameters](#elog-20260911110000)
- [2026-09-11 10:30:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Recorded P100 Q3 candidate G53 rectangle](#elog-20260911103000)
- [2026-09-11 10:00:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verified isolated P100 Q2 X/Y home stage](#elog-20260911100000)
- [2026-09-10 12:55:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Passed real-magnet PRB/G38 GP27/U3 path](#elog-20260910125500)
- [2026-09-10 11:15:18 -0500 - RP23CNC-SOFTWARE/HARDWARE/PARTIAL - Passed motor-inert P100 handshake and local magnetic state](#elog-20260910111518)
- [2026-09-09 19:40:38 -0500 - RP23CNC-SOFTWARE/SUCCESS - Added motor-inert P100 handshake diagnostic](#elog-20260909194038)
- [2026-09-09 - HARDWARE/SUCCESS - Documented toolhead pen-mount mechanics](#elog-20260909-documented-toolhead-pen-mount-mechanics)
- [2026-09-09 - HARDWARE/PARTIAL - Passed guarded LIFT_HOME repeatability](#elog-20260909-passed-guarded-lift-home-repeatability)
- [2026-09-08 - HARDWARE/VERIFIED - Rechecked installed TMAG5273 identity and stability](#elog-20260908-rechecked-installed-tmag5273-identity-and-stability)
- [2026-09-08 - HARDWARE/VERIFIED - Passed integrated LIFT_HOME transition check](#elog-20260908-passed-integrated-lift-home-transition-check)
- [2026-09-08 - RP23CNC-SOFTWARE/VERIFIED - Verified integrated service-UART telemetry](#elog-20260908-verified-integrated-service-uart-telemetry)
- [2026-09-08 - RP23CNC-SOFTWARE/STRUGGLE - Corrected integrated service-UART telemetry suppression](#elog-20260908-corrected-integrated-service-uart-telemetry-suppression)
- [2026-09-08 - HARDWARE/VERIFIED - Passed unpowered LIFT_HOME input/UART check](#elog-20260908-passed-unpowered-lift-home-input-uart-check)
- [2026-09-08 - RP23CNC-SOFTWARE/DIAGNOSTIC - Isolated LIFT_HOME UART check](#elog-20260908-isolated-lift-home-uart-check)
- [2026-09-08 - HARDWARE/PARTIAL - Installed LIFT_HOME switch input](#elog-20260908-installed-lift-home-switch-input)
- [2026-09-08 - HARDWARE/PARTIAL - Recorded current spring housing geometry](#elog-20260908-recorded-current-spring-housing-geometry)
- [2026-09-08 - HARDWARE/VERIFIED - Passed toolhead power-path gates](#elog-20260908-passed-toolhead-power-path-gates)
- [2026-09-08 - SOFTWARE/SUCCESS - Calibrated preview motion-time estimate](#elog-20260908-calibrated-preview-motion-time-estimate)
- [2026-09-08 - HARDWARE/PARTIAL - Measured M-06 preview-time gap](#elog-20260908-measured-m-06-preview-time-gap)
- [2026-09-08 - HARDWARE/PARTIAL - M-06 radius-sweep return passed](#elog-20260908-m-06-radius-sweep-return-passed)
- [2026-09-08 - HARDWARE/VERIFIED - Passed E-19 controller-signal E-stop](#elog-20260908-passed-e-19-controller-signal-e-stop)
- [2026-09-08 - HARDWARE/PARTIAL - E-stop recovery cycle passed](#elog-20260908-e-stop-recovery-cycle-passed)
- [2026-09-08 - HARDWARE/PARTIAL - E-stop press asserted RP23CNC Halt](#elog-20260908-e-stop-press-asserted-rp23cnc-halt)
- [2026-09-08 - HARDWARE/PARTIAL - Configured NC E-stop inversion in ioSender](#elog-20260908-configured-nc-e-stop-inversion-in-iosender)
- [2026-09-08 - HARDWARE/PARTIAL - E-stop signal pair reported wired](#elog-20260908-e-stop-signal-pair-reported-wired)
- [2026-09-08 - HARDWARE/PLANNED - Clarified controller-signal E-stop wiring](#elog-20260908-clarified-controller-signal-e-stop-wiring)
- [2026-09-08 11:44:58 -0500 - HARDWARE/OPEN - Identified the RP23CNC ESTOP terminal](#elog-20260908114458)
- [2026-09-05 - SOFTWARE/TEST - ioSender-to-converter compatibility review](#elog-20260905-iosender-to-converter-compatibility-review)
- [2026-09-05 - WINDOWS SOFTWARE/MIXED - Planned radius-aware A-axis feed](#elog-20260905-planned-radius-aware-a-axis-feed)
- [2026-09-05 - HARDWARE/SUCCESS - Completed M-03 Y-axis dimensional check](#elog-20260905-completed-m-03-y-axis-dimensional-check)
- [2026-09-05 - HARDWARE/SUCCESS - Completed M-02 Y-axis rate check](#elog-20260905-completed-m-02-y-axis-rate-check)
- [2026-09-05 - HARDWARE/SUCCESS - Completed M-05 A-axis bed-ratio check](#elog-20260905-completed-m-05-a-axis-bed-ratio-check)
- [2026-08-06 13:42:00 -0500 - MIXED/OPEN - Recovered KiCad 10 routing into a KiCad 9 review board](#elog-20260806134200)
- [2026-08-06 13:37:00 -0500 - MIXED/OPEN - Added KiCad 9-native perfboard schematic](#elog-20260806133700)
- [2026-08-06 13:30:00 -0500 - MIXED/OPEN - Selected six-position perfboard screw terminals](#elog-20260806133000)
- [2026-08-06 13:00:00 -0500 - MIXED/OPEN - Released all-through-hole perfboard build map](#elog-20260806130000)
- [2026-08-06 12:30:00 -0500 - MIXED/OPEN - Corrected PC817 active-low contract and PCB review file](#elog-20260806123000)
- [2026-08-06 11:54:00 -0500 - MIXED/OPEN - Created PC817C perfboard KiCad schematic](#elog-20260806115400)
- [2026-08-06 10:26:41 -0500 - MIXED/OPEN - Proposed compact three-channel PC817C interface module](#elog-20260806102641)
- [2026-08-03 08:20:00 -0500 - MIXED/OPEN - Added B07WFGTNQC optocoupler to schematic](#elog-20260803082000)
- [2026-08-03 07:15:56 -0500 - MIXED/OPEN - Added power-distribution document and schematic](#elog-20260803071556)
- [2026-08-03 06:14:31 -0500 - MIXED/OPEN - Added RP23CNC interface schematic](#elog-20260803061431)
- [2026-08-02 21:36:20 -0500 - MIXED/OPEN - Added Onshape API CAD workflow](#elog-20260802213620)
- [2026-08-02 17:26:26 -0500 - MIXED/OPEN - Selected shielded stepper cable](#elog-20260802172626)
- [2026-08-02 11:58:36 -0500 - MIXED/OPEN - Added local 5 V toolhead regulator](#elog-20260802115836)
- [2026-07-31 11:03:49 -0500 - SUCCESS - Added RP2350 toolhead prototype firmware](#elog-20260731110349)
- [2026-07-31 10:41:17 -0500 - MIXED/OPEN - Added toolhead wiring diagram](#elog-20260731104117)
- [2026-07-04 12:30:00 -0500 - MIXED/OPEN - Added electronics layout wiring HTML](#elog-20260704123000)
- [2026-07-04 12:00:00 -0500 - MIXED/OPEN - Planned magnetic homing calibration](#elog-20260704120000)
- [2026-06-15 09:57:11 -0500 - MIXED/OPEN - Created reference CAD for Tecmojo sliding shelf](#elog-20260615095711)
- [2026-06-09 13:03:34 -0500 - MIXED/OPEN - Planned RP23U5XBB Ethernet bring-up](#elog-20260609130334)
- [2026-06-06 21:09:16 -0500 - MIXED/OPEN - Identified exact purchased RP23CNC kit](#elog-20260606210916)
- [2026-06-06 18:16:52 -0500 - MIXED/OPEN - Selected adjustable toolhead buck converter](#elog-20260606181652)
- [2026-06-06 18:04:05 -0500 - STRUGGLE - Fixed 5 V buck was marginal](#elog-20260606180405)
- [2026-06-06 17:38:43 -0500 - MIXED/OPEN - Documented received S-120-12 terminal layout](#elog-20260606173843)
- [2026-06-06 17:24:07 -0500 - STRUGGLE - Reseller power data was contaminated](#elog-20260606172407)
- [2026-06-06 16:05:10 -0500 - MIXED/OPEN - Selected 12 V main power supply](#elog-20260606160510)
- [2026-06-06 15:55:07 -0500 - SUCCESS - Created authoritative wiring table](#elog-20260606155507)
- [2026-06-06 15:46:05 -0500 - SUCCESS - Organized hardware integration and expanded converter behavior](#elog-20260606154605)
- [2026-08-06 - SUCCESS - Added viewable PC817 wiring diagram](#elog-20260806-added-viewable-pc817-wiring-diagram)
- [2026-08-06 - SUCCESS - Added annotated perfboard build map](#elog-20260806-added-annotated-perfboard-build-map)
- [2026-08-06 - SUCCESS - Added translucent interconnection overlay](#elog-20260806-added-translucent-interconnection-overlay)
- [2026-08-08 - SUCCESS - Added no-overlap PC817 schematic](#elog-20260808-added-no-overlap-pc817-schematic)
- [2026-08-09 - MIXED/OPEN - Verified RP23CNC A-home electrical requirement](#elog-20260809-verified-rp23cnc-a-home-electrical-requirement)
- [2026-08-10 - SUCCESS - Minimized and verified PC817 layout](#elog-20260810-minimized-and-verified-pc817-layout)
- [2026-08-10 - SUCCESS - Passed all PC817 bench channels](#elog-20260810-passed-all-pc817-bench-channels)
- [2026-08-10 - SUCCESS - Recorded recommended system test sequence](#elog-20260810-recorded-recommended-system-test-sequence)
- [2026-08-10 - SUCCESS - Adopted direct-header toolhead harness](#elog-20260810-adopted-direct-header-toolhead-harness)
- [2026-08-11 - HARDWARE/PLANNED - Reconciled E-stop and HD064RT topology](#elog-20260811-reconciled-e-stop-and-hd064rt-topology)
- [2026-08-11 - SUCCESS - Reassigned HX711 to adjacent GP0/GP1 pins](#elog-20260811-reassigned-hx711-to-adjacent-gp0-gp1-pins)
- [2026-08-12 - SUCCESS - Recorded load-cell wire mapping](#elog-20260812-recorded-load-cell-wire-mapping)
- [2026-08-12 20:16:39 -0500 - MIXED/OPEN - Advanced toolhead perfboard wiring](#elog-20260812201639)
- [2026-08-12 20:22:03 -0500 - SUCCESS - Powered toolhead local branches from a 6 V bench supply](#elog-20260812202203)
- [2026-08-12 20:26:25 -0500 - SUCCESS - Confirmed Pro Micro logic-harness continuity](#elog-20260812202625)
- [2026-08-12 20:35:00 -0500 - STRUGGLE - Exact DRV8833 module corrected generic sleep/fault labels](#elog-20260812203500)
- [2026-08-13 - SUCCESS - Corrected DRV8833 firmware mapping without harness rework](#elog-20260813-corrected-drv8833-firmware-mapping-without-harness-rework)
- [2026-08-13 - SUCCESS - Made E-05 a one-shot boot test](#elog-20260813-made-e-05-a-one-shot-boot-test)
- [2026-08-13 - MIXED/OPEN - Verified N20 bidirectional motion at the toolhead](#elog-20260813-verified-n20-bidirectional-motion-at-the-toolhead)
- [2026-08-14 - SUCCESS - Repaired intermittent DRV8833 output solder joint](#elog-20260814-repaired-intermittent-drv8833-output-solder-joint)
- [2026-08-14 - SUCCESS - Passed E-05 N20 no-load current test](#elog-20260814-passed-e-05-n20-no-load-current-test)
- [2026-08-14 - SUCCESS - Passed E-15A toolhead rails during N20 motion](#elog-20260814-passed-e-15a-toolhead-rails-during-n20-motion)
- [2026-08-14 - SUCCESS - Required complete records for every E-series test](#elog-20260814-required-complete-records-for-every-e-series-test)
- [2026-08-14 - MIXED/OPEN - Started E-07 HX711 calibration](#elog-20260814-started-e-07-hx711-calibration)
- [2026-08-14 - MIXED/OPEN - HX711 first raw-reading attempt passed communication](#elog-20260814-hx711-first-raw-reading-attempt-passed-communication)
- [2026-08-14 - MIXED/OPEN - Prepared E-07B UART toolhead service test](#elog-20260814-prepared-e-07b-uart-toolhead-service-test)
- [2026-08-14 - MIXED/OPEN - Corrected E-07B UART1 serial instance](#elog-20260814-corrected-e-07b-uart1-serial-instance)
- [2026-08-14 - SUCCESS - Passed E-07B UART service bring-up](#elog-20260814-passed-e-07b-uart-service-bring-up)
- [2026-08-14 - PARTIAL - First E-07B automated pen-tip contact](#elog-20260814-first-e-07b-automated-pen-tip-contact)
- [2026-08-14 - SUCCESS - Passed E-08 HX711 rate and noise measurement](#elog-20260814-passed-e-08-hx711-rate-and-noise-measurement)
- [2026-08-14 - BLOCKED - E-09 Qwiic I2C startup](#elog-20260814-e-09-qwiic-i2c-startup)
- [2026-08-14 - SUCCESS - Passed E-09 TMAG5273 intended-wiring test](#elog-20260814-passed-e-09-tmag5273-intended-wiring-test)
- [2026-08-14 - PARTIAL - E-18 repinned PC817 harness pre-check](#elog-20260814-e-18-repinned-pc817-harness-pre-check)
- [2026-08-14 - SUCCESS - Passed E-17 RP23CNC pre-power inspection](#elog-20260814-passed-e-17-rp23cnc-pre-power-inspection)
- [2026-08-14 - SUCCESS - Passed F-01 RP23CNC grblHAL baseline boot](#elog-20260814-passed-f-01-rp23cnc-grblhal-baseline-boot)
- [2026-08-14 - PARTIAL - F-01 first-run control-input alarm](#elog-20260814-f-01-first-run-control-input-alarm)
- [2026-08-14 15:59:36 -0500 - SUCCESS - Cleared RP23CNC first-run control alarm](#elog-20260814155936)
- [2026-08-14 16:30:00 -0500 - SUCCESS - Passed F-03 RP23CNC X/Y/A bare-output test](#elog-20260814163000)
- [2026-08-14 16:45:00 -0500 - MIXED/OPEN - Selected X/Y SPDT roller limit switches](#elog-20260814164500)
- [2026-08-14 17:00:00 -0500 - MIXED/OPEN - Staged temporary X/Y limit-switch harness before drag-chain routing](#elog-20260814170000)
- [2026-08-14 17:30:00 -0500 - HARDWARE/OPEN - Initial E-stop uses RP23CNC Halt input](#elog-20260814173000)
- [2026-08-15 09:00:00 -0500 - HARDWARE/PARTIAL - Recorded TB6600 factory switch state](#elog-20260815090000)
- [2026-08-15 10:00:00 -0500 - HARDWARE/PLANNED - Selected A-axis TB6600 baseline from measured 12:1 reduction](#elog-20260815100000)
- [2026-08-15 10:15:00 -0500 - HARDWARE/PLANNED - Set X/Y initial calibration from confirmed 20-tooth pulleys](#elog-20260815101500)
- [2026-08-19 14:32:03 -0500 - HARDWARE/PARTIAL - Confirmed 17HS15 coil pairs and recorded Y cable exception](#elog-20260819143203)
- [2026-08-19 15:00:00 -0500 - HARDWARE/CORRECTED - Corrected B0FQ5GBNZ1 TB6600 DIP mapping](#elog-20260819150000)
- [2026-08-19 15:22:27 -0500 - HARDWARE/CORRECTED - Limited installed motor shielding to Y](#elog-20260819152227)
- [2026-08-19 16:06:38 -0500 - HARDWARE/PLANNED - Recorded actual HD064RT output allocation](#elog-20260819160638)
- [2026-08-20 15:41:52 -0500 - HARDWARE/PARTIAL - Verified main-supply no-load path through HD064RT](#elog-20260820154152)
- [2026-08-21 - HARDWARE - Segregated mains-input and DC-output routes](#elog-20260821-segregated-mains-input-and-dc-output-routes)
- [2026-08-22 - HARDWARE/PARTIAL - Verified X/Y limit live-input reporting](#elog-20260822-verified-x-y-limit-live-input-reporting)
- [2026-08-22 - HARDWARE - Routed toolhead PC817 harness through drag chains](#elog-20260822-routed-toolhead-pc817-harness-through-drag-chains)
- [2026-08-22 - RP23CNC-SOFTWARE/PLANNED - Added motorless PRB/G38 feasibility gate](#elog-20260822-added-motorless-prb-g38-feasibility-gate)
- [2026-08-22 - RP23CNC-SOFTWARE/CORRECTED - Corrected RP2350 toolhead ownership](#elog-20260822-corrected-rp2350-toolhead-ownership)
- [2026-08-22 - RP23CNC-SOFTWARE/IMPLEMENTED - Implemented gated magnetic registration](#elog-20260822-implemented-gated-magnetic-registration)
- [2026-08-23 - HARDWARE/PARTIAL - Partially terminated toolhead-control harness](#elog-20260823-partially-terminated-toolhead-control-harness)
- [2026-08-23 - HARDWARE/PLANNED - Set X-axis motor shielding plan](#elog-20260823-set-x-axis-motor-shielding-plan)
- [2026-08-23 - HARDWARE/CORRECTED - Corrected X-axis Phase B cable color](#elog-20260823-corrected-x-axis-phase-b-cable-color)
- [2026-08-23 - HARDWARE/PARTIAL - Recorded X sheath protective-earth bond](#elog-20260823-recorded-x-sheath-protective-earth-bond)
- [2026-08-23 - HARDWARE/VERIFIED - Verified mains terminals and X sheath landing](#elog-20260823-verified-mains-terminals-and-x-sheath-landing)
- [2026-08-23 - HARDWARE/VERIFIED - Verified X sheath DC-negative isolation](#elog-20260823-verified-x-sheath-dc-negative-isolation)
- [2026-08-23 - HARDWARE/VERIFIED - Verified supply protective-earth chassis path](#elog-20260823-verified-supply-protective-earth-chassis-path)
- [2026-08-23 - HARDWARE/VERIFIED - Verified X sheath motor-phase isolation](#elog-20260823-verified-x-sheath-motor-phase-isolation)
- [2026-08-23 - HARDWARE/PLANNED - Plan motor-harness strain-relief CAD](#elog-20260823-plan-motor-harness-strain-relief-cad)
- [2026-08-25 - RP23CNC-SOFTWARE/PLANNED - Plan slow PI toolhead force control](#elog-20260825-plan-slow-pi-toolhead-force-control)
- [2026-08-30 - HARDWARE/PLANNED - Plan toolhead motor/preload physical-envelope test](#elog-20260830-plan-toolhead-motor-preload-physical-envelope-test)
- [2026-08-30 - HARDWARE/PLANNED - Add toolhead test stop/go rules](#elog-20260830-add-toolhead-test-stop-go-rules)
- [2026-08-30 - HARDWARE/PARTIAL - Record preliminary toolhead preload current](#elog-20260830-record-preliminary-toolhead-preload-current)
- [2026-08-30 - HARDWARE/PARTIAL - Set proposed toolhead LIFT datum](#elog-20260830-set-proposed-toolhead-lift-datum)
- [2026-08-30 - HARDWARE/PLANNED - Plan toolhead LIFT-home switch](#elog-20260830-plan-toolhead-lift-home-switch)
- [2026-09-01 - MIXED/PLANNED - Separate normal pen clear from LIFT home](#elog-20260901-separate-normal-pen-clear-from-lift-home)
- [2026-09-01 - MIXED/PLANNED - Persist toolhead force profile separately from boot baseline](#elog-20260901-persist-toolhead-force-profile-separately-from-boot-baseline)
- [2026-09-02 08:05:50 -05:00 - SUCCESS - Added current system data-flow chart](#elog-20260902080550)
- [2026-09-02 08:17:43 -05:00 - SUCCESS - Corrected mobile data-flow layout](#elog-20260902081743)
- [2026-09-02 08:24:06 -05:00 - SUCCESS - Made data-flow visual a controlled record](#elog-20260902082406)
- [2026-09-02 - MIXED/PLANNED - Plan interchangeable-tool force preflight](#elog-20260902-plan-interchangeable-tool-force-preflight)
- [2026-09-02 - SUCCESS - Recorded intended P100 data movement](#elog-20260902-recorded-intended-p100-data-movement)
- [2026-09-02 - SUCCESS - Added interactive P100 data-movement map](#elog-20260902-added-interactive-p100-data-movement-map)
- [2026-09-02 - SUCCESS - Added summer progress presentation](#elog-20260902-added-summer-progress-presentation)
- [2026-09-02 - SUCCESS - Added native P100 presentation interaction](#elog-20260902-added-native-p100-presentation-interaction)
- [2026-09-02 - SUCCESS - Aligned P100 presentation detail states](#elog-20260902-aligned-p100-presentation-detail-states)
- [2026-09-02 - SUCCESS - Expanded P100 presentation views to full slide](#elog-20260902-expanded-p100-presentation-views-to-full-slide)
- [2026-09-02 - SUCCESS - Refreshed summer presentation opening render](#elog-20260902-refreshed-summer-presentation-opening-render)
- [2026-09-03 - IMPLEMENTED - Added mobile wiring-table view](#elog-20260903-added-mobile-wiring-table-view)
- [2026-09-03 - IMPLEMENTED - Landed TB6600 power branches](#elog-20260903-landed-tb6600-power-branches)
- [2026-09-03 - IMPLEMENTED - Recorded TB6600 signal and A-axis commissioning baseline](#elog-20260903-recorded-tb6600-signal-and-a-axis-commissioning-baseline)
- [2026-09-03 - SUCCESS - Added opto-isolation presentation slide](#elog-20260903-added-opto-isolation-presentation-slide)
- [2026-09-02 - SUCCESS - Set opening slide to full-bleed machine render](#elog-20260902-set-opening-slide-to-full-bleed-machine-render)
- [2026-09-04 - IMPLEMENTED - Corrected axis-specific motor cable colors in diagrams](#elog-20260904-corrected-axis-specific-motor-cable-colors-in-diagrams)
- [2026-09-04 12:47:26 -0500 - IMPLEMENTED - Rerouted top-down wiring schematic into clean lanes](#elog-20260904124726)
- [2026-09-04 14:43:51 -0500 - MIXED/OPEN - Recorded completed TB6600 signal harness wiring](#elog-20260904144351)
- [2026-09-04 14:48:01 -0500 - MIXED/OPEN - Verified TB6600 signal-harness continuity](#elog-20260904144801)
- [2026-09-04 - HARDWARE/PARTIAL - Clarified N20 endpoint stall current](#elog-20260904-clarified-n20-endpoint-stall-current)
- [2026-09-04 - HARDWARE/PARTIAL - Corrected N20 unloaded current after alignment](#elog-20260904-corrected-n20-unloaded-current-after-alignment)
- [2026-09-04 - HARDWARE/PARTIAL - Passed bounded N20 endpoint-stall test](#elog-20260904-passed-bounded-n20-endpoint-stall-test)
- [2026-09-04 - HARDWARE/IMPLEMENTED - Made pulse response per-tool during preflight](#elog-20260904-made-pulse-response-per-tool-during-preflight)
- [2026-09-04 - HARDWARE/OPEN - Replaced toolhead preload spring](#elog-20260904-replaced-toolhead-preload-spring)
- [2026-09-05 - HARDWARE/VERIFIED - Recovered RP23CNC USB recognition](#elog-20260905-recovered-rp23cnc-usb-recognition)
- [2026-09-05 - HARDWARE/SUCCESS - Passed installed TB6600 signal response test](#elog-20260905-passed-installed-tb6600-signal-response-test)
- [2026-09-05 - HARDWARE/PARTIAL - Passed initial A-axis direction jog](#elog-20260905-passed-initial-a-axis-direction-jog)
- [2026-09-05 - HARDWARE/SUCCESS - Completed M-01 low-speed jog test](#elog-20260905-completed-m-01-low-speed-jog-test)
- [2026-09-05 - HARDWARE/IN PROGRESS - M-02 A-axis rate ramp through F600](#elog-20260905-m-02-a-axis-rate-ramp-through-f600)
- [2026-09-06 - RP23CNC-SOFTWARE/IMPLEMENTED - Added GP27 normal-status guardrails](#elog-20260906-added-gp27-normal-status-guardrails)
- [2026-09-06 - HARDWARE/VERIFIED - X-axis preliminary motion and scale](#elog-20260906-x-axis-preliminary-motion-and-scale)
- [2026-09-06 - HARDWARE/VERIFIED - A-axis continuous-travel setting](#elog-20260906-a-axis-continuous-travel-setting)
- [2026-09-07 - HARDWARE/VERIFIED - Converter X/Y/A run and guarded X/Y envelope](#elog-20260907-converter-x-y-a-run-and-guarded-x-y-envelope)
- [2026-09-06 - HARDWARE/VERIFIED - Pen-free X/Y/A coordinated smoke test](#elog-20260906-pen-free-x-y-a-coordinated-smoke-test)
- [2026-09-06 - HARDWARE/VERIFIED - X/Y physical homing](#elog-20260906-x-y-physical-homing)
- [2026-09-06 - HARDWARE/VERIFIED - Temporary manual G54 XY reference](#elog-20260906-temporary-manual-g54-xy-reference)
- [2026-09-07 17:53:46 -0500 - HARDWARE/OPEN - Required scale-force transfer calibration](#elog-20260907175346)
- [2026-09-13 - HARDWARE/PLANNED - Replace HX711 force-sensing path with CS1238](#elog-20260913-replace-hx711-force-sensing-path-with-cs1238)
- [2026-09-14 - RP23CNC SOFTWARE/IMPLEMENTED - CS1238 motor-inert bring-up source](#elog-20260914-cs1238-motor-inert-bring-up-source)
- [2026-09-15 - HARDWARE/PLANNED - Pico 2 dual-sensor calibration DAQ](#elog-20260915-pico-2-dual-sensor-calibration-daq)
- [2026-09-19 - RP23CNC-SOFTWARE/IMPLEMENTED - Pico 2 raw dual-sensor DAQ firmware](#elog-20260919-pico-2-raw-dual-sensor-daq-firmware)

### Testing and verification
- [2026-09-05 - SOFTWARE/SUCCESS - Corrected converter startup contract](#elog-20260905-corrected-converter-startup-contract)
- [2026-09-05 - SOFTWARE/TEST - ioSender-to-converter compatibility review](#elog-20260905-iosender-to-converter-compatibility-review)
- [2026-08-06 13:42:00 -0500 - MIXED/OPEN - Recovered KiCad 10 routing into a KiCad 9 review board](#elog-20260806134200)
- [2026-08-06 13:37:00 -0500 - MIXED/OPEN - Added KiCad 9-native perfboard schematic](#elog-20260806133700)
- [2026-07-04 12:00:00 -0500 - MIXED/OPEN - Planned magnetic homing calibration](#elog-20260704120000)
- [2026-08-14 15:59:36 -0500 - SUCCESS - Cleared RP23CNC first-run control alarm](#elog-20260814155936)
- [2026-08-14 16:03:00 -0500 - MIXED/OPEN - Isolated missing grblHAL settings-list response](#elog-20260814160300)
- [2026-08-14 16:10:00 -0500 - SUCCESS - Passed F-02 RP23CNC converter-command parser dry run](#elog-20260814161000)
- [2026-08-14 16:30:00 -0500 - SUCCESS - Passed F-03 RP23CNC X/Y/A bare-output test](#elog-20260814163000)
- [2026-08-14 16:45:00 -0500 - MIXED/OPEN - Selected X/Y SPDT roller limit switches](#elog-20260814164500)
- [2026-08-15 09:00:00 -0500 - HARDWARE/PARTIAL - Recorded TB6600 factory switch state](#elog-20260815090000)
- [2026-08-19 14:32:03 -0500 - HARDWARE/PARTIAL - Confirmed 17HS15 coil pairs and recorded Y cable exception](#elog-20260819143203)
- [2026-08-19 15:00:00 -0500 - HARDWARE/CORRECTED - Corrected B0FQ5GBNZ1 TB6600 DIP mapping](#elog-20260819150000)
- [2026-08-20 15:41:52 -0500 - HARDWARE/PARTIAL - Verified main-supply no-load path through HD064RT](#elog-20260820154152)
- [2026-08-22 - HARDWARE/PARTIAL - Verified X/Y limit live-input reporting](#elog-20260822-verified-x-y-limit-live-input-reporting)
- [2026-09-04 15:22:39 -0500 - MIXED/OPEN - Moved pen/TMAG XY offset ownership to P100](#elog-20260904152239)

### Decisions and architecture
- [2026-06-07 11:57:39 -0500 - SUCCESS - Made continuous maintainability a repository requirement](#elog-20260607115739)
- [2026-06-05 09:04:15 -0500 - SUCCESS - Chose RP23CNC and grblHAL](#elog-20260605090415)
- [Before 2026-06-05 - Time not recorded - MIXED/OPEN - Hold-steady theta grid tradeoff](#elog-20260605-hold-steady-theta-grid-tradeoff)

### Documentation and project organization
- [2026-09-05 - DOCUMENTATION/SUCCESS - Consolidated current documentation](#elog-20260905-consolidated-current-documentation)
- [2026-08-06 13:42:00 -0500 - MIXED/OPEN - Recovered KiCad 10 routing into a KiCad 9 review board](#elog-20260806134200)
- [2026-08-06 13:37:00 -0500 - MIXED/OPEN - Added KiCad 9-native perfboard schematic](#elog-20260806133700)
- [2026-08-06 13:30:00 -0500 - MIXED/OPEN - Selected six-position perfboard screw terminals](#elog-20260806133000)
- [2026-08-06 13:00:00 -0500 - MIXED/OPEN - Released all-through-hole perfboard build map](#elog-20260806130000)
- [2026-08-06 12:30:00 -0500 - MIXED/OPEN - Corrected PC817 active-low contract and PCB review file](#elog-20260806123000)
- [2026-08-06 11:54:00 -0500 - MIXED/OPEN - Created PC817C perfboard KiCad schematic](#elog-20260806115400)
- [2026-08-06 10:26:41 -0500 - MIXED/OPEN - Proposed compact three-channel PC817C interface module](#elog-20260806102641)
- [2026-08-03 08:20:00 -0500 - MIXED/OPEN - Added B07WFGTNQC optocoupler to schematic](#elog-20260803082000)
- [2026-08-03 07:15:56 -0500 - MIXED/OPEN - Added power-distribution document and schematic](#elog-20260803071556)
- [2026-08-03 06:14:31 -0500 - MIXED/OPEN - Added RP23CNC interface schematic](#elog-20260803061431)
- [2026-08-02 21:36:20 -0500 - MIXED/OPEN - Added Onshape API CAD workflow](#elog-20260802213620)
- [2026-08-02 17:26:26 -0500 - MIXED/OPEN - Selected shielded stepper cable](#elog-20260802172626)
- [2026-08-02 11:58:36 -0500 - MIXED/OPEN - Added local 5 V toolhead regulator](#elog-20260802115836)
- [2026-07-31 11:03:49 -0500 - SUCCESS - Added RP2350 toolhead prototype firmware](#elog-20260731110349)
- [2026-07-31 10:41:17 -0500 - MIXED/OPEN - Added toolhead wiring diagram](#elog-20260731104117)
- [2026-07-04 17:41:19 -0500 - SUCCESS - Added project management overview HTML](#elog-20260704174119)
- [2026-07-04 12:30:00 -0500 - MIXED/OPEN - Added electronics layout wiring HTML](#elog-20260704123000)
- [2026-07-04 12:00:00 -0500 - MIXED/OPEN - Planned magnetic homing calibration](#elog-20260704120000)
- [2026-06-15 09:57:11 -0500 - MIXED/OPEN - Created reference CAD for Tecmojo sliding shelf](#elog-20260615095711)
- [2026-06-09 13:03:34 -0500 - MIXED/OPEN - Planned RP23U5XBB Ethernet bring-up](#elog-20260609130334)
- [2026-06-07 12:21:44 -0500 - SUCCESS - Added single-file engineering-log topic navigation](#elog-20260607122144)
- [2026-06-07 12:02:21 -0500 - SUCCESS - Reduced documentation navigation and indexing friction](#elog-20260607120221)
- [2026-06-07 11:57:39 -0500 - SUCCESS - Made continuous maintainability a repository requirement](#elog-20260607115739)
- [2026-06-07 11:51:28 -0500 - SUCCESS - Added categorized change documentation and preview progress](#elog-20260607115128)
- [2026-06-06 21:09:16 -0500 - MIXED/OPEN - Identified exact purchased RP23CNC kit](#elog-20260606210916)
- [2026-06-06 18:58:24 -0500 - SUCCESS - Added roadmap completion checkboxes](#elog-20260606185824)
- [2026-06-06 18:54:01 -0500 - SUCCESS - Promoted RP23CNC upstream reference](#elog-20260606185401)
- [2026-06-06 18:45:28 -0500 - STRUGGLE - Misinterpreted requested log structure](#elog-20260606184528)
- [2026-06-06 18:41:06 -0500 - STRUGGLE - Separated struggles from chronology](#elog-20260606184106)
- [2026-06-06 18:37:31 -0500 - SUCCESS - Required failure details in log](#elog-20260606183731)
- [2026-06-06 18:34:25 -0500 - SUCCESS - Established rolling engineering chronology](#elog-20260606183425)
- [2026-06-06 17:38:43 -0500 - MIXED/OPEN - Documented received S-120-12 terminal layout](#elog-20260606173843)
- [2026-06-06 17:24:07 -0500 - STRUGGLE - Reseller power data was contaminated](#elog-20260606172407)
- [2026-06-06 15:55:07 -0500 - SUCCESS - Created authoritative wiring table](#elog-20260606155507)
- [2026-06-06 15:46:05 -0500 - SUCCESS - Organized hardware integration and expanded converter behavior](#elog-20260606154605)
- [2026-06-05 10:56:12 -0500 - SUCCESS - Updated sparse-infill handoff notes](#elog-20260605105612)
- [2026-06-05 08:28:30 -0500 - SUCCESS - Established project repository](#elog-20260605082830)
- [2026-08-06 - SUCCESS - Added viewable PC817 wiring diagram](#elog-20260806-added-viewable-pc817-wiring-diagram)
- [2026-08-06 - SUCCESS - Added annotated perfboard build map](#elog-20260806-added-annotated-perfboard-build-map)
- [2026-08-06 - SUCCESS - Added translucent interconnection overlay](#elog-20260806-added-translucent-interconnection-overlay)
- [2026-08-08 - SUCCESS - Added no-overlap PC817 schematic](#elog-20260808-added-no-overlap-pc817-schematic)
- [2026-08-14 - SUCCESS - Required complete records for every E-series test](#elog-20260814-required-complete-records-for-every-e-series-test)
- [2026-08-22 - RP23CNC-SOFTWARE/CORRECTED - Corrected RP2350 toolhead ownership](#elog-20260822-corrected-rp2350-toolhead-ownership)
- [2026-08-27 - SUCCESS - Adjusted presentation slide deck and added power schematic](#elog-20260827-adjusted-presentation-slide-deck-and-added-power-schematic)
- [2026-08-28 08:37:05 -0500 - SUCCESS - Established sequential agent execution policy](#elog-20260828083705)
- [2026-09-02 08:05:50 -05:00 - SUCCESS - Added current system data-flow chart](#elog-20260902080550)
- [2026-09-02 08:17:43 -05:00 - SUCCESS - Corrected mobile data-flow layout](#elog-20260902081743)
- [2026-09-02 08:24:06 -05:00 - SUCCESS - Made data-flow visual a controlled record](#elog-20260902082406)
- [2026-09-02 - SUCCESS - Recorded intended P100 data movement](#elog-20260902-recorded-intended-p100-data-movement)
- [2026-09-02 - SUCCESS - Added interactive P100 data-movement map](#elog-20260902-added-interactive-p100-data-movement-map)
- [2026-09-03 - IMPLEMENTED - Added mobile wiring-table view](#elog-20260903-added-mobile-wiring-table-view)
<!-- END GENERATED TOPIC INDEX -->

## Entry format

```markdown
### 🟩 YYYY-MM-DD HH:MM:SS -0500 - SUCCESS - Short title

- Status: success | struggle | mixed/open
- Category: software | firmware | hardware | wiring | test | decision | documentation
- Summary:
- Reason:
- Struggle/failure:
- Evidence:
- Files/commit:
- Result:
- Retry conditions:
- Next action:
```

Add new entries at the top of the log below this line.

---

<a id="elog-20260911-p100-q5-executed-hidden-system-homing"></a>
### 🟥 2026-09-11 - Time not recorded - RP23CNC-SOFTWARE/HARDWARE - P100 Q5 executed hidden system homing

- Status: resolved and hardware-verified.
- Category: rp23cnc-software, hardware, P100, P111, Q5, homing, grblHAL,
  safety.
- Evidence: the retained Q5 trace showed three `Home` cycles after the Q5
  command and before its first raster move. P100 had exactly three literal
  `$H` lines, even though each was within a false O-word branch for Q5. Q5
  then completed the raster at `MPos:-232.313,-218.313`, where a magnet placed
  beneath the toolhead appeared centered under the TMAG chip.
- Root cause: `$H` is a grblHAL system command rather than normal G-code; it
  was processed while P100 was streamed, outside the intended O-word branch
  control.
- Correction: P100 now contains no `$H`; P111 owns exactly one unconditional
  physical X/Y home. The installed P111 run produced one successful home at
  `MPos:-10.000,-436.000` with `H:1,3`.
- Correction regression: the first corrected P100 stopped before any motion
  with `error:71`, caused by a parenthesized explanatory comment split across
  two physical lines. It is now one line; static validation also rejects
  multiline parenthesized comments.
- Verification: corrected Q5 completed with no subsequent `Home` state and
  stopped at `MPos:-232.013,-218.775`; a magnet beneath that TMAG endpoint
  was visually centered under the chip.
- Next action: retain P111 as the required one-time home step after controller
  restart before future Q5 surveys.

<a id="elog-20260911-add-p112-outer-index-survey"></a>
### 🟨 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Add P112 outer-index survey

- Status: implementation and A-drive preflight complete; installed survey pending.
- Category: rp23cnc-software, hardware, P112, A-axis, index-magnet, M-09,
  safety.
- Evidence: after reinstalling the A-axis fuse, `G1 A10 F120` then
  `G1 A-10 F120` returned controller MPos A to `0.000`; the physical bed mark
  also returned exactly. P100 Q5 had already placed TMAG at the verified center
  without a hidden home cycle.
- Implementation: P112 requires fresh P111 then Q5. The measured +X radius
  would target X `-8.224`, 1.776 mm beyond the X `-10` home pull-off bound, so
  it moves to G53 X `-10.5` (about 2.2 mm inboard) on the same radial line,
  records two outer-index A footprints, and trims backward from the second exit
  to its second-pass center. Searches run at `10000` motor degrees/min (2.31
  bed RPM), bounding their 9,000-degree allowance to 54 seconds. It releases
  Aux0 and makes no G54 write.
- Safety boundary: Q4 and Q0 remain locked. P112 may travel slightly more than
  two bed revolutions because its first index entry begins at an unknown phase;
  it no longer adds a third revolution during final positioning.
- Next action: install P112, verify its SD listing, then execute P111, Q5, and
  P112 in that exact order without intervening X/Y/A motion.

<a id="elog-20260911-measured-p112-outer-index-spacing"></a>
### 🟨 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/MIXED - Measured P112 outer-index spacing

- Status: the installed survey captured both intended outer-index footprints but
  its provisional spacing gate rejected an otherwise repeatable measurement.
- Category: rp23cnc-software, hardware, P112, A-axis, index-magnet, M-09,
  safety.
- Evidence: captures were `11234.037..11340.462` and
  `15566.192..15671.942` A motor degrees. The corresponding widths were
  106.425 and 105.750 degrees; centers were 11287.250 and 15619.067, giving
  4331.818 degrees per bed revolution. This is 11.818 degrees above nominal
  4320 and agrees with the preceding survey evidence to within 0.45 degrees.
- Decision: raise only P112's survey acceptance gate from `4320 +/- 10` to
  `4320 +/- 15` motor degrees. The gate remains bounded; P112 still makes no
  G54 write, and Q4/Q0 remain locked.
- Next action: copy the updated P112 to SD, verify its listing, and rerun the
  P111 -> Q5 -> P112 sequence without any intervening axis motion.

<a id="elog-20260911-retune-p100-q5-raster-density"></a>
### 🟨 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Retune P100 Q5 raster density

- Status: Q5 source now requests 5 mm rows at F2000; installed physical rate
  verification remains open.
- Category: rp23cnc-software, hardware, P100, Q5, raster, scan-feed, safety.
- Decision: halve row pitch from 10 to 5 mm and double requested G38 feed from
  1000 to 2000 mm/min. A 100 mm raster consequently has 21 rather than 11
  rows; each crossing is half as long, keeping estimated total crossing time
  comparable while increasing magnetic sampling density.
- Boundary: installed X/Y maximum rates remain `$110/$111=1500` mm/min. No
  controller setting was raised without a new loaded-rate test, so the 2000
  mm/min request may be capped by grblHAL.
- Next action: copy P100 to SD, verify its file listing, then run a supervised
  Q5 survey and inspect its status feed before using it as P112's prerequisite.

<a id="elog-20260911-complete-non-registering-p112-survey"></a>
### 🟩 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Complete non-registering P112 survey

- Status: M-09 survey capture, final trim, and physical-center verification
  passed; registration remains separately locked.
- Category: rp23cnc-software, hardware, P112, A-axis, index-magnet, M-09,
  safety.
- Evidence: the second footprint captured `A8557.209..8662.959`; P112 reported
  its completion message and trimmed to its midpoint at
  `MPos:-10.500,-218.363,A8610.084`. The final status was `Idle`, `FS:0`, and
  `Pn:ZA`; no error, alarm, or G54 write occurred. The operator confirmed the
  physical index magnet centered beneath the stopped TMAG chip.
- Boundary: P112 remains survey-only. Q4 and Q0 remain locked until the
  registration semantics are separately reviewed.

<a id="elog-20260911-register-verified-index-as-g54-a0"></a>
### 🟩 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Register verified index as G54 A0

- Status: the physical index is now the active G54 A0 reference; automatic
  registration remains locked.
- Category: rp23cnc-software, hardware, G54, A-axis, P112, index-magnet,
  coordinate-system, safety.
- Evidence: while stationary at P112's visually verified index center, the
  operator issued `G10 L20 P1 A0`. The controller returned `ok` without motion;
  status then showed WCO A `17281.142`, and `$#` reported
  `[G54:-232.900,-191.200,0.000,17281.142]`.
- Boundary: this replaces the prior temporary A0 with a magnetic reference, but
  G54 X/Y remains temporary. Do not run Q4/Q0; re-run P111 then Q5 to establish
  the current TMAG center before setting pen-corrected XY zero.

<a id="elog-20260911-complete-manual-magnetic-g54-registration"></a>
### 🟩 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Complete manual magnetic G54 registration

- Status: the active G54 now has physically verified pen-center XY and
  outer-index A references; automated registration remains locked.
- Category: rp23cnc-software, hardware, G54, P100, Q5, P112, TMAG,
  center-magnet, index-magnet, coordinate-system, safety.
- Evidence: a final successful Q5 returned TMAG to
  `MPos:-232.125,-218.325,A17281.142`. While stationary, `G10 L20 P1 X0
  Y-29.4892` produced `$#` report
  `[G54:-232.126,-188.835,0.000,17281.142]`. `G54 G0 X0 Y0` then completed
  without alarm and the operator confirmed the pen tip perfectly centered on
  the center magnet.
- Boundary: this manual sequence proves the resulting coordinate frame, not
  the stale P100 Q0/Q3/Q4 implementation. Do not unlock those modes. The
  future automated path must use P111 → Q5 → P112 before applying the two
  verified G54 writes and parking at X0/Y0.

<a id="elog-20260911-enable-verified-p100-q0-registration"></a>
### 🟨 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Enable verified P100 Q0 registration

- Status: Q0 source now implements the measured full registration sequence;
  its first physical combined run remains supervised verification.
- Category: firmware, hardware, P100, P111, Q5, P112, G54, A-axis, TMAG,
  magnetic-registration, safety.
- Decision: ioSender must issue `G65 P111` then `G65 P100 Q0`. P100 contains
  no `$H`; Q3/Q4 remain early-motion locks.
- Implementation: Q0 holds the existing G54 until its Q5 center raster and
  inboard X-10.5 two-pass A survey pass. It uses the P112 10,000
  motor-degree/min search, 4320 +/- 15 spacing gate, and second observed
  center. It then writes A0, returns to center, writes X0/Y-29.4892, and parks
  at X0/Y0/A0.
- Verification: `python tools\validate_homing_macro.py` passes the new static
  order, geometry, lock, and coordinate-write checks.
- Next action: copy P100 to SD and perform one supervised P111 then Q0 run;
  inspect completion, `$#`, pen-at-center, and index reference before treating
  the ioSender routine as production-ready.

<a id="elog-20260911-complete-first-automated-p100-q0-registration"></a>
### 🟩 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Complete first automated P100 Q0 registration

- Status: the P111 then Q0 two-command registration routine passed its first
  complete supervised hardware run.
- Category: firmware, hardware, P100, P111, Q0, G54, center-magnet,
  index-magnet, coordinate-system, safety.
- Evidence: Q0 printed `center registered so G54 X0 Y0 is pen-at-center` and
  `HOME + REGISTER complete`, then completed its final 1500 mm/min park with
  no alarm. Final MPos was `-232.800,-190.025,A8661.609`; WCO was
  `-232.801,-190.025,A8661.497`. The 0.112 A motor-degree display delta is
  half the 0.225-degree controller step resolution. The operator visually
  confirmed the pen tip perfectly centered on the physical center magnet.
- Correction: the first run used F30 for the long index-to-center return.
  P100 now retains F30 only for the final 2 mm centroid approach and uses
  1500 mm/min for that long return.

<a id="elog-20260911-verify-p100-q0-fast-center-return"></a>
### 🟩 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verify P100 Q0 fast center return

- Status: the corrected long return was verified at the installed 1500 mm/min
  X/Y travel ceiling.
- Category: firmware, hardware, P100, Q0, feed-rate, G54, TMAG, safety.
- Evidence: the second Q0 run returned from the outer index at `FS:1500`,
  registered the center, and parked without alarm at
  `MPos:-232.800,-190.063,A8664.309`, WCO
  `-232.799,-190.058,A8664.197`. The operator reported that the complete run
  looked good.
- Boundary: raster `F2000` remains capped by `$110=1500`; do not claim a
  faster achieved crossing rate without a separate supervised loaded-rate test.

<a id="elog-20260911-verify-p113-one-command-registration-wrapper"></a>
### 🟩 2026-09-11 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verify P113 one-command registration wrapper

- Status: P113 is the verified normal HOME + REGISTER command.
- Category: firmware, hardware, P113, P114, P100, P111, G54, nested-macro,
  safety.
- Evidence: motor-inert `G65 P114` printed both P101 and P114 PASS messages,
  proving the controller returns correctly from a nested filesystem macro.
  `G65 P113` then printed P100 center-registration, P100 completion, and P113
  wrapper-complete messages, parked at `MPos:-232.738,-190.013,A8666.785`, and
  the operator visually confirmed the pen tip perfectly centered.

<a id="elog-20260911143000"></a>
### 🟨 2026-09-11 14:30:00 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Isolated first Q5 G38 raster row

- Status: P110 passed; full Q5 raster-loop behavior remains open.
- Category: rp23cnc-software, hardware, P100, P110, Q5, G38, probe, raster,
  safety.
- Evidence: P109 passed the full Q5 sequence before G38. It reached the
  southwest scan corner and completed its readiness handshake without `Home`.
- Decision: P110 will execute only the expected-clear first row, G38.3 from
  G53 X `-280` to `-180` at Y `-266`, then release Aux0 and return.
- Verification: P110 traveled east from southwest `MPos:-280.000,-266.000`
  to southeast `MPos:-180.000,-266.000`, returned clear PRB status, printed
  completion, and never entered `Home`. This is the first Q5 raster row, not
  a homing move.
- Next action: distinguish the full Q5 serpentine raster from physical homing
  before deciding whether to resume Q5.

<a id="elog-20260911140000"></a>
### 🟨 2026-09-11 14:00:00 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Combined Q5 stages before raster

- Status: P109 passed; first G38 raster diagnostic remains open.
- Category: rp23cnc-software, hardware, P100, P107, P108, P109, Q5,
  handshake, raster, safety.
- Evidence: P107 passed the lone preposition, and P108 passed the lone
  handshake. Neither entered `Home` nor caused X/Y movement beyond P107's
  expected diagonal.
- Decision: P109 puts those two stages back in Q5's actual order, but returns
  before any G38 command. This is the minimum remaining combined-motion test.
- Verification: after fresh Q2, P109 reached `MPos:-280,-266`, completed the
  expected P assertion/release, printed completion, and never entered `Home`.
  The complete Q5 pre-raster sequence is therefore clear.
- Next action: isolate Q5's first G38 probe-raster command; do not rerun the
  full Q5 survey yet.

<a id="elog-20260911133000"></a>
### 🟨 2026-09-11 13:30:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Isolated Q5 readiness handshake

- Status: P108 handshake-only diagnostic passed; Q5 combined-stage behavior
  remains open.
- Category: rp23cnc-software, hardware, P100, P107, P108, Q5, handshake,
  limits, safety.
- Evidence: P107 passed its sole Q5 preposition move from
  `MPos:-10.000,-436.000` to `MPos:-280.000,-266.000` with no `Home` state.
  The reported extra limit approaches must occur later or outside that move.
- Decision: P108 mirrors Q5's Aux0/probe handshake while containing no
  axis-motion G-code and no `$H`. It leaves concise retained markers rather
  than a raster's high-volume status traffic.
- Verification: P108 stayed `Idle`, produced the expected `Pn:ZA -> Pn:ZAP
  -> Pn:ZA` readiness/release transition, printed completion, and did not
  command or cause axis motion. The standalone Aux0 sequence is not the
  source of the reported extra limit approaches.
- Next action: isolate the combined Q5 preposition-plus-handshake sequence
  before permitting any G38 raster command.

<a id="elog-20260911130000"></a>
### 🟨 2026-09-11 13:00:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/OPEN - Isolated unexpected Q5 limit approaches

- Status: P107 diagnostic passed; the later Q5 handshake path remains open.
- Category: rp23cnc-software, hardware, P100, P107, Q5, homing, limits,
  safety.
- Observation: after Q5, the operator observed three apparent X/Y limit-switch
  approaches. Source inspection confirms the Q5 path contains no `$H`, but the
  controller console's rolling buffer did not preserve the decisive early
  portion of the trace.
- Decision: do not repeat the full Q5 raster. Run P107 after Q2 instead; it
  performs only the known-safe Q5 preposition to G53 `X=-280`, `Y=-266` and
  emits concise start/completion markers.
- Evidence: `RPSW-20260911-007`;
  `docs/report/lab-notes/2026-09-11-p107-q5-preposition-diagnostic.md`.
- Verification: after fresh Q2, P107 moved continuously from
  `MPos:-10.000,-436.000` to `MPos:-280.000,-266.000`, with `Run` followed by
  `Idle` and no `Home` state or X/Y limit approach. Q5's preposition is not
  the cause of the reported extra limit approaches.
- Next action: isolate Q5's Aux0 readiness/handshake stage without raster
  motion before repeating Q5.

<a id="elog-20260911120000"></a>
### 🟩 2026-09-11 12:00:00 -0500 - RP23CNC-SOFTWARE/VERIFIED - P100 Q5 center-magnet centroid survey

- Status: bounded automatic survey passed on the installed machine; registration remains intentionally closed.
- Category: rp23cnc-software, hardware, P100, Q5, raster, centroid, safety.
- Result: Q5 shares P100's chord-validated G53 raster and approaches the
  calculated TMAG centroid, but returns before any `G10`, G54, or A operation.
  Q2 must run first; Q0/Q3/Q4 remain locked. The first controller Q5 command
  correctly found a missed early-mode gate and returned error 39 with no move;
  the gate correction is pending validation. The next attempt reached the safe
  G53 start corner and safely aborted on missing READY before a raster row;
  Q5 now uses Q1's forced-release baseline and a two-second READY wait. The
  next run detected a real entry at `MPos:-232.863,-236.000`; soft-limit
  protection then exposed a G54 `#5061` versus G53 coordinate mix. The source
  now converts probe positions with `+ #5221` before relative scan moves.
- Evidence: `docs/report/lab-notes/2026-09-11-p100-q5-centroid-survey-plan.md`;
  `RPSW-20260911-006`.
- Verification: after `G65 P100 Q2`, `G65 P100 Q5` completed the full raster
  and queued its final approach. The controller reached `Idle` at
  `MPos:-232.325,-217.950,0.000,0.000`; a magnet placed under the final TMAG
  position appeared centered. The Q5 trace contains no `$H`; only Q2 homed.
- Next action: preserve this result as survey evidence only. Do not continue
  to G54 or A registration until the separate Q3/Q4 authorization and design
  review are complete.

<a id="elog-20260911113000"></a>
### 🟨 2026-09-11 11:30:00 -0500 - RP23CNC-SOFTWARE/IMPLEMENTED - Added P106 manual magnetic survey

- Status: source-only no-motion P106 diagnostic added; controller execution is
  pending.
- Category: rp23cnc-software, hardware, P100, Q3, P106, magnetic survey,
  safety.
- Result: P106 performs baseline/release/re-arm, enters SCAN_ACTIVE for 180
  seconds, then releases Aux0. It commands no axis motion. It distinguishes
  the Q3 magnetic state from P105's READY_ACK by mapping P blank to clear and
  P red to detected while the operator manually jogs.
- Evidence: `docs/report/lab-notes/2026-09-11-p106-manual-magnetic-survey-plan.md`;
  `RPSW-20260911-005`.
- Next action: copy P106 to the controller and validate clear-corner and
  center-detection transitions before considering Q3 motion.

<a id="elog-20260911110000"></a>
### 🟨 2026-09-11 11:00:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Recorded P100 Q3 candidate scan parameters

- Status: candidate offset, pitch, and feed are recorded and statically
  checked; Q3 remains locked.
- Category: rp23cnc-software, hardware, P100, Q3, scan feed, tool offset,
  safety.
- Result: first-pass Q3 values are 10.000 mm pitch, 1000.000 mm/min feed, and
  `pen - TMAG = (0.000, -29.4892)` mm. The latter converts the operator's
  1.160992 in direct-south measurement to negative machine Y. The validator
  enforces these candidate constants and confirms the offset-valid gate stays
  zero.
- Evidence: `docs/report/lab-notes/2026-09-11-p100-q3-candidate-parameters.md`;
  `RPSW-20260911-004`.
- Next action: make an inspectable first-pass raster plan, complete a
  no-motion magnetic corner-baseline check, then reconsider the Q3 lock.

<a id="elog-20260911103000"></a>
### 🟨 2026-09-11 10:30:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/IMPLEMENTED - Recorded P100 Q3 candidate G53 rectangle

- Status: the candidate scan area is stored and statically bounded; Q3 remains
  locked and no automatic raster motion has been authorized.
- Category: rp23cnc-software, hardware, P100, Q3, scan bounds, G53, safety.
- Result: four jogged G54 corners formed a 100 × 100 mm square. Readback of
  `G54:-232.900,-191.200` converted it to G53 X `-280..-180`, Y
  `-266..-166`, within the proven X `-455..0`, Y `-446..0` envelope. P100's
  validator now enforces this ordered, 100 mm candidate rectangle and a 20 mm
  endpoint clearance.
- Evidence: `docs/report/lab-notes/2026-09-11-p100-q3-candidate-rectangle.md`;
  `RPSW-20260911-003`.
- Next action: make a non-motion, inspectable first-pass raster plan and select
  row pitch/feed before considering a Q3 unlock.

<a id="elog-20260911100000"></a>
### 🟩 2026-09-11 10:00:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Verified isolated P100 Q2 X/Y home stage

- Status: direct installed X/Y `$H` and SD-resident `G65 P100 Q2` passed.
- Category: rp23cnc-software, hardware, P100, homing, safety.
- Result: each X/Y home input asserted only at its own physical switch. With
  X/Y motor fuses installed and Z/A excluded, `$H` completed without an alarm,
  reported `H:1,3`, and returned `Idle` at
  `MPos:-10.000,-436.000,0.000,0.000`. The SD-resident Q2 call then entered
  `Home`, reported `H:1,3`, printed `P100 Q2 X/Y homing complete`, and returned
  `ok`. P100's Q2 early branch runs `M5`, waits three seconds, runs `$H`,
  prints completion, and returns before all magnetic paths. Q0/Q3/Q4 remain
  error-39 locked.
- Evidence: `docs/report/lab-notes/2026-09-11-p100-q2-direct-xy-home.md`;
  `RPSW-20260911-002`.
- Next action: define and validate the bounded machine-coordinate rectangle
  required for Q3; do not run Q0/Q3/Q4.

<a id="elog-20260910133000"></a>
### 🟩 2026-09-10 13:30:00 -0500 - RP23CNC-SOFTWARE/VERIFIED - Corrected P100 installed Aux0 polarity

- Status: macro and static validator now match the measured active-low U2/GP28
  hardware; filesystem Q1 execution remains open.
- Category: firmware, rp23cnc-software, P100, macro, Aux0, GP28, safety.
- Result: P100 now uses `M65` -> `M64` -> `M65` for readiness, release, and
  scan entry; every abort and final cleanup uses `M64`. The validator checks
  that exact normal path, two assertions only, and a final release.
- Struggle: the historical macro assumed the opposite polarity. The first
  validator check also counted an error-branch cleanup as normal flow; it was
  refined before acceptance.
- Evidence: real-hardware `RPSW-20260910-002`; `RPSW-20260910-003`;
  `python tools\validate_homing_macro.py`.
- Next action: transfer the corrected macro and test Q1 only with all TB6600
  branch fuses still removed.

<a id="elog-20260910125500"></a>
### 🟩 2026-09-10 12:55:00 -0500 - RP23CNC-SOFTWARE/HARDWARE/VERIFIED - Passed real-magnet PRB/G38 GP27/U3 path

- Status: F-08 direct and actual-path PRB transition stages passed; macro and
  coordinate semantics remain open.
- Category: rp23cnc-software, hardware, P100, F-08, probe, G38, magnetic
  homing, safety.
- Result: after direct PRB checks, blue `A_HOME` moved from `LIMA SIG` to
  `PROBE SIG`. With `$6=1`, the motor-inert diagnostic's `READY_ACK`, release,
  and TMAG `detected=0 -> 1 -> 0` states matched ioSender P red/blank changes.
  Real-magnet A-axis entry and release returned `[PRB:...11.475:1]` and
  `[PRB:...13.275:1]` respectively.
- Struggle: one first probe attempt returned `:0` because the diagnostic had
  exceeded its five-minute scan timeout and had intentionally faulted. A safe
  disarm and fresh baseline resolved it; no actuator or physical axis moved.
- Boundary: TB6600 branch fuses remain out. The result does not prove macro
  execution, `#5064`, G53/G54/G10 semantics, normal-status timing, or Q3/Q4.
- Evidence: `docs/report/lab-notes/2026-09-10-e-18-motor-inert-p100-handshake.md`;
  `RPSW-20260910-002`.
- Next action: archive/transfer `P100.macro` and complete its Q1, parameter,
  abort, and coordinate-semantics checks without enabling magnetic motion.

<a id="elog-20260910111518"></a>
### 🟨 2026-09-10 11:15:18 -0500 - RP23CNC-SOFTWARE/HARDWARE/PARTIAL - Passed motor-inert P100 handshake and local magnetic state

- Status: installed Aux0/U2/GP28 and local TMAG state passed; controller-visible
  LIMA interpretation and all PRB/G38 work remain open.
- Category: rp23cnc-software, hardware, P100, E-18, F-08, magnetic homing,
  safety.
- Result: the owner connected the blue `A_HOME` conductor to `LIMA SIG` and
  used the motor-inert diagnostic. J1.4 measured 9.33 V released and 0.15 mV
  asserted relative to `CTRL_GND`; COM8 recorded `DISARMED → READY_ACK →
  WAIT_REARM → SCAN_ACTIVE → DISARMED`. In scan state the installed TMAG
  changed `detected=0 → 1 → 0` as the center magnet was brought near and away.
- Boundary: J1.6 sank to 0 V during `READY_ACK`, but ioSender did not expose a
  usable LIMA state or released-level result. This does not prove controller
  input interpretation, PRB/G38 behavior, or authorize P100 motion/production
  firmware.
- Evidence: `docs/report/lab-notes/2026-09-10-e-18-motor-inert-p100-handshake.md`;
  `RPSW-20260910-001`.
- Next action: perform F-08's direct motorless PRB/G38 stage, then test the
  GP27/U3 return through a controller-visible probe input before reterminating
  the existing wire.

<a id="elog-20260909194038"></a>
### 🟩 2026-09-09 19:40:38 -0500 - RP23CNC-SOFTWARE/SUCCESS - Added motor-inert P100 handshake diagnostic

- Status: source and staged-test instructions are ready; no controller or
  toolhead firmware was flashed and F-08/E-18 remain open.
- Category: rp23cnc-software, hardware, P100, F-08, E-18, magnetic homing,
  safety.
- Problem: the integrated toolhead firmware correctly refuses P100 magnetic
  readiness until it has proven the actuator's safe-lift state. That prevents
  the real GP28/GP27 path from being tested while replacement N20 selection and
  actuator characterization are on hold.
- Result: added `p100_handshake_test.ino`, which initializes only the TMAG5273,
  GP28 arm input, GP27 return, and service UART. It publishes the same delayed
  readiness ACK, ACK release, and debounced magnetic state that P100 expects,
  while leaving all DRV8833, M3/M5, HX711, and LIFT_HOME pins untouched.
- Boundary: this is controller/probe protocol evidence only. It cannot prove a
  safe lift or authorize P100 Q3/Q4 center/A motion, production P100, or
  drawing. The integrated toolhead firmware must be restored before those
  stages.
- Verification: `python tools/validate_homing_macro.py` passed for the
  unchanged production macro. Hardware flash, candidate build, F-08, and E-18
  are intentionally pending.
- Evidence: `RPSW-20260909-002`.
- Next action: run F-08 direct PRB first, then the isolated GP27/U3 path using
  the diagnostic; retain `LIMA` until both stages pass.

<a id="elog-20260909-documented-toolhead-pen-mount-mechanics"></a>
### 🟩 2026-09-09 - HARDWARE/SUCCESS - Documented toolhead pen-mount mechanics

- Status: physical model clarified; force-rate characterization remains open.
- Category: hardware, toolhead, pen-mount, spring, mechanics, testing.
- Result: the outer spring housing is fixed, while the pen housing slides
  upward under paper reaction and compresses the spring. Lead-screw/nut gap
  and GP2 LIFT_HOME are actuator-position references, not spring-force data.
- Evidence: project-owner side-view inspection with and without upward pen
  force; `TOOLHEAD_MECHANICS.md`.
- Next action: install and requalify the selected replacement N20, then resume
  guarded scale-force characterization using the documented force path.

<a id="elog-20260909-passed-guarded-lift-home-repeatability"></a>
### 🟨 2026-09-09 - HARDWARE/PARTIAL - Passed guarded LIFT_HOME repeatability

- Status: ten bounded powered cycles passed the observed GP2 switch-polarity
  and repeatability portion of T-01G; automatic retract control remains gated.
- Category: hardware, rp23cnc-software, toolhead, lift-home, t-01g, safety.
- Result: with 6.0 V and a 0.20 A supply limit, the carriage released GP2
  after six 20 ms down pulses and first asserted it after nine 20 ms
  up/retract pulses in all ten cycles. Three stationary pressed reads remained
  asserted, and every pulse ended with the DRV8833 asleep.
- Correction: the 7.23 mm assertion and 7.97 mm release measurements span the
  lead screw in its heat-set nut, not spring seats; their 0.74 mm difference is
  a lead-screw/nut position window. Free-spring solid height is 3.75 mm.
  Compression occurs only under upward pen/paper force, so solid height is a
  contact-force bound, not a retract-travel bound.
- Boundary: actual spring-seat lengths, true backstop margin, released-state
  stability on every cycle, and missing-trigger timeout/fault behavior were
  not measured. GP2 remains telemetry-only.
- Evidence: `HW-20260909-001`; `RPSW-20260909-001`;
  `2026-09-09-t-01g-guarded-retract-cycles.md`.
- Next action: measure the T-01A spring/LIFT geometry and switch-to-backstop
  margin before designing any GP2-controlled retract action.

<a id="elog-20260908-rechecked-installed-tmag5273-identity-and-stability"></a>
### 🟩 2026-09-08 - HARDWARE/VERIFIED - Rechecked installed TMAG5273 identity and stability

- Status: fully wired toolhead I2C identity, far-field vector, and stationary
  stability are verified.
- Category: hardware, rp23cnc-software, toolhead, tmag5273, i2c, e-09.
- Evidence: motor-safe E-09 over the verified COM8 service UART initialized
  the TMAG5273 at `0x22` and reported `[0.08,0.08,0.27] mT`, magnitude
  `0.29 mT`, and `28.9 C`; its `r` command then returned 20 samples with
  0.32 mT mean and 0.29 mT peak-to-peak span.
- Result: the current installed I2C path and its far-field stability are live.
  The 0.29 mT span agrees with prior evidence and is well below the preliminary
  3.5 mT threshold. This does not itself explain the integrated `mag=FAULT`
  initialization path.
- Next action: run the motor-safe HX711 E-08 check through the same service
  interface.

<a id="elog-20260908-passed-integrated-lift-home-transition-check"></a>
### 🟩 2026-09-08 - HARDWARE/VERIFIED - Passed integrated LIFT_HOME transition check

- Status: T-01G input/UART evidence is complete; powered retract behavior is
  not enabled or verified.
- Category: hardware, rp23cnc-software, toolhead, lift-home, uart, t-01g.
- Evidence: recurring integrated telemetry changed from `lift_home=0` released
  to `lift_home=1` while manually pressing the installed switch and returned to
  `0` on release.
- Result: the installed COM/NO contact, GP2 input pull-up, active-low polarity,
  integrated pressure-controller readout, UART1 telemetry, adapter, and monitor
  function together end-to-end. The persistent actuator-direction fault kept
  the DRV8833/motor disabled throughout the check.
- Next action: do not alter commissioning gates yet; prepare the separately
  bounded, slow, backstop-aware powered T-01G retract procedure.

<a id="elog-20260908-verified-integrated-service-uart-telemetry"></a>
### 🟩 2026-09-08 - RP23CNC-SOFTWARE/VERIFIED - Verified integrated service-UART telemetry

- Status: GP20 UART1 telemetry is verified in the integrated dual-core sketch;
  powered T-01G retract-cycle testing remains open.
- Category: rp23cnc-software, hardware, toolhead, uart, telemetry, t-01g.
- Evidence: after flashing the corrected integrated sketch, FTDI COM8 at
  115200 reported `Theta toolhead service UART ready` and recurring complete
  telemetry records.
- Result: `pressure=FAULT` with `T-01 actuator direction is not commissioned`
  confirms the intended motor commissioning lock, not a runtime fault caused by
  the UART repair. `lift_home=0` confirms the released input is visible in the
  integrated record.
- Limitation: `mag=FAULT`/zero samples and HX711 zero readings are distinct
  sensor bring-up work; this observation does not validate them or powered
  retract behavior.
- Next action: press/release LIFT_HOME while observing the integrated record to
  confirm its live 0→1→0 transitions, then keep motor motion disabled pending
  the separate guarded T-01G plan.

<a id="elog-20260908-corrected-integrated-service-uart-telemetry-suppression"></a>
### 🟥 2026-09-08 - RP23CNC-SOFTWARE/STRUGGLE - Corrected integrated service-UART telemetry suppression

- Status: source correction compiled; installed integrated-UART confirmation is
  pending.
- Category: rp23cnc-software, hardware, toolhead, uart, diagnostics, t-01g.
- Evidence: the motor-safe T-01G sketch produced clean repeated output through
  the same GP20/GP21/FTDI/COM8 path, while the integrated sketch did not.
- Cause: after the earlier `Serial2`/UART1 correction, integrated telemetry
  still required the full approximately 400-byte formatted line to fit in
  `Serial2.availableForWrite()` before writing. A UART FIFO can be smaller than
  the record, making that predicate permanently false and silently suppressing
  telemetry.
- Result: the integrated sketch now writes the completed record directly and
  emits a service-UART-ready line before pressure and magnetic initialization.
  The motor remains commissioning-locked; no motor behavior changed.
- Verification: integrated Arduino CLI compile and `git diff --check` passed.
- Next action: upload the integrated sketch through USB-C/UF2, power from the
  established external 5 V service supply, and confirm the ready line and
  recurring telemetry at FTDI COM8/115200 before any powered T-01G cycle.

<a id="elog-20260908-passed-unpowered-lift-home-input-uart-check"></a>
### 🟩 2026-09-08 - HARDWARE/VERIFIED - Passed unpowered LIFT_HOME input/UART check

- Status: GP2 switch input and service UART are verified without motor output;
  the powered T-01G retract-cycle gate remains open.
- Category: hardware, rp23cnc-software, toolhead, lift-home, uart, t-01g.
- Evidence: at 115200 baud on FTDI COM8, the motor-safe UART1 diagnostic
  repeatedly reported `lift_home=0` released and `lift_home=1` pressed, then
  returned to `0` on release.
- Result: the normally-open contact, GP2 active-low pull-up, GP20 UART1 TX,
  local ground, adapter, and monitor are verified. This is not motor control.
- Next action: restore the integrated sketch and run ten guarded slow retract
  cycles before relying on LIFT_HOME for retract control.

<a id="elog-20260908-isolated-lift-home-uart-check"></a>
### 🟨 2026-09-08 - RP23CNC-SOFTWARE/DIAGNOSTIC - Isolated LIFT_HOME UART check

- Status: diagnostic sketch compiled; installed output test pending.
- Category: rp23cnc-software, hardware, toolhead, lift-home, uart, t-01g.
- Evidence: the integrated firmware's first service-UART observation was
  unreadable/absent despite successful UF2 upload and apparent power. Core
  inspection showed it used Arduino-Pico `Serial1` (UART0), while GP20/GP21
  are UART1-only pins.
- Result: the 115200-baud GP2/GP20-only sketch and integrated service path now
  use `Serial2` (UART1), output the switch state every 500 ms, and initialize
  no motor-related pin in the diagnostic.
- Verification: `arduino-cli compile --fqbn rp2040:rp2040:sparkfun_promicrorp2350
  firmware\\pen_pressure\\t01g_lift_home_uart` passed.
- Next action: upload with motor power disabled; distinguish a clean fixed-line
  result from a UART wiring/adapter/configuration failure before using the
  integrated sketch again.

<a id="elog-20260908-installed-lift-home-switch-input"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - Installed LIFT_HOME switch input

- Status: physical dry-contact installation and input-only firmware support are
  complete; T-01G functional verification remains open.
- Category: hardware, rp23cnc-software, toolhead, lift-home, t-01g.
- Evidence: selected microswitch terminals were open released and continuous
  pressed, then connected to Pro Micro RP2350 `GP2` and adjacent `TOOL_GND`.
- Result: firmware configures GP2 as active-low `INPUT_PULLUP` and emits a
  `lift_home` field through native USB and GP20/GP21 service UART. It
  deliberately does not control the motor.
- Next action: flash the sketch with motor power disabled; verify released and
  pressed telemetry transitions, then run the documented guarded T-01G cycles.

<a id="elog-20260908-recorded-current-spring-housing-geometry"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - Recorded current spring housing geometry

- Status: T-01A geometry is partially measured; solid-height and safe-working
  envelope remain open.
- Category: hardware, toolhead, spring, t-01a, safety.
- Evidence: annotated photographs establish `L_free = 25.00 mm` outside the
  housing, `L_unloaded = 20.37 mm` between assembled spring seats, and lower
  housing endpoint = `1.95 mm`.
- Result: the housing applies 4.63 mm captured preload unloaded; the motor's
  assembled compression span is `20.37 - 1.95 = 18.42 mm`. The 1.95 mm value
  is not free-spring `L_solid` and is not a working endpoint.
- Next action: with power off, measure `L_lift`, `L_contact`, `L_min`, housing
  endpoint margin, and retract direction before any powered preload move;
  obtain free-spring solid height or specification before final force limits.

<a id="elog-20260908-passed-toolhead-power-path-gates"></a>
### 🟩 2026-09-08 - HARDWARE/VERIFIED - Passed toolhead power-path gates

- Status: E-14, E-14B, E-14C, and E-15A passed; E-15 loaded characterization remains open.
- Category: hardware, rp23cnc-software, toolhead, power, drv8833.
- Evidence: owner reported a constant 6.05 V D36V50F6 output and completion of
  the perfboard/DRV8833/J2 gates. The owner also confirmed the prior TMAG test
  passed the S7V8F5 5 V path gate.
- Result: the guarded toolhead power path is authorized for the next staged
  mechanical checks, but not force-control or loaded-regulator qualification.
- Next action: complete unpowered T-01A geometry/preload and T-01G LIFT-home
  checks, then guarded T-01 direction testing before loaded E-15 qualification.

<a id="elog-20260908-calibrated-preview-motion-time-estimate"></a>
### 🟩 2026-09-08 - SOFTWARE/SUCCESS - Calibrated preview motion-time estimate

- Status: implemented and unit-tested; further timing evidence remains desirable.
- Category: windows-software, hardware, rp23cnc-software, preview, timing, m-06.
- Summary: added a display-only Motion estimate scale of `0.467368`, derived
  from the pen-free M-06 `75.05 / 160.58` s observation. It scales only draw
  and rapid-motion duration, presents both calibrated and raw model time, and
  does not change G-code or feeds. Explicit pen dwells remain unscaled.
- Evidence: `python -m unittest discover -s software\tests -v` passed 20 tests;
  the added regression maps 160.58 model seconds to 75.05 calibrated seconds.
- Next action: collect a comparable timing repeat or per-radius times before
  revising the factor further.

<a id="elog-20260908-measured-m-06-preview-time-gap"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - Measured M-06 preview-time gap

- Status: one total timing observation captured; estimator calibration remains open.
- Category: hardware, rp23cnc-software, windows-software, motion, m-06, timing.
- Evidence: owner recorded 1:15.05 (75.05 s) actual bed movement for the
  successful pen-free radius sweep; converter preview was 2:40.58 (160.58 s).
- Result: preview exceeded the observed movement interval by 85.53 s, about
  2.14×. No motion or return-to-reference problem was reported.
- Next action: repeat the measurement with the same start/stop scope or record
  inner/middle/outer segment times before modifying preview estimation.

<a id="elog-20260908-m-06-radius-sweep-return-passed"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - M-06 radius-sweep return passed

- Status: geometry/repeatability observation passed; per-radius timing remains open.
- Category: hardware, rp23cnc-software, windows-software, motion, m-06.
- Evidence: owner report that the pen-free converter-generated inner, middle,
  and outer-radius sweep completed perfectly. After it reached `IDLE`, the
  explicit `G90` / `G54` / `G0 X0 Y0 A0` return landed all axes exactly on
  their existing reference marks.
- Result: no lost-step or return-to-reference symptom was reported for the
  controlled radius sweep. Elapsed-time measurements were not captured.
- Next action: repeat or supplement this run with inner/middle/outer elapsed
  times and compare them with the converter preview estimate.

<a id="elog-20260908-passed-e-19-controller-signal-e-stop"></a>
### 🟩 2026-09-08 - HARDWARE/VERIFIED - Passed E-19 controller-signal E-stop

- Status: E-19 passed; controller-signal E-stop is verified.
- Category: hardware, rp23cnc-software, wiring, estop, safety.
- Evidence: with all power removed, the owner meter-tested SW1 NC-A `1`–`2`:
  continuous/beeping released and open/silent pressed. Earlier ioSender
  evidence recorded `$14=6`, press-to-`ALARM:10`, and twist-release → Reset
  → Unlock back to `IDLE` without reported motion.
- Result: SW1 NC-A across RP23CNC `ESTOP SIG`/`GND` correctly provides the
  documented Halt/E-stop and deliberate recovery behavior. NC-B remains
  individually insulated. This does not remove motor/tool 12 V.
- Next action: retain the main power switch as the deliberate power-isolation
  control; include SW1 in normal preflight and any future integrated test.

<a id="elog-20260908-e-stop-recovery-cycle-passed"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - E-stop recovery cycle passed

- Status: live functional E-stop cycle passed; unpowered continuity check open.
- Category: hardware, rp23cnc-software, wiring, estop, safety.
- Evidence: after the documented `ALARM:10` press response, the owner
  twist-released SW1, selected Reset, then Unlock. ioSender reported
  `MSG:Caution: Unlocked` and state `IDLE`; no motion was reported.
- Result: the E-stop requires deliberate recovery and does not automatically
  resume motion after release. The controller-signal-only boundary remains.
- Next action: with all power removed, meter NC-A terminal `1`–`2` for
  released-continuous/pressed-open and confirm NC-B isolation.

<a id="elog-20260908-e-stop-press-asserted-rp23cnc-halt"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - E-stop press asserted RP23CNC Halt

- Status: press-to-Halt passed; recovery and no-auto-restart checks remain open.
- Category: hardware, rp23cnc-software, wiring, estop, safety.
- Evidence: owner-supplied ioSender 2.0.47 screenshots. Controller was `IDLE`
  with `$14=6`; pressing SW1 asserted the E-stop indicator, produced
  `ALARM:10`, and displayed the emergency-stop clear/reset message.
- Result: NC-A-to-`ESTOP SIG`/`GND` correctly invokes the controller-signal
  E-stop. This is not an energy-isolation test.
- Next action: twist-release SW1, then verify Reset and Unlock return the
  controller to `IDLE` without any automatic motion.

<a id="elog-20260908-configured-nc-e-stop-inversion-in-iosender"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - Configured NC E-stop inversion in ioSender

- Status: `$14=6` observed; live E-19 press/release verification remains open.
- Category: hardware, rp23cnc-software, wiring, estop, safety.
- Evidence: ioSender 2.0.47 Settings: Grbl screenshot shows `Invert control
  inputs: 6`, with Feed hold and Cycle start selected and E-stop clear.
- Result: the recorded state matches the NC SW1 connection. No continuity,
  Halt indication, Reset/Unlock, or no-auto-restart observation has occurred.
- Next action: with no pen or job running, press SW1; capture Halt indication,
  twist-release, Reset/Unlock, and confirm that no motion restarts automatically.

<a id="elog-20260908-e-stop-signal-pair-reported-wired"></a>
### 🟨 2026-09-08 - HARDWARE/PARTIAL - E-stop signal pair reported wired

- Status: owner reports SW1 NC-A landed; E-19 live verification remains open.
- Category: hardware, wiring, estop, rp23cnc, safety.
- Summary: The selected upper `1`/`NC`/`2` block is now reported connected
  across the RP23CNC `ESTOP SIG`/`GND` terminal. The lower independent NC
  block remains unused. This is controller-signal-only wiring and does not
  remove motor/tool 12 V.
- Evidence: project-owner wiring report; no meter reading, ioSender state, or
  motion test yet supplied.
- Next action: complete E-19: verify NC continuity with power removed, clear
  the ioSender E-stop inversion to obtain `$14=6`, reboot, and verify
  Halt/Reset-Unlock behavior without a pen or running job.

<a id="elog-20260908-clarified-controller-signal-e-stop-wiring"></a>
### 🟨 2026-09-08 - HARDWARE/PLANNED - Clarified controller-signal E-stop wiring

- Status: planned; documentation clarified, no conductor landed and E-19 remains open.
- Category: hardware, wiring, estop, rp23cnc, safety.
- Summary: Recorded a photo-oriented two-wire diagram for the selected
  controller-signal-only E-stop topology. The upper `1`/`NC`/`2` contact block
  in the supplied rear-switch photo (NC-A) connects its terminal `1` and `2`
  across the identified RP23CNC `ESTOP SIG`/`GND` pair in either order. The
  lower NC block (NC-B) remains individually insulated.
- Boundary: This asserts the RP23CNC/grblHAL Halt input; it does not remove
  12 V from the motor or toolhead branches. The main power switch is the
  system's power-isolation control.
- Evidence: owner-supplied switch and RP23CNC terminal-row photos;
  `HW-20260908-001`; RP23CNC user manual p.6; no electrical test.
- Next action: perform E-19 with power removed first, then verify NC input
  configuration (`$14=6`) and the Halt/Reset-Unlock behavior in ioSender.

<a id="elog-20260908114458"></a>
### 🟨 2026-09-08 11:44:58 -0500 - HARDWARE/OPEN - Identified the RP23CNC ESTOP terminal

- Status: terminal identified; nothing wired, E-19 not yet performed.
- Category: hardware, wiring, estop, rp23cnc, safety.
- Summary: closed the TBD terminal in `ESTOP_TOPOLOGY.md`/`WIRING_TABLE.md`
  (`SAF-004`). The RP23CNC user manual's board diagram (p.6, rev V1.0) labels
  a dedicated 2-pin `ESTOP` `SIG`/`GND` terminal, rightmost in the Grbl
  Control Inputs group after `DOOR`, `CY/ST`, `FD HOLD`. Confirmed against a
  photo of the owner's installed board (silkscreen reads `RP23U5XBB V1.01`),
  which shows the same labeled row in the same position.
- Struggle/failure: pulling the manual through the web-fetch/in-app-browser
  tools first failed — GitHub's PDF viewer would not expose extractable text
  and a direct raw-file fetch was treated as a download requiring explicit
  permission. Used the manual copy already checked into
  `docs/hardware/references/RP23CNC-user-manual.pdf` with local
  `pdftotext`/`pdftoppm` instead, which worked immediately.
- Evidence: `HW-20260908-001`;
  `docs/report/lab-notes/2026-09-08-rp23cnc-estop-terminal-identification.md`.
- Result: `ESTOP_TOPOLOGY.md` and `WIRING_TABLE.md` now name the terminal
  instead of TBD; both remain status `planned` pending E-19.
- Next action: run E-19 — verify SW1 NC-A/NC-B continuity with power removed,
  land NC-A across `ESTOP` `SIG`/`GND`, set `$14=6` during the live test, and
  confirm Halt/Reset-Unlock behavior in ioSender before marking `SAF-004`
  verified.

<a id="elog-20260905212018"></a>
### 🟩 2026-09-05 21:20:18 -0500 - SOFTWARE/SUCCESS - Shared the preview motion plan

- Status: implementation and automated verification complete.
- Category: software, converter, preview, performance.
- Summary: preview now plans clipped contours and theta positions once, then
  reuses that result for graphics moves and the exact G-code command listing.
- Reason: the complete-command-list implementation initially performed the
  same expensive planning work twice, causing a noticeable preview slowdown.
- Evidence: 15 converter unit tests pass, including shared-plan G-code/preview
  parity; Python compilation and `git diff --check` pass. Change note
  `WSW-20260905-007`.
- Result: output semantics remain unchanged while the duplicated planner pass
  is eliminated.
- Next action: use a representative large SVG to confirm the improved preview
  wait time; complete M-06 before relying on controller-time estimates.

<a id="elog-20260905210643"></a>
### 🟩 2026-09-05 21:06:43 -0500 - SOFTWARE/SUCCESS - Made the production preview safe and complete

- Status: implementation complete; hardware/controller timing verification remains open.
- Category: software, converter, preview, validation, ioSender.
- Summary: removed the XY-only export path, made the preview command pane show
  the exact generated G-code program, and added preflight validation for
  machine-critical conversion settings.
- Reason: the viewer-oriented option could save an A-axis-free file, while the
  shortened preview list could not be reliably compared with the program sent
  to ioSender.
- Evidence: twelve converter unit tests pass; three representative SVGs emit
  finite self-contained X/Y/A programs. Change note `WSW-20260905-006`.
- Result: every production conversion retains planned A words; the command pane
  includes modal setup, M3/M5, G4, comments, and M2. Runtime display uses the
  draw-feed plan but continues to label rapid timing as an estimate.
- Next action: re-run F-02 with a freshly generated default file, then complete
  M-06 on the installed controller before using runtime estimates operationally.

<a id="elog-20260905-consolidated-current-documentation"></a>
### 🟩 2026-09-05 - DOCUMENTATION/SUCCESS - Consolidated current documentation

- Status: current-document navigation and ownership clarified; historical
  records retained at stable paths.
- Category: documentation, software, firmware, project management.
- Implementation: moved live converter G-code ownership to the converter README
  and interface contract; designated the toolhead control strategy as the
  behavior/tuning authority; moved active RP23CNC work to the roadmap and test
  plan; marked the June simplification and grblHAL bring-up plans as archived.
- Struggle/failure: the prior handoff and current README files repeated state
  and task lists, allowing the obsolete default-Z warning and already-passed
  bring-up steps to appear current.
- Evidence: documentation review covered 179 Markdown files and checked that
  historical links still resolve at their original paths.
- Next action: update only the named authoritative current-state document when
  behavior changes; retain change notes, lab notes, and chronology as evidence.

<a id="elog-20260905-corrected-converter-startup-contract"></a>
### 🟩 2026-09-05 - SOFTWARE/SUCCESS - Corrected converter startup contract

- Status: converter implementation and automated verification complete;
  installed-controller parser verification remains open.
- Category: software, firmware, test, converter, ioSender, grblHAL.
- Implementation: changed the converter default from Z pen motion to M5/M3,
  matching the unwired-Z X/Y/A plotter contract. Generated files now establish
  `G21 G90 G94 G17 G54` before any motion, then issue the configured initial
  M5 and settle dwell.
- Evidence: automated regression coverage inspects the exact preamble,
  M3/M5 presence, and absence of Z words in default output.
- Limitation: this does not unlock P100 Q0, enable `PROBE_ENABLE`, validate
  M3/M5 hardware behavior, or replace F-02 and M-06 installed-machine tests.
- Next action: stream a newly generated default file during F-02, then retain
  the existing P100/toolhead/X-axis/coordinated-motion gates before printing.

<a id="elog-20260905-iosender-to-converter-compatibility-review"></a>
### 🟨 2026-09-05 - SOFTWARE/TEST - ioSender-to-converter compatibility review

- Status: review complete; direct P100-to-print operation remains blocked.
- Category: software, firmware, hardware, test, ioSender, grblHAL, P100.
- Evidence: the converter default enables Z output even though the plotter uses
  M3/M5 and has no wired Z. Its header also omits explicit G94/G54. P100 Q0 is
  intentionally locked and the installed baseline has `PROBE_ENABLE=0`.
- Conclusion: ioSender is compatible as the grblHAL sender, but it cannot fix
  program modal state, disabled macro features, or unfinished M3/M5/toolhead
  commissioning. M-06 remains necessary for mixed X/Y/A feed behavior.
- Next action: correct and parser-verify the converter preamble/default, then
  complete the documented P100, X calibration, M3/M5, and coordinated-motion
  gates before enabling direct printing.

<a id="elog-20260905-implemented-radius-aware-a-axis-feed"></a>
### 🟩 2026-09-05 - WINDOWS SOFTWARE/SUCCESS - Implemented radius-aware A-axis feed

- Status: converter implementation and automated verification complete; M-06
  installed-machine validation remains open.
- Category: software, converter, theta, A-axis, feed planning.
- Implementation: added `Theta tangential speed mm/min` without redefining the
  existing X/Y `Feed rate`. For A draw segments, the shared planner calculates
  the average endpoint radius, uses the validated 4,320 motor-deg/bed-rev
  contract, caps A motion with the current `$113 = 80000` motor-deg/min and
  `$123 = 6000` motor-deg/s² profile, and emits a coordinated `F`. Preview
  calls the identical helper and retains feed/radius/tangential-speed data.
- Safety behavior: a center-radius move remains finite, uses capped angular
  motion, and reports zero achieved tangential speed. The acceleration bound is
  conservative because it treats each block as rest-to-rest.
- Verification: `python -m unittest discover -s software/tests -v` passed all
  10 tests, including inverse-radius, forward/reverse, caps, center, unchanged
  no-A output, and preview/G-code parity coverage.
- Risk and next action: grblHAL look-ahead may carry velocity across blocks,
  so M-06 must compare installed combined X/Y/A behavior against the converter
  estimate after the remaining X-axis M-03 calibration.

<a id="elog-20260905-planned-radius-aware-a-axis-feed"></a>
### 🟨 2026-09-05 - WINDOWS SOFTWARE/MIXED - Planned radius-aware A-axis feed

- Status: planned converter change; documentation and formula captured, code not
  yet implemented.
- Category: windows software, RP23CNC software, hardware, converter, theta.
- Reason: A is emitted in motor-shaft degrees, but the desired pen speed is a
  tangential bed speed that changes with radius. A fixed A interpretation of
  `F` would therefore vary surface speed across the bed.
- Contract: with 4,320 motor degrees per bed revolution,
  `A_feed = 4320 × tangential_speed / (2π × radius)` motor-deg/min.
- Required behavior: calculate the radius-aware rate per segment, combine it
  with XY motion, cap it at the controller's A rate/acceleration limits, and
  define a safe near-center policy. Preview timing must match emitted G-code.
- Evidence: validated M-05 12:1 bed ratio and the current A motor-degree unit
  contract; combined-feed behavior still requires M-06 hardware verification.
- Next action: implement unit/G-code/preview tests and then verify the combined
  feed on the installed grblHAL build.

---

<a id="elog-20260905-completed-m-03-y-axis-dimensional-check"></a>
### 🟩 2026-09-05 - HARDWARE/SUCCESS - Completed M-03 Y-axis dimensional check

- Status: M-03 passed for the conducted Y-axis 100 mm calibration check.
- Category: hardware, Y-axis, dimensional calibration, motion testing.
- Setup: `$101=80.000000` steps/mm, `G21`/`G94`, and relative `G91` motion.
- Result: `G1 Y100 F120` measured exactly 100 mm with calipers. The matched
  `G1 Y-100 F120` move returned exactly to the starting reference mark.
- Recovery: An earlier long move was invalid because `G90` was active and
  `$101=250`; the operator restored `$101=80` and explicitly confirmed `G91`
  before repeating the measurement.
- Interpretation: The calculated Y steps/mm baseline is physically validated
  over the measured 100 mm span. X still requires its M-03 check.
- Evidence: `docs/report/lab-notes/2026-09-05-m-03-y-axis-dimensional-calibration.md`;
  `docs/testing/TEST_PLAN.md`.
- Next action: perform the corresponding X-axis distance measurement.

---

<a id="elog-20260905-completed-m-02-y-axis-rate-check"></a>
### 🟩 2026-09-05 - HARDWARE/SUCCESS - Completed M-02 Y-axis rate check

- Status: M-02 passed for the conducted unloaded Y-axis rate check and
  preliminary settings.
- Category: hardware, Y-axis, TB6600, stepper, motion testing.
- Procedure: The operator established `G21` and `G94`, then ran matched `Y5`
  and `Y-5` moves at `F60`, `F120`, `F240`, `F360`, and `F500`.
- Result: Every stepped move completed successfully with no reported skipped
  steps, stalls, or jerking. The operator then raised `$111` to `1500` mm/min
  and `$121` to `500` mm/sec^2 and reported the resulting motion as smooth.
- Limitation: No numeric current or instrumented temperature measurement was
  recorded for this Y rate ramp. `$111=1500` and `$121=500` are preliminary
  unloaded settings, not a final pen-loaded plotting limit.
- Recovery: The first `G1 Y5 F60` attempt returned error 22 because the feed
  modal state was invalid; `G21` and `G94` corrected the setup.
- Evidence: `docs/report/lab-notes/2026-09-05-m-02-y-axis-rate-ramp.md`;
  `docs/testing/TEST_PLAN.md`.
- Next action: complete the X rate check, then perform M-03 physical X/Y
  distance calibration before coordinated plotting tests.

---

<a id="elog-20260905-completed-m-05-a-axis-bed-ratio-check"></a>
### 🟩 2026-09-05 - HARDWARE/SUCCESS - Completed M-05 A-axis bed-ratio check

- Status: M-05 passed for the unloaded A-axis geometric ratio check.
- Category: hardware, A-axis, rotating bed, calibration, motion testing.
- Setup: `$103 = 4.44444`, 8× A-axis microstep setting, and the installed 12:1
  motor-to-bed reduction.
- Procedure: A unique bed mark was compared with a fixed frame reference while
  running `G1 A4320 F10000` and `G1 A-4320 F10000` in incremental mode. `A4320`
  represents 12 motor revolutions (19,200 pulses), or one bed revolution.
- Result: The bed mark returned exactly to its starting position after each
  forward/reverse check. No lost-step or position error was reported.
- Interpretation: The installed motor-degree calibration and 12:1 reduction
  are consistent for bed-angle commands. This does not set the final plotting
  feed or qualify pen-engaged force behavior.
- Evidence: `docs/report/lab-notes/2026-09-05-m-05-bed-ratio-check.md`;
  `docs/testing/TEST_PLAN.md`.
- Next action: continue the X/Y rate checks, then perform the separate homing,
  magnetic registration, and toolhead validation tests.

---

<a id="elog-20260806134200"></a>
### 🟨 2026-08-06 13:42:00 -0500 - MIXED/OPEN - Recovered KiCad 10 routing into a KiCad 9 review board

- Status: mixed/open
- Category: hardware, test, documentation
- Summary: Recovered 110 manually routed segments and 3 vias from a mistakenly named KiCad 10 board into a cleanly named KiCad 10 review-file pair, with a separate KiCad 9-compatible fallback.
- Reason: The user appeared to lose their manual routing after reopening the intentionally unrouted KiCad 9 perfboard assembly view.
- Struggle/failure: The recovered track geometry is preserved, but DRC found shorts between `TOOL_GND` and GP8/GP10 around C1/C2 plus four open pad-to-track joins. The routing therefore does not yet validate the circuit and must not be used as a fabrication or perfboard wiring output.
- Evidence: `pc817-perfboard-v1.2-routed.kicad_pcb` retains the original KiCad 10 routing and has a matching same-basename schematic. `tools/recover_pc817_routing.py` also transferred the same 110 segments and 3 vias to `pc817-perfboard-v1.2-routed-kicad9.kicad_pcb`, which KiCad 9 opened and checked with `pc817-perfboard-v1.2-routed-kicad9-drc.rpt`.
- Files/commit: `tools/recover_pc817_routing.py`, `hardware/pc817-interface/pc817-perfboard-v1.2-routed.kicad_pcb`, `hardware/pc817-interface/pc817-perfboard-v1.2-routed.kicad_sch`, `hardware/pc817-interface/pc817-perfboard-v1.2-routed-kicad9.kicad_pcb`, `hardware/pc817-interface/pc817-perfboard-v1.2-routed-kicad9.kicad_sch`, `hardware/pc817-interface/pc817-perfboard-v1.2-routed-kicad9-drc.rpt`, and `hardware/pc817-interface/README.md`; commit not yet created.
- Result: The user's routing is recoverable and editable under KiCad 10, with a KiCad 9 fallback; it needs localized correction rather than a complete reroute.
- Retry conditions: Re-run KiCad 9 DRC after correcting C1/C2 and any other conflicting tracks. Retain the original KiCad 10 source file unchanged until the recovered board is verified.
- Next action: Correct the C1/C2 GP8, GP10, and `TOOL_GND` tracks, then rerun DRC before using the routing as a connectivity check.

---

<a id="elog-20260806133700"></a>
### 🟨 2026-08-06 13:37:00 -0500 - MIXED/OPEN - Added KiCad 9-native perfboard schematic

- Status: mixed/open
- Category: hardware, documentation, test
- Summary: Converted the PC817 interface legacy schematic to KiCad 9 native syntax and added the same-basename companion schematic required by the current perfboard PCB Editor view.
- Reason: The PCB's Open Schematic command reported a missing `pc817-perfboard-v1.2.kicad_sch` file; an earlier KiCad 10-only board artifact was also incompatible with the workstation's KiCad 9 installation.
- Struggle/failure: Initial ERC exposed three diode connections ending 1.27 mm short of their intended LED-anode nodes. The PCB netlist was already correct, but the schematic could not be treated as a verified source until those gaps were closed.
- Evidence: `kicad-cli sch erc hardware/pc817-interface/pc817-perfboard-v1.2.kicad_sch` reports zero violations after D1–D3 wire repair. The KiCad 9-native PCB remains `pc817-perfboard-v1.2.kicad_pcb`.
- Files/commit: `hardware/pc817-interface/pc817-interface.kicad_sch`, `hardware/pc817-interface/pc817-perfboard-v1.2.kicad_sch`, `hardware/pc817-interface/README.md`, `hardware/pc817-interface/PERFBOARD_BUILD.md`, and change note `HW-20260806-002`; commit not yet created.
- Result: The current perfboard PCB and schematic now open together under KiCad 9, and the three-channel circuit passes schematic ERC.
- Retry conditions: Re-run ERC after any circuit or connector change. Keep `R6` unpopulated until E-18 verifies the controller A-home interface.
- Next action: Open the schematic from the perfboard PCB, then perform F-05 and E-18 bench tests before connecting the controller harness.

---

<a id="elog-20260806133000"></a>
### 🟨 2026-08-06 13:30:00 -0500 - MIXED/OPEN - Selected six-position perfboard screw terminals

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Replaced the 1×5 header concept with one 1×6, 2.54 mm through-hole screw terminal on each short side of the PC817C perfboard.
- Reason: The project owner selected screw terminals for the two harness interfaces.
- Struggle/failure: The current circuit has only five unique conductors on each isolated side. Adding a sixth active connection without a verified requirement would be unsafe, so terminal 6 is explicitly NC/spare on both blocks.
- Evidence: `pc817-perfboard-v1.2.kicad_pcb` places the two six-position blocks on A1–A6 and N1–N6; `PERFBOARD_BUILD.md` records both pin orders and the unconnected pin-6 rule. U1/U2/U3 use one unrotated footprint definition: notch toward the top edge, pin 1 upper-left, pin 2 lower-left, pin 4 upper-right, and pin 3 lower-right.
- Files/commit: `hardware/pc817-interface/pc817-perfboard-v1.2.kicad_pcb`, `hardware/pc817-interface/PERFBOARD_BUILD.md`, `tools/generate_pc817_perfboard_kicad.py`, `docs/hardware/BOM.md`, and `docs/hardware/WIRING_TABLE.md`; commit not yet created.
- Result: The physical terminal choice and PC817 orientation are explicit without changing the circuit or breaching ground isolation.
- Retry conditions: Revise terminal 6 only after a specific, verified sixth conductor is required. Use a larger board if the selected terminal block body or wire-entry direction blocks the mounting holes.
- Next action: Dry-fit the actual 2.54 mm screw blocks, then confirm F-05 and E-18 before connecting the controller harness.

---

<a id="elog-20260806130000"></a>
### 🟨 2026-08-06 13:00:00 -0500 - MIXED/OPEN - Released all-through-hole perfboard build map

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Replaced the SMD/unrouted PCB direction with a compact all-through-hole PC817C perfboard construction plan matched to the photographed 14 × 6, 2.54 mm pad field.
- Reason: The project owner chose hand-soldered perfboard construction and requested no SMD parts.
- Struggle/failure: An SMD PCB placement review had been created before the final construction choice. It is now retained only as superseded history; it is neither routed nor a fabrication output.
- Evidence: `PERFBOARD_BUILD.md` names exact component holes, DIP and diode orientation, all underside-wire nets, and the DNP R6 safety boundary. `pc817-perfboard-layout-v1.png` renders the component side and wiring list; `pc817-perfboard-v1.1.kicad_pcb` presents the same all-THT layout in KiCad PCB Editor.
- Files/commit: `hardware/pc817-interface/PERFBOARD_BUILD.md`, `hardware/pc817-interface/pc817-perfboard-layout-v1.png`, `hardware/pc817-interface/pc817-perfboard-v1.1.kicad_pcb`, `tools/render_pc817_perfboard.py`, `tools/generate_pc817_perfboard_kicad.py`, `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, and change note `HW-20260806-002`; commit not yet created.
- Result: The build contains only DIP, axial, radial, and 2.54 mm through-hole parts. Controller and toolhead grounds remain isolated; R6 remains unfitted.
- Retry conditions: Use a larger perfboard or a fabricated PCB if the selected headers conflict with the two mounting holes, if wire density prevents a clean insulated underside build, or if F-05/E-18 changes the electrical circuit.
- Next action: Dry-fit the headers, assemble U1/U2 first, power the Pro Micro side only, then complete F-05 before controller connection.

---

<a id="elog-20260806123000"></a>
### 🟨 2026-08-06 12:30:00 -0500 - MIXED/OPEN - Corrected PC817 active-low contract and PCB review file

- Status: mixed/open
- Category: hardware, wiring, firmware, documentation
- Summary: Audited the three PC817 nets, corrected the toolhead firmware to interpret U1/U2 as active-low GP8/GP10 inputs, and produced a separately named `v0.2` PCB placement/net-assignment review file.
- Reason: Review found that the circuit's common-emitter U1/U2 outputs pull GP8/GP10 low when illuminated while the firmware had used active-high reading plus internal pull-downs.
- Struggle/failure: A prior script-based routing attempt created invalid crossings. It was not retained as a manufactured-board candidate; the replacement is explicitly marked unrouted and not for fabrication.
- Evidence: PC817 pin assignment was checked as LED anode/cathode on pins 1/2 and phototransistor emitter/collector on pins 3/4. U1/U2 collector nets are GP8/GP10 with emitters at toolhead ground and R3/R4 pullups to local 3.3 V, so asserted optocouplers pull their inputs LOW.
- Files/commit: `hardware/pc817-interface/pc817-interface-v0.2.kicad_pcb`, `tools/generate_pc817_pcb.py`, `firmware/pen_pressure/pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino`, `docs/hardware/WIRING_TABLE.md`, `docs/integration/INTERFACES.md`, and change note `HW-20260806-002`; commit not yet created.
- Result: The logical circuit and firmware now agree. Controller and toolhead grounds remain isolated, R6 remains DNP, and idle GP8/GP10 are externally pulled HIGH.
- Retry conditions: Revise U1/U2 if F-05 demonstrates ENA does not provide the expected low-side M3/M5 behavior, or revise U2 if E-18 demonstrates a different Aux0/homing-arm behavior.
- Next action: Open the rev 0.2 PCB review file, bench-test F-05 and E-18, then route and DRC-check only after confirmed controller behavior.

---

<a id="elog-20260806115400"></a>
### 🟨 2026-08-06 11:54:00 -0500 - MIXED/OPEN - Created PC817C perfboard KiCad schematic

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Created a three-channel PC817C perfboard schematic for `ENA` to GP8, `AUX0` to GP10, and GP9 to the reverse `A_HOME` path.
- Reason: The project owner selected perfboard construction, making the earlier 1.25 mm JST-GH compact PCB connector concept mechanically unsuitable. The received B07WFGTNQC board's 3.6 V minimum output specification also does not establish safe direct use with RP2350 3.3 V GPIO.
- Struggle/failure: KiCad 10 CLI `sch upgrade` rejects legacy `.sch` import syntax and accepts only native files; the legacy source must be opened and saved once in the KiCad editor before command-line ERC. The earlier JST-GH PCB concept is superseded, not silently reused.
- Evidence: `hardware/pc817-interface/pc817-interface.sch` contains U1/U2/U3, all resistors, reverse clamp diodes, filters, generic 2.54 mm headers, net labels, and build notes. BOM and master wiring table now identify it as the current proposed interface.
- Files/commit: `hardware/pc817-interface/pc817-interface.sch`, `hardware/pc817-interface/README.md`, `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, and change note `HW-20260806-002`; commit not yet created.
- Result: A KiCad schematic is available for a through-hole perfboard build. `R6` remains DNP and controller/toolhead grounds remain isolated.
- Retry conditions: Revise if measured ENA/Aux0 behavior differs from low-side sinking, if the selected header/perfboard will not fit, or if E-18 shows a different A-home input requirement.
- Next action: Open and save the schematic in KiCad to create native `.kicad_sch`, then bench-test U1/U2 and complete E-18 before fitting R6.

---

<a id="elog-20260806102641"></a>
### 🟨 2026-08-06 10:26:41 -0500 - MIXED/OPEN - Proposed compact three-channel PC817C interface module

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Added a 40.16 × 22.65 mm proposed PC817C interface module diagram with two controller-to-toolhead command channels, one reverse `A_HOME` channel, and 90° JST GH connectors on both short edges.
- Reason: The reserved toolhead envelope is too small for a generic module, while the received board's specified 3.6 V minimum output side does not establish safe compatibility with RP2350 3.3 V GPIO.
- Struggle/failure: The first direct-drive circuit concept omitted the separate RP23CNC `+5V` LED feed needed for ENA/Aux0 to behave as low-side sinks. The revised design preserves logic polarity through that explicit feed. The reverse channel remains deliberately unfinished because the RP23CNC A-home input is not yet verified.
- Evidence: `pc817-three-channel-module-proposal.png` rendered with `tools/render_pc817_module.py` and visually inspected; JST GH manufacturer material identifies 1.25 mm side-entry SMT headers; wiring table and BOM retain the design as proposed.
- Files/commit: `pc817-three-channel-module-proposal.png`, `tools/render_pc817_module.py`, `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, and change note `HW-20260806-001`; commit not yet created.
- Result: A compact, rectangular layout now exists for CAD fit review. The board uses 3 PC817C DIP-4 packages, 2 5-pin 90° JST GH headers, 0603 passives, and a DNP `R6` safety link for `A_HOME`.
- Retry conditions: Rework the board if actual enclosure clearance, connector mating direction, RP23CNC source/sink behavior, or E-18 controller-input behavior differs from these assumptions.
- Next action: Confirm the CAD fit and bench-test ENA/Aux0 first; do not populate R6 or connect A_HOME until E-18 passes.

---

<a id="elog-20260803082000"></a>
### 🟨 2026-08-03 08:20:00 -0500 - MIXED/OPEN - Added B07WFGTNQC optocoupler to schematic

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Added the B07WFGTNQC 4-channel optocoupler isolation / voltage-converter module to the power-distribution schematic and documented `CH1` for RP23CNC `M3/M5` into Pro Micro `GP8` and `CH2` for RP23CNC `HOME_ARM` into Pro Micro `GP10`.
- Reason: The selected schematic needed to show the newly supplied optocoupler module and its actual command-signal wiring, not just the power branches.
- Struggle/failure: The first expanded render placed the signal section too close to the power section, and a bulk coordinate shift distorted labels and terminals. The SVG was replaced with a fixed-coordinate layout and re-rendered.
- Evidence: Amazon B07WFGTNQC listing describes 3.3 V or 5 V input control and 3.6-24 V output-side operation; `power-distribution-schematic.svg` parsed as XML; `power-distribution-schematic.png` rendered with Chrome headless and visually inspected for separated signal lanes and the visible S7V8F5 `VOUT/GND` to Pro Micro `RAW/5V/GND` power connection.
- Files/commit: `power-distribution-schematic.svg`, `power-distribution-schematic.png`, `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, `docs/hardware/POWER_DISTRIBUTION.md`, `docs/integration/INTERFACES.md`, `docs/project/ROADMAP.md`, and change note `HW-20260803-003`; commit not yet created.
- Result: The current schematic now includes the optocoupler command path, explicitly shows the 5 V regulator output feeding the Pro Micro power input, and leaves the reverse `A_HOME` path as a separate verified switch-like interface.
- Retry conditions: Revise after inspecting the received B07WFGTNQC silkscreen/manual or bench-testing if channel direction, common rails, pullup behavior, or output-side 3.3 V compatibility differs from the schematic assumptions.
- Next action: Bench-test one channel from RP23CNC-side voltage into a 3.3 V Pro Micro-safe output before connecting to `GP8` or `GP10`.

---

<a id="elog-20260803071556"></a>
### 🟨 2026-08-03 07:15:56 -0500 - MIXED/OPEN - Added power-distribution document and schematic

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Added a dedicated power-distribution current-state document and a PNG/SVG power-only schematic that shows the current MEISHILE 12 V, fused 12 V branch, Pololu D36V50F6 6 V, toolhead 6 V terminal, Pololu S7V8F5 5 V, and Pro Micro 3.3 V sensor power path.
- Reason: The buck/regulator components were already listed in the BOM and wiring table, but the power path needed one organized view that separated distribution wiring from signal wiring.
- Struggle/failure: The first schematic render still visually bundled conductors near the drag-chain boundary and made the 6 V routing harder to inspect. It was redrawn with straight 12 V load lanes and a single labeled toolhead 6 V terminal block before local DRV8833 and S7V8F5 branches.
- Evidence: `power-distribution-schematic.svg` parsed as XML, `power-distribution-schematic.png` rendered with Chrome headless and visually inspected, BOM and wiring table cross-linked to `docs/hardware/POWER_DISTRIBUTION.md`, and roadmap tasks updated to the D36V50F6/S7V8F5 regulator chain.
- Files/commit: `docs/hardware/POWER_DISTRIBUTION.md`, `power-distribution-schematic.svg`, `power-distribution-schematic.png`, `docs/README.md`, `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, `docs/project/ROADMAP.md`, and change note `HW-20260803-002`; commit not yet created.
- Result: The buck/regulator path is now documented as current state: B085T73CSD and B0F1WB3LJ5 modules are spares, the D36V50F6 is the selected DIN-side 6 V regulator, and the S7V8F5 is the selected toolhead-local 5 V regulator.
- Retry conditions: Revisit the topology if the D36V50F6 droops/overheats under actuator load, if the S7V8F5 lets the RP2350 reset during motor motion, or if the final terminal hardware cannot provide clean branch protection.
- Next action: Complete `E-11`, `E-14`, `E-15`, and `E-15A`, then replace fuse, terminal, wire-gauge, and branch-protection TBDs with measured values.

---

<a id="elog-20260803061431"></a>
### 🟨 2026-08-03 06:14:31 -0500 - MIXED/OPEN - Added RP23CNC interface schematic

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Added a PNG/SVG schematic showing the planned RP23CNC-to-Pro-Micro interface through a HiLetgo level shifter and Zopsc optocoupler.
- Reason: The toolhead interface needed a readable image that separates the RP23CNC-to-Pro-Micro logic inputs from the Pro-Micro-to-RP23CNC `A_HOME` switch-like output.
- Struggle/failure: The first render placed the lower optocoupler title too close to the terminal labels, so the schematic was widened and the lower section was given more vertical room before final rendering.
- Evidence: `rp23cnc-pro-micro-interface-schematic.svg`; Chrome headless render to `rp23cnc-pro-micro-interface-schematic.png`; visual inspection for separated wire lanes and no terminal-to-terminal wire overlap.
- Files/commit: `rp23cnc-pro-micro-interface-schematic.svg`, `rp23cnc-pro-micro-interface-schematic.png`, `docs/hardware/WIRING_TABLE.md`, and change note `HW-20260803-001`; commit not yet created.
- Result: The image now shows `SPINDLE ENA OUT` and `AUX0 HOME_ARM OUT` through the HiLetgo level shifter to Pro Micro `GP8` and `GP10`, and Pro Micro `GP9 A_HOME OUT` through the Zopsc optocoupler to the RP23CNC A limit/home input.
- Retry conditions: Revise after exact RP23CNC terminal names, common points, polarity, and voltage behavior are verified with the board/manual/meter.
- Next action: Verify the RP23CNC terminals before powered wiring.

---

<a id="elog-20260802213620"></a>
### 🟨 2026-08-02 21:36:20 -0500 - MIXED/OPEN - Added Onshape API CAD workflow

- Status: mixed/open
- Category: hardware, CAD, documentation
- Summary: Added a signed Onshape API helper and local credential setup script for repeatable CAD document metadata and export workflows.
- Reason: The course project will need traceable CAD model documentation, exported geometry, model snapshots, and report evidence as the hardware design stabilizes.
- Struggle/failure: The API secret was provided visually, but it was not written into the repository. Live API access still requires entering the credentials into Windows environment variables.
- Evidence: `python -m py_compile tools\onshape\onshape_client.py`; sample URL parsing returned `did`, `w`, and `e` IDs; CAD README updated with setup and usage commands.
- Files/commit: `tools/onshape/onshape_client.py`, `tools/onshape/set_onshape_env.ps1`, `docs/hardware/cad/README.md`, and change note `HW-20260802-003`; commit not yet created.
- Result: The repo now has a local path for listing Onshape documents, reading document metadata, listing workspace elements, and requesting Part Studio STEP exports using environment-based credentials.
- Retry conditions: Revisit after first live Onshape API call if an endpoint path, translation flow, or account permission differs from the documented assumptions.
- Next action: Run `tools\onshape\set_onshape_env.ps1`, test `list-documents`, and then export the first relevant plotter CAD snapshot for documentation.

---

<a id="elog-20260802172626"></a>
### 🟨 2026-08-02 17:26:26 -0500 - MIXED/OPEN - Selected shielded stepper cable

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Recorded the purchased KWANGIL 20 AWG 4C AMESB shielded cable as the selected replacement cable for NEMA17 stepper phase wiring.
- Reason: The drag chains may place NEMA17 wiring near toolhead power and RP23CNC control signals, so the stepper runs need a shielded cable with a clear drain-wire termination.
- Struggle/failure: Plain four-conductor automotive cable was rejected because it did not appear twisted or shielded. A previously discussed shielded cable did not clearly document a separate drain wire.
- Evidence: Amazon listing text for KWANGIL B0GVBF51Q7 identifying `OS+Drain+TC BRD`; project-owner purchase note; BOM and wiring table updates.
- Files/commit: `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, and change note `HW-20260802-002`; commit not yet created.
- Result: Each NEMA17 motor uses one four-conductor cable for `A+`, `A-`, `B+`, and `B-`; the shield/drain bonds to PE/chassis at the TB6600/DIN-rail end only and is cut back/insulated at the motor end.
- Retry conditions: Revisit if the received cable lacks the expected drain wire, is too stiff for the drag chain, does not fit connectors/strain reliefs, or creates measurable motion/noise issues.
- Next action: Inspect the received cable, confirm drain-wire continuity to shield, and run E-01 before cutting or splicing motor leads.

---

<a id="elog-20260802115836"></a>
### 🟨 2026-08-02 11:58:36 -0500 - MIXED/OPEN - Added local 5 V toolhead regulator

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Added the purchased Pololu S7V8F5 5 V step-up/step-down regulator as the toolhead-local logic regulator, selected the Pololu D36V50F6 as the DIN-side fixed 6 V regulator, and clarified the Pro Micro mediated TMAG5273-to-RP23CNC homing path.
- Reason: The toolhead power architecture now sends only the 6 V rail through the drag chain and locally generates 5 V for the SparkFun Pro Micro RP2350, reducing harness conductors while preserving brownout margin.
- Struggle/failure: The existing fixed 5 V buck modules remain spares because they were not selected for 6 V-to-5 V toolhead logic regulation near motor-current dips. The adjustable B085T73CSD modules are also superseded for the final 6 V rail by the fixed-output D36V50F6.
- Evidence: BOM and wiring table updated; interface contract updated; explanatory diagrams updated; E-14/E-15 changed to the D36V50F6 and E-15A added for S7V8F5 characterization; `toolhead-wiring-diagram.svg` parsed as XML; `toolhead-wiring-diagram.png` rendered and visually checked; documentation indexes regenerated and checked.
- Files/commit: `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, `docs/integration/INTERFACES.md`, `docs/testing/TEST_PLAN.md`, `docs/electronics_layout_and_wiring.html`, `docs/full_wiring_diagram.html`, `toolhead-wiring-diagram.svg`, `toolhead-wiring-diagram.png`, and change note `HW-20260802-001`; commit not yet created.
- Result: The component list and diagrams now reflect a DIN-mounted Pololu D36V50F6 6 V regulator feeding the drag-chain toolhead rail, a toolhead-mounted Pololu S7V8F5 local 5 V regulator, RP23CNC `SPINDLE ENA OUT` into Pro Micro `GP8` through a 5 V-to-3.3 V interface, RP23CNC `Aux 0` into Pro Micro `GP10` `HOME_ARM` through the same interface, and the intended final `GP9` conditioned `A_HOME` output path from Pro Micro to the RP23CNC A limit/home input.
- Retry conditions: Revisit if E-14/E-15/E-15A show poor regulation, overheating, excessive ripple, or RP2350 resets during actuator movement.
- Next action: Bench-test the D36V50F6 and S7V8F5 regulator chain with the RP2350/sensors active and the actuator moving.

---

<a id="elog-20260731110349"></a>
### 🟩 2026-07-31 11:03:49 -0500 - SUCCESS - Added RP2350 toolhead prototype firmware

- Status: success
- Category: firmware, hardware, wiring, documentation
- Summary: Added Arduino C++ sketches for the SparkFun Pro Micro RP2350 toolhead controller using the prototype DRV8833, HX711, TMAG5273, and M3/M5 pin assignments.
- Reason: The toolhead wiring now needed flashable bench firmware to verify motor direction, load-cell readings, magnetic telemetry, and command-input behavior.
- Struggle/failure: The first pass could not be compiled until `arduino-cli` was installed. Final force thresholds and gains remain raw-count placeholders until calibration tests E-07/E-08.
- Evidence: Pin assignments checked against `docs/hardware/WIRING_TABLE.md`; the SparkFun Pro Micro RP2350 Arduino variant uses GPIO-numbered pins and Qwiic on `GPIO17/GPIO16`; the integrated sketch includes serial bench commands, lift-first startup behavior, driver fault handling, optional sensor bring-up paths, and compiles for `rp2040:rp2040:sparkfun_promicrorp2350` using `HX711 Arduino Library` 0.7.5, `SparkFun TMAG5273 Arduino Library` 2.0.0, and `SparkFun Toolkit` 1.2.0 with 73,148 bytes program storage and 11,708 bytes dynamic memory. The new `bench_motor_command` sketch compiles with 60,328 bytes program storage and 10,872 bytes dynamic memory; the new `bench_sensors` sketch compiles with 70,668 bytes program storage and 11,648 bytes dynamic memory.
- Files/commit: `firmware/README.md`, `firmware/pen_pressure/bench_motor_command/bench_motor_command.ino`, `firmware/pen_pressure/bench_sensors/bench_sensors.ino`, `firmware/pen_pressure/pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino`, `firmware/pen_pressure/README.md`, `docs/integration/INTERFACES.md`, and change note `RPSW-20260731-001`; commit not yet created.
- Result: The prototype firmware is ready for Arduino IDE installation and staged bench flashing after required libraries are installed.
- Retry conditions: Revisit after Arduino compile/upload, GP pin mapping confirmation, DRV8833 direction test, HX711 calibration, or TMAG5273 Qwiic test.
- Next action: Flash `bench_sensors`, then `bench_motor_command`, then the integrated `pro_micro_rp2350_toolhead` sketch before attempting force-control plotting.

---

<a id="elog-20260731104117"></a>
### 🟨 2026-07-31 10:41:17 -0500 - MIXED/OPEN - Added toolhead wiring diagram

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Added a no-wire-crossing top-down toolhead wiring diagram covering the SparkFun Pro Micro RP2350, DRV8833, TMAG5273 Qwiic sensor, HX711, load cell, N20 actuator, and DIN rail harness inputs.
- Reason: The toolhead prototype needed a readable wiring artifact with exact connection points and point-to-point routing instead of ambiguous split wires.
- Struggle/failure: Earlier generated layouts crossed power and sensor wires and one intermediate pass placed DRV8833 signal labels away from their terminals. The diagram was rerouted with separated lanes and aligned inputs.
- Evidence: `toolhead-wiring-diagram.svg` parsed as valid XML; `toolhead-wiring-diagram.png` rendered through Chrome headless; visual inspection confirmed no wire-to-wire crossings in the updated layout.
- Files/commit: `toolhead-wiring-diagram.svg`, `toolhead-wiring-diagram-viewer.html`, `toolhead-wiring-diagram.png`, `docs/hardware/WIRING_TABLE.md`, and change note `HW-20260731-001`; commit not yet created.
- Result: Prototype pin assignments are recorded for `GP4/GP5` to DRV8833 `IN1/IN2`, `GP6` to `EEP`, `GP7` from `ULT`, `GP2/GP3` to HX711 `DT/SCK`, Qwiic to TMAG5273, and RP23CNC spindle `ENA` to `GP8` through an interface circuit.
- Retry conditions: Revise after physical module inspection, DRV8833 label verification, HX711 3.3 V bench test, load-cell color identification, or RP23CNC M3/M5 level-shifter/opto selection.
- Next action: Bench-test TMAG5273, HX711, and DRV8833 separately before running the integrated toolhead state machine.

---

<a id="elog-20260704174119"></a>
### 🟩 2026-07-04 17:41:19 -0500 - SUCCESS - Added project management overview HTML

- Status: success
- Category: documentation, project-management
- Summary: Added a root-level HTML dashboard for at-a-glance project status, current phase, next work, blockers, subsystem status, and links to controlling documents.
- Reason: The roadmap and engineering log are detailed, but the repository needed a quick visual project management overview accessible directly from the root folder.
- Struggle/failure: A Markdown overview was rejected after the requested format was clarified; the final artifact is HTML for faster visual scanning.
- Evidence: Change note `WSW-20260704-001`; `project_management_overview.html`.
- Files/commit: `project_management_overview.html`, `README.md`, `docs/START_HERE.md`, `docs/changes/windows-software/2026/2026-07-04-project-management-overview-html.md`, and `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: The project now has a root dashboard while keeping the roadmap, test plan, wiring table, interface contract, engineering log, and change index as authoritative sources.
- Next action: Update the dashboard whenever phase status, immediate priorities, or major blockers change.

<a id="elog-20260704123000"></a>
### 🟨 2026-07-04 12:30:00 -0500 - MIXED/OPEN - Added electronics layout wiring HTML

- Status: mixed/open
- Category: hardware, wiring, firmware, documentation
- Summary: Added a standalone dark-mode HTML planning diagram for the current electronics layout and wiring concept, covering RP23CNC Ethernet control, 12 V distribution, X/Y/A TB6600 drivers, toolhead electronics, and the TMAG5273/RP2040 magnetic calibration adapter.
- Reason: The wiring table is authoritative but dense; the project needed a visual overview that shows the current architecture while preserving all TBD gates.
- Struggle/failure: None.
- Evidence: Change note `HW-20260704-001`; `docs/electronics_layout_and_wiring.html`.
- Files/commit: `docs/electronics_layout_and_wiring.html`, `docs/hardware/WIRING_TABLE.md`, `docs/changes/hardware/2026/2026-07-04-electronics-layout-wiring-html.md`, and `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: A browser-viewable electronics layout exists with a nighttime-friendly palette, and the wiring table explicitly states that the HTML is explanatory only.
- Retry conditions: Update the diagram when terminal labels, fusing, E-stop architecture, RP23CNC input behavior, or toolhead controller placement become verified.
- Next action: Visually inspect the HTML and keep using `docs/hardware/WIRING_TABLE.md` as the source of truth for actual wiring.

<a id="elog-20260704120000"></a>
### 🟨 2026-07-04 12:00:00 -0500 - MIXED/OPEN - Planned magnetic homing calibration

- Status: mixed/open
- Category: firmware, hardware, wiring, test, documentation
- Summary: Added a planned homing and magnetic bed-calibration architecture using physical X/Y limit switches, RP23CNC/grblHAL motion, a TMAG5273 Qwiic Hall sensor, an RP2040 adapter, a center magnet, and an outer theta-index magnet.
- Reason: The XY theta plotter needs repeatable X/Y homing, geometric bed-center calibration, and A/theta index detection without making grblHAL parse raw I2C sensor data.
- Struggle/failure: A direct TMAG5273 grblHAL plugin was rejected for first bring-up because it adds custom real-time firmware before proving that the host-coordinated RP2040 adapter approach is insufficient. Treating the center magnet as a theta reference was also rejected because it cannot define angular phase.
- Evidence: Change note `RPSW-20260704-001`; `firmware/grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md`.
- Files/commit: `firmware/grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md`, `firmware/README.md`, `firmware/grblhal/README.md`, `firmware/grblhal/UPCOMING_CODING_STEPS.md`, `docs/integration/INTERFACES.md`, `docs/hardware/WIRING_TABLE.md`, `docs/testing/TEST_PLAN.md`, `docs/changes/rp23cnc-software/2026/2026-07-04-magnetic-homing-calibration-plan.md`, and `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: Homing and calibration responsibilities are documented: grblHAL owns motion and digital home/limit handling; the RP2040/TMAG5273 path supplies magnetic readings and, after verification, may provide a conditioned `A_HOME` signal.
- Retry conditions: Consider custom grblHAL code only after host-coordinated scans prove a concrete limitation.
- Next action: Verify TMAG5273 readings, RP2040 telemetry, RP23CNC input requirements, and scan repeatability before recording thresholds or wiring status.

<a id="elog-20260615095711"></a>
### 🟨 2026-06-15 09:57:11 -0500 - MIXED/OPEN - Created reference CAD for Tecmojo sliding shelf

- Status: mixed/open
- Category: hardware, documentation
- Summary: Added parametric STEP assemblies for the Tecmojo `14130201` 1U sliding shelf at its published 350 mm and 500 mm rack-post depths.
- Reason: Electronics placement and cable-clearance planning need a usable 3D shelf envelope before plotter integration is finalized.
- Struggle/failure: The Amazon catalog dimensions `20.9 x 3.35 x 1.73 in` do not describe the installed shelf, and an older manual listed only 350-400 mm adjustment. The current manufacturer manual and specification sheet resolved SKU `14130201` to 482.6 mm width, 350-500 mm adjustment, and 44 mm height. Tecmojo did not provide production CAD for the product, leaving sheet, slide, vent, hole, and stop details to be inferred from images.
- Evidence: Amazon ASIN `B0BMW9V6MS`; current Tecmojo manual and specification sheet; valid 13-solid STEP re-imports; body envelopes `482.6 x 350 x 44.45 mm` and `482.6 x 500 x 44.45 mm`; rendered previews; change note `HW-20260615-001`.
- Files/commit: `tools/cad/generate_tecmojo_14130201.py`, `docs/hardware/cad/`, `docs/hardware/BOM.md`, `docs/changes/hardware/2026/2026-06-15-tecmojo-sliding-shelf-reference-cad.md`, and `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: Minimum- and maximum-depth layout models are available for electronics packaging work, with published interfaces separated from inferred geometry.
- Retry conditions: Replace image-derived constants after measuring the received shelf or if Tecmojo publishes production CAD for SKU `14130201`.
- Next action: Confirm the received SKU/revision and record physical dimensions before drilling a mounting plate or depending on vent and fastener locations.

<a id="elog-20260609130334"></a>
### 🟨 2026-06-09 13:03:34 -0500 - MIXED/OPEN - Planned RP23U5XBB Ethernet bring-up

- Status: mixed/open
- Category: firmware, hardware, documentation
- Summary: Reviewed the RP23CNC user manual and assembly instructions and converted them into a staged RP23U5XBB/Wiz850io firmware and Ethernet bring-up plan.
- Reason: The controller and Ethernet kit have been received, so the next work must distinguish physical assembly gates from reproducible firmware configuration and network verification.
- Struggle/failure: The reported `RP23U5BB` name differed from the official `RP23U5XBB` name. Front-board photography later resolved the identity as `RP23U5XBB V1.01`. Overview photographs cannot replace magnified joint inspection or continuity tests. A custom source build was deferred because the Web Builder is the documented baseline path.
- Evidence: Official RP23CNC user manual versions 1.0/1.01; official RP23U5XBB assembly instructions; supplied module photograph showing a Wiznet W5500 and two six-pin rows; lab notes `docs/report/lab-notes/2026-06-09-rp23cnc-w5500-module-inspection.md` and `docs/report/lab-notes/2026-06-09-rp23u5xbb-v1.01-board-inspection.md`; change note `RPSW-20260609-001`.
- Files/commit: `firmware/README.md`, `firmware/grblhal/README.md`, `firmware/grblhal/UPCOMING_CODING_STEPS.md`, `docs/changes/`, and `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: The received board is identified as RP23U5XBB V1.01, visible assembly evidence is archived, and upcoming work specifies remaining solder/continuity gates, four-axis/W5500 build options, USB recovery, DHCP/Telnet proof, settings capture, and the threshold for custom plugin code.
- Retry conditions: Revise the plan if the received PCB revision, module marking, current Web Builder, or boot output differs from the reviewed manual.
- Next action: Photograph the board revision and kit contents, complete E-16/E-17, then generate and archive the first UF2.

<a id="elog-20260607140221"></a>
### 🟩 2026-06-07 14:02:21 -0500 - SUCCESS - Animated pen-up preview travel

- Status: success
- Category: software, testing
- Summary: Made pen-up travel visibly interpolate from the lift point to its destination and paced it with the configured travel command duration.
- Reason: The full travel overlay appeared immediately and fixed 100 mm/s pacing made rapid moves look like endpoint jumps during playback.
- Struggle/failure: Coordinate interpolation already existed, so the initial assumption that travel positions were not interpolated was incomplete; the premature full-segment overlay was the main visual defect.
- Evidence: Change note `WSW-20260607-006`; synthetic midpoint/timing test; sample-preview travel checks; Python compilation; `git diff --check`; documentation index validation.
- Files/commit: `software/qt_svg_to_gcode.pyw`, `software/README.md`, `docs/HANDOFF.md`, `docs/changes/`, `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: The gray pen-up marker and active route now advance continuously across each travel command.
- Retry conditions: Revisit travel pacing after measured RP23CNC coordinated X/Y/A rapid behavior is available.
- Next action: Verify perceived playback speed against the assembled machine once axis rates are calibrated.

<a id="elog-20260607131627"></a>
### 🟩 2026-06-07 13:16:27 -0500 - SUCCESS - Added cooperative preview cancellation

- Status: success
- Category: software
- Summary: Added a Cancel button and cooperative cancellation checkpoints throughout preview geometry and motion generation.
- Reason: Accidental high-density settings or very large contour files could leave preview generation running for an unreasonable time with no safe way to stop it.
- Struggle/failure: Forced thread termination was rejected because it could corrupt Qt, OpenGL, Python, or geometry-cache state. Stage-boundary-only cancellation was insufficient for nested fill loops.
- Evidence: Change note `WSW-20260607-005`; core cancellation tests for gyroid generation and a 5,000-point plan; offscreen Qt lifecycle test retained the previous 527-command preview and restored controls; Python compilation; `git diff --check`.
- Files/commit: `software/qt_svg_to_gcode.pyw`, `software/converter_core/cancellation.py`, `geometry.py`, `kinematics.py`, `gcode.py`, `software/README.md`, `docs/HANDOFF.md`, `docs/changes/`, `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: Preview creation can be safely stopped without force-closing the program or losing the last successful preview.
- Retry conditions: Add more checkpoints if a measured operation remains unresponsive to cancellation for an unacceptable interval.
- Next action: Consider applying the same worker/cancellation pattern to Save G-code if large synchronous conversions become disruptive.

<a id="elog-20260607122144"></a>
### 🟩 2026-06-07 12:21:44 -0500 - SUCCESS - Added single-file engineering-log topic navigation

- Status: success
- Category: documentation, project management
- Summary: Added generated high-level topic views and stable anchors to the existing chronological engineering log without copying entry bodies.
- Reason: The chronological log will become difficult to browse by subsystem, but splitting or duplicating entries would weaken the single source of truth.
- Struggle/failure: Historical entries recorded only as `Before 2026-06-05` initially generated duplicate date-based anchors; title slugs were added for date-only entries.
- Evidence: Change note `WSW-20260607-004`; `python tools\docs_index.py --write`; `python tools\docs_index.py --check`; Python compilation; `git diff --check`.
- Files/commit: `docs/project/ENGINEERING_LOG.md`, `tools/docs_index.py`, `docs/README.md`, `AGENTS.md`, `docs/changes/`; commit not yet created.
- Result: One Markdown file now supports chronological reading and topic-based lookup while storing each full event exactly once.
- Retry conditions: Introduce separate archive files only after the documented engineering-log scaling threshold is reached.
- Next action: Categorize future events accurately and regenerate the indexes after edits.

<a id="elog-20260607120221"></a>
### 🟩 2026-06-07 12:02:21 -0500 - SUCCESS - Reduced documentation navigation and indexing friction

- Status: success
- Category: documentation, project management
- Summary: Added task-oriented documentation navigation, clarified document ownership, reduced duplicate recording requirements, and automated categorized change indexes and link validation.
- Reason: The initial organization was searchable but would become clunky because onboarding began with a 483-line reference and each note required manual edits to several indexes.
- Struggle/failure: Treating every incidental edit as both a change note and engineering-log event would make the record noisier than the project. Rewriting the full technical handoff would risk losing valuable rationale.
- Evidence: Change note `WSW-20260607-003`; `python tools\docs_index.py --check`; Python compilation; `git diff --check`.
- Files/commit: `docs/README.md`, `tools/docs_index.py`, `AGENTS.md`, `docs/START_HERE.md`, `docs/HANDOFF.md`, `docs/changes/`, `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: Contributors can navigate by task, meaningful history remains preserved, and category indexes cannot silently drift from note metadata.
- Retry conditions: Split large historical files only when search and task-oriented navigation no longer provide adequate access.
- Next action: Use generated indexes and keep detailed information in one authoritative location with links elsewhere.

<a id="elog-20260607115739"></a>
### 🟩 2026-06-07 11:57:39 -0500 - SUCCESS - Made continuous maintainability a repository requirement

- Status: success
- Category: documentation, decision
- Summary: Added explicit instructions requiring focused cleanup, technical-debt tracking, proportional verification, and evidence-based optimization during future work.
- Reason: Long-running projects become difficult to modify when maintainability depends on conversational memory or occasional cleanup requests.
- Struggle/failure: The expectation had been stated in conversation but was not yet encoded in repository instructions, so a new thread could miss it.
- Evidence: `AGENTS.md` maintainability section, `docs/START_HERE.md`, and change note `WSW-20260607-002`.
- Files/commit: `AGENTS.md`, `docs/START_HERE.md`, `docs/changes/`, `docs/project/ENGINEERING_LOG.md`; commit not yet created.
- Result: Future threads opened in this repository receive the maintainability policy automatically.
- Retry conditions: Revise the policy when a recurring maintenance problem demonstrates that the current rules are insufficient.
- Next action: Apply the policy during each implementation and add concrete larger cleanup work to the roadmap when discovered.

<a id="elog-20260607115128"></a>
### 🟩 2026-06-07 11:51:28 -0500 - SUCCESS - Added categorized change documentation and preview progress

- Status: success
- Category: software, documentation
- Summary: Added responsive preview generation with stage, percentage, and elapsed-time feedback, then established indexed Windows-software, RP23CNC-software, and hardware change streams with mandatory repository instructions.
- Reason: Preview generation provided no indication of active work, and subsystem changes were difficult to find inside the long chronological handoff and engineering log.
- Struggle/failure: The first progress widget reused the existing numeric `preview_progress` playback field; integration testing caught the collision. A background geometry path also contained a direct Qt log write and was corrected to avoid cross-thread widget access.
- Evidence: `python -m py_compile software\qt_svg_to_gcode.pyw`; `git diff --check`; offscreen PySide6 preview test generated 527 commands and restored controls; `docs/changes/windows-software/2026/2026-06-07-preview-build-progress.md`.
- Files/commit: `software/qt_svg_to_gcode.pyw`, `software/README.md`, `AGENTS.md`, `CLAUDE.md`, `docs/changes/`, `docs/START_HERE.md`, `docs/HANDOFF.md`, `docs/project/ROADMAP.md`; commit not yet created.
- Result: Preview work is visible and non-blocking, and future changes now require a categorized note plus the chronological audit entry without waiting for an owner reminder.
- Retry conditions: Replace stage-based percentages only if core geometry/planner APIs provide reliable item-level callbacks.
- Next action: Use the new category indexes for all subsequent converter, RP23CNC, firmware, hardware, and wiring changes.

<a id="elog-20260606210916"></a>
### 🟨 2026-06-06 21:09:16 -0500 - MIXED/OPEN - Identified exact purchased RP23CNC kit

- Status: mixed/open
- Category: hardware, firmware, documentation
- Summary: Identified the purchased controller as Brookwood Design RP23CNC variant `48493912129751`, With Assembly and Ethernet Kits.
- Reason: Generic RP23CNC assumptions needed to be tied to the exact purchased configuration.
- Struggle/failure: The product title can sound assembled, but the listing explicitly requires the customer to solder connectors and Ethernet components.
- Evidence: https://brookwood-design-77.myshopify.com/products/ro?variant=48493912129751 and https://www.grbl.org/rp23u5xbb
- Files/commit: BOM, wiring table, test plan, roadmap, and `firmware/grblhal/README.md`; commit recorded after this entry.
- Result: Kit inventory, soldering, visual inspection, continuity, and power-rail checks are now required before board power or firmware bring-up.
- Retry conditions: Mark assembly tasks complete only after E-16 and E-17 evidence exists.
- Next action: Record the received PCB revision and photograph all kit contents before soldering.

<a id="elog-20260606185824"></a>
### 🟩 2026-06-06 18:58:24 -0500 - SUCCESS - Added roadmap completion checkboxes

- Status: success
- Category: documentation, project management
- Summary: Converted every roadmap phase and task into Markdown checklists and separated previously combined phases.
- Reason: Completion state needed to be visible at both phase and task level in VS Code Markdown Preview.
- Struggle/failure: The earlier roadmap used prose bullets and a status table, so individual task completion could not be marked.
- Evidence: `docs/project/ROADMAP.md`.
- Files/commit: `docs/project/ROADMAP.md`, `docs/project/ENGINEERING_LOG.md`; commit recorded after this entry.
- Result: Phase 0 is checked; all unverified hardware, firmware, motion, toolhead, integration, and report tasks remain unchecked.
- Retry conditions: Check tasks only when evidence exists; do not use partial completion as completed.
- Next action: Begin Phase 1 and update boxes as electrical tests pass.

<a id="elog-20260606185401"></a>
### 🟩 2026-06-06 18:54:01 -0500 - SUCCESS - Promoted RP23CNC upstream reference

- Status: success
- Category: documentation, firmware
- Summary: Added `phil-barrett/RP23CNC` as the canonical board reference in onboarding, architecture, firmware, and controller-configuration documentation.
- Reason: Board schematics, revisions, pin assignments, and RP23CNC-specific guidance must remain traceable to the upstream hardware repository.
- Struggle/failure: The link previously appeared only in the BOM source list and was easy to miss during controller work.
- Evidence: https://github.com/phil-barrett/RP23CNC
- Files/commit: `docs/START_HERE.md`, `docs/architecture/SYSTEM_ARCHITECTURE.md`, `firmware/README.md`, `firmware/grblhal/README.md`, `firmware/grblhal/config/README.md`; commit recorded after this entry.
- Result: Controller-facing documents now point directly to the authoritative upstream repository.
- Retry conditions: Replace the link only if the upstream project relocates.
- Next action: Record the exact received RP23CNC board revision and archive the matching schematic before pin assignment.

<a id="elog-20260606184528"></a>
### 🟥 2026-06-06 18:45:28 -0500 - STRUGGLE - Misinterpreted requested log structure

- Status: struggle
- Category: documentation
- Summary: Split struggles into a separate topic-based document even though the requested design was one chronological record containing both struggles and successes.
- Reason: The phrase "alongside the chronology" was interpreted as a separate file instead of interleaved chronological entries.
- Struggle/failure: This reduced the ability to see the sequence from failure to resolution.
- Evidence: Project-owner correction after commit `1ef58cb`.
- Files/commit: `1ef58cb`; corrected by the commit following this entry.
- Result: Separate register removed and all records returned to this chronology.
- Retry conditions: Create a separate failure register only after explicit approval.
- Next action: Use colored status markers while preserving strict chronological order.

<a id="elog-20260606184106"></a>
### 🟥 2026-06-06 18:41:06 -0500 - STRUGGLE - Separated struggles from chronology

- Status: struggle
- Category: documentation
- Summary: Moved the topic-based failure index into a separate document.
- Reason: Attempted to optimize lookup by topic.
- Struggle/failure: The change contradicted the intended single chronological narrative.
- Evidence: Commit `1ef58cb` and subsequent project-owner correction.
- Files/commit: `1ef58cb`.
- Result: Rejected and reversed.
- Retry conditions: Do not retry without explicit approval.
- Next action: Keep struggles interleaved with successes by occurrence time.

<a id="elog-20260606183731"></a>
### 🟩 2026-06-06 18:37:31 -0500 - SUCCESS - Required failure details in log

- Status: success
- Category: documentation
- Summary: Made failures, blockers, rejected approaches, and recovery details mandatory parts of the engineering chronology.
- Reason: Future contributors and AI sessions must not repeatedly attempt approaches that already failed.
- Struggle/failure: The initial log emphasized successful commits and did not make difficult debugging history easy to search.
- Evidence: Existing debugging history in `docs/HANDOFF.md` and recent hardware-source conflicts.
- Files/commit: `docs/project/ENGINEERING_LOG.md`; commit recorded after this entry.
- Result: Added failure-specific fields and a searchable index of known struggles.
- Retry conditions: Add or revise an indexed item whenever new evidence changes why an approach might work.
- Next action: Log future failed tests at the time they occur, including exact configuration and evidence.

<a id="elog-20260606183425"></a>
### 🟩 2026-06-06 18:34:25 -0500 - SUCCESS - Established rolling engineering chronology

- Status: success
- Category: documentation
- Summary: Created this engineering log and reconstructed the major project milestones from Git commit timestamps.
- Reason: The Systems Integration report and AI handoffs require a reliable dated account of software, hardware, wiring, test, and decision work.
- Struggle/failure: Earlier history was distributed across Git messages and a long handoff document rather than one chronology.
- Evidence: Repository Git history through commit `87cf328`.
- Files/commit: `docs/project/ENGINEERING_LOG.md`; commit recorded after this entry.
- Result: Updating this log is now part of the mandatory session handoff procedure.
- Retry conditions: Not applicable.
- Next action: Use actual timestamps for future work and link detailed bench measurements to dated lab notes.

<a id="elog-20260606181652"></a>
### 🟨 2026-06-06 18:16:52 -0500 - MIXED/OPEN - Selected adjustable toolhead buck converter

- Status: mixed/open
- Category: hardware, wiring
- Summary: Selected two purchased B085T73CSD adjustable buck modules for the toolhead's 6 V supply. Existing fixed 5 V modules became spares.
- Reason: The adjustable module can supply the actuator's rated 6 V and has more claimed current margin.
- Struggle/failure: The previous fixed 5 V module was below the motor's rated voltage and had marginal unverified current capacity.
- Evidence: Amazon listing supplied by the project owner; acceptance tests E-14 and E-15 remain open.
- Files/commit: `87cf328`; `docs/hardware/BOM.md`, `docs/hardware/WIRING_TABLE.md`, `docs/testing/TEST_PLAN.md`.
- Result: Selected but not bench-verified. Output must be set with a multimeter before connecting the DRV8833.
- Retry conditions: Reconsider another regulator if E-15 shows unacceptable droop, ripple, or temperature.
- Next action: Inspect module terminals, set 6.0 V, and characterize it under actuator load.

<a id="elog-20260606180405"></a>
### 🟥 2026-06-06 18:04:05 -0500 - STRUGGLE - Fixed 5 V buck was marginal

- Status: struggle
- Category: hardware, wiring
- Summary: Added B0F1WB3LJ5 fixed 5 V buck modules as an actuator-supply candidate.
- Reason: The project owner already had these modules available.
- Struggle/failure: Listing current limits left insufficient confidence for actuator stall or seek loads, and fixed 5 V sacrifices motor performance.
- Evidence: Listing specified about 1.5 A continuous and 1.8 A maximum output.
- Files/commit: `164bcdc`.
- Result: Later superseded for the actuator by the adjustable B085T73CSD module; retained as a spare for lower-current 5 V loads.
- Retry conditions: Use for the actuator only if measured demand is comfortably below its tested continuous capacity and 5 V performance is acceptable.
- Next action: Use only where measured load and thermal margin are acceptable.

<a id="elog-20260606173843"></a>
### 🟨 2026-06-06 17:38:43 -0500 - MIXED/OPEN - Documented received S-120-12 terminal layout

- Status: mixed/open
- Category: hardware, wiring, documentation
- Summary: Corrected the main supply model to MEISHILE S-120-12 and documented terminals 1-7: L, N, protective earth, -V, -V, +V, +V, plus the adjacent +V ADJ control.
- Reason: Physical unit inspection superseded inconsistent reseller model information.
- Struggle/failure: Reseller data named a different model, and the QR-linked PDF was a web-viewer capture with little extractable text.
- Evidence: Project-owner inspection and archived QR-linked PDF `docs/hardware/references/MEISHILE-S-120-12-manual.pdf`.
- Files/commit: `a15ce9d`.
- Result: Supply terminal functions are documented. Mains enclosure, fusing, earth continuity, and DC branch allocation remain unresolved.
- Retry conditions: Re-extract or OCR the PDF only if a specific unreadable manual detail is needed.
- Next action: Complete test E-11 before applying power.

<a id="elog-20260606172407"></a>
### 🟥 2026-06-06 17:24:07 -0500 - STRUGGLE - Reseller power data was contaminated

- Status: struggle
- Category: hardware, documentation
- Summary: Added internally consistent same-ASIN details from Ubuy.
- Reason: The secondary listing exposed more product fields than Amazon.
- Struggle/failure: The same page mixed contradictory 30 A / 360 W specifications from another product.
- Evidence: Ubuy page for ASIN B0781ZJ7GP.
- Files/commit: `be5a6a3`.
- Result: Recorded useful secondary data but rejected contradictory 30 A / 360 W text as listing contamination.
- Retry conditions: Accept conflicting data only if confirmed by the received unit or manufacturer documentation.
- Next action: Prefer physical markings and manufacturer documentation over reseller text.

<a id="elog-20260606160510"></a>
### 🟨 2026-06-06 16:05:10 -0500 - MIXED/OPEN - Selected 12 V main power supply

- Status: mixed/open
- Category: hardware
- Summary: Added the MEISHILE 12 V, 10 A, 120 W supply to the BOM, wiring table, and electrical tests.
- Reason: Project owner identified the purchased main supply.
- Evidence: Amazon ASIN B0781ZJ7GP.
- Files/commit: `3a3ffab`.
- Result: Supply selected; ratings still require confirmation from the received unit and bench measurements.
- Next action: Verify output voltage, adjustment, protection, and thermal margin.

<a id="elog-20260606155507"></a>
### 🟩 2026-06-06 15:55:07 -0500 - SUCCESS - Created authoritative wiring table

- Status: success
- Category: wiring, documentation
- Summary: Added a status-driven master table covering power, motion, motor phases, safety, toolhead, and communications.
- Reason: The system needed a continuously updated physical connection record rather than relying on a conceptual diagram.
- Evidence: `docs/hardware/WIRING_TABLE.md`.
- Files/commit: `bf2f5f7`.
- Result: All uncertain terminals remain TBD and require evidence before status promotion.
- Next action: Update the table after every component inspection, pin assignment, or wiring test.

<a id="elog-20260606154605"></a>
### 🟩 2026-06-06 15:46:05 -0500 - SUCCESS - Organized hardware integration and expanded converter behavior

- Status: success
- Category: software, hardware, documentation
- Summary: Added the AI handoff structure, BOM, interfaces, roadmap, tests, architecture decisions, firmware placeholders, and report templates. Also committed accumulated converter fill-planning and preview changes.
- Reason: Prepare for RP23CNC integration, repeatable AI handoffs, and Systems Integration reporting.
- Evidence: Repository documents and Python syntax validation.
- Files/commit: `b0ecd9a`.
- Result: Project structure now mirrors host software, motion firmware, toolhead control, testing, and reporting responsibilities.
- Next action: Complete electrical characterization before powered integration.

<a id="elog-20260605105612"></a>
### 🟩 2026-06-05 10:56:12 -0500 - SUCCESS - Updated sparse-infill handoff notes

- Status: success
- Category: software, documentation
- Summary: Consolidated the implemented sparse-infill behavior and known constraints in the handoff.
- Struggle/failure: Pattern generation required repeated fixes for clipping, compound regions, and preserving distinct lattice geometry.
- Files/commit: `a3b1459`.
- Result: Converter state became reproducible for the next development session.
- Retry conditions: Revisit algorithms when a repeatable SVG regression case demonstrates incorrect geometry.

<a id="elog-20260605092307"></a>
### 🟨 2026-06-05 09:23:07 -0500 through 10:50:32 -0500 - MIXED/OPEN - Developed sparse fill patterns

- Status: mixed/open
- Category: software
- Summary: Added selectable fill patterns, expanded pattern options, clipped generated geometry to boundaries and compound regions, introduced shared lattices, and preserved pattern identity.
- Reason: Support reportable, distinct fill strategies while keeping generated pen paths inside artwork regions.
- Struggle/failure: Early pattern implementations crossed boundaries, disappeared at edges, or collapsed different patterns into similar geometry.
- Evidence: Commits `03b8a1b`, `feb05b7`, `132241c`, `f476730`, `60f8d6d`, `cf4154c`, `34e7275`, `0ed21ee`, and `302ac5c`.
- Result: Converter supports multiple clipped sparse-infill strategies.
- Retry conditions: Replace the current clipping/generation approach only with regression coverage for compound and boundary cases.
- Next action: Validate generated patterns on physical hardware after motion bring-up.

<a id="elog-20260605090940"></a>
### 🟩 2026-06-05 09:09:40 -0500 through 09:15:25 -0500 - SUCCESS - Added preview navigation

- Status: success
- Category: software
- Summary: Added preview zoom controls followed by mouse zoom and pan interactions.
- Evidence: Commits `56a78ef` and `c3bb3ee`.
- Result: Artwork and motion previews are easier to inspect.

<a id="elog-20260605090415"></a>
### 🟩 2026-06-05 09:04:15 -0500 - SUCCESS - Chose RP23CNC and grblHAL

- Status: success
- Category: decision, firmware
- Summary: Recorded RP23CNC with grblHAL as the motion-control architecture.
- Reason: Reuse proven G-code parsing, coordinated planning, acceleration, homing, limits, and step generation.
- Evidence: Commit `690617b`; ADR-001 was added later.
- Result: Custom firmware is limited to configuration and toolhead integration unless a demonstrated requirement requires more.
- Next action: Identify the exact board revision and reproduce a known grblHAL build.

<a id="elog-20260605082830"></a>
### 🟩 2026-06-05 08:28:30 -0500 - SUCCESS - Established project repository

- Status: success
- Category: software, documentation
- Summary: Committed the initial SVG-to-G-code converter project, firmware/report folders, samples, and handoff documentation.
- Evidence: Commit `f3e2162`.
- Result: Created the baseline for subsequent software and integration work.

<a id="elog-20260605-opengl-preview-type-and-binding-bugs"></a>
### 🟥 Before 2026-06-05 - Time not recorded - STRUGGLE - OpenGL preview type and binding bugs

- Status: struggle
- Category: software
- Summary: Preview development encountered repeated paint exceptions, incorrect bed rotation, a theta uniform stuck at zero, and brittle VBO attribute binding.
- Reason: PySide6/OpenGL type and overload behavior differed from assumptions in the original implementation.
- Struggle/failure: `QVector4D` was unpacked as a tuple; bed theta sign was reversed; generic scalar `setUniformValue` selected an integer overload; raw `glVertexAttribPointer` was unreliable.
- Evidence: Resolved debugging history in `docs/HANDOFF.md`.
- Files/commit: Exact originating commits were not preserved in the current Git history.
- Result: Return a tuple, use positive bed theta, call `setUniformValue1f`, and use `setAttributeBuffer`.
- Retry conditions: Do not restore the failed forms without focused regression tests.
- Next action: Preserve future debugging events at the time they occur.

<a id="elog-20260605-theta-dp-winding-reference-failed"></a>
### 🟥 Before 2026-06-05 - Time not recorded - STRUGGLE - Theta DP winding reference failed

- Status: struggle
- Category: software
- Summary: A tangent-following winding reference excluded valid low-winding theta solutions.
- Reason: The reference itself accumulated winding, moving desirable candidates outside the search window.
- Struggle/failure: Candidate winding was encoded relative to a moving, winding reference.
- Evidence: Kinematics gotchas in `docs/HANDOFF.md`.
- Files/commit: Exact originating commit not recorded.
- Result: Use principal angles and nearest-wrap edge costs so winding emerges from the selected path.
- Retry conditions: Do not retry tangent-reference anchoring.
- Next action: Add a hard net-winding constraint later if cable management requires it.

<a id="elog-20260605-hold-steady-theta-grid-tradeoff"></a>
### 🟨 Before 2026-06-05 - Time not recorded - MIXED/OPEN - Hold-steady theta grid tradeoff

- Status: mixed/open
- Category: software, decision
- Summary: A 45-degree orientation grid made planning and execution much faster but left the bed stationary for roughly 94% of segments.
- Reason: Uniform hold-steady candidates dominated the motion cost.
- Struggle/failure: The faster result conflicted with the project goal that theta visibly participates in curve generation.
- Evidence: Measurements recorded in `docs/HANDOFF.md`.
- Files/commit: Exact experiment commit not recorded.
- Result: Grid disabled by default.
- Retry conditions: Enable only when throughput is explicitly prioritized over visible theta participation.
- Next action: Keep the tradeoff available as a documented non-default option.

<a id="elog-20260806-added-viewable-pc817-wiring-diagram"></a>
### 🟩 2026-08-06 - SUCCESS - Added viewable PC817 wiring diagram

- Status: success
- Category: hardware, documentation
- Summary: Added a standalone SVG electrical diagram for the three PC817C
  perfboard paths, including diode orientation, local pullups/filters, isolated
  grounds, and the gated A-home R6 connection.
- Evidence: `hardware/pc817-interface/pc817-perfboard-wiring-schematic.svg`.
- Result: The circuit can be inspected without relying on a Mermaid renderer or
  opening KiCad. `PERFBOARD_BUILD.md` remains the construction source of truth.
- Next action: Complete E-18 before fitting R6 or attaching the controller
  A-home wire.

<a id="elog-20260806-added-annotated-perfboard-build-map"></a>
### 🟩 2026-08-06 - SUCCESS - Added annotated perfboard build map

- Status: success
- Category: hardware, documentation
- Summary: Added an annotated component-side view of the exact 14 × 6 perfboard
  arrangement so build callouts can be read without interpreting the KiCad view.
- Evidence: `hardware/pc817-interface/pc817-perfboard-callouts.svg`.
- Result: The electrical schematic and physical component placement now have
  distinct, directly viewable diagrams.

<a id="elog-20260806-added-translucent-interconnection-overlay"></a>
### 🟩 2026-08-06 - SUCCESS - Added translucent interconnection overlay

- Status: success
- Category: hardware, documentation
- Summary: Added a translucent component-side board view with every underside
  electrical net overlaid in a distinct color and a pin/pad legend.
- Evidence: `hardware/pc817-interface/pc817-perfboard-interconnections.svg`.
- Result: The user can inspect logical component interconnections visually while
  retaining `PERFBOARD_BUILD.md` as the physical wiring source of truth.

<a id="elog-20260808-added-no-overlap-pc817-schematic"></a>
### 🟩 2026-08-08 - SUCCESS - Added no-overlap PC817 schematic

- Status: success
- Category: hardware, documentation
- Summary: Added a conventional, row-separated schematic for U1, U2, and U3
  so every connection can be followed without crossing wires.
- Evidence: `hardware/pc817-interface/pc817-clean-schematic.svg`.
- Result: The project has separate visual artifacts for physical placement,
  logical net overlay, and clear electrical signal flow.

<a id="elog-20260809-verified-rp23cnc-a-home-electrical-requirement"></a>
### 🟨 2026-08-09 - MIXED/OPEN - Verified RP23CNC A-home electrical requirement

- Status: mixed/open
- Category: hardware
- Summary: Reviewed RP23CNC V1.0 schematic page 4. The A-axis `LIMA` input is
  a 12 V active-low, switch-to-`GND1` optocoupler-input path with a 2 kΩ series
  resistor, not a 3.3 V or 5 V logic input.
- Evidence: `https://github.com/phil-barrett/RP23CNC/blob/main/Schematic/V1.0%20schematic.pdf`, page 4; `Documentation/featurelist.md` identifies limit inputs as 12 V compatible.
- Result: The expected idle input voltage is approximately 12 V and assertion
  is a low-side sink. However, the generic purchased PC817C is specified at a
  50% minimum CTR at 5 mA; U3's approximately 5 mA LED drive cannot guarantee
  the approximately 5.3 mA required by this input. R6/A_HOME remains open.
- Next action: Add and test a controller-side output driver, or select an
  optocoupler with guaranteed CTR sufficient for the 5.3 mA sink load.

<a id="elog-20260810-minimized-and-verified-pc817-layout"></a>
### 🟩 2026-08-10 - SUCCESS - Minimized and verified PC817 layout

- Status: success with bench follow-up
- Category: hardware, rp23cnc-software
- Summary: Rebuilt the 14 × 6 all-through-hole PC817 interface around
  channel-aligned connector pins, rotated reverse-direction U3 180 degrees,
  omitted optional C3 rail bypassing, and moved `HOME_ARM` from unavailable GP10 to
  exposed GPIO20.
- Reason: The original perfboard was difficult to wire and its recovered route
  contained electrical errors. Bench work also found U1 pin 2 unconnected and
  an unresolved GP8 idle-pullup fault.
- Evidence: KiCad 10.0.5 reports zero ERC errors, zero error-level DRC errors,
  zero unconnected items, and zero schematic-parity issues. Route complexity
  fell from 110 segments / 337.35 mm to 38 segments / 161.83 mm with no vias.
  An exported-netlist audit matched all 46 schematic component pins to their
  PCB reference/pad/net assignments.
  The installed U3 sample switched a 12 V / 2.2 kΩ test load from about 12 V
  idle to 0.2 V asserted. The GPIO20 firmware compiled for
  `rp2040:rp2040:sparkfun_promicrorp2350` at 73,212 bytes program storage and
  11,708 bytes dynamic memory.
- Result: `pc817-perfboard-v2-minwire.kicad_pcb` is the current rebuild source.
  Firmware and interface documents now use GPIO20 for `HOME_ARM`.
- Next action: Rebuild, verify U1/U2 idle and asserted levels, repeat the U3
  load test, then fit R6 only if U3 passes.

<a id="elog-20260810-passed-all-pc817-bench-channels"></a>
### 🟩 2026-08-10 - SUCCESS - Passed all PC817 bench channels

- Status: success with controller-harness follow-up
- Category: hardware
- Summary: Completed U1, U2, U3, and isolation tests on the assembled
  three-channel PC817 board.
- Struggle/failure: U1 initially had its pin-2/ENA connection missing. U2
  initially failed because one wire was disconnected. GP8 initially read low
  because the Pro Micro 3.3 V/GND wires had not been connected to the tool-side
  terminal.
- Evidence: After repairs, U1 GP8 was 3.311 V unloaded and the Pro Micro test
  sketch changed it HIGH/LOW as ENA was opened/grounded. U2 GPIO20 likewise
  changed HIGH/LOW as AUX0 was opened/grounded. U3 held about 12 V idle and
  0.2 V asserted through the 12 V / 2.2 kΩ simulated `LIMA` load. Final
  `CTRL_GND` to `TOOL_GND` continuity test was open.
- Result: The board's three isolated channels work with the specified bench
  stimuli. A direct `A_HOME` wire or 0 Ω R6 link is valid for the tested U3
  sample.
- Next action: Do not infer actual RP23CNC ENA/Aux0 terminal behavior from the
  simulation; complete F-05 and the remaining E-18 system tests before
  connecting the controller harness.

<a id="elog-20260810-recorded-recommended-system-test-sequence"></a>
### 🟩 2026-08-10 - SUCCESS - Recorded recommended system test sequence

- Status: implemented
- Category: hardware, rp23cnc-software
- Summary: Added a separate dependency-ordered operating sequence for the
  existing test plan, from pre-power inspection through integrated validation.
- Reason: The formal test plan defines individual pass conditions but did not
  provide a concise execution order for safe staged bring-up.
- Evidence: `docs/testing/RECOMMENDED_TEST_SEQUENCE.md`.
- Result: The sequence makes E-17, supply/regulator checks, F-05, E-18,
  N20 no-load testing, and T-01 explicit gates before their dependent work.
- Next action: Record bench results in `TEST_PLAN.md` and dated lab notes as
  tests are actually performed.

<a id="elog-20260810-adopted-direct-header-toolhead-harness"></a>
### 🟩 2026-08-10 - SUCCESS - Adopted direct-header toolhead harness

- Status: implemented, harness verification pending
- Category: hardware, rp23cnc-software
- Summary: Adopted separate board-specific connectors: DRV8833 logic on
  consecutive GP4–GP7 and PC817 on consecutive `GND`, `RST` NC, `3V3`, GP29,
  GP28, GP27.
- Evidence: `hardware/pc817-interface/PRO_MICRO_JST_HARNESS.md` and the
  regenerated v2 KiCad design.
- Result: PC817 firmware signals are now GP29 M3/M5, GP28 HOME_ARM, and GP27
  A_HOME; no connector position uses reset.
- Next action: Repeat E-18 U1/U2/U3/isolation checks after repinning.

<a id="elog-20260811-reconciled-e-stop-and-hd064rt-topology"></a>
### 🟨 2026-08-11 - HARDWARE/PLANNED - Reconciled E-stop and HD064RT topology

- Status: planned; E-19 required before any powered operation.
- Category: hardware, rp23cnc-software
- Summary: Recorded the installed HCDC HD064RT eight-channel DIN fuse module as
  the post-relay motor/tool distribution point and assigned the purchased
  mxuteuk HB2-BS544's two NC contacts independently to RP23CNC Halt and K1
  coil interruption.
- Reason: Earlier advice incorrectly proposed redundant inline holders instead
  of using the installed DIN distribution hardware.
- Result: The planned E-stop topology keeps RP23CNC alive on a separately fused
  control branch while K1 removes positive 12 V from HD064RT OUT1-OUT4 (X, Y,
  A, and D36V50F6). E-19 is the required verification gate.
- Evidence: `docs/hardware/ESTOP_TOPOLOGY.md`, the purchased-switch wiring
  diagram, `docs/hardware/references/RP23CNC-user-manual.pdf` pages 4, 9, 29,
  and 30, and the HD064RT product identification.
- Risk: K1 selection, physical RP23CNC E-stop terminals/polarity, FMAIN/FCTRL
  hardware, branch fuse values, and all powered behavior remain unverified.

<a id="elog-20260811-reassigned-hx711-to-adjacent-gp0-gp1-pins"></a>
### 🟩 2026-08-11 - SUCCESS - Reassigned HX711 to adjacent GP0/GP1 pins

- Status: implemented; bench verification pending.
- Category: hardware, rp23cnc-software
- Summary: Moved HX711 `DOUT` and `SCK` from GP2/GP3 to GP0/GP1 so the sensor
  JST can use a cleaner adjacent-header location beside the crowded PC817
  harness.
- Evidence: `docs/hardware/WIRING_TABLE.md` rows TH-010/TH-011 and both
  matching Arduino sketches.
- Result: GP0 is `DOUT`; GP1 is `SCK`; no existing project assignment uses
  either pin.
- Next action: Compile the updated sketches and complete E-07/E-08 after the
  physical sensor harness is connected.

<a id="elog-20260812-recorded-load-cell-wire-mapping"></a>
### 🟩 2026-08-12 - SUCCESS - Recorded load-cell wire mapping

- Status: documented; E-07 calibration pending.
- Category: hardware
- Summary: Recorded the selected uxcell 300 g load cell's supplied wire map:
  Red `EXC+` to HX711 `E+`, Black `EXC-` to `E-`, Green `SEN+` to `A+`, and
  White `SEN-` to `A-`.
- Evidence: Manufacturer specification supplied by the project owner.
- Next action: Verify the received connector and calibrate the installed load
  cell in E-07.

<a id="elog-20260812201639"></a>
### 🟨 2026-08-12 20:16:39 -0500 - MIXED/OPEN - Advanced toolhead perfboard wiring

- Status: physical assembly implemented; unpowered and powered verification pending.
- Category: hardware
- Summary: All intended Pro Micro toolhead connections and all four DRV8833
  logic pins were wired. The DRV8833 and S7V8F5 now share a perfboard, with a
  two-pin JST position reserved for the arriving 6 V twisted pair.
- Evidence: Project-owner work report; `docs/hardware/WIRING_TABLE.md` rows
  PWR-009 through PWR-011B and TH-002 through TH-005.
- Result: `OUT1` and `OUT2` remain intentionally open pending the 22 AWG
  twisted motor pair and unloaded direction test. New E-14B checks the
  completed perfboard before its first 6 V connection.
- Risk: No continuity, short-circuit, rail, driver-enable, or motor behavior
  result is implied by physical wiring alone.
- Next action: Complete the remaining E-14B signal/isolation checks and record
  exact rail readings; test the upstream D36V50F6 in E-14 before fitting the
  motor lead and running E-05/T-01.

<a id="elog-20260812202203"></a>
### 🟩 2026-08-12 20:22:03 -0500 - SUCCESS - Powered toolhead local branches from a 6 V bench supply

- Status: partial E-14B/E-15A pass; upstream and loaded testing pending.
- Category: hardware
- Summary: After continuity checks, a bench supply set to 6 V was connected to
  the toolhead JST. The DRV8833 received its correct supply rail, and the
  S7V8F5 supplied the Pro Micro at its correct voltage.
- Evidence: `docs/report/lab-notes/2026-08-12-e-14b-toolhead-local-power.md`.
- Result: The local 6 V branch and 5 V controller branch are now
  bench-verified. No motor was attached; no assertion is made about the
  upstream D36V50F6, cable harness, motor transients, noise, ripple, or heat.
- Next action: Record exact readings, complete/record the remaining E-14B
  isolation checks, then run E-14 and the remaining E-15A conditions.

<a id="elog-20260812202625"></a>
### 🟩 2026-08-12 20:26:25 -0500 - SUCCESS - Confirmed Pro Micro logic-harness continuity

- Status: E-14B signal continuity passed; controller-isolation recording and
  powered functional tests remain.
- Category: hardware
- Summary: Continuity was checked successfully for every currently wired
  conductor connected to the Pro Micro, including the DRV8833 logic interface.
- Evidence: Project-owner bench report; updated
  `docs/report/lab-notes/2026-08-12-e-14b-toolhead-local-power.md`.
- Result: The local physical pin map is now continuity-checked. This validates
  conductor endpoints, but does not prove firmware polarity, DRV8833 behavior,
  PC817 functional isolation, or motor direction.
- Next action: Record exact rail readings, test the D36V50F6 in E-14, and fit
  the motor pair only for E-05/T-01.

<a id="elog-20260812203500"></a>
### 🟥 2026-08-12 20:35:00 -0500 - STRUGGLE - Exact DRV8833 module corrected generic sleep/fault labels

- Status: initial interpretation was incorrect; resolved by the 2026-08-13 firmware correction.
- Category: hardware, rp23cnc-software
- Summary: The owner supplied Amazon ASIN B08RMWTDLM, identifying the installed
  ACEIRMC DRV8833 board. Its listing states that `ULT` is low-level sleep and
  `EEP` is the output-protection/fault pin, opposite the prior generic mapping.
- Struggle/failure: The existing GP6→`EEP` and GP7→`ULT` wires passed a
  continuity test, but continuity cannot detect swapped functional labels.
- Evidence: [ACEIRMC B08RMWTDLM product listing](https://www.amazon.com/dp/B08RMWTDLM),
  seller description; `docs/report/lab-notes/2026-08-12-e-14b-toolhead-local-power.md`.
- Result: The exact labels showed that the *existing physical harness* was
  right: GP7→`ULT` and GP6→`EEP`. The previously assigned firmware constants
  were reversed.
- Next action: Correct the firmware mapping, inspect the `J2` solder bridge,
  and complete E-14C before fitting the N20 or running any motor command.

<a id="elog-20260813-corrected-drv8833-firmware-mapping-without-harness-rework"></a>
### 🟩 2026-08-13 - SUCCESS - Corrected DRV8833 firmware mapping without harness rework

- Status: code mapping corrected; E-14C functional verification remains open.
- Category: hardware, rp23cnc-software
- Summary: Retained the continuity-checked ACEIRMC harness: GP7 drives `ULT`
  (low-true sleep) and GP6 reads `EEP` (protection/fault). Updated the bench
  and integrated firmware constants, wiring table, test plan, and harness note.
- Evidence: Project-owner continuity report and [ACEIRMC B08RMWTDLM product listing](https://www.amazon.com/dp/B08RMWTDLM).
- Result: No physical driver-end rewiring is needed. The software now drives
  the pin wired to `ULT` and reads the pin wired from `EEP`.
- Next action: With no motor connected, inspect/record J2 and run E-14C; then
  attach the motor only for the unloaded E-05 direction test.

<a id="elog-20260813-made-e-05-a-one-shot-boot-test"></a>
### 🟩 2026-08-13 - SUCCESS - Made E-05 a one-shot boot test

- Status: implemented; physical E-05 test pending.
- Category: hardware, rp23cnc-software
- Summary: Changed the N20 no-load direction sketch to wait three seconds after
  boot, run each direction for 500 ms with a two-second pause, then stop and
  sleep the DRV8833.
- Reason: A normal USB cable can back-power the Pro Micro's 5 V rail while the
  toolhead's 6 V supply is powering its local regulator. The test must work
  after USB is unplugged.
- Result: Upload with 6 V disconnected, unplug USB, then apply 6 V to perform
  the direction test. Serial output is optional rather than required.

<a id="elog-20260813-verified-n20-bidirectional-motion-at-the-toolhead"></a>
### 🟨 2026-08-13 - MIXED/OPEN - Verified N20 bidirectional motion at the toolhead

- Status: direction verified; connection reliability and no-load current remain open.
- Category: hardware, rp23cnc-software
- Summary: The one-shot E-05 test moved the N20 in both directions from a 6 V
  bench supply. Its first pulse retracted/lifted the pen; its reverse pulse
  moved the pen down.
- Evidence: Project-owner observation; during pre-motion diagnosis `ULT` rose
  to approximately 3.3 V, `EEP` remained approximately 2.98 V, and one output
  switched to the 6 V motor rail.
- Result: The installed code mapping GP7→`ULT`, GP6←`EEP`, and GP4/GP5 motor
  control are functionally proven. A suspected intermittent motor-path
  connection must be repaired and flex-tested before no-load current or loaded
  actuator work.
- Next action: Recheck and strain-relieve both `OUT1`/`OUT2` motor connections,
  record E-05 no-load current, then proceed to E-06 only with a current limit.

<a id="elog-20260814-repaired-intermittent-drv8833-output-solder-joint"></a>
### 🟩 2026-08-14 - SUCCESS - Repaired intermittent DRV8833 output solder joint

- Status: bidirectional motor drive is reliable; no-load current measurement remains open.
- Category: hardware
- Summary: The suspected motor-path intermittency was traced to one inadequately
  soldered DRV8833 output pin. The joint was repaired and the N20 now runs
  reliably under the E-05 one-shot direction test.
- Evidence: Project-owner post-repair test report.
- Result: The motor, output pair, driver, and tested firmware operate
  bidirectionally. The earlier output-path reliability risk is resolved.
- Next action: Measure and record E-05 no-load current at 6 V before any
  loaded/current-limited E-06 testing.

<a id="elog-20260814-passed-e-05-n20-no-load-current-test"></a>
### 🟩 2026-08-14 - SUCCESS - Passed E-05 N20 no-load current test

- Status: E-05 passed; loaded/stall characterization remains separate.
- Category: hardware
- Summary: At a 6.0 V bench input, toolhead idle current was 0.017 A. The N20
  drew 0.043 A while retracting/lifting and 0.043 A while lowering the pen.
- Evidence: Project-owner bench measurements after repair of the DRV8833 output
  solder joint.
- Result: The measured motor contribution is approximately 0.026 A in either
  direction, confirming low no-load demand on the current 6 V rail and driver.
- Next action: Do not hand-stall the actuator. Define a controlled E-06
  current-limited test only if its result is needed for the pen mechanism.

<a id="elog-20260814-passed-e-15a-toolhead-rails-during-n20-motion"></a>
### 🟩 2026-08-14 - SUCCESS - Passed E-15A toolhead rails during N20 motion

- Status: motor-only E-15A passed; sensor and final-rail characterization remain open.
- Category: hardware
- Summary: With a 6.0 V bench input, the DRV8833 motor rail held near 6 V and
  the S7V8F5 logic rail held near 5 V while the N20 moved in both directions.
  The Pro Micro did not reset.
- Evidence: Project-owner bench measurements and observation.
- Result: The present 6 V motor and local 5 V logic branches operate together
  without an observed rail collapse during the unloaded direction test.
- Next action: Characterize HX711/load cell and TMAG5273 separately; repeat
  power characterization after the upstream D36V50F6 is installed.

<a id="elog-20260814-required-complete-records-for-every-e-series-test"></a>
### 🟩 2026-08-14 - SUCCESS - Required complete records for every E-series test

- Status: implemented for future E-series work.
- Category: documentation, hardware
- Summary: Strengthened the test-plan and lab-note requirements so every E-*
  test records its configuration, procedure, measurements, difficulties,
  failed attempts, corrective actions, repeat result, and evidence. When code
  or commands are used, the exact test version is embedded in a code block.
- Reason: A simple pass/fail record does not preserve enough information to
  reproduce bench work or understand how a defect was overcome.
- Evidence: `docs/testing/TEST_PLAN.md`, `docs/report/LAB_NOTE_TEMPLATE.md`,
  and `docs/report/lab-notes/README.md`.
- Result: Future electrical-characterization tests have a consistent, auditable
  record that includes both failure/recovery history and passing evidence.

<a id="elog-20260814-started-e-07-hx711-calibration"></a>
### 🟨 2026-08-14 - MIXED/OPEN - Started E-07 HX711 calibration

- Status: test fixture and record prepared; bench readings pending.
- Category: hardware, rp23cnc-software
- Summary: Added a dedicated HX711-only E-07 sketch using GP0/GP1 and a dated
  lab note containing the exact source code, required power isolation, and
  known-mass procedure.
- Reason: Begin load-cell calibration without energizing the motor driver or
  combining sensor behavior with the separate TMAG5273 test.
- Evidence: `firmware/pen_pressure/e07_hx711_calibration/e07_hx711_calibration.ino`
  and `docs/report/lab-notes/2026-08-14-e-07-hx711-calibration.md`.
- Next action: Upload over USB with the 6 V JST disconnected; tare unloaded,
  record idle readings, then record stable deltas for known masses.

<a id="elog-20260814-hx711-first-raw-reading-attempt-passed-communication"></a>
### 🟨 2026-08-14 - MIXED/OPEN - HX711 first raw-reading attempt passed communication

- Status: electrical response proven; repeatable mechanical zero/calibration pending.
- Category: hardware
- Summary: The HX711 on GP0/GP1 reported ready data and large signed raw-count
  changes when the pen/load path was loaded. The initial unloaded tare was
  47,909 counts, but the resting zero shifted after the load was released.
- Struggle/failure: The first trial cannot be calibrated because the post-load
  condition did not return to the original mechanical baseline. This is likely
  force-path position/preload or friction/hysteresis, not an ADC communication
  fault.
- Evidence: Full serial capture is embedded in
  `docs/report/lab-notes/2026-08-14-e-07-hx711-calibration.md`.
- Next action: Repeat from a defined retracted/no-contact position, then use a
  scale or known forces at the pen tip to obtain two stable calibration points.

<a id="elog-20260814-prepared-e-07b-uart-toolhead-service-test"></a>
### 🟨 2026-08-14 - MIXED/OPEN - Prepared E-07B UART toolhead service test

- Status: firmware compiled; physical service-adapter harness not yet connected.
- Category: hardware, rp23cnc-software
- Summary: Prepared a GP20/GP21 UART1 diagnostic interface so the toolhead can
  retain its local 6 V/5 V/3.3 V power path while a PC receives HX711 telemetry
  and issues individual, safety-limited N20 steps. The Pro Micro USB-C port is
  unplugged during this test; the USB-to-TTL adapter connects GND/RX/TX only
  and its VCC remains open.
- Reason: The normal USB-C port would introduce a second 5 V source during
  motor-powered force calibration. Direct known-mass loading of the gray block
  proved the sensor but was mechanically nonrepeatable.
- Evidence: `firmware/pen_pressure/e07b_hx711_actuator_steps/e07b_hx711_actuator_steps.ino`
  compiled with `arduino-cli` for `rp2040:rp2040:sparkfun_promicrorp2350`.
- Next action: Connect the service adapter, upload E-07B with 6 V disconnected,
  then test pen-tip force on a digital scale with 6 V enabled and the onboard
  USB-C unplugged.

<a id="elog-20260814-corrected-e-07b-uart1-serial-instance"></a>
### 🟨 2026-08-14 - MIXED/OPEN - Corrected E-07B UART1 serial instance

- Status: corrected firmware compiled; re-upload and live telemetry pending.
- Category: hardware, rp23cnc-software
- Summary: The UART adapter itself passed a TXD-to-RXD loopback test, but the
  first E-07B program had no output and GP20 was about 160 mV. Investigation of
  the installed Arduino-Pico core showed that `Serial1` is UART0; GP20/GP21 are
  UART1 and require the `Serial2` object. The sketch now uses `Serial2`.
- Struggle/failure: The original `Serial1` selection compiled successfully but
  could not route UART0 to GP20, so compilation alone was insufficient evidence
  of the intended UART pin mapping.
- Evidence: E-07B recompiled for `rp2040:rp2040:sparkfun_promicrorp2350` after
  the `Serial2` correction. Adapter loopback and voltage observations were
  reported by the project owner.
- Next action: Upload the corrected E-07B source with 6 V disconnected; then
  power the toolhead locally and confirm its startup banner at 115200 baud.

<a id="elog-20260814-passed-e-07b-uart-service-bring-up"></a>
### 🟩 2026-08-14 - SUCCESS - Passed E-07B UART service bring-up

- Status: GP20/GP21 UART telemetry is available for powered toolhead testing.
- Category: hardware, rp23cnc-software
- Summary: After re-uploading the corrected `Serial2` E-07B sketch, startup
  telemetry appeared through the DSD TECH SH-U09C2 adapter at 115200 baud while
  the toolhead operated from its local 6 V supply and the Pro Micro USB-C port
  was unplugged.
- Evidence: Project-owner live Serial Monitor observation; E-07 lab note and
  TH-016/TH-017 wiring-table entries.
- Result: The temporary service UART is verified. E-07 force calibration is
  still open and must now proceed through pen-tip/digital-scale measurements.

<a id="elog-20260814-first-e-07b-automated-pen-tip-contact"></a>
### 🟨 2026-08-14 - PARTIAL - First E-07B automated pen-tip contact

- Status: first instrumented contact point passed; repeatability and additional
  force levels remain open.
- Category: hardware, rp23cnc-software
- Summary: The first absolute load-cell threshold caused false positives from
  normal lead-screw/mechanism load transfer. The E-07B approach was revised to
  learn three no-contact 50 ms pulse changes and stop on a 50,000-count
  residual. The revised test stopped on pulse 4 at a measured 49.4 g / 0.485 N
  pen-tip force, reporting `hx_delta=-284196` and `residual=-124308`.
- Evidence: live UART capture and scale observation recorded in the dated E-07
  lab note; provisional magnitude is about 5,753 counts/g with negative sign.
- Next action: lift off, verify return-to-zero, and record at least two more
  gentle scale-force points before setting a production calibration factor.

<a id="elog-20260814-passed-e-08-hx711-rate-and-noise-measurement"></a>
### 🟩 2026-08-14 - SUCCESS - Passed E-08 HX711 rate and noise measurement

- Status: the installed force-loop timing evidence is available.
- Category: hardware, rp23cnc-software
- Summary: Two stationary 15-second HX711 windows each returned 179 samples,
  establishing an installed rate of 11.933 Hz. Peak-to-peak noise was 300 and
  484 counts; standard deviation was 69.1 and 120.5 counts.
- Evidence: E-08 UART result blocks, exact source fingerprint, and dated E-08
  lab note.
- Result: Use a three-ready-sample median (about 0.25 s) and no more than about
  4 Hz correction cadence after actuator settling. Mechanical preload remains
  the dominant force uncertainty, not ADC noise.

<a id="elog-20260814-e-09-qwiic-i2c-startup"></a>
### 🟥 2026-08-14 - BLOCKED - E-09 Qwiic I2C startup

- Status: service UART passed; magnetic-sensor bus diagnosis is required.
- Category: hardware, rp23cnc-software
- Summary: E-09's deferred I2C initialization printed its pre-I2C message but
  did not return after command `i`. This ruled out the prior UART1 mapping
  issue and localized the failure to the Qwiic/TMAG I2C stage.
- Evidence: UART capture in the dated E-09 lab note.
- Next action: with power off, verify GP16/SDA, GP17/SCL, 3V3, and TOOL_GND
  continuity and absence of shorts; with power on, measure sensor 3.3 V and
  the idle SDA/SCL levels before retrying E-09.

<a id="elog-20260814-passed-e-09-tmag5273-intended-wiring-test"></a>
### 🟩 2026-08-14 - SUCCESS - Passed E-09 TMAG5273 intended-wiring test

- Status: corrected TMAG I2C wiring and bench magnetic response are verified.
- Category: hardware, rp23cnc-software
- Summary: Correcting the signal pair to GP16/SDA and GP17/SCL restored sensor
  communication. Stable near-magnet magnitude was 7.51 mT with a 0.28 mT span;
  far magnitude was 0.24 mT with a 0.25 mT span; return over the magnet was
  7.44 mT.
- Evidence: E-09 exact-source fingerprint and UART readings in the dated lab
  note.
- Result: A conservative initial magnitude threshold is 3.5 mT with 1.0 mT
  hysteresis. Final A_HOME scan geometry remains E-18 work.

<a id="elog-20260814-e-18-repinned-pc817-harness-pre-check"></a>
### 🟨 2026-08-14 - PARTIAL - E-18 repinned PC817 harness pre-check

- Status: repinned harness accepted; actual RP23CNC terminal integration is
  still required.
- Category: hardware
- Summary: With all power disconnected, CTRL_GND to TOOL_GND had no continuity.
  After powering only the toolhead side, TOOL_3V3 measured 3.3 V and GP29
  measured 2.739 V relative to TOOL_GND, a valid idle HIGH level.
- Evidence: dated E-18 repinned-harness lab note, project-owner multimeter
  readings, earlier successful U1/U2/U3 5 V / 12 V + 2.2 kOhm bench evidence,
  and previously recorded GP29/GP28/GP27 harness continuity.
- Next action: F-05 must verify the real RP23CNC ENA and Aux0 terminal
  behavior and LIMA input before the controller harness is connected.

<a id="elog-20260814-passed-e-17-rp23cnc-pre-power-inspection"></a>
### 🟩 2026-08-14 - SUCCESS - Passed E-17 RP23CNC pre-power inspection

- Status: controller is cleared for USB-only baseline flashing.
- Category: hardware, rp23cnc-software
- Summary: Magnified visual inspection found good solder joints without visible
  bridges. With all power removed, the main 12 V positive-to-negative and the
  labeled 5 V rail-to-ground continuity checks both had no beep.
- Evidence: dated E-17 lab note; saved Web Builder configuration and UF2 build
  record with SHA-256.
- Next action: flash the USB-only grblHAL baseline and capture its F-01 boot
  banner before attaching controller I/O or 12 V machine power.

<a id="elog-20260814-passed-f-01-rp23cnc-grblhal-baseline-boot"></a>
### 🟩 2026-08-14 - SUCCESS - Passed F-01 RP23CNC grblHAL baseline boot

- Status: controller firmware baseline is running over native USB.
- Category: rp23cnc-software, hardware
- Summary: The generated four-axis RP2350/RP23U5XBB UF2 booted on COM9.
  `$I` reported grblHAL 1.1f.20260813, XYZA, W5500 detection, and the
  SD-card/Ymodem plugins expected from the saved Web Builder configuration.
- Evidence: dated F-01 lab note, build record, saved JSON configuration, UF2
  SHA-256, and project-owner ioSender capture.
- Next action: capture the initial `$$` settings dump before changing settings;
  then perform unpowered F-03/F-04 and controller output F-05 tests.

<a id="elog-20260814-f-01-first-run-control-input-alarm"></a>
### 🟨 2026-08-14 - PARTIAL - F-01 first-run control-input alarm

- Status: baseline firmware is valid; temporary control-input inversion is
  required before settings can be queried or changed from the console.
- Category: rp23cnc-software, hardware
- Summary: `SIGNALS:HSE` and `ALARM:10` caused `$ $` and `$14=70` console
  commands to return error 79 because grblHAL blocks commands during a critical
  event. The board manual identifies the same initial condition and directs
  using ioSender's Control signals settings UI to invert Feed Hold, Cycle
  Start, and E-stop, then reboot.
- Evidence: project-owner ioSender console capture and RP23CNC user manual,
  page 23.
- Next action: apply the documented temporary inversion through ioSender, then
  capture the settings dump and continue unpowered I/O testing.

<a id="elog-20260814155936"></a>
### 🟩 2026-08-14 15:59:36 -0500 - SUCCESS - Cleared RP23CNC first-run control alarm

- Status: controller reached `IDLE`; initial settings capture remains next.
- Category: rp23cnc-software, hardware, test
- Summary: With isolated-input 12 V present and main 12 V machine power,
  drivers, motors, and PC817 controller-side wiring still disconnected, the
  project owner used ioSender's saved control-signal inversion and clicked
  **Unlock**. ioSender changed from `ALARM:10` to `IDLE` and displayed
  `Caution: Unlocked`.
- Struggle/failure: Before the isolated-input supply and inversion were made
  active, grblHAL showed `SIGNALS:HSE` and blocked console configuration writes
  with error 79.
- Evidence: project-owner ioSender screenshot; dated F-01 lab note.
- Result: The alarm condition is resolved for the present bench configuration.
  No motion output or controller-to-toolhead electrical connection has been
  tested.
- Next action: send `$$` while `IDLE`, preserve the full settings dump, then
  continue F-03/F-04 and F-05 with machine loads disconnected.

<a id="elog-20260814160300"></a>
### 🟨 2026-08-14 16:03:00 -0500 - MIXED/OPEN - Isolated missing grblHAL settings-list response

- Status: USB commands work; use the ioSender settings UI as the present
  configuration-reading path.
- Category: rp23cnc-software, test
- Summary: In `IDLE`, the controller echoed `$$` without returning a settings
  list. `$HELP` immediately returned the command help-topic list, including
  Settings, Control signals, and all axis groups. `$HELP Settings` then
  returned the supported setting IDs/descriptions and `ok`, but not their
  current values.
- Evidence: project-owner console capture and dated F-01 lab note.
- Result: Communication and normal-command parsing are proven. The missing
  response is limited to the `$$` settings-list path or its display in this
  firmware/sender combination.
- Next action: select **Settings: Grbl → Reload** to obtain the current
  configuration, without changing or saving values; investigate `$$` only if
  it later blocks configuration export or recovery.

<a id="elog-20260814161000"></a>
### 🟩 2026-08-14 16:10:00 -0500 - SUCCESS - Passed F-02 RP23CNC converter-command parser dry run

- Status: parser acceptance is verified; physical STEP/DIR output testing is
  next.
- Category: rp23cnc-software, test
- Summary: With only USB and `ISO 12V` connected, the controller accepted
  `G21`, `G90`, zero-distance XYZA `G0`/`G1`, `M3`, `G4 P0.1`, `M5`, and `M2`.
  Program end reported `M5` in the final modal state.
- Evidence: exact ioSender transcript in the dated F-02 lab note.
- Result: The converter's present G-code interface subset parses on the
  flashed RP23CNC build. No physical output/load claim is implied because all
  driver, motor, and PC817 controller-side connections remained detached.
- Next action: F-03 unpowered STEP/DIR/ENABLE identification and polarity
  test.

<a id="elog-20260814163000"></a>
### 🟩 2026-08-14 16:30:00 -0500 - SUCCESS - Passed F-03 RP23CNC X/Y/A bare-output test

- Status: controller-side X/Y/A stepper signals are characterized; TB6600
  input polarity/topology remains the next physical interface test.
- Category: hardware, rp23cnc-software, test
- Summary: For X, Y, and A, `DIR` held 0 V for a positive logical move and 5 V
  for a negative logical move. `STEP` was 0 V idle and registered about 50 mV
  on a DC meter only while moving. `EN` was 5 V idle and 0 V only during moves.
- Evidence: complete procedure and measurements in the dated F-03 lab note;
  wiring-table entries MOT-001 through MOT-009.
- Result: All three controller output groups have the same observed contract:
  5 V direction logic, pulsed STEP, and active-low enable. No TB6600, motor,
  or PC817 controller-side wire was attached.
- Risk/limitation: a DC meter averages STEP pulses and does not verify pulse
  width or edge quality. E-03 will prove actual TB6600 input compatibility.
- Next action: perform F-04 limit input tests before connecting drivers, then
  establish one TB6600's final input wiring under E-03.

<a id="elog-20260814164500"></a>
### 🟨 2026-08-14 16:45:00 -0500 - MIXED/OPEN - Selected X/Y SPDT roller limit switches

- Status: X/Y switch part is selected; controller wiring and polarity are not
  yet verified.
- Category: hardware, wiring, test
- Summary: The project owner identified the X/Y switches as HiLetgo KW12-3
  roller-lever SPDT microswitches. The documented plan uses their `COM` and
  `NC` contacts for a fail-safe circuit.
- Evidence: Amazon ASIN B07X142VGC and hardware selection change note
  `HW-20260814-004`.
- Result: F-04 now has a defined switch part, but cannot start until each
  received switch's terminal behavior and the exact RP23CNC input-pair labels
  are inspected.
- Next action: meter-check `COM`-`NC` with the lever released/pressed, provide
  a close controller-terminal photo, then wire and run F-04.

<a id="elog-20260814170000"></a>
### 🟨 2026-08-14 17:00:00 -0500 - MIXED/OPEN - Staged temporary X/Y limit-switch harness before drag-chain routing

- Status: short bench leads are the next F-04 fixture; permanent moving cable
  routing is deliberately deferred.
- Category: hardware, wiring, mechanical
- Summary: The project owner will connect the selected X/Y switches with basic
  short wires to verify their operation and RP23CNC connection before using the
  crowded drawer-side drag chain. That chain currently fits the 4-conductor
  shielded motor cable tightly and may require replacement with a larger,
  suitable-radius chain for the remaining moving conductors.
- Reason: A visible temporary harness isolates limit-switch electrical testing
  from unresolved cable-carrier capacity and bend-radius constraints.
- Evidence: project-owner wiring plan; BOM and roadmap updates.
- Result: Permanent X/Y limit routing is not authorized until the selected
  carrier's internal envelope, dynamic bend radius, cable fill, and free travel
  are measured against the complete harness.
- Next action: F-04 switch continuity check on short leads, then inspect the
  controller terminal labels. Evaluate the alternate drag chain in place before
  installing permanent cable.

<a id="elog-20260814173000"></a>
### 🟨 2026-08-14 17:30:00 -0500 - HARDWARE/OPEN - Initial E-stop uses RP23CNC Halt input

- Status: planned; no E-stop conductor or configuration change has been made.
- Category: hardware, safety, rp23cnc-software
- Summary: The initial E-stop architecture uses NC-A from the purchased
  mxuteuk 2NC mushroom across the RP23CNC's 12 V opto-isolated Halt input.
  NC-B remains insulated. K1 and its flyback diode are excluded from the
  project, rather than being purchase prerequisites.
- Reason: This follows the RP23CNC manual's supported control-input method and
  avoids representing a relay-based motor-energy-removal design as required.
- Next action: identify the installed E-stop terminal pair, meter-check SW1,
  perform E-19, then set and verify the NC-compatible E-stop inversion.

<a id="elog-20260815090000"></a>
### 🟨 2026-08-15 09:00:00 -0500 - HARDWARE/PARTIAL - Recorded TB6600 factory switch state

- Status: E-02 partial; no powered driver or motor test has occurred.
- Category: hardware, test
- Summary: The reported factory state is SW2/SW4 ON and SW1/SW3/SW5/SW6 OFF.
  A clear received-label photograph maps it to 8 microsteps (1600 pulses/revolution)
  and 2.0 A.
- Result: The factory current exceeds the selected motor's 1.5 A/phase rating.
  Subject to confirmation of each received unit's printed table, E-04 will set
  SW4 ON/SW5 ON/SW6 OFF before the first motor-power test.
- Risk: TB6600 clones can use different switch tables; all three labels and
  switch numbering must be photographed/confirmed before changing them.

<a id="elog-20260815100000"></a>
### 🟨 2026-08-15 10:00:00 -0500 - HARDWARE/PLANNED - Selected A-axis TB6600 baseline from measured 12:1 reduction

- Status: configuration baseline selected; it is not yet physically set or
  calibrated.
- Category: hardware, rp23cnc-software, motion
- Summary: The project owner measured 12 motor rotations for one bed rotation.
  The selected A-axis baseline remains the received TB6600's 8-microstep row
  (`SW1 OFF`, `SW2 ON`, `SW3 OFF`), rather than moving to 16 or 32 microsteps.
  With the 1.8 degree motor, this yields 1,600 pulses per motor revolution,
  19,200 pulses per bed revolution, and 0.01875 bed degree per pulse.
- Result: Under the established motor-shaft-degree A contract, the initial
  grblHAL A calibration is 4.444444 steps per A degree; one bed revolution is
  4,320 commanded A degrees. The 1.5 A/phase current row remains the required
  current baseline (`SW4 ON`, `SW5 ON`, `SW6 OFF`).
- Reason: The 12:1 reduction already provides fine angular resolution. Higher
  microstep settings would increase step-pulse demand and reduce incremental
  torque without a demonstrated benefit, which is counterproductive for the
  high-travel A axis.
- Next action: With the driver unpowered, complete E-04 on a received unit,
  then run M-04 and M-05 to verify the calculated motor and bed travel.

<a id="elog-20260815101500"></a>
### 🟨 2026-08-15 10:15:00 -0500 - HARDWARE/PLANNED - Set X/Y initial calibration from confirmed 20-tooth pulleys

- Status: initial configuration recorded; physical calibration remains pending.
- Category: hardware, rp23cnc-software, motion
- Summary: The project owner confirmed 20-tooth GT2 motor pulleys on both X
  and Y. At the selected 16-microstep TB6600 setting, both axes start at 80.0
  steps/mm: `(200 * 16) / (2 mm * 20 teeth)`.
- Result: Use `$100=80.000000` and `$101=80.000000` as initial values after
  the drivers are correctly configured; use 1.5 A/phase for all three motors.
- Risk/limitation: M-03 is still required because the calculated value does
  not account for actual pulley geometry, belt tension/compliance, or assembly
  error.

<a id="elog-20260819143203"></a>
### 🟨 2026-08-19 14:32:03 -0500 - HARDWARE/PARTIAL - Confirmed 17HS15 coil pairs and recorded Y cable exception

- Status: E-01 partial; coil grouping is known for X, Y, and A, but winding
  resistance and powered direction tests remain open.
- Category: hardware, wiring, test
- Summary: The project owner used a hand-turn generated-voltage test to confirm
  black/green and red/blue as the two coil pairs on all three 17HS15 motors.
  The Y motor's installed shielded cable preserves the pairs as black/green and
  red/white, with cable white spliced to the motor's blue lead.
- Evidence: Owner bench report; E-01 lab note
  `docs/report/lab-notes/2026-08-19-e-01-y-stepper-coil-pair-test.md`; hardware
  change note `HW-20260819-001`.
- Result: The master wiring table has axis-specific phase records, preventing a
  false assumption that Y has a blue cable conductor. The polarity order is
  retained as black/green and red/blue until M-01 confirms direction.
- Next action: Measure each motor's winding resistance, set each TB6600's
  current/microstep switches while unpowered, then complete low-speed M-01.

<a id="elog-20260819150000"></a>
### 🟥 2026-08-19 15:00:00 -0500 - HARDWARE/CORRECTED - Corrected B0FQ5GBNZ1 TB6600 DIP mapping

- Status: documented configuration corrected; E-02/E-04 still require physical
  label comparison and unpowered setting inspection.
- Category: hardware, motion, test
- Struggle/failure: Earlier documentation and advice incorrectly transcribed the
  B0FQ5GBNZ1 1.5 A row as SW4/SW5/SW6 = ON/ON/OFF. That setting is the listing's
  1.0 A row, not its 1.5 A row.
- Evidence: Direct inspection of the product-label image at the project-owner
  supplied Amazon B0FQ5GBNZ1 listing; dated E-02 lab note.
- Result: The source-specific mapping is 8× = SW1/SW2/SW3 OFF/ON/OFF, 16× =
  OFF/OFF/ON, and 1.5 A = SW4/SW5/SW6 ON/OFF/ON. X/Y start at 16× and A at 8×.
- Next action: With all drivers de-energized, physically compare each label and
  set X/Y/A according to `HW-20260819-002`; then inspect E-04 before M-01.

<a id="elog-20260819152227"></a>
### 🟨 2026-08-19 15:22:27 -0500 - HARDWARE/CORRECTED - Limited installed motor shielding to Y

- Status: current cable record corrected; PE continuity and isolation testing
  remain required before mains power.
- Category: hardware, wiring, safety
- Struggle/failure: The prior record conflated a purchased KWANGIL shielded
  cable with the cables actually installed, creating X/A shield-drain rows that
  do not exist physically.
- Evidence: Project-owner correction: only the Y motor cable is shielded.
- Result: X/A retain supplied unshielded 24 AWG leads; only Y's drain connects
  to the PE/chassis point at the TB6600 end. The KWANGIL cable remains a future
  option, not installed machine wiring.
- Next action: Verify Y drain-to-PE continuity and isolation from `-V` before
  mains power; add physical wiring records before installing shielded X/A cable.

<a id="elog-20260819160638"></a>
### 🟨 2026-08-19 16:06:38 -0500 - HARDWARE/PLANNED - Recorded actual HD064RT output allocation

- Status: owner allocation recorded; no branch has been continuity-checked or
  energized as a result of this record.
- Category: hardware, wiring, power distribution
- Summary: The owner assigned the HCDC HD064RT outputs as `OUT1` RP23CNC,
  `OUT4` Pololu D36V50F6, `OUT6` X TB6600, `OUT7` Y TB6600, and `OUT8` A
  TB6600. `OUT2`, `OUT3`, and `OUT5` have no load and remain intentionally
  unused.
- Result: The master wiring table, power-distribution document, BOM, and
  E-stop allocation now match the physical distribution plan. The controller's
  branch fuse is `OUT1`/`FCTRL`; the selected starting values are 2 A for
  `OUT1` and the three TB6600 branches and 3 A intended for the D36V50F6
  branch.
- Evidence: Project-owner allocation report. The stated values are planned;
  no claim is made about currently fitted fuse markings or live behavior.
- Risk: A branch fuse, terminal label, polarity, conductor gauge, current, and
  E-stop behavior must all be physically checked before power. Do not assume a
  factory 3 A fuse remains installed just because it shipped with the module.
- Next action: With all power removed, inspect and record each fitted fuse;
  then complete the applicable current, polarity, and E-19 checks before any
  powered TB6600 or toolhead test.

<a id="elog-20260820154152"></a>
### 🟨 2026-08-20 15:41:52 -0500 - HARDWARE/PARTIAL - Verified main-supply no-load path through HD064RT

- Status: partial E-11; this is not a loaded-power or safety-certification
  result.
- Category: hardware, wiring, power, test
- Summary: With the main supply energized and no downstream loads reported,
  the project owner measured 12.05 VDC at the HD064RT fuse-block input and
  12.05 VDC at one output pair. Observed polarity matched the block markings.
- Evidence: `docs/report/lab-notes/2026-08-20-e-11-main-supply-no-load-path-test.md`.
- Result: The supply-to-distribution no-load path is consistent with the
  intended nominal 12 V rail; no polarity reversal was observed.
- Risk: Meter identity/accuracy and the particular output pair were not
  recorded. Supply-terminal reading, PE/chassis bonding, adjustment range,
  label photo, fitted fuses, branch terminal checks, and loaded behavior are
  still unverified.
- Next action: With power removed, complete the PE continuity test and record
  the exact fitted fuse ratings; then finish the remaining E-11 no-load checks
  before connecting a TB6600 or toolhead load.

<a id="elog-20260821-segregated-mains-input-and-dc-output-routes"></a>
### 🟩 2026-08-21 - HARDWARE - Segregated mains-input and DC-output routes

- Status: physical-routing improvement implemented; E-11 remains partial.
- Category: hardware, wiring, power, safety
- Summary: The project owner rerouted the mains-input and DC-output conductors
  near the main supply and HD064RT fuse block so they no longer overlap.
- Reason: A physical crossover was eliminated to provide clearer segregation
  between mains and extra-low-voltage wiring.
- Evidence: Owner report; `HW-20260821-001`; follow-up in
  `docs/report/lab-notes/2026-08-20-e-11-main-supply-no-load-path-test.md`.
- Result: The two conductor routes are now visually separate.
- Risk: This does not verify the remaining electrical and mechanical gates:
  PE bonding, fitted fuses, strain relief, supply adjustment range, and loaded
  operation.
- Next action: With power removed, verify PE continuity and fitted-fuse
  ratings before any branch load is connected.

<a id="elog-20260822-verified-x-y-limit-live-input-reporting"></a>
### 🟨 2026-08-22 - HARDWARE/PARTIAL - Verified X/Y limit live-input reporting

- Status: partial F-04; X/Y live reporting passed, but hard-limit alarm and
  fault-path testing remain open.
- Category: hardware, wiring, safety, test
- Summary: The owner meter-verified each HiLetgo KW12-3 `COM`–`NC` contact,
  wired `COM` to the RP23CNC `SIG` terminal and `NC` to `GND`, and used
  ioSender 2.0.47 to operate each input separately. Both X and Y were inactive
  released and active only while their own switch was pressed.
- Result: `$5=0` is correct for the installed X/Y switches. `$21=0` remains
  required until unused Z/A inputs are made deterministic and hard-limit alarm
  testing is deliberately performed.
- Evidence: `HW-20260822-001` and
  `docs/report/lab-notes/2026-08-22-f-04-x-y-limit-live-input-test.md`.
- Next action: Resolve unused input states, then test a controlled hard-limit
  alarm before enabling hard limits; keep drivers/motors out of any limit test
  until their dedicated commissioning gate.

<a id="elog-20260822-routed-toolhead-pc817-harness-through-drag-chains"></a>
### 🟨 2026-08-22 - HARDWARE - Routed toolhead PC817 harness through drag chains

- Status: physical routing complete; endpoint and functional verification are
  open.
- Category: hardware, wiring, toolhead
- Summary: The owner routed the five planned controller-side PC817 conductors
  through the drag chains: controller `5V`, spindle `ENA`, `Aux 0`, controller
  `GND`, and `LIMA`/`A_HOME`.
- Result: The moving-harness route is in place without yet claiming endpoint
  termination, continuity, isolation, controller-output behavior, or powered
  operation.
- Risk: `CTRL_GND` and `TOOL_GND` must remain isolated. Do not connect the
  controller-side `ENA`, `Aux 0`, or `LIMA` ends until F-05/E-18 tests pass.
- Evidence: Owner report and `HW-20260822-002`.
- Next action: Label and continuity-test the routed conductors, prove ground
  isolation, then perform the gated controller-output tests.

<a id="elog-20260822-added-motorless-prb-g38-feasibility-gate"></a>
### 🟨 2026-08-22 - RP23CNC-SOFTWARE/PLANNED - Added motorless PRB/G38 feasibility gate

- Status: F-08 planned; no endpoint reassignment or probe-function pass is
  claimed.
- Category: rp23cnc-software, hardware, probing, magnetic calibration
- Summary: Added a motorless test for the proposed use of RP23CNC `PRB` to
  capture TMAG5273 threshold transitions during X/Y raster and A-index moves.
  The test uses internal grblHAL position counters with TB6600 signal leads and
  motors disconnected.
- Evidence boundary: RP23CNC documentation establishes an isolated 12 V probe
  input, and grblHAL implements G38 cycles and probe-coordinate reporting, but
  neither explicitly certifies this complete Hall-raster/rotary-A use case.
- Result: The authoritative wiring remains GP27/PC817C U3 -> `LIMA`. F-08 must
  prove direct `PRB` polarity, X trigger/release capture, coordinate reporting,
  and installed-build A behavior before the isolated path or any retermination
  is attempted.
- Evidence: `RPSW-20260822-001`; `docs/testing/TEST_PLAN.md` F-08.
- Next action: Perform the direct-input F-08 procedure without motor wiring,
  record every command and result in a dated lab note, and proceed to the
  GP27/U3 path only if the direct stage passes.

<a id="elog-20260822-corrected-rp2350-toolhead-ownership"></a>
### 🟩 2026-08-22 - RP23CNC-SOFTWARE/CORRECTED - Corrected RP2350 toolhead ownership

- Status: current-state documentation corrected and ADR-002 accepted; no wiring
  or firmware changed.
- Category: rp23cnc-software, hardware, toolhead, documentation
- Summary: Replaced stale descriptions of a separate RP2040 magnetic adapter
  with the installed architecture: the SparkFun Pro Micro RP2350 toolhead
  controller owns both pen-pressure control and TMAG5273 magnetic sensing/output.
- Struggle/failure: Current documents retained terminology from the earlier
  standalone-adapter plan even after the functions moved onto the selected
  Pro Micro RP2350 toolhead controller.
- Result: Firmware, architecture, interface, wiring, testing, handoff, and
  current visual-overview documents now describe one combined toolhead MCU.
  ADR-002 records the Pro Micro RP2350 placement as accepted and the matching
  roadmap item is complete; GP27 `LIMA` versus `PRB` remains test-gated.
  Historical change records and dated lab notes remain unchanged where their
  older terminology is part of the original evidence.
- Evidence: Owner correction; `RPSW-20260822-002`; current GP27/GP28/GP29 and
  Qwiic wiring records.
- Next action: Continue E-18 and F-08 against the Pro Micro RP2350 toolhead
  controller; do not infer that this naming correction verifies either test.

<a id="elog-20260822-implemented-gated-magnetic-registration"></a>
### 🟨 2026-08-22 - RP23CNC-SOFTWARE/IMPLEMENTED - Implemented gated magnetic registration

- Status: source implemented and statically verified; hardware commissioning
  and controller feasibility remain open.
- Category: rp23cnc-software, hardware, architecture, testing
- Summary: Implemented the Pro Micro RP2350 dual-core pressure/magnetic split,
  two-phase GP28/GP27 protocol, probe-enabled RP23CNC candidate configuration,
  and P100 physical-home/centroid-raster/A-registration macro. No moving-harness
  conductor was added and the installed GP27/U3 endpoint remains `LIMA`.
- Evidence: Arduino-Pico compile passed with warnings enabled at 75,628 bytes
  flash and 15,816 bytes globals; `tools/validate_homing_macro.py` passed its
  structural and synthetic arithmetic checks; `RPSW-20260822-003`; ADR-003.
- Safety boundary: All actuator, lift, pressure, magnetic, and production macro
  commissioning gates remain false. No candidate UF2 was generated or flashed,
  no physical wire was reterminated, and no motor or PRB test is claimed.
- Correction: The center-registration path now has a separate locked
  `sensor_to_pen_offset_valid` gate. P100 applies the installed `pen - TMAG`
  XY vector to G54 so X0/Y0 locates the pen tip, not the magnetic sensor.
- Next action: Complete T-01/T-02 and E-18, then run F-08 motorless on the exact
  candidate build before considering GP27/U3 retermination or magnetic motion.

<a id="elog-20260823-partially-terminated-toolhead-control-harness"></a>
### 🟨 2026-08-23 - HARDWARE/PARTIAL - Partially terminated toolhead-control harness

- Status: four controller-side conductors are reported connected; electrical
  verification and the reverse return connection remain open.
- Category: hardware, wiring, toolhead, rp23cnc
- Summary: The owner supplied an annotated PC817C board image and reported that
  J1.1 `CTRL_5V`, J1.2 `ENA`, J1.4 `AUX0`, and J1.5 `CTRL_GND` are now wired at
  the RP23CNC. J1.6 `A_HOME` is not connected. No connection to `PRB` is
  claimed.
- Evidence boundary: The report and image establish board-side conductor
  identity, not the exact controller terminal labels, continuity, isolation,
  output polarity/current, or energized behavior.
- Result: The interface wiring state is updated to partially terminated. The
  installed reverse-return assignment remains `LIMA`; `PRB` remains a
  test-gated candidate.
- Evidence: `HW-20260823-001` and
  `docs/report/lab-notes/2026-08-23-rp23cnc-toolhead-control-partial-termination.md`.
- Next action: With power removed, check continuity and `CTRL_GND`/`TOOL_GND`
  isolation; then perform F-05/E-18. Do not connect the return to `PRB` before
  F-08 passes.

<a id="elog-20260823-set-x-axis-motor-shielding-plan"></a>
### 🟨 2026-08-23 - HARDWARE/PLANNED - Set X-axis motor shielding plan

- Status: X is the sole planned shielded motor run; its final cable installation
  and PE bond are unverified.
- Category: hardware, wiring, stepper, shielding
- Summary: The owner corrected the motor-cable convention: only the X-axis
  toolhead-travel motor cable will have a grounded sheath. Y and A are
  unshielded, with black/green and red/blue as their two coil pairs.
- Result: The prior current-state record assigning shielding to Y is superseded.
  The X shield is designated for a driver/DIN-end PE/chassis bond only, never a
  DC or signal-ground connection.
- Evidence: Owner instruction; `HW-20260823-002`.
- Next action: Before energizing X, install and continuity-test the X shield
  bond, confirm its isolation from DC `-V` and signal ground, and complete
  phase/direction checks.

<a id="elog-20260823-corrected-x-axis-phase-b-cable-color"></a>
### 🟨 2026-08-23 - HARDWARE/CORRECTED - Corrected X-axis Phase B cable color

- Status: driver-side X Phase B color corrected; continuity and powered checks
  remain open.
- Category: hardware, wiring, stepper, x-axis
- Summary: The owner corrected the X TB6600 Phase B mapping: `B+` is red and
  `B-` is white. White is the shielded-cable-side continuation of the motor's
  blue B- lead.
- Result: The current X connection record is `A+` black, `A-` green, `B+` red,
  and `B-` white. Y/A remain unshielded with black/green and red/blue pairs.
- Evidence: Owner correction; `HW-20260823-003`.
- Next action: Power-off continuity-check the red/white X Phase B run and
  white-to-blue motor splice before driver energization.

<a id="elog-20260823-recorded-x-sheath-protective-earth-bond"></a>
### 🟨 2026-08-23 - HARDWARE/PARTIAL - Recorded X sheath protective-earth bond

- Status: the reported X sheath PE landing is recorded; terminal and continuity
  verification remain open.
- Category: hardware, mains, protective earth, shielding
- Summary: The owner reports red mains live to `L`, blue neutral to `N`, and a
  green earth conductor at the power supply's protective-earth terminal. The
  green X motor-cable sheath/drain is landed at the same PE terminal.
- Safety boundary: The PE symbol/printed terminal marking—not wire color—is
  authoritative. The X shield must never be connected to `-V`, a motor phase,
  `L`, `N`, or signal ground.
- Evidence: Owner report; `HW-20260823-004`.
- Next action: With all power removed, inspect terminal markings, measure
  low-resistance PE-to-chassis continuity, and confirm shield isolation from
  DC `-V` and all motor-phase conductors.

<a id="elog-20260823-verified-mains-terminals-and-x-sheath-landing"></a>
### 🟩 2026-08-23 - HARDWARE/VERIFIED - Verified mains terminals and X sheath landing

- Status: AC terminal identities and X sheath PE landing verified; continuity
  and powered checks remain open.
- Category: hardware, mains, protective earth, shielding
- Summary: With power removed, the owner verified red at printed `L`, blue at
  printed `N`, and the green wall-earth conductor plus green X sheath/drain at
  the protective-earth symbol terminal.
- Result: The physical terminal mapping is verified without relying on color
  alone. No claim is made for PE-to-chassis resistance, shield isolation,
  enclosure protection, or powered behavior.
- Evidence: `HW-20260823-005` and
  `docs/report/lab-notes/2026-08-23-mains-terminal-and-x-sheath-verification.md`.
- Next action: Measure PE-to-chassis continuity and shield isolation from DC
  `-V`/motor phases, then complete the remaining E-11 checks.

<a id="elog-20260823-verified-x-sheath-dc-negative-isolation"></a>
### 🟩 2026-08-23 - HARDWARE/VERIFIED - Verified X sheath DC-negative isolation

- Status: X sheath-to-DC-`-V` isolation passed; other PE/shield checks remain
  open.
- Category: hardware, protective earth, shielding, isolation
- Summary: The owner meter-verified no continuity between the green X
  motor-cable sheath and the DC `-V` return.
- Result: The sheath is not a DC return path. This result does not establish
  PE-to-chassis continuity or isolation from motor-phase conductors.
- Evidence: `HW-20260823-006`.
- Next action: Verify PE-to-chassis continuity and sheath isolation from all
  motor phases before any mains/motor power test.

<a id="elog-20260823-verified-supply-protective-earth-chassis-path"></a>
### 🟩 2026-08-23 - HARDWARE/VERIFIED - Verified supply protective-earth chassis path

- Status: power-supply PE-to-chassis path passed; X sheath motor-phase isolation
  and remaining mains checks are open.
- Category: hardware, protective earth, mains, shielding
- Summary: The owner verified the protective-earth terminal-to-supply-chassis
  path. The powder-coated machine structure is deliberately not used as the PE
  reference; the green X sheath remains landed at supply PE.
- Result: The PE reference does not depend on electrical contact through powder
  coating. This does not verify enclosure bonding or powered mains behavior.
- Evidence: `HW-20260823-007`.
- Next action: Verify X sheath isolation from every motor-phase conductor, then
  complete the remaining E-11 checks before energizing a load.

<a id="elog-20260823-verified-x-sheath-motor-phase-isolation"></a>
### 🟩 2026-08-23 - HARDWARE/VERIFIED - Verified X sheath motor-phase isolation

- Status: X sheath PE connection and isolation from DC `-V` and motor phases
  are verified.
- Category: hardware, protective earth, shielding, isolation, stepper
- Summary: The owner meter-verified no continuity between the green X
  motor-cable sheath and any motor-phase conductor.
- Result: The X sheath is correctly isolated from energized motor wiring and
  DC return while retaining its protective-earth path.
- Evidence: `HW-20260823-008`.
- Next action: Complete remaining enclosure/strain-relief and powered E-11
  checks, then proceed with controlled motor commissioning.

<a id="elog-20260823-plan-motor-harness-strain-relief-cad"></a>
### 🟨 2026-08-23 - HARDWARE/PLANNED - Plan motor-harness strain-relief CAD

- Status: CAD design planned; no physical strain relief is installed or verified.
- Category: hardware, CAD, cable management, stepper
- Summary: The owner will design strain-relief features for the X, Y, and A
  motor wire harnesses.
- Acceptance criteria: The design must grip harness cable jackets rather than individual
  conductors, preserve bend radius and service slack, relieve TB6600 terminals,
  and preserve the X sheath's PE bond and isolation.
- Evidence: Owner plan; `HW-20260823-009`.
- Next action: Measure cable diameters, exit directions, mounting geometry, and
  drag-chain clearance before selecting CAD dimensions.

<a id="elog-20260825-plan-slow-pi-toolhead-force-control"></a>
### 🟨 2026-08-25 - RP23CNC-SOFTWARE/PLANNED - Plan slow PI toolhead force control

- Status: implementation and all gains remain test-gated.
- Category: rp23cnc-software, hardware, toolhead, force-control
- Summary: Selected a bounded pulse-based P/PI trim strategy for the N20,
  lead-screw, load-cell toolhead. Mechanical compliance handles fast pen
  vibration; the roughly 4 Hz useful force correction cadence handles slow
  paper/bed-height variation.
- Reason: E-08 measured 11.93 HX711 samples/s and the mechanism has stiction,
  backlash, and Z-dependent preload. A conventional fast PID or force-error D
  term would not be evidence-supported.
- Evidence: E-05 no-load motor result, E-07 partial calibration and preload
  observation, E-08 sample/noise measurement, and the documented plan
  `RPSW-20260825-001`.
- Safety boundary: No commissioning flag or firmware force constant changed.
  E-06, E-07, T-01, and T-02 must precede T-03 gain selection.
- Next action: Characterize short motor pulses against a scale, establish a
  repeatable force calibration, then tune P before adding a leaky I term.

<a id="elog-20260827-adjusted-presentation-slide-deck-and-added-power-schematic"></a>
### 🟩 2026-08-27 - SUCCESS - Adjusted presentation slide deck and added power schematic

- Status: presentation slide deck updated.
- Category: documentation, project management
- Summary: Removed the "Dual-Core Toolhead Subsystem" slide (Slide 5) from `independent_study_presentation.html` since code implementation on the Pro Micro has not yet started. Re-indexed the remaining slides and updated Slide 6 (Troubleshooting & Pivots) to frame the sensor rate PI loop as a design/planned strategy rather than a completed implementation. Also integrated `power-distribution-schematic.png` into Slide 4 (Power Distribution & Hardware Wiring) with a side-by-side split layout, removed the misleading "Bench Verified" header tags, and set granular status symbols (green check marks for verified items, an amber check mark for the partially verified ground loops/EMI spikes item as the TB6600s have not yet been wired to motors, and hollow circles for planned/unverified items). Toned down exaggerated claims by changing "100% Complete" on Slide 3 to "Functional" and removing the "Ready for live demonstration" conclusion sentence from Slide 8. Built a zoomable click-to-expand lightbox modal allowing full-screen viewing of the schematic with Escape key dismissal. Also removed the redundant "Illustrative" word from the 12 V branches box heading, replaced the redundant "Rules" box with a clean "Legend" box (shifting color-coded wire identifiers upward), changed the `6 V` line color from orange to light brown (`#b46522`) for contrast, separated the `12 V` (red) and `5 V` (dark yellow, `#ca8a04`) lines in the Legend box, and re-rendered `power-distribution-schematic.png`. Added a new Slide 7 (System Verification & Test Status) mapping the current passed/partial/planned status of all subsystem bench, grblHAL firmware, and motion/integration tests from `docs/testing/TEST_PLAN.md`, re-indexing subsequent slides (total 9). Integrated a CSS-styled inline status legend at the top of Slide 4 and Slide 7 to clearly define the Checked (Verified), Partially Verified, and Planned markers, subdivided the Slide 7 future tests card into distinct Phase 2, Phase 3, and Phase 4 lists, renamed the system term on Slide 2 to "Pen Force Control System", marked all power bus items verified on Slide 4, renamed the project headers and title to "XY Theta Pen Plotter", updated the Slide 2 title to "3-Tier Independent Execution Context", changed the host stack description on Slide 2 to "SVG - G-code Converter • ioSender", and renamed the grammatically incorrect "Toolhead Embedded" step to "Toolhead Subsystem". Renamed E-18 on Slide 7 to "Opto-isolator circuit", marked F-07 (XYZA 4-axis config check) as partially verified, removed the redundant subtitle from Slide 8, and renamed card tags on Slide 8 from "Phase" to "Step 1-4" to prevent confusion with Slide 7's phases.
- Reason: Avoid misrepresenting uncompleted Pro Micro software milestones, ensure academic objectivity, support interactive visual schematic analysis, present formal test plan progress, provide clear marker definitions, accurately partition future tests by roadmap phase, present a fully verified power subsystem status, align project naming terminology, correct grammatical phrasing on Slide 2, and clarify step-by-step roadmap terminology in the upcoming independent study presentation.
- Evidence: updated [independent_study_presentation.html](../../independent_study_presentation.html), [power-distribution-schematic.svg](../../power-distribution-schematic.svg), and [power-distribution-schematic.png](../../power-distribution-schematic.png).
- Next action: run the docs index check tool to regenerate topic links and validate stability.

<a id="elog-20260828083705"></a>
### 🟩 2026-08-28 08:37:05 -0500 - SUCCESS - Established sequential agent execution policy

- Status: implemented; applies to all future repository work.
- Category: documentation, project management
- Summary: The working agreement now assigns bounded routine work to Luna and
  reserves Sol for judgment-heavy decisions, safety-sensitive work,
  cross-subsystem tradeoffs, nontrivial diagnosis, and uncertainty review.
- Result: Agent work is one job at a time in stated order. Parallel,
  speculative, and background batches are prohibited, and Sol must not be used
  for overnight, unattended, recurring, or long-running work.
- Evidence: Owner instruction; `WSW-20260828-001`; `AGENTS.md`; and
  `docs/START_HERE.md`.
- Next action: Apply the policy to future tasks and keep any model substitution
  within the same routine-work versus judgment-work boundary.

<a id="elog-20260830-plan-toolhead-motor-preload-physical-envelope-test"></a>
### 🟨 2026-08-30 - HARDWARE/PLANNED - Plan toolhead motor/preload physical-envelope test

- Status: T-01 has been expanded into planned sub-tests; no physical force,
  spring-rate, motor-capability, or controller-limit result is claimed.
- Category: hardware, rp23cnc-software, toolhead, testing, force-control
- Summary: Added T-01A through T-01F to measure the installed spring geometry
  and force curve, preload, hysteresis, motor static hold, retract reserve,
  command-to-force response, and the resulting control envelope. The selected
  spring is nominally 0.027 in wire x 0.295 in OD x 1.19 in free length, but
  the test requires measurements of the installed part and mechanism.
- Reason: The N20 must retract against the actual preload and the slow,
  pulse-based force loop must use measured travel, force, stiction, backlash,
  thermal, and timing bounds rather than nominal dimensions or unloaded motor
  current.
- Safety boundary: E-06, E-15, and E-07 remain gates for loaded conclusions.
  The test uses guarded travel and a scale/force fixture; it does not hand-stall
  the actuator or authorize firmware constants before evidence exists.
- Evidence: `HW-20260830-001`; `docs/testing/TEST_PLAN.md` T-01A through
  T-01F; `docs/testing/RECOMMENDED_TEST_SEQUENCE.md`.
- Next action: Run T-01A unpowered, then complete the remaining sub-tests in
  the documented dependency order and record each attempt in a dated lab note.

<a id="elog-20260830-add-toolhead-test-stop-go-rules"></a>
### 🟨 2026-08-30 - HARDWARE/PLANNED - Add toolhead test stop/go rules

- Status: documentation clarification only; no test result changed.
- Category: hardware, toolhead, testing
- Summary: Added explicit pass/proceed and fail-or-partial/stop decisions to
  the toolhead portion of the recommended test sequence. T-01A must establish
  safe geometry before powered motion; loaded motor, sensor, and preload tests
  each block their dependent test until their formal evidence exists.
- Reason: A dependency-only order could be read as permission to continue when
  a test was partial or failed.
- Evidence: `HW-20260830-002`;
  `docs/testing/RECOMMENDED_TEST_SEQUENCE.md`.
- Next action: Start T-01A and record its result in a dated lab note; do not
  power the actuator into an unmeasured compression range.

<a id="elog-20260830-record-preliminary-toolhead-preload-current"></a>
### 🟨 2026-08-30 - HARDWARE/PARTIAL - Record preliminary toolhead preload current

- Status: preliminary retract-current observation recorded; E-06 and T-01
  remain open.
- Category: hardware, toolhead, n20, preload, testing
- Summary: With the spring installed, the owner reported approximately
  0.019-0.050 A while retracting and 0.18 A at the reported fully compressed
  end condition. The current rise occurs where the motor is opposing the
  greatest observed spring load.
- Evidence boundary: The setup did not record supply/current limit, PWM,
  spring compression, meter bandwidth, peak current, force, or temperature.
  This does not establish stall current, driver margin, spring solid-height
  margin, continuous holding capability, or a safe firmware limit.
- Safety boundary: Do not operate at a fully compressed spring condition.
  Establish the guarded working end point, then run E-06/T-01C/T-01D with a
  current-limited supply and recorded thermal/force evidence.
- Evidence: `HW-20260830-003`;
  `docs/report/lab-notes/2026-08-30-t-01-preload-current-observation.md`.
- Next action: Complete T-01A measurements, then repeat at the intended maximum
  working compression with a recorded supply limit and a peak-capable current
  measurement.

<a id="elog-20260830-set-proposed-toolhead-lift-datum"></a>
### 🟨 2026-08-30 - HARDWARE/PARTIAL - Set proposed toolhead LIFT datum

- Status: proposed geometry measured; pen stop and solid-height verification
  remain open.
- Category: hardware, toolhead, spring, preload, testing
- Summary: The owner measured the spring at 1.190 in free length and selected
  0.535 in compression for the proposed LIFT position. The installed spring
  length is therefore 0.655 in, and the pen tip measured 0.1885 in above the
  bed. An integrated pen-mount stop is planned to make pen insertion height
  repeatable.
- Evidence boundary: This does not establish the spring solid length, coil-bind
  margin, working contact force, or a safe firmware limit.
- Evidence: `HW-20260830-004`;
  `docs/report/lab-notes/2026-08-30-t-01a-toolhead-lift-datum.md`.
- Next action: Build and verify the pen stop, then measure `L_solid` and
  document the margin before treating this LIFT position as safe.

<a id="elog-20260830-plan-toolhead-lift-home-switch"></a>
### 🟨 2026-08-30 - HARDWARE/PLANNED - Plan toolhead LIFT-home switch

- Status: proposed local position-reference circuit; no connection or powered
  test has been completed.
- Category: hardware, rp23cnc-software, toolhead, lift-home, testing
- Summary: The owner identified microswitch terminals `1` and `3` as the
  intended COM/NO pair for a normally-open LIFT-home switch. The proposed dry
  contact connects only between Pro Micro RP2350 `GP2` and `TOOL_GND`; the
  firmware will use an internal pullup, making pressed read LOW.
- Reason: The pen carriage rides a linear rail and its spring compression does
  not change the floating load-cell reading, so the load cell cannot establish
  retracted height.
- Safety boundary: The switch is an electrical reference, not a hard stop. A
  mechanical backstop and verified spring solid-height margin remain mandatory;
  do not connect 5 V, 6 V, or PC817C `CTRL_GND` to this input.
- Evidence: `HW-20260830-005`;
  `docs/report/lab-notes/2026-08-30-t-01g-lift-home-switch-terminal-identification.md`;
  T-01G planned.
- Next action: Meter-check the released/pressed contact behavior, install the
  switch and moving flag, then perform the ten-cycle guarded T-01G test before
  enabling firmware homing.

<a id="elog-20260901-separate-normal-pen-clear-from-lift-home"></a>
### 🟨 2026-09-01 - MIXED/PLANNED - Separate normal pen clear from LIFT home

- Status: interface and test-plan decision recorded; no mechanism, wiring,
  firmware threshold, or clearance result is claimed.
- Category: hardware, rp23cnc-software, toolhead, m3, m5, load-cell,
  lift-home, testing
- Summary: Normal high-cycle M5 is now defined as `PEN_CLEAR`: retract to the
  filtered no-contact load-cell release band, then issue one bounded clearance
  pulse. M3 still seeks contact and enters force hold. The planned GP2 switch
  is retained only for full `LIFT_HOME` reference at boot, recovery, or an
  explicit service action.
- Reason: A full movement to the distant lift-home switch on every plotting
  stroke would be unnecessary and slow. The load cell can identify paper
  release quickly, but cannot turn a no-contact value into an absolute actuator
  position.
- Safety boundary: `PEN_CLEAR` requires measured hysteresis, debounce, pulse
  bound, and pen-tip gap. `LIFT_HOME` still requires T-01G switch verification,
  a separate mechanical backstop, and solid-height margin. No raw HX711 count,
  nominal spring length, or unmeasured motor time is authorized as a control
  constant.
- Evidence: `HW-20260901-001`; `docs/testing/TEST_PLAN.md` T-01H; and
  `firmware/pen_pressure/CONTROL_STRATEGY.md`.
- Next action: Complete E-07, then perform T-01H to establish signed
  `F_contact_on`/`F_release_off`, debounce, the clearance-pulse command, and
  30-cycle pen-clear evidence. Keep the normal M5 behavior commissioning-gated
  until that result exists.

<a id="elog-20260901-persist-toolhead-force-profile-separately-from-boot-baseline"></a>
### 🟨 2026-09-01 - MIXED/PLANNED - Persist toolhead force profile separately from boot baseline

- Status: calibration-storage acceptance plan recorded; no profile has been
  stored, loaded, or validated on hardware.
- Category: hardware, rp23cnc-software, toolhead, load-cell, calibration,
  nonvolatile-storage, testing
- Summary: T-01I now requires the scale-derived force profile to be committed
  through an explicit service action and survive five power cycles. Every boot
  then takes a fresh RAM-only no-contact baseline after `LIFT_HOME`; it may
  compensate drift but may never overwrite the accepted profile.
- Reason: Normal operation needs calibrated force values to remain available,
  while automatic re-calibration from an unloaded reading could hide sensor or
  mechanism faults and corrupt the known scale mapping.
- Safety boundary: Profile schema/checksum, force tolerances, and baseline/noise
  bounds are TBD until E-07, T-01E, and T-01H provide measured evidence. An
  invalid profile or implausible baseline must keep force control disabled.
- Evidence: `HW-20260901-002`; `docs/testing/TEST_PLAN.md` T-01I; and
  `firmware/pen_pressure/CONTROL_STRATEGY.md`.
- Next action: Complete the existing scale and pulse tests, define the profile
  fields/limits, then run T-01I before enabling persistent force control.

<a id="elog-20260902080550"></a>
### 🟩 2026-09-02 08:05:50 -05:00 - SUCCESS - Added current system data-flow chart

- Status: current-state documentation implemented; no hardware, firmware, or
  interface behavior changed.
- Category: windows-software, rp23cnc-software, hardware, documentation,
  data-flow, system-architecture
- Summary: Added `docs/system_data_flow.html`, a single visual reference with
  five separately routed scenarios: normal plotting, P100 startup registration,
  toolhead lifecycle, fault/recovery, and bench commissioning. Each connector
  has a dedicated lane and does not cross another connector or a component.
- Decision: The older `docs/homing_data_flow.html` remains archived because it
  represents a superseded homing architecture; it was not extended.
- Evidence: `RPSW-20260902-001`; documentation review against
  `docs/integration/INTERFACES.md`,
  `firmware/pen_pressure/README.md`, and
  `firmware/grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md`; documentation index
  write/check passed.
- Next action: Update the visual whenever an interface contract, P100 route,
  or toolhead fault/handshake behavior changes.

<a id="elog-20260902081743"></a>
### 🟩 2026-09-02 08:17:43 -05:00 - SUCCESS - Corrected mobile data-flow layout

- Status: documentation-layout correction complete; no hardware, firmware, or
  interface behavior changed.
- Category: windows-software, rp23cnc-software, hardware, documentation,
  data-flow, mobile-layout
- Struggle/failure: The initial SVG chart used long return connectors that
  crossed through nodes and overlapped visual elements on a phone. The supplied
  mobile screenshot made the problem visible.
- Resolution: Replaced connector routing with responsive top-to-bottom cards
  and adjacent down arrows. The two independent branches appear side by side
  only when space permits and otherwise stack; there are no drawn paths that
  can cross a node or another path.
- Evidence: `RPSW-20260902-001`; `docs/system_data_flow.html`; mobile-layout
  review against the supplied screenshot; documentation index write/check.

<a id="elog-20260902082406"></a>
### 🟩 2026-09-02 08:24:06 -05:00 - SUCCESS - Made data-flow visual a controlled record

- Status: documentation control record implemented; no hardware, firmware, or
  interface behavior changed.
- Category: windows-software, rp23cnc-software, hardware, documentation,
  data-flow, change-control
- Summary: Added `docs/architecture/SYSTEM_DATA_FLOW_RECORD.md` as the audit
  companion to the macro view. It defines eight traceable data-path baselines,
  what would count as an inconsistency, and the required evidence/disposition
  process before the chart can be redrawn.
- Evidence: `RPSW-20260902-001`; system-data-flow record; documentation index
  write/check.

<a id="elog-20260902-plan-interchangeable-tool-force-preflight"></a>
### 🟨 2026-09-02 - MIXED/PLANNED - Plan interchangeable-tool force preflight

- Status: interface, control, and test decision recorded; no automatic P100
  preflight or new force-control firmware has been implemented.
- Category: hardware, rp23cnc-software, toolhead, load-cell, p100, testing
- Summary: The toolhead is now planned to accept pens, markers, and pencils at
  different clamp heights without a shared vertical pen-tip datum. It will use
  the calibrated load-cell residual to distinguish contact from clear. T-01J
  was added to validate each intended tool's contact, release, force target,
  and clearance pulse.
- Reason: The previous 0.1885 in retract gap was measured with one installed
  pen and cannot safely represent all interchangeable tools. A no-contact
  reading identifies release but cannot measure an absolute air gap.
- Safety boundary: The planned P100 preflight must home, baseline, guarded-seek
  to paper, clear normally, and confirm clear-band return. The current P100
  macro lacks a toolhead acknowledgement and must not claim it performs that
  validation. A failed tool preflight leaves plotting disabled.
- Evidence: `HW-20260902-001`; `docs/testing/TEST_PLAN.md` T-01J;
  `firmware/pen_pressure/CONTROL_STRATEGY.md`.
- Next action: Complete E-07/T-01H, run T-01J with the intended pen and pencil
  types, then design and test a P100/toolhead acknowledgement before automating
  the preflight.

<a id="elog-20260902-recorded-intended-p100-data-movement"></a>
### 🟩 2026-09-02 - SUCCESS - Recorded intended P100 data movement

- Status: current-state planning reference documented; no macro, wire, or
  firmware behavior changed.
- Category: rp23cnc-software, hardware, p100, toolhead, documentation
- Summary: Recorded P100 Q0 in six data-movement sections: start command,
  toolhead GP2 home verification through the existing GP28/GP27 handshake,
  X/Y homing, magnetic registration, per-run M3/M5 touch check, and ready
  state.
- Safety boundary: GP2 remains local to the Pro Micro. P100 must wait for the
  existing GP27 acknowledgement rather than infer home from a fixed delay. The
  planned touch-check acknowledgement needs a defined third GP28/GP27 phase;
  it adds no wire or RP23CNC pin and is not yet implemented.
- Evidence: `HW-20260902-001`;
  `firmware/grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md`.

<a id="elog-20260902-added-interactive-p100-data-movement-map"></a>
### 🟩 2026-09-02 - SUCCESS - Added interactive P100 data-movement map

- Status: documentation visual implemented; no macro, wire, or firmware
  behavior changed.
- Category: rp23cnc-software, hardware, p100, toolhead, documentation
- Summary: Added an interactive P100 process map. Hover, keyboard focus, or tap
  selects each of the six stages and exposes its command, sensor data, reply,
  and decision owner.
- Safety boundary: The map labels the GP2-verified home and per-run touch check
  as planned commissioning-gated behavior, not current `P100.macro` behavior.
- Evidence: `HW-20260902-001`; `docs/p100-data-movement.html`.

<a id="elog-20260902-added-summer-progress-presentation"></a>
### 🟩 2026-09-02 - SUCCESS - Added summer progress presentation

- Status: presentation artifact implemented; it summarizes current work and
  commissioning-gated plans without claiming unverified hardware results.
- Category: windows-software, rp23cnc-software, hardware, presentation,
  documentation
- Summary: Added a seven-slide professor update covering summer progress,
  high-level system split, homing, P100 data movement, M3/M5 force control, and
  the remaining path to a first calibration drawing.
- Evidence: `RPSW-20260902-002`;
  `docs/report/Theta_Pen_Plotter_Summer_Progress_Update.pptx`; all slides
  rendered and `slides_test.py` reported no overflow.
- Next action: Update the progress deck only when measured commissioning or
  calibration-drawing evidence changes the presentation narrative.

<a id="elog-20260902-added-native-p100-presentation-interaction"></a>
### 🟩 2026-09-02 - SUCCESS - Added native P100 presentation interaction

- Status: presentation interaction implemented; no machine firmware, wiring,
  or control behavior changed.
- Category: windows-software, rp23cnc-software, hardware, presentation, P100
- Summary: The P100 overview slide now has six native hover/click regions. Each
  opens the corresponding process-detail view, and every detail view includes a
  **Back to overview** control.
- Evidence: `RPSW-20260902-003`;
  `docs/report/Theta_Pen_Plotter_Summer_Progress_Update.pptx`; PowerPoint
  action settings were checked for six overview targets and the return action;
  all 13 slides rendered and `slides_test.py` reported no overflow.
- Limitation: This is PowerPoint navigation, not embedded HTML execution. The
  underlying P100 plan remains commissioning-gated.

<a id="elog-20260902-aligned-p100-presentation-detail-states"></a>
### 🟩 2026-09-02 - SUCCESS - Aligned P100 presentation detail states

- Status: presentation correction implemented; no machine firmware, wiring, or
  control behavior changed.
- Category: windows-software, rp23cnc-software, hardware, presentation, P100
- Summary: Corrected the six interactive P100 detail views so their in-map
  detail panel matches the selected card. Removed the redundant outer detail
  panel; the right side now gives only navigation guidance and the return
  control.
- Evidence: `RPSW-20260902-004`;
  `docs/report/Theta_Pen_Plotter_Summer_Progress_Update.pptx`; all 13 slides
  rendered, `slides_test.py` passed, and all six card actions plus back action
  were verified in PowerPoint.
- Limitation: The PowerPoint overlay mirrors the HTML map's data; it does not
  embed webpage execution.

<a id="elog-20260902-expanded-p100-presentation-views-to-full-slide"></a>
### 🟩 2026-09-02 - SUCCESS - Expanded P100 presentation views to full slide

- Status: presentation-layout correction implemented; no machine firmware,
  wiring, or control behavior changed.
- Category: windows-software, rp23cnc-software, hardware, presentation, P100
- Summary: Removed white presentation chrome and redundant outer panels from
  the P100 overview/detail views. The dark map now fills the slide height and
  the background fills the widescreen canvas; detail states retain only a
  compact Back control.
- Evidence: `RPSW-20260902-005`;
  `docs/report/Theta_Pen_Plotter_Summer_Progress_Update.pptx`; all 13 slides
  rendered, `slides_test.py` passed, and six card targets plus the Back action
  were checked in PowerPoint.
- Rationale: The map preserves its aspect ratio instead of being stretched
  horizontally, avoiding distorted text and cards.

<a id="elog-20260902-refreshed-summer-presentation-opening-render"></a>
### 🟩 2026-09-02 - SUCCESS - Refreshed summer presentation opening render

- Status: presentation visual update implemented; no machine firmware, wiring,
  or control behavior changed.
- Category: windows-software, rp23cnc-software, hardware, presentation
- Summary: Replaced the title-slide toolhead image with the current full-color
  CAD render, while retaining the user’s title-slide text and divider changes.
- Evidence: `RPSW-20260902-006`;
  `docs/report/Theta_Pen_Plotter_Summer_Progress_Update.pptx`; title slide
  inspected, all 13 slides rendered, `slides_test.py` passed, and native P100
  navigation actions were checked in PowerPoint.
- Next action: Run the deck in Slide Show mode on the classroom computer before
  presenting, to confirm display scaling and mouse-over navigation.

<a id="elog-20260903-added-mobile-wiring-table-view"></a>
### 🟩 2026-09-03 - IMPLEMENTED - Added mobile wiring-table view

- Status: documentation view implemented; wiring data and hardware behavior
  unchanged.
- Category: hardware, documentation, mobile usability.
- Summary: Added a generated responsive card view of every Markdown table in
  `docs/hardware/WIRING_TABLE.md`, with a filter field for tablet/phone use.
- Evidence: `python tools/generate_wiring_table_mobile.py` completed from the
  authoritative table; the generated HTML includes mobile-first cards and a
  two-column wider-screen layout.
- Next action: Regenerate the view after each wiring-table edit and check it on
  the target tablet when practical.

<a id="elog-20260903-landed-tb6600-power-branches"></a>
### 🟩 2026-09-03 - IMPLEMENTED - Landed TB6600 power branches

- Status: owner-reported physical wiring progress; no electrical or powered
  verification is claimed.
- Category: hardware, power-distribution, wiring, TB6600, X/Y/A.
- Summary: Positive and return conductors from HD064RT `OUT6`, `OUT7`, and
  `OUT8` are now physically landed at the X, Y, and A TB6600 branches.
- Owner selected a 3 A starting fuse for each TB6600 branch (`OUT6`/`OUT7`/
  `OUT8`); fitted fuse inserts and current suitability remain unverified.
- Owner reports the six fuse-block-to-driver conductors are 20 AWG.
- Evidence: project-owner wiring report. The master wiring table retains
  `planned — wired, unverified` until exact terminal labels, polarity, fuse
  markings, continuity, and power-on behavior are recorded.
- Next action: With power removed, inspect the six terminations and branch
  fuses; then continue the staged E-03 and one-axis M-01/M-02 bring-up.

<a id="elog-20260903-recorded-tb6600-signal-and-a-axis-commissioning-baseline"></a>
### 🟩 2026-09-03 - IMPLEMENTED - Recorded TB6600 signal and A-axis commissioning baseline

- Status: documentation correction and commissioning baseline; no powered
  driver or motion result is claimed.
- Category: hardware, rp23cnc-software, TB6600, A-axis, calibration, homing.
- Summary: Promoted the already-supplied common-cathode TB6600 signal pattern
  into the master wiring table: axis `G` to `PUL-`/`DIR-`/`ENA-`, and
  `Stp`/`Dir`/`En` to `PUL+`/`DIR+`/`ENA+`. Recorded the X/Y 80 steps/mm
  baseline and the A 12:1, 19,200-pulse/bed-revolution, 0.01875-degree/pulse
  calculation, including a two-rotation scan-time formula.
- Evidence: supplied `plotter-wiring-schematic.svg` and
  `plotter-pinout-schematic.html`; arithmetic review. E-03 and M-01 through
  M-05 remain required hardware verification.
- Next action: With power removed, confirm received terminal labels, fuses,
  and DIP states; then use E-03 and one-axis low-speed M-01/M-02 testing to
  establish reliable loaded motion and the production A scan rate.

<a id="elog-20260903-added-opto-isolation-presentation-slide"></a>
### 🟩 2026-09-03 - SUCCESS - Added opto-isolation presentation slide

- Status: presentation explanation implemented; no machine firmware, wiring,
  or control behavior changed.
- Category: windows-software, rp23cnc-software, hardware, presentation
- Summary: Added a compact signal-flow slide for U1/U2/U3, showing the
  RP23CNC-to-Pro Micro directions, GPIO endpoints, voltage domains, and the
  isolated-boundary rationale.
- Evidence: `RPSW-20260903-008`;
  `docs/report/Theta_Pen_Plotter_Summer_Progress_Update.pptx`; the new slide
  was visually inspected, all 13 slides rendered, and `slides_test.py` passed.
- Limitation: GP27 remains routed to LIMA; the candidate PRB endpoint remains
  gated by F-08.

<a id="elog-20260902-set-opening-slide-to-full-bleed-machine-render"></a>
### 🟩 2026-09-02 - SUCCESS - Set opening slide to full-bleed machine render

- Status: presentation visual update implemented; no machine firmware, wiring,
  or control behavior changed.
- Category: windows-software, rp23cnc-software, hardware, presentation
- Summary: Filled the title slide with the supplied machine render and added a
  dark translucent title panel so the presentation text remains legible.
- Evidence: `RPSW-20260902-007`;
  `docs/report/Theta_Pen_Plotter_Summer_Progress_Update.pptx`; the opening slide
  was rendered and inspected, and `slides_test.py` passed for all 13 slides.
- Next action: Run the deck in Slide Show mode on the classroom computer before
  presenting, to confirm display scaling and mouse-over navigation.

<a id="elog-20260904-corrected-axis-specific-motor-cable-colors-in-diagrams"></a>
### 🟩 2026-09-04 - IMPLEMENTED - Corrected axis-specific motor cable colors in diagrams

- Status: documentation correction implemented; no physical wiring or motor
  behavior changed.
- Category: hardware, wiring, TB6600, X/Y/A.
- Summary: Updated the straight-lane, photo-style, top-down, and full HTML
  wiring views so X shows the shielded cable's white `B-` conductor continuing
  to the motor's blue lead, while Y and A retain stock blue `B-` leads.
- Reason: the former visual labels repeated the stock black/green/red/blue
  mapping for every axis and therefore did not match the installed X harness.
- Evidence: regenerated PNG previews were visually inspected; SVG sources
  were parsed as XML; the authoritative table retains the same mapping.
- Next action: complete final X phase-continuity and motor-direction checks
  before treating the driver-to-motor paths as powered-verified.

<a id="elog-20260904124726"></a>
### 🟩 2026-09-04 12:47:26 -0500 - IMPLEMENTED - Rerouted top-down wiring schematic into clean lanes

- Status: explanatory wiring-diagram update implemented; no physical wiring or
  terminal assignment changed.
- Category: hardware, wiring, TB6600, X/Y/A.
- Summary: Rebuilt `plotter-top-down-wiring-schematic.svg` with independent
  orthogonal lanes for each RP23CNC axis, explicit signal-common blocks,
  horizontal motor leads, and a far-right DIN power corridor.
- Reason: the previous layout used diagonal power branches and repeated signal
  fan-outs that crossed or overlaid one another, making individual paths hard
  to follow.
- Evidence: SVG XML parse passed; Chrome headless rendered the PNG preview;
  visual inspection confirmed separated signal, motor, and power routes.
- Struggle: the first clean-lane draft still overlaid the PSU-to-DIN `+V` and
  `0V` routes and put the X white terminal on the opposite side of its motor
  block. Both issues were corrected before recording this result.
- Next action: compare the explanatory routes against the installed terminal
  silkscreens and verify the physical harness before applying power.

<a id="elog-20260904144351"></a>
### 🟨 2026-09-04 14:43:51 -0500 - MIXED/OPEN - Recorded completed TB6600 signal harness wiring

- Status: physical installation reported complete; installed-driver behavior
  remains open.
- Category: hardware, wiring, TB6600, X/Y/A.
- Summary: The owner reported all X, Y, and A TB6600 signal pins and common
  returns wired over approximately six-inch runs using 24 AWG conductors.
  Black is common `G`, yellow is `En`, white is `Dir`, and blue is `Stp`.
- Evidence: owner report; current entries MOT-001 through MOT-008 in
  `docs/hardware/WIRING_TABLE.md` and `HW-20260904-003`.
- Limitation: Wiring completion is not a functional pass. Power-off continuity
  and short checks plus the one-axis-at-a-time E-03 input test remain required.
- Next action: verify every endpoint and the common-cathode polarity before
  applying motor power; keep motors disconnected during E-03.

<a id="elog-20260904144801"></a>
### 🟨 2026-09-04 14:48:01 -0500 - MIXED/OPEN - Verified TB6600 signal-harness continuity

- Status: physical continuity gate complete; installed-driver behavior remains
  open.
- Category: hardware, wiring, TB6600, X/Y/A.
- Summary: The owner reported end-to-end continuity for all three six-inch
  RP23CNC-to-TB6600 signal harnesses, including the black common-`G` paths and
  their common-block jumpers.
- Evidence: owner report and
  `docs/report/lab-notes/2026-09-04-pre-e03-tb6600-signal-harness-continuity.md`.
- Limitation: Meter model, readings, inter-wire short checks, powered signal
  response, and input-current behavior were not recorded. The result does not
  close E-03.
- Next action: complete the power-off short check, then run E-03 one driver at
  a time with motors disconnected and record the functional pass/fail result.

<a id="elog-20260904152239"></a>
### 🟨 2026-09-04 15:22:39 -0500 - MIXED/OPEN - Moved pen/TMAG XY offset ownership to P100

- Status: converter implementation and documentation updated; physical P100
  registration remains unverified.
- Category: software, firmware, test, coordinate-frames, tool-offset, p100
- Summary: Removed the converter's `tool_offset_x_mm`/
  `tool_offset_y_mm` settings and XY translation. G-code and preview positions
  now share one direct frame; P100 remains the sole owner of the measured
  `pen - TMAG` correction and G54 registration.
- Reason: Applying the correction in both the converter and P100 would shift
  the pen twice. Keeping the correction at the runtime registration seam also
  allows the saved G-code to remain independent of the current machine setup.
- Evidence: `WSW-20260904-001`; three coordinate-frame regression tests;
  Python syntax check; documentation index write/check.
- Limitation: The measured P100 offset, commissioning gate, and physical
  pen-at-center result remain open until magnetic registration is commissioned.
- Next action: Validate P100's installed `pen - TMAG` values and run a
  pen-lifted calibration pattern before production plotting.

<a id="elog-20260904-clarified-n20-endpoint-stall-current"></a>
### 🟨 2026-09-04 - HARDWARE/PARTIAL - Clarified N20 endpoint stall current

- Status: owner-reported endpoint-stall observation clarified; formal T-01C
  preload-hold acceptance remains open.
- Category: hardware, toolhead, n20, preload, testing
- Summary: The owner clarified that the approximately `0.18 A` reading occurred
  when the N20 retracted to the travel endpoint and pressed the LIFT_HOME
  switch. It is an endpoint stall current, not current measured while holding a
  selected operating preload.
- Evidence boundary: The spring identity/compression, force, rail behavior,
  driver-fault state, and temperatures were not recorded. Therefore the result
  does not establish T-01C preload-hold capability or qualify the full
  DRV8833/regulator electrical or thermal margin.
- Evidence: `docs/report/lab-notes/2026-08-30-t-01-preload-current-observation.md`;
  `docs/testing/TEST_PLAN.md`.
- Next action: Repeat at the guarded working compression with a current-limited
  supply and record hold dwell, force/position, rail voltage, current, driver
  state, and temperatures; then complete T-01C/T-01D.

<a id="elog-20260904-corrected-n20-unloaded-current-after-alignment"></a>
### 🟨 2026-09-04 - HARDWARE/PARTIAL - Corrected N20 unloaded current after alignment

- Status: E-05 unloaded-current baseline corrected; spring-loaded capability
  remains separately qualified only by owner report.
- Category: hardware, toolhead, n20, alignment, testing
- Summary: The owner clarified that aligned unloaded N20 motion current is
  `0.009 A`. The earlier `0.043 A` toolhead motion reading included extra
  mechanical load from a lead screw that was not nearly straight against the
  heat-set insert; the alignment has since been corrected.
- Result: `0.009 A` is now the normal unloaded-motion baseline. The earlier
  `0.043 A` result remains historical evidence that the rail survived a
  higher accidental alignment load, but is not the normal no-load value.
- Limitation: This correction does not replace the spring-installed
  `0.019-0.050 A` observation or qualify the reported `0.18 A` stall current,
  loaded rail margin, or formal T-01C hold dwell.
- Evidence: `docs/report/lab-notes/2026-08-12-e-14b-toolhead-local-power.md`;
  `docs/testing/TEST_PLAN.md`;
  `docs/changes/hardware/2026/2026-09-04-correct-n20-unloaded-current-after-alignment.md`.
- Next action: Use the corrected alignment for the next controlled spring-load
  test and record current, force, rail voltage, dwell, and temperatures.

<a id="elog-20260904-passed-bounded-n20-endpoint-stall-test"></a>
### 🟨 2026-09-04 - HARDWARE/PARTIAL - Passed bounded N20 endpoint-stall test

- Status: bounded E-06 endpoint-stall observation passed; T-01C preload-hold
  evidence was not recorded.
- Category: hardware, toolhead, n20, preload, testing
- Summary: With the lead screw aligned against the heat-set insert, the owner
  tested the N20 at 6.0 V with a 0.20 A bench-supply current limit. The motor
  retracted until it could travel no farther and pressed the LIFT_HOME switch;
  the supply read 0.18 A at that endpoint for approximately 30 seconds and the
  endpoint test repeated successfully 10 times.
- Result: The bounded switch-pressed endpoint-stall observation passed without
  reaching the supply limit. No known-compression operating-preload hold was
  measured.
- Limitation: Current was read at the supply; rail voltage, driver fault state,
  temperature, spring identity/compression, operating preload force, and
  long-duration endurance were not recorded. T-01C remains open.
- Evidence: `docs/report/lab-notes/2026-09-04-e-06-t-01c-n20-stall-preload-hold.md`;
  `docs/testing/TEST_PLAN.md`.
- Next action: Repeat the guarded current/hold test at a known safe spring
  compression, then continue the mechanical/force characterization sequence.

<a id="elog-20260904-made-pulse-response-per-tool-during-preflight"></a>
### 🟩 2026-09-04 - HARDWARE/IMPLEMENTED - Made pulse response per-tool during preflight

- Status: control-test architecture clarified; no physical test result changed.
- Category: hardware, rp23cnc-software, toolhead, force-control
- Summary: The project owner noted that the pulse-duration-to-force response
  will differ for each loaded pen or pencil. T-01E now establishes global N20
  actuator bounds, while T-01J performs a short bounded response check and
  selects per-tool force/threshold settings.
- Decision: Keep the load cell as the force authority. Do not apply one
  universal open-loop pulse-to-force curve to all tools; allow only bounded
  per-tool overrides inside the global actuator limits.
- Evidence: `docs/decisions/ADR-005-per-tool-pulse-response-preflight.md`;
  `docs/testing/TEST_PLAN.md`;
  `docs/changes/hardware/2026/2026-09-04-per-tool-pulse-response-preflight.md`.
- Next action: Complete T-01J for each intended pen or pencil after the global
  T-01E limits and load-cell calibration are accepted.

<a id="elog-20260904-replaced-toolhead-preload-spring"></a>
### 🟨 2026-09-04 - HARDWARE/OPEN - Replaced toolhead preload spring

- Status: replacement installed; current spring geometry and force envelope are
  unverified.
- Category: hardware, toolhead, spring, preload, testing
- Summary: The owner replaced the previously installed spring with an
  owner-reported compression spring measuring 0.4 mm wire diameter x 7 mm
  outside diameter x 25 mm free length.
- Decision: Treat the prior 0.535 in LIFT compression, 0.1885 in pen clearance,
  and spring-loaded N20/E-06 observations as historical to the removed spring.
  They are not control values for the current assembly.
- Evidence: `docs/report/lab-notes/2026-09-04-t-01a-new-spring-installation.md`;
  `docs/testing/TEST_PLAN.md`;
  `docs/changes/hardware/2026/2026-09-04-replace-toolhead-preload-spring.md`.
- Limitation: No replacement-spring free-length, solid-height, force, safe
  compression, clearance, or loaded-current measurement has been recorded.
- Next action: repeat T-01A unpowered, then repeat the guarded loaded actuator
  and force-envelope checks before reusing any prior preload setting.

<a id="elog-20260905-recovered-rp23cnc-usb-recognition"></a>
### 🟩 2026-09-05 - HARDWARE/VERIFIED - Recovered RP23CNC USB recognition

- Status: USB bring-up recovered; TB6600 signal verification remains open.
- Category: hardware, RP23CNC, USB, power-selector, TB6600.
- Summary: The RP23CNC was not recognized while the front `SWC USB` selector
  was on `SWC` and the board's main 12 V input was absent. With power removed,
  selecting `USB` restored laptop recognition.
- Interpretation: `USB` is required for USB-only board power. `SWC` is required
  when the main 12 V input supplies the onboard switching converter; USB can
  then remain connected for ioSender data.
- Evidence: `docs/report/lab-notes/2026-09-05-rp23cnc-usb-source-selector.md`;
  `docs/changes/hardware/2026/2026-09-05-rp23cnc-usb-source-selector-bringup.md`.
- Limitation: No STEP, DIR, or ENA waveform has been measured yet.
- Next action: run E-03 one TB6600 at a time with motors disconnected and the
  oscilloscope referenced to RP23CNC signal ground.

<a id="elog-20260905-passed-installed-tb6600-signal-response-test"></a>
### 🟩 2026-09-05 - HARDWARE/SUCCESS - Passed installed TB6600 signal response test

- Status: E-03 passed for the installed X, Y, and A TB6600 signal harnesses.
- Category: hardware, RP23CNC, TB6600, stepper, commissioning.
- Summary: The owner tested the completed common-cathode signal wiring with
  motor phases disconnected. ioSender commands returned `ok`; the A-axis
  status moved 150 -> 160 -> 150 for relative positive and negative moves.
- Result: `ENA+` measured about 4.82 V at idle and 0 V while moving; `DIR+`
  measured about 0 V for positive A and 4.82 V for negative A; `PUL+` reached
  about 5.22 V on the oscilloscope during motion. X and Y were reported to
  match the A-axis response.
- Struggle/recovery: The initial console view appeared to contain only sent
  command text; enabling visible replies and sending one command at a time
  exposed the expected acknowledgements. An early direction check used
  `ENA+`; moving the meter to `DIR+` separated the two signal roles.
- Evidence: `docs/report/lab-notes/2026-09-05-e-03-tb6600-installed-signal-response.md`;
  `docs/testing/TEST_PLAN.md`; `docs/hardware/WIRING_TABLE.md`;
  `docs/changes/hardware/2026/2026-09-05-tb6600-installed-signal-response.md`.
- Limitation: Motor-phase order, current/microstep DIP settings, loaded
  motion, physical direction, lost-step behavior, and thermal margin remain
  open for E-04/M-01 and later tests. Status reports also showed `Pn:ZA`; the
  active Z/A input state must be resolved before full-machine homing.
- Next action: perform E-04 DIP/current confirmation, then connect one motor
  at a time for M-01 under current-limited power.

<a id="elog-20260905-passed-initial-a-axis-direction-jog"></a>
### 🟨 2026-09-05 - HARDWARE/PARTIAL - Passed initial A-axis direction jog

- Status: Initial A-axis portion of M-01 passed; repeatability and heating
  evidence remain open.
- Category: hardware, A-axis, TB6600, stepper, motion testing.
- Summary: With the A TB6600 at 8× microstep and 1.5 A/phase, the owner ran
  `G1 A10 F120` and `G1 A-10 F120` in incremental mode. The A mechanism moved
  counterclockwise for positive A and clockwise for negative A. The Y TB6600
  was then tested with `G1 Y1 F60` and `G1 Y-1 F60`; positive Y moved north and
  negative Y moved south. The X TB6600 then moved east for `G1 X1 F60` and
  west for `G1 X-1 F60`.
- Result: The A positive move completed at approximately `0.44 A`, both Y
  moves were reported at about `0.43 A`, and both X moves at about `0.42 A`.
  All readings were below the 2 A temporary test limit. No stall or failed
  move was reported in the final direction checks.
- Evidence: `docs/report/lab-notes/2026-09-05-m-01-a-axis-direction-jog.md`;
  `docs/testing/TEST_PLAN.md`.
- Limitation: An initial X attempt was reported as jerking forward and
  backward; the subsequent X east/west result was clean, but the exact wiring
  correction was not recorded. Motor/driver temperature, repeat-cycle
  return-to-mark, and lost-step behavior were not measured; M-01 remains
  partial.
- Result update: After ten X `+5`/`-5` cycles at `F60`, the owner reports that
  the physical carriage/frame marks returned to the exact starting position.
  This provides no observable X lost-step or coupling-slip evidence for that
  cycle test.
- Result update: After ten Y `+5`/`-5` cycles at `F60`, the owner reports that
  the physical carriage/frame marks also returned to the exact starting
  position. This provides no observable Y lost-step or coupling-slip evidence
  for that cycle test.
- Thermal observation: No noticeable heating was reported at the X or Y
  motors or TB6600 drivers during the initial jog and return checks. This was a
  touch-based observation without numeric temperature readings.
- Next action: Repeat positive/negative A moves for multiple cycles and record
  motor/driver temperature for all three axes.

<a id="elog-20260905-completed-m-01-low-speed-jog-test"></a>
### 🟩 2026-09-05 - HARDWARE/SUCCESS - Completed M-01 low-speed jog test

- Status: M-01 passed for the conducted low-speed X/Y/A jog and return checks.
- Category: hardware, X-axis, Y-axis, A-axis, TB6600, stepper, motion testing.
- Summary: X moved east/west, Y moved north/south, and A moved
  counterclockwise/clockwise for positive/negative commands. Supply readings
  were approximately 0.42 A, 0.43 A, and 0.44 A respectively.
- Result: X and Y physical carriage marks returned exactly after ten positive
  and negative cycles. The A motor pulley returned to the exact same position
  relative to the motor body after its repeat cycle set. No stalls were
  reported.
- Thermal observation: No noticeable heating was reported at any motor or
  TB6600 driver; all remained cold to the touch. This is qualitative evidence,
  not a numeric temperature measurement.
- Evidence: `docs/report/lab-notes/2026-09-05-m-01-a-axis-direction-jog.md`;
  `docs/testing/TEST_PLAN.md`.
- Limitation: The earlier X jerking symptom was corrected/retested, but the
  exact wiring change was not recorded. Longer dwell, quantitative temperature
  measurement, rate ramp, and dimensional calibration remain separate tests.
- Next action: begin M-02 one-axis rate-ramp testing under the same current
  and mechanical safety limits.

<a id="elog-20260905-m-02-a-axis-rate-ramp-through-f600"></a>
### 🟨 2026-09-05 - HARDWARE/IN PROGRESS - M-02 A-axis rate ramp through F600

- Status: M-02 remains in progress; the A-axis rate ramp has been validated
  through `F600` for the recorded move pattern.
- Category: hardware, A-axis, TB6600, stepper, motion testing.
- Result: `F180`, `F240`, `F300`, `F360`, `F420`, `F480`, `F540`, and `F600`
  completed without reported stalls or jerks. At both `F480` and `F540`, the mechanism
  returned exactly to its physical reference mark and remained cool to the
  touch. The `F480` supply current was approximately `0.465 A`, the `F540`
  supply current was approximately `0.476 A`, and the `F600` supply current was
  approximately `0.485 A`.
- Result update: An apparent `0.5 mm` F600 return offset was later traced to the
  operator moving the pulley during inspection. It is discarded as a
  reference-handling error, not a machine repeatability failure.
- Result update: The operator reported that the audible speed appeared to
  plateau near `F500`. This is not yet evidence of a controller cap because the
  short move may not reach cruise speed; verify the A-axis maximum setting or
  measure STEP frequency on a longer move.
- Result update: In a follow-up comparison the operator could distinguish
  `F495`, while `F500`, `F540`, and `F600` sounded identical. This strengthens
  the approximately `F500` rate-cap hypothesis, pending configuration or STEP
  frequency verification.
- Result update: The ioSender A-axis settings screen confirms `$113 = 500.000
  deg/min`; `F540` and `F600` therefore cannot exceed an actual planner rate of
  `F500`. The operator corrected `$103` from the initial `250.000` screenshot
  value to `4.44444`, and the later `$$` report confirms it. M-04 then passed
  the one-motor-revolution check with `A360 F300` in both directions.
- Result update: After `$113` was raised to `5000.000`, `G1 A720 F5000` and
  `G1 A1440 F5000` completed smoothly but with visibly slow ramp-up and
  ramp-down. At `$123 = 10 deg/sec^2`, the target `83.33 deg/sec` takes about
  `8.3 s` to reach; this is an acceleration-profile observation, not a final
  plotting-rate decision.
- Result update: The same `A1440 F5000` forward/reverse check passed at
  `$123 = 25` and `$123 = 50` with no reported stalls or return-position errors.
  Current and temperature were not recorded for these two steps.
- Result update: The operator then raised `$113` to `15000`, `$123` to `4000`,
  and ran the corresponding `F15000` A-axis forward/reverse test. Motion was
  reported smooth in both directions. Assuming the same `A1440` travel, the
  target is `250 deg/sec`; each ramp is about `0.063 s`. Current, temperature,
  and exact travel were not recorded.
- Result update: The operator then raised `$113` to `40000` and ran
  `G1 A1440 F40000` and `G1 A-1440 F40000`. Both directions reportedly landed
  exactly on the reference mark. At `$123=4000`, the ramps require only about
  `111` commanded degrees combined, so `A1440` includes a sustained-speed
  section. The 12 V supply display read `0.492 A` during motion and `0.122 A`
  while idle. The motor remained cool to the touch after the run; no
  instrumented temperature or repeated-cycle count was recorded.
- Result update: The operator confirmed `$113 = 80000.000 deg/min` and reported
  that `G1 A14400 F80000` and `G1 A-14400 F80000` returned perfectly. With
  `$123=4000`, this corresponds to about `18.5 RPM` at the bed and an
  approximately `11.1 s` move with a sustained-speed section. Current,
  temperature instrumentation was not recorded. Repeated forward/reverse
  cycles remained non-problematic, and both the motor and driver remained cool
  to the touch.
- Result update: The operator then increased `$123` to `6000` and reported that
  the same `A14400 F80000` forward/reverse movement remained smooth and
  repeatable. Each ramp is about `0.22 s`; both the motor and driver remained
  cool to the touch.
- Measurement limitation: an earlier longer run showed approximately
  `0.47-0.476 A`, but the exact rate was not recorded; dwell duration and
  instrumented temperature were not captured.
- Decision: retain `$103 = 4.44444`. Unloaded A-axis motion is complete through
  `$113=80000`, `F80000`, and `$123=6000`: repeated forward/reverse cycles were
  non-problematic and both the motor and driver remained cool to the touch.
  Instrumented thermal data and pen-engaged force testing are separate follow-up
  work; M-05 and the X/Y rate checks remain.
- Evidence: `docs/report/lab-notes/2026-09-05-m-02-a-axis-rate-ramp.md`;
  `docs/testing/TEST_PLAN.md`.
- Next action: complete M-05 bed-ratio verification, then continue M-02 on X/Y.

<a id="elog-20260906-added-gp27-normal-status-guardrails"></a>
### 🟨 2026-09-06 - RP23CNC-SOFTWARE/IMPLEMENTED - Added GP27 normal-status guardrails

- Status: firmware implementation complete and disabled by default; no hardware
  commissioning or controller-side wait was enabled.
- Category: rp23cnc-software, hardware, toolhead, GP27, P100, safety.
- Summary: Reused the already-isolated GP27/U3 path in firmware only as a
  future candidate normal-print completion status, while preserving exclusive
  GP28/P100 ownership for magnetic readiness and scan states.
- Result: Core 0 now qualifies stable M3 contact with three filtered in-band
  samples and qualifies M5 clear only behind the T-01H clearance gate. Core 1
  can publish either result only when magnetic control is disarmed, GP28 is
  inactive, both cores are live, and no fault is present. The external output
  gate remains false.
- Safety boundary: Every GP28 assertion suppresses normal status and forces
  GP27 inactive for an initial conservative 20 ms before the fresh P100
  readiness ACK. Boot, fault, re-arm, and scan states drive GP27 inactive or
  retain their existing magnetic meaning.
- Evidence: Arduino CLI compile for `rp2040:rp2040:sparkfun_promicrorp2350`,
  `git diff --check`, and documentation index checks passed. See
  `RPSW-20260906-001`.
- Limitation: F-08 must prove U3/controller polarity and the fresh ACK timing;
  T-01H must prove normal M5 clearance; a future RP23CNC wait must be bounded
  by timeout and alarm. GP27 remains at `LIMA`; no wiring or macro change was
  made.
- Next action: keep fixed G4 dwell behavior until those commissioning gates and
  controller-side acceptance tests have passed.

<a id="elog-20260906-x-axis-preliminary-motion-and-scale"></a>
### 🟩 2026-09-06 - HARDWARE/VERIFIED - X-axis preliminary motion and scale

- Status: unloaded X M-02 and M-03 checks passed for the documented scope.
- Category: hardware, rp23cnc-software, X-axis, TB6600, commissioning.
- Summary: The operator selected `$110=1500` mm/min and `$120=500` mm/sec^2,
  then reported five matched `X50`/`X-50` moves at `F1500` smooth with exact
  return to the reference mark. A 100 mm caliper check corrected the initial
  calculated `$100=80.000000` to `$100=79.71303` steps/mm.
- Evidence: `$100=80.000000` produced 100.36 mm for `X100`; at `$100=79.71303`
  the repeated `X100` measured exactly 100 mm and `X-100` returned exactly to
  the original mark. See `HW-20260906-002` and the M-02/M-03 X lab notes.
- Limitation: The initial 10 mm measurement was rejected as inaccurate, and no
  X motor/driver temperature observation was recorded during the repeated-rate
  test. The settings remain preliminary unloaded values.
- Next action: retain these values for pen-free coordinated X/Y/A testing;
  complete homing/limits and later pen-loaded validation before production use.

<a id="elog-20260906-a-axis-continuous-travel-setting"></a>
### 🟩 2026-09-06 - HARDWARE/VERIFIED - A-axis continuous-travel setting

- Status: current controller configuration verified in ioSender.
- Category: hardware, rp23cnc-software, A-axis, rotary, soft-limits.
- Summary: Set `$133=0.000` degrees because the 12:1 rotary bed has no
  mechanical travel endpoint. A remains enabled with its existing calibrated
  resolution, rate, and acceleration.
- Boundary: This does not enable a soft limit, standard A homing, or P100.
  `$130`/`$131=508` mm are measured X/Y end-to-end physical travels, but they
  are not authorization to enable soft limits before physical homing/endpoint
  verification.
- Evidence: ioSender settings display; `HW-20260906-003`.
- Next action: retain unlimited A travel and use the separate magnetic P100
  registration process when that commissioning path is ready.

<a id="elog-20260907-converter-x-y-a-run-and-guarded-x-y-envelope"></a>
### 🟩 2026-09-07 - HARDWARE/VERIFIED - Converter X/Y/A run and guarded X/Y envelope

- Status: a pen-free converter-generated sample completed and returned to the
  manually established G54 X/Y/A references; the conservative X/Y software
  envelope is active. Controlled boundary and timing checks remain open.
- Category: hardware, rp23cnc-software, windows-software, X/Y/A, M-03, M-06,
  M-07, soft-limits, G54.
- Summary: The operator selected `$100=80.00000` after a later caliper
  recheck, enabled `$20=1` and `$40=1` with conservative `$130=455.000` and
  `$131=446.000`, then successfully homed X/Y (`H:1,3`). Because the Y limit
  changed the homed coordinate frame, the manual pen-axis center was refreshed
  at `MPos:-232.900,-191.200`; the operator also used temporary G54 `A0`.
- Result: Pen-free `kindergarten-house-sun.gcode` completed without a reported
  motion symptom. `G90 G54 G0 X0 Y0 A0` returned the pen axis exactly to the
  center mark and the bed exactly to the A reference.
- Boundary: The finite X/Y values are observed-safe software-envelope values,
  not hard-stop measurements. No explicit boundary-rejection/recovery,
  preview-versus-runtime, controlled radius sweep, P100, or pen/toolhead test
  was performed. The temporary G54 reference remains non-production.
- Evidence: `HW-20260907-002`; `2026-09-07-converter-house-sun-and-soft-limits.md`.
- Next action: perform controlled X/Y soft-limit rejection/recovery and the
  inner/middle/outer-radius converter M-06 timing/geometry check before
  proceeding to pen-loaded work.

<a id="elog-20260906-pen-free-x-y-a-coordinated-smoke-test"></a>
### 🟩 2026-09-06 - HARDWARE/VERIFIED - Pen-free X/Y/A coordinated smoke test

- Status: basic M-06 repeatability evidence passed; full converter timing and
  geometry validation remains open.
- Category: hardware, rp23cnc-software, X/Y/A, coordinated-motion, M-06.
- Summary: With all three TB6600 axes powered, matched simultaneous diagonal
  moves were reported perfect at `F15000` and `F20000`. X/Y carriage and A-bed
  reference marks returned exactly to their starts.
- Result: The pen-free sequence validates basic simultaneous motion in both
  directions. It uses no M3/M5 command and does not involve the toolhead.
- Limitation: A large `A720` component makes low scalar feeds appear slow;
  this manual symmetric test neither validates converter geometry nor proves
  radius-aware tangential speed or preview timing.
- Evidence: `HW-20260906-004`; `2026-09-06-m-06-xya-coordinated-smoke.md`.
- Next action: run a converter-generated pen-free sample at inner, middle, and
  outer radii; compare emitted blocks, elapsed time, and returned marks.

<a id="elog-20260906-x-y-physical-homing"></a>
### 🟩 2026-09-06 - HARDWARE/VERIFIED - X/Y physical homing

- Status: X/Y physical-home portion of M-07 passed; hard/soft limits and G54
  registration remain open.
- Category: hardware, rp23cnc-software, homing, limits, X/Y, M-07.
- Summary: X homes east and Y homes south using their installed normally-closed
  switches. The controller was changed from a Z/A/XY phase sequence to one
  XY-only phase with Y-only homing-direction inversion.
- Result: `$HX` and `$HY` each passed, followed by an initial and two repeated
  combined `$H` cycles. The two logged repeats finished without alarm at
  `MPos:-10.000,-498.000,0.000,0.000` with `H:1,3`.
- Boundary: `$20` and `$21` remain zero. `$27=10.000` mm is intentional wire
  clearance at the switches. Homing does not change the stale G54 offset, and
  P100 magnetic registration still owns future G54 X/Y/A setup.
- Evidence: `HW-20260906-005`; `2026-09-06-m-07-xy-physical-homing.md`.
- Next action: validate endpoint/hard-limit behavior separately before enabling
  limits; do not stream converter output until G54 registration is commissioned.

<a id="elog-20260906-temporary-manual-g54-xy-reference"></a>
### 🟨 2026-09-06 - HARDWARE/VERIFIED - Temporary manual G54 XY reference

- Status: a pen-corrected XY reference is available only for guarded pen-free
  commissioning; P100 M-08/M-09 remain open.
- Category: hardware, rp23cnc-software, G54, TMAG, pen offset, commissioning.
- Summary: The TMAG was aligned to the center magnet at `(-232.900,-283.300)`
  MPos, then the pen axis at `(-232.900,-253.200)`. This measured
  `sensor_to_pen=(0.000,-30.100)` mm (`pen - TMAG`).
- Result: At the centered pen axis, `G10 L20 P1 X0 Y0` was accepted, producing
  matching X/Y `MPos` and `WCO`; A was intentionally not changed.
- Boundary: This manual visual alignment neither validates magnetic centroid
  scanning nor supplies an A orientation. P100 must overwrite the temporary
  G54 reference before production drawing.
- Evidence: `HW-20260906-006`; `2026-09-06-manual-temporary-g54-xy-reference.md`.
- Next action: preserve the temporary A boundary and run only guarded pen-free
  tests until P100 prerequisites are commissioned.

<a id="elog-20260906-centered-converter-g54-output-and-corrected-m-06-sample"></a>
### 🟩 2026-09-06 - WINDOWS SOFTWARE/SUCCESS - Centered converter G54 output and corrected M-06 sample

- Status: converter coordinate-frame correction and automated checks passed;
  installed pen-free M-06 remains open.
- Category: software, converter, G54, X/Y/A, M-06, safety.
- Problem: the planner rotated artwork about its SVG center but emitted the
  unshifted document coordinates. A 200 mm sample centered at `(100,100)`
  therefore produced X/Y coordinates around `(100,100)` in a G54 frame whose
  bed center is `(0,0)`; its diagonal park target was outside the circular bed.
- Result: clipped artwork is now normalized once into the G54 bed-center frame,
  and NE parking uses the drawable-circle diagonal. The M-06 sample now uses
  explicit 20/50/80 mm-radius polylines with a reversed middle loop; tests
  verify G54 centering, safe parking, and both A drawing directions.
- Boundary: this does not register G54 on the controller, set A0, or authorize
  P100/toolhead operation. The operator must establish and inspect the
  temporary pen-free references before streaming the sample.
- Verification: `python -m unittest discover -s software/tests -v` passed.
- Next action: generate the sample with blank pen commands/zero delays, inspect
  the first rapid and park block, then perform the guarded installed M-06 run.

<a id="elog-20260907175346"></a>
### 🟨 2026-09-07 17:53:46 -0500 - HARDWARE/OPEN - Required scale-force transfer calibration

- Status: E-07 was made explicit; physical calibration remains open.
- Category: hardware, toolhead, HX711, force calibration, testing.
- Decision: a digital-scale test must establish the signed relationship between
  settled filtered HX711 delta and grams-force at the clamped pen tip. This
  mapping is necessary to select meaningful contact, target, release, and
  hard-force thresholds.
- Method: clamp a capped or rigid non-marking dummy tool as a normal pen; use
  at least five gentle known scale-force points across the intended range and
  at least three load/unload cycles; record raw/filtered readings, conversion,
  residual, and hysteresis.
- Boundary: the scale mapping calibrates sensing, not motor PWM, actuator
  travel, or spring response. It is required during commissioning and periodic
  profile verification, not before every print.
- Evidence: `HW-20260907-001`; E-07 and T-01B in `docs/testing/TEST_PLAN.md`.
- Next action: complete the guarded E-07 fixture procedure after the
  LIFT_HOME and safe actuator travel envelope are available.

<a id="elog-20260913-replace-hx711-force-sensing-path-with-cs1238"></a>
### 🟨 2026-09-13 - HARDWARE/PLANNED - Replace HX711 force-sensing path with CS1238

- Status: NAU7802 breakout purchased as spare and CS1238 selected as the active
  HX711-form-factor replacement; neither board has been received, wired, or
  flashed.
- Category: hardware, rp23cnc-software, toolhead, load-cell, cs1238,
  force-control, testing.
- Evidence: Three correctly clear-started, time-synchronised HX711/scale
  traces reached approximately 59.3 g, 70.7 g, and 71.0 g, then cleared to
  0.0 g. The HX711 failed force-path classification: its no-contact response
  overlapped first confirmed contact and it remained highly offset after
  physical release. Lubrication improved the N20 motion path but does not make
  the HX711 a valid force authority.
- Decision: Replace the HX711 with a CS1238 breakout in the same two-hole
  module form factor, retaining the 300 g load cell and GP0/GP1 as
  `DT`/`DRDY-DOUT` and `SCK`. Do not assume the exact breakout's pin order,
  supply range, or load-cell terminal labels before receipt inspection. The
  earlier NAU7802 is a spare, not a parallel sensor path.
- Test plan: E-07C power-off/motor-inert inspection and CS1238 bring-up; E-08C
  40/640/1280 SPS installed rate/noise windows; E-09C three bounded 6-down/6-up
  scale-video traces with RMS-band separation. The N20 remains asleep for the
  first two gates. The former 12-down trace is prohibited as the first test.
- Safety boundary: M5/PEN_CLEAR remains a conservative timed lift plus proven
  physical clearance reserve. No M3 force seek, hold threshold, automatic
  approach, or controller handshake is enabled by this purchase.
- Next action: On receipt, photograph the exact CS1238 breakout and inspect
  its 3.3 V/data-clock/bridge wiring requirements before removing the HX711.

<a id="elog-20260914-cs1238-motor-inert-bring-up-source"></a>
### 🟨 2026-09-14 - RP23CNC SOFTWARE/IMPLEMENTED - CS1238 motor-inert bring-up source

- Status: `e07c_cs1238_sensor_bringup` compiles for the SparkFun Pro Micro
  RP2350. It is ready to flash only after receipt inspection; no installed
  hardware claim is made.
- Category: rp23cnc-software, hardware, toolhead, CS1238, force control,
  testing.
- Result: native-USB commands provide raw/tare, 40/640/1280 SPS selection,
  60-second Welford rate/noise statistics, and an ADC internal-short check.
  It leaves GP2 and GP4--GP7 untouched and has no code path to DRV8833, N20,
  M3/M5, TMAG, or the service UART.
- Verification: `arduino-cli compile --fqbn
  rp2040:rp2040:sparkfun_promicrorp2350
  firmware\\pen_pressure\\e07c_cs1238_sensor_bringup` passed with CS123x
  library 1.1.0.
- Boundary: E-07C must identify the exact received board and measure the
  connected bridge resistance and `E+`--`E-` excitation. Some TL431-reference
  CS1238 modules require a documented board-specific correction for a
  low-impedance load cell. No threshold, control cadence, or actuator trace is
  approved by this software alone.
- Evidence: `RPSW-20260914-001`; E-07C/E-08C in
  `docs/testing/TEST_PLAN.md`.
- Next action: perform the motor-inert receipt/electrical inspection, then run
  the 40/640/1280 SPS windows before creating the bounded CS1238 E-09C trace.

<a id="elog-20260915-pico-2-dual-sensor-calibration-daq"></a>
### 🟨 2026-09-15 - HARDWARE/PLANNED - Pico 2 dual-sensor calibration DAQ

- Status: planned wiring and PC-storage architecture only; no fixture wiring,
  firmware, or load test has been performed.
- Category: hardware, rp23cnc-software, windows-software, toolhead, Pico 2,
  CS1238, INA101, strain gauge, force calibration.
- Decision: replace the historical HX711/kitchen-scale transfer method with
  one Pico 2 monotonic-timebase acquisition fixture. CS1238 #1 reads the
  installed 300 g toolhead bridge; the instructor 5 N reference sensor uses
  the existing INA101 board and Pico ADC0 after the board's output has been
  proven safe. The PC stores raw timestamped records and separate metadata.
- Inspection update: supplied board photos identify the amplifier as INA101KU,
  with upper terminals `OUT`, `5V`, `+V`, `-V`, and `GND`, a 100 kOhm trim,
  and a 4.3 kOhm fixed resistor. The documented gain relation is
  `G = 1 + 40 kOhm / R_G`; the gain-network topology and lower load-cell
  terminal order remain a power-off continuity/metering task.
- Safety boundary: the toolhead bridge has only one ADC owner during a test;
  do not parallel the Pico CS1238 with the Pro Micro/HX711 path. The unknown
  INA101 board must be supplied, referenced, and metered before its output is
  connected to the 0-3.3 V Pico ADC. The physical E-stop and main-power cutoff
  remain required for later loaded tests.
- Diagram clarification: the bench schematic now draws PC USB as the Pico
  power/data path; Pico 3.3 V is only for CS1238 #1. It separately draws the
  verified INA101 `+V`, `-V`, and `GND` supply leads and leaves the board's
  labelled `5V` terminal as an unconnected, continuity-mapping prerequisite.
- Procedure update: added a supervised setup checklist with explicit
  de-energized inspection, exclusive bridge ownership, safe INA101-output
  proof, and raw-data acceptance gates. It records that Pico DAQ firmware and
  the PC logger have not yet been implemented.
- Calibration-scope clarification: the loaded phase uses existing Pro Micro
  service-UART commands and the established 6 V toolhead rail to create pen
  force. Pico/CS1238 and Pico/ADC0 record the response only; the bridge is
  still disconnected from the Pro Micro ADC. A verified manual 6 V cutoff is
  required because the documented E-stop does not itself remove that rail.
- Architecture research: selected two PC USB COM ports with no Pro Micro
  controller/power rewiring: Pico native USB owns the high-rate raw force
  stream; the established USB-to-TTL adapter on Pro Micro `Serial2` sends
  only low-rate controlled-pulse commands and records acknowledgements.
  Externally powered native Pro Micro USB is a later voltage-check option.
- Timing update: reserve temporary Pro Micro `GP1` as a 3.3 V
  `MOTION_ACTIVE` output to Pico `GP14`, plus a separate `TOOL_GND` to Pico
  `GND` signal reference. Pico timestamps both marker edges with its own
  monotonic clock, so PC/USB latency is excluded from command-to-force
  alignment. GP1 returns to CS1238 clock duty after the fixture is removed.
- Results requirement: every E-09C run will retain raw sample/event/command
  files and a versioned paper figure package. Overlays use two Pico sensor
  traces and the Pico-clocked Pro Micro marker lane; transfer and residual
  plots evaluate calibration without assuming linearity.
- Diagram/power correction: the five-terminal INA101 board has one `GND`
  terminal that branches to the dual-supply midpoint and Pico AGND. The
  schematic now shows one series-linked dual-output bench supply; if its
  continuity check passes, the `5V` bridge-excitation terminal shares the
  supply's +5 V rail rather than using a third supply.
- DAQ control update: Pico GP15 now uses a latching SPST ON/OFF switch. ON
  grounds the `INPUT_PULLUP` pin/starts capture; OFF releases it/stops capture.
  It is explicitly separate from actuator power and the E-stop.
- PCB/datasheet reconciliation (2026-09-18): the supplied instructor PCB
  artwork shows the 5 N reference load cell as an integral four-pad assembly;
  the rear green five-position terminal block is its only user wiring
  interface. TI's INA101KU SOL-16 pinout identifies `+V`/`-V` as the amplifier
  rails and `GND` as the `Common` reference. The board's separate `5V` label
  is therefore not an INA101 supply pin and is likely bridge excitation. Its
  visible 4.3 kOhm part is likely `R_G` (about 10.3 V/V); the 100 kOhm pot is
  more likely offset trim. Every one of these board-specific mappings remains
  subject to the documented power-off continuity check before wiring or
  energizing the board.
- Owner terminal-role confirmation (2026-09-18): board `5V` was powered from
  an Arduino 5 V rail in the original installation. It is therefore the
  confirmed bridge-excitation input. The fixture uses the same series-linked
  bench supply: its +5 V rail branches to both INA `+V` and board `5V`; this
  does not add a third power supply. The fixture remains unpowered and the
  required short/polarity/output-span checks are unchanged.
- Evidence: `HW-20260915-001`; `docs/hardware/PICO2_DUAL_SENSOR_DAQ.md`;
  `docs/hardware/pico2-dual-sensor-daq.html`;
  `docs/report/lab-notes/2026-09-18-ina101ku-instructor-pcb-datasheet-reconciliation.md`.
- Next action: identify the actual INA101/reference-sensor terminal and supply
  details, inspect both CS1238 boards, then perform the specified power-off
  and meter checks before writing DAQ firmware.

<a id="elog-20260919-pico-2-raw-dual-sensor-daq-firmware"></a>
### 🟨 2026-09-19 - RP23CNC-SOFTWARE/IMPLEMENTED - Pico 2 raw dual-sensor DAQ firmware

- Status: source implemented; Pico SDK compilation and all fixture bench tests
  remain open.
- Category: rp23cnc-software, hardware, windows-software, Pico 2, CS1238,
  INA101, strain gauge, force calibration.
- Result: added a native RP2350 Pico SDK project that uses GP2/GP3 for CS1238
  #1, GP26/ADC0 for the INA101 `OUT`, GP14 marker interrupts, GP15 latching
  DAQ enable, and Pico USB CDC. It emits raw `SAMPLE` records, marker `EVENT`
  records, and test lifecycle records with a Pico monotonic-time origin.
- Safety boundary: this code is Pico-only data acquisition. It contains no
  actuator commands, Pro Micro service-UART path, DRV8833 pins, or toolhead
  power control. GP15 controls capture only; the manual toolhead power cutoff
  and E-stop remain required for a later loaded test.
- Decision: do not use an Arduino core for this fixture. The target is
  `PICO_BOARD=pico2`; its host stream is designed for a future Windows logger
  to create raw sample/event CSV files without substituting USB receipt time
  for the measurement clock.
- Verification: source static review and `git diff --check` passed. No local
  Pico SDK / ARM toolchain was available for a build, and no hardware was
  connected or energized.
- Next action: install/select a Pico SDK toolchain, build and flash the UF2,
  prove the INA101 output range, then run the motor-unpowered 30-second
  timestamp/marker acceptance gate before applying toolhead 6 V.
- Evidence: `RPSW-20260919-001`; E-09C;
  `firmware/pen_pressure/pico2_dual_sensor_daq/`.
