# ADR-113: Both commissioning macros appear in Device Service Actions

- Status: accepted
- Date: 2026-12-24
- Related: ADR-112, ADR-111, ADR-109

## Context

ADR-112 consolidated Device controls and moved Home & Register out of the
Windows Service Actions card so it appeared only in the top workflow
checklist. In actual use the operator reported the macro missing from Service
Actions. The Service Actions card already holds Pen Up & Park, and the
embedded HMI is intentionally monitor-only, so the Windows card is the natural
place to keep both direct controller macros together.

The Sender still reports commissioning capability only when hardware
authority is present, the controller is Idle, no job is active, and the
capability flag is enabled. Removing a button from the UI did not change that
safety boundary.

## Decision

- The Windows Device **Service Actions** card exposes both guarded macros in
  this order: **Home & Register (G65 P113)** and **Pen Up & Park (G65 P116)**.
- Both buttons bind the existing Main ViewModel commands. They share one armed
  action, confirmation lifetime, running state, Sender route, owner lease, and
  post-action status/evidence refresh.
- Home & Register remains the required print-readiness step in the top
  workflow checklist. The checklist button and Service Actions button are two
  entry points to the same command, not two implementations.
- This decision supersedes only the Service Actions bullet in ADR-112. The
  single Operator Deck, monitor-only embedded HMI, and conditional Print
  Packages decisions remain in force.
- Commissioning availability text is recomputed when a Sender operation stops
  being busy if the current text is only an availability message. Explicit
  completion, failure, armed, and running messages are never overwritten.

## Consequences

- Operators can find both controller macros together on the Device sidebar as
  well as Home & Register in the print checklist.
- The visible controls do not broaden authority: both still require
  authenticated Sender, hardware authority, commissioning capability, fresh
  Idle controller, no active job, no busy Sender operation, and a second
  confirmation click.
- The status text stays consistent after automatic Sender authentication and
  after unrelated Sender operations clear.
- Other HMI surfaces and the Sender API are unchanged.

## Verification

- `DeviceServiceActionsLayoutTests` checks the XAML card contains both bound
  buttons and labels.
- `SenderMainViewModelTests` checks both commands enable after a busy
  authentication clears and that completion text survives the busy clear.
- Full Debug and isolated Release .NET suites pass **527/527**.
- Rebuilt Release Host PID `17080` visually shows both buttons in Service
  Actions; later inspection with controller state `Run` shows both correctly
  disabled pending fresh Idle.
