# ADR-092: Derive the CMYK white-paper mask from the final adjusted image

- Status: accepted
- Date: 2026-12-15
- Amended by: ADR-093
- Amends: ADR-053, ADR-075, ADR-076
- Related: ADR-090, ADR-091

## Context

`CmykImagePreparer` previously built `PaperMask` from source luminance before
auto levels, sharpening, saturation, contrast, and brightness. The operator
reported that the `#FFFFFF` rule appeared ineffective and specifically that
raising brightness did not suppress newly white pixels.

Because the screen consumes the final adjusted RGB for separation, pixels
made white by image controls were still classified as ink-bearing by the old
source-luminance mask. Brightness changes therefore could not update which
pixels were considered bare paper.

## Decision

- Compute the native CMYK paper mask from the final adjusted RGB luminance
  after auto levels, optional sharpening, saturation, contrast, and
  brightness—immediately before separation.
- Preserve the existing `0.995` white threshold: pixels at or above it are
  bare paper and suppress every channel-independent wave point.
- Keep scene-depth computation at its existing pre-ink-control point
  (`1 - luminance` after auto levels/sharpening, before saturation, contrast,
  and brightness). Only the paper mask moves.
- Preserve opacity/alpha compositing over white and the existing option to
  disable paper masking explicitly.

## Consequences

- Increasing brightness, contrast, or auto levels can now create bare-paper
  pixels, and Wave screening omits those pixels in all four ink channels.
- Pure source white remains masked, while ink decisions match the RGB that is
  actually separated and exported.
- The Python legacy `prepare_image_tones` paper-mask ordering is unchanged;
  this correction applies to the native Converter V2 preparation path.
- The mask is still independent of geometry placement, registration crosses,
  and channel-necessity logic. Other screen families remain on their existing
  tone and ink-floor paths.

## Verification

- Debug and Release suites pass `362/362`; Release build has zero warnings and
  zero errors.
- A new regression uses RGB `(253,253,253)`:
  - at brightness `100%`, luminance is below `0.995` and the paper mask is 0;
  - at brightness `200%`, adjusted luminance exceeds `0.995` and the mask is 1
    for every pixel.
- Prepared-tone/Python parity with neutral tone controls remains unchanged
  because the final mask equals the source mask when no controls alter RGB.
- The rebuilt Release workspace preview was checked interactively at
  brightness 100%, 150%, and 200%; white cutouts visibly expanded as pixels
  crossed the white-paper threshold.
- Golden Sunset 152% re-export and checks are recorded in the accompanying
  change note.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykImagePreparation.cs`
- `v2/tests/ConverterV2.Tests/CmykImagePreparationTests.cs`
- Current-state preparation docs and the categorized change note.
