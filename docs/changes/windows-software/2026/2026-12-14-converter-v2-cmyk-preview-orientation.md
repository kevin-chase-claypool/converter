---
id: WSW-20261214-020
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: superseded
components:
  - converter-v2
  - wpf-host
  - cmyk
  - preview
  - tests
tags:
  - converter-v2
  - cmyk
  - preview
  - orientation
  - opengl
  - tests
related:
  - ADR-063
  - ADR-065
  - WSW-20261214-019
  - WSW-20261215-010
---

# Preserve CMYK photo orientation in the GPU preview

> Superseded by `WSW-20261215-010`: the render-only Y flip masked a
> Y inversion in the native sampler/export frame. Native CMYK screens now emit
> registered Y-up page coordinates directly and the preview passes them
> through unchanged.

## Summary

The native CMYK GPU preview now converts Y-down page coordinates into the
Y-up OpenGL scene. Screened waves, dots, lines, registration marks, and the
optional pen-motion overlay now appear in the same orientation as the source
photo instead of vertically flipped.

## Reason

Raster rows and paper/G-code coordinates use a top-origin, Y-down convention,
while the shared OpenGL viewport uses a Y-up orthographic projection. Passing
CMYK page points directly into the GPU scene therefore rendered the screened
photo upside down. The sparse initial rectilinear export did not make the
orientation error obvious; a dense Wave preview immediately exposed it.

## Implementation

- Keep the native screening and export coordinate contract unchanged.
- Convert each preview mark's Y from `pageHeight - y` before ribbon expansion,
  opaque line conversion, and motion-overlay emission.
- Apply the same conversion to registration geometry embedded in the channel
  marks so all preview layers share one orientation.
- Leave source-photo switching, WPF image rendering, G-code generation,
  registration, and bed compensation untouched.

## Verification

- Added `Preview_scene_flips_page_y_to_match_source_orientation`, which checks
  exact X preservation and `pageHeight - y` mapping for both an opaque screened
  path and the optional pen-motion overlay.
- Complete Debug and Release xUnit v3/MTP suites: `323/323` passed.
- Interactive WPF inspection with the dense sine/Wave preview confirmed the
  faces and background match the source photo's upright orientation.
- WPF runtime render probe passes on the AMD Radeon 880M with OpenGL 4.6, a
  complete framebuffer, and `NoError`.

## Struggles and rejected approaches

- Flipping the global OpenGL projection was rejected because SVG, playback,
  pan/zoom, and machine-reference overlays share that projection and its
  screen/world conversion. The defect belongs only to the CMYK page-space
  scene adapter.
- Flipping the source image for visual comparison was rejected because it
  would hide a real preview/export orientation mismatch.

## Risks and follow-up

- This changes display orientation only; saved G-code coordinates, machine
  frame, compensation, and physical registration are unchanged.
- Physical four-pen overlay validation after one `G65 P113` registration
  remains open.

## Files

- `v2/src/ConverterV2.Host/Services/CmykWorkspacePreviewService.cs`: flips
  page-space marks and motion coordinates into OpenGL world coordinates.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`: orientation regression
  for opaque paths and motion overlays.
