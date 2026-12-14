# ADR-076: Apply embedded ICC profiles in native CMYK preparation

- Status: accepted
- Date: 2026-12-14
- Related: ADR-053, ADR-073, ADR-075

## Context

Converter V1 converts the embedded ICC profile of an opaque RGB raster image
to sRGB with LittleCMS before tone preparation, separation, and screening.
Converter V2's native preparation path decoded pixels without honoring that
profile, so the same P3 or Adobe RGB photograph could separate differently
from the legacy converter.

Windows Imaging Component (WIC) can perform embedded-profile conversion
without a new package, but its default wide-gamut transform applies gamut
mapping that differs from LittleCMS near sRGB boundaries. A valid Display P3
sample that Python renders near `(193, 83, 19)` becomes about
`(193, 83, 29)` through WIC. Simply accepting that difference would weaken
native/Python parity for photographs with saturated colors.

## Decision

Keep ICC conversion inside `ConverterV2.NativePlanning`, immediately after raw
decode and before EXIF orientation, resampling, tone adjustment, and
separation.

### Source selection

- Honor an embedded profile only for opaque RGB frames, matching the legacy
  `image.mode == "RGB"` branch in `_load_color_managed_image`.
- Alpha-bearing RGB images, palette images, grayscale images, and other
  non-RGB modes keep the legacy unmanaged path; alpha is composited over paper
  white later in preparation.
- Decode raw pixels with WIC color management disabled so conversion is
  applied exactly once.

### Matrix and tone-curve profiles

- Parse bounded RGB/XYZ ICC profiles directly: validate the header and tag
  ranges, read D50-adapted `rXYZ`/`gXYZ`/`bXYZ` colorants, and evaluate
  `curv` tables or gamma curves and ICC parametric curves (`para` types
  0-4).
- Convert linear source RGB through the profile colorants into D50 PCS, then
  through the standard sRGB D50 matrix and sRGB transfer curve. This mirrors
  the legacy LittleCMS path for matrix-shaper profiles and avoids WIC's
  wide-gamut gamut mapping.
- Cap the profile read at 16 MiB and table curves at 65,536 entries. Reject
  non-finite, out-of-range, or truncated tags and fall back rather than
  approximating invalid data.

### Fallback and status

- Use WIC `ColorConvertedBitmap` with an `Rgba64` sRGB destination for other
  valid RGB profiles (for example, profiles with unsupported tag types or
  very large tables). High precision output avoids WIC's low-bit destination
  quantization before the final 8-bit image.
- If both paths reject an embedded profile, preserve the raw RGB pixels, as
  the Python converter does on `PyCMSError`, `OSError`, or `ValueError`.
- Expose `CmykPreparedImage.EmbeddedIccProfileConverted` so the workspace
  preview status can report when conversion occurred; the value is derived
  from the image, not a saved setting or preset field.

## Consequences

- Common Display P3, Adobe RGB-style, and other RGB matrix/TRC photographs
  match Python LittleCMS within two 8-bit levels while remaining in the
  native, cancellable preparation pipeline.
- No LittleCMS binary or new NuGet dependency is introduced. The native
  planning project, already Windows-targeted, references WPF/WIC for profile
  extraction and the fallback transform.
- Profiles outside the bounded matrix/TRC parser are still supported through
  WIC, but their exact numerical output can differ from LittleCMS near gamut
  boundaries. This is documented as a remaining parity risk rather than
  claimed as exact parity.
- Preview and export share the same converted prepared image; conversion does
  not change settings, schema, or publication identity.

## Verification

- Tests compare native RGB output with Python `ImageCms` for valid
  Display P3-style profiles using `para`, gamma `curv`, and sampled `curv`
  tables; each fixture matches within `2/255`.
- Malformed embedded profile bytes fall back to raw RGB.
- An RGBA image with the same valid profile keeps raw channels and composites
  over white, matching the legacy branch.
- Debug and Release builds have zero warnings or errors; the complete .NET
  suite passes `322/322`; the WPF runtime render probe passes on the AMD
  Radeon 880M with a complete framebuffer and `NoError`.
