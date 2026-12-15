# ADR-089: Make CMYK sine row positions strictly fixed per channel

> Amended by ADR-090: row positions, envelopes, and phase remain strictly
> fixed, but points are emitted only where the channel's separated ink clears
> the 6% necessity floor. Unneeded regions may split rows into segments.

- Status: accepted
- Date: 2026-12-15
- Supersedes: ADR-088
- Amends: ADR-081, ADR-084, ADR-085, ADR-086
- Related: ADR-079, ADR-082, ADR-083, ADR-087

## Context

The operator made non-displacement of sine rows a strict requirement. Follow-up
inspection of the isolated cyan layer and the legacy Converter V1 geometry
identified three independent causes that made V2 rows appear pulled or
clustered:

1. `waves_color` still derived amplitude and whole-row gating from local tone.
   Cyan's mean separated tone is about `0.141`, below the `0.95 / 4 = 0.2375`
   single-row pen/pitch floor, so hash-gated row decisions removed roughly
   half of the cyan rows with mixed 4/8/16 mm visible gaps.
2. Phase integration restarted from each row's first visible column and reset
   its extra-frequency state at every clipped or masked column. Identical
   cyan rows therefore entered the image at different arbitrary phases.
3. The unconstrained `0.44 * pitch` excursion could reach `1.76 mm` at 4 mm
   pitch, exceeding Converter V1's `(pitch - clearance) * 0.48 = 1.44 mm`
   clearance-safe envelope and crowding neighbors.

Changing amplitude alone did not solve these phase and lattice defects.

## Decision

- Make row geometry strictly fixed once a screen is generated:
  - every row has one constant per-channel envelope;
  - tone never changes row amplitude, baseline, centerline, or membership;
  - no hashed, probabilistic, or tone-driven row deletion is allowed.
- Compute the fixed envelope once per channel from that channel's overall
  mean separated tone and cap it at the Converter V1 clearance budget
  `min((pitch - clearance) * 0.48, 0.44 * pitch * DotScale * depth)`.
  At `4 mm` pitch with the `0.95 mm` pen and `0.05 mm` edge allowance, the
  maximum is `1.44 mm`.
- Give each channel one fixed equidistant lattice before tone is inspected:
  - Cyan uses every second nominal band (`2 * pitch`, i.e. `8 mm` at the
    `4 mm` workspace default), because full-width `0.95 mm` cyan rows every
    `4 mm` have a hard area floor of `23.75%`, well above the photo's `14.1%`
    cyan mean; the `8 mm` lattice floor is `11.9%`.
  - Magenta, yellow, and black use every nominal band (`4 mm` at default).
- Tone may affect only horizontal frequency. Keep the measured
  frequency/coverage mapping, the `1.4x` channel plus `0.55x` scene-luminance
  detail probes, and mean-preserving normalization.
- Integrate each row's phase from one global local-frame X origin across all
  samples, including invisible or masked columns. Masks and clip boundaries
  may only suppress points; they may not reset, scale, or restart phase.
  Compute row mean/detail normalization from geometry pixels independent of
  the paper mask and planning clip.
- Retain the shared phase-modulated carrier, production
  C45/M67.5/Y22.5/K0 parked angles, `512 px` bounded preview preparation,
  `64` rotated-grid preview samples, and the accepted `4 mm` default/minimum
  screen pitch (`3 mm` remains rejected).

## Consequences

- Cyan is no longer deleted at the row level, shifted, or phase-distorted by
  tone. Its complete candidate lattice is a uniformly spaced `8 mm` family
  of fixed-amplitude, fixed-baseline rows; M/Y/K remain uniformly spaced at
  `4 mm`. ADR-090 may segment visible portions by channel necessity without
  changing those rows.
- Fine image structure is carried by frequency and phase along each fixed row
  instead of by moving the row envelope. This is necessarily lower contrast
  than the rejected variable-excursion experiment but satisfies the strict
  geometry contract.
- The physical coverage floor is explicit: continuous full-width `0.95 mm`
  rows at `4 mm` cannot average below `23.75%`. A thinner pen (about `0.52 mm`
  or less for this cyan mean) would permit a single `4 mm` cyan lattice while
  preserving the same strict row contract.
- Physical four-pen overlay validation remains open.

## Verification

- Debug and Release suites pass `358/358`; Release build has zero warnings and
  zero errors.
- New regressions verify:
  - cyan emits its complete fixed two-band lattice (`8 mm` gaps) with no
    low-tone row deletion, while magenta emits every `4 mm` band;
  - a solid-tone row reaches but does not exceed the `1.44 mm` clearance cap;
  - a white-mask split preserves identical phase coordinates relative to the
    unsplit row;
  - horizontal detail changes frequency without changing fixed excursion, and
    between-baseline probes shift the row phase.
- Golden Sunset at Manual `160%`, `4 mm`, and `512 px` renders effective
  C/M/Y/K coverage `0.139 / 0.520 / 0.578 / 0.404` against target
  `0.129 / 0.508 / 0.586 / 0.358`. Channel-correlation / global-correlation /
  MAE is `0.503 / 0.657 / 0.170` at 2 px, `0.685 / 0.800 / 0.127` at 3 px,
  `0.868 / 0.900 / 0.102` at 6 px, and `0.890 / 0.913 / 0.091` at 12 px blur.
- The fresh Manual `160%` export publishes four audited programs with `755`
  marks and `449,657` points. The manifest passes with zero errors; Python
  configured-reach checks at `0.95 mm` pen and `177.8 mm` reach report zero
  problems, with maximum ink radii K `177.028`, C `176.987`, M `176.943`, and
  Y `176.875 mm`.
- The WPF/OpenGL probe reports `64/64` temporal samples, a complete
  framebuffer, and `NoError` on AMD Radeon 880M.
- Isolated cyan inspection shows every row on the same fixed envelope and
  lattice, with no 4/8/16 mm hash-gating clusters or phase drift at image
  entry.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: fixed per-channel
  lattices and envelopes, no tone gating, and global mask-independent phase
  integration.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`: fixed-lattice,
  clearance-cap, global-phase, fixed-envelope, and detail-frequency tests.
- `docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`,
  `CONVERTER_V2_WORKFLOW.md`, `v2/README.md`, `software/README.md`, roadmap,
  change index, and engineering log.
