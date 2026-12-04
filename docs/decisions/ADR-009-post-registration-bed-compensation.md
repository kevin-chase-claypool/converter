# ADR-009: Optional post-registration host bed compensation

- Status: accepted and implemented; base profile bench-verified, row-locked
  Wave physical verification pending; shared cross-ink translation and
  stationary-angle production Wave and pointwise software-registration gates
  implemented
- Date: 2026-10-23
- Updated: 2026-12-03

## Context

P100 owns physical bed-centre and angular-index registration. Repeated
calibration photographs show that a single centre vector leaves a substantial
position-dependent residual, so changing P100 again cannot remove the observed
striations. The residual can vary with both bed XY and bed angle, and some
future jobs need the correct behaviour even before the mechanical bed plane or
carriage coupling is eliminated.

## Decision

Add a host-side residual map with this transform:

```text
machine_xy = R(theta) * bed_xy + correction(theta, bed_xy)
```

The existing planner still chooses `theta` from nominal bed geometry.
Compensation is applied afterward to the selected machine X/Y points in both
preview and G-code. The map is periodic in theta, uses measured bed-frame XY
samples, has explicit radial coverage, and rejects individual corrections
above 5 mm. Its fiducial fit removes common sheet translation, rotation, and
scale so P100 registration is not double-compensated.

The desktop converter selects expanded centered dense-v3 profile
`f85ec410dbac` by default. It keeps the measured samples and corrections from
profile `18bfb4ed1c33` through `165.100 mm`, then extends the local-affine
field by `14.900 mm` to the `180.000 mm` gantry-reach radius. The default
15-inch stock and 6.35 mm rim margin leave a 14.5-inch rim-clear diameter, but
the gantry reach makes the actual usable and correction diameter 360 mm. The
existing Machine-tab path remains editable: **Browse...** selects a replacement,
**Default** restores this profile, and an empty path disables compensation.
The numeric bed/stock/radius defaults above are superseded by ADR-012; the
compensation transform and projection rules in this ADR remain current.

CMYK has three production Wave contracts. **Wave screen - equidistant rows**
treats exact adjacent-row pitch as a hard geometry constraint.
**Variable-depth Wave - fixed baselines** instead treats the equal row-baseline
lattice as the hard constraint and permits the visible instantaneous gaps to
vary with tone. **Variable-depth Wave - fidelity** uses the same fixed lattice
but varies visible row density with separated ink coverage. Its base period is
operator-controlled in row pitches. The CMYK tab passes one shared
scene-luminance depth field to all four inks, keeps one shared paper-frame
image and phase seed, and uses the prescribed stationary bed angle for each
sinusoid screen. Fixed-baseline mode starts adjacent rows in antiphase so their
waves nest. Each ink's separated coverage remains
the mask that decides where that pen draws; GCR changes ink presence rather
than creating a different wave lattice. A vertical tone change therefore
alters the rendered cycle count rather than only the crest height. Because
adjacent rows may accumulate slightly different local periods, each row is
limited to half the remaining same-column clearance before the exact
segment-distance check. A user-selectable depth-intensity curve controls how
strongly light and dark tone affect that amplitude/period drive. Depth tone is
box-smoothed
across rows and along each row by `1.5` row pitches before the intensity curve,
so source ink texture cannot turn into a second high-frequency waveform. Above
`100 %`, depth intensity uses a bounded smooth-step that makes narrow tonal
differences decisive without amplifying pixel noise. Ink presence is a separate
field, smoothed by `2.5` row pitches along each row and across three rows, so
dark texture breaks a carrier only when the local coverage is genuinely light.
Near the pen-clearance limit, only the local offsets that would collide are
reduced; the equal row baselines and unaffected waveform remain intact.
For all three production Wave styles, `A` is deliberately separate from the
paper image position. The G-code sets one prescribed stationary bed angle per
file (`K 0`, `Y 22.5`, `C 45`, `M 67.5` bed degrees), then emits X/Y-only
travel and drawing moves. Each paper-frame screen is pre-rotated into the bed
frame. The parked bed restores the image mask to its common paper position
while leaving the sinusoid direction at the prescribed angle. Registration
crosses follow the same bed-frame control transform and still audit physical
set registration.

```text
image screen_xy = paper-frame image mask at prescribed angle
wave machine_xy = R(A) * image screen_xy
wave paper_xy   = R(-A) * machine_xy = image screen_xy
```

The source-white gate is independent of screen angle. The tab reads source
luminance before Auto levels, marks pixels at or above `0.995` luminance as
paper, zeroes every ink plate there, and reapplies the mask after fixed-Wave
coverage smoothing. Pure white and adjacent 8-bit white values therefore
remain bare stock instead of receiving the lightest raster coverage.

Both default spacing guards keep the selected profile but apply a row-locked
projection. The full measured field is evaluated in the effective screen
frame, then averaged across the perpendicular row coordinate at each along-row
position:

```text
C_row_locked(u) = average_v C_bed(u, v)
machine_xy = R(theta) * bed_xy + R(theta) * C_row_locked(u)
```

Every parallel row receives the same displacement at a given `u`, so their
relative baseline spacing is unchanged. This retains the along-row and common
part of the measured correction; the row-dependent normal part is discarded
because it cannot coexist with a fixed uniform baseline lattice. Raw
unconstrained compensation remains an explicit operator opt-in.

The four projected fields also need one common translation. Resolving the same
measured profile on the cyan, magenta, yellow, and black row axes produces
different spatial means, so identical paper coordinates otherwise receive
different final machine XY translations even though every file selects the same
G54 frame. CMYK therefore prepares the complete four-angle projection set once
before layer planning. Every ink samples a deterministic common bed-frame grid
clipped to the profile coverage, subtracts its own per-angle mean, and adds the
same common translation:

```text
C_corrected(angle, p) = C_angle(p) - mean_angle + common_mean
common_mean = (0, 0)
```

Zero is the selected common vector because the profile's fiducial fit already
removed common sheet translation. The arithmetic mean of the four projected
fields is a sampling residual, not a correction owned by this transform, and
adding it would jointly shift the set relative to P100 registration. A
constant per-angle translation does not change any adjacent-row difference.
The prepared set is immutable and independent of ink processing order; every
layer plan validates the source-profile fingerprint and screen angle before it
can use the projection.

Interactive preview defaults to fast nominal X/Y so dense artwork remains
responsive. Saved G-code applies the effective compensation path exactly.
The **Exact compensated preview (slow)** option makes the displayed moves use
the same correction path when coordinate parity matters for verification.

Measured paper errors are bed-frame displacements. Before storage, the
required correction is rotated into machine coordinates:

```text
C_machine(theta, p) = -R(theta) * e_bed(theta, p)
```

Adding the unrotated negated bed error directly to machine X/Y is invalid for
non-zero bed angles.

Angular interpolation also happens in the rotating bed frame. Stored corrections
are rotated back into bed coordinates at their measured angles, interpolated
there, and rotated into machine coordinates at the requested angle:

```text
e_0 = -R(-theta_0) * C_machine(theta_0, p)
e_1 = -R(-theta_1) * C_machine(theta_1, p)
C_machine(theta, p) = -R(theta) * lerp(e_0, e_1)
```

Directly interpolating the machine-frame correction vectors is invalid because
it shortens and misdirects the correction between angular samples.

P100 remains the only owner of magnetic registration and the physical rotation
centre. No grblHAL planner, macro, work-offset, or controller contract is
changed. Clearing or omitting the profile path leaves the uncompensated
program unchanged.

## Consequences

- Position- and angle-dependent residual error can be corrected without
  changing the artwork or choosing a different kinematics mode.
- New compensated G-code identifies bed-frame angular interpolation in its
  header. Files generated before that marker used machine-frame angular blending
  and must be regenerated before comparing compensated output.
- Saved G-code may use the profile, and exact preview mode must share its
  corrected endpoints and subdivision. Any coverage or correction-bound
  violation stops planning.
- The configured machine reach is reduced before clipping by the profile's
  maximum possible correction and half the physical pen width. Final emitted
  `G0/G1` points are re-read before release, and a print set is rejected if its
  physical ink envelope exceeds the reach. Controller soft limits remain the
  final machine enforcement.
- Multi-ink sets must share G54 frame center, compensation fingerprint,
  compensation reserve, pen-radius reserve, planning radius, and expected
  row-lock angle. A set with any identity mismatch does not reach Save.
- Fast preview intentionally displays nominal machine X/Y and must identify
  itself as approximate. It is suitable for composition and motion review,
  not for measuring compensated placement on paper.
- Exact Wave row pitch and the raw non-uniform correction cannot both be
  guaranteed. The default Wave guard retains the maximal displacement that is
  common to all parallel rows and discards the incompatible normal variation.
  On profile `18bfb4ed1c33`, this retains `50.9-65.5 %` of raw correction
  energy before G-code quantization, depending on screen angle.
- Row-locked saved G-code identifies the source profile fingerprint,
  projection maximum, row angle, and `row_locked_projection` manifest mode.
  It must not be described as applying the raw two-dimensional field.
- Variable-depth fixed-baseline G-code records the final fitted baseline pitch
  rather than the tab-local pre-fit pitch. Manifest version 7 records that
  pitch, per-ink row grids, whether instantaneous gaps are expected to vary,
  and the pointwise software-registration report. The final-coordinate checker
  validates the baseline invariant and the physical pen clearance; variable
  instantaneous spacing is not equated with raw compensation failure.
- The three production Wave styles record
  `xy_geometry_mode: shared_paper_frame_bed_rotated_xy`,
  `parked_a_rotates_xy: true`, the fixed bed-angle map, and exactly one startup
  A command. The Wave checker rejects a missing or extra startup angle, any
  later A word, or an angle different from the prescribed map.
- The intentional angular spread rotates the sinusoid family relative to a
  fixed paper image; it does not rotate the image mask itself. Registration
  crosses remain bed-locked. A physical four-color coupon must decide whether
  the spread and resulting overprint are acceptable.
- `White paper -> Leave white areas empty` defaults on. It guarantees a
  software-zero ink field on source white and post-smoothing no Wave marks
  there. It does not model felt-tip bleed into neighboring paper.
- Shared-translation normalization removes the systematic inter-ink global XY
  offset. It does not remove local pointwise differences between the four
  projected fields. On the default profile, relative to yellow, the
  software-domain RMS/max differences are cyan `0.125914/0.443952 mm`,
  magenta `0.328551/0.753089 mm`, and black `0.219316/0.533614 mm`.
- Set-manifest version 4 records `shared_zero_mean`, the common sampling
  domain, the raw projection means by measured bed angle, and the zero common
  vector. Older row-lock manifests do not identify cross-channel
  normalization.
- The G54 frame, P100 registration, controller motion, A-axis calibration, and
  pen geometry are unchanged. A physical four-file comparison after one
  HOME + REGISTER remains necessary before claiming overlay improvement.
- The current default profile declares a 180.000 mm field. Its measured
  evidence covers only the inner 165.100 mm; the outer 14.900 mm annulus is
  local-affine extrapolation and has no compensated verification print yet.
  The measured field is valid only while bed, paper support,
  toolhead/carriage, pen clamp, and registration remain consistent.
- This software correction is not evidence that the bed is flat. A profile
  should be accepted only after the measurement analyzer's complete-data and
  leave-one-station-out gates pass, and a compensated verification sheet must
  confirm that the residual shrinks.
- The first 2026-10-23 profile (`911d2694c8c9`) passed its internal fit but
  failed the compensated print because of the missing frame rotation. The
  corrected profile `2cdf3731de4a` passed the independent before/after
  verification: overall RMS fell from `0.581` to `0.338 mm`, maximum from
  `1.309` to `0.752 mm`, and error by `41.9 %`. A localized residual remains
  at station 09/14 near A=270; further accuracy requires mechanical
  plane/runout and carriage diagnosis rather than refitting the verification
  sheet into the profile.
- The post-repair profile `4bad792e35ad` supersedes `4c8270de8a74` after the
  NE drag-chain pillar repair. Its independent compensated verification
  reduced overall RMS from `1.744` to `0.218 mm`, maximum from `2.965` to
  `0.591 mm`, and improved every angle stage; all M-12 verification gates
  passed. The result verifies the measured `165.100 mm` field.
- The prior `4bad792e35ad` profile extended that field through the outer
  `6.350 mm` annulus to `171.450 mm`. Its maximum boundary correction is
  `2.783 mm`, below the 5 mm safety bound, but that annulus was not
  independently bench-verified.
- On 2026-10-29 the project owner explicitly promoted centered dense-v3
  `18bfb4ed1c33` despite independent verification missing the formal maximum
  and improvement gates. The verified field reduced every angle-stage RMS and
  aggregate RMS, but its maximum was `1.171 mm` and improvement was `11.6 %`.
  This is a documented owner override rather than a gate-qualified pass.
- On 2026-11-01 the project owner requested a 0.5-inch larger printable
  diameter. Derived profile `057313c41e21` expands `18bfb4ed1c33` from
  `165.100 mm` to `171.450 mm` without changing its measured samples or
  corrections. The extreme declared-boundary correction is `0.962 mm`, below
  the 5 mm cap. The added 6.350 mm annulus remains an extrapolation and
  requires the roadmap's stationary edge-band verification.
- The owner subsequently corrected the physical stock assumption: the sheets
  are 15 inches, not 14. Profile `f85ec410dbac` retains the same measured
  samples and corrections and extends the field to the 180 mm gantry-reach
  limit. Its selected-angle maximum correction is `1.142 mm` and its extreme
  boundary correction is `1.057 mm`, both below the 5 mm cap. The
  `165.100-180.000 mm` annulus remains unverified on paper.
- A true X/Y scale or skew defect remains a controller/mechanical calibration
  issue rather than being folded into the fiducial-normalized residual map.
- The four-ink final-machine audit now includes named registration marks,
  compensation inversion, and pointwise translation/rotation/scale checks in
  addition to identity and reach. A software pass is not a physical-overlay
  result; the comparison print remains required. See
  [`ADR-013`](ADR-013-gcode-registration-gate.md).
