---
id: WSW-20261214-008
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - native-planner
  - cmyk
  - preview
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - screen-tuning
  - opengl-preview
  - physical-validation-pending
related:
  - ADR-016
  - ADR-020
  - ADR-055
  - ADR-057
  - ADR-058
  - ADR-059
  - ADR-060
  - ADR-061
  - ADR-063
  - ADR-064
  - WSW-20261214-007
---

# Add native CMYK screen tuning and four-ink preview

## Summary

The Converter V2 **CMYK** stage now exposes the native screen-specific tuning
controls and renders a live, bounded four-ink vector preview in the shared
OpenGL viewport. Operators can toggle each ink, compare against the source
raster, and see changes before running a full four-program export.

## Reason

The initial desktop workspace exposed only core page and screen controls and
reused production defaults for Wave, dot, overdraw, crosshatch, field-cell,
and tolerance settings. Showing only the source image also hid screen angles,
registration-cross placement, and density changes until export completed.
These gaps kept the desktop tuning workflow dependent on the Python tuner and
made physical overlay preparation harder to review.

## Implementation

- Added `CmykWorkspaceSettings` as the shared typed request payload for export
  and preview. It carries crosshatch levels, dot/Wave scale, solid dots,
  overdraw, maximum marks, path tolerance, field cell cap, and all production
  Wave parameters.
- Expanded `CmykWorkspaceExportService` option construction so every exposed
  field reaches the fixed-angle or shared rotating-A native generator.
- Added `CmykScreenAngles` to centralize ordinary fixed, production-Wave, and
  shared rotating-A default screen and bed angles.
- Added `CmykScreenPreviewGenerator`, which calls the native `ScreenChannel`
  implementation and appends the shared corner registration geometry. Preview
  screening therefore reuses export code at the prepared image's resolution.
- Added `CmykWorkspacePreviewService` to cap interactive work at 256 pixels,
  5,000 screen marks per ink, and a `0.75 mm` minimum spacing, build a
  page-space `GpuScene`, and honor per-ink visibility. Exact spacing and
  configured resolution remain authoritative for export.
- Updated the WPF host to debounce and cancel stale preview work, switch
  between the source raster and screened GPU scene, update ink visibility
  without replanning, and preserve the selected stage's scene when navigating.
- Added context-specific advanced controls in the workspace: only controls
  used by the selected screen style are shown; Wave exposes amplitude and path
  tolerance, and fidelity density is limited to the fidelity Wave style.
- Hid viewport overlay chips while the screened preview is displayed so the
  page corners and all registration crosses remain unobstructed.
- Updated the visible migration catalog to distinguish the completed screen
  tuning/live preview from still-pending image preparation, separation, and
  per-ink controls.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `287/287` passed in both configurations.
- One initial final Release run hit a transient loopback-socket teardown
  `IOException` in the unrelated `GrblHalProbeTests`; no sender/probe code
  changed, and an immediate full Release rerun passed `287/287`.
- Workspace tests cover advanced control mapping, context gates, preview
  resolution/mark caps, colored scene construction, per-ink filtering,
  cancellation, the spacing floor, production Wave angles, fixed and shared
  export option propagation, and exact preview/native screen geometry parity.
- Interactive WPF inspection used `001-leaf-1.png`: four colored ink paths and
  all four registration crosses rendered, cyan visibility and source/screened
  switching updated immediately, Wave and halftone exposed different
  applicable controls, changing Wave amplitude changed preview marks, and an
  invalid value returned to the source image with the validation message.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- The first preview draft duplicated native screen options in a separate
  preview record. It was replaced with the same
  `CmykFixedAngleGCodeOptions` mapper used by fixed-angle export, leaving only
  the deliberate preview caps as differences.
- The first WPF layout left the workflow and preview-status chips over the
  top-left and bottom-right registration crosses. Both overlays are now hidden
  while the screened preview is displayed; the status remains in the sidebar.
- Reusing the source image as a stand-in for screened geometry and creating a
  preview-only approximation were rejected. Both would hide generator defects
  or let preview and export diverge.

## Risks and follow-up

- The live preview deliberately reduces resolution and mark count for
  responsiveness. It is non-authoritative and does not simulate saved G-code,
  pen offsets, bed rotation, or compensation.
- Screens configured below `0.75 mm` spacing remain exportable but show a
  clear live-preview limitation instead of a vector scene.
- Advanced image preparation/separation, per-ink tuning, and per-stage export
  progress/cancellation remain open roadmap work.
- Workspace tuning values are typed but remain session state; saving and
  round-tripping them through a persisted settings profile is still open.
- Physical four-pen overlay after one `G65 P113` registration is still
  required; no paper result is claimed.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs`: shared default,
  production-Wave, and fixed/shared angle resolution.
- `v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs`: bounded
  native screen geometry and registration-cross composition.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs` and
  `CmykSharedAGCodeGenerator.cs`: reuse the centralized angle resolver.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: typed
  workspace settings and complete native option propagation.
- `v2/src/ConverterV2.Host/Services/CmykWorkspacePreviewService.cs`: preview
  preparation, caps, scene construction, and ink filtering.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: advanced
  state, validation, context gates, preview mode, and visibility flags.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: context-specific
  controls, debounced/cancellable GPU preview, source switching, and overlay
  visibility.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: visible capability
  status.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`: mapping, preview,
  parity, export, visibility, and cancellation coverage.
- `docs/decisions/ADR-064-native-cmyk-screen-tuning-preview.md`: decision.
- Workflow, CMYK screen, fixed/shared-A, test-plan, roadmap, software, V2,
  documentation-map, and engineering-log updates.
