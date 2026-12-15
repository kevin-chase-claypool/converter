# ADR-085: Use a 14-inch drawable envelope and calibrate dense-pitch CMYK sine density

> Updated by ADR-088: the 14-inch envelope and phase-locked shared carrier
> remain accepted. The independent row phases, row-local phase warp, angle
> staggering, and extra dense-pitch gain described below were rejected. The
> measured coverage curve now supplies the 4 mm tone response directly.

- Status: accepted
- Date: 2026-12-14
- Amends: ADR-081, ADR-084
- Related: ADR-078, ADR-079, ADR-082, ADR-083

## Context

The operator corrected the printable/drawable boundary from 14.5 inches to
14.0 inches. The existing shared preview guides and workspace planning reach
used 14.5 inches (`184.15 mm` radius).

The approved Golden Sunset `waves_color` recipe was calibrated at a 5 mm paper
pitch. When the same 98% fidelity-density recipe is run at 3 mm, the 0.95 mm
Tombow stroke occupies a larger fraction of each pitch. A measured 3 mm
comparison against the separated target showed excess ink and a higher blurred
RGB error, so carrying the 5 mm density gain unchanged did not preserve the
calibrated color response.

## Decision

### Drawable envelope

- Set `PlotterMachineGeometry.DrawAreaDiameterInches` to `14.0`
  (`355.6 mm` diameter, `177.8 mm` radius). The OpenGL guide, paper disc,
  preview/export planning reach, and legend all derive from or match this
  value.
- Keep the existing 368 mm stock compensation profile. Its declared
  `184.15 mm` coverage still describes where the compensation field is
  defined; the workspace now clips and guards against the lower `177.8 mm`
  machine reach.
- Reserve the profile's maximum compensation and half the configured pen
  width before clipping. With the default `1.141625 mm` reserve, `0.95 mm`
  Tombow pen radius, and `177.8 mm` reach, preview and export share a
  `176.183 mm` planning radius.

### Dense-pitch sine calibration

- Retain the measured `0.19` reference pen ratio (`0.95 mm / 5 mm`) and its
  coverage-curve inversion.
- Scale the nominal fidelity density by
  `clamp(1 - 1.45 * max(0, penRatio - 0.19), 0.65, 1.0)`. At 3 mm with the
  Tombow pen this is about `0.816`, mapping the configured 98% recipe to the
  measured optimum near 80% effective density. The 5 mm calibration is
  unchanged.
- Apply effective density in low-tone row gating and return a neutral gain of
  `1.0` when the separated target is at or below the single-stroke floor,
  avoiding an accidental 10% density clamp.
- Decorate adjacent `waves_color` rows with golden-ratio phase offsets,
  including the carrier-frequency variation, so crests and troughs do not line
  up into vertical bands.
- Keep dense rows visibly sinusoidal by raising the minimum calibrated
  amplitude ratio from `0.06` to `0.16`.
- Apply a bounded, per-row carrier phase warp driven by
  `WaveFrequencyVariation`. Each row uses a different warp cycle count and
  phase, with a zero-at-edge envelope, so adjacent sinusoids bend
  independently through the image without breaking or shifting any row
  baseline.
- Preserve the established C45/M67.5/Y22.5/K0 Wave angle map. Staggering the
  screen angles was tested and rejected because it only changed horizontal
  striation into diagonal striation.

## Consequences

- The preview legend and green boundary show 14.0 in / 355.6 mm.
- The workspace and native CMYK clips shrink from `182.533 mm` to
  `176.183 mm`; exported ink envelopes must stay within `177.8 mm`.
- Dense pitches retain continuous sine rows and calibrated photo color while
  avoiding the washed-out color produced when the 5 mm effective density is
  applied unchanged at 3 mm.
- Rows still follow the physical paper pitch, but their independent phase
  warps prevent the parallel crests that read as straight striations.
- `Screen pitch (paper mm)` remains a paper-space control and the workspace
  default remains `5 mm`; this decision calibrates the user-selected 3 mm case
  without changing the default preset.
- Physical four-pen overlay validation remains open.

## Verification

- Geometry and CMYK workspace tests assert 14.0 in / 355.6 mm, the
  `177.8 mm` reach, and the `176.183 mm` planning radius.
- The dense-pitch coverage regression checks low- and mid-tone response at
  3 mm with the configured 98% recipe. Separate regressions verify decorrelated
  row phases, non-flat low-tone sine excursion, and non-identical mid-row
  phase warps without row breaks.
- Complete Debug and Release suites pass `357/357`.
- The WPF/OpenGL runtime probe passes on the AMD Radeon 880M with 16/16
  temporal samples and `NoError`.
- The 512 px, 3 mm, Manual 200% Golden Sunset color check measures effective
  coverage C/M/Y/K `0.166 / 0.535 / 0.585 / 0.305` versus the separated target
  `0.107 / 0.496 / 0.579 / 0.316`; a 3 px/mm low-pass check gives RGB
  correlations `0.814 / 0.902 / 0.933` and MAE `0.115 / 0.085 / 0.070` at
  3 / 6 / 12 px blur. This improves the balanced error over the uncorrected
  3 mm density.
- The fresh Manual 160% / 3 mm export publishes four programs with 777 marks
  and 538,599 points. Configured-reach motion analysis reports zero problems;
  maximum ink envelopes are `177.028 / 176.990 / 176.950 / 176.875 mm` for
  K/C/M/Y, all inside `177.8 mm`.
