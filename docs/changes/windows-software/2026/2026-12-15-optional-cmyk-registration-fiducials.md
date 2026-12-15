---
id: WSW-20261215-014
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs
  - v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs
  - v2/src/ConverterV2.Host/Services/CmykWorkspacePreviewService.cs
  - v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs
  - v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetAuditor.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetModels.cs
  - v2/src/ConverterV2.NativePlanning/CmykSetPublisher.cs
  - v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs
  - v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs
  - v2/tests/ConverterV2.Tests/CmykWorkspacePresetTests.cs
tags:
  - converter-v2
  - cmyk
  - registration
  - fiducials
  - preview
  - export
  - presets
status: verified
related:
  - ADR-013
  - ADR-098
  - ADR-099
---

# Allow disabling CMYK corner registration fiducials

## Summary

Converter V2 now has a **Corner registration fiducials (all inks)** checkbox.
It defaults on. Turning it off removes the four corner crosses from preview and
from every emitted G-code program while explicitly marking registration as not
evaluated and physically unverified.

## Reason

The operator requested a way to omit unwanted fiducials for production plots.
The existing V2 pipeline always appended four crosses per ink and required
their recovery to publish.

## Implementation

- Add `RegistrationMarksEnabled` to CMYK workspace settings, presets, preview,
  fixed-angle generation, and export.
- Add the UI checkbox beside row-locked compensation.
- Skip the eight cross-arm marks per channel when disabled in preview and
  G-code.
- Keep identity, fixed-tilt role, row compensation, reach, and motion audits.
- Represent disabled registration as `Evaluated=false`, status
  `not_evaluated`, and physical overlay
  `registration fiducials disabled; physical registration unverified`.

## Verification

- Disabled generation contains no `(registration mark id=` lines, passes
  identity/motion checks, and reports registration as not evaluated.
- Preview with fiducials disabled contains exactly 32 fewer corner marks while
  every channel's screen mark count stays unchanged.
- Workspace requests and presets round-trip the setting.
- A full Wave export without fiducials publishes four files and records the
  unverified registration status.
- Debug and Release builds pass `400/400` with zero warnings or errors.

## Struggles and rejected approaches

- Silently deleting marks from finished G-code was rejected because it would
  break manifest hashes and audit provenance.
- Reporting registration PASS without marks was rejected because there is no
  geometry to measure.
- Keeping the gate mandatory was rejected after the operator explicitly
  requested an opt-out.

## Risks and follow-up

- No-fiducial files cannot self-verify pen offsets, image center, rotation, or
  scale and should only be used when P100 and the physical setup are trusted.
- Re-enable the checkbox whenever registration-cross evidence is wanted.

## Files

- `v2/src/ConverterV2.Host/MainWindow.xaml`: checkbox.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs` and
  `CmykWorkspaceViewModel.PresetControls.cs`: setting and preset propagation.
- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs` and
  `CmykWorkspacePreviewService.cs`: export/preview routing.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`,
  `CmykScreenPreviewGenerator.cs`, `CmykSetAuditor.cs`, `CmykSetModels.cs`,
  and `CmykSetPublisher.cs`: optional marks and honest unverified audit.
- Tests and current-state documentation.
