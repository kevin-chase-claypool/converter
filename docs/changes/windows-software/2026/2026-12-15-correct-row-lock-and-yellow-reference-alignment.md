---
id: WSW-20261215-015
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
components:
  - v2/src/ConverterV2.NativePlanning/RowLockedBedCompensation.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetModels.cs
  - v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs
  - v2/src/ConverterV2.Host/Services/CmykPenAlignmentMeasurementService.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.RegistrationControls.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - software/converter_core/bed_compensation.py
  - v2/tests/ConverterV2.Tests/BedCompensationProfileTests.cs
  - v2/tests/ConverterV2.Tests/CmykPenAlignmentImportTests.cs
  - v2/tests/ConverterV2.Tests/NativePlannerBackendTests.cs
  - software/tests/test_bed_compensation.py
tags:
  - converter-v2
  - cmyk
  - row-lock
  - bed-compensation
  - pen-offset
  - alignment
  - fixed-angle
  - yellow-reference
  - physical-validation-pending
status: verified
related:
  - ADR-009
  - ADR-070
  - ADR-098
  - ADR-100
  - WSW-20261215-013
  - WSW-20261215-014
---

# Correct row-lock projection and fixed-angle pen alignment

## Summary

Two converter defects that could displace CMYK layers were corrected:

1. Row-locked bed compensation used the wrong screen-basis handedness in V2
   and, in both V2 C# and V1 Python, interpolated screen components without
   reconstructing them back to bed XY before applying the bed-angle rotation.
   The row-common displacement was therefore rotated in the wrong direction.
2. Imported A0 pen-alignment measurements were only sign-negated. Fixed-angle
   passes rotate paper offsets by each ink's parked bed angle, so a calibrated
   offset could still leave up to a pen-width residual. Import now supports
   **yellow as the physical reference** for the production Y-C-M-K print order
   while retaining legacy cyan-reference files.

The saved Golden Sunset cyan/yellow programs were independently recovered
through their declared fixed tilts, compensation, and camera transform. Their
G-code transforms and page corners were correct, but the physical cyan pass
was displaced by about `5 mm` along machine Y relative to the yellow pass.
That remaining displacement is a physical pen-tip/seat offset and requires one
small alignment-cross calibration, not another full yellow print.

## Reason

- `RowLockedBedCompensation` averaged the full correction in bed coordinates
  but then stored `R(-screenAngle) * correction` under a bed-correction name.
  `Correction` rotated those screen components by the bed angle only, omitting
  the required `R(screenAngle)` reconstruction. V2 also sampled with
  `-screenAngle` even though its Y-up paper rows use `+screenAngle`; V1 Python
  rows use `-screenAngle` because of its Y flip.
- `CmykPenAlignmentMeasurementService.ToCorrections` computed `O = -D` for all
  fixed angles. At bed angle `theta`, the A0 machine-frame tip displacement
  appears in the paper frame as `R(-theta) D`, so the correction must be
  `O = -R(-theta) D`.
- The operator's guaranteed registration order is
  **Yellow -> Cyan -> Magenta -> Black**. Yellow is the first pass and the
  physical P100 reference; forcing cyan to remain zero made that workflow
  impossible to calibrate correctly.

## Implementation

- Compute row-lock in bed coordinates using the coordinate-correct screen
  handedness, average the full bed correction across the perpendicular at
  each along-row position, represent the averaged vector in the screen basis
  for interpolation, subtract the deterministic common-domain mean, reconstruct
  it to bed XY with `R(screenAngle)`, and then rotate by the bed angle.
- Apply the corresponding V1 Python correction with its flipped-Y row
  convention (`-screen_angle`), preserving V1/V2 behavior without importing
  the wrong handedness.
- Support `referenceChannel` values `"yellow"` and legacy `"cyan"` in the
  version-1 alignment document. The selected reference must measure `0,0`;
  every other channel is converted with `O = -R(-theta) D` using the
  authoritative fixed parked angles C45/M67.5/Y22.5/K0.
- Apply all four imported correction pairs, including cyan when yellow is the
  reference, and report the reference channel in the workspace status.
- Update the import help text and parity baseline.

## Verification

- Red-before-fix regressions proved the old row-lock output failed the
  screen-to-bed affine round-trip and the old importer left a `0.4256 mm`
  residual in the checked fixture.
- Corrected fixture output is `max 0.500 mm`, row-common correction
  `(0.075, 0.075) mm`, projection fingerprint `1e890401e81b`, and set
  fingerprint `671267b0e6b1`.
- Corrected production row-common maxima are C `0.695`, M `0.900`, Y `0.435`,
  and K `0.531 mm`. The common `1.142 mm` reach reserve still covers them.
- Fixed-angle round-trip tests cancel the A0 machine-frame tip displacement at
  every channel's parked angle; yellow-reference import keeps yellow at zero
  and populates cyan correctly.
- V2 Debug and Release suites pass `404/404`; the relevant V1 Python suites
  pass `245` tests across bed compensation, rotating Wave rows, CMYK tab,
  G-code overlay, program identity, contour order, and Wave spacing.
- Photo audit evidence is recorded in
  `docs/report/lab-notes/2026-12-15-cmyk-yellow-cyan-drift-photo-audit.md`.

## Struggles and rejected approaches

- Simply zeroing P100 or adding a larger common translation was rejected.
  The measured residual is channel-specific and lies along the cyan pass's
  machine-Y row travel.
- Treating A0 pen displacement as paper-space displacement was rejected;
  fixed parked angles rotate a machine tip offset into each channel's paper
  frame.
- Replacing the full row-common vector with only its along-row scalar was
  rejected because ADR-009 retains the complete averaged vector; the defect
  was the missing screen-to-bed reconstruction, not averaging the full field.
- Using another full portrait as an alignment coupon was rejected. The
  existing five-cross, 10 mm-arm `cmyk-pen-alignment.gcode` uses negligible
  ink and directly isolates pen-tip displacement.
- Changing every channel to cyan reference was rejected because the operator's
  actual production order is Y-C-M-K and P100 is registered with yellow.

## Risks and follow-up

- Software cannot infer a physical pen-tip offset without measurement. One
  A0 cross coupon run with yellow (reference), cyan, magenta, and black is
  still required before the next full portrait.
- The photo audit measured a dominant cyan-vs-yellow machine-Y offset near
  `-5 mm`. That estimate localizes the cause and signs, but the calibration
  coupon should provide the final offsets for all non-yellow pens.
- Row locking still intentionally removes common translation and cannot make
  different screen angles overlap pointwise. Fixed-tilt and row-direction
  math are now exact; local row-common compensation differences remain limited
  to the measured profile.
- Existing Golden Sunset `fam4` files were generated before these fixes and
  use a 3.0 mm pitch, not the currently loaded 4 mm / 152% preset. Regenerate
  from the corrected build and calibrated offsets; do not print the old set.
- Calibrated cross-repeatability and final four-pass paper acceptance remain
  physical checks.

## Files

- `v2/src/ConverterV2.NativePlanning/RowLockedBedCompensation.cs`,
  `CmykSetModels.cs`, `CmykScreenAngles.cs`.
- `v2/src/ConverterV2.Host/Services/CmykPenAlignmentMeasurementService.cs`,
  `ViewModels/CmykWorkspaceViewModel.RegistrationControls.cs`,
  `MainWindow.xaml`.
- `software/converter_core/bed_compensation.py`.
- V2 and V1 regression tests plus regenerated Python parity baseline.
- ADR-100, this change note, the dated photo-audit lab note, and current-state
  architecture/workflow/interface/test/README updates.
