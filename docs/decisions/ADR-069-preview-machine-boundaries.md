# ADR-069: Show physical bed and draw-area boundaries in preview

- Status: accepted
- Date: 2026-12-14
- Related: ADR-012, ADR-019, ADR-020, ADR-038
- Refined by: ADR-101 (Convert paper presentation and playback frame)
- Refines: ADR-012 preview-circle values only

## Context

Converter V2's shared OpenGL viewport showed artwork, CMYK page/screen geometry,
and playback motion, but it did not show how that geometry related to the
physical rotating bed or the intended drawing disc. The legacy Python preview
drew separate bed and reach circles so an operator could judge placement and
overflow before saving G-code.

The project owner specified the current preview boundaries as an 18.1-inch bed
diameter and a 14.5-inch draw-area diameter. These viewport guides must remain
distinct from the planner's stock/reach settings: the machine profile can use a
smaller conservative planning envelope, and the preview must not silently turn
visual guides into motion authority.

## Decision

Render two machine-reference circles in the shared viewport:

- `PreviewMachineGeometry` owns the operator-specified diameters:
  - bed boundary `18.1 in` = `459.74 mm`, radius `229.87 mm`;
  - draw-area boundary `14.5 in` = `368.3 mm`, radius `184.15 mm`.
- Each circle is a closed 240-segment path. The bed guide is gray-blue and the
  inner draw-area guide is green, matching the on-screen legend.
- Guides are renderer overlay geometry. They are included in the OpenGL VBO
  and draw ranges but are excluded from each scene's artwork path/vertex
  statistics.
- Source SVG and CMYK page scenes center the circles on their content-frame
  center, matching the legacy preview convention. Planned-motion playback
  centers them on machine origin `(0, 0)`.
- `GpuScene.Bounds` remains the artwork/content bounds. `ViewBounds` expands
  those bounds to include the full bed circle, and viewport reset uses
  `ViewBounds` so both boundaries are visible initially. Pan and zoom still
  change only the projection uniform.
- The viewport displays a persistent legend with both inch and millimetre
  diameters while the 3D/OpenGL viewport is active.

The guides are informational only. They do not change planner reach,
compensation reserves, saved G-code, machine limits, or P100 registration
ownership.

## Consequences

- Operators can see whether artwork, page frames, CMYK registration crosses,
  and playback paths sit inside the drawable and physical-bed circles.
- Initial views zoom out to the bed diameter when artwork is smaller, matching
  the legacy preview behavior.
- A visual draw-area overflow is a warning signal, not a substitute for the
  converter's reach guard or the controller's soft-limit preflight.
- The values are viewport constants for the current machine. Changing the
  physical bed or intended drawing disc must update `PreviewMachineGeometry`,
  its tests, and the legend together.

## Verification

The test suite verifies exact inch-to-millimetre conversions, two closed guide
circles centered on the supplied frame, unchanged artwork path statistics, and
expanded view bounds. Existing scene tests confirm source scenes center on
artwork bounds, CMYK scenes center on page center, and playback centers on
machine origin. Debug and Release builds pass with zero warnings or errors;
the complete .NET suite passes `297/297`.

Interactive WPF inspection confirmed the gray 18.1-inch outer circle, green
14.5-inch inner circle, and legend in the running OpenGL viewport. The runtime
render probe passed on AMD Radeon 880M / OpenGL 4.6 with a complete framebuffer
and `NoError`.
