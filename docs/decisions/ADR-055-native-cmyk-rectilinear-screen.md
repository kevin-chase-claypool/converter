# ADR-055: Add native rectilinear CMYK screening

- Status: accepted
- Date: 2026-12-13
- Related: ADR-035, ADR-053, ADR-054

## Context

Native CMYK image preparation and separation now provide channel tone arrays,
page geometry, and source masks. The production CMYK default is a rectilinear
screen, but it still comes from Python and cannot feed a Python-free native
G-code path.

## Decision

Add `CmykRectilinearScreen` for one prepared CMYK channel. It ports:

- prepared-page nearest-pixel tone sampling;
- interleaved local row coordinates and world-space angle;
- adaptive tone-driven row pitch with half-step easing;
- a `0.06` ink floor and `0.8 mm` minimum run;
- overlapping-run graph chaining;
- blank-safe quarter/midpoint/three-quarter connectors;
- antiphase traversal and one mark per connected ink component.

The screen emits page-space `Point2[]` marks and statistics. It does not write
G-code or grant machine authority.

## Consequences

- Native CMYK screening now has a concrete first production style.
- Python remains the comparison oracle and fallback for all other screen styles.
- Motion planning, fixed ink angles, registration marks, and final G-code remain
  subsequent integration steps.
- Row/sample/mark limits prevent unbounded tone screens.

## Verification

Tests cover a fully dark single serpentine, an interior blank-band split, light
tone pitch expansion, gradual pitch adaptation at a tone edge, blank paper,
cancellation, and point-for-point parity with Python
`screen_channel(style="rectilinear")`. The complete .NET suite passes `190/190`.
