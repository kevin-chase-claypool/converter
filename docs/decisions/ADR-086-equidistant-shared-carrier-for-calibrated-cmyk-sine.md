# ADR-086: Keep calibrated CMYK sine rows equidistant with a phase-locked shared carrier

> Updated by ADR-088: the shared carrier, uniform baselines, and operator
> label remain current. ADR-087's fixed excursion removed tone-dependent
> detail and color coverage and was superseded; calibrated tone-dependent
> amplitude is restored from the coordinated starting phase.

> Further updated by ADR-089: tone no longer changes row amplitude or row
> membership. Every row uses a fixed per-channel envelope and lattice, with
> phase integrated from one global origin across masks and clipping.

- Status: accepted
- Date: 2026-12-14
- Amends: ADR-085
- Related: ADR-078, ADR-079, ADR-082, ADR-084, WSW-20261031-001, WSW-20261204-008

## Context

The color-calibrated sine screen had good measured color but showed repeated
striations in the live preview. Attempts to fix it with staggered channel
angles only changed horizontal striations into diagonal striations. Giving
each row a different golden-ratio starting phase and then a row-local phase
warp made the geometry less regular still, but it broke the defining
equidistant-row behavior.

The converter had already solved this class of problem for the Python
equidistant Wave screen:

- `WSW-20261031-001` varies a shared carrier smoothly across the image while
  keeping the same phase and displacement on every row.
- `WSW-20261204-008` lets each row express its own image tone from a
  coordinated starting phase while retaining the fixed equally spaced
  baseline lattice.

## Decision

- Keep the physical row baselines on the exact uniform spacing lattice. No
  random per-row phase offset, row-local phase warp, or angle change is added.
- Reuse `CmykWaveScreen.CommonWavePhases` for the color sine screen. Every row
  starts from the same seeded phase and receives the same phase-modulated
  base-carrier delta at each X position.
- Keep the color calibration: each row's tone maps through the measured
  frequency/amplitude curves, and only the calibrated departure from the
  shared base frequency is accumulated per row. Uniform-tone rows therefore
  remain exactly parallel at the configured pitch while image tone still
  changes waveform frequency and depth.
- Preserve the production C45/M67.5/Y22.5/K0 parked-angle contract.
- Present the native style as **Wave - equidistant color match** so the
  operator-facing name states the geometry the color calibration uses.
- Resolve dense 3 mm ribbons in the static OpenGL preview with an `8 x 8`
  rotated subpixel grid (`64` samples) rather than `4 x 4` (`16` samples), so
  the preview does not add an extra quantization pattern on top of the ink
  geometry.

## Consequences

- Rows remain on an equidistant baseline lattice and share a common
  phase-modulated carrier; the screen no longer depends on independent row
  phase noise to hide banding.
- Color reproduction stays at the calibrated 3 mm result while the live
  preview better represents the physical strokes.
- Static previews take longer to settle after a view change because they
  accumulate 64 samples rather than 16; the rendered geometry and output
  remain cached and unaffected by pan/zoom.
- Angle staggering and row-local phase warps remain rejected approaches.
- Physical four-pen overlay validation remains open.

## Verification

- The geometry regression verifies uniform 3 mm baseline gaps and identical
  starting offsets, then samples several X positions across a
  frequency-modulated screen and requires every adjacent vertical gap to stay
  at 3.000000 mm while crest spacing varies.
- Complete Debug and Release suites pass `357/357`.
- The WPF/OpenGL runtime probe passes on the AMD Radeon 880M with `64/64`
  accumulated samples, a complete framebuffer, and `NoError`.
- Golden Sunset at Manual 200%, 3 mm pitch, and 512 px renders effective
  C/M/Y/K coverage `0.166 / 0.536 / 0.586 / 0.306` against the separated
  target `0.107 / 0.496 / 0.579 / 0.316`. RGB correlation/MAE is
  `0.816/0.114`, `0.903/0.084`, and `0.935/0.070` at 3/6/12 px blur.
- The Manual 160% export publishes four programs with 776 marks / 538,514
  points, zero configured-reach problems, and maximum ink radii K `177.028`,
  C `176.986`, M `176.950`, and Y `176.875 mm`, all inside `177.8 mm`.
