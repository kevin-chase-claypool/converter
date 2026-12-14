# ADR-051: Add native rendered-tone sine-gradient fill

- Status: accepted
- Date: 2026-12-13
- Related: ADR-037, ADR-040, ADR-050

## Context

The native planner covered every non-tone shape fill but still routed
`sine_gradient` to Python whenever tone came from rendered SVG pixels or an
image. That pattern is distinct from a shape hatch: local darkness controls
both wave amplitude and phase, and joining rows incorrectly can draw across
blank paper.

## Decision

Add a native image-tone path with four boundaries:

1. `ConverterV2.Svg.SvgToneSurfaceReader` renders SVG through the existing
   `Svg`/System.Drawing stack or loads a supported raster, then stores bounded
   Rec. 709 darkness samples in a domain `ToneSurface`.
2. `ConverterV2.NativePlanning.ToneSineGradientGenerator` evaluates amplitude,
   phase, the `0.04` ink floor, antiphase rows, and blank-safe serpentine joins.
3. `ArtworkPlacement` maps rendered source coordinates through the same scale,
   flip, centering, and offset transform as vector contours.
4. `GeometryPostProcessor` adds native tone contours before the shared contour
   ordering, reach validation, motion-event, G-code, readback, and playback
   pipeline.

The native capability requires an explicit `tone` fill source. `Auto` and
`shapes` continue to mean shape containment, so capability routing never guesses
whether a file should be interpreted as vector regions or rendered pixels.

Rendered surfaces cap at 2400 pixels in either dimension. Generation caps at
100,000 rows, 2,000,000 samples, and 250,000 contours. Cancellation is checked
before and after rendering, during extraction, by row and sample in generation,
and by the downstream motion stages.

## Consequences

- Rendered-tone `sine_gradient` no longer requires Python for supported SVG and
  raster inputs.
- The Windows SVG adapter now owns the rasterizer; planning remains independent
  of System.Drawing through `ToneSurface`.
- Shape-source `sine_gradient`, other image-tone patterns, stipple/halftone/TSP,
  CMYK, and advanced multi-level tone remain Python fallback.
- Successful native tone jobs use the same safety and playback contracts as
  every other native fill rather than a separate output path.
- Physical paper still has to judge amplitude, ink floor, and row joins.

## Verification

Tests cover SVG gradient rendering, raster luminance and transparency, local
amplitude response, ink-floor stopping, blank-band pen lifts, connected rows,
capability routing, full SVG and PNG planner jobs, cancellation, and G-code
creation. The complete .NET suite passes `164/164`.
