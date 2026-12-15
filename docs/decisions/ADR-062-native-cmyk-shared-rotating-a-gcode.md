# ADR-062: Generate native shared rotating-A CMYK sets

- Status: accepted
- Date: 2026-12-14
- Workspace superseded by: ADR-095 (low-level native parity retained)
- Related: ADR-013, ADR-016, ADR-043, ADR-044, ADR-052, ADR-056, ADR-061

## Context

A shared G54 page frame and corner crosses do not prevent four CMYK programs
from independently selecting incompatible bed rotations. The accepted contract
from ADR-016 requires ordinary CMYK screens to sample one coordinate-addressable
trajectory by paper X. Python implements that selection in
`build_shared_theta_schedule` and applies each channel's screen-angle
compensation projection during planning.

The native planner already had single-layer rTheta, DP, greedy, raw
compensation, and per-angle row-lock components, but no set-level constructor
or prescribed-theta draw path.

## Decision

Add `CmykSharedAGCodeGenerator` and `SharedThetaSchedule`:

- screen all four channels natively, add registration crosses, and apply pen
  offsets before trajectory selection;
- select the longest path per channel in the shared frame and build one guide
  across the global paper-X span;
- preserve Python-compatible guide planning for rTheta, DP, greedy, tangent,
  and fixed policies, including its missing-prior-contour start context;
- select the least-demanding moving trajectory by peak and travel, then derive
  the same 12-character SHA-256 identity;
- extend `RThetaMotionSolver` with travel-to-angle and prescribed-theta draw
  planning; subdivide by polar bow, compensation variation, and the schedule
  maximum step;
- use raw compensation directly or one row-locked projection per unique screen
  angle, with a common maximum reserve and planning radius in all headers;
- route output through the shared native G-code writer with explicit schedule,
  frame, reserve, planning-radius, and registration context;
- audit the complete set through `CmykSetAuditor` and allow
  `CmykSetPublisher` to record exact trajectory evidence;
- reject production Wave styles here because their accepted contract parks one
  prescribed A angle per file in `CmykFixedAngleGCodeGenerator`.

## Consequences

- Ordinary CMYK programs now share one commanded bed trajectory without Python,
  regardless of which ink contains the longest scanline.
- Native guide fingerprints and sampled coordinates match Python across all
  currently supported guide policies.
- Raw and row-locked compensation remain per-channel transforms while set
  identity remains common.
- The G-code writer keeps its existing native outline output unchanged through
  a default context.
- A physical four-pen overlay after one P100 registration is still mandatory;
  passing software audit does not prove paper registration, ink spread, or bed
  following.

## Verification

Schedule tests match Python fingerprints and coordinates for rTheta, DP,
greedy, tangent, and fixed guide modes. Shared-A generator tests cover
audit-clean default, raw-compensation, row-locked compensation, publication
manifest evidence, production Wave rejection, cancellation, and four strict
saved-G-code motion checks. The complete .NET suite passes `272/272`.
