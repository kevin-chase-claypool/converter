# ADR-082: Calibrate CMYK sine coverage and average the preview before judging color

- Status: accepted
- Date: 2026-12-14
- Amended by: ADR-083
- Amends: ADR-079
- Related: ADR-038, ADR-069, ADR-080, ADR-081

## Context

The continuous `waves_color` rows preserved row topology but did not reproduce
the Golden Sunset photo closely. Two independent faults were present:

- The tone-to-frequency equation treated the sine stroke as non-overlapping
  arc length. Raster checks showed that it produced about `22%` ink coverage
  for an almost-white tone and only about `75%` coverage for full tone. The
  resulting 200% preview had mean RGB `[0.530, 0.429, 0.384]` against the
  separated target's `[0.663, 0.391, 0.280]`; the image was desaturated and
  cyan-overprinted in highlights.
- At fit-to-bed zoom, high-frequency ribbon triangles became narrower than a
  screen pixel. Point-sampled triangles dropped substantial magenta, yellow,
  and black coverage, making the on-screen preview much paler than the
  geometry it represented.

## Decision

### Coverage-calibrated sine rows

- Derive local frequency by inverting measured coverage curves over pen/pitch
  ratio and amplitude ratio instead of assuming independent stroke area.
- Vary local sine amplitude continuously with tone from `0.06` to `0.44` of
  the paper pitch. Light areas remain close to the physical pen-width floor;
  dark areas have enough excursion and frequency to approach solid coverage.
- Sample each shortest high-frequency cycle at least six times so the polyline
  represents the calibrated waveform rather than aliasing it.
- For a row whose mean channel tone is below the physical single-row floor,
  use deterministic row gating: emit the whole row with probability
  `meanTone / penFloor`, and boost its local requested tone by the inverse
  probability. A drawn row still runs continuously across the non-white
  artwork; white source pixels, image bounds, and the planning clip remain the
  only breaks.
- Scale effective pen clearance correctly across Manual artwork scale so the
  coverage curves are evaluated in paper space.
- Use an `8 mm` default paper pitch for the `0.95 mm` Tombow workspace. This
  measured optimum balances the low-tone floor against the darkest achievable
  stroke coverage.

### Coverage-faithful preview

- Render the OpenGL scene into a sample framebuffer with a `4 x 4` stratified
  subpixel jitter sequence.
- Accumulate 16 linear-light-weighted samples in an `RGBA16F` target before
  presenting. Until the 16th sample arrives, show the latest opaque sample so
  the paper never appears gray during refresh.
- Reset accumulation whenever the projection or scene changes. Playback and
  camera motion therefore stay interactive while a static fit view converges
  within 16 frames.

## Consequences

- At Manual 200% and `8 mm` pitch, the blurred on-screen composite reaches RGB
  mean `[0.575, 0.389, 0.283]` against target `[0.663, 0.391, 0.280]`. Mean
  absolute RGB error falls from `0.154` to `0.058` (about 62%); green and blue
  bias are effectively zero.
- Cyan coverage remains `0.195` against target `0.107` because one continuous
  row per active band cannot deposit less than roughly `penWidth / pitch` at
  every crossing. Sparse whole-row gating removes most of that highlight
  overprint but cannot remove a channel locally without chopping a row.
- Existing `5 mm` presets remain supported and improve from `0.154` to about
  `0.071` mean absolute RGB error; `8 mm` is the better default for maximum
  color reproduction with the Tombow pen.
- The preview is still bounded and non-authoritative. Physical four-pen color
  and overlay validation remains required.

## Verification

- Unit tests cover full achievable coverage at light, middle, and dark tones,
  low-tone row gating with continuous emitted rows, white-mask breaks,
  deterministic output, cancellation, and planning-clearance rejection.
- Complete Debug and Release suites pass `351/351`.
- The WPF/OpenGL runtime probe reaches `16/16` temporal samples on AMD Radeon
  880M, OpenGL 4.6, with a complete framebuffer and `NoError`.
- The real Golden Sunset recipe at Manual 200%, `8 mm` pitch, and `0.95 mm`
  Tombow pen published four audited programs (`792` marks / `269,968` points);
  configured-reach Python motion analysis reports zero problems and maximum
  emitted ink radius `183.447 mm` inside `184.150 mm`.

## Amendment

ADR-083 adds mean-preserving local detail contrast, uses the placed planning
region for coverage-floor gain estimation, and moves the default Tombow pitch
to `6 mm` for crisper reproduction. The `8 mm` option remains available.
