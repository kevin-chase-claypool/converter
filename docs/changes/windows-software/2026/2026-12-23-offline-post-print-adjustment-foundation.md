---
id: WSW-20261223-001
date: 2026-12-23
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: implemented
components:
  - software/converter_core/post_print
  - software/tests/test_post_print_adjustment.py
  - docs/decisions/ADR-020-offline-post-print-calibration-analysis.md
  - camera-inspection/fiducial-ring/README.md
tags:
  - camera-inspection
  - post-print
  - calibration
  - bed-compensation
  - residual-analysis
  - synthetic-tests
  - fiducial-ring
related:
  - ADR-020
  - ADR-012
  - ADR-009
---

# Add an offline post-print adjustment foundation

## Summary

Added the first deterministic, read-only Windows-side analysis slice for the
post-print adjustment loop. It verifies pinned job/profile/registration
contracts, matches observed ink centerlines to executed trajectories, reports
missing/extra/ambiguous evidence, measures residuals, adds a residual-derived
adjustment to the approved `theta-bed-compensation-v2` profile, validates the
candidate on independent patterns, and records an explicit future-print
approval or rejection without activating anything.

The enabling 18-inch fiducial ring was assessed against the owner-confirmed
bed, stock, tape and drawing geometry. It remains on manufacturing hold because
the actual OV5647 mounted FOV/working distance, tag family/module size and
mechanical annular clearance have not been measured.

## Reason

The converter already has one production correction layer: the approved
spatially sampled bed-compensation profile applied after rotation and P100
registration. Camera residuals measured on a completed print are a suitable
source for refining that same mesh, but the project had no safe path from
captured geometry to a versioned candidate.

Applying every observed difference directly would be unsafe. A print already
contains the approved correction, paper can move independently of the bed,
ambiguous ink cannot prove which executed stroke produced it, and one print is
not independent validation. The new seam makes those distinctions explicit
before the existing compensation engine can receive a future approved update.

## Implementation

- `software/converter_core/post_print/models.py` defines canonical immutable
  job, executed-trajectory, registration, observed-stroke and inspection
  records. Records preserve paper and bed coordinates, bed angle, optional
  controller A, planned/measured paper transforms, uncertainty and tile IDs.
- `contracts.py` pins the existing profile schema, 12-hex fingerprint and full
  canonical SHA-256. It rejects a wrong profile, changed manifest/job identity,
  inconsistent executed paper/bed geometry or capture not started after the
  confirmed pen end-print park.
- `residuals.py` performs deterministic open-stroke correspondence. It reports
  identical/overlapping references and competing matches as ambiguous, counts
  missing and extra ink and lengths separately, keeps raw ambiguity evidence
  and excludes ambiguous observations from fitted samples. A measured paper
  shift blocks candidate eligibility rather than becoming a bed correction.
- `candidate.py` bins unambiguous residuals by bed angle and spatial cell,
  requires non-collinear support at multiple angles, and restores the exact
  missing term to the existing approved correction before creating a new
  `BedCompensationProfile`. The existing coverage radius, units and 5 mm bound
  remain unchanged.
- `validate_candidate` predicts complete-mesh residuals for the baseline and
  candidate on held-out jobs. It compares RMS, maximum and improvement, counts
  missing/extra strokes and lengths, and measures repeated-pattern scatter.
  Independent pattern IDs and repeated jobs are explicit gates.
- `review.py` accepts only an explicit caller decision. Approval requires a
  passing validation report and returns a new generation record scoped to
  future prints with `activation_performed: false`; rejection returns no
  generation and no profile. It performs no file, profile-store or motion
  write.
- No module in this slice imports the planner, G-code emitter, serial/network
  transport or Pi profile store. Finer adaptive mesh samples remain possible
  in the existing schema, but the default synthetic fit intentionally proves
  the safe plumbing before choosing production density.

## Verification

`software/tests/test_post_print_adjustment.py` adds eight tests using synthetic
job, stroke, registration and profile fixtures:

- translation `(0.45, -0.30) mm`, rotation `0.08 deg` and center offset
  `(0.80, -0.60) mm` residuals are recovered exactly in the noiseless
  analysis fixtures;
- fitted translation, rotation and center-offset candidates reduce predicted
  held-out RMS to `0.000000000 mm` at printed precision against baseline RMS
  values `0.540832691`, `0.066895512` and `1.414213562 mm`; the stated
  synthetic gates were RMS `0.02 mm` / maximum `0.05 mm` for the first two and
  RMS `0.05 mm` / maximum `0.10 mm` for the center-offset case;
- two identical reference strokes are flagged rather than matched, while the
  remaining unambiguous strokes alone contribute residual samples;
- missing and extra ink are counted with their lengths and prevent fitting;
- a measured `1.5 deg`, `(3.0, -2.0) mm` paper shift is separated from machine
  error and blocks a permanent candidate;
- wrong profile identity, mismatched manifest, pre-park capture and a tampered
  pinned fingerprint are rejected;
- insufficient independent/repeatable validation blocks approval but permits
  an explicit rejection;
- an approved review advances only the supplied generation record, changes no
  baseline profile JSON and records no activation or completed-job mutation.

These are software invariants, not measurements of the plotter camera or a
claim of production tolerance.

Additional verification:

- the new post-print suite plus existing bed-compensation and
  rotation-calibration suites passed **75/75** tests;
- complete converter discovery passed **846 tests with one expected
  OpenGL-context skip**;
- `tools/docs_index.py --write` rebuilt five generated indexes and
  `tools/docs_index.py --check` passed for all 626 change notes.

## Struggles and rejected approaches

- Fitting only the camera residual would discard the approved correction that
  produced the print. The candidate therefore evaluates and adds to the
  approved mesh at each fitted station.
- Replacing the mesh with raw bed-frame error would rotate the correction
  incorrectly. Candidate corrections use the existing
  `machine_frame_correction(angle, bed_error)` convention.
- Free alignment or nearest-neighbor matching would conceal global error or
  invent stroke provenance. The slice flags overlap/competing candidates and
  excludes them.
- A print-ready fiducial file was not generated. The owner-confirmed 15-inch
  stock and 14.5-inch drawing circle are larger than the older 14-inch
  camera-planning baseline, and the provisional 12 mm tag near 218 mm would
  leave only about 4.52 mm to the nominal rim before quiet-zone or fixture
  allowance. Camera FOV/scale and fastening evidence are missing.

## Risks and follow-up

- The module begins after image segmentation and registration. ESP32/Pi scan
  orchestration, capture pose records, AprilTag detection, tile stitching,
  ink extraction and overlays remain unimplemented.
- Synthetic policy thresholds are regression fixtures. Production limits must
  be set from measured camera pixel scale, registration uncertainty, ink
  centerline repeatability and independent physical prints.
- The fitting slice is deliberately coarse and handles open unambiguous
  strokes. Adaptive finer sampling needs density/coverage rules, regularization
  and region-held-out validation before promotion.
- The review record is not yet stored or activated. Pi-side schema negotiation,
  three-generation retention, rollback, job pinning and converter integration
  remain required before any approved profile affects future G-code.
- Real paper fiducials are optional in the system design, but this first slice
  requires a recorded paper-to-bed transform for a permanent candidate.
  Inferring one from artwork without hiding ambiguity is later work.
- The fiducial ring cannot be printed from current evidence. Complete the
  measurement and first-article gates in
  `camera-inspection/fiducial-ring/README.md` before releasing CAD/STL.

## Files

- `software/converter_core/post_print/`: offline contracts, residual matching,
  candidate fitting, validation and review records.
- `software/tests/test_post_print_adjustment.py`: synthetic regression suite.
- `software/README.md`: documents the implemented offline module and limits.
- `camera-inspection/README.md`, `architecture.md`, `inspection.md`,
  `calibration.md`, `IMPLEMENTATION_PLAN.md`, `roadmap.md`,
  `hardware-inventory.md` and `fiducial-ring/README.md`: implemented slice,
  ownership and ring manufacturing hold.
- `docs/decisions/ADR-020-offline-post-print-calibration-analysis.md`: lasting
  profiling and activation boundary.
- `docs/integration/INTERFACES.md`: internal offline record contract.
- `docs/hardware/MECHANICAL_FRAME.md`: fiducial-ring hardware hold.
- `docs/report/lab-notes/2026-12-23-offline-post-print-synthetic-inspection.md`
  and `2026-12-23-fiducial-ring-printability-hold.md`: exact checks and design
  evidence.
- `docs/project/ENGINEERING_LOG.md`: chronological milestone record.
