# ADR-070: Import measured CMYK pen-alignment displacements

- Status: accepted
- Date: 2026-12-14
- Amended by: ADR-100
- Related: ADR-052, ADR-056, ADR-062, ADR-066, ADR-069
- Refines: ADR-066 follow-up for measured-offset import

## Context

Converter V2 supports manual paper-space X/Y corrections for each CMYK ink.
The legacy workflow compares crosses from `cmyk-pen-alignment.gcode`, entered
each ink's measured landing displacement relative to cyan in the alignment
controls, and used the opposite vector as the correction.

Manual entry in Converter V2 works, but a measured alignment sheet is easier to
reuse and audit when the four displacement vectors can be imported as one
validated document. Measurements and corrections have opposite signs, so an
unstructured or partially validated import could move the inks farther out of
alignment.

## Decision

Define a versioned `CmykPenAlignmentMeasurement` JSON document:

- `schemaVersion` is required and must equal `1`.
- `name` identifies the measurement sheet or pen set.
- `referenceChannel` must be `"cyan"`.
- `measuredDisplacementsMm` contains X/Y displacement for cyan, magenta,
  yellow, and black. Cyan must be `0,0 mm` within `1e-6 mm`; every vector must
  be finite and within the existing +/-20 mm offset bound.
- Unknown members, malformed JSON, and documents above 64 KiB reject.
- The file extension is `*.cmyk-alignment.json`.

`CmykPenAlignmentMeasurementService.ToCorrections` leaves cyan at zero and
negates magenta, yellow, and black displacement. Import replaces the four
offset pairs only after the entire measurement validates, preserves all other
workspace settings and the current image, clears stale publication results,
and requests one preview refresh.

The **Import measured offsets...** button sits in the Pen offsets /
registration expander and is disabled while export is busy. Import reads local
measurement data only; it does not inspect an image, drive a camera, register
the bed, or control the machine.

## Consequences

- Operators can carry an alignment-sheet measurement into Converter V2 without
  manually negating and typing six numbers.
- The signed direction is explicit and tested: positive measured landing
  displacement produces a negative correction.
- A single X/Y vector corrects translation only. Rotation, scale, skew, or a
  fan pattern across the five alignment stations remains a frame/A/bed issue
  and must not be hidden inside one offset.
- Automatic scan/image processing and per-station measured cross extraction
  remain future work.

## Verification

Debug and Release builds pass with zero warnings or errors; the complete .NET
suite passes `301/301`. Tests verify fixture loading, exact opposite-sign
conversion, cyan-reference consistency, schema/reference/value rejection,
required channels and X/Y components, unknown-member and malformed-JSON
rejection, preservation of unrelated settings, stale-result clearing, one
preview refresh, and busy-state command gating.

Interactive WPF inspection loaded
`cmyk-pen-alignment-measurement.json` through the file dialog and confirmed
cyan `0,0`, magenta `-0.42,0.18`, yellow `0.25,-0.1`, black `-0.5,-0.75`,
and the imported-alignment status. The runtime render probe passed on AMD
Radeon 880M / OpenGL 4.6 with a complete framebuffer and `NoError`.

## Amendment

ADR-100 corrects two assumptions in the original decision:

- The version-1 document now accepts either `"yellow"` or legacy `"cyan"` as
  `referenceChannel`; the referenced vector must be `0,0 mm`. Yellow is the
  documented production reference for the operator's Yellow -> Cyan ->
  Magenta -> Black print order.
- `cmyk-pen-alignment.gcode` measures machine-frame tip displacement at A0.
  Fixed-angle passes rotate their paper offsets by the parked bed angle, so
  the paper-space correction is `O = -R(-theta) D`, not `O = -D`. The import
  uses C45 / M67.5 / Y22.5 / K0 and populates cyan as well when yellow is the
  reference.
