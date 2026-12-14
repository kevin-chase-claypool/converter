---
id: WSW-20261214-016
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - planning
  - cmyk
  - preview
  - opengl
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - pen-width
  - motion-defaults
  - cmyk
  - subtractive-preview
  - ink-simulation
  - opengl
  - tests
related:
  - ADR-014
  - ADR-036
  - ADR-063
  - ADR-068
  - ADR-072
  - ADR-073
---

# Set tool pen defaults and add subtractive CMYK preview

## Summary

Converter V2 now uses `0.95 mm` as its editable CMYK Tombow-pen default and
`0.15 mm` as its editable default for other tools. The production profile
starts at `1000/3000 mm/min` draw/travel rates. The CMYK GPU preview defaults
to subtractive multiply ink simulation over white paper, while an optional red
pen-motion overlay is off by default.

## Reason

The workspace inherited legacy parity values (`0.20 mm` and `700/3000
mm/min`) and displayed opaque channel colours. The current physical pen set
and desired production rates differ, and the operator needs to judge the
combined CMYK result without red motion lines obscuring it.

## Implementation

- Separated `CreateDefault` (legacy Python parity values) from
  `CreateProductionDefault` (`0.15 mm`, `1000 mm/min` draw and theta
  tangential speed, `3000 mm/min` travel).
- Added a validated editable pen-width field to the Convert tool. Valid edits
  rebuild the typed profile and fingerprint used by native planning or Python
  fallback.
- Changed the CMYK workspace default pen width from `0.8` to `0.95 mm` while
  keeping the field editable and preserving the production motion defaults.
- Extended GPU paths and the OpenGL renderer with line-strip, line-list,
  triangle, alpha, and multiply-blend support.
- Added physical-width mitered triangle ribbons for CMYK ink strokes. The
  subtractive scene draws white paper followed by C/M/Y/K layers using nominal
  process transmittances and destination-multiply blending.
- Made subtractive ink simulation the default CMYK view and retained the
  opaque channel view as an option.
- Added an optional red pen-motion line-list overlay for visible screened draw
  segments, defaulting to off.
- Kept preview toggles outside the persisted CMYK production preset schema.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `309/309` passed.
- Tests verify non-CMYK production defaults, editable typed pen-width
  propagation, CMYK's `0.95 mm` default, real Python-fallback header values,
  ink-ribbon physical width, paper/ink geometry, multiply colours, visibility
  filtering, and optional red motion ordering.
- Interactive WPF inspection showed `0.15 mm` and `1000/3000 mm/min` in
  Convert, `0.95 mm` in CMYK, subtractive simulation checked, and red motion
  lines unchecked. The preview showed a white page with mixed overprint
  colours; checking red motion added the red screened path overlay.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Changing the legacy parity default directly was rejected. Keeping the
  Python oracle at its recorded defaults and applying V2 operator defaults in
  `CreateProductionDefault` preserves measurable parity while giving the app
  the requested production behavior.
- Drawing the simulation as a CPU bitmap was rejected because it would lose
  the existing GPU pan/zoom and bed-guide integration. World-space ink ribbons
  retain those behaviors and scale with zoom.
- Keeping red motion lines on by default was rejected because they obscure the
  subtractive output; they remain available as an explicit diagnostic overlay.

## Risks and follow-up

- Nominal process transmittances are simulated, not measured pen profiles.
  Custom ink transmittance profiles remain roadmap work.
- The red motion overlay shows page-space screened draw segments, not final
  bed-rotated/compensated machine playback.
- Sharpening, k-only neutral cleanup, ICC color management, and physical
  four-pen overlay validation remain open.

## Files

- `v2/src/ConverterV2.Planning/PlannerSettingsProfiles.cs`: production versus
  parity defaults and typed pen-width update.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: editable Convert pen
  width and profile summary/fingerprint propagation.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: `0.95 mm`
  default and preview toggles.
- `v2/src/ConverterV2.Host/Services/CmykWorkspacePreviewService.cs`:
  subtractive paper/ink scene and optional red motion overlay.
- `v2/src/ConverterV2.Preview/Rendering/GpuScene.cs`,
  `OpenGlSceneRenderer.cs`, and `InkStrokeGeometry.cs`: primitives, blend
  modes, and physical-width triangle ribbons.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: editable pen field,
  preview checkboxes, and profile handoff.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs` and
  `PlannerSettingsProfileTests.cs`: defaults, profile, ribbon, simulation, and
  toggle coverage.
- `docs/decisions/ADR-072-tool-pen-defaults-and-production-motion-rates.md` and
  `ADR-073-subtractive-cmyk-preview-and-optional-motion.md`.
