# Converter V2 CMYK Composite Separation

## Status

Converter V2 now has native raster preparation and an in-memory CMYK separator.
The preparation path decodes common image files, applies EXIF orientation,
composites alpha over paper white, fits the image into a millimetre page,
resamples within a native bound, applies levels and tone controls, and produces
the scene-depth and paper masks used before channel screening.
Fit inside, center-cropped Fill, and post-screen Manual artwork scaling share
one paper-space placement contract across preview and both native generators.

The native `rectilinear` channel screen is implemented, and it can generate an
audited fixed-angle four-program set. Native `lines` and `crosshatch` styles
share the same row-run engine, and native `halftone` supports circles, solid
spirals, and overdraw. Native `gyroid` and `contours` share the calibrated
field-contour engine. Native `stipple` and `tsp` share a seeded Poisson-disc
sampler and deterministic routing. Native `CmykWaveScreen` implements the
complete Wave family: `waves_even`, `waves_fixed`, `waves_fidelity`, and the
explicitly enabled legacy `waves` and `waves_zero` diagnostics. Embedded RGB
ICC profiles are color-managed to sRGB before tone preparation and separation.
The native-only `waves_color` screen adds coverage-calibrated continuous sine
tracks and is the CMYK workspace default.

## Inputs

`CmykRgbImage` stores finite normalized RGB samples as a row-major float array.
`CmykToneSet` returns one float coverage array per C/M/Y/K channel at the same
dimensions. Arrays retain source top-to-bottom row order. `CmykImageSampling`
is the shared page-frame accessor: page coordinates are right-handed with
`+X` east/right and `+Y` north/up, so source top rows map to high page Y and
source left columns map to low page X. All native screen families use that
conversion before emitting paper-space marks.

`CmykImagePreparationOptions` controls the final adjusted luminance cutoff for
bare paper with `WhitePaperThreshold`. The default is `0.98`; valid values are
`0.50` through `1.00`. The workspace exposes the same setting as `White
threshold (0-1)` in preview, export, and presets.

`CmykSeparationOptions` controls:

- gray-component replacement;
- per-channel coverage weights;
- target-luminance gamma;
- optional per-ink RGB transmittance overrides;
- total-ink limit;
- coordinate-descent iterations.

Default nominal process transmittances are:

```text
C  #00AEEF
M  #EC008C
Y  #FFFF00
K  #231F20
```

The default channel weights are `1,1,1,0.8`; total ink is limited to `3.2`.

## Image preparation

`CmykImagePreparer.PrepareFile` returns:

- normalized prepared RGB;
- C/M/Y/K coverage arrays;
- common scene-depth values;
- a final-adjusted white-paper mask using the configured threshold (default
  `0.98` luminance after tone controls);
- page offsets and rendered millimetre size;
- prepared pixel dimensions and millimetres per prepared pixel.

Pipeline:

1. decode raw RGB while preserving the embedded ICC profile;
2. convert an opaque RGB image's embedded ICC profile to sRGB, matching the
   legacy Python branch; alpha-bearing images keep their raw channels for
   paper compositing;
3. apply the EXIF orientation transform;
4. apply `max(16, ResolutionPixels)` and the 8-pixel Python minimum without
   upscaling the source above its original dimensions;
5. aspect-fit inside page margins, or centrally crop to the margin aspect for
   Fill mode;
6. resample to the prepared longest side;
7. composite transparent pixels over paper white;
8. optionally stretch luminance between the configured low/high percentiles;
9. optionally sharpen luminance with Pillow-compatible 8-bit unsharp masking;
10. record scene depth from the level-adjusted/sharpened luminance;
11. apply saturation, soft contrast, and shadow-weighted brightness;
12. record the white-paper mask from the final adjusted luminance, so pixels
    at or above `WhitePaperThreshold` are bare paper for Wave screening; the
    default is `0.98`, and the operator can adjust it from `0.50` to `1.00`;
13. run composite-aware CMYK separation;
14. optionally move dark locally neutral C/M/Y coverage into K while
    preserving composite luminance.

The native bounds are 4096 requested resolution pixels and 16,777,216 prepared
pixels. Embedded RGB matrix/TRC profiles are parsed within a 16 MiB profile
cap and transformed directly to D50 sRGB with bounded `rXYZ`/`gXYZ`/`bXYZ`
matrices and `curv`/`para` tone curves; this matches Python LittleCMS within
two 8-bit levels for Display P3-style profiles. Other RGB profiles use a
WIC `Rgba64` conversion fallback. Invalid profiles fall back to raw RGB, and
alpha-bearing images skip the profile transform to match Python's legacy
compositing branch. EXIF dimensions/orientation remain honored.

The desktop workspace maps `CmykWorkspaceImageSettings` and
`CmykWorkspaceSeparationSettings` through
`CmykWorkspaceExportService.CreateImageOptions` into these same native option
records. It exposes auto levels, level clip, saturation, contrast, brightness,
GCR, gamma, C/M/Y/K weights, total ink limit, solver iterations, optional
sharpening, and optional k-only neutral-shadow cleanup for both the bounded
live preview and exact export. K-only smoothing uses half the editable CMYK pen
width. `CmykInkProfileService` also loads
Converter V1 `cmyk-ink-profile` JSON measurements: present C/M/Y/K entries
override nominal transmittances for separation and subtractive preview while
missing channels remain nominal. The selected profile is embedded in presets
and recorded in manifest evidence; nominal values remain the reset/default.

### Artwork placement

`CmykArtworkPlacement` owns the shared placement transform. `Inside` retains
the complete source inside the page margins at source aspect and is the
default. `Fill` crops the source centrally to the margin rectangle's aspect
before resampling and separation. `Manual` keeps the Inside-prepared tone
field, screens it normally, then multiplies all resulting artwork around page
center by the configured `10-1000%` factor. X/Y offsets shift artwork in paper
millimetres (`+/-1000 mm`, positive Y north/up) and transformed segments are
clipped to a centered planning circle inside the 14.0-inch (`355.6 mm`
diameter) drawable guide. Scaling therefore carries artwork beyond the
original PNG/page box before cutting the excess. The live workspace resolves
the known legacy 360 mm production compensation path to the documented 368 mm
stock profile. Its `184.15 mm` coverage remains the profile's defined
correction field, while the workspace's active machine reach is the
14-inch `177.8 mm` drawable radius. With the profile's `1.141625 mm` maximum
reserve and the `0.95 mm` Tombow pen radius, the default clip is `176.183 mm`;
preview and export share that exact value.

Registration crosses are generated after artwork placement and do not scale or
move with it. Their names follow the registered Y-up frame: NW/NE lie on the
high-Y edge and SW/SE on the low-Y edge. Per-ink pen offsets still apply
afterward. Effective path
tolerance, sharpening radius, and k-only radius are divided by the effective
scale before screening so their final paper-space values stay constant;
physical pen width and offsets are never scaled. Screen spacing is likewise
divided by artwork scale before screening and restored by the placement
transform, so `Screen pitch (paper mm)` is unchanged when the image is
enlarged. Wave row clearance is
divided before screening, so shrinking artwork cannot reduce the final
pen-plus-edge separation below its configured physical requirement.

## Rectilinear screen

`CmykRectilinearScreen.Generate` consumes one prepared channel and returns
page-space polylines:

- tone sampling is nearest source pixel in the prepared page rectangle;
- row pitch starts at half Fill/Dot pitch and is advanced by
  `pitch * (1 + 6 * (1 - easedTone))`;
- the eased value follows the mean inked tone on each row and moves halfway
  toward the next row mean;
- sample step is `max(0.3, min(pitch / 2, 1.0))` mm;
- runs below the `0.06` ink floor break, and runs shorter than `0.8 mm` are
  discarded;
- overlapping neighboring-row spans join only when connector quarter, midpoint,
  and three-quarter samples all remain over ink;
- connected chains use antiphase row direction and remain one pen-down mark
  until blank paper forces a break.

Limits are 100,000 rows, 2,000,000 samples, and 250,000 connected marks.

## Lines and crosshatch

`CmykLineScreen` exposes the next two styles through the same
`CmykLineRunsGenerator`:

- `lines` uses adaptive row pitch with `light_stretch = 2`, the `0.06` ink
  floor, and no row-to-row connectors;
- `crosshatch` uses `max(1, levels - 1)` evenly distributed families over 180
  degrees with thresholds `1/(passes+1) .. passes/(passes+1)`;
- each crosshatch family permits row connectors no longer than two pitches;
- a connected crosshatch family replaces separate runs only when it removes at
  least `15%` of the family's pen cycles;
- connector quarter, midpoint, and three-quarter samples must remain over the
  family threshold.

Both styles return page-space marks and aggregate pass/row/sample/mark/length
statistics. `CmykFixedAngleGCodeGenerator` can emit all four channels as
rectilinear, lines, or crosshatch.

## Halftone

`CmykHalftoneScreen` uses a square lattice rotated by the channel screen angle:

- requested pitch inflates when `area / pitch^2` exceeds the mark cap;
- each grid point samples the nearest prepared tone pixel;
- values below the `0.06` floor are omitted;
- radius is `min(pitch / 2, pitch / 2 * sqrt(tone) * dotScale)`;
- hollow dots are 8-step closed circles;
- solid dots are two-turn 14-step spirals matching the existing `solid_dots`
  conversion, including polygon center/radius normalization;
- overdraw supports one to three deterministic passes with the existing
  pitch-derived offset.

The fixed-angle program generator routes halftone channels through the same
registration, audit, publisher, and motion-guard contract.

## Stipple and TSP

`CmykStippleScreen` implements both styles over one deterministic sampler:

- spacing is clamped to the `0.2 mm` screen minimum;
- the point cap is `max(16, MaximumMarks)` clamped to `60,000`, and the attempt
  cap is `min(points * 30, 1,000,000)`;
- candidates are uniform in the prepared page rectangle and use the same seed
  and sequence as Python `random.Random(integer)` (`MT19937` seeded through
  `init_by_array`);
- tone uses the stipple `0.04` floor; a candidate survives when a random draw
  is not greater than tone and no accepted point lies closer than the spacing
  in the 3x3 neighbouring spatial-grid cells;
- stipple draws closed 8-step circles with radius
  `max(pen_diameter / 2, spacing * 0.12) * max(0.1, dotScale)`;
- TSP passes the same points to a greedy nearest-neighbor spatial grid that
  starts at point zero and preserves Python's cell and index tie order;
- TSP emits one continuous mark only when at least two points exist;
- overdraw supports one to three deterministic passes.

The fixed-angle generator resolves each channel as `Seed + channelIndex`
(cyan 0, magenta 1, yellow 2, black 3) and uses the profile's pen diameter.

## Field contours

`CmykFieldContourScreen` implements `gyroid` and `contours` over one prepared
channel:

- sampling pitch follows the source pixel pitch and spacing cap;
- contours use tone directly as elevation;
- gyroid uses `0.5 + 0.25 * tone * (sin(kx)cos(ky) + sin(ky)cos(kx))` and no
  blur;
- contours apply a quarter-spacing separable box blur;
- mean tone gradient over cells above the shading `0.04` floor calibrates the
  level interval;
- level count is `round(span / interval)` clamped to 6..256;
- canonical marching-squares edges produce bit-identical shared crossings;
- levels are visited longest-first and thinned at half-spacing separation;
- segments stitch into continuous pen-down contours.

Grids are capped by `MaximumCells` (default 60,000, minimum 4).

## Wave screens

`CmykWaveScreen` implements all five stored Wave screen styles over a prepared
CMYK channel:

- `waves_even` translates one common carrier across equidistant baselines. When
  per-row tone spacing is enabled, every row normalizes its own visible tone,
  integrates its own frequency, and keeps the uniform baseline lattice.
- `waves_fixed` keeps each row on an equal baseline, uses the channel's
  smoothed tone for depth, derives a shared carrier from the darkest row at
  each column, and applies a bounded row-local phase warp.
- `waves_fidelity` adds shared scene-tone row density, per-ink duty limiting,
  coarse-cell ordered dithering, immediate source-pixel contrast spikes,
  alternating row phase, and tight-lattice centerline nesting.
- legacy `waves` and `waves_zero` promote to `waves_even` unless
  `AllowVariableWaveSpacing` is explicitly enabled.

### Color-matched sine screen

The Python-compatible Wave modes above were tuned primarily for visible
waveform geometry. `CmykWaveColorScreen` therefore adds a separate
native-only `waves_color` style in the Wave family instead of changing Python
parity behavior. Its row geometry is strictly fixed: tone never changes row
amplitude, baseline, centerline, membership, or phase origin.

- Select one fixed per-channel row lattice before inspecting tone. All four
  channels use every nominal band (`4 mm` at the default). The earlier cyan
  two-band (`8 mm`) lattice was removed after color-reproduction tests showed
  that it capped rendered cyan near `8%` and prevented a more balanced
  separation from matching the source. Necessity masking still suppresses
  unnecessary cyan points, so the full lattice does not force cyan into warm
  highlights.
- Keep every lattice row as a fixed candidate. There is no hashed,
  probabilistic, or tone-driven row-membership gating. Visibility rules may
  suppress points and split a mark into segments, but never move, remove a
  candidate slot, or phase-shift its row.
- Compute one constant envelope per channel from that channel's overall mean
  separated tone, scaled by `DotScale`/`WaveDepthIntensity` and capped by the
  Converter V1 clearance budget:
  `min((pitch - clearance) * 0.48, 0.44 * pitch * scale)`. At `4 mm` pitch,
  `0.95 mm` pen, and `0.05 mm` edge allowance this is `1.44 mm`.
- Invert measured stroke-coverage curves over pen/pitch and the fixed
  amplitude ratio to choose local angular frequency. Tone changes only
  winding frequency. It cannot deepen, flatten, or delete a row.
- Give all rows the same seeded start and reuse
  `CmykWaveScreen.CommonWavePhases` for the smooth base carrier. Integrate
  each row's extra frequency from the first local-frame X sample across all
  samples. Invisible, final-adjusted paper-mask, and planning-clipped columns
  suppress points only; they never reset phase or frequency history.
- Sample channel tone and scene luminance at the baseline and both
  `0.32 * rowSpacing` probes, taking the largest deviation from the row mean.
  Combine `1.4x` channel detail with `0.55x` signed scene-luminance detail,
  then renormalize over geometry pixels independent of paper mask/clipping.
  Between-baseline features therefore affect frequency/phase, never
  excursion.
- Apply the Converter V1 `0.06` ink floor to each channel's raw separated
  coverage. Track the maximum raw channel tone across the baseline and both
  band probes; emit a point only when that value is at least `0.06` and the
  point is inside the non-white artwork and planning clip. This removes
  unnecessary ink from clean regions and may segment a row without changing
  its baseline, envelope, frequency, or phase.
- Estimate coverage-floor compensation from prepared non-white pixels mapped
  inside the final planning clip circle, including artwork scale and X/Y
  placement offsets, rather than averaging pixels that will be clipped away.
- No second dense-pitch gain is applied on top of the measured coverage
  calibration because it suppressed calibrated cyan response. A target at
  or below the coverage floor returns zero compensation rather than being
  clamped to a 10% density floor.
- Sample the maximum paper frequency at six points per cycle so the polyline
  follows the calibrated oscillation. `Ink density gain`, `DotScale`, depth
  intensity, `WavePeriodPitches`, seed, and bounded frequency retain their
  tuning roles.
- Use a `4 mm` default paper pitch for the `0.95 mm` Tombow workspace.
  `4 mm` is the accepted production minimum for this pen/photo recipe; `3 mm`
  remains rejected after repeated striation review. `5 mm`, `6 mm`, and
  `8 mm` remain supported for smoother color and lighter exports. The pitch
  control remains in paper millimetres under Manual artwork scaling and is the
  fixed lattice pitch for every channel.
- Bound rows and samples to `100,000` and `2,000,000`, honor geometry and the
  final-adjusted paper mask, enforce the configured minimum mark length, and
  check cancellation during sampling and row emission.

The style keeps the production initial bed tilts C45/M67.5/Y22.5/K0 and is
rejected by shared rotating-A planning. Its paper-space screen angles are the
machine-Y complements C45/M22.5/Y67.5/K90, so after each one-time tilt every
program's machine rows run along Y and its sinusoid amplitude is carried by X.
It emits the same `CmykWaveRow` metadata contract and requires no occupancy
dither or stipple mask.

The five Python-compatible styles use the prepared page frame and
nearest-pixel sampling. Fixed-baseline modes smooth coverage and depth in the
local row frame, zero masked final-adjusted paper pixels, and validate
emitted rows with the same exact shortest-segment clearance check as Python.
Local conflict scaling damps only affected columns first; a whole-row
reduction or flat-baseline fallback is used only when the local pass cannot
prove clearance. Legacy `waves_zero` binary-searches one common depth scale
for the same guarantee.

`CmykWaveScreen.Generate` returns both `Point2[]` marks and `CmykWaveRow`
records containing the row index, baseline, policy, clearance scale, period,
period variation, and depth intensity. Candidate rows and samples are bounded
to `100,000` and `2,000,000`, with cancellation checked during sampling,
solving, and row emission.

All current screen families are consumed by both native CMYK G-code
generators. The desktop workspace always routes every production screen style
through the fixed-angle generator with cumulative bed angles C45/M67.5/Y22.5/K0
and Black as the no-tilt program. Production Wave screens default to a
row-locked compensation projection for each screen/fixed-bed angle pair; common
translation is removed so P100 owns centering, while the fixed tilt preserves
machine-X amplitude and machine-Y row travel. Shared rotating-A remains only as a
low-level native parity API described in
[`CONVERTER_V2_CMYK_SHARED_A_GCODE.md`](CONVERTER_V2_CMYK_SHARED_A_GCODE.md)
and is not exposed by the CMYK workspace.

`CmykScreenPreviewGenerator` also consumes the same native `ScreenChannel`
implementation and appends the shared registration-cross geometry. The WPF
workspace wraps that output in a bounded, non-authoritative `GpuScene` so
operators can inspect and toggle all four inks without a preview-only screen
algorithm. Fixed bed tilts, Wave machine-Y complements, ordinary screen
orientations, and low-level shared-A defaults are resolved through one
`CmykScreenAngles` implementation used by preview and both generators.

## Algorithm

For every pixel:

1. clamp RGB to `0..1`;
2. optionally shape target luminance with gamma while preserving hue;
3. seed GCR from the minimum CMY complement;
4. remove black from the CMY seed and normalize the remaining channels;
5. invert the forward multiply model
   `paper * product(1 - coverage * (1 - transmittance))`;
6. run the configured coordinate-descent iterations in log-density space;
7. scale all four channels if total coverage exceeds the ink limit;
8. apply per-channel weights and clamp back to `0..1`.

This is not a naive `1-RGB` separation. The forward composite can be evaluated
with `CmykColorSeparator.Composite`, which lets tests verify that the separated
plates reproduce source RGB.

## Safety and bounds

- Width, height, and sample count are validated before allocation.
- Non-finite RGB samples, weights, transmittances, and tone outputs reject.
- Transmittances are clamped to `1e-4..1.0`.
- Cancellation is checked every 4096 pixels.
- Image resolution is capped at 4096 pixels and prepared allocation at
  16,777,216 pixels.
- Embedded ICC parsing accepts at most 16 MiB, 65,536-entry curve tables, and
  checked tag offsets; unsupported or malformed profiles fall back to WIC or
  raw RGB instead of interrupting image preparation.
- Sharpening is bounded to `10..200 %` when enabled and a `0.2..5.0 mm`
  radius. K-only cleanup is bounded to `40..95 %` shadow start and `2..30 %`
  color tolerance, with radius derived from half the configured pen width.
- Artwork fit mode must be `Inside`, `Fill`, or `Manual`; manual scale is
  bounded to `10..1000 %`, and X/Y placement offsets to `+/-1000 mm`. Placed
  marks are clipped to the centered planning radius before paper-space pen
  offsets are applied. The preview request receives the production profile so
  preview and export resolve the same radius; standalone placement defaults to
  the `177.8 mm` drawable radius.
- Desktop live preview is capped at 512 pixels and 5,000 screen marks per ink
  (plus registration arms), with a `0.75 mm` minimum screen spacing. The
  color-matched sine screen uses a bounded 8,000-mark preview budget so its
  parallel track bundles do not lose rows; export uses the exact configured
  values.
- Wave screens preserve the configured pen-plus-edge clearance through exact
  segment checks, cap candidate rows at 100,000 and samples at 2,000,000, and
  honor the final-adjusted paper mask.
- The operation is CPU-only and has no file, controller, sender, or motion
  authority.

## Verification

- RGB patches and several control combinations match Python
  `separate_cmyk_composite` within `2e-5`.
- In-gamut white, neutral, skin, and shadow patches recomposite within `0.03`
  mean RGB error.
- Gamma above one darkens the composite.
- Channel weights scale plate coverage.
- Total ink respects the configured limit.
- Pre-cancelled conversion creates no tone result.
- Transparent pixels composite over white and produce no ink.
- Page fit, offset, prepared dimensions, and millimetres per pixel are checked.
- Fill mode centers and crops a non-square source to the page-margin aspect;
  Inside preserves the full source aspect. Manual placement scales and clips
  segmented and singleton marks, and fixed-angle/shared-A exports leave the
  registration-cross geometry and G-code unchanged while artwork changes.
- Auto levels expand a low-key gradient, while scene depth remains independent
  of saturation, contrast, brightness, GCR, and gamma.
- An exact-size prepared image matches the Python `prepare_image_tones` RGB,
  depth, geometry, and C/M/Y/K arrays.
- Embedded Display P3-style parametric, gamma, and table-curve ICC profiles
  match Python LittleCMS within two 8-bit levels and record conversion status;
  malformed profiles fall back to raw RGB, and alpha-bearing RGB images keep
  the legacy unmanaged composite behavior.
- Native luminance sharpening matches Python `prepare_image_tones` tone arrays
  within `5e-5` and depth within `2e-6`, and changes tones relative to the
  disabled path.
- Native k-only neutral-shadow cleanup matches Python tone arrays within
  `5e-5` and depth within `2e-6`, transferring neutral shadow coverage from
  C/M/Y toward K while leaving the disabled path unchanged.
- Rectilinear screen marks match Python `screen_channel(style="rectilinear")`
  point-for-point at 8-decimal coordinate precision.
- A dark field becomes one continuous serpentine, an interior blank band splits
  it, light tone opens the pitch, and the adaptive tone edge changes pitch
  gradually.
- Fixed-angle generation adds shared corner crosses, applies one constant A per
  ink, passes the native identity/registration audit, hands off to the native
  publisher, and passes the strict saved-G-code motion guard.
- Row-locked Wave generation reconstructs the exact one-angle projection for
  each channel during registration audit and records zero shared translation.
- Native `lines` and `crosshatch` marks match Python `screen_channel`
  point-for-point at eight-decimal precision; zero tone produces no marks, and
  four-level crosshatch adds directions/marks over two levels.
- Focused Python line/crosshatch tests pass `4/4`.
- Native hollow circles, solid spirals, and one/two-pass overdraw halftone marks
  match Python `screen_channel` point-for-point.
- Halftone blank tone, dot step counts, max-mark pitch inflation, and
  cancellation are covered.
- The focused Python halftone reference test passes `1/1`.
- Native gyroid and tonal-contour marks match Python
  `screen_channel` point-for-point at seven-decimal coordinate precision.
- Flat/white field inputs produce no contours, and cancellation stops sampling.
- Native stipple and TSP marks match Python `screen_channel` point-for-point at
  eight-decimal coordinate precision for one and two overdraw passes.
- The MT19937 stream matches Python `random.Random` for zero, small, negative,
  and above-32-bit seeds.
- Stipple and TSP share identical points and attempt counts; blank tone, point
  caps, overdraw, and cancellation are covered.
- Focused Python stipple/TSP reference tests pass `2/2`.
- Native `waves_even` shared and per-row modes, `waves_fixed`, non-tight and
  tight `waves_fidelity`, `waves_zero`, and legacy `waves` match Python
  `screen_channel` with identical mark and point counts and a maximum
  coordinate difference below `1e-7 mm`.
- Legacy promotion, fixed-baseline metadata, masked white paper, pen-clearance
  rejection, cancellation, and fixed-angle Wave routing are covered.
- Focused Python Wave oracle tests pass `37/37`, including the complete
  `test_wave_rows_geometry` module.
- Color-match Wave tests verify deterministic shared phase, exact uniform
  baselines and parallel gaps for uniform tone, fixed clearance-bounded
  excursion, fixed one-band lattices for C/M/Y/K with no
  tone-driven row deletion, below-floor channel omission, need-based row
  segmentation, mask-independent global phase, frequency-only detail response,
  cancellation, fixed-angle routing, strict saved-G-code motion, preset
  round-trip, and the calibrated preview budget. Workspace tests require
  Stipple to be hidden
  from the feature selector and rejected by presets and export while TSP
  remains available.
- Focused Python preparation/depth/transparency tests pass `4/4`.
- Focused Python rectilinear behavior tests pass `4/4`.
- The existing Python composite-separation fidelity suite passes `10/10`.
- The WPF four-ink preview matches native `ScreenChannel` marks point-for-point
  at the same resolution, appends shared registration geometry, applies the
  production Wave angle map, respects preview caps and cancellation, and
  filters ink visibility without changing screen geometry.
- Non-default desktop image and separation settings map to native preparation
  and match the preview/export screen geometry computed from explicit native
  options; out-of-range gamma and other bounded inputs reject before work.
- Preview per-ink offsets translate every screened mark and registration-cross
  point by the configured paper-space correction.
- Fixed-angle Wave G-code tests use an asymmetric top-left source region,
  undo each channel's parked bed rotation, and verify that C/M/Y/K all remain
  in the same upright page quadrant. The sampler also keeps NW/NE
  registrations on the physical high-Y edge.
- The preview scene passes already-Y-up page marks, ink ribbons,
  registration geometry, and optional pen-motion lines directly into OpenGL,
  so display and exported G-code share the same upright orientation.
- The shared renderer accumulates 64 `8 x 8` rotated-grid subpixel samples in an
  `RGBA16F` target before presenting. Narrow high-frequency sine ribbons
  therefore preserve their areal color coverage at fit-to-bed zoom instead of
  disappearing between point samples.
- The live preview, fixed-angle generator, and shared rotating-A generator
  apply the same manual scale, offset, clipping, and transformed statistics;
  manual Wave downscaling rejects before screening when final clearance would
  become unsafe.
- Subtractive preview uses physical pen-width triangle ribbons, a white paper
  surface, nominal C/M/Y/K transmittances, destination-multiply blending, and
  visibility filtering; optional red pen-down lines are off by default.
- Measured ink profiles accept partial channels, clamp values into the native
  transmittance range, reject malformed or out-of-range data, drive both
  separation and subtractive preview, round-trip through presets, and appear
  in published manifest evidence.
- Golden Sunset at Manual `152%`, `4 mm`, `0.98` white threshold, and
  `512 px` renders effective C/M/Y/K coverage `0.136 / 0.460 / 0.514 / 0.378`
  against target `0.108 / 0.458 / 0.509 / 0.348` with the tuned
  `FidelityDensityGain 82%` / `WaveDepthIntensity 112%`, ink gamma `0.95`,
  weights `100/100/95/90%` recipe. Against the adjusted source image,
  channel/global RGB correlation and MAE are `0.700/0.770/0.139` at 2 px,
  `0.840/0.884/0.092` at 3 px, `0.926/0.946/0.061` at 6 px, and
  `0.937/0.957/0.052` at 12 px blur.
- The fresh Manual `152%` Golden Sunset export publishes four audited programs
  (`1,924` marks / `445,346` points) with a passing manifest and zero errors.
  Python configured-reach checks at `0.95 mm` pen and `177.8 mm` reach report
  zero problems, with maximum ink radii K `177.024`, C `176.989`, M
  `176.948`, and Y `176.875 mm`.
- Non-geometry source/ink/motion preview toggles update the cached scene
  synchronously without setting the workspace into a false building state or
  enabling Cancel preview for work that is not running.

The complete .NET suite passes `396/396`.
