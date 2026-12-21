# ADR-104: Show V1-style projected print time in Motion Review

- Status: accepted
- Date: 2026-12-21
- Related: ADR-036, ADR-038, ADR-072, ADR-103

## Context

Converter V1 displayed a calibrated controller-time estimate derived from the
planned moves:

- sum modeled draw and travel durations;
- multiply only motion by the editable
  `motion_estimate_scale` (`75.05/160.58`, about `0.467`);
- add pen dwells without scaling them;
- show the projected total together with model, motion, draw, travel, pen, and
  scale evidence.

Converter V2 Motion Review displayed `MotionProgram.EstimatedDuration` as a raw
"machine estimate". That mixed modeled motion and dwells, did not apply the
profile calibration, and differed between the fast native preview and exact
readback representations.

## Decision

- `ProgramTimeEstimator` owns one V1-compatible calculation over
  `MotionProgram.Events` and `PlannerSettings`.
- Draw and Travel `DurationMilliseconds` are summed into modeled motion. That
  motion is multiplied by `Preview.MotionEstimateScale`.
- PenDown and PenUp durations are added unscaled. When an event carries a
  positive dwell, its recorded duration is used. Exact G-code readback records
  zero-duration pen markers, so the estimator substitutes configured
  first-pen-down, normal-pen-down, and pen-up dwells in event order.
- `MainViewModel` exposes a prominent **Projected print time** plus a smaller
  breakdown containing model total, motion scale, draw motion, travel motion,
  and pen dwells. It no longer calls the value a machine estimate.
- Playback speed remains independent and is reported separately in mm/s. The
  projection is not a live remaining-time countdown.
- `PlannerSettingsProfiles.Validate` now requires positive finite preview
  playback speed and motion-estimate scale.

## Consequences

- Motion Review again gives the operator a timeframe for the currently reviewed
  program, matching V1's calibrated model.
- Native fast nominal preview projects from its nominal native events; exact
  Preview/Plan projects from reconstructed exact events. The numbers can differ
  when fast nominal geometry/contour counts differ. The UI labels the fast
  geometry approximation separately.
- Projection accuracy still depends on the calibration and configured dwells.
  It is not controller telemetry, proof of completion time, or a promise of
  exact wall-clock duration.

## Verification

- `ProgramTimeEstimatorTests` verifies a synthetic program with 60 s draw,
  120 s travel, 14.5 s pen dwells, and scale 0.5 projects to 104.5 s while its
  model total is 194.5 s. It also verifies the Motion Review text, breakdown,
  and reset state.
- Debug and Release suites pass **448/448**; Release builds with zero warnings
  and errors.
- Live fast nominal `plotropolis-1908.svg` Motion Review displayed
  `Projected print time: 8h 49m 49s`, model `9h 39m 10s`, motion `x0.467`,
  draw `1h 27m 10s`, travel `5m 30s`, and pen dwells `8h 6m 30s`. The large pen
  share reflects the fast nominal program's 8,338 contours; exact output can
  project differently.
