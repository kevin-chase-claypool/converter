# ADR-041: Plan native rTheta and tangent motion as bounded host-side strategies

- Status: accepted
- Date: 2026-12-13
- Related: ADR-036, ADR-037, ADR-038, ADR-040

## Context

Converter V2 could emit supported native outline and fill geometry only when the
bed stayed at one angle. The production Python planner already supports
axis-locked rTheta motion and tangent motion with center hold, maximum-step
parking, reversal parking, tangential feed limits, and polar subdivision.
Running the whole profile through Python solely because the bed moved prevented
the native pipeline from reaching its primary machine use case.

## Decision

Add one `RThetaMotionSolver` between native geometry preparation and motion-event
emission.

The solver owns:

- optimized `x_theta`/`y_theta` endpoint selection using the configured motor
  degree cost currency;
- explicit tangent orientation;
- maximum-step hold behavior;
- center-diameter hold;
- reverse-direction parking for short zigzags;
- nearest-turn pen-up wrap;
- radius-aware coordinated draw feeds and controller A limits;
- bed-frame polar subdivision at the artwork tolerance.

The solver produces ordinary travel, pen, and draw events. It does not execute
registration, compensation, controller motion, or any sender action. grblHAL
continues to own motion planning and step generation.

Native capability remains explicit. Optimized motion requires the rTheta
resolver. DP, greedy, compensation, unsupported fill, and rotating geometry
without `parked_a_rotates_xy` continue to Python fallback.

## Consequences

- Basic fixed-bed, rTheta, and tangent jobs can complete without Python.
- Native and Python motion both emit the established M3/M5, P115, reach, park,
  and X/Y/A unit contracts.
- The shared `MotionEvent` now carries its emitted feed rate, so G-code readback
  and planned-motion playback retain rotating feed semantics.
- Subdivision is performed by interpolating the bed point and theta, then
  converting each pair to machine X/Y/A. Straight chord interpolation is not
  valid for this machine.
- Full theta-aware contour scheduling and native compensation remain explicit
  parity gaps rather than implicit behavior.

## Verification

Focused tests cover axis locks, center hold, tangent motion, feed bounds,
bed-frame subdivision tolerance, maximum-step hold, reverse parking, travel
pose, native capability routing, saved-G-code motion guard compliance, and
rotating G-code readback. Python parity includes both native rTheta and tangent
scenarios.
