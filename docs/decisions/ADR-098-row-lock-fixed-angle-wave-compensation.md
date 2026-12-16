# ADR-098: Row-lock fixed-angle Wave compensation without changing machine-axis roles

- Status: accepted and implemented
- Date: 2026-12-15
- Amended by: ADR-100
- Amends: ADR-016, ADR-091, ADR-095
- Related: ADR-013, ADR-085, ADR-094

## Context

The fixed per-ink tilts are a kinematic requirement, not an interchangeable
registration choice. For `waves_color`:

| Ink | Paper screen angle | Parked bed angle | Machine result after tilt |
|---|---:|---:|---|
| Cyan | `45°` | `45°` | row travel to machine Y, amplitude to machine X |
| Magenta | `22.5°` | `67.5°` | row travel to machine Y, amplitude to machine X |
| Yellow | `67.5°` | `22.5°` | row travel to machine Y, amplitude to machine X |
| Black | `90°` | `0°` | row travel to machine Y, amplitude to machine X |

Sharing one rotating A trajectory would destroy those roles. The fam3 fixed
tilts were therefore correct; the compensation contract was not.

The Python Wave workflow applies a row-locked projection for fixed parked
angles. V2 rejected row-locked compensation for fixed-angle generation and
applied the raw spatial field instead. The raw field contains angle-dependent
common XY translations. Those translations moved each ink's whole image by a
different amount and duplicated a registration role that P100 already owns.
The drift could therefore appear even while the rigid rotation, page frame,
and software registration crosses were internally consistent.

## Decision

- Keep the fixed parked angles and machine-axis roles from ADR-091/095.
- Make row-locked compensation the normal workspace setting for production
  Wave styles. Ordinary fixed-angle patterns continue to start with raw
  compensation disabled from row locking; the Wave control remains available
  only as a deliberate diagnostic opt-out.
- Rebuild one row-locked projection per channel from its paper screen angle
  and its own fixed bed angle. Remove the common XY translation from each
  projection so P100 remains the sole owner of registration centering.
- Preserve the non-translational row correction along the row coordinate.
  This keeps rows straight and parallel without allowing the compensation
  profile's mean vector to recenter an image.
- Reserve the maximum reach compensation across the four projections so all
  four programs keep one common planning radius and identity.
- Pass the expected screen and fixed-bed angle maps through the set audit so
  registration recovery reconstructs the exact same one-angle projection used
  by each program.
- Record the full profile fingerprint, row angle, projection maximum, and
  zero shared translation in each row-locked G-code header.
- Keep the fixed-tilt regression that proves longest Wave rows span machine Y
  and only a few millimetres in machine X.

## Consequences

- The workspace default for `waves_color`, `waves_even`, `waves_fixed`, and
  `waves_fidelity` uses row-locked compensation.
- A stale compensation profile can still leave non-translational residual
  distortion, but it cannot silently add four different whole-image
  translations. P100 registration now controls the common center.
- Disabling row locking is a diagnostic raw-field mode and can reintroduce
  apparent per-color translation drift.
- Compensation calibration must still match the deployed P100 registration
  frame for the residual field to describe the physical bed accurately.

## Verification

- The fixed-angle Wave generator regression uses a non-identity compensation
  fixture, publishes four programs, and passes registration recovery with the
  exact per-channel projections.
- Every fixed `waves_color` program records the expected row angle, a
  row-locked projection maximum, zero shared translation, and one fixed bed
  angle.
- Existing machine-role tests still require longest rows to span machine Y
  and amplitude to remain on machine X.
- Workspace tests cover default Wave row locking, ordinary-pattern disabling,
  diagnostic opt-out, request propagation, preset application, and export.
- Debug and Release builds pass `396/396` with zero warnings or errors.
- A production-profile fam3 regeneration passes internal registration,
  external strict motion checks, and writes row-locked headers for all four
  programs.

## Related records

- `WSW-20261215-013`
- ADR-013
- ADR-016
- ADR-091
- ADR-095

## Amendment

ADR-100 corrects the row-lock projection implementation. The initial
implementation averaged the full bed-frame correction but stored
`R(-screenAngle)` components and then rotated them by only the bed angle,
without reconstructing bed XY first. V2 also used V1's `-screenAngle` row
handedness. The corrected contract averages the full row-common vector with
the coordinate-correct handedness, interpolates its screen components,
reconstructs them to bed XY, subtracts the common-domain mean, and then
rotates by the bed angle. The V2 fixture fingerprints are now
`1e890401e81b` (single projection) and `671267b0e6b1` (four-angle set), and
old generated files must be regenerated.
