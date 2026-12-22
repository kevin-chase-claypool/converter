---
id: WSW-20261222-017
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - v2/src/ConverterV2.Sender.Core/GrblHalProbeContracts.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
  - v2/src/ConverterV2.Sender.Service/Program.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/tests/ConverterV2.Tests/SenderMainViewModelTests.cs
tags:
  - converter-v2
  - print-order
  - checklist
  - commissioning
  - evidence
  - p113
  - p116
related:
  - WSW-20261222-009
  - WSW-20261222-016
---

# Sync remote commissioning evidence into the Converter checklist

## Summary

Converter V2's native **PRINT ORDER** checklist now reflects Home & Register
and Pen Up & Park even when the operator runs them inside the embedded desktop
Device console or another authorized HMI. Completed out-of-order steps turn
green independently, while the Next line still identifies the first missing
operation—for example, Home/Pen may be green while Slice plate remains current.

## Reason

The desktop Device console could send P113/P116, but it runs inside a
dependency-isolated WebView with no Host message bridge. The native checklist
only marked steps when its own buttons completed, so an embedded macro left it
showing “Waiting for Slice plate.” The Sender already held the authoritative
acknowledgement flags/timestamps but did not publish them in the monitor.

## Implementation

- Added optional `ControllerProbeSnapshot.CommissioningEvidence`, carrying the
  existing homed/registered/pen-clear/parked flags and observed timestamps.
  The transport publishes its current evidence snapshot; Sender fingerprints
  include every flag and timestamp so SSE emits macro transitions.
- Converter Host starts a read-only monitor poll every 1.5 seconds once an
  authenticated client exists. It does not alter sender connection state on a
  transient poll failure and shares the existing client/lifetime.
- `MainViewModel.ApplyRemoteCommissioningEvidence` validates each timestamp
  against the documented five-minute lifetime plus 30-second clock skew.
  Home requires fresh homed+registered; Pen requires fresh clear+parked.
- Evidence changes update both checklist cards and the Next instruction
  without requiring a slice or active job. P113 intentionally clears
  pen/park evidence; P116 preserves registration. Expired or invalidated
  evidence disappears on the next tick.

## Verification

- New view-model test applies a fresh remote P116-style snapshot with no
  slice: Home and Pen become complete, Slice remains current, and Next says
  Slice plate. A subsequent P113-style snapshot clears Pen while preserving
  Home; six-minute-old evidence clears both.
- Debug build completed with zero warnings/errors and the full suite passed
  **506/506**.

## Struggles and rejected approaches

- Enabling WebView web messages/Host objects was rejected because the Device
  boundary deliberately disables them.
- Parsing desktop button clicks or injecting JavaScript was rejected; Sender
  evidence is the authoritative result regardless of which UI initiated it.
- Treating macro activity as completion was rejected. Only exact Sender
  acknowledgement timestamps update the checklist.

## Risks and follow-up

- Polling adds one authenticated loopback/tailnet monitor read every 1.5
  seconds while Converter is running and authenticated. It does not request
  controller commands or modify job/safety state.
- Clock skew beyond 30 seconds between Windows and Pi can defer/expire the
  visual card slightly early; Sender Preflight remains authoritative.

## Files

- `GrblHalProbeContracts.cs`, `GrblHalControllerTransport.cs`, and
  `Program.cs`: evidence publication and SSE fingerprint.
- `MainWindow.xaml.cs` and `MainViewModel.cs`: monitor poll and freshness/state
  application.
- `SenderMainViewModelTests.cs`, `v2/README.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, and
  `docs/project/ENGINEERING_LOG.md`: tests and behavior.
