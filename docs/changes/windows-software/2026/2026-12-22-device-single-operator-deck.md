---
id: WSW-20261222-028
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - v2/src/ConverterV2.Host/Views/DeviceOperatorDeck.xaml
  - v2/src/ConverterV2.Host/Views/DeviceControllerSettingsPanel.xaml
  - v2/src/ConverterV2.Host/Views/DevicePackageActions.xaml
  - v2/src/ConverterV2.Host/ViewModels/DeviceControllerSettingsViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - hmi/desktop/desktop.js
tags:
  - converter-v2
  - device
  - operator-controls
  - usability
  - monitor
  - start
  - pause
  - stop
  - service-actions
  - embedded-hmi
related:
  - ADR-112
  - ADR-111
  - WSW-20261222-026
  - WSW-20261222-027
---

# Replace duplicate Device controls with one Operator Deck

## Summary

The Converter V2 Device stage now has one canonical Operator Deck in the right
sidebar. The large embedded HMI is monitor-only. Start/Resume, Pause, Stop,
feed override, disabled-control reasons, and the next operator action all live
in one card. Home & Register stays in the workflow checklist; optional Pen Up
& Park appears once as a service action.

## Reason

The Device screen contained operator controls inside the embedded desktop HMI,
a duplicate Pause/Resume/Stop deck in the Windows sidebar, a separate Start
print button, and commissioning buttons repeated between the checklist,
embedded HMI, and Windows safety card. Gray controls did not explain whether
the user needed to slice, send, home/register, connect Sender, or start a job.

## Implementation

- Added `DeviceOperatorDeck`, displayed first in the Device action sidebar.
  It contains feed override, a combined Start/Resume button, Pause, Stop,
  one reason under each control, and a **Next action** card.
- `DeviceControllerSettingsViewModel.PrimaryJobCommand` starts through the
  existing Windows Start workflow or resumes through the Sender runtime route
  when Sender reports a held resumable job. Pause posts the safe
  `pause-after-stroke` route; Stop remains immediate.
- Main ViewModel publishes `OperatorStartBlockedReason` and updates the deck
  with plain reasons such as no uploaded job, missing authority, active Sender
  work, required Home & Register evidence, or CMYK work-queue ownership.
- Converter appends `embed=monitor` to the embedded HMI URL. Desktop HMI embed
  mode hides the sidebar/navigation and omits Operator Controls and Protected
  Commissioning from its overview, leaving live status, preview, progress,
  current print, camera, and battery. Normal phone and desktop layouts remain
  full consoles.
- Added a conditional **Print Packages** card to the Windows sidebar for the
  FIFO-head CMYK package. It mirrors Sender's Start/Resume/Retry and manual
  **Confirm Cyan/Magenta/Black pen** action, with confirmation and the same
  Home-&-Register-not-repeated wording. The card disappears when no package is
  queued.
- Removed the separate Windows Start print button and the duplicated Home &
  Register button from Device. Top checklist Home & Register and one optional
  Pen Up & Park service action remain.
- Advanced HMI assets from `20261222-battery` to `20261222-operatordeck`;
  live verification found the legacy Current print card's multi-pane metrics
  overlapped at the narrower embedded width, so monitor mode now shows one
  dedicated Live monitor preview card and the asset key advances to
  `20261222-monitor`.

## Verification

- Full Debug and isolated Release .NET suites pass **525/525**, including new
  combined Start/Resume, disabled-reason, and package-card tests.
- Node syntax, phone smoke, desktop smoke, ETA-estimator, and WebGL renderer
  checks pass; HMI Python passes **83/83**.
- Prepare and Preview sidebars were not changed.
- HMI OTA `c281917d-20261223204621` is active as PID `3255` with
  `NRestarts=0`, archive SHA-256
  `c319e05dad3786177495aca30440ad6e8db1c23877bcec92f47285c151dfee8f`,
  rollback `99f04c16-20261223204316`. First live inspection found the legacy
  multi-pane Current print card overlapped at embedded width; monitor mode was
  changed to a dedicated single Live monitor preview card and the asset key
  advanced to `20261222-monitor`. Repeat visual inspection showed clean
  non-overlapping cards.
- Windows Release rebuilt with zero warnings/errors and launched as Host PID
  `34308`. Visual Device inspection confirmed the embedded pane is monitor-only
  with no sidebar, navigation, Operator Controls, or Protected Commissioning;
  the right side starts with one Operator Deck, a reason beneath Start, Pause,
  and Stop, and a Next action card. Home & Register was removed from Device
  service actions, and the conditional Print Packages card replaces embedded
  queue controls.

## Struggles and rejected approaches

- Keeping the embedded full HMI and only hiding two buttons would leave
  duplicated navigation, commissioning, and future operator controls in place.
  Monitor mode removes the entire action surface from the embedded view.
- Merging Start and Resume into one primary action avoids two mutually
  exclusive buttons while keeping Pause and Stop immediate in the same row.
- Starting arbitrary Sender history from Windows was rejected for this pass:
  Windows Start stays tied to the current planned/uploaded workflow, while the
  phone/desktop full consoles retain their independent Start policy. CMYK
  packages continue to start from the queue card so continuation stays armed.

## Risks and follow-up

- The deck intentionally has no Start action for CMYK package channels.
  Operators use the queued package card so automatic or manual channel
  continuation is armed correctly.
- A Windows restart without a current plan cannot use the deck to start an old
  single Sender job; the phone/desktop full consoles remain available for that
  workflow.
- No live job was started or paused during verification.
- During final verification the Pi rebooted and its runtime machine profile
  came up as `10.10.10.1/24`, `autoconnect=yes`, unlike the repository profile.
  This was not changed by the deployment. The controller Telnet listener reset
  before its banner, so Sender was disconnected and the deck correctly showed
  reasons rather than enabling controls.

## Files

- `v2/src/ConverterV2.Host/Views/DeviceOperatorDeck.xaml` and `.xaml.cs`:
  canonical deck.
- `v2/src/ConverterV2.Host/Views/DevicePackageActions.xaml` and `.xaml.cs`:
  conditional FIFO package action card.
- `v2/src/ConverterV2.Host/Views/DeviceControllerSettingsPanel.xaml`: settings
  only after moving operator controls out.
- `DeviceControllerSettingsViewModel.cs`, `MainViewModel.cs`,
  `MainWindow.xaml`, and `MainWindow.xaml.cs`: combined command, reasons, next
  action, monitor URL, event wiring, and duplicate-control removal.
- `hmi/desktop/desktop.js`, `desktop.css`, `hmi/index.html`,
  `hmi/desktop/index.html`, and tests: embed-monitor presentation and asset
  key.
- `docs/decisions/ADR-112-single-device-operator-deck.md`: design decision.
