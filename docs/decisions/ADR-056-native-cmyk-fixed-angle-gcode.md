# ADR-056: Generate native fixed-angle CMYK program sets

> Amended by ADR-091: every program now establishes a shared X0 Y0 A0 origin,
> performs one initial A tilt, and emits only X/Y for subsequent travel,
> drawing, and park motion.
>
> Workspace routing superseded by ADR-097: the fixed-angle generator remains
> an internal/low-level parity path, while every CMYK workspace export uses
> one shared rotating-A trajectory.

- Status: accepted
- Date: 2026-12-13
- Related: ADR-052, ADR-055

## Context

Native image preparation, composite separation, and rectilinear screening now
produce page-space channel marks. They still need fixed per-ink bed angles,
shared registration crosses, safety headers, and an audited bridge into the
native publisher.

## Decision

Add `CmykFixedAngleGCodeGenerator` with this contract:

- one rectilinear screen per C/M/Y/K channel;
- absolute per-pen page-space offsets;
- page-frame recentering;
- configurable screen and parked-bed angles, defaulting to 22.5/67.5/0/45;
- constant A equal to bed angle times the 12.03324 drive ratio;
- four shared horizontal/vertical registration crosses;
- optional raw compensation applied after bed-angle mapping;
- G-code headers matching the native set auditor;
- immediate native identity/registration audit;
- direct compatibility with `CmykSetPublisher`.

The fixed-angle slice rejects row-locked compensation, non-manual placement, and
`parked_a_rotates_xy=false`.

## Consequences

- A native prepared image can now become four auditable/publishable G-code
  programs without Python.
- The set still uses one stationary bed angle per ink rather than a shared
  rotating A trajectory.
- Other CMYK screen styles remain unavailable in this native generation path.
- Registration crosses are software geometry only; physical four-pen alignment
  remains pending.

## Verification

Tests cover identity headers, constant A values, shared crosses, publisher
handoff, raw compensation, reach rejection, cancellation, and the strict saved
G-code motion guard on all four outputs. The complete .NET suite passes
`196/196`.
