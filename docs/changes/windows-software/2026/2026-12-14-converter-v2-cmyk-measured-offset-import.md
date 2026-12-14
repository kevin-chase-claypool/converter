---
id: WSW-20261214-014
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - cmyk
  - registration
  - import
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - pen-alignment
  - measured-offsets
  - registration
  - tests
related:
  - ADR-052
  - ADR-056
  - ADR-062
  - ADR-066
  - ADR-070
  - WSW-20261214-010
---

# Import measured CMYK pen-alignment offsets

## Summary

The CMYK registration expander can now import a versioned
`*.cmyk-alignment.json` measurement. The importer validates the measured
displacements relative to cyan, negates each vector, and applies the resulting
correction to the existing offset fields and live preview.

## Reason

Measured pen alignment requires comparing `cmyk-pen-alignment.gcode` crosses,
recording where each ink landed relative to cyan, and entering the opposite
correction. Manual sign conversion is error-prone and the legacy workflow
kept measurements separately from corrections.

## Implementation

- Added `CmykPenAlignmentMeasurement` schema version `1` with a named cyan
  reference and four measured X/Y displacement pairs.
- Added strict JSON loading with camel-case matching, unknown-member rejection,
  a 64 KiB cap, required schema version, finite +/-20 mm bounds, and a zero
  cyan-reference check.
- Added opposite-sign conversion in
  `CmykPenAlignmentMeasurementService.ToCorrections`.
- Added **Import measured offsets...** to the registration expander. Import
  validates before mutation, preserves other workspace settings and the
  current image, clears stale publication results, and triggers one preview
  refresh.
- Added the checked-in measurement fixture used for automated and interactive
  verification.
- Kept the operation local and non-authoritative: no image scan, camera,
  controller, sender, or registration command was added.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `301/301` passed.
- Tests verify fixture loading, exact sign inversion, schema/reference/value
  rejection, required channels and X/Y components, unknown-member and
  malformed-JSON rejection, settings preservation, stale-result clearing, a
  single preview refresh, and busy-state command gating.
- Interactive WPF inspection confirmed imported offsets:
  cyan `0,0`, magenta `-0.42,0.18`, yellow `0.25,-0.1`, and
  black `-0.5,-0.75`.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Automatically flipping the sign while accepting arbitrary JSON was rejected;
  the file format makes measurement and correction direction explicit and
  validates cyan as the reference.
- Applying partial measurements before detecting an invalid channel was
  rejected. Validation completes before any view-model state changes.
- Automatically detecting crosses from a scan was not attempted; camera and
  image-based registration belong to a separate calibration workflow.

## Risks and follow-up

- The importer accepts one X/Y summary per ink. A translation-only correction
  cannot repair rotation, scale, skew, or a fan across alignment stations.
- Per-station measured-cross entry, scan-image extraction, and averaging remain
  future work.
- Per-stage export progress/cancellation, custom ink profiles,
  sharpening/k-only cleanup, ICC management, and physical overlay validation
  remain open.

## Files

- `v2/src/ConverterV2.Host/Services/CmykPenAlignmentMeasurementService.cs`:
  versioned measurement, strict validation, and opposite-sign conversion.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.RegistrationControls.cs`:
  one-pass offset apply and import command.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: import button,
  file dialog, error handling, and status.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: visible capability
  status.
- `v2/tests/ConverterV2.Tests/CmykPenAlignmentImportTests.cs` and
  `Fixtures/cmyk-pen-alignment-measurement.json`: import coverage.
- `docs/decisions/ADR-070-import-measured-cmyk-pen-offsets.md`: decision.
- Workflow, roadmap, README, software, test-plan, documentation-map, and
  engineering-log updates.
