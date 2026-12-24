# ADR-112: One Device Operator Deck and a read-only embedded monitor

- Status: accepted; Service Actions bullet amended by ADR-113
- Date: 2026-12-22
- Related: ADR-105, ADR-111

## Context

The Converter V2 Device stage showed live machine state in an embedded desktop
HMI while the Windows sidebar repeated Pause/Resume/Stop, feed override,
commissioning, and Start print controls. Operators had to decide which of
several similar control groups was authoritative. Disabled buttons also did
not explain whether the cause was no uploaded job, no active job, missing
authority, or a program without a safe pause boundary.

The approved design keeps the live visualization but removes duplicate action
controls from the embedded pane. Prepare and Preview retain their existing
process and feature sidebars.

## Decision

- The Windows Device stage places one **Operator Deck** first in its action
  sidebar. It owns feed override, a combined Start/Resume primary action,
  Pause, Stop, the state explanation for each control, and a **Next action**
  line.
- `DeviceControllerSettingsViewModel` exposes `PrimaryJobCommand`. It invokes
  the existing Windows Start workflow when no job is active, or the existing
  Sender job-scoped Resume action when Sender reports a resumable held job.
  Pause continues to call `pause-after-stroke`; Stop remains the immediate
  controlled software stop.
- Converter creates the embedded URL with `embed=monitor`. The desktop HMI in
  that presentation hides its sidebar, navigation, Operator Deck, and
  protected-operation cards and renders read-only live state, position,
  preview, progress, current print, camera, and battery. The normal phone and
  `/desktop/` layouts remain full operator consoles.
- Home & Register remains in the top workflow checklist. **Amended by
  ADR-113:** the Device **Service Actions** card now exposes both guarded
  macros, Home & Register and optional Pen Up & Park, through the same shared
  command state.
- CMYK package Print/Resume/pen-change confirmation is not lost with the
  embedded action controls. A separate **Print Packages** card appears in the
  Windows sidebar only when a FIFO package exists, uses the same Sender
  `/print` route and confirmation rules, and exposes manual prompts one channel
  at a time.
- Every disabled deck button has a plain-language reason directly below it.
  The Next action line states the next operator step rather than leaving gray
  buttons to imply an error.

## Consequences

- A user looking at Device sees one place to operate, while the large center
  pane remains available for live observation.
- Phone and desktop HMI behavior remains compatible; embed mode is a
  presentation flag, not a second backend or authorization path.
- Windows Start still requires a current Convert/CMYK workflow with an
  uploaded Ready job. CMYK package starts remain on the work-queue card so
  channel continuation and pen-change gating stay armed.
- Prepare and Preview sidebars are unchanged.

## Verification

- Full Debug and isolated Release .NET suites pass **525/525**, including the
  combined Start/Resume deck, disabled reasons, package card state, and Main
  ViewModel operator availability.
- Phone/desktop Node smoke, syntax, ETA, and WebGL renderer checks pass; HMI
  Python passes **83/83**.
- HMI `c281917d-20261223204621` and rebuilt Windows Host PID `34308` are
  active. Live visual verification confirmed the embedded HMI is monitor-only
  with no action controls, the right sidebar starts with one Operator Deck and
  per-control reasons, duplicate service/queue controls are gone, and the
  dedicated monitor preview has no overlap. Sender was disconnected after a
  later external Pi reboot with a differing runtime network profile, so no
  live job control was sent.

## Files

- `v2/src/ConverterV2.Host/Views/DeviceOperatorDeck.xaml` and code-behind.
- `v2/src/ConverterV2.Host/ViewModels/DeviceControllerSettingsViewModel.cs`.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`,
  `MainWindow.xaml`, and `MainWindow.xaml.cs`.
- `hmi/desktop/desktop.js` and `desktop.css`.
- Corresponding .NET and Node tests.
