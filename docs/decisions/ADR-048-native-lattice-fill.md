# ADR-048: Add bounded native lattice fill families

- Status: accepted
- Date: 2026-12-13
- Related: ADR-040, ADR-046, ADR-047

## Context

Native fill covered scanline line families and uniform Wave rows, but five
lattice patterns still required Python. They share exact region clipping and
segment chaining, while differing in their local mark or edge layout.

## Decision

Add `LatticeFillGenerator` for:

- hex-packed dots;
- hex-packed circle outlines;
- shared-edge diamond lattice;
- shared-edge hexagonal lattice;
- shared-edge triangular lattice.

Dedicated pattern sizes override fill spacing. For circles, diamonds, hexagons,
and triangles, zero override uses `6 * fill spacing`; dots use dot spacing or
fill spacing.

The generator uses one shared `RegionClipper` for even-odd segment/polyline
intersection and graph segment chaining. Shared lattice edges are deduplicated
before clipping.

## Consequences

- Five additional fill families are native.
- All use the existing rotated-frame, hole, reach, compensation, G-code, and
  playback contracts.
- Limits are 250,000 marks and 250,000 output contours.
- Concentric, gyroid, terrain, tone-driven, and CMYK fills remain Python
  fallback.

## Verification

Focused tests cover all five patterns inside a rotated square, dedicated-size
activation, hole clipping through the shared clipper, native planner routing,
and Python parity scenarios.
