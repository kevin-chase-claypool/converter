---
id: WSW-20261222-026
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/app.js
  - hmi/desktop/desktop.js
  - hmi/operator-controls.js
  - hmi/index.html
  - hmi/desktop/index.html
  - v2/src/ConverterV2.Host/ViewModels/DeviceControllerSettingsViewModel.cs
  - v2/src/ConverterV2.Host/Views/DeviceControllerSettingsPanel.xaml
tags:
  - converter-v2
  - hmi
  - sender
  - pause
  - pen-up
  - operator-controls
  - device-ui
related:
  - ADR-111
  - WSW-20261222-025
---

# Use one Pause button for the safe pen-up pause

## Summary

Phone, desktop, and Converter Device operator surfaces now have one **Pause**
button. It finishes the current stroke, lifts and confirms the pen clear, and
waits before sending the next movement. The extra **After stroke** button is
removed. **Stop** remains the immediate controlled software stop.

## Reason

Two adjacent pause controls made the operator decide between an immediate
feed hold and a pen-up boundary pause. The operator asked for one ordinary
Pause button with the safe behavior. The embedded Converter Device page could
also show the retired control after deployment because its WebView retained
the previous page; this change advances the HMI asset key so a reloaded Host
receives the new scripts.

## Implementation

- Shared HMI policy maps `canPause` to Sender's `canPauseAfterStroke`
  capability. Phone, desktop, and Converter Device buttons stay disabled unless
  a Running job contains the acknowledged M5/P115 clear boundary.
- The single Pause button sends the existing fixed
  `/controller/runtime/pause-after-stroke` request. Sender continues through
  the active stroke, holds at the next confirmed pen-up, and Resume releases
  the same gate. The immediate `hold` route remains available for API
  compatibility but no operator surface renders a second button.
- Removed the Converter Device `PauseAfterStroke` enum/command path. Its
  `Pause` command now calls `PauseActiveJobAfterStrokeAsync`, and both operator
  grids return to three columns: Start/Resume, Pause, Stop.
- Added a single pending/paused button label and included the safe-pause
  capabilities in the phone presentation signature so SSE state changes
  refresh without rebuilding the page.
- Advanced the phone and desktop static asset key from
  `20261222-smartops` to `20261222-singlepause`.

## Verification

- Focused Converter Device view-model tests pass **7/7**; full Debug and
  isolated Release suites pass **522/522**.
- Node syntax, phone smoke, desktop smoke, ETA estimator, and WebGL renderer
  checks pass. Tests assert Pause posts `pause-after-stroke`, no
  `pause-after-stroke` button exists in either HMI, and Pause is disabled when
  Sender reports no safe boundary.
- Full HMI Python suite passes **78/78**, including the new asset-version
  checks.
- One full Debug run hit a transient two-second timeout in the loopback Sender
  process integration test; that test passed in isolation and the complete
  suite then passed **522/522**.
- HMI OTA `0f51ca95-20261223182300` is active as PID `4016` with
  `NRestarts=0`, archive SHA-256
  `6899867f3da264ff300094808c96f2dacf6c8a0851fb1a0b2fdad75946f71a4b`,
  rollback `0a3cb029-20261223180914`. A timed-out 3-second installer curl
  probe was followed by independent service checks and full page/script
  fetches on `20261222-singlepause`: phone and desktop single-Pause checks
  passed, no After stroke control was served, runtime/commissioning policy was
  enabled, and Sender remained Connected/fresh Idle.
- Windows Converter Release rebuilt with zero warnings/errors and launched as
  Host PID `38824` (responding). Visual inspection of Device showed the
  embedded phone/desktop HMI with exactly Start, Pause, and Stop, and the
  right-side Device controls with exactly Pause, Resume, and Stop. No After
  stroke control remained. Controls were disabled because no uploaded or
  active job existed, while macros remained available.

## Struggles and rejected approaches

- Keeping a separate **After stroke** control avoided changing Pause, but the
  operator explicitly rejected the extra button. The single Pause action now
  uses the safer deferred behavior.
- Falling back to immediate feed hold when no P115 boundary exists would make
  one button behave differently with no warning. Pause instead stays disabled
  in that state, with Stop available for an immediate controlled stop.
- Hiding the extra button without advancing the asset key would leave an
  already-running embedded WebView on the previous script.

## Risks and follow-up

- Pause is intentionally unavailable for a job without an acknowledged M5/P115
  clear boundary. This does not affect the converter's normal generated jobs,
  but an arbitrary uploaded G-code program can lack one.
- Start still requires a sliced/uploaded job whose Sender state is uploadable,
  and Pause/Stop only apply while a job is active. An Idle machine showing a
  completed historical job correctly disables those controls.
- No live motion, pause boundary, or resume action was induced during
  verification. A physical paused-job/resume exercise remains for the next
  supervised print.

## Files

- `hmi/operator-controls.js`, `hmi/app.js`, `hmi/desktop/desktop.js`: single
  Pause action and safe-capability eligibility.
- `hmi/styles.css`, `hmi/desktop/desktop.css`: three-button operator layouts.
- `hmi/index.html`, `hmi/desktop/index.html`: `singlepause` asset key.
- `v2/src/ConverterV2.Host/ViewModels/DeviceControllerSettingsViewModel.cs`,
  `MainWindow.xaml.cs`, and `Views/DeviceControllerSettingsPanel.xaml`: one
  Pause command mapped to the Sender boundary route.
- `hmi/tests/smoke.cjs`, `hmi/tests/desktop_smoke.cjs`,
  `hmi/tests/test_monitor_proxy.py`, and
  `v2/tests/ConverterV2.Tests/DeviceControllerSettingsViewModelTests.cs`.
- `docs/decisions/ADR-111-manual-pen-change-and-boundary-pause.md` and current
  HMI/Converter/API documentation.
