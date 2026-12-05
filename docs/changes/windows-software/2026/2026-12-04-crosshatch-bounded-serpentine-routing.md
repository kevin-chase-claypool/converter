---
id: WSW-20261204-016
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/cmyk.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_cmyk_tab.py
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - crosshatch
  - pen-cycles
  - m3
  - m5
  - serpentine
  - runtime
related:
  - WSW-20261204-011
  - WSW-20261204-013
  - WSW-20261204-015
---

# Join crosshatch rows with bounded serpentine routing

## Summary

CMYK **Crosshatch levels** now join short runs from consecutive hatch rows into
bounded serpentine pen-down chains. Dense families such as Black use far fewer
`M3`/`M5` cycles while sparse families keep their independent strokes when the
join does not remove at least 15 percent of the cycles.

## Reason

The current portrait emitted `10,675` pen cycles across its four files:
C `173`, M `1,418`, Y `1,722`, and K `7,362`. Black dominated the runtime
because every contiguous dark row was a separate `M3`/`M5` stroke. Lifting on
every row is safe but unnecessarily expensive when the next row begins only
one hatch pitch away.

## Implementation

- Crosshatch row runs are joined serpentine-fashion when consecutive runs
  overlap and the short bridge remains inside the ink mask.
- A connector may be at most `2.0` hatch pitches. At the current `1.21 mm`
  paper pitch that caps it at `2.42 mm`.
- Each connector is sampled at its quarter, midpoint, and three-quarter
  positions; any sample below the hatch threshold rejects the connection.
- A family keeps its original separate rows unless the serpentine path removes
  at least `15 %` of that family's pen cycles.
- The set manifest records the connector limit and minimum savings percentage.
- Connectors reuse existing row vertices, so they do not shift or resample the
  hatch grid.

## Verification

- A new synthetic regression proves a continuous four-level screen collapses
  three hatch families to three pen-down chains, while every bridge remains
  within two pitches.
- The complete CMYK-tab module passes `155` tests.
- Complete converter discovery passes `798` tests with one expected
  OpenGL-context skip.
- On the current portrait recipe, screen routing before registration and
  endpoint joining changes from:
  - C `223` to `223`
  - M `1,594` to `957`
  - Y `1,932` to `1,113`
  - K `8,113` to `4,510`
- Total screen paths therefore fall from `11,862` to `6,803`, a reduction of
  `5,059` paths or `42.6 %`. Black alone falls by `3,603`, or `44.4 %`.
- Applying the existing endpoint join to the new screen gives K `3,069` paths
  before the eight registration arms are added.

## Struggles and rejected approaches

- Unlimited serpentine joining reduced Black further but produced diagonal
  bridges up to `93 mm` long. Those can cut across facial or clothing
  boundaries, so they are rejected by the two-pitch cap.
- Sampling only the midpoint was not conservative enough for diagonal
  connectors. Three points must remain above the hatch threshold.
- Connecting every family could interfere with the later endpoint-join pass
  on sparse Cyan data. The minimum-savings gate retains separate rows there.

## Risks and follow-up

- Short connectors add ink between adjacent rows inside the selected tone
  region. At `1.21 mm` pitch this is a small addition, but a physical coupon is
  required to confirm that the darkening looks acceptable.
- The current `fam2` files predate this routing change and must be regenerated
  before their pen-cycle counts reflect the reduction.

## Files

- `software/converter_core/cmyk.py`: bounded crosshatch serpentine routing and
  multi-sample blank-paper rejection.
- `software/generator_tabs/cmyk_tab.py`: records the routing controls in the
  set manifest.
- `software/tests/test_cmyk_tab.py`: coverage for connected families, bounded
  bridges, and manifest values.
- `software/README.md`: current crosshatch routing behavior.
- `docs/project/ENGINEERING_LOG.md`: chronological cause, implementation, and
  measured reduction.
