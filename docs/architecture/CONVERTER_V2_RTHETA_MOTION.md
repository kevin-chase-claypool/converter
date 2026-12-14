# Converter V2 Native rTheta and Tangent Motion

## Status

Converter V2 can natively plan optimized rTheta and tangent motion for manual
source-page artwork that is otherwise supported by the bounded native Convert
slice. Fixed-bed output remains available. Row-locked Wave compensation,
coordinated cross-ink projection sets, and optimized rTheta/DP/greedy resolvers
are native. The solver also consumes prescribed shared-A schedules for
ordinary CMYK sets; advanced fill screens still use Python fallback.

This is host-side planner behavior. grblHAL remains the owner of G-code parsing,
look-ahead, acceleration, step generation, limits, and physical motion.

## Coordinate contract

The planner keeps artwork in bed-frame millimetres. For bed point `p`, bed angle
`theta`, and configured drive ratio `r`:

```text
machine X/Y = R(theta) * p
machine A   = theta * r
```

`A` remains motor-shaft degrees and must not receive a second bed-ratio
conversion in firmware. The default ratio is `12.03324`.

## Optimized rTheta

For each source segment, the solver evaluates two axis-locked endpoint
orientations:

- `x_theta` locks machine Y to its current value and moves X plus theta;
- `y_theta` locks machine X to its current value and moves Y plus theta.

Each candidate is scored in the same coordinated-motion currency used for
timing:

```text
cost = hypot(machine_X/Y_delta, theta_weight * motor_A_delta)
```

Candidate roots are unwrapped near the current bed angle. The cheaper candidate
wins unless a hard guard applies.

The rTheta pass also applies:

- **Center hold:** target points inside
  `theta_center_hold_diameter_mm / 2` keep the current bed angle, avoiding the
  near-axis singularity and excessive A-rate demand.
- **Maximum bed step:** if the winning turn exceeds
  `theta_max_step_deg`, the bed holds and the gantry draws the move in X/Y.
- **Reverse-direction parking:** if bed sweep reverses more often than
  `theta_reversal_park_mm` of pen travel, the affected zigzag stretch holds one
  bed angle instead of repeatedly reversing the 12:1 drive.
- **Pen-up wrap:** when `theta_wrap` is enabled, the next travel selects the
  nearest whole-turn representative near zero before drawing resumes.

Artwork geometry is unchanged by the selected angle because the saved point
remains the same bed-frame point.

## Tangent motion

Tangent mode uses the segment direction plus `theta_offset`, unwrapped toward
the current angle. The native slice applies the same configured maximum-step
guard as the other rotating modes; an oversized tangent step becomes a held-bed
move. The Python fallback remains authoritative for profiles outside the native
capability.

## Polar subdivision

grblHAL interpolates X, Y, and A linearly inside one G-code move. A large bed
rotation therefore bows the actual bed-frame path even when both endpoints are
correct.

For each source segment, the native solver:

1. measures the bed-frame bow of one coordinated chord;
2. selects enough subdivisions to keep the residual at or below
   `Artwork.ToleranceMm`;
3. interpolates the intended bed point and theta at each subdivision;
4. converts each interpolated pair back to machine X/Y/A.

The subdivision cap is `600`. Straight-machine-chord interpolation was rejected
because adding collinear machine points does not reduce the bed-frame bow.

The original strategy label, feed rate, and proportional duration are retained
on every subdivision so G-code comments and planned-motion playback identify the
algorithm that selected the move.

## Feed planning

Each draw segment receives one coordinated feed plan:

- X/Y is bounded by `feed_rate`;
- A is bounded by the requested surface speed
  `theta_tangential_speed_mm_min` at the segment's average radius;
- controller maximum A rate and acceleration are additional caps;
- the slower component determines duration and the emitted coordinated `F`.

Pen-up travel is emitted as fed `G1`, not a bare `G0` rapid. Its duration is the
longer of the configured travel-rate X/Y time and the controller A-rate time.

Saved-G-code readback preserves each move's `F` value in `MotionEvent`, so
playback and diagnostics consume the same motion contract as native planning.

## Capability routing

| Mode / setting | Native behavior |
|---|---|
| Fixed | Existing fixed-bed XY path |
| Optimized + rTheta | Native solver |
| Tangent | Native tangent solver |
| Optimized + DP | Native Viterbi resolver |
| Optimized + greedy | Native greedy resolver with smoothing |
| `parked_a_rotates_xy = false` | Python fallback |
| Raw spatial compensation profile | Native, applied after theta selection |
| Row-locked Wave compensation | Native projection |
| Tone-driven / advanced fill | Python fallback |

Registration is never executed inside artwork G-code. Rotating native profiles
report the center-and-outer-index plan; fixed profiles report center only.

## Verification

- Optimized candidates produce non-zero A motion and accurate axis-lock labels.
- Center hold keeps all covered segments at one bed angle.
- Tangent output subdivides in the bed frame and remains inside tolerance.
- Generated subdivision endpoints remain within tolerance of the intended
  source line after inverse rotation.
- A-rate and requested tangential speed stay within configured bounds.
- Oversized turns and reverse-direction clusters hold the bed.
- DP and greedy sequences retain their incoming travel orientation, apply
  smoothing, and enforce the configured bed-step cap on every reconstructed
  move.
- Shared-A guide planning matches Python fingerprints for rTheta, DP, greedy,
  tangent, and fixed modes, and prescribed-theta draw planning subdivides by
  polar bow, compensation variation, and schedule maximum step.
- Native G-code for optimized rTheta and tangent passes
  `tools/check_gcode_motion.py --strict`.
- Compensated optimized rTheta output passes the same saved-G-code motion guard.
- G-code readback preserves rotating feed and bed angle for playback.
- Python parity includes native rTheta and tangent scenarios.

## Remaining limits

- DP and greedy native resolvers intentionally pin the first draw orientation
  to the incoming travel pose; this bounded behavior avoids an implicit
  pre-draw relocation.
- Full theta-aware contour ordering, monotonic entry scheduling, and all
  ordering-cost heuristics remain Python behavior.
- Native compensation supports the raw field, row-locked Wave projection, and
  the coordinated four-angle projection set.
- Physical M-06 timing, tracking, drag, and repeatability still require machine
  evidence; this document records software behavior only.
