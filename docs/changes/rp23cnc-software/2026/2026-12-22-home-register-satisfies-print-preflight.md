---
id: RPSW-20261222-002
date: 2026-12-22
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Sender.Core/ControllerSafetyEvidenceTracker.cs
  - v2/src/ConverterV2.Sender.Core/MachineSafetyGate.cs
  - v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/ControllerCommissioningTests.cs
tags:
  - grblhal
  - sender
  - safety
  - preflight
  - p113
  - p116
  - home-register
  - checklist
related:
  - RPSW-20261221-002
  - WSW-20261222-017
  - docs/decisions/ADR-109-home-register-satisfies-preflight-pen-clear.md
---

# Make successful Home & Register sufficient for Preflight

## Summary

A completed `G65 P113` now restores the historical workflow: Home & Register
alone records fresh home, P100 registration, and pre-start pen-clear evidence
and enables Preflight/printing. `G65 P116` remains available as an optional
P115-confirmed GP2 full-retract and off-bed park action, but it is no longer a
printing prerequisite.

Converter V2's top checklist is now four steps: Slice → Connect sender → Home &
Register → Print. Pen Up & Park remains in the Device action panel and HMI.

## Reason

The operator ran Pen Up & Park and then Home & Register, after which the
checklist still required Pen Up & Park again. Git history showed why: the
controller-bound provider added on 2026-12-21 added an off-bed park requirement
and changed P113 to record home/register only. Before that provider, the
deployed safety source did not enforce this two-macro sequence, matching the
operator's recollection that Home & Register alone had been sufficient.

P113 already begins with M5 PEN_CLEAR and a three-second dwell before homing
and registration motion. P116 is stronger—it confirms clear through `P115 Q0`,
retracts to the GP2 lift-home switch, and parks with `G53`—but the registered
center frame is a valid print start position.

## Implementation

- `ControllerSafetyEvidenceTracker` records `PenClear=true` on exact P113
  completion while keeping `Parked=false`. P116 continues to record optional
  P115-confirmed full-retract/park and preserves registration.
- `MachineSafetyGate` retains connected/fresh Idle, home, P100 registration,
  pen-clear, active-profile, stored-plan hash/revision, and exact input-baseline
  checks. It no longer requires `Parked`.
- `ControllerMachineSafetyStateSource` no longer turns stale optional park
  evidence into a Preflight blocker. End-of-job completion still requires
  P115-after-M5 clear and measured off-bed park.
- Converter's native VM marks pen-clear with P113 locally, accepts remote
  `penClear=true, parked=false`, and renders four checklist cards. Home &
  Register's status says pen-clear is included.
- Device, desktop HMI, and phone HMI text now identify Pen Up & Park as
  optional full retract/park. HMI assets advance to `20261222-livecommission`.
- ADR-109 records the restored policy and its risk boundary.

## Verification

- Regression-first proof:
  `Home_and_register_evidence_alone_passes_safety_gate` failed before the fix
  with `["Pen-clear state is not confirmed.", "Post-clear park position is not
  confirmed."]`.
- After the fix, coverage proves P113 alone passes Preflight, P116 → P113 still
  passes without repeating park, a safe snapshot with `Parked=false` passes,
  and Converter enables Send & print after MarkHomeAndRegistrationEvidence
  without calling the P116 marker.
- Release build completed with zero warnings and zero errors. The Release suite
  passed **512/512**. HMI smoke and desktop smoke pass; the HMI Python suite
  passed **75/75**.
- No P113/P116 macro, firmware setting, or controller command bytes changed.
- Sender `a1951488-dirty-20261223000928` is active as PID `331678` over rollback
  `70ae945f-dirty-20261222220222`; HMI
  `a1951488-dirty-20261223000955` is active over rollback
  `ff695f96-dirty-20261222215652`, and Windows Converter Release was relaunched
  as PID `30928`. Live UI exposes four checklist cards with Home & Register as
  the sole commissioning prerequisite. Sender restart cleared prior volatile
  evidence as designed; the next operator P113 run exercises live activation.

## Struggles and rejected approaches

- Keeping P116 as a hard requirement was rejected by the operator after
  reviewing the current policy; it broke the established Home & Register-only
  print workflow.
- Pretending P116 ran when P113 completed was rejected. Evidence now states
  exactly what is known: pre-start pen-clear is true and off-bed park is false.
- Treating `Parked` as the same fact as `PenClear` was rejected; P116's stronger
  optional service state remains visible and usable.
- Changing P113 firmware to add P115 confirmation was not done because it would
  require a controller macro deployment and was unnecessary to restore the
  operator-approved pre-start contract.

## Risks and follow-up

- P113's pre-start clear evidence is the wrapper's commanded M5 plus fixed
  dwell, not a P115 sensor acknowledgement or GP2 full retract. P116 remains
  the deliberate choice when that stronger state is required.
- Evidence remains volatile and expires after five minutes; Sender restart
  clears it, so P113 must be refreshed before a later job.
- End-of-job completion remains strict and still requires confirmed clear and
  measured machine-coordinate park.

## Files

- `ControllerSafetyEvidenceTracker.cs`, `MachineSafetyGate.cs`, and
  `ControllerMachineSafetyStateSource.cs`: P113 evidence and Preflight policy.
- `MainViewModel.cs`, `MainWindow.xaml`, and `MainWindow.xaml.cs`: four-card
  checklist and optional P116 behavior.
- `ControllerCommissioningTests.cs`, `MachineSafetyGateTests.cs`,
  `SenderMainViewModelTests.cs`, and `GrblHalProbeTests.cs`: safety and UI
  regressions.
- `hmi/app.js`, `hmi/desktop/desktop.js`, and HMI docs: operator wording and
  optional Park presentation.
- `v2/README.md`, Sender Service README, API/interface documents, firmware
  calibration notes, roadmap, and engineering log: current-state records.
- `ADR-109-home-register-satisfies-preflight-pen-clear.md`: accepted policy.
