# ADR-073: Make subtractive CMYK ink simulation the default preview

- Status: accepted
- Date: 2026-12-14
- Related: ADR-014, ADR-064, ADR-066, ADR-068

## Context

The Converter V2 CMYK workspace drew screened marks as opaque display-colour
line strips. That helps identify which marks belong to each plate, but it does
not show how translucent cyan, magenta, yellow, and black pens combine on white
paper. Converter V1 offered an ink-simulation multiply view and also drew red
pen-down motion lines by default, which can obscure the simulated print.

For CMYK, the finished subtractive overprint is the primary view the operator
needs. A marking/debug overlay is still useful, but should be optional and off
by default.

## Decision

Extend `GpuScene` paths with primitive and blend metadata. The OpenGL renderer
supports line strips, line lists, and triangle meshes with either source-alpha
or destination-multiply blending.

For the CMYK workspace:

- **Subtractive ink simulation is on by default.** The scene draws a white
  page rectangle, then C/M/Y/K layers in plot order as triangle ribbons whose
  width is the configured physical pen diameter. Each layer uses nominal
  process-ink transmittances (`#00aeef`, `#ec008c`, `#ffff00`, `#231f20`) and
  multiplies over the already-composited paper/ink colour. Visible layers mix
  where strokes overlap, so C+M reads blue, M+Y reads red, C+Y reads green,
  and all four combine toward dark neutral.
- Turning subtractive simulation off restores the opaque per-channel line
  display for inspecting individual screen geometry.
- **Red pen-motion lines are off by default.** The checkbox overlays visible
  screened pen-down draw segments in red after the ink layers. It is a
  page-space geometry aid, not bed-transformed machine playback or motion
  authority.
- The ink visibility toggles filter both simulated ink layers and the optional
  red motion overlay.
- Preview-only toggles remain outside the CMYK preset schema, which continues
  to persist the typed production recipe only.

## Consequences

- The default CMYK preview communicates the expected paper result rather than
  four unrelated bright plate colours.
- Changing the `0.95 mm` Tombow pen width immediately changes simulated stroke
  coverage because ribbon geometry is regenerated with the typed setting.
- Operators can still inspect plate colors and draw paths without changing
  export settings.
- Nominal ink transmittances are used until measured custom ink profiles are
  implemented; they are not a color-managed or physical calibration claim.

## Verification

Tests verify the `0.95 mm` CMYK default, subtractive-on and motion-off
defaults, physical ribbon width, white-paper triangle geometry, nominal
per-ink multiply colours, per-ink visibility filtering, and red line-list
overlay ordering. Interactive WPF inspection showed a white-paper subtractive
scene by default, no red overlay initially, and a red draw-path overlay only
after checking **Red pen-motion lines**. Debug and Release builds pass with
zero warnings or errors; the complete .NET suite passes `309/309`. The OpenGL
runtime render probe passed on AMD Radeon 880M / OpenGL 4.6.
