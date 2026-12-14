---
id: WSW-20261213-027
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
  - image-preparation
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - raster
  - exif
  - auto-levels
  - page-fit
related:
  - ADR-035
  - ADR-053
  - ADR-054
---

# Add native Converter V2 CMYK image preparation

## Summary

Converter V2 now prepares raster images natively for CMYK separation. It
decodes supported image files, honors EXIF orientation, composites transparency
over paper white, aspect-fits into the shared page frame, performs bounded
resampling, applies tonal controls, and produces scene-depth and paper masks.

## Reason

The native separator needed normalized RGB and page geometry, but those inputs
were still created by Python. Leaving image loading, levels, and masks behind
would make every native CMYK screen depend on a second runtime for its source
data.

## Implementation

- Added `CmykImagePreparer` and typed preparation options/results.
- Added direct bitmap cloning instead of a second Graphics redraw for exact-size
  images.
- Added explicit straight-alpha composition over RGB white.
- Added source-page aspect fit, millimetre offsets, rendered dimensions, and
  millimetres per prepared pixel.
- Added EXIF orientation values 1-8.
- Added bounded high-quality bicubic resampling through GDI+.
- Added percentile auto levels, saturation, the existing soft contrast curve,
  and shadow-weighted brightness.
- Added source-white paper masks and level-adjusted scene-depth values.
- Integrated native composite separation.
- Limited requested resolution to 4096 and prepared allocation to 16,777,216
  pixels.

## Verification

- Debug build zero warnings/errors.
- xUnit v3/MTP: `183/183` passed.
- Page fit records the expected 80 x 40 mm image, 10/30 mm offsets, and
  millimetres per pixel.
- Transparent corners composite white, set the paper mask, and create no ink.
- Auto levels expand a low-key gradient.
- Scene depth is unchanged by saturation, contrast, brightness, GCR, and gamma.
- An exact-size prepared image matches Python `prepare_image_tones` RGB, depth,
  geometry, and C/M/Y/K arrays.
- Focused Python preparation/depth/transparency tests pass `4/4`.
- Pre-cancelled preparation stops before input access.

## Struggles and rejected approaches

- The first implementation redrew even exact-size images through `Graphics`,
  which introduced unexpected alpha/color differences. Direct bitmap cloning
  plus explicit alpha compositing fixed exact-size parity.
- The first parity fixture was 4 x 3 while Python enforces an 8-pixel minimum,
  so Python resampled while the comparison used raw source pixels. The fixture
  now uses 8 x 8 to isolate preparation semantics without resampling.
- Ignoring the 8-pixel minimum or forcing arbitrary upscaling was rejected
  because both differ from the established Python output geometry.

## Risks and follow-up

- ICC profile conversion is not implemented and must not be claimed as parity.
- GDI+ resampling is high quality but not byte-identical to Pillow Lanczos at
  nonzero scale; exact-size RGB/geometry/tones are the current strict oracle.
- Sharpening, k-only neutral cleanup, screen marks, and per-channel G-code
  remain open.
- The 4096-pixel native cap is below the production tuner's current 10,000-pixel
  setting; benchmark memory/time before raising it.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`: decode, page fit,
  raster controls, masks, and preparation result.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/CmykImagePreparationTests.cs`: geometry,
  transparency, levels, depth, Python parity, and cancellation.
- `docs/decisions/ADR-054-native-cmyk-image-preparation.md`: decision.
- `docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`: current contract.
- Architecture, workflow, roadmap, software, and V2 status documents.
