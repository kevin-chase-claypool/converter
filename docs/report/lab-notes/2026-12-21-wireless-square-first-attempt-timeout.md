# Lab Note: 2026-12-21 - Wireless 2-inch square first attempt stopped by Sender timeout

## Objective

Run the first converter-generated 2-inch fixed-A0 square on U.S. Letter paper
through the wireless Sender path and observe automatic completion.

## Configuration

- Operator reported the Letter paper was on the bed and the machine was homed
  and ready to print.
- Sender release:
  `57815d7e-dirty-20261221215556`.
- Active profile: `simple-square-letter-0.15-xy`.
- Job: `58f6082b1daf-f9df97d3`, 33 lines, SHA-256
  `58f6082b1dafb27ecd422e927bbad64b4ecdbb0fe5943899a01c8b6eac67603f`.
- Runtime controls and commissioning were enabled for the supervised run.
- Environment backup before this run:
  `/etc/converter-v2/sender.env.bak-squareprint-20261221T215932Z`.

## Sequence and results

1. A stale December 17 `HMI Queue Demo` package blocked Start even though the
   square passed Preflight and was Ready. It was backed up as
   `/var/lib/converter-v2/sender/work-queue.json.bak-demo-20261221T220418Z`
   and removed from the queued list.
2. Removing it required a Sender restart, clearing volatile safety evidence.
   P113 was repeated successfully in about 180 s, then P116 completed
   `P115` clear and park in 17.1 s.
3. Start returned HTTP 200 at `22:08:42Z` with the job Running.
4. At `22:09:07Z`, about 25 s later, the supervisor marked the job Faulted.
   The controller was still `Run` at `MPos -254.850,-190.613`, then returned
   Idle at `-254.850,-167.888` with no controller alarm shown in fresh health.
   That position is at the approach/start-corner phase, not the final G53 park.
5. Operator inspection after the run: the square was exact and measured
   2 by 2 inches. The pen lifted to normal M5 pen-up but did not continue to
   the toolhead GP2 limit-switch full retract.

## Interpretation

The generated stream contains
`G65 P115 Q1 B12 A1 W2` while the transport used its general 10-second
command timeout. B12 allows a controller-side toolhead wait longer than that
Sender timeout. The controller was still actively processing when the Sender
faulted, and the uncommanded physical stop point matches the first P115
transition rather than motion completion.

The Sender had also reused the 10-second control timeout after the stream to
wait for final Idle. That is too short for a real drawing, even when each
command is accepted promptly.

The missing full retract was a separate converter bug. `M65 P0` asserted
Aux0, but the generated program immediately issued `G65 P115 Q0 A3 W1`.
Because M5 had already asserted GP27 clear-ready, Q0 could accept that
existing level immediately, and the following `M64 P0` released Aux0 before
the toolhead's three-second `BOOT_LIFT_TIME_MS` retract completed.

## Corrective action

- Add separate defaults: `JobCommandTimeoutMs=30000` for lockstep job command
  responses, including P115 waits, and `JobCompletionTimeoutMs=600000` for
  final Idle after the last G-code line.
- Keep `CommandTimeoutMs` for short control operations.
- Add a regression test with a 250 ms P115 response under a 100 ms general
  timeout, proving the job uses its extended timeout.
- Emit `G4 P3.0` after `M65 P0` in every Python/C# generator and diagnostic
  epilogue before optional P115 Q0 and `M64 P0`.
- Authority was disabled and the Sender restarted read-only after the failed
  attempt.

## Decisions and next action

The operator confirmed the square was exact and the pen was up. Upload a fresh
job generated with the 3-second full-retract dwell and retry under supervision.

## Related records

- Change note:
  [`RPSW-20261221-010`](../../changes/rp23cnc-software/2026/2026-12-21-extend-real-job-timeouts.md)
- Staged square:
  [`RPSW-20261221-009`](../../changes/rp23cnc-software/2026/2026-12-21-stage-wireless-square-job.md)
