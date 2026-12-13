# Converter V2 Native DP and Greedy Theta Resolvers

## Status

Converter V2 natively supports the optimized-motion DP (Viterbi) and greedy
theta resolvers. RTheta remains available as the default axis-cost resolver.
All three emit the same compensated X/Y/A motion-event and G-code contracts.

## Incoming orientation

The native DP and greedy resolvers pin each contour's first draw orientation to
the pose established by pen-up travel. This avoids changing the bed angle at an
already pen-down point and keeps the first emitted move inside the bed-step
guard.

Python's standalone resolver may select a different first orientation before
travel. Native planning keeps this bounded, explicit behavior until travel and
first-segment orientation are scheduled together.

## Greedy resolver

For each non-zero segment, the greedy resolver evaluates:

- `x_theta` axis-lock roots;
- `y_theta` axis-lock roots;
- the segment tangent in both 180-degree orientations.

Candidates use coordinated machine X/Y and motor-A distance plus the configured
tangent rounding bias. The winning move is relabeled by its dominant gantry
axis.

The resulting orientation sequence receives the configured moving-average
smoothing window. After smoothing, the first orientation is restored to the
incoming travel pose and the maximum bed-step cap is enforced.

## DP resolver

The DP resolver performs a Viterbi shortest-path search over principal
orientations at every contour point.

Candidate points contain:

- incoming and outgoing tangent lines;
- both tangent-line orientations;
- `x_theta` and `y_theta` axis-lock roots;
- a 45-degree hold grid used only when smoothness below `1.0` makes hold
  candidates affordable.

Edges use nearest-wrap motor angle, coordinated XY/A distance, tangent rounding
bias, and the smoothness-adjusted hold penalty. The selected principal path is
unwrapped continuously, smoothed with
`theta_smooth_window * smoothness_factor`, pinned back to the incoming travel
pose, and capped at `theta_max_step_deg`.

Segment labels are assigned after reconstruction by the gantry axis carrying the
larger machine move.

## Center hold

After DP/greedy smoothing and step enforcement, the common center-hold pass
parks orientation changes inside the configured diameter. Exiting the hold
region cannot exceed the bed-step cap. Labels changed by the hold pass are
recomputed from realized machine motion or set to `hold`.

## Capability

| Mode | Resolver | Native |
|---|---|---|
| Optimized | RTheta | Yes |
| Optimized | DP | Yes |
| Optimized | Greedy | Yes |
| Fixed | Any | Fixed path |
| Tangent | Any | Tangent path |

Compensation is applied after resolver selection, so neither DP nor greedy uses
the measured correction field to choose a theta orientation.

## Verification

- Direct resolver tests enforce the configured bed-step cap.
- DP and greedy native plans emit non-zero A motion and axis-lock labels.
- Both native profiles pass `tools/check_gcode_motion.py --strict`.
- Python parity includes `native-dp-sample` and `native-greedy-sample`.
- Full Debug and Release suites cover capability routing, smoothing, center
  hold, compensation, and G-code playback.

## Remaining limits

- Native first-segment orientation is pinned to incoming travel, as described
  above.
- Full Python contour-entry monotonic scheduling and multi-contour theta-aware
  ordering remain open.
- DP and greedy do not yet include generator-specific row annotations.
