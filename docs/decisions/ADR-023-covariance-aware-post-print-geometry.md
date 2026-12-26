# ADR-023: Use planar covariance tensors and explicit vector frames; stage spline fitting behind real-data gates

- Status: accepted; covariance/frame foundation implemented, tensor-product
  spline experiment staged pending mounted-camera and ring evidence
- Date: 2026-12-26

## Context

The post-print calibration path already works in planar XY:

- camera pixels map through intrinsics/distortion and a homography to a
  calibrated observation plane;
- ring observations fit a center and relative phase;
- paper residuals rotate into bed XY;
- a residual at bed angle `theta` requires the additive machine correction
  `R(theta) * (-residual_bed)`;
- `c_old + delta` remains an evaluated `theta-bed-compensation-v2` profile.

The existing records carry a scalar uncertainty and use isotropic
`1 / uncertainty^2` weights. That discards directional error: a tag center or
ink sample can be much less certain radially than tangentially, and a camera
homography rotates/scales that uncertainty differently across the image.
Frame sign conventions also appeared in several call sites instead of one
named vector operation.

A tensor-product spline over `(theta, x, y)` could smooth a finer correction
field if real residuals show repeatable structure. It is not yet justified:
the new camera and ring have not produced real covariance or residual-density
evidence, and an under-supported smoother could invent structure between
measurements. It must also not impose spline solving or new runtime
dependencies on the 2 GB Pi.

## Decision

1. Add a minimal standard-library `Covariance2D` symmetric positive-definite
   tensor in millimetres squared. It records its physical frame by contract and
   rotates as `R * C * R^T`. Its inverse supplies the 2x2 information matrix
   for weighted fitting.
2. Covariance is optional on `FiducialObservation`, `ObservedStroke` and
   `ResidualSample`. Scalar-only records keep their previous serialized shape
   and isotropic weighting. A supplied paper-frame covariance rotates into
   bed XY with the measured paper-to-bed transform.
3. Ring registration and residual station aggregation use the full
   information matrix when covariance is present. Mixed records use the full
   matrix where supplied and the legacy scalar weight otherwise. Candidate
   provenance reports how many samples used full covariance.
4. Provide a deterministic Jacobian helper to propagate a pixel covariance
   through undistortion and the planar homography into the calibrated plane.
   Pixel-corner covariance extraction remains a later camera-adapter step.
5. Name physical-vector frame operations explicitly:
   bed-to-machine, machine-to-bed, required machine correction from a bed
   residual, and predicted bed residual from a machine correction delta.
   Legacy `machine_frame_correction` delegates to the same implementation.
6. Do not implement a production spline solver now. The experiment may begin
   only after real accepted camera/ring data provides:
   - repeatable full-covariance residuals over enough distinct angles and
     spatial cells to make a tensor-product basis identifiable;
   - a covariance-covered training set plus independent jobs/patterns held
     out for validation;
   - a demonstrated residual structure that the existing station/binned v2
     profile cannot represent without unacceptable held-out error.

   If those gates pass, run SciPy only in the offline Windows analysis path.
   Fit a regularized additive delta on top of `c_old`, evaluate it back onto
   the existing `theta-bed-compensation-v2` station representation, and pass
   it through the unchanged candidate validation and explicit operator Apply
   rules. Do not add SciPy or a spline runtime to Pi, ESP32-P4 or the Sender.

## Consequences

- Directional measurement quality can influence ring and mesh fitting without
  treating every nanometre-scale axis error equally.
- Frame handling has one tested home; sign mistakes are less likely in the
  residual/candidate path.
- Existing synthetic fixtures and scalar records remain valid and their
  behavior is unchanged.
- The core implementation is pure Python arithmetic: sparse observations add
  only a few floats and no new dependency to the Pi or camera service.
- The spline solver remains intentionally unimplemented. Real data can reject
  the idea without leaving an unused production subsystem.

## Limits and verification required

- `ObservedStroke.covariance_mm2` is currently one covariance for the whole
  observed stroke. Per-vertex covariance needs a later extraction-schema
  change driven by actual centerline uncertainty measurements.
- The covariance weights are structurally correct and synthetic tests prove
  directional down-weighting, but only physical calibration data can show
  whether measured covariances are well calibrated.
- Candidate validation still scores geometric RMS/maximum and held-out
  patterns. Covariance does not relax any approval or mesh-authority gate.
- The staged spline task must record basis size, conditioning, Windows
  memory/time, held-out improvement and runtime-profile identity before it
  can produce a candidate. Failure keeps the existing v2 profile.

Related: [ADR-020](ADR-020-offline-post-print-calibration-analysis.md),
[ADR-021](ADR-021-optional-post-print-recalibration-workflow.md).
