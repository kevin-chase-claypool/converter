# Converter V2 Native CMYK Shared Rotating-A G-code

## Status

Converter V2 now generates audited four-channel CMYK sets that share one
rotating-A trajectory. `CmykSharedAGCodeGenerator` screens all four inks
natively, adds the shared corner registration crosses and pen offsets, selects
one coordinate-addressable bed-angle schedule across the complete set, and
emits four G-code programs with the same `shared-a-*` identity.

The CMYK desktop workspace no longer exposes or routes to shared rotating-A
motion. Every workspace screen style uses the fixed cumulative parked-angle
contract in
[`CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md`](CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md).
`CmykSharedAGCodeGenerator` remains in `NativePlanning` for Python parity and
low-level tests only. Its direct API still rejects the four production Wave
styles.

## Pipeline

```text
prepared CMYK image
  -> native screen for each channel
  -> add four named corner registration crosses
  -> apply each channel's absolute pen offset
  -> evaluate longest scanline from every channel in the shared page frame
  -> plan guide with rTheta, DP, greedy, tangent, or fixed policy
  -> select least-demanding moving trajectory (peak, then travel)
  -> sample theta(paper X) for every channel mark
  -> rotate each bed point, apply raw or per-angle row-locked compensation
  -> polar + compensation + schedule-step subdivision
  -> native motion events and shared-identity G-code
  -> CmykSetAuditor identity/registration audit
  -> CmykSetPublisher handoff
```

## Shared trajectory

`CmykSharedThetaScheduleBuilder` operates on already transformed page points
relative to the shared frame center. Its guide selection mirrors
`build_shared_theta_schedule` in Python:

- each channel contributes its longest path by along-paper span;
- the guide is the selected path sorted by `(along, across)` after median
  baseline removal;
- the guide extends to the global along-paper span of all channels;
- the guide is planned with the selected native theta policy and normalized by
  whole bed turns;
- duplicate along-paper coordinates collapse to their last angle;
- a moving candidate (`peak > 1e-6 deg`) wins over a stationary one, then the
  lowest peak and lowest total travel win;
- the 12-hex fingerprint is the first 12 hex characters of SHA-256
  over nine-decimal `position,theta` pairs joined by semicolons.

The returned `SharedThetaSchedule` contains positions, angles, peak, travel,
maximum interpolation step, angle, and fingerprint. `Identity` is
`shared-a-<fingerprint>`. Sampling uses binary search over paper-X positions
with linear interpolation and endpoint clamping.

Native guide parity is covered for rTheta, DP, greedy, tangent, and fixed
policies. Missing previous-contour context is intentional: guide planning
starts without a prior angle/machine pose, matching Python's shared-schedule
call.

## Motion and compensation

`RThetaMotionSolver.PlanDrawContourWithThetas` consumes the sampled angles
without replacing them with a per-contour solve. Each source segment:

1. computes a radius-aware feed from the nominal start, compensated end, and
   A delta;
2. subdivides for polar bed-frame bow, compensation variation, and
   `ceil(|endTheta - startTheta| / schedule.MaximumStepDegrees)`;
3. interpolates bed point and bed angle together;
4. maps the result through the channel's compensation map and drive ratio.

Every contour enters its first point at the schedule angle, uses M3/M5 around
the draw, and returns to the shared frame. P111/P100/P116 are not inserted;
P100 remains the physical registration owner.

For a raw profile, all channels use the same spatial field. For row-locked
compensation, `RowLockedBedCompensationSet` builds one projection per unique
screen angle. Each channel uses its own projection for motion and audit
inversion, while all four headers declare:

- the same source-profile fingerprint;
- the maximum compensation reserve across the four projections;
- the same planning radius;
- one shared frame and A-schedule identity;
- the correct per-channel row angle.

This prevents small projection-max differences from violating set identity
while keeping the physical correction angle-specific.

## G-code and publication

Every program records:

- the common theta ratio and drive offset;
- feed, travel, path tolerance, pen diameter, and controller A limits;
- `program scale 1.000000000, A schedule shared-a-<fingerprint>`;
- the shared frame center and `shared A trajectory` motion label;
- the common reach guard, compensation reserve, pen radius, and planning
  radius;
- optional raw or row-locked compensation identity;
- four named horizontal/vertical registration arms with pre-offset centers and
  declared pen offsets;
- M3/M5, optional P115 handshake, and the standard end park.

The planning radius reserves the largest active compensation vector and half
the pen width before artwork clipping. The final mapped trajectory plus pen
radius is then checked against the actual machine reach rather than the
already-reserved planning radius.

`CmykSetAuditor` verifies set identity and recovers every registration arm from
the final machine X/Y/A points, reversing rotation and the applicable
compensation map. Settlement must still meet the existing `0.10 mm` maximum /
`0.05 mm` RMS software gates.

`CmykSetPublisher` can record `sharedAExactTrajectory` evidence when given the
same `SharedThetaSchedule`. It rejects mismatch between that evidence and the
audited G-code identity before writing files. The manifest then includes
`aTrajectoryMode: shared_paper_x_schedule` plus fingerprint, peak, travel,
maximum step, angle, and identity.

## Safety and bounds

- Manual placement and `parked_a_rotates_xy=true` are required.
- Prepared image pixels must remain inside the configured page.
- The four screen projections share one frame, reach guard, and common planning
  radius.
- Every emitted travel/draw endpoint is checked against the compensation- and
  pen-aware envelope.
- Row-locked compensation requires a non-identity measured profile and one
  projection for every channel screen angle.
- The shared generator has no controller, sender, homing, or registration
  execution authority.
- Production Wave styles are rejected because their fixed parked angles are a
  separate accepted contract.
- `CmykScreenAngles` centralizes the shared-A defaults and rejection rules
  used by generation and the desktop four-ink preview.
- The desktop workspace maps its per-ink paper-space corrections through
  `CmykPenOffsets` into shared-A options and the matching preview translation.

## Verification

- Shared schedule fingerprints and coordinates match Python
  `build_shared_theta_schedule` for rTheta, DP, greedy, tangent, and fixed
  guide policies.
- Focused Python shared-layer trajectory tests pass `5/5`.
- The default shared-A CMYK generator audits cleanly with a moving schedule,
  four named crosses, and service-independent M3/M5 G-code.
- Ordinary shared-A defaults use C15/M75/Y0/K45 screen angles.
- Raw and row-locked compensation produce audit-clean rotating programs.
- All four programs pass `tools/check_gcode_motion.py --strict`.
- Publication writes the set manifest and shared trajectory evidence.
- Oversized production Wave use of this generator is rejected in favor of the
  fixed-angle generator.
- Cancellation stops generation.
- Optional progress reporting names four ink screenings, shared trajectory
  scheduling, four ink plans, internal audit, and completion without changing
  generated programs.
- Workspace export propagation verifies the mapped per-ink offset in shared-A
  registration evidence.
- The complete .NET suite passes `317/317`.

## Remaining validation

Software parity and registration audit cannot establish physical overlay.
One four-pen sheet must be generated through the Prepare-stage **CMYK** tool,
run after one `G65 P113`, and kept under the same G54, sheet position, and
registration for all four programs. Record the physical corner-cross residuals
and whether they behave as translation, rotation, scale, or local bed error.
The procedure is in [`../testing/TEST_PLAN.md`](../testing/TEST_PLAN.md).
