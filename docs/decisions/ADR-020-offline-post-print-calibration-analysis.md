# ADR-020: Offline post-print calibration analysis uses the approved compensation mesh

- Status: accepted; offline synthetic foundation implemented, camera/Pi
  integration and production tolerances pending
- Date: 2026-12-23

## Context

The converter already applies one host-side compensation layer after P100
registration and bed rotation:

```text
machine XY = R(theta) * bed XY + correction(theta, bed XY)
```

`theta-bed-compensation-v2` stores scattered bed-space samples with additive
machine-XY correction vectors at periodic bed angles. The planner evaluates
that profile through `compensated_machine_point`. A second correction path
would risk double correction and make the output irreproducible.

Post-print camera inspection measures the result of an executed, already
compensated trajectory. That makes the residual evidence suitable for a
future profile update, but only when registration, stroke provenance,
repeatability and validation are preserved. The analysis must not command
motion or activate a profile.

## Decision

Add a Windows-side offline analysis module under
`software/converter_core/post_print/` with immutable, versioned records:

- A job manifest pins the SVG and G-code hashes, converter/settings versions,
  the approved profile schema, 12-hex fingerprint and full canonical SHA-256,
  the planned paper-to-bed transform, and executed paper/bed/angle samples
  with optional controller-A provenance.
- An inspection package pins the same job and profile, confirms capture began
  after the pen end-print park was acknowledged, stores separate bed and
  optional paper registrations, and carries observed centerlines with
  uncertainty and tile provenance.
- Contract verification rejects a wrong profile schema/hash/fingerprint,
  mismatched job or manifest, inconsistent executed bed transform, or capture
  that started before confirmed park.
- Stroke correspondence uses geometry only. Identical or substantially
  overlapping references, multiple near-equal candidates and duplicate
  observations are reported as ambiguous and excluded from fitting. Missing
  and extra ink are counted separately. Closed-loop parameterization has not
  been qualified for fitting and remains outside this open-stroke slice.
- A measured paper transform that differs from the planned transform is
  reported as paper movement and blocks promotion. It is not converted into a
  permanent bed correction.
- Residual vectors are retained in paper coordinates and, when paper
  registration is available, bed coordinates. Candidate fitting adds the
  required residual correction to the currently approved profile:

  ```text
  candidate_correction =
      approved_correction - R(theta) * residual_bed
  ```

  It never replaces the baseline with the residual alone.
- The first fitting slice bins observations by bed angle and spatial cell,
  requires non-collinear support at multiple angles, preserves the approved
  coverage radius and the existing 5 mm correction bound, and produces the
  same `theta-bed-compensation-v2` representation. Finer adaptive density is
  allowed by the schema but remains an evidence-driven follow-up.
- Validation compares predicted baseline and candidate residuals on disjoint
  jobs and independent pattern IDs. It reports RMS, maximum, improvement,
  missing/extra strokes and lengths, and repeated-pattern scatter. A passing
  report marks a candidate eligible for explicit review; it does not approve
  it.
- Approval or rejection is a pure review-record operation. An approval
  assigns the next supplied generation and records
  `effective_scope: future_prints_only`, `activation_performed: false` and no
  completed-job IDs. Persistence, activation, rollback and retention are
  later Pi-store transactions.

The module imports neither grblHAL transport nor converter planning/G-code
emission. Its public functions accept immutable records and return records or
exceptions.

## Consequences

- Camera evidence enters the existing compensation engine rather than becoming
  another runtime correction layer.
- The full-content hash supplements the existing short profile fingerprint so
  analysis cannot silently use a different approved mesh.
- Residuals measured after an approved profile preserve the old correction as
  a baseline term. Replacing the mesh with raw camera offsets would undo it.
- Ambiguity and missing/extra marks remain visible evidence instead of being
  forced into training data.
- A finer mesh is not assumed to be better. Station density must follow
  repeatable spatial structure, uncertainty and independent validation; it
  also increases planner interpolation and profile-size cost.

## Limits

- This slice starts after fiducial registration and ink centerline extraction;
  camera calibration, AprilTag detection, tile stitching, scanning and
  segmentation are not implemented here.
- Paper registration is required for a permanent candidate. Inferring a paper
  frame from distinctive artwork when paper fiducials are absent remains a
  separate identifiable workflow.
- Image/PDF overlays, Pi packaging, durable capture records, calibration-store
  activation, three-generation retention and conversion into future G-code
  are not connected.
- Default policies in the module are fixture regression values, not approved
  physical tolerances. Real gates require measured camera scale,
  registration uncertainty and repeatability.

Related: [ADR-009](ADR-009-post-registration-bed-compensation.md),
[ADR-020 lab evidence](../report/lab-notes/2026-12-23-offline-post-print-synthetic-inspection.md).
