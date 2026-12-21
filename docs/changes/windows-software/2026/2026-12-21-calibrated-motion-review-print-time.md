---
id: WSW-20261221-006
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Planning/ProgramTimeEstimator.cs
  - v2/src/ConverterV2.Planning/PlannerSettingsProfiles.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/tests/ConverterV2.Tests/ProgramTimeEstimatorTests.cs
tags:
  - converter-v2
  - motion-review
  - print-time
  - projection
  - calibration
  - pen-dwell
  - verification
related:
  - ADR-104
  - WSW-20261023-007
  - WSW-20261221-005
---

# Restore calibrated projected print time in Motion Review

## Summary

Converter V2 Motion Review now prominently displays a V1-style **Projected
print time**. It applies the profile's motion calibration only to modeled draw
and travel motion, adds configured pen dwells unscaled, and shows the model,
scale, draw, travel, and pen breakdown. The former raw "machine estimate" label
is removed.

## Reason

The operator asked for the projected printing timeframe V1 used to show.
V1 calculated:

```text
projected = (draw model + travel model) * motion estimate scale
            + unscaled pen dwells
```

V2 instead displayed raw `MotionProgram.EstimatedDuration` as a machine
estimate. It did not apply the profile's editable `Motion estimate scale`, did
not clearly separate pen dwells, and mixed differing fast-native and exact
G-code-readback representations under one label.

## Implementation

- Added `ProgramTimeEstimator`, which sums Draw and Travel event durations as
  modeled motion, multiplies only those by
  `Preview.MotionEstimateScale`, then adds pen dwell seconds.
- Native pen events carry their configured first-down, normal-down, and up
  dwell durations. Exact G-code readback records zero-duration markers around
  tool commands, so the estimator substitutes the configured dwells in event
  order.
- `MainViewModel.SetPlaybackProgram` accepts the active pen/preview settings and
  exposes `ProjectedPrintTime` and `ProjectedPrintDetail`. Clearing playback
  resets them to the pre-preview prompt.
- Motion Review displays a green, bold projected total in its own box, followed
  by a smaller breakdown: model total, `motion x<scale>`, draw, travel, and pen
  dwells. Playback speed remains a separate `mm/s preview` value.
- Typed profile validation now requires positive finite playback speed and
  motion-estimate scale.

## Verification

- `ProgramTimeEstimatorTests` passed **2/2**. A program with 60 s draw, 120 s
  travel, 14.5 s configured pen dwells, and scale 0.5 produced 104.5 s
  projected versus 194.5 s model. ViewModel output read
  `Projected print time: 1m 44s`, `Model 3m 14s`, and `motion x0.500`; clearing
  playback restored the prompt.
- Full Debug suite passed **448/448**.
- Release build succeeded with **0 warnings and 0 errors**; full Release suite
  passed **448/448**.
- Live fast-native `plotropolis-1908.svg` inspection displayed
  `Projected print time: 8h 49m 49s`, model `9h 39m 10s`, motion `x0.467`,
  draw `1h 27m 10s`, travel `5m 30s`, and pen dwells `8h 6m 30s`.

## Struggles and rejected approaches

- Continuing to display `EstimatedDuration` as a machine estimate was rejected:
  it omitted the V1 calibration and obscured how much time came from pen dwells.
- Scaling the complete total including dwells was rejected. V1 explicitly left
  pen dwells unscaled because controller wait behavior differs from motion
  model error.
- Calling the value a remaining-time countdown was rejected. Playback runs at
  an arbitrary visualization speed and cannot drive print-time countdown.
- Adding exact-planning work merely to estimate time was rejected because it
  would undo the new fast Preview path. The projection describes whichever
  program Motion Review currently holds.

## Risks and follow-up

- Fast nominal and exact programs can project different times because their
  contour counts/geometry differ. The fast view is approximate and its time is
  correspondingly approximate.
- Calibration accuracy depends on `Motion estimate scale` and configured dwell
  values. Projection is not controller telemetry or a measured completion time.
- Existing exact readback does not reconstruct actual P115 handshake wait time;
  it uses configured pen dwells for that projection. Future controller timing
  telemetry can replace this estimate without changing saved G-code.

## Files

- `ProgramTimeEstimator.cs`: V1-compatible motion/dwell calculation.
- `PlannerSettingsProfiles.cs`: positive preview timing validation.
- `MainViewModel.cs` and `MainWindow.xaml`: projected total, breakdown, and
  Motion Review presentation.
- `ProgramTimeEstimatorTests.cs`: calculation, presentation, and reset
  regressions.
- `v2/README.md`, `software/README.md`,
  `CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`, and `ADR-104`: current behavior
  and decision.
