---
id: WSW-20261221-017
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: implemented
components:
  - v2/src/ConverterV2.Host
  - v2/src/ConverterV2.Sender.Client
  - v2/src/ConverterV2.Sender.Service
  - hmi/app.js
tags:
  - converter-v2
  - hmi
  - commissioning
  - p113
  - p116
  - machine-status
  - live-position
  - sender
related:
  - RPSW-20261221-011
  - RPSW-20261221-008
  - docs/integration/SENDER_SUPERVISOR_API.md
---

# Add desktop commissioning and live HMI machine status

## Summary

Converter V2 Device now exposes explicitly confirmed Home & Register and Pen
Up & Park commissioning commands. The Sender monitor and HMI now carry live
controller state, freshness, position, and active operation so long P113,
P116, and print operations are visibly BUSY instead of appearing idle or
blank.

## Reason

The wireless print passed only after external API setup: restart clears
volatile safety evidence, the desktop had no commissioning controls, and the
HMI showed only sender job metadata. During P113 the single transport command
gate intentionally blocks new status polls, so the HMI saw stale/probe
disconnected data with no indication that a macro was running.

## Implementation

- `HttpSenderApiClient` adds leased Home & Register and Pen Up & Park POSTs
  with exact confirmation headers and a 12-minute per-request timeout, leaving
  the normal 20-second client request limit unchanged.
- Converter V2 Device checks `CanRunCommissioningActions`, hardware authority,
  authenticated sender, Idle state, no active job, and non-busy UI before
  enabling buttons. Each button requires an explicit warning confirmation.
- The Device sidebar contains Home & Register (`G65 P113`) and Pen Up & Park
  (`G65 P116`) controls with operation/result status and refreshes controller
  status/settings afterward.
- `ControllerProbeSnapshot` carries `activeOperation` and
  `operationStartedAt`; real transport sets them for running jobs and
  commissioning macros and clears them on completion/failure/cancel.
- `SenderMonitorSnapshot` now carries `controllerProbe`. Both `/api/v1/monitor`
  and SSE event snapshots are composed with current controller probe data;
  SSE emits when job sequence OR controller state/position/freshness/operation
  changes.
- HMI adds a Machine status card, live DRO values, a persistent state badge,
  and System-status controller fields. A running P113 displays
  `BUSY · Home & Register` even while the command gate makes normal polling
  stale.

## Verification

- .NET Debug and Release suites: **488/488** each; Release build 0
  warnings/errors.
- Client tests assert lease and exact confirmation headers for both routes.
- ViewModel tests assert commissioning is enabled only with authority,
  capability, Idle state, no active job, and authenticated non-busy sender.
- Transport test observes `Home & Register (G65 P113)` active operation while
  a delayed commissioning command is running and null afterward.
- HMI smoke and desktop smoke tests pass, including a stale/disconnected probe
  with active P113 operation and live `X/Y` DRO values.

## Struggles and rejected approaches

Extending only the P113 HTTP timeout was rejected because the Host also had a
20-second HttpClient timeout. Showing only `Disconnected/stale` was rejected
because it was technically true but hid the cause; the explicit active
operation explains why the single session is not polling.

## Risks and follow-up

- Source tests use fake controller/HMI DOM; live deployment and visual review
  remain.
- The desktop commissioning buttons require the deployed environment to keep
  hardware authority, runtime controls, and commissioning enabled; evidence
  still defaults empty after restart and gates job Start.
- Reconnect and flow-control streaming remain open.

## Files

- `v2/src/ConverterV2.Sender.Client/SenderClientContracts.cs` and
  `HttpSenderApiClient.cs`: commissioning methods and long-request timeout.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`,
  `DeviceSendChoice.cs`, `MainWindow.xaml`, and `MainWindow.xaml.cs`:
  guarded desktop controls.
- `v2/src/ConverterV2.Sender.Core/GrblHalProbeContracts.cs`,
  `SenderContracts.cs`, `GrblHalControllerTransport*.cs`, and
  `v2/src/ConverterV2.Sender.Service/Program.cs`: active operation and monitor
  composition.
- `hmi/app.js` and `hmi/tests/smoke.cjs`: live machine status.
- `v2/tests/ConverterV2.Tests`: client, ViewModel, and transport coverage.
