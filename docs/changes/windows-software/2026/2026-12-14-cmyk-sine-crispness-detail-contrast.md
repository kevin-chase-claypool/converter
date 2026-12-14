---
id: WSW-20261214-027
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - waves-color
  - tests
tags:
  - converter-v2
  - cmyk
  - sine
  - crispness
  - detail-contrast
  - coverage-calibration
  - default-pitch
  - tests
related:
  - ADR-079
  - ADR-081
  - ADR-082
  - ADR-083
---

# Preserve local detail in calibrated CMYK sine screening

## Summary

The color-calibrated CMYK sine screen now applies mean-preserving local detail
contrast and calibrates coverage-floor gain on the pixels that survive final
placement clipping. The Tombow workspace default moves from `8 mm` to `6 mm`
paper pitch for significantly crisper faces, clothing, and background detail
while retaining the calibrated color response.

## Reason

The previous change produced strong overall color but was too soft in
operator inspection. Eyes, knit/plaid patterns, and background structures
blended into the wave lattice. The `8 mm` default minimized light-ink floor
coverage at the cost of fewer rows, and floor-gain estimation included parts
of the source image outside the manually enlarged planning circle.

## Implementation

- Expand each visible row's local channel variation around its sampled mean
  by `1.8x`, then normalize the adjusted samples back to the same target row
  mean.
- Compute coverage-floor compensation from a histogram of prepared non-white
  pixels mapped inside the final planning clip circle, using artwork scale and
  X/Y placement offsets.
- Set the default Tombow paper pitch to `6 mm`; expose the tradeoff through the
  existing pitch control (`5 mm` for more detail, `8 mm` for smoother color).
- Preserve whole-row gating and calibrated frequency/amplitude response.

## Verification

- Golden Sunset Manual 200% at `6 mm`: mean blurred RGB error is `0.064`
  versus `0.154` before ADR-082; detail correlation is `0.803` at 3-pixel
  low-pass versus `0.716` before this change.
- The same changes improve the `8 mm` option to about `0.053` RGB error and
  `0.777` 3-pixel detail correlation.
- Four audited programs publish at `896` marks / `352,450` points. Configured
  reach motion analysis reports zero problems; maximum ink radius is
  `183.448 mm` inside `184.150 mm`.
- Debug and Release suites pass `352/352`.

## Struggles and rejected approaches

- Relying only on an unsharp-mask filter was rejected: it changed local
  separation slightly but did not improve the measured small-scale screen
  detail correlation.
- Increasing detail contrast without renormalizing each row was rejected: it
  biased dark channels and reduced large-scale color accuracy.
- Simply returning to `5 mm` was rejected as the default because it added more
  low-tone floor ink and more points; `6 mm` provides most of the visible
  crispness improvement at lower color/processing cost.

## Risks and follow-up

- A `6 mm` crisp set uses more G-code points than `8 mm`; exports remain
  bounded and audited but take longer to plan and plot.
- Within-band contrast cannot recover detail finer than the row spacing.
  Operators can select `5 mm` or lower for extreme close-up material.
- Physical four-pen color/overlay validation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: local detail
  contrast, row-mean normalization, placement-aware coverage gain.
- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.cs`: placement options.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`: pass
  placement and clipping to the color screen.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: 6 mm default
  pitch.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`: local detail
  contrast regression.
