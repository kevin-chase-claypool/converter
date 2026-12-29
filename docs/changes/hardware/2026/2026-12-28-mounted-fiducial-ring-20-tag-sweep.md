---
id: HW-20261228-002
date: 2026-12-28
category: hardware
affected_categories:
  - hardware
  - rp23cnc-software
  - windows-software
status: verified
components:
  - camera-inspection/fiducial-ring
tags:
  - camera
  - fiducial-ring
  - apriltag
  - tag36h11
  - imx477
  - rotation
  - validation
related:
  - HW-20261228-001
  - RPSW-20261228-002
---

# Validate all 20 temporarily mounted fiducial tags

## Summary

The printed 20-tag `tag36h11` ring was temporarily taped to the rotating bed
and swept past the fixed IMX477. All IDs `B00-B19` decoded from stationary
`1920x1520` captures. This validates optical readability at the current
pen-safe mounting height; it does not commission final ring fastening,
angular truth, orbit geometry or mesh activation.

## Reason

The owner printed and placed the prototype ring and asked for a complete
readability sweep. The first frame yielded three clean IDs; a guarded
36°-bed-angle sweep was needed to bring every tag through the central
detection zone.

## Implementation and procedure

- Captured direct ESP32 JPEGs, bypassing Pi preview/cache.
- Used OpenCV `DICT_APRILTAG_36h11`.
- Rotated the bed through ten stationary orientations at 36° bed increments
  (`433.19664` A motor-degrees per step) and returned to registered A0.
- Gantry was kept pen-clear/parked during job execution via standard job
  footers. Full sweep was run through the Pi Sender owner lease and guarded
  job API.

## Verification

- Default adaptive detector decoded 19 IDs across sweep frames 0–9.
- `B11` decoded in frame 9 with CLAHE `clipLimit=3.0`, tile `8×8`, adaptive
  threshold constant `12`, minimum perimeter rate `0.01`.
- Observed complete-tag side lengths ranged about `67-71 px`; typical default
  detections were `69-71 px`, corresponding to roughly `6.8-7.1 px/module`
  across the 10-module footprint.
- Coverage: `B00` through `B19`, 20/20 unique IDs.
- Final controller state: Idle/fresh, work A `0`, homed/registered/pen-clear/
  parked all true, gantry at machine `X=-10,Y=-436`.

## Struggles and rejected approaches

- Two early `P113` calls failed to latch because the controlled registration
  scan was not yet stable from the prior parked state; subsequent guarded
  registrations completed and latched correctly.
- `P116` after registration cleared the Sender's registered latch even though
  the controller G54 offset remained updated. The successful sweep therefore
  ran jobs immediately after a completed `P113` without an intervening P116.
- Sender persistent job capacity is 64; temporary `/run` systemd override set
  `Sender__MaxPersistedJobs=128` for the sweep. No permanent configuration was
  changed.
- One intermediate sweep stopped at job 5 because of that capacity. Sweep
  images and jobs were restarted cleanly after capacity increased.

## Risks and follow-up

- Ring remains temporary-taped. Glue residue, tape placement and current
  registration were adequate for detection but are not final mechanical
  retention.
- Validation establishes identity readability only. It does not yet measure
  tag-center covariance, fitted orbit center/radius, angular residuals,
  absolute angular truth, permanent retention repeatability or bed-mesh
  update eligibility.
- Next: final ring fastening, multi-angle geometry fit and covariance capture.

## Files

- `docs/report/lab-notes/2026-12-28-mounted-fiducial-ring-20-tag-sweep.md`.
- Camera handoff, architecture and engineering log.
