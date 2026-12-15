---
id: WSW-20261215-010
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - image-sampling
  - preview
  - fixed-angle-gcode
  - tests
tags:
  - converter-v2
  - cmyk
  - image-orientation
  - y-up
  - preview
  - fixed-angle
  - registration
  - tests
related:
  - ADR-095
  - WSW-20261214-020
  - WSW-20261215-009
---

# Align native CMYK image rows with the registered Y-up page frame

## Summary

Native CMYK image screens now map source top rows to positive page Y and pass
that upright frame unchanged to preview and fixed-angle G-code export. All C,
M, Y, and K layers reconstruct to the same upright source quadrant after
undoing their parked bed turns.

## Reason

The operator reported that the yellow fam3 program looked both flipped and
upside down and asked whether the four plates were congruent. Recovering all
four fam3 files through their parked bed angles and compensation showed that
the channels overlay one another, but V2's native sampler treated bitmap row
zero as low Y while the registered machine frame uses +Y north/up. The preview
had hidden the mismatch with a render-time Y flip, so the photographed image
was vertically inverted in exported G-code even though the preview appeared
upright.

The four channels were not individually mirrored or rotated relative to one
another. The defect was a shared page-coordinate convention mismatch. The
operator directed that the existing `samples/gcode/fam3` files remain
untouched and chose to use them as already exported.

## Implementation

- Add `CmykImageSampling` as the single native page accessor for prepared tone,
depth, and paper-mask buffers.
- Keep prepared arrays in source top-to-bottom row order, while mapping
page-space +Y north/up to the corresponding source row. This changes the
sampling result, not image separation or tone-control math.
- Route rectilinear, line/crosshatch, halftone, field-contour, stipple/TSP, and
all Wave sampling through the shared helper.
- Define registration corners in the same Y-up frame so NW/NE lie on high Y and
SW/SE on low Y.
- Remove the preview-only `pageHeight - y` conversion so the OpenGL scene
consumes native screen coordinates directly.
- Update Python screen-oracle inputs by vertically flipping their reference
arrays into the Python oracle's row-at-low-Y convention; Python's screens and
fixtures are not changed.

## Verification

- New `Waves_color_programs_overlay_upright_in_the_paper_frame` creates an
asymmetric top-left source region, generates all four fixed-angle Wave
programs, parses emitted drawing coordinates, undoes each channel's parked
bed rotation, and requires every C/M/Y/K point-cloud center to remain in the
same upright upper-left page quadrant within `3 mm`. It also checks NW/NE and
SW/SE registration Y placement.
- Preview tests require the OpenGL scene to preserve native Y-up mark and
motion coordinates instead of flipping them back.
- `dotnet build .\ConverterV2.slnx --no-restore -c Release` completes with
zero warnings and zero errors.
- Release xUnit v3/MTP suite: `379/379` passed.
- The existing `samples/gcode/fam3` files were read only and were not
regenerated or modified.

## Struggles and rejected approaches

- Treating the report as a yellow-only noncongruence was rejected because
paper-frame recovery showed positive identity correlation for all pairs
(yellow/magenta `0.907`, yellow/black `0.854` at 8-pixel blur) and negative
180-degree correlation.
- Keeping the Y-down sampler and flipping only `MapPoint` was rejected because
placement offsets, registration names, preview, G-code drawing programs, and
low-level shared-A parity would then use conflicting page conventions.
- Updating Python parity baselines was rejected because Python's screen
implementation is still correct for its declared row-at-low-Y input; only the
test adapter that supplies top-down source buffers needs to flip them.

## Risks and follow-up

- Existing fam3 files remain the pre-fix exports. They are mutually congruent
after bed-angle recovery, but when viewed against the registered +Y north
frame they are vertically inverted relative to the source photo. They were
intentionally left unchanged at the operator's request.
- Newly generated CMYK sets from the corrected application use the upright
Y-up frame in both preview and export. Physical four-pen validation remains
waived/not planned by the operator.
- Long-standing duplicate sampling code was consolidated into
`CmykImageSampling`, lowering the chance of another screen-specific
orientation drift.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykImageSampling.cs`: shared Y-up page
  sampler.
- `v2/src/ConverterV2.NativePlanning/CmykWaveMath.cs`: delegates Wave tone and
  mask sampling to the shared helper.
- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.cs`,
  `CmykWaveColorScreen.cs`, `CmykFieldContourScreen.cs`,
  `CmykHalftoneScreen.cs`, `CmykLineRunsGenerator.cs`,
  `CmykStippleScreen.cs`: use the shared upright sampler and Y-up coverage
  mapping.
- `v2/src/ConverterV2.NativePlanning/CmykRegistrationGeometry.cs`: places
  named corners on the physical north/up Y edge.
- `v2/src/ConverterV2.Host/Services/CmykWorkspacePreviewService.cs`: passes
  native Y-up coordinates directly to OpenGL.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`: full
  exported-wave overlay and registration orientation regression.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`: preview coordinate
  preservation.
- Native screen tests: align Python oracle input buffers and the Wave band
  probe with the source top-to-bottom storage convention.
- `v2/README.md`, `software/README.md`, CMYK workflow/separation/fixed-angle
  architecture docs, roadmap, engineering log, and the superseded preview-only
  orientation note.
