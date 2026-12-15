---
id: WSW-20261215-005
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - image-preparation
  - paper-mask
  - tests
tags:
  - converter-v2
  - cmyk
  - white-mask
  - brightness
  - ffffff
  - color-reproduction
  - tests
related:
  - ADR-053
  - ADR-075
  - ADR-090
  - ADR-092
  - WSW-20261215-003
---

# Derive the CMYK white-paper mask after image adjustments

## Summary

Native Converter V2 now computes the Wave paper mask from the final adjusted
RGB image. Pixels that become `#FFFFFF` after brightness, contrast, auto
levels, or other preparation controls no longer receive Wave ink.

## Reason

The mask was built from source luminance before tone controls. Raising
brightness could push pixels above the white threshold, but the old mask kept
treating them as ink-bearing, so the `#FFFFFF` rule appeared not to work.

## Implementation

- Keep source luminance for auto-level analysis and the existing pre-ink
  scene-depth record.
- Move paper-mask allocation and thresholding to immediately after
  `ApplyBrightness`, using final adjusted RGB luminance and the existing
  `0.995` threshold.
- Feed the final mask to gradient-Wave and color-matched-Wave coverage and
  visibility rules. Other screen families keep their existing tone/ink-floor
  behavior.

## Verification

- Debug and Release suites pass `362/362`; Release build has zero warnings and
  zero errors.
- RGB `(253,253,253)` has mask 0 at brightness 100%, then mask 1 for every
  pixel at brightness 200% once adjusted luminance clears `0.995`.
- Existing neutral-control Python preparation parity tests still pass.
- Golden Sunset 152% pipeline was regenerated and revalidated; manifest and
  configured-reach checks pass.
- In the rebuilt Release app with the Golden Sunset 152% preset, interactive
  previews completed normally at brightness 100%, 150%, and 200%; the white
  cutouts visibly expanded as brightness rose. The preview mark count rose
  from 1,405 to 1,503 to 1,591 because newly blank paper splits rows into
  shorter marks rather than because additional ink remained.

## Struggles and rejected approaches

- Treating brightness as a post-mask display-only adjustment was rejected
  because the saved G-code did not match the visible white regions.
- Changing the Python legacy converter mask was rejected; the reported defect
  is in the native Converter V2 preparation path.

## Risks and follow-up

- Threshold-crossing is intentionally sensitive near near-white values; the
  existing `0.995` luminance threshold is retained for consistency.
- Physical overlay validation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`
- `v2/tests/ConverterV2.Tests/CmykImagePreparationTests.cs`
- Preparation architecture docs and READMEs.
