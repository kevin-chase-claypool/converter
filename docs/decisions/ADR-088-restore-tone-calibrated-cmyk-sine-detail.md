# ADR-088: Restore tone-calibrated CMYK sine detail and accept 4 mm as the production pitch

> Superseded by ADR-089 and `WSW-20261215-002`: tone-dependent excursion,
> tone-driven row gating, and clipped-entry phase integration did not satisfy
> the operator's strict stationary-row requirement. Row envelopes and
> per-channel lattices are now fixed.

- Status: superseded
- Date: 2026-12-15
- Supersedes: ADR-087
- Superseded by: ADR-089
- Amends: ADR-084, ADR-085
- Related: ADR-086, ADR-080, ADR-082, ADR-083

## Context

ADR-087 fixed every `waves_color` row to the same `0.30 * pitch`
excursion. That removed tone-driven depth and made 3 mm rows look more
stationary, but operator review of the Golden Sunset portrait showed that it
also removed the excursion that carries much of the separated ink density,
closed eyelids, facial shading, clothing pattern, and background detail.
Color reproduction and image detail were no longer acceptable.

The operator had already accepted `4 mm` as the lowest practical pitch for
the `0.95 mm` Tombow pen on this portrait. `3 mm` remained visibly striated.
The shared phase-modulated carrier from ADR-086 was still the right way to
keep uniform-tone rows parallel and prevent independent row-phase noise, but
it cannot replace tone-dependent calibrated amplitude.

## Decision

- Restore the calibrated amplitude curve: a row's excursion ranges from
  `0.06 * pitch` in highlights toward `0.44 * pitch` in solid tone, following
  the measured pen/pitch curve, scaled by `DotScale` and
  `WaveDepthIntensity`, and capped at `0.48 * pitch`.
- Keep calibrated tone-frequency inversion and deterministic whole-row gating
  from the row's mean tone. Do not add a second dense-pitch gain on top of the
  measured coverage curve.
- Keep the ADR-086 shared carrier. Every row starts from the same seeded phase
  and applies the common carrier delta at each X position; image tone adds
  only the calibrated frequency departure. Uniform-tone rows therefore stay
  exactly parallel on the equidistant baseline lattice.
- Keep the `1.4x` channel detail plus `0.55x` signed scene-luminance probes at
  each row baseline and both `0.32 * pitch` offsets, mean-preserving
  normalization, the `512 px` bounded preview preparation, the
  `64` rotated-grid preview samples, and the production
  C45/M67.5/Y22.5/K0 parked-angle contract.
- Set the Tombow CMYK workspace default paper pitch to `4 mm`. Treat `4 mm` as
  the accepted production pitch for this pen/photo recipe and keep `3 mm`
  rejected for it; `5 mm`, `6 mm`, and `8 mm` remain available for lighter
  output.
- Make source/ink/motion preview-view toggles update the existing scene
  immediately without replacing a completed status with a false
  “Building...” state or enabling Cancel preview for work that is not running.

## Consequences

- Image tone once again controls both winding frequency and calibrated
  stroke excursion, restoring separated ink coverage and fine structural
  detail.
- Same-tone rows remain phase-locked and parallel. Different tones may occupy
  different calibrated depths within the fixed baseline lattice, which is
  required to reproduce their ink density; baselines never move or become
  uneven.
- The default dense-pitch preset is `4 mm`; `3 mm` is not an accepted setting
  for this image and Tombow pen.
- No random per-row phase, row-local warp, staggered channel angle, dense-pitch
  gain, or fixed-excursion shortcut remains in the active `waves_color` path.
- Physical four-pen overlay validation on paper remains open.

## Verification

- The shared-carrier regression verifies exact uniform row baselines, common
  starting phase, exact parallel gaps at multiple X positions for uniform
  tone, and varying crest spacing from the carrier modulation.
- Tone-response regressions verify that calibrated detail changes local
  excursion and that between-baseline probes affect a row.
- Debug and Release suites pass `355/355`; the Release solution build has zero
  warnings and zero errors.
- Golden Sunset at Manual `160%`, `4 mm`, and `512 px` renders effective
  C/M/Y/K coverage `0.169 / 0.556 / 0.613 / 0.452` against target
  `0.129 / 0.508 / 0.586 / 0.358`. Channel-correlation / global-correlation /
  MAE is `0.700 / 0.769 / 0.148` at 2 px, `0.836 / 0.883 / 0.108` at 3 px,
  `0.915 / 0.944 / 0.088` at 6 px, and `0.928 / 0.956 / 0.083` at 12 px blur.
- The fresh Manual `160%` export publishes four audited programs with `888`
  marks and `465,783` points. The manifest passes with zero errors, Python
  configured-reach motion checks report zero problems on all four files, and
  maximum ink envelopes are K `177.027`, C `176.991`, M `176.951`, and
  Y `176.875 mm`, all inside `177.8 mm`.
- The WPF/OpenGL probe reports `64/64` temporal samples, a complete
  framebuffer, and `NoError` on the AMD Radeon 880M.
- Interactive inspection of the final `4 mm` preview confirms restored faces,
  glasses, closed eyelids, clothing pattern, and background structure.
  Switching to the source image and back refreshes the view immediately,
  retains the completed row/mark summary, and leaves Cancel preview disabled.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: restored
  tone-dependent calibrated excursion while retaining the shared carrier.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: `4 mm`
  workspace default and accurate preview status for synchronous view toggles.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs` and
  `CmykWorkspaceTests.cs`: shared-carrier, detail, default-pitch, and preview
  state regressions.
- `docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`,
  `CONVERTER_V2_WORKFLOW.md`, `v2/README.md`, and `software/README.md`:
  current behavior and measured evidence.
