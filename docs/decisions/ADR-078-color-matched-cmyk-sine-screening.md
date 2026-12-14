# ADR-078: Add coverage-matched CMYK sine screening

- Status: accepted
- Date: 2026-12-14
- Amended by: ADR-079
- Related: ADR-015, ADR-016, ADR-053, ADR-061, ADR-073

## Context

The native CMYK workspace reproduced Converter V1's Wave styles, including
`waves_fidelity`, for Python geometry parity. Those screens were designed
primarily around visible sinusoidal waveform structure. In a 3 mm row band
with a 0.95 mm Tombow pen, their shared scene-tone row-retention rules
underprinted magenta and yellow and grouped retained rows into coarse dark
blocks. Measured against the separated ink targets on the Golden Sunset
portrait, the default 3 mm fidelity screen had mean coverage error `0.2030`
and coarse composite RGB error `0.2320`.

Simply changing separation weights cannot fix this: the screen's actual
per-channel ink coverage is not following the coverage requested by the color
separator. Altering the existing fidelity algorithm would also break the
documented Python geometry oracle.

## Decision

Add a separate native-only `CmykWaveScreen`-family style named `waves_color`,
presented as **Wave - photo color match**, and select it by default in the
CMYK workspace. Keep every Python-compatible Wave style unchanged.

### Parallel sine bands

- Derive the number of parallel tracks per row band from spacing and the
  paper-space pen-plus-allowance clearance. At the default 3 mm spacing and
  0.95 mm pen this gives three parallel 1 mm tracks per band.
- Give every candidate track the same scene-depth-driven sinusoid displacement
  at each X sample. Selected tracks are translated copies of one waveform, so
  they retain their sine shape and constant separation instead of colliding
  and being flattened by the fixed-baseline solver.
- Keep `DotScale` as wave depth, period as wavelength, frequency/period
  variation as carrier shaping, and `Ink density gain` as a final coverage
  multiplier.

### Channel-coverage selection

- Sample each channel's separated coverage in small cells in the screen frame.
  A deterministic seeded 8x8 ordered threshold retains that fraction of
  tracks; cyan, magenta, yellow, and black therefore follow their own tone
  fields rather than a shared scene-tone probability.
- Calibrate nominal row coverage for the round-cap sine arc and the default
  0.95 mm / 1 mm track lattice. At the default settings this maps the
  separated channel tone directly onto rendered ink area.
- Retain paper-mask gating, minimum tone/length, cancellation, row/sample
  bounds, deterministic output, and fixed production Wave angles
  C45/M67.5/Y22.5/K0.

### Preview and integration

- Preview and both G-code routes consume the same screen marks. The style
  remains fixed-angle; shared rotating-A rejects it through the existing
  production Wave rule.
- Give only this style an 8,000-mark-per-ink preview budget because a
  three-track bundle creates more marks than a single coarse fidelity row.
  Export is not truncated by that preview budget.
- Persist `waves_color` in existing schema-version-1 workspace presets; it is
  native-only and has no Python screen equivalent.

## Consequences

- On the Golden Sunset reference photo at identical separation and 3 mm
  spacing, four-pixel block RGB MAE improves from `0.2320` to `0.0776`,
  eight-pixel block RGB MAE from `0.1964` to `0.0420`, and mean ink coverage
  MAE from `0.2030` to `0.0876`.
- The image reads as sinusoidal linework rather than a continuous-tone
  photograph; dark areas contain more parallel tracks and light areas retain
  open paper.
- The default uses more marks and drawing length than the old coarse Wave
  baseline. Users who prefer the original behavior can still select the
  Python-compatible Wave modes.
- Software composite and GDI coverage measurements do not model felt-tip
  spread, paper absorption, pressure, or layer drying. Physical four-pen
  overlay validation remains required.
- This is a screen-specific improvement, not a promise of exact photographic
  color under non-ideal process inks. Exact color requires an appropriate
  measured ink profile and physical calibration.

## Verification

- Focused tests verify channel-tone response, visible sine depth,
  deterministic seeded dithering, cancellation, synthetic full-color
  coverage improvement over `waves_fidelity`, production angle routing,
  fixed-angle strict-motion G-code, preset round-trip, and the 8,000-mark
  preview budget.
- Debug and Release builds pass with zero warnings or errors; both complete
  suites pass `341/341`.
- The WPF/OpenGL runtime render probe continues to pass on the AMD Radeon 880M.
- Interactive inspection of the Golden Sunset photo with the new default
  confirmed a recognizable upright subtractive preview. Export published four
  audited programs with `passed=true` in the manifest.

## Amendment

ADR-079 supersedes the dither-selected parallel-track model and workspace
screen list described above. The error metrics in this ADR remain the record
of the first prototype; they were deliberately traded for visibly continuous
frequency-modulated sine rows after operator inspection.
