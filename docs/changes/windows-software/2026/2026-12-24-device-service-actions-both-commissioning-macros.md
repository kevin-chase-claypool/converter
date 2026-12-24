---
id: WSW-20261224-003
date: 2026-12-24
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/DeviceServiceActionsLayoutTests.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - device
  - service-actions
  - commissioning
  - home-register
  - pen-up-park
  - operator-ui
related:
  - ADR-113
  - ADR-112
  - WSW-20261222-028
---

# Expose both guarded commissioning macros in Device Service Actions

## Summary

The Converter V2 Device **Service Actions** card now shows both controller
macros: **Home & Register (G65 P113)** followed by **Pen Up & Park (G65 P116)**.
They use the same guarded commands and two-click confirmation as the workflow
checklist. The availability message is also refreshed when the Windows Host
finishes authenticating or another Sender operation releases the
commissioning commands.

## Reason

The operator identified the Service Actions card as missing Home & Register.
The earlier Device consolidation deliberately removed that button, leaving
only the checklist entry and the optional park action. In the actual Device
layout the operator expects both controller macros together in Service
Actions. The running Sender was healthy and reported hardware authority,
commissioning capability, and an Idle controller, so this was a UI omission
rather than a backend capability failure.

During verification a second, related presentation fault appeared: after
authentication completed and the checkbox commands became enabled, the card
could still show the pre-authentication or prerequisite text because
`CommissioningStatus` was only recomputed before `IsSenderBusy` cleared.

## Implementation

- Added a **Home & Register (G65 P113)** button to the Service Actions card in
  `MainWindow.xaml`, bound to the existing `HomeAndRegisterCommand`, ahead of
  the existing `PenUpAndParkCommand` button. Both retain the existing
  `SecondaryButtonStyle`, controller authority checks, owner lease, timeout,
  and second-confirmation behavior; no new motion path was introduced.
- Replaced the card note that said Home & Register appeared only in the
  checklist. It now states that Home & Register includes pen-clear and is
  sufficient to print, Pen Up & Park is optional full-retract/off-bed service,
  and both guarded macros require a second confirmation click.
- Centralized the commissioning available/blocked/unavailable status strings
  in `MainViewModel`. When `IsSenderBusy` clears and no action is armed or
  running, an availability-only message is recomputed from the current
  Sender/controller state. Completion and failure messages are preserved.
- The top workflow checklist still exposes Home & Register as its third print
  readiness step. Both entry points share `_armedCommissioningAction`, so
  arming either surface updates the one confirmation state and only the
  existing `CommissioningRequested` path can run the macro.

## Verification

- Added `DeviceServiceActionsLayoutTests`, which parses `MainWindow.xaml`,
  locates the `SERVICE ACTIONS` card, and requires exactly the
  HomeAndRegisterCommand/G65 P113 and PenUpAndParkCommand/G65 P116 buttons in
  that order.
- Added `Commissioning_status_refreshes_when_sender_busy_clears`, which
  reproduces authentication while busy, verifies both commands become
  executable when the call completes, verifies the ready message, and proves a
  subsequent commissioning completion message is not overwritten.
- Full Debug and isolated Release .NET suites both pass **527/527** with zero
  failures and zero skipped. Debug and Release builds completed with zero
  warnings and errors.
- Release Host was rebuilt and relaunched as PID `17080` from the standard
  worktree Release directory. Final `ConverterV2.Host.dll` SHA-256 is
  `97d76f7522fa4126a38376cb419223a672eff36431c2a950448360026aee0f7d`.
- Live Windows UI inspection confirmed the Service Actions card now visibly
  lists both Home & Register (G65 P113) and Pen Up & Park (G65 P116). During
  that later observation the controller had entered `Run` with no active job,
  so both buttons correctly rendered disabled and the card explained that an
  Idle controller is required. No macro was clicked and no motion was sent
  during this change.

## Struggles and rejected approaches

- Leaving Home & Register only in the top checklist was rejected by the
  operator's direct feedback: the Service Actions card is expected to hold
  both macros.
- Creating a second command or direct Sender call for the Service Actions
  button was rejected. Binding the same Main ViewModel command preserves the
  single armed-confirmation state and all existing safety checks.
- Unconditionally rewriting `CommissioningStatus` whenever busy clears was
  rejected because commissioning completes through the same busy transition
  and its success or failure message must remain visible.

## Risks and follow-up

- The two visible entry points are intentional and share one command state.
  Future UI work should not give Service Actions an independent macro path.
- Live macro execution was not performed in this session. The buttons remain
  gated on Sender-authenticated hardware authority, commissioning capability,
  fresh Idle controller state, no active job, and no other Sender operation.
- The controller was reporting `Run` during final visual inspection; that
  state was not changed by this work.

## Files

- `v2/src/ConverterV2.Host/MainWindow.xaml`: both macro buttons and updated
  Service Actions explanation.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: refreshed availability
  status after Sender busy clears.
- `v2/tests/ConverterV2.Tests/DeviceServiceActionsLayoutTests.cs`: XAML binding
  regression coverage.
- `v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs`: busy-clear status
  and command availability coverage.
- `v2/README.md`: current Device Service Actions behavior.
- `docs/decisions/ADR-113-both-commissioning-macros-in-device-service-actions.md`:
  superseding UI decision.
- `docs/project/ENGINEERING_LOG.md`: build, deployment, and live inspection
  evidence.
