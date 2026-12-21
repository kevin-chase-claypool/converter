---
id: RPSW-20261221-010
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransportOptions.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
tags:
  - sender
  - grblhal
  - timeout
  - p115
  - completion
  - drawing
  - failure
related:
  - RPSW-20261221-009
  - docs/report/lab-notes/2026-12-21-wireless-square-first-attempt-timeout.md
---

# Extend real job command and completion timeouts

## Summary

The first wireless square reached Running but the Sender faulted it while the
controller was still executing. Real job streaming now uses a 30-second
per-command timeout and a 10-minute post-stream Idle timeout, separate from
the 10-second control-operation timeout.

## Reason

Generated programs use `G65 P115 Q1 B12 A1 W2`; the B12 controller wait can
legitimately exceed the previous 10-second Sender command timeout. The
transport also used that same 10 seconds for final Idle after all commands.
The observed stop was at the square start corner while the controller was
still Run, not at the final G53 park, and the supervisor Faulted the job
before physical completion.

## Implementation

- Added `JobCommandTimeoutMs`, default `30000`, and
  `JobCompletionTimeoutMs`, default `600000`, with bounded validation.
- Lockstep job lines now use `JobCommandTimeoutMs`; only the final post-stream
  `PollUntil(Idle)` uses `JobCompletionTimeoutMs`.
- Commissioning, P113/P116, runtime status, and other control operations keep
  their existing timeout boundaries.
- No retry was sent as part of this code change.

## Verification

- Debug suite: **484/484** passed.
- Release build: **0 warnings, 0 errors**.
- Release suite: **484/484** passed.
- New regression test delays P115 by 250 ms under a 100 ms general command
  timeout with job timeouts of 1000/2000 ms and still obtains complete
  evidence.
- Deployed release `e6ad3ff3-dirty-20261221221218` and verified active
  real-transport read-only health with `hasHardwareAuthority=false`.
- First-attempt evidence:
  `docs/report/lab-notes/2026-12-21-wireless-square-first-attempt-timeout.md`.

## Struggles and rejected approaches

Raising every timeout was rejected because it would weaken control
responsiveness. Treating the fault as proof of a controller alarm was
rejected because fresh health showed Idle with no error and a position at the
start corner. Sending a retry before visual inspection and redeployment was
also rejected.

## Risks and follow-up

- The first attempt must be inspected on paper; it is not a successful
  drawing result.
- A fresh validated job is required because the old job is terminal Faulted.
- P115 can still legitimately return controller error39 if the toolhead does
  not become ready; that should then Fault rather than time out in transport.
- A 30-second per-command window and 10-minute completion window still need
  live validation.

## Files

- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransportOptions.cs`:
  separate validated job timeouts.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs`: job command
  and final completion timeout use.
- `v2/tests/ConverterV2.Tests/GrblHalControllerTransportTests.cs`: slow-P115
  regression.
- Service README, `SENDER_SUPERVISOR_API.md`, lab note, roadmap, and
  engineering log: behavior and failed-attempt evidence.
