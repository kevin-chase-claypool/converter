---
id: WSW-20261208-001
date: 2026-12-08
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/paper.py
  - software/tests/test_paper.py
  - software/README.md
tags:
  - gcode
  - comments
  - iosender
  - paper
  - three-hole-punch
  - compatibility
related:
  - WSW-20261207-002
  - WSW-20261207-004
---

# Keep generated G-code comments single-level

## Summary

Paper header comments no longer contain nested parentheses. The side is written
as `front side left/top` or `back side right/bottom` inside the single outer
G-code comment.

The full Front, full Back, and title-diagnostic G-code files were regenerated.

## Reason

The previous paper comment was:

```text
(paper ..., front side (left/top), safe content ...)
```

ioSender correctly flagged this as invalid G-code at line 7 because the inner
parentheses terminate and reopen the G-code comment. It then attempts to parse
the remaining text as a block.

## Implementation

- Removed parentheses from the paper-side label.
- Added a regression that checks every generated comment begins with exactly
  one `(` and one `)` for both primary and mirrored paper sides.
- Regenerated `ENGR4176_Procedural_Front.gcode`,
  `ENGR4176_Procedural_Back.gcode`, and
  `ENGR4176_Title_Diagnostic_v2.gcode`.

## Verification

- Red-first regression failed for both paper sides with `2 != 1` before the
  fix and passes afterward.
- All regenerated files contain no nested comment delimiters.
- Full Front, full Back, and title diagnostic pass
  `tools\check_gcode_motion.py --strict`.
- Complete converter discovery: `822` passed with one expected OpenGL context
  skip.

## Struggles and rejected approaches

Keeping parentheses in the side label and relying on ioSender's “Continue
loading” prompt was rejected. The prompt proves the block is malformed, and
continuing with an invalid block is not a trustworthy production path.

## Risks and follow-up

ioSender should now load each regenerated file without the invalid-G-code
prompt. The title diagnostic remains the next controlled physical test.

## Files

- `software/converter_core/paper.py`: valid comment text.
- `software/tests/test_paper.py`: nested-comment regression.
- `software/README.md`: current comment-format contract.
- `samples/gcode/Cheatsheet/ENGR4176_Procedural_Front.gcode`: regenerated.
- `samples/gcode/Cheatsheet/ENGR4176_Procedural_Back.gcode`: regenerated.
- `samples/gcode/Cheatsheet/ENGR4176_Title_Diagnostic_v2.gcode`: regenerated.
