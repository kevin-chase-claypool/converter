---
id: WSW-20261221-018
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/app.js
  - hmi/styles.css
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
tags:
  - converter-v2
  - hmi
  - scrollbars
  - scroll-stability
  - machine-status
  - estimated-duration
  - sender
related:
  - WSW-20261221-017
  - docs/integration/SENDER_SUPERVISOR_API.md
---

# Stabilize the touch HMI and upload projected print time

## Summary

The touch HMI no longer exposes document or viewport scrollbars, and machine
position updates update readouts in place instead of rebuilding the current
page. Converter V2 single-G-code uploads now send the Motion Review projected
duration to the Sender so the HMI can show **Estimated** for new jobs.

## Reason

Physical-screen review during the `plotropolis-1908.gcode` print showed
persistent horizontal/vertical scrollbars on the timeout splash and Run page.
The page also moved up and down between pen moves. SSE emits a controller
snapshot whenever position changes; every snapshot rebuilt the HMI DOM and set
`scrollTop=0`. The running job also showed **Estimated: Unavailable** because
both Windows single-G-code upload paths omitted `estimatedDurationSeconds` from
the upload plan even though Motion Review had already calculated it.

## Implementation

- `hmi/styles.css` locks document overflow, constrains the touch shell to the
  viewport, and hides `.view` scrollbar chrome while retaining touch/wheel
  scrolling inside the content region.
- `hmi/app.js` builds a presentation signature from visible machine
  label/kind/operation/health rather than volatile controller positions,
  timestamps, or the transient Run/Idle gaps between job moves. Position and
  controller-state snapshots patch fixed DRO text nodes and
  `[data-machine-position]` / `[data-sender-sequence]` /
  `[data-controller-state]` values in place without replacing the page.
- App bar, main view, and transport each cache their rendered markup and skip
  `innerHTML` reassignment when a real state rerender produces the same
  region. Unchanged regions therefore do not reflow during live updates.
- Full rerenders for real state changes preserve `root.scrollTop`; only
  navigation resets the new page to the top.
- `MainViewModel` retains the projected duration it already calculates in
  `SetPlaybackProgram` as positive whole seconds. Both **Send to printer** and
  **Send and print** pass it through `SenderJobUploadPlan.FromFileAsync`, which
  emits `X-Estimated-Duration-Seconds`.

## Verification

- JavaScript syntax and touch/desktop HMI smoke suites pass. Regression tests
  prove position-only snapshots preserve scroll and page DOM while updating the
  DRO, controller Run/Idle gaps during an active operation preserve both,
  state/progress changes preserve scroll, and navigation resets it.
- The full HMI Python suite passes **63/63**; monitor-proxy tests assert the
  locked document overflow and hidden scrollbar contract.
- .NET Debug build passes with 0 warnings/errors and **488/488** tests pass,
  including projected duration upload metadata and clear-on-reset behavior.
- Live deployment is intentionally held while `plotropolis-1908.gcode` is
  running. The currently stored job was uploaded before this fix and remains
  `estimatedDurationSeconds: null`.

## Struggles and rejected approaches

Saving and restoring `scrollTop` around every full rerender was rejected as the
only fix because it still replaced the DOM and could invalidate touch state on
every pen move. Hiding the viewport scrollbars alone was also insufficient
because it did not address the repeated `scrollTop=0` reset.

## Risks and follow-up

- The projected value is display metadata from the calibrated Motion Review
  estimator, not live remaining time. The Sender still does not report job
  progress percentage.
- This fix covers the single-G-code path used by the current pen print. CMYK
  package program durations remain a separate follow-up.

## Files

- `hmi/app.js`: position-aware presentation signature, in-place readout patch,
  and scroll-preserving render behavior.
- `hmi/styles.css`: locked document overflow and hidden internal scrollbar
  chrome.
- `hmi/tests/smoke.cjs` and `hmi/tests/test_monitor_proxy.py`: scroll stability
  and overflow regression coverage.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`: projected upload
  duration property.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: pass duration into both single
  G-code upload plans.
- `v2/tests/ConverterV2.Tests/ProgramTimeEstimatorTests.cs`: duration retention
  and reset coverage.
