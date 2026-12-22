---
id: WSW-20261222-009
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/PrintReadinessStep.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - workflow
  - print-order
  - checklist
  - commissioning
  - sender
  - preflight
  - ux
related:
  - WSW-20261222-007
  - WSW-20261222-008
---

# Add a visible Print order checklist to Converter V2

## Summary

Converter V2 now shows a persistent **PRINT ORDER** ribbon between the main
header and work area for Convert. Five numbered cards show exactly where the
operator is in the print sequence and provide the corresponding guarded action:

1. **Slice** -> **Slice plate**
2. **Connect sender** -> **Check sender**
3. **Home + register** -> **Home & Register**
4. **Pen clear + park** -> **Pen Up & Park**
5. **Print** -> **Send & print**

Completed steps are green, the current step is cyan, waiting/blocked steps
retain a plain-language reason, and a compact Next line names the next action.

## Reason

The operator completed a long slice, authenticated the sender, and saw Send to
print enabled, but the physical readiness state was hidden. Clicking it
uploaded and validated the job and then failed Preflight because pen-clear and
parked evidence were absent. The Device sidebar contained the detailed failure,
but the normal Preview workflow did not explain the prerequisite order.
The operator requested visible buttons and a checklist beside the existing
Slice plate and send actions.

## Implementation

- `PrintReadinessStep` is a presentation record containing the number, title,
  status, state, badge, action label, and existing command.
- `MainViewModel` derives the five cards and Next summary from current slice,
  authenticated hardware authority, commissioning capability, local command
  completion, freshness expiry, and Preflight state.
- The ribbon sits directly under the shared header, uses one equal-width card
  per operation, and hides for CMYK so the audited package workflow is
  unchanged. Its buttons dispatch the same Slice, Check sender, commissioning,
  and Send & print commands as the rest of the Host.
- Home/Register and Pen-clear/park successes start a five-minute presentation
  countdown and expire from the checklist. A successful fresh Preflight marks
  both physical steps complete. Blocked Preflight reasons that omit only
  pen-clear/park mark homing/registration confirmed and move the cyan current
  outline to Pen Up & Park.
- Convert **Send & print** now requires current slice upload eligibility,
  hardware authority, and either local fresh commissioning evidence or a
  current fresh Ready Preflight. The action still performs its own new upload,
  validation, fresh server Preflight, and Start sequence.
- A blocked combined send now shows a warning dialog stating that print did not
  start, includes the structured reason, and points back to the checklist.
  Nothing is started by the dialog or checklist state update.

## Verification

- Debug build completed with zero warnings/errors; Debug tests passed
  **501/501**, including two new tests for checklist advancement/expiry and
  classification of a pen-clear/park-only Preflight block.
- Isolated Release build completed with zero warnings/errors.
- Live Debug WPF inspection showed the five-card ribbon, Next summary, green
  completed Slice/Connect cards, cyan current Home + register card, and
  disabled Send & print. Slicing the default artwork advanced the live state to
  “Next: Home & Register with the bed clear and pen lifted.”
- No macro, upload, or motion was triggered by this verification; existing
  commissioning confirmation dialogs and Pi safety checks remain in force.

## Struggles and rejected approaches

- Relying on a disabled Send & print button with no visible prerequisite list
  was rejected; the operator could see the grey action but not the missing
  sequence.
- Automatically running Home & Register or Pen Up & Park from Send & print was
  rejected because both commands move hardware and require explicit physical
  confirmation and a clear bed.
- Reading the five-minute lifetime from the Sender configuration would be
  stronger than the Host's documented default. The current status API does not
  expose that configured value, so the local countdown is presentation only
  and the fresh Pi Preflight remains authoritative.

## Risks and follow-up

- The Host countdown assumes the documented five-minute safety-evidence
  lifetime. If a deployment changes `Sender:Safety:EvidenceMaxAgeMs`, the
  checklist may be optimistic or conservative by that difference, but it
  cannot authorize motion: fresh Pi Preflight still gates Start.
- Commissioning evidence established outside this Host session is learned
  from a successful Preflight rather than a dedicated readiness endpoint.
  Adding a read-only sender readiness snapshot to the status API would let a
  restarted Host display server-known evidence immediately.
- The Release process holding the operator's existing slice was left open;
  the checklist is verified in Debug/isolated Release and reaches the running
  Release executable on its next clean rebuild.

## Files

- `v2/src/ConverterV2.Host/MainWindow.xaml` and `MainWindow.xaml.cs`: ribbon
  layout, safety-evidence timer, commissioning success marking, reason
  propagation, and visible blocked-send dialog.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs` and
  `PrintReadinessStep.cs`: checklist state, expiry, action mapping, and stricter
  Send & print presentation gate.
- `v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs`: checklist
  progression, expiry, blocked-reason classification, and updated send gates.
- `v2/README.md`, `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and
  `docs/project/ENGINEERING_LOG.md`: current UI contract and verification.
