---
id: WSW-20261213-024
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - svg
  - fill
  - tone
tags:
  - converter-v2
  - python-to-csharp
  - sine-gradient
  - image-tone
  - raster
  - waveform
related:
  - ADR-037
  - ADR-040
  - ADR-050
  - ADR-051
---

# Add native Converter V2 rendered-tone sine gradient

## Summary

Converter V2 now generates `sine_gradient` natively from rendered SVG tone or
supported raster input. Local darkness controls wave amplitude and phase, rows
can form one serpentine, and blank bands still force a pen lift.

## Reason

Every non-tone shape fill was already native, but the plotter-art gradient still
routed to Python. Its behavior cannot be reproduced from shape containment:
the source is a rendered tone field, and a blank-paper connector would leave a
visible defect.

## Implementation

- Added `ToneSurface` as a domain-level bounded darkness field.
- Added `SvgToneSurfaceReader` for SVG and supported PNG/JPEG/BMP/GIF/TIFF
  input using Rec. 709 luminance and alpha.
- Added `ToneSineGradientGenerator` with 24 samples per wavelength,
  tone-driven amplitude and phase, a `0.04` ink floor, antiphase rows,
  blank-safe joining, and 100k-row / 2m-sample / 250k-contour caps.
- Added one artwork placement transform shared by vector outlines and rendered
  tone sampling.
- Routed generated tone contours through the existing geometry statistics,
  ordering, reach validation, motion events, G-code, readback, and playback.
- Required explicit `fill.source = tone`; shape-source `sine_gradient` remains
  Python fallback rather than guessing from a profile alone.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `164/164` passed.
- Python parity baseline remains current with twenty-six planner scenarios.
- SVG gradient pixels follow the expected dark-to-light Rec. 709 response.
- Raster luminance and transparent-pixel handling pass.
- Tone generation tests cover local amplitude, connected rows, blank-band
  breaks, ink-floor stopping, shape-source rejection, and the Wave-size
  override over a disabled/sub-minimum fallback spacing.
- Full native planner jobs pass for both `tone-sine-gradient.svg` and a
  generated PNG, with `TONE_SINE_GRADIENT` diagnostic and nonzero draw output.

## Struggles and rejected approaches

- In the initial renderer implementation, `SvgDocument.Draw(Graphics, SizeF)`
  produced a transparent surface for the gradient fixture. Rendering through
  the library's explicit raster-size overload and normalizing into a 32-bit
  surface produced correct pixels.
- The first artwork refactor applied scale twice while building contours; the
  existing compensated-motion Python envelope test caught the coordinate
  regression before documentation.
- Treating `auto` as native tone was rejected because shape-only SVG artwork
  must retain containment clipping. Native tone requires explicit `tone`.
- Reusing shape sine rows for image tone was rejected because it would ignore
  local phase, the ink floor, and blank-paper join safety.

## Risks and follow-up

- Shape-source `sine_gradient`, other image-tone patterns, CMYK, and
  multi-level tone remain Python fallback.
- The renderer is Windows-bound inside the existing `.NET 10 Windows` SVG
  adapter; planning consumes its platform-neutral `ToneSurface`.
- `Raster px/unit` still has the established per-SVG-user-unit meaning; changing
  it to per-paper-millimetre remains the separate roadmap item.
- The amplitude curve, ink floor, and row joins still need a physical plot.
- WPF/OpenGL runtime rendering was not changed by this milestone.

## Files

- `v2/src/ConverterV2.Domain/Scene/ToneSurface.cs`: bounded darkness samples.
- `v2/src/ConverterV2.Svg/SvgToneSurfaceReader.cs`: SVG/raster rendering.
- `v2/src/ConverterV2.NativePlanning/ToneSineGradientGenerator.cs`: wave math.
- `v2/src/ConverterV2.NativePlanning/HatchFillGenerator.cs`: native routing.
- `v2/src/ConverterV2.NativePlanning/GeometryPostProcessor.cs`: shared
  processing pipeline.
- `v2/src/ConverterV2.NativePlanning/NativePlannerBackend.cs`: capability,
  placement, raster input, and planner integration.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/ToneSineGradientGeneratorTests.cs`: wave tests.
- `v2/tests/ConverterV2.Tests/SvgToneSurfaceReaderTests.cs`: renderer tests.
- `v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs`: SVG/PNG planner
  integration and coordinate regression coverage.
- `v2/tests/ConverterV2.Tests/Fixtures/tone-sine-gradient.svg`: rendering
  fixture.
- `docs/decisions/ADR-051-native-rendered-tone-sine-gradient.md`: decision.
- `docs/architecture/CONVERTER_V2_FILL_HATCH.md`: current fill contract.
- `docs/architecture/CONVERTER_V2_NATIVE_CONVERT_SLICE.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`,
  `docs/architecture/CONVERTER_V2_MIGRATION_PARITY.md`, `software/README.md`,
  `v2/README.md`, and `docs/project/ROADMAP.md`: current status and limits.
