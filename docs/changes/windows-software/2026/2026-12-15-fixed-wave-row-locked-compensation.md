---
id: WSW-20261215-013
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
components:
  - v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs
  - v2/src/ConverterV2.NativePlanning/CmykRegistrationAuditor.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetModels.cs
  - v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs
  - v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs
  - v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs
  - v2/tests/ConverterV2.Tests/CmykWorkspacePresetTests.cs
tags:
  - converter-v2
  - cmyk
  - wave
  - fixed-angle
  - row-locked-compensation
  - registration
  - machine-axis-roles
status: verified
related:
  - ADR-013
  - ADR-016
  - ADR-091
  - ADR-095
  - ADR-098
  - WSW-20261215-009
  - WSW-20261215-010
---

# Row-lock compensation for fixed-angle CMYK Wave sets

## Summary

Converter V2 now applies row-locked compensation by default to the fixed-tilt
Wave styles. The fixed tilts remain unchanged: each parked angle maps its
ink's row progression to machine Y and sinusoid amplitude to machine X.
Compensation projected onto those rows has its common XY translation removed,
so P100 alone owns image centering.

## Reason

The fam3 output used the correct fixed tilts and machine-axis roles, but its
header recorded the **raw** full spatial compensation field. Raw compensation
contains per-angle mean translations. Those mean shifts moved each ink's whole
image differently, matching the reported Yellow -> Cyan -> Magenta centering
drift even though the paper-frame registration crosses were mathematically
identical.

The Python Wave workflow already uses a row-locked projection for fixed parked
angles. V2's fixed-angle generator rejected row-locked compensation, creating
the divergence. Replacing the tilts with shared rotating A would fix neither
the registration frame nor the axis-role requirement.

## Implementation

- Fixed-angle Wave workspace defaults now enable row-locked compensation and
  allow an explicit diagnostic opt-out. Applying a Wave preset restores row
  locking; ordinary patterns do not enable it.
- `CmykFixedAngleGCodeGenerator` builds one row-locked projection per channel
  from the channel's paper screen angle and fixed bed angle.
- The maximum reach reserve across the four projections is used for the common
  planning radius and headers.
- The generator passes expected screen and fixed-bed angle maps into the set
  auditor, which reconstructs the exact same one-angle projection for each
  registration audit.
- Row-locked headers record the full profile fingerprint, projection maximum,
  row angle, and `0,0` shared translation.
- The axis-role regression is retained: Wave rows must span machine Y and
  amplitude must remain on machine X.

## Verification

- A non-identity compensation-fixture test generates all four fixed
  `waves_color` files, passes registration inversion, and verifies unique row
  angles, row-locked headers, zero shared translation, and fixed bed angles
  `C45 / M67.5 / Y22.5 / K0`.
- Workspace tests verify Wave rows default on, ordinary patterns keep the
  option disabled, a diagnostic Wave opt-out is possible, requests carry the
  selection, and presets restore it.
- The complete Converter V2 suite passes `396/396` in both Debug and Release;
  both builds have zero warnings and zero errors.
- A production-profile fam3 regeneration in
  `samples/gcode/fam3-fixed-rowlocked/` contains four six-decimal fixed-tilt
  programs with row angles C45 / M22.5 / Y67.5 / K90 and shared translation
  `0,0`. All four pass `tools/check_gcode_motion.py --strict`.

## Struggles and rejected approaches

- Forcing one shared rotating-A trajectory was rejected because it destroys
  the required X=amplitude, Y=row axis roles.
- Keeping raw compensation was rejected because it lets a stale or fitted
  compensation profile independently translate each parked layer.
- Changing the fixed tilts was rejected: their sums with the paper screen
  angles are the kinematics that produce the machine-axis roles.
- Treating software corner-cross agreement as physical proof was rejected.
  Registration crosses prove the rigid transform; P100 and compensation-frame
  ownership still govern the physical center.

## Risks and follow-up

- A physical four-pass print after one `G65 P113` remains the acceptance test.
  The controller must be running one chosen P100 registration frame; changes
  to `axis_center_correction_x/y` require rechecking residual compensation.
- Row locking removes common translation but cannot remove bed runout,
  extrapolated calibration error, or residual non-translational field error.
- The diagnostic raw mode remains available and can reintroduce centering
  drift; use it only for an A/B measurement.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`,
  `CmykRegistrationAuditor.cs`, and `CmykSetModels.cs`: per-channel row-locked
  projection, common reserve, fixed-angle evidence, and audit reconstruction.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs` and
  `CmykWorkspaceViewModel.PresetControls.cs`: Wave default, opt-out, and
  preset normalization.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: permit
  row-locked compensation on fixed Wave exports.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`,
  `CmykWorkspaceTests.cs`, and `CmykWorkspacePresetTests.cs`: regression and
  export coverage.
- `v2/README.md`, `software/README.md`, architecture, interface, test-plan,
  roadmap, engineering-log, and ADR records: current contract and evidence.
