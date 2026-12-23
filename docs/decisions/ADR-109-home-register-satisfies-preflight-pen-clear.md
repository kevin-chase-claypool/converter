# ADR-109: Home & Register satisfies pre-start pen-clear without Park

- Status: accepted
- Date: 2026-12-22
- Supersedes: pen-clear/park portions of `RPSW-20261221-002`

## Context

The production `G65 P113` wrapper already begins with normal `M5` PEN_CLEAR and
a three-second clearance dwell before homing and P100 registration. Operators
historically treated a successful Home & Register as sufficient preparation
for printing.

The controller-bound evidence provider added on 2026-12-21 made Preflight also
require an off-bed park and stopped recording P113 as pen-clear. That made
`G65 P116` mandatory and meant running Park before Home & Register was
invalidated again by P113.

`G65 P116` is stronger than P113: it runs `P115 Q0` for a confirmed clear
level, retracts to the GP2 lift-home switch, homes X/Y, and parks off-bed with
`G53`. It remains useful before removing paper or as an explicit service
position, but it is not required merely to start a job from the registered
center frame.

## Decision

- Exact completion of `G65 P113` followed by two fresh Idle reports records
  home, P100 registration, and pre-start pen-clear evidence. It records
  `Parked = false` because the wrapper finishes on the bed.
- Exact completion of `G65 P116` records home, pen-clear, and parked evidence
  while preserving prior registration evidence.
- Preflight requires connected/fresh Idle state, home, P100 registration,
  pen-clear, matching active profile, verified stored plan, and the expected
  input baseline. It does not require off-bed park.
- P113 re-establishes the preflight requirements even if P116 ran first, so
  Park → Home & Register still passes without repeating Park.
- End-of-job completion remains unchanged: normal M2, drained Sender, fresh
  Idle, P115-after-M5 clearance, and measured machine-coordinate park are
  still required before automatic `Completed`.

## Consequences

- Home & Register alone enables Send & print after Sender restart.
- The four-step Converter checklist is Slice → Connect sender → Home &
  Register → Print. Pen Up & Park remains an optional Device action.
- P113's M5-plus-dwell is accepted as pre-start clear evidence; it is not
  represented as a sensor-confirmed full retract or off-bed park. Operators
  who need that stronger state still run P116.
- Existing API fields remain compatible: `penClear` is true after P113,
  `parked` is false, and consumers must not require `parked` for Preflight.

## Verification

- Regression first failed with the P113-only Preflight reporting missing
  pen-clear and park.
- Transport, safety-gate, and view-model tests now cover P113 alone,
  P116 → P113 ordering, optional park, evidence expiry, and job-start gating.
- No P113/P116 macro bytes or firmware settings changed in this decision.
