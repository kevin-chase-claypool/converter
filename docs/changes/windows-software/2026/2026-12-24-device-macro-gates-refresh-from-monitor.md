---
id: WSW-20261224-004
date: 2026-12-24
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - sender
  - monitor
  - stale-state
  - commissioning
  - macros
  - device
related:
  - WSW-20261224-003
  - ADR-113
---

# Refresh Device commissioning gates from Sender monitor updates

## Summary

Converter V2's periodic Sender monitor now updates the Host's controller state,
hardware authority, commissioning capability, connection text and runtime
controls. When the controller returns to Idle, or Sender capability changes,
the Device **Service Actions** buttons unlock from the background monitor
without the operator having to press **Check sender**.

## Reason

The operator reported the Home & Register and Pen Up & Park buttons disabled
again in Converter V2. Live inspection showed:

- Pi Sender `/healthz` and `/api/sender/status`: `grblhal-telnet`, hardware
  authority true, controller **Idle**, no active job, commissioning capability
  true, fresh Connected probe at 18:12.
- Converter V2 Host: stale `grblhal-telnet | Run | hardware authority | no
  active job`, disabled Service Actions and runtime timestamp frozen around
  15:39.

Pressing **Check sender** immediately refreshed the Host and enabled both
macros, proving authentication and the guard were healthy. The 1.5-second
`GetMonitorAsync` timer called `ApplySenderMonitor`, but that method only
updated package/operator-queue state and remote evidence. It never updated
`_senderControllerState`, `HasHardwareAuthority`, `CanRunCommissioningActions`,
`SenderConnectionStatus`, the commissioning availability message or
`ControllerSettings`. A controller transition after the last explicit status
check therefore left the local macro gate stale indefinitely.

## Implementation

- `ApplySenderMonitor` now consumes `snapshot.Status` on every successful poll.
  It updates authentication, hardware authority, commissioning capability,
  controller state, active job ID and the visible Sender connection string.
- First-time monitor connection clears volatile safety evidence just like the
  explicit connection path. Existing evidence is preserved on later polls.
- When the current commissioning text is an availability message, it is
  recomputed as ready/blocked/unavailable. Armed confirmation, running,
  completion and failure messages remain untouched.
- `ControllerSettings.ApplyServiceStatus` receives a synthesized
  `SenderServiceStatus` from the monitor snapshot so runtime feed controls and
  read-only settings availability also refresh.
- The existing armed confirmation is not cleared by periodic polls. The
  operator still gets the full double-click confirmation window.
- No Sender API, Pi service, HMI asset, firmware or motion authority changed.

## Verification

- Added
  `Sender_monitor_refreshes_stale_controller_gate_for_commissioning`: starts
  from an authenticated `Run` status with both commands disabled, applies an
  Idle monitor snapshot, verifies both commands become executable, verifies
  the Idle connection text, then verifies an armed Home & Register
  confirmation survives the next monitor update.
- Full Debug and isolated Release .NET suites pass **528/528**, zero failed,
  zero skipped; both builds completed with zero warnings and errors.
- Release Host was rebuilt and relaunched as PID `42676`. Final
  `ConverterV2.Host.dll` SHA-256:
  `9865957dc8caff8af776540f79175a5182a6d74362278266e529a569107ec113`.
- Live Converter V2 inspection after relaunch, without manually pressing
  **Check sender**, showed `grblhal-telnet | Idle | hardware authority | no
  active job`; both Device Service Actions buttons were enabled and the card
  read `Controller is Idle. Refresh home/register and clear/park evidence
  before Preflight.`
- No macro was clicked during verification and no motion was sent.

## Struggles and rejected approaches

- Adding another explicit refresh button or requiring the operator to press
  **Check sender** was rejected; the existing background monitor already had
  the fresh snapshot and should drive the gate.
- Calling `SetSenderConnection` directly from each periodic poll was rejected
  because it clears the armed commissioning action and would prevent the
  second confirmation click.
- Treating the buttons as the defect was rejected: the Sender was Idle and the
  buttons correctly reflected stale local Host state.

## Risks and follow-up

- A failed periodic monitor request still remains deliberately quiet; the Host
  can display the last successful state until a later poll succeeds or the
  operator presses **Check sender**. Adding a bounded monitor-freshness
  timeout and visible stale indication would be a separate improvement.
- This fix was verified against the live Idle Sender. Supervised execution of
  each macro and a controller Run→Idle transition caused by real motion remain
  physical operational tests.

## Files

- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: monitor status
  application and gate refresh.
- `v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs`: stale Run to Idle
  and armed-confirmation regression.
- `v2/README.md`: current monitor behavior.
- `docs/project/ENGINEERING_LOG.md`: live diagnosis and deployment evidence.
