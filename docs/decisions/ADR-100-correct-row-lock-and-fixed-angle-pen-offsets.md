# ADR-100: Correct row-lock projection and fixed-angle pen offsets

- Status: accepted and implemented
- Date: 2026-12-15
- Amends: ADR-009, ADR-070, ADR-098
- Related: ADR-013, ADR-056, ADR-091, ADR-094

## Context

Row-locked bed compensation was added to remove per-angle common translation
while retaining the full row-common correction vector at each along-row
coordinate. The implementation sampled in a screen basis, converted each
measured correction to bed coordinates, and averaged the full vector across
the perpendicular. It then stored `R(-screenAngle)` components for
interpolation, but `Correction` applied only the bed-angle rotation and never
reconstructed those components to bed XY. It also used V1's
`-screenAngle` row handedness in V2's Y-up page frame. The row-common
displacement was rotated into the wrong direction.

Separately, the measured pen-alignment importer treated A0 cross displacements
as paper-space offsets and merely negated them. Fixed-angle programs apply
paper offsets before rotating by the channel's parked bed angle, so a
calibrated pen offset did not cancel the actual machine-frame tip offset.

The operator's production print order is **Yellow -> Cyan -> Magenta ->
Black**, with yellow as the first pass and physical P100 reference. The old
measurement schema required cyan to be the zero reference.

## Decision

### Row-lock geometry

- Evaluate each correction in bed coordinates with V2's Y-up row handedness
  `+screenAngle`; preserve V1 Python's flipped-Y `-screenAngle`.
- Average the full bed-frame correction vector across the perpendicular
  direction at each along-row coordinate.
- Store `R(-screenAngle) * correction` for interpolation by along-row
  position.
- Subtract the deterministic common-domain mean vector.
- Reconstruct the interpolated vector to bed XY with `R(screenAngle)` and then
  rotate it by the fixed or instantaneous bed angle when returning machine
  coordinates.
- Apply the same full-vector average and reconstruction in V1 Python with its
  flipped-Y sign.

The corrected invariant is that every parallel row receives the same
row-common bed-frame displacement at a given along-row coordinate. A synthetic
affine-field regression round-trips both the along-row and perpendicular
components through the declared screen basis at nonzero screen and bed angles.

### Pen alignment

- Keep `cmyk-pen-alignment.gcode` as an A0 machine-frame tip measurement:
  run the same five tiny crosses once per pen on one unchanged sheet after
  one `G65 P113`.
- Permit `referenceChannel` to be `"yellow"` or legacy `"cyan"` in schema
  version 1. The referenced displacement must be `0,0 mm`.
- For measured machine displacement `D` of a non-reference pen and fixed
  parked bed angle `theta`, compute the paper-space correction
  `O = -R(-theta) D`.
- Apply the reference channel's correction as zero and all other channels,
  including cyan when yellow is the reference, through their own parked
  angles C45 / M67.5 / Y22.5 / K0.
- Use yellow as the documented production reference for the Y-C-M-K order;
  preserve cyan-reference parsing for existing measurement files.

## Consequences

- Wave row compensation now applies the averaged bed-frame vector in the
  correct direction. Corrected production row-common maxima are C `0.695`,
  M `0.900`, Y `0.435`, and K `0.531 mm`; all remain inside the existing
  `1.142 mm` shared reach reserve.
- A0 pen-tip calibration now cancels correctly at every fixed parked angle,
  and the workspace can keep the first-printed yellow pen as its physical
  reference.
- Existing presets and old G-code retain stale compensation fingerprints and
  must be regenerated. Calibration measurements should be re-imported with the
  corrected conversion.
- No change is made to P100 or firmware. Physical pen tip offsets remain
  machine facts and require a small alignment coupon; software cannot infer
  them reliably from different color screens.

## Verification

- C# and Python regressions use a synthetic affine bed field and require both
  components to round-trip through 22.5, 45, 67.5, and 90 degree screen bases
  with a 30 degree bed angle.
- Fixed-angle round-trip tests show that importing A0 tip displacements leaves
  zero paper error at every channel angle; yellow-reference input keeps yellow
  at zero and produces a nonzero cyan correction.
- Debug and Release .NET suites pass `404/404`.
- V1 Python compensation, rotating Wave-row, CMYK, overlay, identity, ordering,
  and Wave-spacing suites pass `245` affected tests; the Python parity baseline
  is regenerated.
- The dated photo audit records the exact saved files, recovered paper frame,
  and approximately `-5 mm` machine-Y cyan-vs-yellow physical displacement.

## Related records

- `WSW-20261215-015`
- `docs/report/lab-notes/2026-12-15-cmyk-yellow-cyan-drift-photo-audit.md`
- ADR-009, ADR-070, ADR-098
