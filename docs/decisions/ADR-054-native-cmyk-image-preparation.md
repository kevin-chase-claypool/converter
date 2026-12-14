# ADR-054: Prepare CMYK raster images inside the native planner

- Status: accepted
- Date: 2026-12-13
- Related: ADR-035, ADR-053

## Context

Native CMYK composite separation needs normalized RGB plus page geometry,
source-white masking, and scene depth. Keeping that work in Python would leave
the first half of CMYK image processing outside the migration and make screen
parity depend on two runtimes.

## Decision

Add `CmykImagePreparer` with:

- common raster decoding through System.Drawing;
- EXIF orientation;
- direct bitmap cloning and explicit alpha-over-white compositing;
- aspect fit in page millimetres;
- bounded resampling;
- optional percentile auto levels;
- saturation, soft contrast, and brightness controls;
- scene-depth and source-white paper masks;
- native composite-aware separation.

Native preparation is limited to 4096 requested pixels and 16,777,216 prepared
pixels. It never upscales a source beyond its original pixel dimensions.

## Consequences

- Native screens can consume one prepared image contract in pixels and
  millimetres.
- Transparent images have deterministic paper behavior without relying on the
  Graphics SourceOver path.
- ICC conversion is not claimed; unsupported color-management semantics remain
  a documented gap.
- Sharpening, k-only neutral cleanup, and screen marks remain Python behavior.
- Large production images need benchmark evidence before raising the caps.

## Verification

Tests cover page fit, alpha over white, auto levels, scene-depth independence,
cancellation, and exact-size parity with Python `prepare_image_tones` for RGB,
depth, geometry, and all four tone arrays. The complete .NET suite passes
`183/183`.
