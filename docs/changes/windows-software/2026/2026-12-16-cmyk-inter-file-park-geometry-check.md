---
id: WSW-20261216-002
date: 2026-12-16
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: verified
components:
  - tools/make_cmyk_fixed_angle_same_pen_check.py
  - samples/gcode/cmyk-fixed-angle-same-pen-park-check/
  - software/tests/test_cmyk_fixed_angle_same_pen_check.py
tags:
  - cmyk
  - fixed-angle
  - registration
  - diagnostic
  - park
  - inter-file
related:
  - WSW-20261216-001
  - ADR-100
---

# Reproduce the inter-file park in the fixed-angle geometry check

## Summary

Replaced the single continuous fixed-angle diagnostic with four independent
G-code files that reproduce the production per-file epilogue: full retract,
`G53 G1 X-10 Y-436 F3000 (park home)`, `M2`, then next-file G54 entry at
`X0 Y0 A0`.

The new files use 4 mm hollow squares, not the old plus crosses, and place the
eight stations at `22.5 + 45 k` degrees. The existing continuous-job rings
remain untouched at `0 + 45 k` degrees on the same mounted sheet, so no
retaping or re-registration is needed.

## Reason

The continuous test returned to the registered origin and unwound A0 between
rings. It never executed the production M65/M64 full-retract request or G53
home park between colors. Its sub-millimetre result therefore did not cover
the park-and-return path that the operator identified in the real CMYK set.

## Implementation

- `tools/make_cmyk_fixed_angle_same_pen_check.py` now emits:
  - `01-yellow-22p5.gcode`: Y 22.5 degrees, r169 mm;
  - `02-cyan-45.gcode`: C 45 degrees, r156 mm;
  - `03-magenta-67p5.gcode`: M 67.5 degrees, r143 mm;
  - `04-black-0.gcode`: K 0 degrees, r130 mm;
  - `cmyk-fixed-angle-same-pen-park-check-set.json`: hashes and order.
- Every file contains the exact production preamble, `G65 P115 Q1 B12 A1 W2`
  on each M3, the existing normal M5 handshake, and the production five-line
  retract/G53-park/M2 epilogue.
- Each file prints eight 4 mm hollow squares at paper station angles
  `22.5, 67.5, ..., 337.5` degrees, offset halfway between the old plus-cross
  rays. Old and new marks are about `100-130 mm` apart; shapes also differ.
- Maximum new centreline radius is about `171.6 mm`; maximum ink radius is
  `172.092 mm`, inside the `177.8 mm` 14-inch radius.
- The old single continuous file was removed so it cannot be mistaken for the
  production-lifecycle test.

## Verification

- Generator emits four files, 32 squares total, one continuous G-code run per
  pass, and the exact park epilogue in every file.
- Strict `check_gcode_motion.py` passes each file: 32 drawing moves, no A word
  while drawing, only one fed pen-up tilt per non-K file.
- The updated unit-test module passes `4/4`.
- Physical result: all 64 old/new markers were resolved. New separately
  parked rings minus old continuous rings shifted centres by only
  `0.082/0.128/0.119/0.164 mm` for Y/C/M/K; radius deltas were at most
  `0.036 mm` and rotation deltas at most `0.041 deg` (`0.093 mm` tangential).
  No cumulative drift appeared. Per-file retract/park/G54 return is cleared
  as the `3-4 mm` cause. See
  `docs/report/lab-notes/2026-12-16-cmyk-inter-file-park-geometry-check.md`.

## Struggles and rejected approaches

- A single G-code file that manually inserts a park-like move between rings
  would still be one sender job and would not reproduce per-file M2, next-job
  G54 entry, or operator file order.
- Overprinting the same crosses would obscure whether the new file landed on
  the old one and would make individual strokes hard to attribute.
- Angularly interleaving new square markers avoids retaping and avoids
  colliding with every old plus cross without exceeding the 14-inch circle.

## Risks and follow-up

The physical rerun kept the park-path effect below about `0.16 mm`, so it is
not the colored failure. Next measure the four colored pen tips with the A0
alignment coupon and yellow reference; `fam5` currently records zero offsets
for every pen. Only after applying measured tip offsets should the portrait be
regenerated.

## Files

- `tools/make_cmyk_fixed_angle_same_pen_check.py`: four-file generator.
- `samples/gcode/cmyk-fixed-angle-same-pen-park-check/*.gcode`: run order.
- `samples/gcode/cmyk-fixed-angle-same-pen-park-check/*-set.json`: hashes.
- `software/tests/test_cmyk_fixed_angle_same_pen_check.py`: tests.
- `software/README.md`: updated usage.
- Prior note `WSW-20261216-001`, lab note, and engineering log: scope
  correction.
