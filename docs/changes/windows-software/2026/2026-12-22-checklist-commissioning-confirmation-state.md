---
id: WSW-20261222-019
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/PrintReadinessStep.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - print-order
  - checklist
  - commissioning
  - confirmation
  - p113
  - p116
related:
  - WSW-20261222-016
  - WSW-20261222-017
---

# Show commissioning confirmation and running state in the checklist

## Summary

Clicking **Home & Register** or **Pen Up & Park** in Converter V2's top
**PRINT ORDER** checklist now visibly arms that card for twelve seconds:
the card turns amber, its badge becomes `!`, its status explains the timeout,
and its button changes to **Confirm Home & Register** or
**Confirm Pen Up & Park**. A second click is the only action that sends the
macro. While the guarded request is active, the card switches to a cyan
**Running...** state.

The top checklist also shows **Running...** when another authorized surface
starts P113 or P116, using the Sender's existing `activeOperation` observation.
Controller acknowledgement still supplies the fresh evidence that turns the
card green.

## Reason

The operator clicked **Pen Up & Park** and the top checklist appeared
unchanged. Live inspection after restart showed an Idle controller, no active
operation, false commissioning evidence, and no commissioning POST reaching
the Pi Sender. The native button was opening a separate modal confirmation;
the first click therefore produced no checklist state even though confirming
the dialog was the actual execution gate.

The embedded Device console already used a visible two-click confirm, but the
native checklist did not expose the same state. That made the confirmation
step look like a broken button and left no top-level feedback while long
commissioning macros ran.

## Implementation

- Added `Confirming` and `Running` states to `PrintReadinessStep`, with
  non-colour badge/text cues (`!`, `…`, status text, and button label).
- The first native commissioning click now only arms the selected action for
  twelve seconds. Selecting the other action replaces the armed target;
  expiry, sender busy transitions, disconnects, URL changes, or active-job
  changes cancel the arm.
- The second click consumes the arm, switches the card to `Running`, disables
  overlapping send/diagnostic controls, and raises the existing guarded
  commissioning request. No OS modal is used on this path.
- `MainWindow` clears the running state in `finally`; success still marks
  evidence only after the Sender request returns its acknowledgement.
- The existing 1.5-second read-only monitor poll maps Sender
  `controllerProbe.activeOperation` values for P113/P116 into the same
  checklist-running state. Completion still comes only from fresh
  `commissioningEvidence` flags/timestamps.
- The checklist XAML adds amber confirmation and brighter cyan running styles.

## Verification

- Regression-first proof:
  `Native_commissioning_click_arms_checklist_before_sending` failed before the
  fix because the first command execution emitted `PenUpAndPark` immediately.
  That run went red with `Collection: [PenUpAndPark]`; it was not a hardware
  command because the test subscribes only to the view-model event.
- After the fix, the same test proves that the first click emits no request,
  shows **Confirm Pen Up & Park**, then sends only after the second click.
  It also verifies twelve-second timeout reversion and the visible running
  state. A second test maps remote `Pen Up & Park (G65 P116)` activity into
  the checklist and clears it when Sender reports no operation.
- Release build completed with zero warnings and errors. The full Release
  suite passed **508/508**.
- Live smoke on the rebuilt Host (PID `20160`) clicked **Pen Up & Park** once.
  The card changed to amber `Confirming`, button label
  **Confirm Pen Up & Park**, and the summary displayed the twelve-second
  instruction. Sender logs contained no commissioning POST, flags remained
  false, and the controller stayed Idle. After the timeout, the card reverted
  to **Pen Up & Park** and **Next: Slice plate.** No motion was sent. After the
  final cleanup build and test run, Release was relaunched as PID `35600`.

## Struggles and rejected approaches

- Keeping the native MessageBox and only updating text underneath it still
  hides the checklist transition and feels unlike the embedded two-click
  control, so it was removed.
- Treating the first click as completion was rejected: only the Sender's
  acknowledged evidence may turn a card green.
- Sending a synthetic completion or faking `Running` from a click was
  rejected. Running comes from the local guarded request or Sender's observed
  `activeOperation`; completion comes from acknowledged evidence.
- Adding a WebView Host message bridge solely to mirror the embedded HMI's
  first-click arm was rejected because that boundary is intentionally closed.
  The embedded control already shows its own confirm state; once it sends,
  the top checklist reflects Sender `activeOperation`.

## Risks and follow-up

- Twelve seconds is a deliberate safety/UX balance. If operator testing shows
  it is too short for touch use, adjust the shared lifetime and tests rather
  than removing expiry.
- A first click inside the embedded Device console still arms only that
  embedded card; the top checklist begins showing **Running...** after the
  second click sends through Sender.
- No Sender API, firmware, or controller command behaviour changed.

## Files

- `MainViewModel.cs`: arm/consume/cancel/running state, remote operation
  mapping, summary/status/label updates.
- `PrintReadinessStep.cs`: confirming/running states and accessible badges.
- `MainWindow.xaml`: amber confirmation and cyan running checklist styles.
- `MainWindow.xaml.cs`: removes the native modal, clears running state, and
  consumes Sender `activeOperation` during monitor polling.
- `SenderMainViewModelTests.cs`: red-to-green regression and remote running
  coverage.
- `v2/README.md` and `docs/project/ENGINEERING_LOG.md`: current behaviour and
  verification history.
