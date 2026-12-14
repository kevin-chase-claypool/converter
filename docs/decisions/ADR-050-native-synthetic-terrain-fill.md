# ADR-050: Add deterministic synthetic terrain fill

- Status: accepted
- Date: 2026-12-13
- Related: ADR-046, ADR-049

## Context

Terrain was the last non-tone shape fill still using Python. Shape-source
terrain does not need a raster image; it uses a deterministic synthetic height
field and contour extraction.

## Decision

Add `TerrainFillGenerator` with:

- three octaves of seeded gradient noise;
- terrain size as hill width, or `8 * Fill spacing`;
- sampling finer than contour pitch and hill width;
- a calibrated level interval of `0.55 * pitch / hill size`, capped at 96;
- canonical marching-squares crossing rules and saddle handling;
- exact segment stitching;
- even-odd region clipping and contour chaining;
- a maximum 262,144-cell grid.

Fill spacing remains required and defines requested contour pitch. Terrain size
alone does not enable fill. Image-tone terrain remains Python fallback.

## Consequences

- All current non-tone shape-fill patterns are native.
- Contours remain deterministic for the same bounds, settings, and seed.
- Dense level stacks and saddle cells are bounded.
- Tone-driven terrain synthesis still requires a native raster source.

## Verification

Tests cover determinism, clipping, terrain-size activation semantics, native
planner routing, and a Python parity scenario.
