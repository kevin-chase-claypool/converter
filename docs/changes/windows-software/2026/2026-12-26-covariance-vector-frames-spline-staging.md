---
id: WSW-20261226-001
date: 2026-12-26
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: implemented
components:
  - software/converter_core/geometry_tensors.py
  - software/converter_core/post_print/fiducials.py
  - software/converter_core/post_print/candidate.py
  - software/converter_core/post_print/camera_model.py
tags:
  - covariance
  - calibration
  - frame-transform
  - spline-staging
related:
  - ADR-023
  - ADR-020
  - ADR-021
---

# Add planar covariance tensors and explicit vector-frame corrections

## Summary

Post-print observations can now carry an optional symmetric 2x2 covariance
instead of only a scalar uncertainty. Covariance rotates correctly between
paper, bed and observation frames, ring/candidate fits use its full
information matrix, and candidate provenance reports how many samples were
covariance-weighted. The existing scalar fallback and serialized records are
unchanged when covariance is omitted.

Bed/machine correction transformations now live in one named physical-vector
module. Tensor-product spline fitting is staged behind real camera/ring data
and resource gates in ADR-023; no speculative solver or Pi dependency was
added.

## Reason

Scalar weights treat directional error as circular. A tag centre or ink
sample measured less precisely radially than tangentially should contribute
different information along those axes. Camera projection also rotates and
scales uncertainty across the calibrated plane. Duplicated sign/rotation code
in the residual-to-candidate path increased frame-mistake risk.

The owner asked to implement the practical tensor-geometry benefits now and
stage the rest for installed hardware while protecting Pi CPU/RAM. Pure
standard-library 2x2 arithmetic covers the implemented path with negligible
load; spline solving has no evidence yet and belongs only on Windows if real
residual density justifies it.

## Implementation

- `converter_core.geometry_tensors.Covariance2D` stores `xx`, `xy`, `yy` in
  mm², requires symmetric positive-definite input, rotates with
  `R*C*R^T`, exposes its inverse information matrix and accepts JSON objects
  or `[xx,xy,yy]` sequences.
- Named `bed_vector_to_machine`, `machine_vector_to_bed`,
  `required_machine_correction` and `predicted_bed_residual` operations own
  the physical-vector sign conventions. Existing
  `bed_calibration.machine_frame_correction` delegates to the shared helper.
- `FiducialObservation.covariance_mm2` is optional in the calibrated
  observation plane. `fit_fiducial_registration` uses the inverse covariance
  matrix in its weighted center/phase solve and reports
  `full_covariance_observation_count`.
- `ObservedStroke.covariance_mm2` is optional paper-frame covariance.
  `analyze_residuals` rotates it by the measured paper-to-bed transform into
  `ResidualSample.residual_covariance_bed_mm2`.
- `candidate._binned_stations` combines 2x2 information matrices and
  information-weighted residual vectors. `CandidateProposal` records
  `covariance_weighted_sample_count`; candidate profile form, bounds,
  validation and Apply gates are unchanged.
- `camera_model.propagate_pixel_covariance_to_plane` maps pixel-space
  covariance through undistortion and a planar homography using a deterministic
  central-difference Jacobian.
- The guided commissioning ring parser accepts optional `covariance_mm2` and
  records full/scalar weighting counts in its evidence bundle.
- ADR-023 stages a Windows-only tensor-product spline experiment behind real
  covariance/angle/spatial coverage and held-out benefit gates. It must
  evaluate back to the existing `theta-bed-compensation-v2` stations.

## Verification

- Focused post-print and bed-compensation suite:
  **110 passed, 2 optional OpenCV skips**. This includes existing synthetic
  candidate/promotion behavior with scalar records unchanged.
- New tests prove covariance frame rotation/determinant invariance,
  information-matrix quadratic forms, paper-to-bed covariance rotation,
  pixel-to-plane covariance propagation through an exact affine homography,
  directional ring down-weighting, covariance-aware station aggregation, and
  covariance-weighted sample provenance reaching a candidate proposal.
- Legacy `ObservedStroke` and `FiducialObservation` dictionaries omit the new
  optional field unless covariance is supplied.
- Full Python 3.13 software suite on the final implementation: **953 passed**
  in 238.041 s with 3 expected optional/OpenGL skips. Python 3.12 OpenCV
  commissioning/fiducial decode cases passed **2/2**.
- `tools/docs_index.py --write` and `--check` passed for **648** change notes.

## Struggles and rejected approaches

- Using a full covariance by copying its scalar trace would discard the
  directional benefit; station aggregation therefore intersects information
  matrices and solves for the vector mean.
- Always converting legacy observations to explicit isotropic covariance
  would change floating-point weighting paths and serialized records without
  adding information. Legacy observations stay on their original exact path.
- Implementing a spline solver now would be speculative. No real residual
  field exists to determine basis size, conditioning or held-out benefit.
- Adding NumPy/SciPy to the Pi camera service would spend memory for math that
  belongs in the offline Windows analysis path.

## Risks and follow-up

- Synthetic tests prove numerical/structural behavior, not that real tag or
  ink covariance is well calibrated. On IMX477 arrival, measure repeated
  corner/center scatter before trusting full weights.
- Observed-stroke covariance is currently one matrix per stroke. Per-vertex
  covariance is deferred until ink extraction supplies meaningful directional
  uncertainty.
- Covariance does not alter validation thresholds or authorize mesh changes.
- The spline task remains open in `camera-inspection/roadmap.md`; no SciPy
  dependency or runtime schema change was added.

## Files

- `software/converter_core/geometry_tensors.py`: covariance tensors and
  physical-vector frame transforms.
- `software/converter_core/bed_calibration.py`: legacy helper delegates to the
  shared correction transform.
- `software/converter_core/post_print/camera_model.py`: pixel-to-plane
  covariance propagation.
- `software/converter_core/post_print/fiducials.py`: optional covariance and
  matrix-weighted ring fit.
- `software/converter_core/post_print/models.py`,
  `software/converter_core/post_print/residuals.py`,
  `software/converter_core/post_print/candidate.py`: covariance flow through
  observed strokes, residuals, station fitting and proposal provenance.
- `software/converter_core/post_print/commissioning_ring.py`: ring evidence
  records covariance weighting counts.
- `software/tests/test_post_print_geometry_tensors.py`,
  `software/tests/test_post_print_camera_model.py`,
  `software/tests/test_post_print_fiducials.py`,
  `software/tests/test_post_print_adjustment.py`,
  `software/tests/test_post_print_commissioning.py`: regression coverage.
- `docs/decisions/ADR-023-covariance-aware-post-print-geometry.md`: decision,
  frame/units contract and staged spline gates.
- `software/README.md`, `docs/integration/INTERFACES.md`,
  `camera-inspection/roadmap.md`,
  `docs/research/2026-12-25-imx477-b0271-prearrival-integration.md`: current
  behavior, interface, arrival measurement and follow-up staging.
- `docs/project/ENGINEERING_LOG.md`: chronological milestone.
