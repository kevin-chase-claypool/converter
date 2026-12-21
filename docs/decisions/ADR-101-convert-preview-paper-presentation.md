# ADR-101: Present Convert preview as upright black ink on white paper

- Status: accepted
- Date: 2026-12-21
- Related: ADR-038, ADR-069, ADR-072
- Refines: ADR-069 playback frame for the single-artwork Convert preview

## Context

Converter V2's shared OpenGL renderer presented Convert source and generated
motion on a dark surface. Near-black SVG paths were promoted to cyan for
visibility, while playback assigned separate colors to completed and pending
draw and travel segments and added a red position cross. The operator judged
this unlike the physical result and specifically requested white paper, black
pen marks, and no visible pen-movement routes.

The source adapter preserves SVG's downward-Y authored coordinates. OpenGL is
Y-up, so rendering those values directly inverted the source. Generated
playback then drew raw machine X/Y rather than the planner's inverse-projected
bed/paper coordinates; rotating-bed jobs were therefore shown in the machine
frame instead of as the upright page image the converter will produce.

The viewport is shared with CMYK and sits inside a dark operator theme. The
request is about the single-pen Convert preview only, not the WPF theme or
CMYK's colored ink simulation.

## Decision

- `GpuScene` owns an optional background color. Existing CMYK scenes retain
  the dark default. `GpuSceneBuilder` and `MotionPlayback` explicitly create
  Convert scenes with a white background.
- Every source SVG path is rendered in black for Convert, regardless of its
  authored paint color, because the selected machine tool is one black pen.
- Source geometry maps `(x, svgY)` to `(x, pageHeight - svgY)` for the Y-up
  OpenGL viewport. The source image is therefore upright on the white paper
  surface.
- `MotionPlayback` retains travel events for timing and progress but emits
  only `Draw` geometry into the visual scene. All draw geometry is black.
  Pen-up travel paths and the former playback-head cross are not emitted.
- Playback endpoints use the inverse-projected bed points reconstructed by
  `GCodeMotionReader`, not raw machine X/Y. Rotating machine motion therefore
  appears as the upright nominal page/bed image while the numeric current
  X/Y/A readout remains the commanded machine position.
- The style and geometry rule applies only to Convert's OpenGL scene. WPF
  panels and controls remain dark. CMYK's background, ink colors, and
  optional pen-motion overlay contract are unchanged. No G-code, feed, dwell,
  registration, or machine-authority behavior changes.

## Consequences

- Loading an SVG and pressing Preview both show the same upright artwork
  orientation on white with black marks.
- Preview no longer exposes travel routing, completed/pending colors, or a
  moving cross. Progress, current command, current X/Y/A, Play/Pause, and
  Restart remain available for timing and validation.
- Dense black artwork can show gray pixels from subpixel line coverage and
  temporal accumulation; that is raster antialiasing of black ink on white,
  not a separate ink color.
- Playback is a visual representation of nominal reconstructed bed points.
  With bed compensation active, it does not become a compensated machine-X/Y
  trace; saved G-code and the numeric machine readout remain authoritative.

## Verification

- `GpuSceneBuilderTests` verifies a source line near SVG's top appears near the
  top of the upright paper, every Convert path is black, and the background is
  white.
- `GCodeMotionReaderTests` verifies playback uses inverse-projected bed points
  rather than rotated machine X/Y, emits one black draw path, emits no travel
  or playback-head path, and uses a white background.
- Interactive Debug inspection showed the 18.1-inch/draw guides on only the
  white OpenGL viewport inside the unchanged dark application theme. Both
  source and generated `plotropolis-1908.svg` appeared upright with black ink
  and no travel route or marker.
