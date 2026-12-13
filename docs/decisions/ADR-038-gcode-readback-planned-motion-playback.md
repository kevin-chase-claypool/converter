# ADR-038: Rebuild planned motion from saved G-code for playback

- Status: accepted
- Date: 2026-12-13
- Related: ADR-020, ADR-037

## Context

Native planning already creates a `MotionProgram`, but Python plans and persisted
jobs exist only as G-code. A preview that trusts an in-memory native plan could
show motion different from the file that is uploaded or executed. It would also
leave Python-generated jobs without planned-motion playback.

## Decision

Move the motion-event vocabulary into `ConverterV2.Planning` and use one
`MotionProgram` at the preview seam.

- Native planning creates the program directly.
- `GCodeMotionReader` reconstructs the same contract from saved G-code.
- The host reads back every successful plan before enabling playback.
- `MotionPlayback` projects that program into read-only GPU scenes and playback
  state.

G-code readback parses modal G0/G1 X/Y/A motion, F feed, M3/M5 pen transitions,
contour comments, bed-angle inversion, and non-executed G53 park. It ignores
controller-owned P1XX and support commands for visual motion.

Playback supports play, pause, restart, completion, current X/Y/A, progress, and
dynamic completed/pending path styling. It has no sender, WebView, controller,
file-upload, or motion authority.

The OpenGL renderer retains its compiled programs and swaps scene buffers during
playback rather than recreating shader state every frame.

## Consequences

- Native and Python plans use the same preview evidence.
- Preview defects reveal readback or G-code emission defects.
- Upload remains tied to the exact saved file.
- Motion playback is not proof of physical execution or controller motion.
- Full generator/fill layer semantics still depend on reading their G-code;
  additional annotations may be needed for richer layer inspection.

## Verification

Tests cover G-code reconstruction, contour/pen/travel/draw events, native/readback
length agreement, playback progress and completion, absence of park motion,
ViewModel command gating, and rejection of G-code without drawing motion.
