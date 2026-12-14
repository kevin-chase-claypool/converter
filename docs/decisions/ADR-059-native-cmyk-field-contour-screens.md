# ADR-059: Add native CMYK gyroid and tonal-contour screens

- Status: accepted
- Date: 2026-12-14
- Related: ADR-054, ADR-056, ADR-058

## Context

Gyroid and contours both derive level sets from a scalar field on the prepared
page. They require the same grid bounds, canonical marching-squares edges,
shared-edge interpolation, length-ordered density thinning, and exact segment
stitching. Implementing them separately would duplicate subtle topology and
tie-breaking behavior.

## Decision

Add `CmykFieldContourScreen` for `gyroid` and `contours`:

- gyroid maps tone into a sinusoidal field and disables blur;
- contours use tone directly and apply quarter-spacing box blur;
- tone gradient above the shading module's `0.04` cell floor calibrates the
  level interval;
- level count is clamped to 6..256;
- marching squares uses the existing canonical edge order and saddle rule;
- multi-level output is thinned longest-first at half-spacing separation;
- segments stitch into continuous page-space marks;
- grid size is bounded by a caller-configurable cell cap.

Both styles are routed by the fixed-angle CMYK G-code generator.

## Consequences

- Two topology-sensitive CMYK styles now share a tested native implementation.
- The shading `0.04` calibration floor is deliberately distinct from the
  screen's `0.06` ink floor.
- Stipple, TSP, and Wave screens remain Python behavior.
- Large-grid performance and physical line-density fidelity still need
  production benchmarks/paper evidence.

## Verification

Native gyroid and contour marks match Python `screen_channel` point-for-point at
seven-decimal precision. Flat/white fields, cancellation, and fixed-angle
routing are covered. The complete .NET suite passes `219/219`.
