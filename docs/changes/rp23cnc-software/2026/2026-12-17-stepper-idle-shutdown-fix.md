---
id: RPSW-20261217-001
date: 2026-12-17
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - firmware/grblhal/config/machine-settings.md
  - firmware/README.md
tags:
  - grblhal
  - stepper
  - idle-delay
  - holding-torque
  - cmyk
  - cyan
  - registration
related:
  - docs/report/lab-notes/2026-12-17-stepper-idle-shutdown-fix.md
---

# Keep steppers enabled to eliminate loaded idle creep

## Summary

Changed controller `$1` from `25` to grblHAL's continuous-enable sentinel
`255`. Cyan immediately began drawing directly over yellow, eliminating the
repeatable approximately 5 mm negative-machine-Y displacement.

## Reason

`$1=25` disabled stepper outputs roughly 25 ms after each contour stop.
Production cyan then spent seconds in M3/M5 and P115 waits with X/Y
unpowered. Repeatable creep during those loaded intervals accumulated across
2,066 cycles; all cyan pen-down motion is +Y, so lost motion appeared as
negative machine Y.

The displacement matched across fam4/fam5 and was absent from short
diagnostics with only 8-32 cycles.

## Implementation

Operator changed only:

```text
$1=255
```

`$37` remained `0`, so all XYZA steppers remain enabled continuously.
`firmware/grblhal/config/machine-settings.md` current-state values and
`firmware/README.md` now record the setting and thermal tradeoff.

## Verification

- Live yellow/cyan print: operator observed cyan directly over yellow after
  the change.
- Prior failing optical evidence: ~5 mm negative-machine-Y shift; now gone in
  the failing pass.
- Current controller setting is operator-reported as `$1=255`; no other
  motion setting was changed for this fix.

## Struggles and rejected approaches

Earlier work investigated G-code transforms, A sharing, parking, per-pen
offsets, center-magnet eccentricity, and acceleration. Those were all
sub-millimetre or irrelevant in short tests. The decisive difference was
holding torque during the thousands of loaded production wait intervals.

## Risks and follow-up

All axes now carry continuous holding current and run warmer. Monitor motors
and drivers. If thermal margin is unacceptable after the print, test the
targeted `$1=25` + `$37=3` alternative later; it is not yet qualified. The
current four-color print must still complete through magenta and black.

## Files

- `firmware/grblhal/config/machine-settings.md`: current `$1=255` state.
- `firmware/README.md`: fix and thermal warning.
- `docs/report/lab-notes/2026-12-17-stepper-idle-shutdown-fix.md`: evidence.
- `docs/project/ENGINEERING_LOG.md`: session record.
