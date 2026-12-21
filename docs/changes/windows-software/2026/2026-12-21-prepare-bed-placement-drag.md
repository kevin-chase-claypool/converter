---
id: WSW-20261221-004
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/Services/PrepareArtworkSceneBuilder.cs
  - v2/src/ConverterV2.Host/ViewModels/ConvertSettingsViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/tests/ConverterV2.Tests/PrepareArtworkSceneBuilderTests.cs
  - v2/tests/ConverterV2.Tests/ConvertSettingsViewModelTests.cs
tags:
  - converter-v2
  - prepare
  - placement
  - drag
  - bed-guides
  - clipping
  - preview
related:
  - ADR-102
  - ADR-101
  - WSW-20261221-002
---

# Place artwork interactively in Converter V2 Prepare

## Summary

Convert's Prepare viewport is now a bed-placement surface. The gray bed and
green drawing circles remain fixed at the bed origin while black source artwork
is laid out with the active fit/scale and artwork offsets. Left-drag moves the
artwork, Shift-drag pans, and the wheel zooms. The artwork remains unclipped in
Prepare; pressing Preview runs the authoritative planner and cuts away
everything outside its drawable envelope.

## Reason

The operator expected to position the image within the physical bed before
previewing, with Preview showing the clipped result. Prepare previously centered
the raw source on its own bounds, so the guides followed the content, and every
left-drag panned the camera. The typed profile already had offsets that
affected planning, but there was no direct placement interaction.

## Implementation

- `PrepareArtworkSceneBuilder` maps upright black source geometry from its
  bounds center into bed millimetres. Fill bed uses the longer source side and
  a diameter of `2 * planningRadius * 0.98`; Fit inside uses the farthest
  source vertex with `planningRadius * 0.98`; Manual uses the configured scale.
- Planning radius matches the converter envelope: minimum of bed-stock radius
  and gantry reach, minus the loaded compensation profile reserve and half the
  pen width. The compensation reserve is cached for interactive dragging.
- The source scene receives `Artwork.OffsetXmm/Ymm` and is not clipped. Guides
  are centered on `(0,0)` rather than artwork bounds. Overflow can therefore be
  positioned outside the green drawable circle.
- In single-artwork Prepare, left-drag converts screen pixels to viewport world
  millimetres and calls `MoveArtworkBy`. That method updates both offset fields
  atomically, validates the full typed profile, raises one profile-change
  event, and rebuilds the source scene without resetting camera pan/zoom.
  Shift-left-drag keeps the original pan gesture; wheel zoom is unchanged.
- `MainViewModel` now publishes validated settings-profile changes. Returning
  from Preview to Prepare restores the same placed scene. Pressing Preview
  still sends the updated profile through the normal native/Python-routed
  planner, so clipping, fill, stroke handling, compensation, and final motion
  remain owned by the planner.
- The viewport help text now documents artwork drag, Shift-drag pan, wheel zoom,
  Preview clipping, and hidden pen-up travel.

## Verification

- `PrepareArtworkSceneBuilderTests` verifies Fill-bed span from the computed
  planning radius, fixed zero guide center, black-on-white artwork, unclipped
  offset placement, and 2x Manual scaling.
- `ConvertSettingsViewModelTests` verifies one drag update changes both offset
  fields, the typed profile, and fingerprint.
- Targeted placement/settings tests passed **8/8**.
- `dotnet test ConverterV2.slnx --no-restore -c Debug`: **443/443 passed**.
- Release build: **0 warnings, 0 errors**. Release suite: **443/443 passed**.
- Interactive Debug placement with `plotropolis-1908.svg` showed the fixed bed
  and drawing circles in Prepare. Dragging right/up updated artwork offsets to
  `X 63.30217 mm` and `Y 35.167872 mm` and changed the fingerprint. Preview
  from that placement clipped overflow and reduced the planned geometry from
  **2,192 to 1,844 contours**, with Preview ready, black artwork, white paper,
  and no travel routes.

## Struggles and rejected approaches

- Clipping the artwork in Prepare was rejected because the operator needs to
  see and move overflow before deciding where it should land.
- Replanning G-code on every mouse-move was rejected: it would be expensive,
  create a saved-job lifecycle during dragging, and mix placement with final
  motion planning. Prepare updates lightweight placed source geometry; Preview
  remains authoritative.
- Leaving left-drag as camera pan was rejected. Modified Shift-left-drag keeps
  panning available without taking the direct manipulation gesture away from
  artwork placement.
- Centering guides on artwork bounds was rejected. The physical bed does not
  move when the artwork does.

## Risks and follow-up

- Prepare is a source-placement view: generated fill contours, stroke
  expansion, compensation subdivision, and exact clipping appear only after
  Preview/Plan. Drag placement uses the circular bed envelope.
- Letter paper and three-hole keepout composition remain Preview-authoritative.
  Prepare does not yet draw the paper/punch frame or automatically recompute
  paper-fit offsets while dragging.
- A moved artifact can increase pen-up travel even while clipping away ink
  outside the draw area; motion efficiency must be judged from Preview/Plan
  statistics rather than contour count alone.

## Files

- `v2/src/ConverterV2.Host/Services/PrepareArtworkSceneBuilder.cs`: bed-space
  auto-fit, offsets, fixed guide origin, and planning-radius calculation.
- `v2/src/ConverterV2.Host/ViewModels/ConvertSettingsViewModel.cs`: atomic
  drag-to-offset updates.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: settings-change event.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs` and `MainWindow.xaml`: placed
  Prepare scene, drag/pan routing, and instructions.
- `v2/tests/ConverterV2.Tests/PrepareArtworkSceneBuilderTests.cs` and
  `ConvertSettingsViewModelTests.cs`: placement regressions.
- `v2/README.md`, `software/README.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and `ADR-102`: current behavior
  and decision.
