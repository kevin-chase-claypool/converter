---
id: WSW-20261215-003
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - waves-color
  - preview
  - tests
tags:
  - converter-v2
  - cmyk
  - sine
  - color-reproduction
  - contrast
  - channel-mask
  - ink-floor
  - tests
related:
  - ADR-079
  - ADR-089
  - ADR-090
  - WSW-20261215-002
---

# Gate fixed sine rows by channel necessity

## Summary

Color-matched CMYK sine rows now emit only where their own separated ink is
needed for subtractive mixing. Rows stay on the fixed ADR-089 lattices with
the same envelopes and global phase, but they no longer print through clean
regions that do not need that channel.

## Reason

Operator review approved the strict stationary rows but noted that every
sinusoid was still drawn across the full non-white image even when a color did
not contribute to the local mix. This created unnecessary overprint, reduced
contrast, and made clean color regions noisier than the separated target.

## Implementation

- Use the existing Converter V1 `0.06` ink floor as a per-channel necessity
  threshold.
- During the existing baseline/offset tone probes, track the maximum raw
  channel tone across the baseline and both `0.32 * rowSpacing` probes.
- Suppress points whose maximum channel tone is below `0.06`, or that are
  outside the non-white artwork. This can split a row into segments.
- Keep mean/detail normalization, frequency integration, and phase integration
  on the full geometry row. Visibility affects emission only; it cannot alter
  row baseline, envelope, phase, or history.

## Verification

- Release and Debug suites pass `360/360`; Release build reports zero warnings
  and zero errors.
- New regressions cover complete omission below the ink floor and blank-region
  row splitting with unchanged baselines.
- Golden Sunset Manual `160%`, `4 mm`, `512 px`: rendered coverage
  `0.075 / 0.520 / 0.578 / 0.382` against target
  `0.129 / 0.508 / 0.586 / 0.358`; channel/global correlation and MAE are
  `0.621/0.744/0.151` at 2 px, `0.784/0.860/0.105` at 3 px,
  `0.899/0.926/0.077` at 6 px, and `0.916/0.939/0.066` at 12 px.
- The fresh export publishes four audited programs (`1,499` marks / `416,098`
  points), passes the manifest and configured-reach guard, and keeps maximum
  ink radii K `177.028`, C `176.974`, M `176.943`, Y `176.875 mm` inside
  `177.8 mm`.
- WPF/OpenGL probe passes `64/64` samples, complete framebuffer, `NoError`.

## Struggles and rejected approaches

- Lowering or removing the ink floor was rejected because it reintroduces
  visible marks from channels the local mix does not need.
- Reworking phase or amplitude per visible segment was rejected because it
  would violate the strict stationary geometry.
- Re-enabling tone-dependent row gating was rejected; only segment visibility
  changes, while row membership stays fixed.

## Risks and follow-up

- Segmenting rows increases pen lifts and turnaround count, though unnecessary
  path length decreases.
- Physical four-pen overlay validation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`
