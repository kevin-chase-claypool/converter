# ADR-049: Add bounded native concentric and gyroid fill

- Status: accepted
- Date: 2026-12-13
- Related: ADR-046, ADR-047, ADR-048

## Context

After line, Wave, and lattice fill, `concentric` and `gyroid` were the remaining
non-tone, non-terrain shape fills. They require different geometry generation
than scanlines or static lattice edges.

## Decision

Add separate generators:

- `ConcentricFillGenerator` repeatedly insets each closed polygon by
  `concentric_spacing_mm` or fill spacing and stops on inversion, area growth,
  collapse, or leaving the even-odd region;
- `GyroidFillGenerator` evaluates an implicit sinusoidal cell field and clips
  its zero crossings to the region.

Concentric is capped at 500 rings per region. Gyroid is capped at 2,000,000
grid cells. Both share the 250,000-contour cap, even-odd boundary semantics,
compensation, reach, G-code, and playback paths.

## Consequences

- All non-tone, non-terrain shape-fill families in the current converter are
  native.
- Terrain and image-tone synthesis remain separate.
- Concentric uses the existing simple polygon-inset limitation for concave
  corners and depends on containment checks to stop unsafe rings.
- Gyroid remains an implicit approximation using cell-edge zero crossings, not
  a filled marching-squares mesh with interpolation across cell interiors.

## Verification

Tests cover concentric growth/containment, nested-hole shutdown, gyroid clipping,
dedicated-size activation, native planner routing, and Python parity scenarios.
