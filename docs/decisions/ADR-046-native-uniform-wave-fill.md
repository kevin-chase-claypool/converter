# ADR-046: Add bounded native uniform Wave rows

- Status: accepted
- Date: 2026-12-13
- Related: ADR-040, ADR-043, ADR-044

## Context

Native fill supported linear and crosshatch scanlines, but uniform Wave artwork
still fell back to Python even when its source geometry was a supported closed
SVG region. The row-lock compensation projection was ready, but no native Wave
row generator could consume it.

## Decision

Add `WaveFillGenerator` for the `waves` pattern with shape/auto source and one
shade level.

The first native slice:

- uses `wave_size_mm` as an override, otherwise fill spacing;
- emits alternating-phase sinusoids with wavelength `2 * pitch`;
- uses crest amplitude `0.42 * pitch`;
- samples 24 points per wavelength;
- clips every row to even-odd closed polygons, including holes;
- chains inside runs into continuous Wave contours;
- enforces row, sample, and contour caps;
- participates in the existing ordering, compensation, reach, G-code, and
  playback paths.

Tone-driven `sine_gradient`, CMYK Wave styles, and other advanced screens remain
Python fallback.

## Consequences

- Uniform Wave rows can be combined with native row-locked compensation.
- Wave-size override can enable fill even when fallback spacing is zero.
- Wave geometry stays inside closed artwork rather than merely within its
  bounding box.
- Advanced tone/density/fixed-baseline CMYK Wave algorithms remain separate.

## Verification

Tests cover clipping to a square, nested-hole exclusion, Wave-size override,
native fill statistics, row-locked compensation integration, and Python parity.
