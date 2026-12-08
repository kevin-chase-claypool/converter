---
id: WSW-20261208-002
date: 2026-12-08
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/path_join.py
  - software/tests/test_path_join.py
  - samples/gcode/Cheatsheet/ENGR4176_Procedural_Front-joined.gcode
  - samples/gcode/Cheatsheet/ENGR4176_Procedural_Back-joined.gcode
tags:
  - path-join
  - pen-cycles
  - runtime
  - artworktrail
  - text
related:
  - WSW-20261207-003
  - software/README.md
---

# Join original artwork to reduce pen cycles

## Summary

Original SVG strokes can now participate in **Join touching contours (keep pen
down)**. The recent `ArtworkTrail` provenance tag had made the conservative
endpoint joiner reject the entire original contour set as “tagged contours.”

With the same text, paper placement, pen, and feed settings:

- Front: `5,291 -> 4,854` pen cycles, removing `437`.
- Back: `4,895 -> 4,504` pen cycles, removing `391`.

Joined output variants are saved beside the unjoined files.

## Reason

The owner reported that roughly five thousand M3/M5 cycles made a page take
far too long. The join pass was present and enabled explicitly, but joined zero
contours because `ArtworkTrail` was not on its safe allowlist.

## Implementation

- `path_join.py` accepts `ArtworkTrail` while continuing to reject Wave,
  registration, and generated fill metadata.
- Joined chains retain their `ArtworkTrail` type.
- The existing default `0.02 mm` endpoint tolerance is retained; this only
  merges endpoints already within the physical pen width and does not bridge
  visible gaps.

## Verification

- Red-first `test_original_artwork_trails_join_but_keep_their_tag` failed with
  two result contours before the fix and passes with one afterward.
- Existing path-join tests cover endpoint direction, tolerance limits, closed
  shapes, CMYK ink tags, and protected Wave metadata.
- Joined Front and Back G-code pass
  `tools\check_gcode_motion.py --strict` and contain no nested comments.
- Complete converter discovery: `823` passed with one expected OpenGL context
  skip.

## Struggles and rejected approaches

Increasing the endpoint tolerance did not solve the underlying problem because
the tagged contours were rejected before tolerance was considered. Drawing
arbitrary nearest-endpoint connectors was rejected because it would add visible
ink across intentional glyph gaps.

## Risks and follow-up

Endpoint joining cannot merge a stroke ending in the middle of another stroke.
The E/F crossbars and many cursive junctions are T-intersections, so these
counts remain conservative. A future optional intersection-aware continuous
router could split strokes at T-junctions and retrace existing ink to keep one
pen-down chain, but that needs its own geometry tests and physical validation.

## Files

- `software/converter_core/path_join.py`: allow original artwork chains.
- `software/tests/test_path_join.py`: red-first provenance-tag regression.
- `software/README.md`: current join behavior and limits.
- `samples/gcode/Cheatsheet/ENGR4176_Procedural_Front-joined.gcode`: 4,854
  pen cycles.
- `samples/gcode/Cheatsheet/ENGR4176_Procedural_Back-joined.gcode`: 4,504
  pen cycles.
