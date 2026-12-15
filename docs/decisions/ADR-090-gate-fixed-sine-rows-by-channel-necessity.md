# ADR-090: Gate fixed CMYK sine row segments by channel necessity

- Status: accepted
- Date: 2026-12-15
- Amended by: ADR-094
- Amends: ADR-089
- Related: ADR-079, ADR-082, ADR-084, ADR-086, ADR-087, ADR-088

## Context

The strictly fixed per-channel lattices in ADR-089 removed row displacement
and phase drift, and operator review approved the resulting geometry.
However, every row was still drawn across the entire non-white artwork even
where its separated C/M/Y/K channel contributed little or nothing to
subtractive mixing. For example, cyan was printed across warm skin and other
regions whose cyan separation was near zero. Those forced segments added
unnecessary overprint and reduced contrast.

## Decision

- Keep ADR-089's fixed row positions, fixed per-channel lattices, constant
  clearance-bounded envelopes, and global mask-independent phase integration.
- Apply the existing Converter V1 `0.06` ink floor to each channel's raw
  separated tone. Sample the baseline and both `0.32 * rowSpacing` band
  probes; emit a point only when at least one of those channel samples is at
  or above the floor and the point is inside the non-white artwork.
- Channel necessity may create gaps or split a mark into segments. It may not
  move a baseline, alter an envelope, reset phase, change frequency history,
  or re-enable tone-driven row membership.
- Compute row mean, detail normalization, frequency, and phase from the full
  geometry row independent of channel emission visibility. The 6% threshold
  is a final point-visibility decision only.

## Consequences

- Each plate now stops where that ink is unnecessary for mixing, preserving
  bare paper in clean primary/secondary regions and increasing apparent
  contrast.
- Rows remain on their fixed lattice and constant envelope; they simply have
  selective segments instead of drawing through unrelated colors.
- More segments create additional pen lifts and turnarounds, but the exported
  point count decreases because unnecessary geometry is removed.
- Physical four-pen overlay validation remains open.

## Verification

- Debug and Release suites pass `360/360`; Release build has zero warnings and
  zero errors.
- New regressions verify that an entire channel below the 6% floor produces no
  artwork marks, and that a blanked channel region splits rows into separate
  segments without moving any baseline.
- Golden Sunset at Manual `160%`, `4 mm`, and `512 px` renders effective
  C/M/Y/K coverage `0.075 / 0.520 / 0.578 / 0.382` against target
  `0.129 / 0.508 / 0.586 / 0.358`. Channel/global RGB correlation and MAE are
  `0.621/0.744/0.151` at 2 px, `0.784/0.860/0.105` at 3 px,
  `0.899/0.926/0.077` at 6 px, and `0.916/0.939/0.066` at 12 px blur.
  Compared with full-row emission, 6 px global correlation improves
  `.900 -> .926` and MAE improves `.102 -> .077`.
- The fresh export publishes four audited programs with `1,499` marks and
  `416,098` points. Manifest passes with zero errors; Python
  configured-reach checks at `0.95 mm` pen and `177.8 mm` reach report zero
  problems, with maximum ink radii K `177.028`, C `176.974`, M `176.943`, and
  Y `176.875 mm`.
- The WPF/OpenGL probe reports `64/64` samples, complete framebuffer, and
  `NoError`.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`:
  channel-necessity visibility at the 6% floor.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs` and
  `CmykWorkspaceTests.cs`: below-floor omission, selective segmentation, and
  workspace compatibility.
- Current-state converter architecture, READMEs, roadmap, change index, and
  engineering log.
