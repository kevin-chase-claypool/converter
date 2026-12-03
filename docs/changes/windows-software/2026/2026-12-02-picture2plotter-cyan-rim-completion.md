---
id: WSW-20261202-004
date: 2026-12-02
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/kinematics.py
  - software/tests/test_kinematics_choice.py
  - samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Cyan-FillCompletion.gcode
tags:
  - shared-a
  - picture2plotter
  - contour-order
  - missing-fill
related:
  - WSW-20261202-002
  - WSW-20261202-003
  - ADR-016
---

# Restore the missing Picture2Plotter Cyan rim fill

## Summary

Fixed the optimized contour planner silently omitting 25 valid Cyan scanlines
at the top rim of the Picture2Plotter page. Added a separate Cyan completion
program for the already-issued set.

## Reason

The replacement Cyan G-code contained only 142 of 167 clipped contours.
Its drawing extents stopped at machine Y `124.158 mm`, while the other layers
reached about `178 mm`. The missing 25 horizontal fill lines occupied the
positive-Y rim band above the emitted extent.

The planner limits its spatial candidate search to a ring count derived from
the bed. The existing ring count covered only one bed radius, although the
next active contour could lie across the full bed diameter. With many clipped
open scanlines whose endpoints all sit on the reachable rim, the search
incorrectly concluded that no candidates remained after exhausting the
nearer ring.

## Implementation

`kinematics.py` now permits the complete bed diameter in the contour
candidate search. A regression constructs 167 clipped rim scanlines and
requires every source contour to survive optimized ordering.

`Golden Sunset Winter Family Selfie-Cyan-FillCompletion.gcode` contains only
the 25 omitted Cyan scanlines. It uses the same `0.95` scale, page frame,
`f85ec410dbac` bed compensation, Xθ/Yθ motion, and shared-A identity
`shared-a-c89aba93371f` as the issued set.

## Verification

- Before the fix, the new regression retained only 148 of 167 contours; after
  the fix it retains all 167.
- The supplemental program contains 25 Cyan pen-down starts and 87 drawing
  moves.
- Its drawing bounds are X `-126.2504..125.1021 mm` and Y
  `125.4439..177.7583 mm`, filling the omitted positive-Y rim band.
- The completed supplement uses the issued set's `F2800` draw feed. The first
  helper run mistakenly inherited the converter default `F700`; it was
  regenerated with identical geometry and shared-A identity after the slower
  feed produced a localized over-ink artifact at its upper-left start.
- `py tools/check_gcode_motion.py <supplement> --strict` passes with a
  `0.041 mm` worst bed-path bow, no bed-step violation, and no bare `G0`
  rotation.
- The full converter suite passes 753 tests with one expected OpenGL skip.
- Documentation indexes rebuild and validate.

## Struggles and rejected approaches

Regenerating the complete four-color set was rejected for the immediate
physical recovery because the existing Yellow/Cyan sheet already contains the
other cyan rows. The supplement is narrowly limited to the omitted rim region.
The first supplemental file used `F700` because it was generated from a fresh
offscreen editor instance rather than the active `F2800` settings. The visible
damage at the first pen-down matched that wrong feed. The final committed file
keeps the same compensated path and changes every draw feed to `F2800`.

## Risks and follow-up

Run the supplement on the same mounted sheet without another HOME, REGISTER,
work-offset change, or paper movement. It repairs the already-issued set; a
future full conversion uses the corrected planner and should contain all
167 Cyan contours directly. Physical registration and ink coverage remain
subject to the four-color coupon. If the earlier `F700` supplement was already
printed and shows over-inking, use a fresh sheet rather than printing the
corrected supplement over that damaged region.

## Files

- `software/converter_core/kinematics.py`: search the full bed diameter for
  remaining contours.
- `software/tests/test_kinematics_choice.py`: regress complete rim-scanline
  ordering.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Cyan-FillCompletion.gcode`:
  supplemental Cyan rim-fill program.
