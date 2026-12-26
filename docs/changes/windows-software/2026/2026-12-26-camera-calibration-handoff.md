---
id: WSW-20261226-002
date: 2026-12-26
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: implemented
components:
  - CAMERA_CALIBRATION_HANDOFF.md
  - camera-inspection/architecture.md
  - docs/START_HERE.md
tags:
  - handoff
  - camera
  - fiducial-ring
  - rolling-calibration
---

# Add authoritative camera/ring calibration handoff and fix stale navigation

## Summary

Added a root-level end-to-end handoff for a future person or AI session
continuing the camera-inspection, fiducial-ring and rolling bed-calibration
work. It records the goal, hardware/software state, implemented commits,
operator workflow, capture/compute boundary, Pi resource constraints,
360-degree capture requirements and timing calculations, open A-D policy,
test status and prioritized next actions.

The camera architecture and navigation now point to that current handoff.
Old CoreZB/CoreXY planning documents carry prominent historical override
banners so they cannot be mistaken for active architecture.

## Reason

No single existing Markdown file was sufficient to seed a new thread. The
historical `docs/HANDOFF.md` contained no current IMX477, fiducial-ring,
guided-bring-up or covariance material; `camera-inspection/architecture.md`
still mixed obsolete CoreZB and OV5647 assumptions with current work; and
older camera/HMI notes still proposed a moving camera gantry that the owner
explicitly removed. A swarm independently audited the draft and found these
remaining contradictions.

## Implementation

- `CAMERA_CALIBRATION_HANDOFF.md` at repository root gives future sessions a
  single entry point while requiring them to read `AGENTS.md`, every root
  Markdown file, `docs/START_HERE.md`, ADR-020/021/023 and source evidence.
- The handoff distinguishes verified current OV5647 from compiled but
  hardware-unqualified IMX477, generated but uncommissioned ring files, and
  offline/synthetic software from live Pi/Windows adapters.
- It records the actual Pi/Windows split: ESP32 captures, Pi capture/package
  layer saves full-resolution evidence, and Windows owns covariance-aware
  fitting/validation. Monitoring preview is never metrology.
- It makes the A-D policy explicit: conceptually optional after ring
  commissioning, currently required for the `accepted` label but not for
  `ring_calibrated`.
- It records that a 360-degree capture has no mandatory panorama and is not a
  complete metrology package until coverage, sharpness, per-frame pose and a
  closed checksummed manifest are present. Current `capture_session` lacks
  controller-pose synchronization.
- It records calculated—not measured—timing: about 8.75 s for an ideal
  continuous revolution at current `$113 = 30000 motor deg/min` and
  `$123 = 6000 motor deg/s^2`, with 24/48/72-stop motion-only times of about
  10.7/12.7/14.7 s and a planning range of roughly 20–40 s including dwell.
- `camera-inspection/architecture.md` was refreshed to the fixed west-side
  camera and rotating bed; old camera/HMI plans received historical override
  banners; `README.md`, `docs/README.md`, `docs/START_HERE.md` and
  `docs/HANDOFF.md` now establish the correct reading route.

## Verification

- Three independent swarm roles produced the draft handoff, refreshed stale
  architecture/navigation files, and performed a read-only fact audit against
  Git history, ADR/source documents and current controller constants.
- Root review corrected the Pi-library wording, distinguished the deployed
  still proxy from the future archive/package layer, and added historical
  banners to all stale camera/HMI documents found by the audit.
- Independently recomputed rotation motion times from current controller
  settings, including trapezoidal acceleration/deceleration and per-stop
  dwell columns.
- `git diff --check` and final link/claim inspection passed. Documentation
  index write/check passed for **649** change notes.

## Struggles and rejected approaches

- Updating one new file alone would leave old CoreZB documents able to
  mislead a future agent. The resolution keeps historical detail but adds
  explicit current-architecture banners rather than deleting provenance.
- A narrative-only Markdown handoff can drift from source. The document
  therefore records commit hashes, links authorities and instructs future
  agents to inspect code/tests; it does not claim to replace them.
- The timing table is deliberately labeled theoretical. IMX477 exposure,
  motion blur, cadence, JPEG size and coverage are unmeasured hardware gates.

## Risks and follow-up

- Update `CAMERA_CALIBRATION_HANDOFF.md` whenever IMX477 is installed,
  fiducial-ring measurements complete, the A-D acceptance policy changes, or
  live Pi capture/transfer/UI integration is implemented.
- The handoff is current at commits through `4d71032d`; Git history after that
  point must be reviewed for newer camera/calibration decisions.
- Open A-D semantics remain a product-policy choice, not settled by this
  documentation change.

## Files

- `CAMERA_CALIBRATION_HANDOFF.md`: comprehensive future-session handoff.
- `README.md`, `docs/README.md`, `docs/START_HERE.md`, `docs/HANDOFF.md`:
  authoritative navigation and historical pointer.
- `camera-inspection/architecture.md`: refreshed current camera architecture.
- `camera-inspection/README.md`, `calibration.md`, `hardware-inventory.md`,
  `IMPLEMENTATION_PLAN.md`, `inspection.md`, `touchscreen.md`, `roadmap.md`,
  `hmi/README.md`: historical override banners for removed CoreZB/CoreXY
  assumptions.
- `docs/project/ENGINEERING_LOG.md`: chronological milestone.
