---
id: WSW-20261225-004
date: 2026-12-25
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: implemented
components:
  - software/converter_core/post_print/commissioning.py
  - software/converter_core/post_print/commissioning_contracts.py
  - software/converter_core/post_print/commissioning_camera.py
  - software/converter_core/post_print/commissioning_ring.py
  - software/converter_core/post_print/color_stability.py
  - tools/camera_ring_bringup.py
  - tools/camera_color_stability.py
tags:
  - camera
  - fiducial-ring
  - commissioning
  - acceptance
  - imx477
related:
  - RPSW-20261225-002
  - WSW-20261225-003
  - ADR-021
---

# Guided camera and fiducial-ring bring-up with acceptance bundle

## Summary

The operator now has a plain-language, read-only bring-up checklist for the
waiting IMX477 and fiducial-ring installation. It evaluates six explicit
`pass` / `fail` / `pending` gates, always names the next action, and saves a
checksummed `xytheta-camera-ring-installation-v1` bundle with evidence hashes,
tool/firmware versions, relative ring orbit metrics and no motion or mesh
authority.

The final states are distinct:

- `incomplete` - evidence is still pending;
- `provisional_no_ring` - camera checks passed, recognition only;
- `ring_calibrated` - ring reference accepted, independent A-D still pending;
- `accepted` - ring and independent A-D check both passed;
- `blocked` - supplied evidence failed and must be corrected.

No physical IMX477, ring or mesh claim is made by this change.

## Reason

The camera arrives before the ring and the owner needs the post-installation
process to remain easy for the operator. Existing numerics were separate
commands and records: `/camera/status` detection, checksummed still capture,
stability sampling, checkerboard intrinsics, tag36h11 decode/orbit fit and
provisional A-D observations. Without one acceptance layer it was easy to
confuse a readable image with a calibrated lens, readable tags with an
accepted orbit, or an absent ring with permission to update the bed mesh.
ADR-021 makes the downstream `c_old + delta` decision explicitly optional and
operator-approved, so bring-up must stop at installation evidence and never
activate a profile.

## Implementation

- `post_print/commissioning.py` orchestrates the six-step guide and bundle;
  focused sibling modules own immutable contracts/policy, camera gates and
  ring/tape gates. This keeps the implementation reviewable instead of one
  oversized module. `CommissioningPolicy`, normalized step evidence,
  ring-image decode result, evidence references and the immutable
  canonical-SHA-256 bundle live in the contract module. Loading a bundle
  recomputes its hash and rejects tampering.
- Camera detection distinguishes OV5647 `0x5647` and IMX477 `0x0477`, permits
  a normalized Pi-adapter status to show readiness while leaving sensor
  identity pending, and records OV low-luma-guard state without imposing it
  on IMX477.
- Preview/framing validates a fresh checksummed full-resolution still, rejects
  preview-stream evidence and records four operator-attested coverage
  answers plus optional working distance. This is explicitly not presented
  as automatic computer vision.
- Stability evaluation moved into `post_print/color_stability.py` and is
  re-exported by the existing live sampler, so the sampler and acceptance
  bundle share one pure threshold implementation.
- Checkerboard calibration, ring completeness/orbit fit and independent tape
  residual checks reuse existing camera/fiducial math. The ring evidence adds
  center plus mean/min/max orbit radius, radial RMS from 215.9 mm, angular
  RMS/maximum and rotation sigma. The existing `absolute_angular_truth:false`
  boundary is preserved.
- `tools/camera_ring_bringup.py` renders the human checklist, can invoke the
  existing OpenCV checkerboard adapter and optional tag decoder, records raw
  evidence/image SHA-256 values, and writes the named installation JSON
  atomically. Exit codes are `0` accepted, `1` blocked and `2`
  pending/incomplete. It reads files only and issues no GET or motion command.
- The bundle fixes all of `motion_commands_issued`, `gcode_changed`,
  `bed_mesh_changed`, `mesh_update_authority` and
  `profile_activation_authority` to false and embeds the safe-park-gated
  ADR-021 post-print path.

## Verification

- Python 3.13 targeted suite:
  `software.tests.test_post_print_commissioning` plus
  `tools.tests.test_camera_color_stability`: **17 passed, 1 optional OpenCV
  skip**. Cases cover empty guide, OV/IMX/mismatch readiness, preview/hash/
  timestamp/framing rejection, stability pass/fail/inconsistency, calibration
  gates, ring decode/orbit/noise/missing-tag contradictions, tape label/
  residual gates, all operator state transitions, CLI full-file evaluation,
  hashing round-trip/tamper rejection and mocked checkerboard invocation.
- Python 3.12 OpenCV optional case:
  `test_optional_opencv_ring_preview_decodes_complete_set`: **1 passed**; all
  20 generated B00-B19 tags decoded with minimum quality above 0.5.
- `python -m py_compile` passed for the new module, CLI, stability module and
  test module.
- Full Python 3.13 software suite on the final split implementation:
  `python -m unittest discover -s software/tests`: **941 tests passed** in
  304.176 s with 3 expected optional/OpenGL skips. The targeted 17-test
  commissioning/stability suite and Python 3.12 OpenCV decode case also
  passed after the maintainability-only module split.
- `tools/docs_index.py --write` and `--check`: **passed** for 647 change notes
  (run again after recording this result).

## Struggles and rejected approaches

- Treating a Pi-adapter `Ready` payload as complete detection would hide that
  it normalizes away sensor identity; the gate stays pending until the
  direct `/camera/status` record supplies `sensor` and `sensor_chip_id`.
- A passing top-view tag decode was not treated as orbit calibration. Decode
  completeness and multi-angle center/radius/phase fitting remain separate
  evidence inputs and evidence statuses.
- The tape check accepts an explicit `independent_of_ring_fit: true`
  declaration plus optional pre-ring session hash, but cannot prove physical
  independence. It records that limit rather than overstating the check.

## Risks and follow-up

- The checkerboard RMS (1.0 px from at least 8 views), stability thresholds
  and A-D residual limits are configurable bring-up gates, not approved
  production tolerances. Measure and tune them from real IMX477/ring data.
- Framing coverage is operator-attested. Automatic bed-center/outer-ring
  visibility detection and embedding the checklist into the deployed HMI/phone
  remain follow-up UI work after the physical camera is installed.
- Real IMX477 PSRAM/JPEG behavior, lens focus/FOV, tag decode margin, ring
  first-article dimensions and mirror-free handedness remain hardware gates.
- A ring fit commissions the installation relative to its calibrated
  observation plane; it is not independently measured absolute angular truth.
  Physical repeatability and the later paper/ink validation gates remain
  required before any ADR-021 candidate can be approved.

## Files

- `software/converter_core/post_print/commissioning.py`: public facade and
  bundle orchestration.
- `software/converter_core/post_print/commissioning_contracts.py`: guide,
  policy, immutable records, evidence hashing and bundle verification.
- `software/converter_core/post_print/commissioning_camera.py`: detection,
  still/framing, stability and calibration gates.
- `software/converter_core/post_print/commissioning_ring.py`: ring decode/
  orbit and independent tape gates.
- `software/converter_core/post_print/color_stability.py`: shared pure
  stability summary/threshold implementation.
- `software/converter_core/post_print/__init__.py`: public exports.
- `tools/camera_ring_bringup.py`: operator CLI and evidence file hashing.
- `tools/camera_color_stability.py`: imports the shared pure gate.
- `software/tests/test_post_print_commissioning.py`: offline acceptance
  matrix, CLI, checkerboard adapter and optional OpenCV tests.
- `software/README.md`, `docs/integration/INTERFACES.md`,
  `camera-inspection/roadmap.md`: current usage, record contract and status.
- `docs/project/ENGINEERING_LOG.md`: chronological milestone.
