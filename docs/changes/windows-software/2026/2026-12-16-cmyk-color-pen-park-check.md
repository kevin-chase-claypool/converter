---
id: WSW-20261216-003
date: 2026-12-16
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: verified
components:
  - tools/make_cmyk_fixed_angle_same_pen_check.py
  - samples/gcode/cmyk-fixed-angle-color-pen-park-check/
  - software/tests/test_cmyk_fixed_angle_same_pen_check.py
tags:
  - cmyk
  - fixed-angle
  - registration
  - diagnostic
  - pen-offset
  - color-change
  - park
related:
  - WSW-20261216-002
  - ADR-100
---

# Measure actual color-pen changes with the inter-file park lifecycle

## Summary

Added a third reusable-sheet diagnostic set that uses the four real production
pens in Y -> C -> M -> K order. Each file parks, ends, and re-enters from G54
exactly like production; the operator swaps only the physical pen while it is
parked.

The new markers are hollow equilateral triangles at paper station angles
`11.25 + 45 k` degrees, halfway between the original plus crosses at
`0 + 45 k` and the black-pen squares at `22.5 + 45 k`. The same sheet remains
mounted and registered.

## Reason

The same-pen continuous and parked tests isolated fixed-angle mechanics and the
per-file park path to sub-millimetre scale. The remaining physical difference
in `fam5` is that yellow, cyan, magenta, and black are different pens inserted
between parked files. The existing `fam5` manifest still records zero offsets
for every pen.

## Implementation

- Generalized
  `tools/make_cmyk_fixed_angle_same_pen_check.py` to emit both:
  - the existing `cmyk-fixed-angle-same-pen-park-check` square set, preserved
    byte-for-byte; and
  - the new `cmyk-fixed-angle-color-pen-park-check` triangle set.
- New order and geometry:
  - `01-yellow-22p5.gcode`: yellow pen, Y 22.5 deg, r169 mm;
  - `02-cyan-45.gcode`: cyan pen, C 45 deg, r156 mm;
  - `03-magenta-67p5.gcode`: magenta pen, M 67.5 deg, r143 mm;
  - `04-black-0.gcode`: black pen, K 0 deg, r130 mm.
- Each triangle has circumradius `2.5 mm` and is closed with three equal
  `4.330 mm` edges. Triangles are upright in the paper frame and distinct from
  both old plus and square symbols.
- Every file carries the exact production G54/A0 preamble, one fixed tilt,
  P115 M3/M5 handshakes, M65/M64 full-retract request, G53 X-10/Y-436 park,
  and M2. The next file re-enters G54 at origin.
- Maximum new ink radius is `171.970 mm`, inside the 177.8 mm 14-inch radius.
  Old plus and square marks remain untouched because the new centers are
  interleaved angularly.
- Added hashes and required-pen identities in
  `cmyk-fixed-angle-color-pen-park-check-set.json`.

## Verification

- The generator leaves the existing square-set files byte-identical.
- All four new files pass strict `check_gcode_motion.py`: 24 drawing moves
  each, no A word during drawing, one fed pen-up tilt for non-K files.
- Updated unit tests pass `7/7`, including actual pen identity per file,
  triangle closure/equilateral edges, interleaved phases, and exact park
  epilogue.
- Physical result: all 96 markers resolved. Actual Y/C/M/K triangle rings
  differed from same-angle black references by `0.249/0.214/0.138/0.210 mm`;
  relative cyan-minus-yellow paper shift was `0.101 mm`. Actual production
  pen changes and reinsertion are cleared as a static 3–4 mm registration
  cause. See `docs/report/lab-notes/2026-12-16-cmyk-color-pen-park-check.md`.

## Struggles and rejected approaches

- Reusing the same station angles would overprint old black marks and make
  color-pen offsets unreadable. The third angular phase preserves the sheet
  and keeps all three symbol sets visually distinct.
- Re-registering with each color pen would hide the per-pen tip offsets being
  measured. The G54 frame from the registered black pen is intentionally
  retained.

## Risks and follow-up

The measured shifts are sub-millimetre and below/around the single-photo
reference uncertainty, so do not import them as offsets yet. The remaining
test must cover the multi-hour job elapsed time or directly inspect the
registration crosses printed at the end of each real `fam5` pass. If those
agree, validate channel content/appearance rather than static registration.

## Files

- `tools/make_cmyk_fixed_angle_same_pen_check.py`: generalized generator.
- `samples/gcode/cmyk-fixed-angle-color-pen-park-check/*.gcode`: run order.
- `samples/gcode/cmyk-fixed-angle-color-pen-park-check/*-set.json`: hashes.
- `software/tests/test_cmyk_fixed_angle_same_pen_check.py`: both set tests.
- `software/README.md`: updated diagnostic index.
- `docs/project/ENGINEERING_LOG.md`: session record.
