# Converter V2 Native CMYK Shared Rotating-A G-code

## Status

Converter V2 now generates audited four-channel CMYK sets that share one
rotating-A trajectory. `CmykSharedAGCodeGenerator` screens all four inks
natively, adds the shared corner registration crosses and pen offsets, selects
one coordinate-addressable bed-angle schedule across the complete set, and
emits four G-code programs with the same `shared-a-*` identity.

Every CMYK workspace screen style routes here, including `waves_even`,
`waves_fixed`, `waves_fidelity`, and `waves_color`. The cumulative fixed-angle
generator remains in `NativePlanning` as an internal/low-level parity path;
the desktop workspace does not expose it.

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
- when raw knots are closer than `0.25 mm`, the selected schedule is resampled
  onto a stable coordinate grid. Dense Wave knots otherwise create a steep,
  numerically ill-conditioned A curve;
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
without replacing them with a per-contour solve. The solver splits every source
segment at shared-schedule knots, then linearly interpolates A only inside one
schedule interval. This keeps long Wave moves on the same A(X) function instead
of connecting only their vertex angles. Each resulting segment:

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

Shared-A movement coordinates and motor A use six decimal places. Other
native writers retain their four-decimal default.

The planning radius reserves the largest active compensation vector and half
the pen width before artwork clipping. The final mapped trajectory plus pen
radius is then checked against the actual machine reach rather than the
already-reserved planning radius.

`CmykSetAuditor` verifies set identity and recovers every registration arm from
the final machine X/Y/A points, reversing rotation and the applicable
compensation map. Settlement must still meet the existing `0.10 mm` maximum /
`0.05 mm` RMS software gates.

The shared-A pointwise audit has two linked stages. First, the generator
checks every planned pen-down point and draw endpoint in paper coordinates
against the exact `SharedThetaSchedule`; disagreement above `0.01` bed degree
blocks generation. It also records each program's expected draw count and
SHA-256 over the six-decimal motor-A sequence.

After G-code emission, `CmykSetAuditor` parses every G1 movement made while
pen-down, hashes the actual modal A sequence, and requires both the count and
hash to equal the planned evidence. A mutated A word blocks publication even
when headers and the schedule identity still match. The audit records
`shared_a_trajectory_pointwise`; the manifest records the evidence as
`sharedAProgramEvidence`.

The shared-A audit deliberately does not recover paper coordinates by
inverting bed compensation. The measured field uses local-neighbour spatial
fits whose inverse is not guaranteed to be unique, especially where its
gradient is steep or discontinuous. Compensation inversion remains the
separate registration-center audit, not the A-sequence proof.

`CmykSetPublisher` records `sharedAExactTrajectory` when given the same
`SharedThetaSchedule`, and records `sharedAProgramEvidence` when given the
generator's planned A-sequence hashes. It rejects mismatch between either
piece of evidence and the audited G-code before writing files. The manifest
includes `aTrajectoryMode: shared_paper_x_schedule`, fingerprint, peak, travel,
maximum step, angle, identity, per-program draw counts, and A-sequence hashes.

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
- Production Wave styles use the same moving schedule as every other workspace
  style; their ink orientation still comes from the style-specific screen
  angles. `waves_color` uses its machine-Y-complement defaults.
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
- Fixed, Wave, raw-compensation, and row-locked outputs pass the pointwise
  shared-A audit; a one-degree mutation of one emitted Magenta draw A value is
  rejected.
- A full native `waves_color` export publishes four shared-A programs with the
  common identity, exact trajectory evidence, and pointwise audit scope.
- A Golden Sunset/fam3 regeneration with the production `177.8 mm` reach,
  `745e3d264cc5` compensation profile, `4 mm` lattice, and `0.95 mm` pen
  publishes four `shared-a-bf803e9d560f` programs. Independent parsing
  reproduces all four manifest A-sequence hashes, and every file passes
  `tools/check_gcode_motion.py --strict`.
- Publication writes the set manifest and shared trajectory evidence.
- Oversized production artwork is rejected by the common shared-A envelope;
  Wave styles use the same generator.
- Cancellation stops generation.
- Optional progress reporting names four ink screenings, shared trajectory
  scheduling, four ink plans, internal audit, and completion without changing
  generated programs.
- Workspace export propagation verifies the mapped per-ink offset in shared-A
  registration evidence.
- The complete .NET suite passes `381/381`.

## Remaining validation

Software parity and registration audit cannot establish physical overlay. A
four-pen sheet generated through the Prepare-stage **CMYK** tool should be run
after one `G65 P113`, with the same G54, sheet position, and registration for
all four programs. Record the physical corner-cross residuals and whether they
behave as translation, rotation, scale, or local bed error. The procedure is
in [`../testing/TEST_PLAN.md`](../testing/TEST_PLAN.md).
