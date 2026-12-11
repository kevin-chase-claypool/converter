---
id: WSW-20261211-003
date: 2026-12-11
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/qt_svg_to_gcode.pyw
  - software/tests/test_generator_tabs.py
tags:
  - intersection-router
  - settings
  - ui
  - preview
  - regression
related:
  - WSW-20261211-001
  - ADR-018-intersection-aware-stroke-router
---

# Pass the intersection-router checkbox into settings

## Summary

The **Route intersecting strokes (keep pen down)** checkbox now reaches the
converter settings used by Preview and Save. Checking it no longer leaves the
planner on the default `False` value.

## Reason

The checkbox was generated from `CHECKBOX_FIELDS` and appeared checked, but
`MainWindow.settings()` did not copy its state into `bool_values`, and the
window did not keep a named checkbox reference. Rebuilding Preview therefore
reported only endpoint joining and the old 20-hour estimate despite the visible
checked state.

## Implementation

- Store `route_intersecting_contours` with the other named Geometry checkbox
  widgets.
- Include its checked state in `MainWindow.settings()`.
- Add a red-first UI regression that verifies both the control and resulting
  core `Settings` value.

## Verification

```powershell
C:\Users\jacks\AppData\Local\Programs\Python\Python313\python.exe -m unittest discover -s software\tests -p test_generator_tabs.py -k intersection_router_checkbox_reaches_settings -v
```

Result: 1 test passed.

Using the loaded SVG and the same settings, endpoint joining plus intersection
routing produced:

- `793` M3 commands
- `794` M5 commands
- `793` planned pen-down jobs
- calibrated controller estimate `4h 15m 38s`
- model estimate `8h 14m 6s`
- pen-dwell component `46m 24s`
- `1,643,576.98 mm` of drawn coordinated motion

The prior endpoint-only preview showed `17,888` M3, `17,889` M5, and a
`20h 20m 54s` calibrated estimate.

Complete converter discovery: 838 tests, 837 passed and one expected OpenGL
context skip.

## Struggles and rejected approaches

Repeatedly rebuilding the preview was insufficient because the UI control was
not part of the settings handoff at all. The live log made this visible by
reporting endpoint joining but never `Intersection router`.

## Risks and follow-up

- The already-open converter window must be restarted to load this Python code
  change.
- The estimate remains a model; physical timing and over-ink validation are
  still required.

## Files

- `software/qt_svg_to_gcode.pyw`: named checkbox reference and settings handoff.
- `software/tests/test_generator_tabs.py`: UI-to-settings regression.
- `software/README.md`: clarify Preview/Save handoff and restart requirement.
