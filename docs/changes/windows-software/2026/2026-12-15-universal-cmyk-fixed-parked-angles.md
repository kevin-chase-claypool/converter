---
id: WSW-20261215-009
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - fixed-angle-gcode
  - workspace-ui
  - presets
  - tests
tags:
  - converter-v2
  - cmyk
  - fixed-angle
  - cumulative-angles
  - shared-origin
  - parked-a
  - presets
  - tests
related:
  - ADR-056
  - ADR-062
  - ADR-085
  - ADR-091
  - ADR-094
  - ADR-095
  - WSW-20261215-008
---

# Make cumulative fixed parked angles universal for CMYK

## Summary

Every CMYK workspace screen style now uses the shared `X0 Y0 A0` origin, one
initial cumulative-22.5-degree bed tilt, and X/Y-only motion afterward. Black
is always the no-tilt program.

## Reason

The operator confirmed that the angle methodology verified in the fam3 set is
a permanent CMYK requirement. Previously, non-Wave screens could switch back
to shared rotating-A motion and used different fixed bed-angle defaults.

## Implementation

- Make fixed parked angles the only workspace motion choice; disable the Bed
  motion selector and row-locked compensation controls.
- Force `CmykWorkspaceMotionMode.FixedAngle` in settings creation and normalize
  legacy shared-A presets to fixed motion on apply.
- Use cumulative bed angles C45/M67.5/Y22.5/K0 in the fixed-angle generator
  for all eleven production screen styles. Black remains at A0 with no second
  tilt command.
- Keep pattern screen orientations style-specific: ordinary patterns retain
  their prior screen orientations, other Wave modes retain matching angles,
  and `waves_color` retains machine-Y complements.
- Keep `CmykSharedAGCodeGenerator` as a low-level native parity API, but stop
  exposing it through the desktop workspace.

## Verification

- New generator theory covers all eleven production styles: bed angles are
  C45/M67.5/Y22.5/K0, every program starts with `G1 X0 Y0 A0`, Cyan, Magenta,
  and Yellow each have one in-place initial tilt, Black has none, and no later
  A motion exists.
- Workspace tests verify one fixed motion choice, ignored attempts to select
  shared A, disabled row-locked compensation, and normalization of legacy
  shared-A presets.
- Debug and Release suites pass `378/378`; Release build has zero warnings and
  zero errors.

## Struggles and rejected approaches

- Retaining shared rotating-A for non-Wave screen styles was rejected because
  it violates the operator's always-on CMYK angle contract.
- Changing ordinary pattern screen orientations was rejected because the
  requirement fixes the bed tilt schedule and common origin; pattern-specific
  screen geometry remains unchanged.
- Deleting the low-level shared-A generator was rejected because existing
  native/Python parity tests still exercise that isolated capability.

## Risks and follow-up

- Workspace users can no longer generate moving-A CMYK programs.
- Physical print validation remains waived/not planned by the operator;
  software checks are the accepted validation basis.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs`
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`
- ADR-062, ADR-091, ADR-095, architecture docs, READMEs, roadmap, engineering
  log, and generated indexes.
