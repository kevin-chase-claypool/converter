# ADR-075: Port luminance sharpening and k-only neutral cleanup natively

- Status: accepted
- Date: 2026-12-14
- Related: ADR-053, ADR-065, ADR-074

## Context

Converter V1 applies an optional luminance unsharp mask before tone depth and
CMYK separation, then can move dark, locally neutral C/M/Y overlap into the
black plate after separation. The Converter V2 native image pipeline omitted
both operations, so those recipes could not be reproduced without falling
back to Python.

The new filters must preserve the established Python output closely enough for
exact native screening, while remaining bounded, cancellable, and optional.

## Decision

Port both filters into `ConverterV2.NativePlanning` and expose them through the
typed CMYK workspace.

### Luminance sharpening

- Run after auto-levels and before scene-depth recording, saturation,
  contrast, brightness, and separation, matching the Python pipeline order.
- Quantize clipped Rec. 709-style luminance to 8-bit, blur it with Pillow's
  three-pass fixed-point box approximation of a Gaussian, compute the unsharp
  detail, and add the same signed delta to all three RGB channels before
  clamping. This sharpens structure without independently shifting hue.
- The workspace checkbox defaults off. Stored defaults are `70 %` amount and
  `1.5 mm` radius; when enabled, valid ranges are `10..200 %` and
  `0.2..5.0 mm`. Convert final on-paper millimetres to prepared pixels with
  `mmPerPixel`.

### K-only neutral-shadow cleanup

- Run after native separation and channel weights so luminance preservation is
  evaluated from the actual plates that would be plotted.
- Composite the tones with the active nominal or measured transmittances,
  compute equivalent black coverage from rendered luminance and black
  transmittance, and smooth darkness, source chroma, and common C/M/Y
  coverage over half the configured pen width.
- Apply a soft gate that begins at the configured shadow threshold over a
  10-point transition, fades out for increasing chroma around the color
  tolerance, requires common C/M/Y overlap, and smooths the combined mask over
  half the pen radius.
- Scale C/M/Y by `1 - mask` and add `k + equivalentBlack * mask` to K, clipped
  to `0..1`. Saturated darks and light neutrals remain on their original
  plates.
- Defaults are off, `70 %` shadow start, `12 %` color tolerance, and a radius
  equal to half the configured CMYK pen width. Enabled bounds are `40..95 %`
  and `2..30 %`; the radius is derived from the editable pen width.

Both filters are part of `CmykWorkspaceImageSettings` and
`CmykImagePreparationOptions`, so preset, bounded preview, and exact export
use one mapping. Old presets without the new fields load the off defaults.

## Consequences

- Operators can reproduce Converter V1 sharpening and k-only shadow recipes
  with native output and typed controls.
- Preview and export share the same preparation order and radius conversion.
- Pillow's fixed-point blur approximation is intentionally mirrored rather
  than replaced with a different Gaussian kernel; C# tone arrays remain
  comparable with the Python oracle at `5e-5`.
- Both operations are optional and default off, preserving existing output for
  recipes that do not enable them.

## Verification

Tests compare the complete C/M/Y/K tone arrays and scene depth against Python
`prepare_image_tones` with sharpening enabled and separately with k-only
cleanup enabled, each within `5e-5`; verify each changes tones relative to the
disabled path; validate workspace ranges, pen-radius mapping, and preset
round-trip. Debug and Release builds pass with zero warnings or errors; the
complete .NET suite passes `317/317`. Interactive WPF inspection verified
disabled-by-default fields and live preview changes for both filters.
