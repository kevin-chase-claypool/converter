---
id: WSW-20261210-002
date: 2026-12-10
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/gcode.py
  - software/converter_core/bed_compensation.py
  - software/tests/test_planner_coordinate_chain.py
tags:
  - planner
  - coordinates
  - bed-compensation
  - preview
  - regression
related:
  - ADR-009-post-registration-bed-compensation
  - ADR-017-typed-program-plan-boundary
---

# Add an end-to-end planner coordinate-chain audit

## Summary

Added a deterministic regression that follows one known source point through
paper placement, bed-frame planning, active bed compensation, machine travel,
pen-down, the first subdivided draw endpoint, and the exact preview. The
current planner chain does not diverge in this case.

## Reason

The ENGR4176 print showed small X/Y displacement that existing path-set parity
checks could not localize. The converter needed a tighter seam that identifies
which transform or emission boundary changes the point rather than comparing
only the final collection of paths.

## Implementation

- Added a Letter-page contour with an explicit artwork offset, an
  optimizer-selected bed-angle sequence, a required subdivision, and profile
  `f85ec410dbac`.
- Independently computed the expected paper, bed, machine, and compensated
  machine coordinates.
- Parsed the first generated travel and draw block and compared its travel
  endpoint, pen-down start, first subdivision endpoint, and final contour
  endpoint.
- Compared those coordinates with exact compensated preview moves and with the
  planned bed endpoints.

The test lives in
`software/tests/test_planner_coordinate_chain.py`. No production coordinate
transform changed because the probe did not find a failing current seam.

## Verification

```powershell
C:\Users\jacks\AppData\Local\Programs\Python\Python313\python.exe -m unittest discover -s software\tests -p test_planner_coordinate_chain.py -v
```

Result: 1 test passed. The known point follows this chain within the `0.0001 mm`
G-code formatting tolerance:

- source: `(132.950000, 127.700000)` mm
- paper/bed: `(37.500000, -16.250000)` mm
- compensated machine: `(37.913960, -16.210561)` mm
- travel endpoint and preview pen-down start: the same machine point
- first and final emitted draw endpoints: the independently computed
  compensated subdivision and contour endpoints

The active profile's correction at that point is `(0.413960, 0.039439)` mm, the
planner chooses `57` subdivision steps, and the final bed angle differs from
the start, so the check exercises compensation and X/Y/A interpolation rather
than a nominal A0-only path.

## Struggles and rejected approaches

The first probe preserved the contour's raw start even though the production
optimizer legitimately reversed its direction. The test now fixes contour order
and direction so it tests coordinate transforms rather than ordering.

A full ENGR4176 reconstruction also showed that the current source and sidecar
regenerate the expected 74,295-line, 45,148-XY-command structure. Early motion
coordinates agree with the retained file within `0.0001 mm`; later traversal
order differs, so line-by-line comparison after that point is not meaningful
without a separate path-set audit.

## Risks and follow-up

This is software-command evidence, not proof of physical placement. The active
A0 compensation field still contributes a systematic command displacement
(about `0.283 mm, 0.058 mm` mean over the retained ENGR4176 XY commands) and up
to `0.889 mm` at individual points. Whether that correction improves or
degrades paper placement remains the purpose of the existing compensated versus
uncompensated A/B print.

Do not treat compensation as the cause until that physical comparison shows the
compensated copy alone carries the displacement.

## Files

- `software/tests/test_planner_coordinate_chain.py`: end-to-end transform and
  emission regression.
- `software/README.md`: records the current coordinate-chain guarantee.
