# ADR-079: Use continuous tone-modulated CMYK sine rows and remove workspace Stipple

- Status: accepted
- Date: 2026-12-14
- Amended by: ADR-082
- Related: ADR-061, ADR-078

## Context

ADR-078's color-match screen selected parallel sine tracks with a 2-D ordered
dither. It improved ink coverage, but operator inspection exposed two problems:

- even after forcing full-wavelength cells, entire sections still switched on
  and off, so the rows looked chopped;
- Stipple dots were unsuitable for the XY-theta plotter and should not be
  offered in the workspace.

The operator requires each sine row to run continuously from one side of the
non-white artwork to the other. White source pixels are the only permitted row
breaks.

## Decision

### Continuous tone-modulated rows

- Place one sine row per screen band across the prepared page. A row is emitted
  wherever it intersects the prepared image rectangle and the source paper mask
  is non-white. Channel tone and cell occupancy never break the row.
- Drive tone through local angular frequency instead. Each row starts at a
  gentle carrier derived from `WavePeriodPitches`; higher separated channel
  coverage increases local frequency, which adds sinusoid arc length and thus
  effective ink coverage without a stipple mask.
- Integrate local frequency along the row to keep phase and path continuity.
  `Ink density gain` scales the requested coverage, `DotScale` and depth
  intensity control excursion, and frequency is bounded for stable geometry.
- Keep fixed production Wave angles C45/M67.5/Y22.5/K0, prepared-page bounds,
  cancellation, row/sample caps, and the existing G-code registration/audit
  path. Shared rotating-A continues to reject production Wave styles.

### Workspace Stipple removal

- Remove **Stipple dots** from `CmykWorkspaceViewModel.ScreenChoices`.
- Remove Stipple from supported workspace presets and reject it in workspace
  validation, preview, and export.
- Keep **Single-line TSP** and all other screens. Keep Stipple in
  `NativePlanning` for Python geometry parity; it is no longer a desktop
  workspace feature.

### Golden Sunset and reach limits

- The configured continuous-sine recipe uses `252 x 252 mm`, 6 mm margins,
  `5 mm` row spacing, 0.95 mm Tombow pens, C/M/Y/K weights
  `110/110/110/90%`, and ink density gain `98%`.
- A 260 mm square fits the visible draw circle but fails the reach audit at
  registration point `(-129.5, -127.0)` outside the 180 mm compensation
  radius. The 252 mm recipe passes and publishes four audited programs.

## Consequences

- Every plotted row is visibly continuous across the circular photo silhouette;
  only white source pixels interrupt it.
- Tone becomes wave-frequency texture rather than a dot mask. Horizontal color
  resolution is coarser than the rejected dither prototype, but the synthetic
  gradient comparison still beats the old fidelity Wave (`0.1403` versus
  `0.1859` mean coverage MAE).
- Existing presets selecting Stipple now reject explicitly rather than being
  silently changed.

## Verification

- Tests require every non-white row to span the full prepared artwork, verify
  a source-white stripe creates exactly two continuous runs per row, and retain
  channel-density, sine-depth, deterministic-seed, cancellation, preset, and
  fixed-angle checks.
- Workspace tests require Stipple to be absent and rejected while TSP remains.
- Interactive preview inspection confirmed unbroken wavy rows across the
  circular image.
- Complete Debug and Release suites pass `346/346`.

## Amendment

ADR-082 replaces the arc-length tone approximation with coverage-calibrated
frequency and tone-dependent amplitude. For a row whose channel-average tone
is below the physical single-row ink floor, deterministic whole-row gating may
omit that row; every emitted row remains continuous. ADR-082 also moves the
default Tombow pitch to `8 mm` and adds temporal coverage averaging to the
OpenGL preview.
