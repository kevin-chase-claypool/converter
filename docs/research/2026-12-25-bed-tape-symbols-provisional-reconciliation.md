# Bed tape symbols as provisional registration for G-code/drawing reconciliation

- Date: 2026-12-25
- Status: reconnaissance complete; provisional recognition layer designed, not
  yet implemented as production code
- Scope: fixed west-side OV5647 camera, rotating bed, handwritten A–D tape
  symbols; no fiducial ring installed

## Question

Can four tape symbols A, B, C and D at different bed locations help create
the recognition portion of the G-code-versus-drawing reconciliation pipeline,
without changing G-code or the approved compensation mesh?

## Answer

Yes. They are useful now as a **session-local provisional image-to-bed
registration layer**. They give four unique, artwork-independent physical
correspondences that can be recognized across commanded bed rotations and
used to measure image motion, relative pose and repeatability. They cannot
replace the future fiducial ring or establish absolute angle relative to that
ring.

This boundary is deliberate:

```text
camera frames + controller pose
    -> recognize A/B/C/D
    -> provisional image/bed correspondence + repeatability report
    -> later: register observed ink in bed coordinates for residual reporting
    STOP before candidate/mesh/G-code promotion while no ring exists
```

## Physical reconnaissance

The operator confirmed the bed was clear and homed, installed four tape
symbols, and authorized bed rotation. A provisional sweep was performed with
absolute G54 work-A steps at the controller-established frame. The Sender
rotation jobs were normal authenticated, preflighted jobs with pen-clear
footer, micro-park at the current XY and M2. All completed; home, registration,
pen-clear and park evidence remained valid after every step.

At each interesting position, sixteen raw 800×1280 stills were averaged to
reduce the camera's low-light noise. The averaged pictures were rotated 90°
counter-clockwise to the operator view, denoised and locally contrast
enhanced. Handwritten labels then became legible:

| Recognized symbol | Nominal work-A bed view | Observed controller work-A motor degrees | Difference from nominal target |
|---|---:|---:|---:|
| D | 30° | 360.790 | −0.097 motor deg |
| C | 120° | 1443.940 | +0.059 motor deg |
| B | 210° | 2526.866 | −0.009 motor deg |
| A | 300° | 3609.793 | −0.076 motor deg |

Nominal bed degrees use the measured ratio 4331.97 A motor-degrees per bed
revolution. The observed values are controller-reported positions, not optical
angle measurements; their offsets are useful telemetry/repeatability inputs,
not calibration truth.

Composite evidence:
[`assets/2026-12-25-bed-tape-symbol-sweep.png`](assets/2026-12-25-bed-tape-symbol-sweep.png).
The bed was returned to work A≈4331.819 (360°≡0° physical orientation) with
all controller evidence still valid.

## What the four symbols provide

- **Identity across rotation.** Unique letters associate one physical bed
  point between stopped-angle frames; a generic dark blob cannot do that.
- **Artwork-independent control points.** A locked global image-to-bed
  transform can be estimated without fitting to expected ink or G-code, so
  registration error is less likely to be hidden inside artwork alignment.
- **Rotation/repeatability evidence.** Repeated visits can compare apparent
  image motion, tape orientation, recognized centroid and controller-reported
  work-A motion for direction, backlash/hysteresis and repeatability.
- **A provisional coordinate frame for diagnostic residuals.** Once camera
  intrinsics/plane mapping and the provisional tape layout are established,
  experimental ink can be projected to bed coordinates for diagnostic
  overlays and reporting.
- **A ring handoff.** When the permanent ring is installed and commissioned,
  the tape symbols can be re-observed and retained as independent check points.
  The authoritative ring frame replaces the provisional datum; the tape
  observations do not become the ring model.

Four non-collinear planar points are the minimum for a full projective
homography from image to a plane. With exactly four points the fit has no
residual degrees of freedom for self-checking, so repeated passes, tape
corners, multiple frames and additional independent references are required to
report quality. If the symbols' bed coordinates are unknown, multi-angle
observations can estimate relative orbit/center/phase, but millimetre scale and
absolute orientation remain underdetermined without calibrated geometry or
known distances.

## What they cannot provide without the ring

- No exact angle of A–D relative to the future B00–B19 fiducial ring, and no
  permanent optical Theta-zero datum.
- No absolute angular-accuracy claim from controller work A alone. The
  controller's index-derived frame and mechanical ratio are nominal
  coordination, not independent angular truth.
- No replacement for camera intrinsics, lens-distortion, plane scale/tilt or
  surveyed marker-coordinate calibration.
- No paper registration or paper-slip detection. Tape on the bed anchors the
  bed frame only; paper fiducials or identifiable ink remain separate.
- No authority to fit or activate `c_old + delta`, promote a compensation
  candidate, or alter emitted G-code.

## Recommended implementation slices

1. **Provisional observation schema.** A dedicated record, separate from the
   authoritative `BedRegistration`, carrying `provisional=true`,
   `fiducial_ring_installed=false`, `angular_truth=false` and
   `excluded_from_profile_activation=true`; symbol label, tape polygon and
   corners, pixel centre/orientation, quality/margin, frame hashes and capture
   range; commanded work-A, observed work-A/machine-A, work offset and full
   controller freshness/evidence snapshot.
2. **Capture adapter.** Package the successful absolute-G54 rotary sweep as a
   bounded reconnaissance operation: fresh Idle and required evidence, fixed
   profile/feed/span, unique absolute targets, no arbitrary jog route, stop on
   any non-Completed state, settle at each position, pose-stability check and
   16–32 stopped frames. Record actual positions rather than commanded values.
3. **Symbol recognizer.** Temporal average or median first. Segment blue tape
   by chroma, rectify the square label ROI, subtract smooth tape illumination
   and classify handwritten A–D with session-local exemplars/template matching
   and a confidence margin. Single noisy frames should be rejected.
4. **Provisional registration and repeatability report.** Detect on revisit
   bursts at 30/120/210/300°, estimate tape/label centres and orientation,
   fit a locked per-frame pixel-to-bed transform using existing
   `camera_model` homography machinery, and report visibility, residual,
   repeatability and uncertainty.
5. **Diagnostic reconciliation adapter.** Later, use the provisional transform
   only to place observed ink and expected trajectories in the same bed frame
   for inspection/overlay research. Keep candidate eligibility false until
   authoritative bed/paper registration and validation exist.
6. **Ring handoff.** On ring installation, commission the B00–B19 frame, map
   these tape observations into it as check points, and retire or downgrade
   the provisional origin.

## Existing code touchpoints

- `software/converter_core/post_print/camera_model.py`: intrinsics,
  undistortion, planar homography and pixel/plane mapping to reuse.
- `software/converter_core/post_print/models.py`: authoritative
  `JobManifest`, `BedRegistration`, `PaperRegistration` and
  `InspectionPackage`; do not overload provisional tape data into their
  approved states.
- `software/converter_core/post_print/fiducials.py`: useful validation and
  orbit/phase fitting patterns, but tag36h11 decoding and the B00 ring fit are
  not handwritten-letter recognition.
- `software/converter_core/post_print/ink_extraction.py`,
  `residuals.py` and `candidate.py`: downstream diagnostic/residual/candidate
  stages that remain gated on registration provenance and paper reference.

## Practical direction

For engineering development, handwritten tape is adequate to build and test
temporal denoising, tape segmentation, rectification, exemplar classification,
pose logging and repeatability reporting now. For production registration,
replace or supplement it with printed coded markers or the final fiducial
ring. The decisive near-term value of A–D is proving the camera can recognize
known physical bed points across rotation and produce trustworthy provisional
observations without involving the planner or compensation mesh.
