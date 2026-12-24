---
id: WSW-20261223-003
date: 2026-12-23
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - software/converter_core/post_print
  - software/converter_core/job_manifest.py
  - software/converter_core/gcode.py
  - software/converter_core/__init__.py
  - hmi/app.js
  - hmi/tests/smoke.cjs
tags:
  - synthetic
  - post-print
  - operator-workflow
  - sqlite
  - job-manifest
  - fiducials
  - ink-extraction
  - hmi
related:
  - ADR-021
  - WSW-20261223-002
  - WSW-20261223-001
---

# Implement the hardware-independent post-print workflow swarm

## Summary

Implemented the stages that can be completed without a mounted camera or
physical fiducial ring. The new code provides a restart-safe optional
recalibration state machine, durable SQLite generation/activation store,
automatic converter job-manifest sidecar, synthetic fiducial registration,
synthetic dark-ink extraction, an end-to-end candidate promotion test and a
matching HMI demo lifecycle.

All hardware actions remain absent or explicit simulations. No live Pi sender,
camera capture, Windows service, machine motion or profile activation was
added.

## Reason

ADR-021 makes operator ease of use the priority: run the current print with
pinned `c_old`, offer analysis only after safe completion/park, show validated
candidate mesh-delta/accuracy metrics, then activate `N+1` only when the
operator judges the change worthwhile. The software contracts, persistence
and operator flow can be proven
before the camera or ring is installed.

## Implementation

- `post_print/workflow.py` defines deterministic states/transitions,
  `PrintCompletionEvidence`, adapter protocol, synthetic adapter and
  `WorkflowCoordinator`. Safe completion requires normal program end, drained
  sender, controller Idle and confirmed pen park. Keep-current skips every
  adapter call. Acceptance automatically runs scan, sync, analyze and validate;
  only passing validation reaches `AWAITING_APPROVAL`. Candidate change
  summary and validation report are persisted before explicit Apply.
- `post_print/store.py` adds SQLite/WAL persistence for jobs, pinned profiles,
  transactions, approved generations and atomic activation. It rejects stale
  revisions, makes repeat activation idempotent, retains current plus two
  previous generations and protects older profiles referenced by unresolved
  jobs.
- `post_print/fiducials.py` defines the current 20-tag/18°-pitch/9°-tilt
  layout, rejects unknown/missing/duplicate/low-quality/insufficient-coverage
  observations, fits relative center/phase/B00 zero with bounded uncertainty,
  and explicitly reports `absolute_angular_truth=False`. The optional OpenCV
  adapter decodes tag36h11 images; the fit itself is pure Python.
- `post_print/ink_extraction.py` turns synthetic grayscale/RGB dark-line images
  into existing `ObservedStroke` paper-frame records through thresholding,
  component filtering, Zhang-Suen thinning, skeleton-chain extraction and
  simplification. No expected-stroke matching occurs there.
- `job_manifest.py` derives `xytheta-post-print-job-v1` from the actual typed
  `ProgramPlan` and emitted program. It pins SVG/G-code SHA-256, converter/
  settings identity, full compensation profile, paper-to-bed placement and
  stable contour-derived stroke IDs with paper/bed/theta/controller-A samples.
  `gcode.convert_file` writes a canonical sidecar atomically without changing
  emitted G-code bytes. Uncompensated output pins an explicit identity profile.
- `post_print/__init__.py` exposes the workflow/store/fiducial/ink APIs.
- `hmi/app.js` demo offers **Keep current mesh** or **Analyze for new mesh**.
  After evaluation it displays mean/max mesh delta and baseline/candidate RMS
  with **Apply new mesh** / **Keep current mesh**. Decline never scans; Keep
  Current after validation leaves CAL-003; only Apply promotes CAL-004.

## Verification

- New Python 3.13 suite: **34 passed, 1 optional OpenCV skip** across core
  post-print analysis, workflow/store, fiducial fit, ink extraction, job
  manifest and end-to-end synthetic promotion.
- Complete converter discovery: **873 tests passed, 2 expected skips**
  (OpenGL context and optional OpenCV adapter under Python 3.13).
- Python 3.12 with OpenCV: fiducial suite **7/7**, including decoding all 20
  tags from the generated ring preview.
- End-to-end pipeline uses the real residual/candidate/validation functions:
  analysis pauses awaiting approval with mesh-delta evidence; explicit Apply
  promotes generation 8, preserves completed training job on generation 7 and
  pins a fresh job to generation 8.
- `node hmi/tests/smoke.cjs`: passed, covering optional prompt, change-summary
  approval, Apply promotion to CAL-004, decline/no-scan, keep-current after
  validation and all existing offline/demo views.

## Struggles and rejected approaches

- Delegated manifest runners returned without executing the workstream. The
  parent implemented and tested the manifest sidecar directly.
- The first HMI scan card lost the `card(..., false)` terminator during the
  optional-choice edit; the smoke test caught the syntax/rendering regression
  and it was corrected.
- The synthetic workflow adapter does not parse real images or activate a
  converter profile. A separate acceptance test injects the real candidate
  pipeline; hardware adapters remain required before production use.

## Risks and follow-up

- Real camera intrinsics, perspective correction, pixel-to-plane conversion and
  mounted fiducial decode are untested. The camera is electrically ready but
  still faces the ceiling and is not mounted to the plotter.
- Synthetic ink tests are clean raster lines, not photographed pen ink. Paper
  texture, shadows, stroke width and tiling remain real-image work.
- GUI save paths other than `gcode.convert_file` must call the sidecar builder
  when integrated; direct `contours_to_gcode` callers do not automatically
  write a manifest.
- The durable store runs only locally in tests. Pi/Windows service identity,
  file synchronization, signed outcome transport, real activation and HMI
  backend wiring remain pending.

## Files

- `software/converter_core/post_print/workflow.py`, `store.py`, `fiducials.py`,
  `ink_extraction.py`, `__init__.py`
- `software/converter_core/job_manifest.py`
- `software/converter_core/gcode.py`, `software/converter_core/__init__.py`
- `software/tests/test_post_print_workflow.py`,
  `test_post_print_fiducials.py`, `test_post_print_ink_extraction.py`,
  `test_post_print_synthetic_pipeline.py`, `test_job_manifest.py`
- `hmi/app.js`, `hmi/tests/smoke.cjs`
- `software/README.md`, `hmi/README.md`, camera-inspection architecture/
  implementation/roadmap docs, ADR-021, engineering log and lab note
