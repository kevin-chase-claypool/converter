---
id: WSW-20261214-025
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - preview
  - artwork-placement
  - tests
tags:
  - converter-v2
  - cmyk
  - artwork-placement
  - scale
  - screen-spacing
  - drawable-area
  - clipping
  - tests
related:
  - ADR-069
  - ADR-077
  - ADR-078
  - ADR-079
  - ADR-081
---

# Clip scaled artwork inside the drawable area and keep pitch paper-space

## Summary

Manually scaled CMYK artwork now continues beyond its original PNG/page box,
overflows the rectangular page, and clips at the safe planning circle inside
the green 14.5-inch drawable boundary. Subtractive preview renders the white
paper as the same drawable disc. **Screen pitch (paper mm)** no longer grows
when artwork is scaled.

## Reason

The operator scaled the photo up and found it stopped at the page square
instead of filling the drawable circle. The sine pitch also grew with artwork
scale, making enlarged sinusoids far too widely spaced.

## Implementation

- Add shared `PlotterMachineGeometry` constants in Domain and make preview
  guides reuse them.
- Add a clip-radius input to `CmykArtworkPlacement` and remove the untrimmed
  identity fast path so even unscaled geometry is bounded.
- Add `CmykPlanningEnvelope` and resolve the known legacy 360 mm production
  profile to the documented 368 mm profile with a `184.15 mm` reach for the
  CMYK workspace. The default `1.141625 mm` compensation reserve and
  `0.475 mm` Tombow pen radius put the shared preview/export artwork clip at
  `182.533 mm`, just inside the visual drawable guide.
- Check final mapped centerline plus pen radius against the machine reach after
  compensation, instead of incorrectly comparing the compensated result to the
  already-reserved planning radius.
- Render the subtractive preview paper as a 240-segment disc of the same
  diameter.
- Divide configured screen spacing by effective artwork scale before native
  screening so placement scaling restores the exact configured paper pitch.
  Rename the UI field to **Screen pitch (paper mm)** and update the Manual
  scale hint.

## Verification

- Placement tests cover planning-circle intersection, outside-circle point
  removal, and existing registration invariance.
- Preview scene tests verify the paper disc's maximum radius and vertices at
  the 14.5-inch boundary.
- A paper-pitch test confirms 200% Manual scale roughly doubles row count at
  constant 6 mm spacing instead of doubling spacing to 12 mm.
- A full-bleed 200% regression verifies overflow beyond all four source image
  edges, clipping at the planning circle, and successful publication of all
  four G-code programs with the 184.15 mm reach and 368 mm compensation
  profile.
- Complete Debug and Release suites pass `348/348`.
- The actual Golden Sunset recipe was loaded in Release at Manual 200% with
  `5 mm` paper pitch. The live preview increased from 242 to 482 rows, filled
  the drawable disc without a PNG-box edge, and published four programs
  (`482` marks, `233,600` points). The furthest emitted ink envelope was
  `183.448 mm` on Black, inside the `184.150 mm` reach.
- Python motion analysis with the configured `184.15 mm` reach and `0.95 mm`
  pen reports zero problems, zero bed rotation on drawing moves, and zero
  commanded bow for all four Golden Sunset programs. The runtime WPF/OpenGL
  render probe passed on AMD Radeon 880M / OpenGL 4.6 with framebuffer
  complete and `NoError`.

## Struggles and rejected approaches

- Expanding the page rectangle was rejected because the drawable area is a
  circle and square corners would violate the boundary.
- Leaving pitch in source coordinates was rejected because the operator needs
  spacing to remain meaningful when scaling the image.
- Reusing the pre-compensation planning radius as the post-compensation guard
  was rejected because a valid sub-reserve correction could be falsely
  rejected. The generator now checks final centerline plus pen radius against
  the actual machine reach.

## Risks and follow-up

- Artwork can now visibly extend outside the configured page rectangle onto the
  drawable disc; registration crosses remain at their page-relative positions.
- The default workspace clip sits `1.617 mm` inside the visual 14.5-inch guide
  for the Tombow pen because the maximum compensation correction and half the
  pen width remain reserved. The final compensated ink envelope stays within
  the `184.15 mm` reach.
- Standalone `tools/check_gcode_motion.py --strict` still constructs the
  Python `Settings` legacy `180 mm` reach and therefore rejects a valid native
  V2 `184.15 mm` export unless the analyzer is called with that configured
  reach. Add an explicit CLI reach/pen option or V2 identity resolution before
  using that command as the primary V2 verification wrapper.
- Physical four-pen overlay validation remains open.

## Files

- `v2/src/ConverterV2.Domain/Primitives/PlotterMachineGeometry.cs`: shared
  machine guide/drawable constants.
- `v2/src/ConverterV2.NativePlanning/CmykPlanningEnvelope.cs`: shared
  reach/planning-radius calculation.
- `v2/src/ConverterV2.NativePlanning/CmykArtworkPlacement.cs`: circle clipping.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs` and
  `CmykSharedAGCodeGenerator.cs`: planning radius propagation and final
  pen-envelope reach validation.
- `v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs`: clip
  radius propagation.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: paper-space
  screen spacing mapping, production profile resolution, and shared clip
  radius.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: passes the production profile
  into CMYK preview generation.
- `v2/src/ConverterV2.Host/Services/CmykWorkspacePreviewService.cs`: drawable
  paper disc.
- `MainWindow.xaml` and `CmykWorkspaceViewModel.cs`: field label/hint.
- `CmykWorkspaceTests.cs`: circle clip, paper disc, scale-pitch, and 200%
  four-program export regressions.
- `docs/architecture/CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md` and
  `CONVERTER_V2_CMYK_SHARED_A_GCODE.md`: post-compensation reach check.
