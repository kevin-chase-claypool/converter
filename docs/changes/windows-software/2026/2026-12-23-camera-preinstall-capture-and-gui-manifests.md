---
id: WSW-20261223-004
date: 2026-12-23
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: implemented
components:
  - software/qt_svg_to_gcode.pyw
  - software/generator_tabs/cmyk_tab.py
  - software/converter_core/post_print/camera_model.py
  - software/converter_core/post_print/still_capture.py
  - tools/cad/generate_camera_targets.py
  - camera-inspection/camera-calibration
tags:
  - camera-calibration
  - ov5647
  - intrinsics
  - undistortion
  - homography
  - still-capture
  - job-manifest
  - gui-save
  - calibration-targets
related:
  - WSW-20261223-003
  - ADR-020
---

# Prepare mounted-camera qualification and finish GUI job-manifest emission

## Summary

Completed the work that can be staged before the OV5647 faces the bed and
before the permanent fiducial ring is installed:

- interactive single-file GUI saves now emit the executed-job manifest;
- supported CMYK/batch saves carry per-channel plan provenance into the same
  sidecar emitter;
- a versioned pinhole/Brown-Conrady camera model performs projection,
  undistortion, homography fitting and pixel-to-calibrated-plane mapping;
- optional OpenCV multi-view checkerboard calibration supplies real
  intrinsics when run in the Python 3.12 camera environment;
- read-only still capture performs one bounded GET, validates JPEG, records
  SHA-256/dimensions/time and writes image/metadata atomically;
- printable temporary checkerboard, 200 mm ruler and B00-B19 tag sheet are
  generated with dimensions and hashes.

No camera setting, motion, profile activation or physical-mount claim was
added.

## Reason

The camera will be mounted tomorrow, but the ring will still be absent.
Mounted optics can nevertheless be qualified with independent paper targets,
and real GUI saves must already carry job identity before the Pi/Windows
inspection path can work on production prints.

## Implementation

- `ConvertWorker.run` plans once, emits unchanged compensated G-code, hashes
  the source, builds `xytheta-post-print-job-v1`, writes `*.job.json` and logs
  the sidecar.
- `MainWindow.analyze_program` retains source SVG/contours/plan/settings.
  `export_program_set` accepts optional per-entry manifest sources. CMYK passes
  them only when the host exporter advertises the parameter, preserving test
  doubles and older host adapters.
- `post_print/camera_model.py` stores `fx/fy/cx/cy`, Brown-Conrady
  `k1/k2/p1/p2/k3`, image size, timestamp/source and canonical SHA-256. It
  implements ideal→distorted projection, iterative inverse distortion, DLT
  homography, inverse mapping and optional OpenCV checkerboard calibration.
- `post_print/still_capture.py` allows only GET, `image/jpeg`, positive
  timeout and bounded bytes. It validates the decoded JPEG through Pillow,
  writes a checksummed `.jpg` and `.json`, and explicitly records
  `motion_commanded:false`.
- `tools/cad/generate_camera_targets.py` writes vector targets plus
  `targets.json` under `camera-inspection/camera-calibration/`.

## Verification

- `software.tests.test_post_print_camera_model`: synthetic distorted-pixel /
  plane round-trips, homography inverse, serialization/hash and validation.
- `software.tests.test_post_print_still_capture`: local HTTP GET-only capture,
  checksummed JPEG/metadata, wrong content type, oversize payload and unsafe
  capture-ID rejection.
- `software.tests.test_background_save`: Qt worker writes both G-code and
  hash-pinned sidecar; emitted G-code remains unchanged.
- `software.tests.test_job_manifest`: real converter plans, row-locked profile
  recovery, identity-profile path and `convert_file` sidecar.
- `tools.tests.test_camera_targets`: manifest hashes, XML validity, 35
  checkerboard black squares and exact tag/black-module counts.
- `python -m unittest discover -s software/tests -v` passed all **878 tests**
  in 250.207 s with 2 expected optional-dependency skips.
- `python tools\docs_index.py --write` and
  `python tools\docs_index.py --check` passed for 635 change notes after the
  final documentation update.

Physical camera intrinsics, measured checkerboard pitch, tags-per-module and
focus/lighting tests remain tomorrow's evidence.

## Struggles and rejected approaches

- The initial undistortion test called projection with a homography in the
  opposite direction, producing negative synthetic pixels. Correcting the
  fixture orientation made the projection/undistortion/plane path round-trip;
  no production camera value was inferred from the synthetic parameters.
- CMYK test doubles do not accept the new manifest-source keyword, so the real
  tab inspects the exporter signature and passes provenance only when
  supported.

## Risks and follow-up

- Checkerboard/tag SVGs must be printed at 100% and measured; fit-to-page would
  invalidate square/module dimensions.
- OpenCV is installed in the Python 3.12 CAD/OpenCV environment, not the
  primary Python 3.13 test environment. The numeric model has no OpenCV
  runtime dependency; real calibration requires the optional environment.
- Paper tag patterns test decode only and must never be promoted as the
  permanent ring pose baseline.
- Tomorrow must lock focus/exposure/white balance, measure intrinsics and
  pixels/module, record native-mode/FOV behavior and verify absent-ring failure
  leaves the active compensation profile unchanged.

## Files

- `software/qt_svg_to_gcode.pyw`, `software/generator_tabs/cmyk_tab.py`
- `software/converter_core/post_print/camera_model.py`, `still_capture.py`,
  `__init__.py`
- `software/tests/test_background_save.py`,
  `test_post_print_camera_model.py`, `test_post_print_still_capture.py`
- `tools/cad/generate_camera_targets.py`, `tools/tests/test_camera_targets.py`
- `camera-inspection/camera-calibration/` targets and README
- software/camera/integration/hardware-CAD/current-state docs, lab note,
  engineering log and generated indexes
