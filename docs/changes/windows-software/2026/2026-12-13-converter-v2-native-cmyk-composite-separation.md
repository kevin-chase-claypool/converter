---
id: WSW-20261213-026
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - cmyk
  - color-separation
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - transmittance
  - gcr
  - gamma
  - ink-limit
related:
  - ADR-035
  - ADR-052
  - ADR-053
---

# Add native Converter V2 CMYK composite separation

## Summary

Converter V2 now performs the composite-aware RGB-to-CMYK separation used by
CMYK Photo natively. It produces C/M/Y/K coverage arrays by inverting the same
multiply-ink model used for preview and separation, with configurable GCR,
weights, gamma, transmittances, ink limit, and iteration count.

## Reason

The native CMYK release gate accepted final channel programs, but channel tones
still came from Python. A naive complement conversion cannot reproduce the
process inks, so it is not a safe foundation for native screening.

## Implementation

- Added normalized in-memory `CmykRgbImage` and `CmykToneSet` contracts.
- Added nominal C/M/Y/K transmittances matching the existing process inks.
- Ported the multiply-ink composite and per-pixel log-density coordinate
  descent.
- Added GCR seed removal, target-luminance gamma, per-channel weights, and
  total-area coverage limiting.
- Added RGB recomposition for fidelity tests.
- Validated dimensions, sample count, finite values, custom transmittances, and
  weights.
- Added cancellation every 4096 pixels.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `177/177` passed.
- Native channel arrays match Python `separate_cmyk_composite` within `2e-5`
  across default, fidelity, shaped, gamma, weight, ink-limit, and iteration
  variants.
- In-gamut white, neutral, skin, and shadow patches recomposite within `0.03`
  mean RGB error.
- Gamma, channel weights, total ink, input validation, and cancellation are
  covered.
- The existing Python composite-separation fidelity suite passes `10/10`.

## Struggles and rejected approaches

- Comparing against naive complements was rejected; it loses ink transmittance
  and produces the washed separation already rejected by the Python workflow.
- Applying weights before the iterative solve was rejected because it changes
  the inverse composite rather than scaling final plate coverage.
- A fixed 1e-6 parity tolerance was too strict for independent float32 NumPy
  and scalar C# evaluation order; `2e-5` is below screen thresholds and preserves
  a meaningful oracle check.

## Risks and follow-up

- Image-file loading, EXIF/ICC handling, aspect fit, resampling, auto levels,
  saturation/contrast/brightness, sharpening, k-only shadows, depth/paper
  masks, and all screen styles remain Python behavior.
- Production-resolution separation needs benchmark and memory evidence.
- Physical CMYK color and registration validation remains pending.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykColorSeparation.cs`: RGB/CMYK
  contracts, composite, and separator.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/CmykColorSeparationTests.cs`: Python oracle,
  fidelity, controls, limits, and cancellation.
- `docs/decisions/ADR-053-native-cmyk-composite-separation.md`: decision.
- `docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`: current contract.
- Architecture, workflow, roadmap, software, and V2 status documents.
