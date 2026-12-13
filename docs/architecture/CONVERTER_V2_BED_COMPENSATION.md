# Converter V2 Native Bed Compensation

## Status

Converter V2 natively loads and applies the raw measured
`theta-bed-compensation-v2` field for supported fixed-bed and rTheta/tangent
jobs. The Python path remains authoritative for row-locked Wave projection,
advanced fill, and profiles outside the bounded native capability.

P100 still owns physical registration. Compensation is a host-side residual
correction applied after the selected G54 registration; it does not move the
rotation centre in firmware or alter grblHAL settings.

## Ownership and transform

The nominal planner chooses the bed angle from uncorrected bed geometry. Saved
machine X/Y is then:

```text
machine_xy = R(theta) * bed_xy + correction(theta, bed_xy)
machine_A  = theta * theta_drive_ratio
```

The compensation field is periodic in bed angle and stores machine-XY
correction samples. Compensation never changes the bed-frame artwork point.

When `parked_a_rotates_xy` is false in a fixed-bed profile, the measured field
is evaluated at the inverse-rotated bed point, matching the existing Python
contract.

## Profile loading

`BedCompensationProfile` validates:

- schema `theta-bed-compensation-v2`;
- units `mm`;
- finite positive coverage radius;
- unique angle samples modulo 360 degrees;
- equal angle/sample/correction counts;
- at least three spatial samples per angle;
- unique bed samples within an angle;
- samples inside the declared radial coverage;
- every correction inside the existing `5.0 mm` safety bound.

The twelve-character profile fingerprint is calculated from the normalized
profile in the same canonical JSON form as Python. The checked dense-v3 profile
therefore retains fingerprint `f85ec410dbac`.

## Angular interpolation

Measured corrections are first rotated back into bed coordinates at their
measured angles. Between angles, the native loader linearly interpolates those
bed-frame vectors and then rotates the result into machine coordinates at the
requested angle.

Interpolating machine-frame correction vectors directly is invalid because it
can shorten or misdirect the correction between measurement angles.

Angles wrap through `315 -> 0` with the same periodic rule as Python.

## Spatial interpolation

At each angle layer, the correction uses the eight nearest measured bed points.
A weighted local affine plane reproduces smooth local translation, scale, and
shear. A normalized inverse-distance result is the fallback when the local
3x3 system is degenerate.

An exact sample match returns the measured correction directly. Planning stops
if artwork leaves the profile's declared coverage radius.

## Planning order

```text
flatten and post-process artwork
  -> choose nominal fixed/rTheta/tangent motion
  -> add compensation to emitted machine X/Y
  -> reserve compensation in the reach guard
  -> validate final machine/ink envelope
  -> write G-code
```

Theta candidate selection remains based on nominal geometry. This keeps
compensation from changing which rTheta axis-lock or tangent strategy is chosen.

## Feed and subdivision

Draw feed is calculated from the compensated machine X/Y endpoints and the
planned A delta:

- X/Y remains bounded by `feed_rate`;
- A remains bounded by tangential surface speed, controller rate, and
  acceleration;
- the slower component determines duration and the emitted coordinated `F`.

Compensation adds subdivision beyond the normal polar requirement:

1. probe the compensated path at intermediate bed points;
2. compare each actual compensated point with the straight machine chord
   between the segment endpoints;
3. subdivide until perpendicular deviation is within `Artwork.ToleranceMm`;
4. cap the result at `600`.

Each subdivision endpoint is generated from its own interpolated bed point and
theta, then compensated. Incremental G-code moves therefore remain within the
configured path tolerance instead of following one straight compensated chord.

## Reach and output identity

The native planning radius is:

```text
min(bed_radius - bed_margin, machine_reach)
  - profile.max_correction_mm
  - pen_radius
```

After motion generation, every emitted travel and draw endpoint is checked
again against the final ink envelope. A point pushed outside the envelope rejects
the complete native plan.

G-code records:

- profile fingerprint;
- declared coverage;
- maximum correction;
- `angular interpolation bed-frame`;
- compensation reserve and final planning radius.

Native `MotionProgram` also carries the same compensation identity. Saved-G-code
playback uses the compensated machine X/Y path; it does not claim to recover the
original bed point by inverting the spatial field.

## Capability boundary

| Setting | Native behavior |
|---|---|
| Empty profile path | No compensation |
| Raw spatial profile | Native |
| Identity profile | Native, no correction |
| Row-locked Wave projection | Python fallback |
| Profile outside coverage | Native plan rejected |
| Correction above 5 mm | Profile rejected |
| Final compensated point outside ink envelope | Native plan rejected |

## Verification

- The dense-v3 profile fingerprint, coverage, maximum correction, and a
  representative interpolated correction match Python numerically.
- A deterministic two-angle fixture matches Python's fingerprint and angular /
  spatial interpolation.
- Fixed and optimized rTheta native plans apply non-zero machine correction and
  emit the profile identity header.
- The production compensation profile passes
  `tools/check_gcode_motion.py --strict`.
- Python parity includes fixed and rotating compensated planner scenarios.

## Remaining limits

- Row-locked Wave projection and shared cross-ink translation preparation remain
  Python behavior.
- Peak-memory/performance benchmarking for large native jobs remains open.
- This software path does not replace physical verification of a profile or
  establish bed flatness.
