# ADR-040: Start native fill with bounded even-odd hatch generation

- Status: accepted
- Date: 2026-12-13
- Related: ADR-037, ADR-039

## Context

The native outline planner now prepares closed and open contour geometry but
still routes every non-zero fill spacing to Python. The first native fill
implementation must avoid approximating tone screening, pattern-specific
algorithms, or fill outside closed regions.

## Decision

Add `HatchFillGenerator` after contour joining/routing and before ordering.

Initial native fill supports:

- `linear` and `crosshatch` patterns;
- SVG shape/auto fill source;
- one shade level;
- closed regions;
- even-odd scanline containment, including nested holes;
- configurable angle and spacing;
- no keep-down bridges.

The generator rotates closed polygons into the fill frame, intersects one
scanline with all edges, sorts crossings, pairs intervals by even-odd rule,
rotates each interval back, and appends a two-point open contour.

Crosshatch performs a second pass at angle plus 90 degrees.

Native density is bounded by:

- minimum `0.02 mm` spacing;
- `100,000` scanlines;
- `250,000` generated hatch segments.

Exceeding a bound is an explicit native capability rejection so the hybrid
backend can use Python rather than producing an unsafe or unbounded plan.

## Consequences

- Basic closed-region fill is now Python-free.
- Holes work by even-odd crossing count without requiring contour orientation.
- Non-zero winding rules, image-tone fill, stipple/halftone/pattern families,
  multi-level shading, keep-down bridges, and Wave/CMYK fill remain Python
  capabilities.
- Fill contours participate in the same reach validation, ordering, G-code, and
  preview as outlines.

## Verification

Tests cover linear clipping, crosshatch passes, nested-hole exclusion, spacing
and pattern rejection, closed-region requirement, native fill statistics, a
Python parity fill scenario, and the complete .NET suite.
