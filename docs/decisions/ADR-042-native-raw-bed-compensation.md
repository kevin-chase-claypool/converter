# ADR-042: Apply raw bed compensation after native theta selection

- Status: accepted; row-lock capability boundary superseded by ADR-043
- Date: 2026-12-13
- Related: ADR-009, ADR-036, ADR-037, ADR-041

## Context

Converter V2 could plan supported fixed-bed and rotating motion natively, but
the production default selects a measured residual bed-compensation profile.
That profile previously forced every such plan through Python even when the SVG,
geometry, fill, and theta strategy were otherwise native.

Compensation must not become a second theta planner or modify P100. It is a
host-side machine-XY correction applied after registration and angle selection.

## Decision

Add `BedCompensationProfile` and apply it to every emitted travel and draw
endpoint after nominal fixed/rTheta/tangent planning.

The native implementation:

- validates `theta-bed-compensation-v2`;
- reproduces the Python canonical profile fingerprint;
- rotates measured corrections into the bed frame before angular interpolation;
- uses a weighted local-affine spatial interpolation;
- reserves the profile maximum in the reach guard;
- rechecks final compensated points against the ink envelope;
- adds compensation-driven subdivision within the existing tolerance and
  `600`-step cap;
- records the profile identity in native motion and G-code.

Theta selection continues to use uncompensated geometry. This first milestone
kept row-locked Wave projection on Python fallback; ADR-043 adds that projection
as a separate native compensation map.

## Consequences

- The production dense-v3 profile can be used by supported native fixed and
  rotating jobs.
- Profile changes, coverage violations, and correction-bound violations are
  visible before release.
- Compensated paths may contain more moves because compensation and polar bow
  both participate in subdivision.
- Saved-G-code playback uses compensated machine X/Y. The reconstructed nominal
  bed point is not presented as an exact inverse of the correction field.
- No controller, firmware, registration, or machine-limit contract changes.

## Verification

Focused tests verify fingerprint/numeric parity, fixed and rotating mapping,
profile-identity output, compensation diagnostics, and strict saved-G-code
motion checks. Python parity includes fixed and rotating compensated scenarios.
