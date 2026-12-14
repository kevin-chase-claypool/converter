---
id: WSW-20261214-001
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
  - screening
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - lines
  - crosshatch
  - row-runs
related:
  - ADR-055
  - ADR-056
  - ADR-057
---

# Add native Converter V2 CMYK lines and crosshatch screens

## Summary

Converter V2 now supports native `lines` and `crosshatch` CMYK channel screens
through the same bounded row-run engine as rectilinear. The fixed-angle
four-channel G-code generator can route any of the three styles.

## Reason

Rectilinear, lines, and crosshatch share tone sampling, row orientation,
ink-floor run splitting, and optional blank-safe joining. Separate
implementations would risk drift in pitch and connector behavior.

## Implementation

- Extracted `CmykLineRunsGenerator` for page-space tone sampling, adaptive or
  fixed pitch, run limits, and blank-safe stitching.
- Added `CmykLineScreen` with `lines` and `crosshatch`.
- Lines use adaptive pitch with light stretch `2` and no row connectors.
- Crosshatch uses `max(1, levels - 1)` families over 180 degrees with thresholds
  `1/(passes+1)..passes/(passes+1)`.
- Crosshatch connectors are capped at two pitches and accepted only when the
  connected result saves at least 15% of pen cycles.
- Rectilinear remains the same algorithm through the shared engine.
- Added screen-style selection and crosshatch levels to fixed-angle CMYK
  G-code generation.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `203/203` passed.
- Rectilinear tests remain unchanged and pass.
- Native lines and crosshatch marks match Python `screen_channel` point-for-point
  at eight-decimal precision.
- Blank tone produces no marks.
- Four-level crosshatch adds families/marks over two levels.
- Cancellation stops screening.
- Fixed-angle G-code routes rectilinear, lines, and crosshatch and retains the
  native audit.
- Focused Python line/crosshatch tests pass `4/4`.

## Struggles and rejected approaches

- Copying rectilinear into separate style classes was rejected because the row
  pitch, sampling, run threshold, and connector safety must remain identical.
- Accepting every visible connector in crosshatch was rejected; sparse families
  gain little and can interfere with later endpoint joining, so the existing
  15% cycle-reduction gate is retained.
- Adding overdraw in this milestone was rejected; it changes mark count without
  changing base screen geometry and remains a separate control.

## Risks and follow-up

- Waves, halftone, stipple, TSP, gyroid, and contour screens remain Python
  behavior.
- Overdraw is not yet native.
- Shared rotating-A CMYK generation and physical four-pen overlay remain open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykLineRunsGenerator.cs`: shared engine.
- `v2/src/ConverterV2.NativePlanning/CmykRectilinearScreen.cs`: wrapper.
- `v2/src/ConverterV2.NativePlanning/CmykLineScreen.cs`: lines/crosshatch.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`: style
  routing.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: status.
- `v2/tests/ConverterV2.Tests/CmykLineScreenTests.cs`: behavior/Python parity.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`: style
  routing.
- `docs/decisions/ADR-057-native-cmyk-lines-crosshatch-screens.md`: decision.
- Architecture, workflow, roadmap, software, and V2 status documents.
