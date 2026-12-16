---
id: RPSW-20261216-001
date: 2026-12-16
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: implemented
components:
  - firmware/grblhal/config/machine-settings.md
  - firmware/README.md
tags:
  - grblhal
  - motion
  - velocity
  - acceleration
  - x-axis
  - y-axis
  - tooth-skip
  - diagnostic
related:
  - docs/report/lab-notes/2026-12-16-cmyk-color-pen-park-check.md
---

# Reduce X/Y velocity and acceleration by 30% for tooth-skip test

## Summary

Reduced the four live X/Y motion limits in the connected grblHAL controller by
30% at the operator's request. A-axis settings were not changed.

## Reason

The operator wanted to test whether the remaining multi-hour portrait
registration problem is caused by X/Y tooth skipping. The static fixed-angle,
park/return, and actual colored-pen diagnostics had already measured only
sub-millimetre errors.

Live ioSender **Settings: Grbl > Reload** readback immediately before the
change reported:

- `$110` X maximum rate `8000 mm/min`;
- `$111` Y maximum rate `8000 mm/min`;
- `$120` X acceleration `600 mm/s^2`;
- `$121` Y acceleration `500 mm/s^2`.

## Implementation

Applied exactly 70% of each live value through ioSender Settings: Grbl and
saved each setting to the controller:

| Setting | Before | After | After in mm/s |
|---|---:|---:|---:|
| `$110` X max rate | 8000 mm/min | **5600 mm/min** | 93.333 mm/s |
| `$111` Y max rate | 8000 mm/min | **5600 mm/min** | 93.333 mm/s |
| `$120` X acceleration | 600 mm/s^2 | **420 mm/s^2** | — |
| `$121` Y acceleration | 500 mm/s^2 | **350 mm/s^2** | — |

Updated `firmware/grblhal/config/machine-settings.md` and `firmware/README.md`
to replace stale X/Y snapshots with the live readings and record the
diagnostic setting.

## Verification

- ioSender showed each new value in the setting tree after Save.
- ioSender **Settings: Grbl > Reload** read the settings back from the
  controller as `$110=5600`, `$111=5600`, `$120=420`, and `$121=350`.
- Controller state remained `Idle`; no motion or G-code job was started.
- Documentation index validation is performed with this change.

## Struggles and rejected approaches

Repository records disagreed: `machine-settings.md` listed the older
`20000/8000 mm/min` and `1500/1000 mm/s^2` X/Y values, while the October live
backup had `8000/8000 mm/min` and `300/300 mm/s^2`. The connected controller's
Reload readback was used as the current authority before calculating 70%.

## Risks and follow-up

These lower limits are a diagnostic setting, not a loaded-plotting
qualification. Run the same artwork or motion test and compare tooth-skipping
or registration drift against the prior run. Only after reviewing that result
should these rates be retained, changed further, or restored.

## Files

- `firmware/grblhal/config/machine-settings.md`: current live X/Y limits.
- `firmware/README.md`: current installed motion-limit summary.
- `docs/project/ENGINEERING_LOG.md`: session record.
