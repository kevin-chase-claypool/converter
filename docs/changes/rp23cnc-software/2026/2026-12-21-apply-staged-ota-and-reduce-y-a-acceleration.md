---
id: RPSW-20261221-013
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
  - hardware
status: implemented
components:
  - v2/artifacts/ota/staged-097e7618.json
  - v2/src/ConverterV2.Planning/PlannerSettings.cs
  - software/converter_core/settings.py
  - software/converter_core/kinematics.py
  - firmware/grblhal/config/machine-settings.md
tags:
  - converter-v2
  - sender
  - hmi
  - ota
  - acceleration
  - y-axis
  - a-axis
  - hardware-setting
related:
  - WSW-20261221-022
  - RPSW-20261221-012
---

# Apply staged Sender/HMI OTA and reduce Y/A acceleration

## Summary

Applied the staged Sender and HMI releases after `plotropolis-1908.gcode`
finished, then reduced controller Y acceleration by 15% and A acceleration by
25%. X acceleration remained unchanged. Converter V2's default A acceleration
assumption now matches the controller at `4500 motor deg/s²`.

## Reason

The operator requested the accelerated preview, stable HMI scrolling,
away-operator Overview, responsive phone layout, projected-duration upload,
and live rotating-bed plasma preview only after the active print completed.
The operator then requested lower Y and A acceleration to reduce tooth-skip
risk while leaving X unchanged.

## Implementation

- Activated Sender `097e7618-dirty-20261222004726` and retained
  `5a6d3599-dirty-20261221225203` for rollback.
- Activated HMI `097e7618-dirty-20261222004744` and retained
  `78468286-dirty-20261221230542` for rollback.
- Changed only controller `$121` from `300` to `255 mm/s²` and `$123` from
  `6000` to `4500 motor deg/s²`; `$120` remained `420 mm/s²`.
- Changed the default planner A-acceleration limit in both the C# structured
  profile and the Python fallback contract to `4500 motor deg/s²`.
- Recorded the applied OTA state in the staged manifest.

## Verification

- Pre-apply gate reported controller `Idle`, fresh/connected observation, no
  active job, and no owner lease.
- Local Sender and HMI archive SHA-256 values matched the staged manifest.
- Sender installer health passed and retained active/rollback releases; its
  service is active.
- HMI checksum and service health passed; web, settings, camera, display
  power, battery guard, kiosk, and sender services are active.
- Live touch and desktop routes returned HTTP `200`; phone-breakpoint CSS,
  desktop Operator summary, and plasma preview assets are present.
- Direct controller pre-read reported
  `$120=420.0 $121=300.0 $123=6000.0`; writes to `$121` and `$123` returned
  `ok`; post-read reported `$120=420.0 $121=255.0 $123=4500.0`.
- Sender restarted after the controller edit and reports `grblhal-telnet`,
  hardware authority, `Connected`, fresh `Idle`, and no error.
- .NET Release build completed with 0 warnings/errors; Debug build completed
  with 0 warnings/errors and all **490/490** tests passed.
- Focused Python feed/settings tests passed **30/30**. The full Python suite
  completed with **845 passed, 7 failed, 1 skipped**. All seven failures were
  reproduced unchanged from a clean archive of the pre-change `HEAD`; they are
  pre-existing CMYK/Wave geometry assertions in
  `test_cmyk_tab.py:1697` and `test_wave_rows_geometry.py:319,705,1415`,
  outside this change's acceleration-limit paths.
- A new default conversion emitted
  `(A limits assumed 30000 motor deg/min, 4500 motor deg/s^2)`.

## Struggles and rejected approaches

The Sender's controller-settings endpoint still reported the configuration as
unread after restart, so the settings change used the established Pi-local
exclusive TCP procedure: stop Sender, connect once to `10.10.10.2:23`, verify
the complete preconditions, write only the two approved values, read them
back, and restart Sender in an exit trap. Changing settings during the print or
changing `$120` was rejected.

## Risks and follow-up

The reduced Y/A accelerations are electrically acknowledged but have not yet
been exercised by a loaded plot. Compare the next plot against the completed
reference for tooth skipping, registration, finish time, and motion quality.
The planner now assumes 4500; generated programs should show that value in
their `A limits assumed` header.

The seven full-suite Python failures predate this change and remain open
technical debt; they were not masked or repaired in this motion-limit
milestone.

## Files

- `v2/artifacts/ota/staged-097e7618.json`: applied release and controller
  readback record.
- `v2/src/ConverterV2.Planning/PlannerSettings.cs`: C# default A acceleration.
- `software/converter_core/settings.py`: Python default and fallback A limit.
- `software/converter_core/kinematics.py`: missing-limit fallback alignment.
- `software/tests/test_theta_feed.py`: expected emitted A-limit header.
- `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`:
  regenerated parity evidence for intentional limit change.
- `firmware/grblhal/config/machine-settings.md`: current controller values.
- `firmware/README.md`, `software/README.md`,
  `docs/integration/INTERFACES.md`: current-state owner documents.
- `docs/report/lab-notes/2026-12-21-staged-ota-apply-and-motion-limit-reduction.md`:
  live apply evidence.
