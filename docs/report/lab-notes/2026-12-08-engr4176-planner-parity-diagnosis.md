# Lab Note: 2026-12-08 - ENGR4176 planner parity and pen-clear diagnosis

## Objective

Determine whether misplaced strokes in the full-page ENGR4176 Front plot come
from the converter planner, endpoint joining, or downstream execution.

## Configuration and evidence

- Loaded program: `samples/gcode/Cheatsheet/ENGR4176_Procedural_Front-joined.gcode`,
  SHA-256
  `71564AFAC09F25381F7E23C5AF2CECC14F511292C77AC7BA17E00C6D8D58F0AA`.
- ioSender retained this exact file in the window title while its state was
  `IDLE` and the status bar reported `Pgm End`, 74,295 blocks, and
  `03:48:56` run time.
- Photo:
  `samples/gcode/Cheatsheet/ENGR4176_Procedural_Front-joined-photo-2026-12-08.jpg`,
  SHA-256
  `462C908688FAE6B5267FAA82A3982C79C3B154BD59082D36C121102F80714410`.
- The file header reports scale `0.9398`, pen width `0.20 mm`, XY-only bed
  motion, bed compensation `f85ec410dbac`, and `A schedule per-contour`.
- Every drawing/travel move carries `A0`. The `A1` and `A3` words elsewhere in
  the file are dwell arguments to `G65 P115`, not axis motion.

## Checks and results

1. Parsed both joined and unjoined Front programs from `M3` through `M5`.
   Both contain exactly **40,294** pen-down segments. The 437 unmatched
   endpoint pairs are the endpoint joins allowed by the configured `0.02 mm`
   tolerance; the joined program does not add a long drawing connector.
2. Rasterized the scaled original SVG contour geometry and compared every
   joined G-code drawing segment against it after fitting the global
   translation. At a `1.0 mm` search tolerance, **0 of 40,294** drawing
   segments fall outside the source geometry. At `0.8 mm`, 12 do. This is
   consistent with the selected bed-compensation profile, whose maximum is
   `1.142 mm`; no stroke is relocated elsewhere on the page.
3. Inspected the retained ioSender console tail. It contains 199
   `[MSG:P115 toolhead completion acknowledged]` records and no
   `P115 WARNING` line. The console buffer is limited, so this is evidence for
   the end of the run, not the complete three-hour transcript.
4. Confirmed the converter output uses 4,854 `M3` and 4,855 `M5` commands and
   9,710 `G65 P115` checks. A successful acknowledgement confirms the GP27
   transition; it does not measure the physical pen-tip air gap.

## Interpretation

The photographed job loaded the expected file, and its draw geometry matches
the joined/unjoined converter output and the source SVG within compensation
tolerance. The planner and endpoint joiner therefore do not explain strokes
appearing elsewhere on the physical sheet.

The leading downstream cause remains insufficient pen clearance during rapid
travel. This project has already confirmed a production pen-up drag after an
`M5` plus successful `P115` acknowledgement. The current `200 ms` clearance
pulse, raised from `130 ms` on 2026-11-02, still lacks its required 30-cycle
physical re-verification. Toolhead lift failure and mechanical tracking must be
separated before changing converter geometry.

## Next action

Print `samples/gcode/pen-clear-no-drag-30.gcode` on a fresh ordinary sheet with
one initial Cycle Start. It produces 30 isolated 6 mm witness strokes with
slow, medium, and production-speed travel moves. Any faint connector between
those strokes confirms a pen-clear/drag failure. If that sheet is clean, print
`samples/gcode/Cheatsheet/ENGR4176_Threshold_Diagnostic.gcode` at its saved
placement to distinguish a full-run state issue from section geometry. The
threshold diagnostic's SHA-256 is
`0EC47260413AF5982AD19B4F913BC320676CB19AF25E8F9524CA84A05979B270`.
