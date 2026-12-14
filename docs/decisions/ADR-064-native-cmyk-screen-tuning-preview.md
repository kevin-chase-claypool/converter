# ADR-064: Expose native CMYK screen tuning and a bounded four-ink preview

- Status: accepted
- Date: 2026-12-14
- Related: ADR-016, ADR-020, ADR-037, ADR-055, ADR-057, ADR-058, ADR-059,
  ADR-060, ADR-061, ADR-063

## Context

The first native CMYK desktop stage exposed the core page, screen, motion, and
publication controls but left every screen-specific setting hidden behind
production defaults. It also showed only the source raster, so an operator
could not judge ink angle, registration-cross placement, Wave shape, or dot
and hatch density before waiting for a full G-code export.

The native screen generators already accept all of those controls, and the
Python tuner has an interactive four-ink view. Reimplementing screening in the
WPF preview would create a second visual approximation that could disagree
with export. Conversely, a full-resolution screen of a large image can exceed
interactive latency and memory budgets.

## Decision

Use one typed `CmykWorkspaceSettings` value for desktop export and preview, and
render preview geometry with the same native screen implementations used by
export.

- Expose screen-specific controls only when they apply: crosshatch levels;
  dot or Wave amplitude scale, mark cap, solid halftone dots, and overdraw;
  field-contour cell cap; and Wave carrier, period, variation, depth, fidelity
  density, and path tolerance.
- Centralize fixed, shared-A, and production-Wave default angle resolution in
  `CmykScreenAngles` so the preview and both G-code generators cannot drift on
  ink angles.
- Generate preview marks through `CmykScreenPreviewGenerator` by calling the
  same per-channel screen path and registration-cross geometry as export. Do
  not add a separate preview-only screen algorithm.
- Expose the result through `CmykWorkspacePreviewService` as a `GpuScene` in
  the existing OpenGL viewport. Reuse the source image for comparison and let
  each CMYK ink be shown or hidden without regenerating screen geometry.
- Treat the preview as non-authoritative. Cap it at 256 pixels, 5,000 screen
  marks per ink, and a `0.75 mm` minimum screen spacing while keeping export
  at the operator's exact configured resolution, spacing, and mark cap.
  Report the bounded preview settings and any validation failure in the
  workspace.
- Debounce geometry regeneration, cancel stale background previews, and
  switch back to the source raster when the settings cannot produce a valid
  preview.
- Keep production Wave screens fixed-angle; selecting one forces the fixed
  parked-angle mode exactly as export does.
- Hide viewport chrome while a screened preview is displayed so all four
  registration crosses and page bounds remain visible. The workspace sidebar
  retains the preview status.

Advanced image preparation/separation, per-ink offsets, persisted workspace
preset round-trip, and export-stage progress/cancellation remain separate
work. The preview shows page-space screen marks and registration crosses; it
is not saved-G-code playback or a machine-motion simulation.

## Consequences

- Operators can tune native screen controls and compare all four inks before
  export without invoking the Python application.
- Preview/export geometry agrees when both use the same resolution and caps,
  and settings-map regressions are caught by tests.
- Low-spacing screens remain exportable but do not receive a live vector
  preview below the interactive spacing floor.
- The preview may omit fine detail removed by its lower resolution or mark
  cap. The export remains authoritative and must still pass the normal
  registration audit.
- Physical four-pen overlay validation and long-export progress remain
  pending.

## Verification

Debug and Release builds pass with zero warnings or errors, and the complete
.NET suite passes `287/287`. Focused tests cover control-to-settings mapping,
context-specific control visibility, four-ink scene and visibility behavior,
the preview spacing floor, cancellation, production Wave angles, fixed and
shared export option propagation, and point-for-point equality between the
preview and native `ScreenChannel` output at the same resolution.

The actual WPF window was exercised with the leaf fixture: all four colored ink
paths and all four registration crosses rendered, cyan visibility and source
comparison toggled without replanning, Wave and halftone showed their
applicable controls, Wave amplitude changed the preview, and invalid input
returned to the source image with a validation message. The runtime render
probe passed on AMD Radeon 880M / OpenGL 4.6 with a complete framebuffer and
`NoError`.
