---
id: WSW-20261214-006
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - cmyk
  - shared-a
  - compensation
  - tests
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - shared-a
  - rotating-bed
  - row-locked-compensation
  - physical-validation-pending
related:
  - ADR-013
  - ADR-016
  - ADR-044
  - ADR-056
  - ADR-061
  - ADR-062
---

# Add native Converter V2 shared rotating-A CMYK G-code

## Summary

Converter V2 now generates an audited four-program CMYK set that shares one
coordinate-addressable rotating-A trajectory. Every program samples the same
`theta(paper X)` schedule while retaining its own screen angle, pen offset, and
raw or row-locked compensation map.

## Reason

A common page frame alone cannot prevent inks from receiving incompatible A
plans. The established Python contract selects one least-demanding trajectory
across all four channel contours and samples it by paper coordinate. The
native migration needed that set-level constructor and a prescribed-theta draw
path before physical overlay testing could exercise the native output.

## Implementation

- Added `SharedThetaSchedule` and `CmykSharedThetaScheduleBuilder` with
  Python-compatible longest-path guide selection, global extension, whole-turn
  normalization, peak/travel ranking, nine-decimal fingerprint payload, and
  binary-search paper-X sampling.
- Added guide-specific rTheta, DP, greedy, tangent, and fixed planning parity,
  including Python's no-prior-contour start semantics.
- Added `RThetaMotionSolver.PlanTravelTo(bedPoint, theta)` and
  `PlanDrawContourWithThetas`, retaining radius-aware feed and polar,
  compensation-variation, and schedule-step subdivision.
- Added `CmykSharedAGCodeGenerator` for ordinary screens with shared
  registration crosses, pen offsets, common frame/reach/reserve/planning
  radius, raw or per-angle row-locked compensation, internal audit, and
  publisher handoff.
- Extended the native G-code writer with an internal context for explicit
  schedule/frame/reserve/planning headers and registration comments while
  preserving the default outline writer.
- Extended publication to record and cross-check exact shared-trajectory
  evidence in the manifest.
- Rejected production Wave styles in the rotating set generator so they keep
  the accepted fixed parked-angle contract.
- Documented the physical overlay acceptance procedure without claiming it was
  performed.

## Verification

- Debug build: zero warnings and zero errors.
- Release build: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `272/272` passed.
- Shared schedule fingerprints and coordinates match Python
  `build_shared_theta_schedule` for rTheta, DP, greedy, tangent, and fixed
  guide modes.
- Focused Python shared-layer trajectory tests pass `5/5`.
- Generator tests cover audit-clean default output, classic C15/M75/Y0/K45
  screen angles, raw compensation, row-locked compensation, publication
  manifest evidence, production Wave rejection, cancellation, and four strict
  saved-G-code motion-guard passes.

## Struggles and rejected approaches

- Reusing the ordinary per-contour DP/greedy start state produced different
  shared fingerprints. The guide starts with no prior angle or machine pose in
  Python, so guide-specific nullable-context planning was added; rTheta
  already matched once given the same fresh solver state.
- Sharing only screen generator code was straightforward, but set identity
  failed when row-locked projections advertised different reserves. The set
  now computes one common maximum reserve and planning radius while retaining
  per-angle maps for motion and audit inversion.
- Letting production Wave screens use a shared rotating trajectory was
  rejected because ADR-016 accepts fixed parked angles for those screens.

## Risks and follow-up

- Physical four-pen overlay, corner-cross residuals, ink spread, and bed
  following remain unverified on paper.
- Large screened sets have not been profiled end-to-end; all four trajectories
  are planned synchronously and use the existing compensation subdivision cap.
- The native manifest keeps its version-1 shape and adds optional trajectory
  evidence rather than claiming Python's version-7 document schema.

## Files

- `v2/src/ConverterV2.NativePlanning/SharedThetaSchedule.cs`: schedule model,
  Python-compatible guide selection, fingerprinting, and sampling.
- `v2/src/ConverterV2.NativePlanning/CmykSharedAGCodeGenerator.cs`: four-set
  generation, compensation, motion events, G-code, audit, and publisher handoff.
- `v2/src/ConverterV2.NativePlanning/RThetaMotionSolver.cs`: forced-angle
  travel, prescribed-theta drawing, and shared subdivision.
- `v2/src/ConverterV2.NativePlanning/DpGreedyThetaResolver.cs`: guide-context
  rTheta/DP/greedy/tangent/fixed planning parity.
- `v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs`: explicit G-code
  header and registration context.
- `v2/src/ConverterV2.NativePlanning/CmykSetModels.cs` and
  `CmykSetPublisher.cs`: trajectory evidence publication.
- `v2/src/ConverterV2.NativePlanning/CmykRegistrationGeometry.cs`: shared
  registration-cross construction reused by fixed and rotating generators.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: status update.
- `v2/tests/ConverterV2.Tests/SharedThetaScheduleTests.cs`: Python schedule
  parity.
- `v2/tests/ConverterV2.Tests/CmykSharedAGCodeGeneratorTests.cs`: generator,
  compensation, audit, publication, cancellation, and motion-guard coverage.
- `docs/decisions/ADR-062-native-cmyk-shared-rotating-a-gcode.md`: decision.
- Architecture, interface, test, roadmap, software, and V2 documents.
