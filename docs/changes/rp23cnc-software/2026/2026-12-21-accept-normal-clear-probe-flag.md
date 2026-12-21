---
id: RPSW-20261221-003
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
  - hardware
status: implemented
components:
  - v2/src/ConverterV2.Sender.Core/ControllerInputFlags.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs
  - v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs
tags:
  - grblhal
  - sender
  - safety
  - pn
  - probe
  - pen-clear
  - z-limit
  - a-limit
related:
  - RPSW-20261221-002
  - docs/report/lab-notes/2026-12-21-removed-pen-probe-flag-interpretation.md
---

# Accept the normal clear-probe flag without allowing limit inputs

## Summary

Sender safety and commissioning checks now ignore only an asserted probe flag
`P`. Every other active `Pn:` letter still blocks. The current live
`Pn:ZAP` therefore blocks on `Z` and `A`, while the `P` flag is consistent with
the confirmed no-pen clear-ready state.

## Reason

The previous safety slice treated every non-empty `Pn:` field as unsafe. A
Pi-local read-only query with the carriage clear and no pen still returned
`Pn:ZAP`. The installed toolhead intentionally asserts GP27/U3 to the
controller probe input for both `CONTACT_READY` and `CLEAR_READY`, so blanket
rejection of `P` would permanently prevent the normal clear-state
commissioning path.

## Implementation

- `ControllerInputFlags.GetNonProbeFlags` removes only the probe letter `P`
  from the blocking set. Unknown letters and all axis/control flags remain
  blocking.
- Real-transport commissioning now rejects the reduced non-probe flags before
  transmission. `Pn:P` alone is accepted; `Pn:ZAP` reports blocking `Pn:ZA`.
- `ControllerMachineSafetyStateSource` applies the same distinction.
  Pen-clear evidence still requires the exact `G65 P116` completion following
  its controller-side `P115` clear check and fresh Idle reports; active `P`
  alone is not treated as pen-clear evidence.
- No live sender deployment or configuration was changed.

## Verification

- Debug suite: **473/473** passed.
- Release build: **0 warnings, 0 errors**.
- Release suite: **473/473** passed.
- Commissioning tests now exercise a complete `P113` then `P116` sequence
  with `Pn:P` active and the full safety gate passing.
- The live `Pn:ZAP` negative case still blocks before any `G65` is sent, with
  the blocking reason reduced to `Pn:ZA`.
- Pi raw status at `10.10.10.2:23` remained
  `<Idle|MPos:0.000,0.000,0.000,0.000|Bf:100,1023|FS:0,0|Pn:ZAP|Ov:100,100,100>`
  with the carriage physically clear and no pen installed.

## Struggles and rejected approaches

Accepting any `Pn:` field would also accept real or unexplained `Z`/`A` limit
assertions. Treating active `P` as pen-clear proof was also rejected because
the same probe level asserts for `CONTACT_READY` and `CLEAR_READY`; proof stays
bound to exact M5/`P115`/`P116` completion. The Windows direct TCP test failed
because Windows is on isolated Wi-Fi rather than the controller subnet; the
read-only check therefore ran on the Pi using the documented SSH identity.

## Risks and follow-up

- `Z` and `A` remain active on unused/uninstalled inputs and continue to block
  all real commissioning. Their cause must be measured or formally resolved.
- `P` alone does not prove which toolhead state is active; exact P115/P116
  evidence remains mandatory for preflight.
- Live commissioning, reconnect, flow-control streaming, and trusted job
  completion remain unqualified.

## Files

- `v2/src/ConverterV2.Sender.Core/ControllerInputFlags.cs`: probe/non-probe
  flag classification.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs`:
  commissioning input gate.
- `v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs`:
  Preflight input flags.
- `v2/tests/ConverterV2.Tests/ControllerCommissioningTests.cs`: `Pn:P` and
  `Pn:ZAP` safety coverage.
- `v2/src/ConverterV2.Sender.Service/README.md`, `v2/README.md`,
  `v2/deploy/rpi4/README.md`, `docs/integration/INTERFACES.md`, and
  `docs/integration/SENDER_SUPERVISOR_API.md`: current safety contract.
- `docs/report/lab-notes/2026-12-21-removed-pen-probe-flag-interpretation.md`:
  raw status and physical evidence.
- `docs/project/ROADMAP.md` and `docs/project/ENGINEERING_LOG.md`: progress and
  verification record.
