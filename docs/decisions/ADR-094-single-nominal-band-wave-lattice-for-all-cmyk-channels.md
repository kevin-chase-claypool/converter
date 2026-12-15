# ADR-094: Use one fixed nominal-band Wave lattice for every CMYK channel

- Status: accepted
- Date: 2026-12-15
- Amends: ADR-090
- Related: ADR-085, ADR-089, ADR-093

## Context

ADR-090 gave cyan every second nominal band (`8 mm` at the `4 mm` default)
because its low continuous-row mean sat near the single-band pen floor.
Necessity masking now prevents points from printing where a channel has no
mixing contribution, so that earlier floor concern no longer requires a
different lattice for cyan.

The operator observed the resulting yellow dominance and requested another
color-reproduction attempt toward more equitable ink distribution. Evaluating
against the adjusted source image showed that the two-band cyan lattice capped
rendered cyan near `8%` while the source's warm image still required substantial
yellow. Moving cyan to every fixed nominal band allowed the renderer to carry
more cyan and supported a more balanced separation.

## Decision

- Use the same fixed nominal-band lattice for C, M, Y, and K in `waves_color`.
  At the default `4 mm` paper pitch, every channel uses every `4 mm` band.
- Preserve strictly fixed baselines, constant clearance-bounded envelopes,
  global shared-carrier phase, and the `0.06` channel-necessity floor.
  Necessity masking suppresses unnecessary points but never moves or deletes a
  lattice slot.
- Retune the Golden Sunset 152% preset to `FidelityDensityGain 82%`,
  `WaveDepthIntensity 112%`, ink gamma `0.95`, and C/M/Y/K weights
  `100/100/95/90%`. Keep GCR `100%`, ink limit `3.2`, and white threshold
  `0.98`.

## Consequences

- Rendered cyan increases from about `0.078` to `0.136` mean coverage while
  yellow decreases from about `0.589` to `0.514`; magenta and black also
  become closer in mean coverage.
- Color reproduction against the adjusted source improves at 2, 3, 6, and
  12 pixel blur for channel correlation, global correlation, and RGB MAE.
- More cyan rows and marks increase pen cycles, file size, and physical ink
  demand. Workspaces that previously depended on sparse cyan now draw more
  cyan, so the added load must be observed on paper.
- The operator stated on 2026-12-15 that they do not plan to test physical
  four-pen overlay, drying, or felt-tip spread. Those effects remain
  unverified, but testing is waived/deferred and the residual physical risk is
  accepted rather than treated as a blocking acceptance item.

## Verification

- Wave regressions require fixed `4 mm` baseline gaps for every channel and
  verify between-baseline detail phase with the denser cyan lattice.
- Debug and Release suites pass `366/366`; Release build has zero warnings and
  errors.
- Golden Sunset 512 px source reproduction changes from
  `0.673/0.762/0.144` to `0.700/0.770/0.139` at 2 px,
  `0.815/0.865/0.102` to `0.840/0.884/0.092` at 3 px,
  `0.918/0.927/0.076` to `0.926/0.946/0.061` at 6 px, and
  `0.933/0.937/0.069` to `0.937/0.957/0.052` at 12 px
  (channel/global correlation and RGB MAE).
- The regenerated four-program export has `1,924` marks / `445,346` points,
  passing manifest/registration audits, shared `X0 Y0 A0`, zero later A
  words, and maximum ink K `177.024`, C `176.989`, M `176.948`, Y
  `176.875 mm` inside `177.8 mm`.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`
- Workspace preset documentation and the categorized change note.
