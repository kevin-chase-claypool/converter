---
id: WSW-20261214-002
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
  - halftone
  - overdraw
  - spiral
related:
  - ADR-054
  - ADR-056
  - ADR-058
---

# Add native Converter V2 CMYK halftone screen

## Summary

Converter V2 now screens CMYK channels with the deterministic halftone style.
It emits fixed-pitch circles whose radius follows square-root tone, optional
solid-reading spirals, max-mark pitch inflation, and deterministic overdraw.
The fixed-angle G-code generator can route halftone alongside the line styles.

## Reason

Halftone is a core CMYK Photo style and requires no random sampling. Porting it
keeps the prepared tone, fixed-angle G-code, registration, audit, and publisher
pipeline Python-free for another production screen.

## Implementation

- Added `CmykHalftoneScreen` and typed options/results.
- Added area/mark-cap pitch inflation rather than dropping marks.
- Added nearest-pixel tone sampling and the `0.06` ink floor.
- Added radius `pitch/2 * sqrt(tone) * dotScale`, capped at half pitch.
- Added 8-step hollow circles.
- Added two-turn 14-step spirals using the existing solid-dot polygon
  normalization.
- Added deterministic one-to-three-pass overdraw.
- Added source/sample limits and cancellation.
- Added halftone routing and dot/overdraw controls to fixed-angle G-code.

## Verification

- Debug build zero warnings/errors.
- xUnit v3/MTP: `211/211` passed.
- Hollow 8-step circles match Python point-for-point.
- Solid 14-step spirals match Python point-for-point.
- Two-pass overdraw matches Python point-for-point.
- Blank tone creates no dots; max-mark pitch inflation is covered.
- Cancellation stops generation.
- Fixed-angle G-code routes halftone and retains native audit.
- The focused Python halftone reference test passes `1/1`.

## Struggles and rejected approaches

- Directly approximating a spiral from the original lattice point was rejected;
  the existing `solid_dots` conversion first normalizes polygon center and
  radius, including its duplicated first point, and parity requires that exact
  geometry.
- Dropping dots above the mark cap was rejected because Python grows pitch to
  keep an even screen while constraining point count.
- Random stipple/TSP algorithms were kept out of this milestone because their
  deterministic RNG/tour parity is a separate contract.

## Risks and follow-up

- Stipple, TSP, Wave, gyroid, and contour styles remain Python behavior.
- Paper readability of solid spirals and overdraw offsets needs physical trials.
- Shared rotating-A CMYK generation remains open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykHalftoneScreen.cs`: native halftone.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`:
  halftone/dot/overdraw routing.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: status.
- `v2/tests/ConverterV2.Tests/CmykHalftoneScreenTests.cs`: Python parity and
  behavior.
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`:
  fixed-angle route.
- `docs/decisions/ADR-058-native-cmyk-halftone-screen.md`: decision.
- Architecture, workflow, roadmap, software, and V2 status documents.
