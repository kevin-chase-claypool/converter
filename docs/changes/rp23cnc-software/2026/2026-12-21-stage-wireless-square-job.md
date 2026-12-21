---
id: RPSW-20261221-009
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - samples/svg/simple-2in-square-letter.svg
  - samples/gcode/simple-2in-square-letter.gcode
  - RPI4-HMI converter-v2-sender.service
tags:
  - sender
  - grblhal
  - letter
  - 2-inch
  - square
  - preview
  - validation
  - completion
related:
  - RPSW-20261221-008
  - docs/report/lab-notes/2026-12-21-wireless-supervised-p113.md
---

# Stage a converter-generated wireless 2-inch square job

## Summary

Added a 2-inch square centered on U.S. Letter portrait paper, generated it
with the production Python converter, deployed the completion-aware Sender
release to RPI4-HMI, and uploaded/validated the immutable job without enabling
motion.

## Reason

The operator requested a simple 2-by-2-inch drawing on 8.5-by-11-inch paper
as the first wireless end-to-end print. This exercises converter planning,
profile identity, P115 transitions, completion evidence, and park without the
complexity of a dense production image.

## Implementation

- Added an SVG page of `215.9 x 279.4 mm` with one `50.8 x 50.8 mm` square
  centered on the paper.
- Generated 33 lines using fixed-bed `A0` XY motion, U.S. Letter portrait,
  `0.15 mm` pen setting, 700 mm/min drawing, 3000 mm/min travel, P115
  handshake, and final G53 park.
- Deployed release `57815d7e-dirty-20261221215556` with the real transport
  still read-only and no hardware authority.
- Configured the Sender active profile ID
  `simple-square-letter-0.15-xy`, uploaded the exact G-code, and validated it.

## Verification

- Converter output: one contour, 33 G-code lines, fixed XY, A0.
- Uploaded job ID: `58f6082b1daf-f9df97d3`.
- Immutable SHA-256:
  `58f6082b1dafb27ecd422e927bbad64b4ecdbb0fe5943899a01c8b6eac67603f`.
- Job validated at revision 2; owner lease released.
- Deployed release health remained `grblhal-telnet`, connected fresh Idle,
  zero position when staged, with `hasHardwareAuthority=false`.
- No drawing motion, pen-down command, or controller setting change occurred
  in this milestone.

## Struggles and rejected approaches

The original Sender would leave a finished real job Running because it had no
trusted completion source. Finishing the physical drawing before adding that
bridge was rejected; RPSW-20261221-008 was implemented and deployed first.
Using the old rotating-bed default was also avoided for this small central
test: fixed A0 isolates the gantry and removes bed-rotation error.

## Risks and follow-up

- The drawing has not yet been run; physical pen installation, paper
  placement, a supervised re-registration/clear evidence cycle, Preflight,
  Start, observed paper result, and automatic Completed state remain pending.
- The 0.25 mm park completion tolerance and loaded tooth-skip settings still
  need this live drawing observation.
- Reconnect and character-counting flow control remain open.

## Files

- `samples/svg/simple-2in-square-letter.svg`: source artwork.
- `samples/gcode/simple-2in-square-letter.settings.json`: converter settings.
- `samples/gcode/simple-2in-square-letter.gcode`: generated immutable plan.
- `v2/deploy/rpi4/README.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: deployed release and staged-job record.
