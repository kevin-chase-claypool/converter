---
id: WSW-20261215-012
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs
  - v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs
  - v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs
  - v2/src/ConverterV2.NativePlanning/CmykSharedAGCodeGenerator.cs
  - v2/src/ConverterV2.NativePlanning/CmykSharedATrajectoryAuditor.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetAuditor.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetModels.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetPublisher.cs
  - v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs
  - v2/src/ConverterV2.NativePlanning/RThetaMotionSolver.cs
  - v2/src/ConverterV2.NativePlanning/SharedThetaSchedule.cs
  - v2/tests/ConverterV2.Tests/CmykSharedAGCodeGeneratorTests.cs
  - v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs
  - v2/tests/ConverterV2.Tests/CmykWorkspacePresetTests.cs
tags:
  - converter-v2
  - cmyk
  - shared-a
  - registration
  - wave
  - pointwise-audit
  - physical-evidence
related:
  - ADR-013
  - ADR-016
  - ADR-056
  - ADR-062
  - ADR-095
  - ADR-097
  - WSW-20261215-009
---

# Restore one pointwise A trajectory for every CMYK workspace style

## Summary

Converter V2 again gives all four CMYK workspace files one shared
coordinate-addressable A trajectory, including every production Wave style.
The release audit now reads every emitted drawing move back and verifies its
actual A value against that exact common schedule before generation or
publication can succeed.

## Reason

The untracked `samples/gcode/fam3` set came from the cumulative fixed-angle
path. Its three nonzero programs commanded different real A starts:
Yellow `270.7479`, Cyan `541.4958`, and Magenta `812.2437` motor degrees;
Black commanded `0`. Those files had a common software page frame and
registration audit, but they did not share the A axis trajectory.

The owner printed Yellow, then Cyan, then Magenta. Each later image appeared
less centered, with drift, and the owner stopped the multihour print. This
reproduced the earlier failure mode that the shared-A contract exists to
prevent.

Testing the audit also exposed a deeper gap in the old native shared-A
generator: it sampled A at contour vertices and linearly interpolated between
them. Long Wave moves crossed shared-schedule knots, so intermediate emitted A
values could deviate from the set-wide A(X) function by tens of degrees.
Dense Wave guide knots were sometimes only micrometres apart, creating a
steep, numerically ill-conditioned A curve.

## Implementation

- Route every CMYK workspace style through `CmykSharedAGCodeGenerator`. The
  fixed-angle generator remains an internal/low-level parity API and is not a
  desktop workspace choice.
- Present only **Shared rotating A**, normalize legacy fixed-angle presets to
  it, and keep the existing raw-compensation workspace behavior.
- Permit the Wave screens in the shared-A generator and preview. Their screen
  angles remain style-specific; `waves_color` keeps its machine-Y complements.
- Stabilize dense shared schedules by resampling them onto a coordinate grid
  with at least `0.25 mm` spacing when a raw interval would be narrower.
- Split every emitted draw segment at shared-schedule knots before
  polar/compensation/step subdivision. A now follows one linear schedule
  interval throughout an emitted move.
- Emit shared-A movement coordinates and motor A with six decimal places while
  keeping the other native writers at four.
- Add `CmykSharedATrajectoryAuditor`. The generator checks every planned
  pen-down/draw paper point against the exact schedule within `0.01` degree and
  records each program's draw count plus SHA-256 of its expected six-decimal
  motor-A sequence. The auditor then parses every G1 movement made while
  pen-down and requires the actual count/hash to match that plan exactly.
- Pass the planned evidence with the exact `SharedThetaSchedule` through
  generation and publication, record `shared_a_trajectory_pointwise` in
  `auditScope`, and record draw counts/A-sequence hashes as
  `sharedAProgramEvidence` in the manifest.

## Verification

- The fam3 G-code audit independently confirmed real A starts of Black `0`,
  Yellow `270.7479`, Cyan `541.4958`, and Magenta `812.2437` motor degrees.
- The new pointwise auditor passes old shared-A ordinary fixtures, raw and
  row-locked compensation fixtures, and all four production Wave families.
- A test that mutates one emitted Magenta drawing A word by `1.0` motor degree
  is rejected before publication.
- Workspace tests prove all screen choices keep Shared rotating A, legacy
  fixed presets normalize to it, and a full `waves_color` export produces four
  matching `shared-a-*` files plus pointwise audit manifest evidence.
- A new Golden Sunset/fam3 set was generated with the production `177.8 mm`
  reach, `745e3d264cc5` compensation profile, `4 mm` lattice, and `0.95 mm`
  pen. All four programs carry `shared-a-bf803e9d560f`; independent parsing
  reproduces every manifest A-sequence hash and
  `tools/check_gcode_motion.py --strict` passes all four files.
- Debug suite: `381/381` passed. Debug build: zero warnings, zero errors.
- Release suite: `381/381` passed. Release build: zero warnings, zero errors.

## Struggles and rejected approaches

- Keeping cumulative fixed parked angles was rejected: by construction the
  four files use different A values and bed poses, and the physical fam3 run
  showed the resulting drift.
- Sharing only the page center, registration crosses, or schedule label was
  rejected because it did not prove the actual A commands followed the same
  function.
- Auditing only headers or original contour vertices was rejected because the
  old generator could emit a different A on an intermediate long Wave move.
- Raising the audit tolerance was rejected. The fix was to make the emitted
  schedule numerically stable and to split at its knots, not to accept the
  observed deviation.
- Recovering paper X by inverting production bed compensation was rejected as
  the exact A-sequence proof. The measured field uses local-neighbour spatial
  fits whose inverse is not unique near steep/discontinuous regions; the
  production-profile probe produced false A mismatches even though planned
  and emitted A were correct. Planned paper-point validation plus an exact
  emitted-A sequence hash proves the relevant contract without relying on
  that inverse. Registration recovery still uses its existing tolerant
  compensation inversion.

## Risks and follow-up

- A fresh four-pen print after one `G65 P113`, without moving or re-registering
  the sheet, is still the physical overlay check. The software gate cannot
  prove paper registration, bed center, mechanical A following, ink spread, or
  paper stability.
- Shared rotating-A output can have more G1 draw vertices where schedule knots
  fall inside long Wave segments. Print time and file size should be recorded
  on the next physical run.
- Existing fam3 files are historical failed output and were left untouched.
  They must not be printed as the corrected set. The replacement generated
  during this session is in `samples/gcode/fam3-shared-a/`.

## Files

- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs` and
  `CmykWorkspaceViewModel.PresetControls.cs`: shared-only workspace motion and
  legacy preset normalization.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: allow all
  Wave styles through the shared-A export path while retaining the internal
  fixed generator for direct parity callers.
- `v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs` and
  `CmykScreenPreviewGenerator.cs`: shared Wave angle resolution and preview.
- `v2/src/ConverterV2.NativePlanning/CmykSharedAGCodeGenerator.cs`,
  `SharedThetaSchedule.cs`, `RThetaMotionSolver.cs`, and
  `NativeGCodeWriter.cs`: stable schedule grid, knot-aligned draw planning,
  and six-decimal shared-A output.
- `v2/src/ConverterV2.NativePlanning/CmykSharedATrajectoryAuditor.cs`,
  `CmykSetAuditor.cs`, `CmykSetModels.cs`, `CmykSetPublisher.cs`, and
  `NativeGCodeWriter.cs`: planned/emitted A-sequence verification, precision,
  and publication evidence.
- `v2/tests/ConverterV2.Tests/CmykSharedAGCodeGeneratorTests.cs`,
  `CmykWorkspaceTests.cs`, and `CmykWorkspacePresetTests.cs`: regression
  coverage for Wave sharing, mutation rejection, workspace routing, and full
  export.
- `v2/README.md`, `software/README.md`, architecture, integration, test-plan,
  roadmap, engineering-log, and ADR records: current contract and evidence.
