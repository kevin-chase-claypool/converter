---
id: RPSW-20261221-005
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Sender.Core/ControllerInputFlags.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransportOptions.cs
  - v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs
tags:
  - grblhal
  - sender
  - safety
  - pn
  - input-baseline
  - commissioning
related:
  - RPSW-20261221-004
  - RPSW-20261221-003
  - docs/integration/SENDER_SUPERVISOR_API.md
---

# Configure an exact asserted-input baseline

## Summary

The real Sender transport can now accept the bench-verified RP23U5XBB `Pn:ZA`
baseline only when `Sender:ControllerTransport:ExpectedAssertedInputPinFlags`
is explicitly set to `ZA`. The default remains empty and fail-closed. Dynamic
probe flag `P` is excluded; any added or missing non-probe flag blocks both
commissioning and Preflight.

## Reason

Read-only diagnostics mapped `Z` and `A` to the RP23U5XBB Z-min and A-min limit
inputs and showed the same steady letters during earlier successful X/Y homing
and probe captures. The operator approved explicitly accepting that exact
baseline instead of treating those two known static inputs as an unexplained
state or hard-coding a universal exception.

## Implementation

- Added `ExpectedAssertedInputPinFlags`, default empty. Validation accepts only
  unique uppercase non-probe letters and rejects `P`, lowercase letters,
  digits, and duplicates.
- `ControllerInputFlags.Evaluate` removes dynamic probe `P`, canonicalizes
  flags in controller axis order (`X`, `Y`, `Z`, `A`, `B`, `C`, ...), and
  requires exact set equality. A missing expected flag blocks just as an added
  flag does.
- The transport publishes the normalized baseline with its observation.
  Commissioning and `ControllerMachineSafetyStateSource` use the same
  evaluator, so a configured `ZA` accepts raw `Pn:ZAP` but rejects `Pn:ZBP`,
  `Pn:AP`, or `Pn:ZABP`.
- Added the opt-in variables to the deployment environment example as
  commented configuration only. The active Pi release remains unchanged.

## Verification

- Debug suite: **481/481** passed.
- Release build: **0 warnings, 0 errors**.
- Release suite: **481/481** passed.
- Coverage includes invalid baseline values, configured `ZA` allowing the
  historical `Pn:ZAP` observation through P113/P116 and full Preflight,
  changed/missing inputs blocking before send, probe-only `P`, and the real
  service process loading `ExpectedAssertedInputPinFlags=ZA` from environment.
- No deployment, hardware command, setting change, or motion was performed.

## Struggles and rejected approaches

The first canonical ordering sorted alphabetically and displayed the
controller's `ZA` as `AZ`. The comparator now follows controller axis order so
`ZA` remains `ZA`. Accepting any subset of expected flags was rejected because
a previously asserted input disappearing is also a meaningful hardware-state
change. Hard-coding `ZA` in the transport was rejected in favor of an explicit
bench-verified configuration boundary.

## Risks and follow-up

- The setting has fake-controller/process verification only and is not enabled
  on RPI4-HMI.
- Exact `ZA` says only that the observed static baseline matches. It does not
  prove why the unused inputs assert, and it does not replace exact
  `P113`/`P116` or `P115` evidence.
- The live `$21=1` hard-limit setting and its interaction with the asserted
  unused inputs still require review before deploying any commissioning or
  motion flag.

## Files

- `v2/src/ConverterV2.Sender.Core/ControllerInputFlags.cs`: exact baseline
  normalization and evaluation.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransportOptions.cs`:
  default-off baseline configuration and validation.
- `v2/src/ConverterV2.Sender.Core/ControllerSafetyEvidenceContracts.cs` and
  `GrblHalControllerTransport.cs`: normalized baseline in observations.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs`
  and `v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs`:
  exact-baseline gates.
- `v2/tests/ConverterV2.Tests/ControllerCommissioningTests.cs` and
  `SenderApiClientProcessTests.cs`: configured, changed, missing, invalid, and
  process-environment coverage.
- `v2/src/ConverterV2.Sender.Service/README.md`, `v2/README.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, `INTERFACES.md`,
  `v2/deploy/rpi4/README.md`, and `sender.env.example`: configuration and
  deployment boundary.
- `docs/project/ROADMAP.md` and `docs/project/ENGINEERING_LOG.md`: progress and
  session evidence.
