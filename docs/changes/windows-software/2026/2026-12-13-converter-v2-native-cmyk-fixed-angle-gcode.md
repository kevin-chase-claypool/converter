---
id: WSW-20261213-029
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - native-planner
  - cmyk
  - gcode
  - registration
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - fixed-angle
  - registration-crosses
  - transactional-publication
related:
  - ADR-052
  - ADR-055
  - ADR-056
---

# Add native Converter V2 fixed-angle CMYK G-code

## Summary

Converter V2 now converts four native rectilinear CMYK screens into one
audit-compatible fixed-angle program set. Each ink receives a shared page-frame
placement, absolute pen offset, four registration crosses, one constant bed
angle, M3/M5 motion, and an end park.

## Reason

The native image, tone, separation, screen, audit, and publication layers were
available, but there was no native path from prepared tone to four
publisher-ready channel files. Fixed-angle screening is the shortest complete
integration slice and matches the existing CMYK layer-set workflow.

## Implementation

- Added `CmykFixedAngleGCodeGenerator` and typed program-set results.
- Added default C22.5/M67.5/Y0/K45 screen and bed angles.
- Added page-frame recentering, absolute paper-space pen offsets, and fixed-bed
  pre-rotation.
- Added one constant A value per channel using the 12.03324 drive ratio.
- Added four named horizontal/vertical corner crosses with exact metadata.
- Added optional raw compensation and full-profile G-code identity.
- Added frame center, reach, compensation reserve, pen radius, planning radius,
  program scale, and shared A-schedule headers.
- Added immediate native set identity/registration audit.
- Added direct compatibility with `CmykSetPublisher`.
- Added reach validation for all artwork and registration points.

## Verification

- Debug build zero warnings/errors.
- xUnit v3/MTP: `196/196` passed.
- Every program declares shared G54/frame/reach/planning/scale/A identity.
- Every channel uses one constant A matching its configured bed angle.
- Four complete registration marks are present on every ink.
- Generated set publishes through the native rollback transaction.
- Raw compensation remains audit-clean.
- Oversized pages fail the native envelope.
- Pre-cancelled generation returns no programs.
- All four saved programs pass `tools/check_gcode_motion.py --strict`.
- Focused Python fixed-angle/registration-cross tests pass `2/2`.

## Struggles and rejected approaches

- Applying pen offsets both to registration endpoints and again in the shared
  point mapping would double-apply them. Offsets now remain point-transform-only
  while the registration comment records the same absolute offset.
- Reusing `NativeGCodeWriter` was rejected for this slice because its current
  header describes artwork-bbox framing and per-contour A schedules rather than
  the shared CMYK frame and fixed set identity required by the auditor.
- Emitting P100/P111 directly was rejected. P100 remains the physical
  registration owner.

## Risks and follow-up

- Only rectilinear native screening is supported in this generator.
- Row-locked compensation, non-manual placement, and
  `parked_a_rotates_xy=false` are explicitly rejected.
- Shared rotating-A CMYK trajectories are not yet integrated.
- ICC management, sharpening, and k-only neutral cleanup remain open.
- Physical cross visibility, ink spread, and four-pen alignment remain unverified.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`: program
  set generator and writer.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`: identity,
  registration, publisher, compensation, reach, cancellation, and motion guard.
- `docs/decisions/ADR-056-native-cmyk-fixed-angle-gcode.md`: decision.
- `docs/architecture/CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md`: current contract.
- Architecture, workflow, roadmap, software, and V2 status documents.
