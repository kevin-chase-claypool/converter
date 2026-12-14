---
id: WSW-20261213-028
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
  - screening
tags:
  - converter-v2
  - python-to-csharp
  - cmyk
  - rectilinear
  - screen
  - serpentine
related:
  - ADR-035
  - ADR-054
  - ADR-055
---

# Add native Converter V2 CMYK rectilinear screen

## Summary

Converter V2 now screens one prepared CMYK channel with the rectilinear style
natively. It samples tone in the prepared page frame, varies row pitch with
eased inked tone, breaks at the ink floor, and joins overlapping row runs into
blank-safe serpentines.

## Reason

Rectilinear is the production CMYK default. Native preparation and separation
could not generate a Python-free channel program without a native screen that
preserves the existing adaptive pitch and connector behavior.

## Implementation

- Added `CmykRectilinearScreen`, typed options, statistics, and page-space
  `Point2[]` marks.
- Added rotated local row coordinates and world-space screen angles.
- Added nearest-pixel prepared-tone sampling.
- Added adaptive row pitch
  `pitch * (1 + 6 * (1 - easedTone))` with half-step easing.
- Added the `0.06` ink floor and `0.8 mm` minimum run.
- Added overlapping-span graph chaining with quarter/midpoint/three-quarter
  blank-paper checks.
- Added antiphase row traversal and one mark per connected component.
- Added 100,000-row, 2,000,000-sample, and 250,000-mark limits.

## Verification

- Debug build: zero warnings and zero errors.
- xUnit v3/MTP: `190/190` passed.
- A dark field becomes one continuous serpentine.
- An interior blank band splits the serpentine.
- Light tone expands row pitch; an adaptive tone edge changes pitch gradually.
- Blank paper produces no marks.
- Cancellation prevents generation.
- Synchronous marks match Python
  `screen_channel(style="rectilinear")` point-for-point at 8-decimal
  coordinate precision.
- Focused Python rectilinear behavior tests pass `4/4`.

## Struggles and rejected approaches

- The first tests confused row-run count with connected-mark count and used a
  trailing blank region, which correctly terminated rather than split the only
  serpentine. The fixtures now distinguish these cases.
- Recomputing screen rotation through `atan2` at connector samples was rejected
  because the existing cosine/sine basis is already available and avoids
  unnecessary roundoff.
- Returning pixels or SVG instead of page-space marks was rejected; the
  existing motion planner consumes point polylines and independently owns
  kinematics.

## Risks and follow-up

- `lines`, `crosshatch`, `halftone`, `stipple`, Wave variants, gyroid, TSP, and
  contour screens remain Python behavior.
- ICC management, sharpening, and k-only neutral cleanup remain open.
- Rectilinear marks are not yet converted into per-channel fixed-angle G-code
  with shared registration marks.
- Physical ink spread, join visibility, and four-pen registration remain
  untested.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykRectilinearScreen.cs`: native screen.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: migration status.
- `v2/tests/ConverterV2.Tests/CmykRectilinearScreenTests.cs`: behavior and
  Python parity.
- `docs/decisions/ADR-055-native-cmyk-rectilinear-screen.md`: decision.
- `docs/architecture/CONVERTER_V2_CMYK_SEPARATION.md`: current contract.
- Architecture, workflow, roadmap, software, and V2 status documents.
