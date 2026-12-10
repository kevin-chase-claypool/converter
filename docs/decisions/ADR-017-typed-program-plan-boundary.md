# ADR-017: Typed program-plan boundary

- Status: accepted and implemented; mapping compatibility temporary
- Date: 2026-12-10

## Context

`plan_program()` returned an untyped dictionary containing layout, compensated
contours, ordered jobs, theta schedules, Wave metadata, reach limits, and join
results. G-code emission, preview generation, the Qt worker, layer-set code,
and tests each had to know a different subset of that implicit interface.

The dictionary was easy to extend locally but difficult to validate. A missing
or renamed key failed late, `planned_jobs` exposed positional tuples, and the
same plan was sometimes copied and mutated by tooling.

## Decision

`plan_program()` returns an immutable `ProgramPlan` dataclass with named fields.
Each ordered item is a `PlannedJob` named tuple containing:

- the planned contour metadata;
- the ordered bed-frame points;
- the per-point bed-angle schedule; and
- the per-segment strategy labels.

New production code accesses the named fields. A temporary mapping adapter and
`ProgramPlan.coerce()` keep existing dictionary-style callers working during
migration. The adapter is a compatibility layer, not the preferred contract.

The first migration covers `gcode.py`, the Qt preview worker, the CMYK Wave
coupon generator, and focused tests. Generated G-code and preview move records
must remain byte-for-byte unchanged.

## Consequences

- The plan contract is explicit and type-checkable.
- Callers no longer need to discover required dictionary keys by reading
  `plan_program()`.
- Plan records can be copied with `dataclasses.replace()` instead of ad hoc
  dictionary cloning.
- Nested contour and report dictionaries remain mutable; this ADR does not make
  the geometry itself immutable.
- G-code emission and preview generation still duplicate traverse, travel,
  pen-transition, feed, and interpolation decisions. Removing that duplication
  is the next planner cleanup.
- Compatibility mapping remains until in-repository and downstream callers are
  migrated.

## Verification

- New tests cover the named plan/job records, immutability, and legacy mapping
  coercion.
- Representative G-code and preview digests are identical before and after the
  interface change.
- Focused planner, paper, path-join, theta-feed, Wave-row, layer-set, and CMYK
  coupon tests pass.
