# ADR-110: Preserve registration evidence across verified completed channels

- Status: accepted
- Date: 2026-12-22
- Related: ADR-026, ADR-105, ADR-106, ADR-109

## Context

The real Sender records P113 home, P100 registration, and pre-start pen-clear
evidence in a volatile controller-bound ledger. Preflight previously treated
those facts as usable for only five minutes. That introduced an arbitrary
wall-clock blocker: long CMYK channels could finish normally and park, yet the
next channel was rejected as having stale evidence until the operator repeated
Home & Register.

Machine homing and G54 registration do not decay with time. They persist while
the same Sender retains the controller session, the controller stays
connected/fresh and Idle, and no reset, stop, fault, reconnect, or coordinate
changing program invalidates them. The time limit did not measure a physical
change and conflicted with the required one-registration Y → C → M → K
workflow.

## Decision

- Remove wall-clock expiry from Sender home/registration/pen-clear evidence
  and from Converter V2's mirrored checklist state. Live controller
  observation freshness, exact asserted-input baseline, profile identity,
  stored-plan verification, and Idle state remain mandatory.
- Keep the evidence ledger volatile. Stop/soft-reset, alarm or protocol fault,
  controller disconnect, transport failure, and Sender restart clear it.
  Starting a job drops only the optional parked claim.
- When the controller transport produces complete, accepted job-completion
  evidence (normal M2, Sender drained, Idle, P115 clear, measured G53 park),
  record that observed completion time, restore pen-clear/parked facts, and
  retain previously established home/registration facts.
- Refresh continuity only for a registration-preserving job stream. The real
  transport accepts the converter's known motion/tool vocabulary: G0–G4,
  G17, G21, G53, G54, G65 P115, G90, G94, M2/M3/M5/M30/M64/M65, and their
  ordinary axis/feed/tool parameters. Unknown commands or any G10, G28, G30,
  G92, other G65 macro, or non-G54 coordinate-system mutation do not qualify.
  A verified completion containing one clears the retained evidence so the
  next channel must run Home & Register again.
- Each generated CMYK channel keeps its own normal end sequence: final M5
  PEN_CLEAR, optional commissioned full retract through P115/M65/M64, measured
  G53 machine-coordinate park, and M2. The next channel returns from that park
  to G54 X0 Y0, assumes its own fixed A angle, and does not repeat P113.

## Consequences

- One Home & Register before a package is sufficient across Y, C, M, and K,
  including when channels run much longer than five minutes or the operator
  waits between starting channels.
- Controller disconnect/reset/fault, operator Stop, Sender restart, or a
  non-registration-preserving job still fail closed.
- Completion evidence governs the next channel; elapsed wall time alone no
  longer blocks it.
- Converter V2 no longer shows a misleading countdown or disables Send and
  print when the P113 timestamp is old. It still clears mirrored evidence when
  the Sender reports disconnection, missing evidence, or restart.

## Verification

- Real-transport regression runs a Y → C package with a delayed channel and
  proves C starts without another P113. The paired case with a G10 work-
  coordinate mutation proves C blocks and reports missing registration.
- Controller safety tests prove home/registration/pen-clear remain valid beyond
  the former five-minute limit while profile and plan-hash failures still
  block.
- Converter checklist tests prove Home & Register remains complete after six
  simulated minutes while the 12-second confirmation-click timeout still
  behaves unchanged.
- Full Release suite passes **516/516** with a clean build.

## Files

- `v2/src/ConverterV2.Sender.Core/ControllerSafetyEvidenceTracker.cs`,
  `ControllerSafetyOptions.cs`, and `GrblHalControllerTransport.cs`.
- `v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs`
  and `Program.cs`.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs` and
  `MainWindow.xaml.cs`.
- Corresponding Sender, transport, commissioning, and ViewModel tests.
