---
id: HW-20261228-001
date: 2026-12-28
category: hardware
affected_categories:
  - hardware
  - windows-software
  - rp23cnc-software
status: verified
components:
  - camera-inspection
  - CAMERA_CALIBRATION_HANDOFF.md
tags:
  - camera
  - imx477
  - mount
  - orientation
  - height
  - focus
  - clearance
related:
  - RPSW-20261228-002
  - WSW-20261228-002
---

# Roll fixed IMX477 CCW90, stop at pen-limited height and refocus

## Summary

The fixed IMX477 was physically rolled 90° counter-clockwise and lowered to
the closest safe height above the moving pen. Raw `1920x1520` output and the
desktop HMI are now directly upright unmirrored landscape. After clearing
stale Pi-adapter imagery, the closer final height initially required manual
refocusing. Moving from the wrong far-focus extreme toward close focus
restored sharp, readable text at the frozen height.

## Reason

The wide 1920-pixel/75° sensor axis was needed horizontally across the
west-radius corridor. Further lowering is unsafe because the moving pen could
strike the fixed camera. The camera has a manual-focus M12 lens with no
software or motorized focus.

## Implementation

- Rolled camera module CCW90; firmware `0.2.29` keeps HMIRROR/VFLIP off.
- `WSW-20261228-002` displays the raw upright landscape directly.
- Froze mount height at the owner-verified pen-clearance limit.
- Moved the manual focus ring from the far-focus extreme toward close focus.

## Verification

- True final-height defocused baseline: `254,641` bytes, SHA-256
  `4ad43e4781706eb02e2e8337048951a21b61dcb17bfe1237825fd6030c73e1da`.
- Pulling focus fully back made the image worse.
- The focused final frame was `368,831` bytes, SHA-256
  `ab99d468b1acdbd2d9492367e58fe339ae7f9780f7d9a473c7675a9cfb6d6a0c`;
  headline and small body text were clearly readable.
- On identical final-height ROIs: headline normalized Laplacian
  `0.150 -> 0.624`; headline gradient p99 `8.0 -> 72.0`; body gradient p99
  `6.0 -> 64.7`; body Laplacian variance `3.77 -> 612.8`.
- HMI verification reported preview `960x760`, identity rotation/no
  reflection, transform `matrix(1,0,0,1,-643,-441.75)`.

## Struggles and rejected approaches

- Stale Pi-adapter frames briefly made the old height look current.
  Restarting the adapter, no-store requests and moving the gantry clear
  exposed the final closer frame.
- Pulling focus fully back was the wrong extreme and worsened blur. Turning in
  the opposite direction toward close focus succeeded.
- Lowering farther was rejected because of moving-pen collision.

## Risks and follow-up

- Mark/lock the focus ring at this setting; do not change the frozen height.
- Record the exact perpendicular lens-to-bed distance.
- The white sheet remains bright under bed-dominated auto-exposure. Use a
  medium-gray target or reduced diffuse light for final contrast/intrinsics
  work.

## Files

- `CAMERA_CALIBRATION_HANDOFF.md`, `camera-inspection/architecture.md`,
  `docs/hardware/BOM.md`, `firmware/README.md`,
  `firmware/esp32p4_eth/README.md`, `docs/research/2026-12-25-imx477-b0271-prearrival-integration.md`.
- `docs/report/lab-notes/2026-12-28-imx477-ccw90-safe-height.md`.
- Paired HMI `WSW-20261228-002` on `v2/csharp-desktop`.
