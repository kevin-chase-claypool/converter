# ADR-043: Project native bed compensation onto the Wave row frame

- Status: accepted
- Date: 2026-12-13
- Amended by: ADR-100
- Related: ADR-009, ADR-015, ADR-042

## Context

The raw residual bed field varies in both bed coordinates. Applying it directly
to a uniform Wave row lattice can change parallel-row pitch and violate the
screen geometry that the Wave guards were designed to preserve.

Python already resolves this by averaging the correction across the
perpendicular row coordinate at each along-row position. The projected field is
therefore one-dimensional in the Wave screen frame while retaining the common
translation behavior required by P100 registration.

## Decision

Add `RowLockedBedCompensation` as a native `IBedCompensationMap`.

For each selected bed angle, it:

- samples 129 positions across the profile diameter along the row direction;
- averages 33 measurements across the perpendicular direction;
- converts the resulting bed-frame displacement into the screen frame;
- subtracts that angle's mean over a deterministic 65 x 65 clipped disk;
- retains a zero common cross-ink translation;
- uses the same periodic angular interpolation, compensated feed planning,
  subdivision probes, and reach reserve as the raw field.

A fixed-bed profile projects only its selected bed angle. Rotating profiles keep
the source angular grid.

The row-lock fingerprint follows the Python payload exactly and includes the
full-profile fingerprint, screen angle, angle grid, row/across sampling, and raw
translation means.

## Consequences

- Single-profile row-locked Wave compensation is native.
- Row-normal variation is intentionally discarded; output must not be described
  as applying the raw two-dimensional field.
- G-code identifies both the full-profile and projection fingerprints, projected
  and full maxima, row angle, and shared-translation domain.
- Coordinated four-ink projection-set preparation and cross-ink identity
  publication remain open.
- Native Wave fill generation remains separate future work; this decision owns
  only the compensation projection used by that lattice.

## Verification

The deterministic fixture matches Python's projection fingerprint, maximum,
raw translation means, and correction lookup. Native fixed output matches the
Python reference radius within the existing path tolerance. Capability routing
rejects row-lock without a profile and retains Python fallback for unsupported
coordinated cross-ink set preparation.

## Amendment

ADR-100 completes the transform implied by "converts the resulting bed-frame
displacement into the screen frame": after interpolation, the screen components
must be reconstructed with `R(screenAngle)` back to bed XY before the bed-angle
rotation. The decision to average the full row-common vector across the
perpendicular is unchanged. ADR-100 also corrects V2's screen handedness to
match its Y-up row frame.
