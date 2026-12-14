# ADR-053: Use composite-aware CMYK separation natively

- Status: accepted
- Date: 2026-12-13
- Related: ADR-035, ADR-052

## Context

Native CMYK set auditing and publication are available, but the channel tones
still come from Python. A naive complement conversion does not account for the
actual process-ink transmittances, so it cannot reproduce source colors or
provide a trustworthy input to native screening.

## Decision

Add `CmykColorSeparator` as the first native CMYK image-processing layer. It
ports the Python composite-aware coordinate descent over normalized RGB:

- nominal or overridden C/M/Y/K transmittances;
- GCR seed;
- target-luminance gamma;
- per-channel weights;
- total-ink limiting;
- bounded, cancellable pixel iteration.

The native test path compares full per-channel output arrays against
`converter_core.cmyk.separate_cmyk_composite` and verifies forward composite
reproduction.

Image resampling, auto levels, sharpening, k-only shadows, scene-depth/paper
masks, and screen marks remain separate milestones.

## Consequences

- Future native screens share one color-separation implementation rather than
  copying formulas per screen style.
- Python remains the fallback for complete CMYK image preparation and
  screening.
- The core math can be tested densely on RGB arrays without involving files,
  G-code, registration, or motion.
- The iterative solve is bounded but CPU-heavy at production resolutions;
  benchmark work remains before selecting it for large images.

## Verification

Native channel arrays match the Python oracle within `2e-5` for default,
fidelity, shaped-weight/gamma, ink-limit, and iteration variants. Composite
reproduction, gamma, weights, ink limit, input validation, and cancellation are
covered. The complete .NET suite passes `177/177`.
