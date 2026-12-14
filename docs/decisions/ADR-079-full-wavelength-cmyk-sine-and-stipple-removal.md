# ADR-079: Require full-wavelength CMYK sine runs and remove workspace Stipple

- Status: accepted
- Date: 2026-12-14
- Related: ADR-061, ADR-078

## Context

ADR-078 added a coverage-matched sine screen whose ordered dither cells were
1.6 mm wide. At the default 3 mm band and two-pitch period, one sine cycle is
6 mm long. Each retained 1.6 mm track fragment therefore looked like a dot or
short dash at normal preview scale, even though its points came from a sine
wave. The operator correctly identified the result as effectively stipple and
repeated that the CMYK screen must remain visibly sinusoidal.

The operator also rejected Stipple dots as unsuitable for the XY-theta
plotter and asked to remove it from the workspace.

## Decision

### Full-wavelength color cells

- Keep the coverage-matched parallel-track selection from ADR-078, but make
  the ordered-dither cell width at least one complete carrier wavelength.
  Default spacing and period now use 6 mm cells, so every retained run carries
  at least one full sine cycle and reads as continuous wavy linework.
- Keep the same channel-coverage probability, 8x8 seeded threshold, parallel
  shared displacement, fixed production angles, and bounds. Coarser horizontal
  color resolution is an accepted consequence of making the screen legible as
  sine rather than stipple.

### Workspace Stipple removal

- Remove **Stipple dots** from `CmykWorkspaceViewModel.ScreenChoices`.
- Remove Stipple from supported workspace presets and explicitly reject
  `CmykFixedAngleScreenStyle.Stipple` in workspace validation, preview, and
  export.
- Keep **Single-line TSP** and all other screens. Keep the native Stipple
  implementation and Python geometry parity tests in `NativePlanning`; they
  remain useful planner capabilities even though the desktop workspace no
  longer exposes them.

### Golden Sunset recipe

- The operator-requested setup uses `252 x 252 mm`, 6 mm margins, 3 mm
  spacing, 0.95 mm Tombow pens, fixed parked angles, C/M/Y/K weights
  `110/110/110/90%`, and ink density gain `98%`.
- A 260 mm square fits the visible draw circle on screen but violates the
  registration/reach audit: its corner cross lands at `(-129.5, -127.0)`,
  outside the 180 mm compensation radius. The 252 mm recipe passes the audit
  and publishes four programs plus manifest with `passed=true`.

## Consequences

- The preview and plotted marks visibly contain complete sine cycles rather
  than sub-wave stipple fragments.
- Color comparison on the synthetic gradient remains better than the old
  `waves_fidelity` screen (`0.1223` versus `0.1859` mean coverage MAE), but
  cannot match the rejected 1.6 mm-cell prototype's fine horizontal color
  resolution.
- Existing presets that explicitly select Stipple fail validation with a clear
  error instead of silently changing screen.
- TSP remains available; this decision does not remove it.

## Verification

- Regression tests require at least 90% of sampled color-match marks to span a
  complete 6 mm wavelength, while retaining tone response and cancellation.
- Workspace tests verify Stipple is absent from the feature list and rejected
  by presets/preview/export, while TSP is still present.
- Interactive inspection at zoomed page scale showed continuous sine bands.
- The configured 252 mm Golden Sunset set published four programs and a
  manifest with `passed=true`.
- Complete Debug and Release suites pass `343/343`.
