---
id: WSW-20261214-019
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planning
  - cmyk
  - image-preparation
  - preview
  - tests
tags:
  - converter-v2
  - cmyk
  - icc
  - color-management
  - display-p3
  - wic
  - matrix-profile
  - tests
related:
  - ADR-053
  - ADR-073
  - ADR-076
---

# Apply embedded ICC profiles in native CMYK preparation

## Summary

Native Converter V2 CMYK preparation now converts embedded RGB ICC profiles
to sRGB before tone preparation and screening, matching the legacy converter's
automatic color-management behavior. Common matrix/TRC profiles use a bounded
native path; other RGB profiles fall back to WIC, and the preview status
reports when conversion occurred.

## Reason

The legacy converter color-manages Display P3 and other tagged RGB photos
with LittleCMS. Native V2 ignored the profile, changing source RGB and the
resulting C/M/Y/K plates for tagged images. WIC alone was insufficient for
parity because its wide-gamut transform gamut-maps near-boundary colors
differently from LittleCMS.

## Implementation

- Decode raster pixels with WIC color management disabled and preserve the
  embedded profile for one explicit conversion.
- Limit conversion to opaque RGB images, matching the legacy Python branch.
  Alpha-bearing RGB images keep raw channels for the existing paper-white
  composite, and non-RGB modes remain unmanaged.
- Parse bounded RGB/XYZ matrix/TRC ICC profiles with validated tag ranges,
  D50 colorants, `curv` gamma/table curves, and ICC `para` curve types 0-4.
  Transform linear source RGB through D50 PCS into the standard sRGB matrix
  and transfer curve, avoiding WIC's gamut mapping for profiles such as
  Display P3.
- Fall back to WIC `ColorConvertedBitmap` with an `Rgba64` sRGB destination
  for other valid RGB profiles, then quantize once to prepared 8-bit pixels.
- Preserve raw RGB when the profile is invalid, and expose
  `CmykPreparedImage.EmbeddedIccProfileConverted` to show
  `embedded ICC to sRGB` in the CMYK preview status.
- Keep the conversion automatic: no preset field, schema change, or extra
  operator control was added because the source image owns the profile.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `322/322` passed in both configurations.
- Display P3-style parametric, gamma (`curv`), and sampled table (`curv`)
  profiles match Python `ImageCms` output within `2/255` across four colors,
  including a shift check proving the profile changed pixels.
- Malformed embedded profile bytes fall back to raw RGB.
- A tagged RGBA image keeps raw channels and composites over white, matching
  the Python legacy branch.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- An initial synthetic Display P3 fixture replaced colorant XYZ tags without
  preserving the profile's D50 white point. Both engines could parse it, but
  it was not a valid matrix profile; the fixture now uses the complete,
  D50-consistent Display P3 colorant sum and chromaticities.
- Accepting WIC's default `Bgra32` transform was rejected after it differed
  from LittleCMS by up to 19 levels on saturated Display P3/Adobe RGB colors
  and by up to 21 levels even with `Rgba64` output. The difference came from
  WIC's gamut mapping, not just bit depth.
- Limiting native support to WIC or accepting a loose tolerance was rejected
  for common matrix/TRC profiles. The direct RGB/XYZ path matches LittleCMS
  within one level on random Display P3, Adobe RGB, and table-curve samples,
  so it provides the intended parity while retaining WIC for arbitrary
  profiles.

## Risks and follow-up

- Non-matrix RGB profiles (for example LUT-based camera profiles) use the WIC
  fallback and may still differ numerically from LittleCMS near gamut
  boundaries. Exact parity for arbitrary profile classes is not claimed.
- The native planning project now references WPF/WIC. It remains
  Windows-targeted and introduces no package dependency, but a future
  cross-platform port would need to isolate this image-color seam.
- Physical four-pen overlay validation after one `G65 P113` registration
  remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykColorManagement.cs`: raw WIC decode,
  sRGB matrix/TRC path, WIC `Rgba64` fallback, and cancellation-safe pixel
  copying.
- `v2/src/ConverterV2.NativePlanning/CmykIccMatrixProfile.cs`: bounded ICC
  tag and colorant parser plus D50 sRGB matrix conversion.
- `v2/src/ConverterV2.NativePlanning/CmykIccToneCurve.cs`: bounded `curv`
  gamma/table and `para` tone-curve parsing and evaluation.
- `v2/src/ConverterV2.NativePlanning/ConverterV2.NativePlanning.csproj`: WPF
  framework reference for WIC.
- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`: conversion
  integration before orientation/resampling and conversion status.
- `v2/src/ConverterV2.Host/Services/CmykWorkspacePreviewService.cs`: status
  suffix when an embedded profile converted.
- `v2/tests/ConverterV2.Tests/CmykImagePreparationTests.cs`: parametric,
  gamma, table-curve, invalid-profile, and alpha-branch parity tests.
- `docs/decisions/ADR-076-native-cmyk-icc-color-management.md`.
