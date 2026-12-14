# ADR-058: Add deterministic native CMYK halftone screening

- Status: accepted
- Date: 2026-12-14
- Related: ADR-054, ADR-056, ADR-057

## Context

Halftone is the classic variable-radius dot screen in CMYK Photo. It is
deterministic, needs no random sampling, and can reuse prepared tone, page
geometry, fixed-angle G-code, registration, and publication.

## Decision

Add `CmykHalftoneScreen` with:

- square-lattice spacing and channel angle;
- max-mark pitch inflation rather than dropping dots;
- nearest-pixel tone sampling and `0.06` ink floor;
- radius `pitch/2 * sqrt(tone) * dotScale`, capped at half pitch;
- 8-step closed circles or 14-step two-turn solid spirals;
- deterministic one-to-three-pass overdraw;
- bounded sample count and cancellation.

The fixed-angle G-code generator exposes halftone alongside rectilinear, lines,
and crosshatch.

## Consequences

- Halftone channel marks now match Python and remain publishable/auditable.
- Solid-dot conversion preserves the existing polygon normalization and
  duplicated first-sample behavior so marker geometry stays comparable.
- Stipple, TSP, Wave, gyroid, and contour screens still use Python.
- Physical dot readability and overdraw density remain paper-validation tasks.

## Verification

Native hollow-circle, solid-spiral, and one/two-pass overdraw marks match Python
`screen_channel` point-for-point. Dot step counts, max-mark pitch inflation,
blank paper, cancellation, and fixed-angle routing are covered. The complete
.NET suite passes `211/211`.
