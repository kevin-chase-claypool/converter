# ADR-095: Always use cumulative fixed parked angles in the CMYK workspace

- Status: superseded by ADR-097
- Date: 2026-12-15
- Amends: ADR-062, ADR-091
- Related: ADR-056, ADR-085, ADR-094

> Superseded 2026-12-15 by ADR-097 after the physical fam3 print showed
> registration drift between Yellow, Cyan, and Magenta. Per-ink parked angles
> did not satisfy the required common A trajectory.

## Context

ADR-091 introduced the shared `X0 Y0 A0` origin, one initial parked tilt, and
X/Y-only post-tilt motion for Wave screens. Non-Wave screens could still switch
the desktop workspace to shared rotating-A motion, and the fixed-angle
generator used a different bed-angle map for ordinary patterns.

The operator established that the cumulative parked-angle methodology is
mandatory for all CMYK output: every program must share the same `A0` origin,
use one in-place bed tilt when nonzero, and never turn A during travel or
drawing.

## Decision

- The CMYK workspace always uses `CmykFixedAngleGCodeGenerator`. Shared
  rotating-A and row-locked compensation are not selectable or routable from
  the desktop workspace.
- Every fixed-angle screen style uses the same cumulative parked bed angles:
  Cyan `45°` (motor `541.4958`), Magenta `67.5°` (`812.2437`), Yellow `22.5°`
  (`270.7479`), and Black `0°` (no tilt; motor `0`). Successive colors
  therefore step by `22.5°`, with Black as the delegated no-tilt program.
- Screen orientation remains style-specific: ordinary patterns retain their
  existing screen angles, Wave styles retain their Wave maps, and
  `waves_color` retains machine-Y complements so X carries sinusoid amplitude
  and Y carries row travel.
- Every workspace program emits the identical `G1 X0 Y0 A0` origin, at most
  one initial tilt at `X0 Y0`, and no further A words in travel, drawing, or
  `G53` park commands.
- Legacy workspace presets carrying shared rotating-A or row-locked settings
  normalize to fixed parked angles with row-locked compensation disabled.
  `CmykSharedAGCodeGenerator` remains an internal native parity API for
  existing parity tests but is no longer a desktop workflow route.

## Consequences

- Overlay registration now has one invariant angle contract across every CMYK
  screen style: common origin, cumulative `22.5°` bed tilts, one no-tilt file,
  and stationary A after the tilt.
- Moving-A workspace workflows are no longer available. Direct native parity
  consumers can still call the low-level generator.
- Non-Wave patterns retain their own screen orientation angles while using the
  same bed-tilt schedule.

## Verification

- A theory generates all eleven production screen styles and verifies bed
  angles C45/M67.5/Y22.5/K0, common `G1 X0 Y0 A0`, one tilt for the three
  nonzero channels, and no later A words.
- Workspace tests verify a single disabled fixed motion choice, ignored
  shared-A selection attempts, disabled row-locked compensation, and
  normalization of legacy shared-A presets.
- Debug and Release suites pass `378/378`; Release build has zero warnings and
  zero errors.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs`
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`
- Current-state workflow, fixed-angle, shared-A, separation, and README docs.
