# Lab Note: 2026-12-21 - Wireless corrected 2-inch square print

## Objective

Run the corrected 34-line, fixed-A0, 2-inch square over the wireless Sender
path after adding separate job timeouts and the three-second GP2 retract dwell.

## Configuration

- Deployed Sender release:
  `e6ad3ff3-dirty-20261221221218`.
- Job: `038d3fd03cb5-f9df97d3`, SHA-256
  `038d3fd03cb539c0c241d6ec7ffa7501c8fe0052d98ddc12df248a818b78bf6d`.
- Profile: `simple-square-letter-0.15-xy`.
- Controller settings remained the operator-selected `$1=25`, `$37=10`,
  `$21=1`, `$121=300` with exact `ZA` baseline.
- Runtime controls were enabled for the print and hardware authority was
  disabled again immediately after completion.

## Sequence and results

1. An attempted P113 with the paper installed timed out inside controller
   registration after 20.4 seconds with `error:39`. The controller stopped
   Idle at the scan corner `X=-280, Y=-266`; authority was cleared. The
   specific P100 failure message was not captured, so the cause remains
   unresolved.
2. A repeated P113 completed HTTP 200 in 180.3 s with P100 outer/center
   registration and wrapper acknowledgements.
3. P116 completed in 17.1 s with P115 clear and off-bed park.
4. Preflight passed in 0.5 s and the corrected job reached Ready.
5. With fresh paper installed, Start returned HTTP 200 and the job entered
   Running at `22:35:43Z`.
6. The worker completed its final Idle and G53 park checks. At `22:36:29Z`
   the supervisor transitioned the real job to **Completed** through the
   trusted completion path, 45.6 seconds after Start.
7. Fresh post-job health was connected Idle, no error, parked at
   `MPos X=-10.000 Y=-436.000 A=34654.984`.
8. Authority, runtime controls, and commissioning were disabled and the
   Sender restarted read-only: active `grblhal-telnet`,
   `hasHardwareAuthority=false`, `canStartMotion=false`, no owner lease.

## Interpretation

The full wireless drawing lifecycle passed through the Sender: upload,
validation, P113/P116 safety evidence, Preflight, Start, lockstep streaming,
P115 transitions, M2, measured G53 park, automatic Completed state, and
return to read-only operation.

One P113 attempt failed with error39 while paper was installed and a later
attempt passed after the paper was removed. That is correlation, not cause:
the operator confirms that ordinary paper does not affect the Hall-effect
magnet detection. The error39 root cause remains unresolved, and paper does
not need to be removed for P113 on magnetic grounds.

The generated corrected job contained the new `M65 P0 -> G4 P3.0 ->
G65 P115 Q0 A3 W1 -> M64 P0` epilogue. Operator confirmation of the visible
square and GP2 lift-home switch is still required for the physical full-retract
claim; Sender completion and parked Idle are already verified.

## Decisions and next action

Leave the Sender read-only and no job active. Ask the operator to inspect the
new square and whether the pen reached the GP2 full-retract switch. Treat the
error39 recurrence as unresolved rather than attributing it to paper.

## Related records

- Change note:
  [`RPSW-20261221-011`](../../changes/rp23cnc-software/2026/2026-12-21-verify-wireless-square-completion.md)
- Generator retract fix:
  [`WSW-20261221-016`](../../changes/windows-software/2026/2026-12-21-add-full-retract-dwell.md)
- First physical result:
  [`2026-12-21-wireless-square-first-attempt-timeout.md`](2026-12-21-wireless-square-first-attempt-timeout.md)
