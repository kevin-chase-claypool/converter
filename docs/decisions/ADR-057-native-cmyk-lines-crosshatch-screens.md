# ADR-057: Share native CMYK row-run screening for lines and crosshatch

- Status: accepted
- Date: 2026-12-14
- Related: ADR-055, ADR-056

## Context

Rectilinear, lines, and crosshatch all sample tone into local rows, break runs at
an ink threshold, and optionally stitch compatible overlapping runs. Copying
that logic per style would drift on pitch, sampling, clipping, and connector
safety.

## Decision

Extract `CmykLineRunsGenerator` as the shared bounded row-run engine and expose:

- `CmykLineScreenStyle.Lines`: adaptive row pitch with light stretch `2` and no
  connectors;
- `CmykLineScreenStyle.Crosshatch`: `max(1, levels - 1)` families over 180
  degrees, tone thresholds, two-pitch connector cap, and at least `15%`
  pen-cycle savings before accepting a connected family.

Rectilinear continues to use the same engine with light stretch `6`, adaptive
pitch, and always-on blank-safe stitching. The fixed-angle G-code generator can
route all four channels through any of the three styles.

## Consequences

- Existing rectilinear behavior remains unchanged under one implementation.
- Lines and crosshatch are native and publishable through the fixed-angle
  builder.
- Remaining CMYK styles still use Python.
- Overdraw, stipple, halftone, Wave, gyroid, TSP, and contour screens remain
  future work.

## Verification

Native lines and crosshatch marks match Python `screen_channel` point-for-point
at eight-decimal precision. Rectilinear tests remain unchanged. Crosshatch
levels, blank screens, cancellation, and fixed-angle route selection are
covered. The complete .NET suite passes `203/203`.
