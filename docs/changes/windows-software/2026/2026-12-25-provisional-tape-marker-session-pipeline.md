---
id: WSW-20261225-001
date: 2026-12-25
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: verified
components:
  - software/converter_core/post_print/provisional_markers.py
  - software/converter_core/post_print/provisional_rotation.py
  - tools/provisional_tape_vision.py
  - tools/provisional_tape_session.py
tags:
  - camera
  - tape-markers
  - provisional-registration
  - reconciliation
  - rotation
  - repeatability
related:
  - docs/research/2026-12-25-bed-tape-symbols-provisional-reconciliation.md
  - docs/report/lab-notes/2026-12-25-bed-tape-fine-rotation-sweep.md
---

# Build provisional tape-marker recognition and rotation evidence pipeline

## Summary

Added an offline pipeline for the four handwritten bed tape symbols A-D. It
turns a stopped-angle camera sweep into strict provisional observation records,
classifies temporally averaged frames against session-local exemplars, and
reports controller tracking residuals plus reverse-versus-forward image
displacement.

This is recognition and measurement infrastructure for the future
G-code-versus-drawing reconciliation loop. It deliberately does not register
paper, fit `c_old + delta`, activate a bed mesh or change G-code.

## Reason

The 2026-12-25 reconnaissance showed that the low-light fixed camera can reveal
A-D only after averaging and enhancement. The next useful slices were to make
that evidence durable, separate from authoritative `BedRegistration`, and
quantify what the labels can measure before the fiducial ring exists. The
letters provide artwork-independent physical control points, but without the
B00-B19 ring they provide no exact fiducial-relative angle or absolute
Theta-zero truth.

## Implementation

- `provisional_markers.py` defines immutable controller evidence, label
  observation, step, session and descriptive-statistics records. Fixed
  authority fields cannot be changed through construction or JSON loading.
  Frame IDs, SHA-256 values, commanded and observed work-A, machine A, pixel
  geometry, confidence, quality and margin are retained.
- `provisional_rotation.py` converts work-A to bed degrees, reports signed
  residuals, matches the same label and nominal angle across direction, and
  records reverse-minus-forward pixel/orientation difference separately from
  controller-coordinate backlash. It also supports diagnostic algebraic image
  arc fits.
- `tools/provisional_tape_vision.py` segments blue tape, rejects long blank
  strips, rectifies the square label, subtracts smooth tape illumination and
  classifies dark ink using rotated/scaled normalized correlation.
- `tools/provisional_tape_session.py` verifies all frame hashes, applies the
  measured 90-degree CCW operator-view rotation, averages each burst, performs
  local-contrast enhancement, runs the recognizer and emits both a provisional
  session and an evidence report.

## Verification

- Fine bench sweep: 31 stopped-angle jobs (16 forward, 15 reverse), 248 unique
  eight-frame captures; every job completed with controller `Idle` and
  `homed/registered/penClear/parked` true. The return job ended at work-A
  `4331.819`, physical 360 equivalent, with all evidence still true.
- Held-out fine-sweep recognition against coarse averaged exemplars accepted
  20 of 31 views (10 forward and 10 reverse) with **zero accepted label
  conflicts**. Eleven views at visibility extremes were rejected rather than
  guessed. Ten accepted poses form matched forward/reverse pairs.
- Across accepted observations, controller-reported bed angle versus nominal
  target had `0.016621` degree maximum absolute residual, `0.008942` degree RMS,
  and `-0.007467` degree mean. This is open-loop controller-coordinate
  telemetry, not optical angle accuracy.
- Reverse minus forward image difference across ten pairs had mean centre
  distance `3.001` px and maximum `5.760` px; mean absolute tape orientation
  change was `0.256` degrees. Both image axes shifted positively in every pair.
  With one pair per pose this is direction-dependent evidence, not isolated
  mechanical backlash or repeatability.
- There was one visit per direction at each accepted pose. Same-direction
  repeatability is therefore not established; `sample_count=1` statistics in
  the JSON are descriptive only. The accepted labels also cover only 10-20
  degree nominal arcs, so fitted circle centres/radii are short-arc diagnostics
  and not calibrated orbit geometry.
- Python 3.13: 13 provisional-marker and 18 provisional-rotation tests passed.
  Python 3.12/OpenCV: 5 tape-vision and 3 session-integration tests passed,
  including real fine-sweep hash verification and the 20/0/10 recognition
  result. `py_compile` passed for all new modules.

## Struggles and rejected approaches

- A straight single-frame classifier was not usable on the noisy OV5647
  frames; temporal averaging was required.
- Rotation analysis initially assumed one nominal angle per label per sweep.
  The physical fine sweep legitimately visits the same label at adjacent
  angles, so validation now preserves direction coherence while allowing
  multiple positions in one pass.
- Residual statistics initially normalised a small negative mean into roughly
  `359.99` degrees. The circular centre is now converted to the signed range
  before unwrapping, with a regression test.
- Controller work-A is identical on the forward and reverse visits because it
  is the commanded coordinate. Reporting that zero as mechanical backlash was
  rejected; pixel-space direction difference is reported separately.

## Risks and follow-up

The ring remains the prerequisite for authoritative angular registration.
Before using these observations for calibration, repeat the same pose
direction multiple times to separate noise/processing bias from hysteresis,
then add independent held-out lighting and exposure captures. Calibrated
intrinsics, known tape coordinates and the ring handoff are still required
before diagnostic ink residuals can promote any mesh candidate.

The long-run handoff is intentional: pre-ring records keep their immutable
provisional flags, and the future ring commission record references their
session hashes. Fit the ring from B00-B19 first; then treat projected A-D
residuals as independent ring/camera/motion checks across angles and
directions. The same points remain a compact regression set after camera
recalibration or maintenance and diagnostic controls beside later ink
residuals. They do not replace paper registration or authorize `c_old+delta`.

## Files

- `software/converter_core/post_print/provisional_markers.py`: provisional
  observation schema and authority guards.
- `software/converter_core/post_print/provisional_rotation.py`: rotation,
  direction-difference and diagnostic arc analysis.
- `software/converter_core/post_print/__init__.py`: public package exports.
- `tools/provisional_tape_vision.py`: tape segmentation and label classifier.
- `tools/provisional_tape_session.py`: verified sweep-to-session integration.
- `software/tests/test_provisional_markers.py`,
  `software/tests/test_provisional_rotation.py`,
  `tools/tests/test_provisional_tape_vision.py`,
  `tools/tests/test_provisional_tape_session.py`: regression coverage.
- `software/README.md`: current-state capability and command.
- `docs/research/2026-12-25-bed-tape-symbols-provisional-reconciliation.md`:
  implemented slice and limits.
- `docs/report/lab-notes/2026-12-25-bed-tape-fine-rotation-sweep.md`: bench
  evidence and exact supporting artifacts.
- `docs/research/assets/2026-12-25-bed-tape-fine-*.json` and contact sheet:
  captured sweep manifest, provisional session, analysis report and visual
  evidence.
- `docs/report/lab-notes/README.md`, `docs/project/ENGINEERING_LOG.md`:
  evidence index and chronological milestone.
