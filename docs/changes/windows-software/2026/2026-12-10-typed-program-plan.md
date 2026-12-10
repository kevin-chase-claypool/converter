---
id: WSW-20261210-001
date: 2026-12-10
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/program_plan.py
  - software/converter_core/gcode.py
  - software/qt_svg_to_gcode.pyw
  - tools/make_cmyk_wave_coupon.py
tags:
  - planner
  - architecture
  - program-plan
  - typing
  - complexity
related:
  - ADR-017-typed-program-plan-boundary
---

# Introduce a typed program-plan boundary

## Summary

`plan_program()` now returns an immutable `ProgramPlan` with named fields.
Ordered jobs are explicit `PlannedJob` records rather than anonymous positional
tuples. Existing dictionary-style callers remain temporarily compatible.

## Reason

The planner's previous dictionary interface hid coordinate, scheduling,
compensation, and safety invariants across seven production consumers. Renamed
or missing keys failed late, and the CMYK Wave tool cloned and mutated the plan
as an ad hoc dictionary.

## Implementation

- Added `ProgramPlan` and `PlannedJob` in
  `software/converter_core/program_plan.py`.
- Changed `plan_program()` to construct and return the typed record.
- Migrated G-code, preview, Qt worker, and CMYK Wave coupon access to named
  fields.
- Added `ProgramPlan.coerce()` and mapping methods as a temporary compatibility
  adapter for existing tests and external scripts.
- Plan assembly in the CMYK Wave coupon now uses `dataclasses.replace()`
  instead of mutable dictionary cloning.

## Verification

- Representative G-code and preview digests are unchanged for `sample.svg`,
  `curve-roundness-test.svg`, and `m06-radius-sweep.svg`.
- Planner/paper/path-join/theta/Wave focused suite: 65 tests passed.
- CMYK Wave coupon, layer-set, and new program-plan tests: 15 passed.
- Complete converter discovery: 827 tests, 826 passed and one expected
  OpenGL-context skip.
- `py_compile` passes for all touched Python modules.

## Struggles and rejected approaches

The initial patch attempted to replace the interface and all migration targets
at once. It was reduced to a compatibility boundary so existing callers and
tests would not fail before their own migrations. Removing mapping compatibility
now would add risk without reducing motion-path duplication.

## Risks and follow-up

`ProgramPlan` is immutable at the top level, but contour and report values are
still mutable. The larger accidental complexity remains: `contours_to_gcode`
and `build_preview_moves` independently reconstruct travel, pen transitions,
feed selection, and subdivision. They should share one motion-event traversal
in the next planner cleanup.

The local Ontoly cache predates this change and remains stale. It was used only
to select the files and bounded scope; current behavior and the new module were
verified through source tests, not by rebuilding the graph. Rebuilding the graph
requires explicit approval under the repository's Ontoly workflow.

## Files

- `software/converter_core/program_plan.py`: typed plan and job records.
- `software/converter_core/gcode.py`: construct and consume the typed plan.
- `software/converter_core/__init__.py`: export the plan contract.
- `software/qt_svg_to_gcode.pyw`: use named plan fields.
- `tools/make_cmyk_wave_coupon.py`: use immutable plan replacement.
- `software/tests/test_program_plan.py`: contract and compatibility tests.
- `software/README.md`, `docs/HANDOFF.md`: current architecture notes.
- `docs/project/ROADMAP.md`: remaining planner cleanup acceptance criteria.
- `ONTOLY_PROMPT.md`: current graph-quality limits and richer cleanup commands.
- `docs/decisions/ADR-017-typed-program-plan-boundary.md`: accepted interface
  decision.
