# Lab Note: 2026-12-08 - ENGR4176 source, planner, and compensation parity

## Objective

Determine whether misplaced strokes in the full-page ENGR4176 Front plot are
introduced by SVG parsing, endpoint joining, or the host-side coordinate
transform.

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
2. Independently compared the converter's `parse_svg_geometry` result with
   QSvgRenderer's rendering of the same SVG. All 5,291 parsed contours are
   covered by the rendered reference and every rendered path pixel is covered
   by the parsed geometry after a `2 px` (`0.283 mm`) raster tolerance.
3. Compared the final G-code drawing segments against the parser output after
   fitting the global translation. At `1.0 mm`, **0 of 40,294** segments fall
   outside the parsed source paths; at `0.8 mm`, 12 do.
4. Measured the active A0 bed-compensation displacement at the final command
   points: `0.468 mm` RMS, `0.434 mm` mean, and `0.890 mm` maximum over 45,148
   XY moves. The selected profile's declared maximum is `1.142 mm`.
5. Inspected the retained ioSender console tail. It contains 199
   `[MSG:P115 toolhead completion acknowledged]` records and no
   `P115 WARNING` line. The buffer is limited and does not cover the complete
   three-hour transcript. The project owner has explicitly excluded pen
   clearance as the cause of these misplaced strokes.

## Interpretation

The photographed job loaded the expected file. Its parser, contour joiner, and
drawing-segment definitions follow the source SVG; no source polyline is being
reassembled at an unrelated location.

The remaining converter-side position change is the final A0 transform,
including the active bed-compensation field. The profile shifts the average
command point by almost half a millimetre, which is significant at the current
`0.20 mm` pen width. This note does not yet claim that the profile is wrong;
it identifies the compensation field as the next variable to isolate.

Pen-clearance behavior is excluded from this diagnosis by the project owner.
Do not use pen-up drag as the explanation for these strokes.

## Next action

Print
`samples/gcode/Cheatsheet/ENGR4176_Threshold_Compensation_AB.gcode` on a fresh
sheet with one Cycle Start. The left copy is the current compensated output;
the right copy is the same paths with the host compensation field removed and
translated `90 mm` in machine X for comparison.

- If only the left copy is distorted, fix the compensation mapping/profile.
- If both copies show the same misplaced strokes, continue with the XY
  controller transform and mechanical tracking path.
- If neither copy shows them, reproduce the difference on the full multi-hour
  program rather than applying a global converter fix.

The A/B program has SHA-256
`2CE8F68F155C19BB73988B652925634B1F98B0F250B1562852B58F290C3716F6`
and passes `tools/check_gcode_motion.py --strict`.
