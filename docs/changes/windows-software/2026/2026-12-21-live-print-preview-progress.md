---
id: WSW-20261221-019
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/live-preview.js
  - hmi/app.js
  - v2/src/ConverterV2.Sender.Core/GCodePreviewRenderer.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalStatusParser.cs
tags:
  - converter-v2
  - hmi
  - live-preview
  - print-progress
  - machine-position
  - work-coordinate-offset
  - sender
related:
  - WSW-20261221-017
  - WSW-20261221-018
  - docs/integration/SENDER_SUPERVISOR_API.md
---

# Animate completed motion and live position on the HMI job preview

## Summary

The HMI Run page now renders the Sender's preview SVG inline with a bright red
live-position marker and a red trail of completed X/Y motion. Pending paths stay
gold (drawing) or grey (rapid); actual traversed geometry is overlaid red as
the controller reports it.

## Reason

The physical HMI showed only the static gold toolpath and a red bed-center dot.
The operator asked for the red dot to move in real time and for completed
motion to turn red during a print.

## Implementation

- `GCodePreviewRenderer` adds stable classes for rapid/drawing/marker/caption
  elements and embeds the affine transform from G54 work millimetres to SVG
  coordinates without storing or changing the uploaded G-code.
- `GrblHalStatusParser` now also reads optional `WCO` and `WPos` status fields;
  `ControllerProbeSnapshot` carries both through REST/SSE. The HMI prefers
  reported work position and otherwise converts live `MPos - WCO` to G54 work
  coordinates.
- New dependency-free [`hmi/live-preview.js`](../../../../hmi/live-preview.js)
  fetches the same-origin preview SVG, imports it inline, and overlays a
  completed-motion path plus the live pen marker. Position updates patch SVG
  attributes incrementally; no full page or preview rebuild occurs.
- Observation starts only for fresh `Starting`, `Running`, and `Held`
  snapshots. Duplicate samples below 0.03 mm are ignored, terminal states
  freeze the completed trail, a new job/revision clears it, and a bounded
  50,000-point buffer prevents unbounded growth.
- HMI OTA packaging and the fixed static allowlist include `live-preview.js`.

## Verification

- Node syntax checks pass for `app.js` and `live-preview.js`; touch/desktop HMI
  smoke suites pass, including affine mapping and `MPos - WCO` work-position
  conversion.
- .NET Debug build passes with 0 warnings/errors and **489/489** tests pass,
  including WCO/WPos parsing and preview transform metadata.
- Full HMI Python suite passes **64/64** including allowlisted serving of the
  live-preview module.
- Live deployment is held while `plotropolis-1908.gcode` is running.
- Local-only staging dry runs produced:
  - Current HMI restage at `5aef3ee4`:
    `5aef3ee4-dirty-20261222003152`, archive SHA-256
    `c66f4397adbaa1f2b37d7ac8a0fde6c300fca2cc4d91317fc3f499d1bda70852`,
    260,380 bytes; archive includes `live-preview.js`, updated touch/phone and
    desktop UI, theme CSS, `styles.css`, and `server.py`.
  - Linux ARM64 Sender `07fbe842-dirty-20261222000546`, archive SHA-256
    `8601c5f5cef018831130ccd486612058633d49da88d4bdbeffba2460775d6943`,
    45,333,505 bytes, built from `07fbe842`; no upload or restart occurred.

## Struggles and rejected approaches

Reloading the preview image on each position would flicker and cannot modify
the paths inside an `<img>`. Guessing a millimetre-to-pixel scale from the SVG
was rejected because G-code extents are fitted to the view and controller
`MPos` is G53, not the G54 artwork frame. The renderer now publishes its exact
transform and the controller's WCO supplies the frame conversion.

## Risks and follow-up

- The red trail records fresh positions observed while the HMI Run page is
  open. The currently running pre-fix job cannot be retroactively coloured, and
  reloading the HMI mid-job starts observation from that point. New jobs opened
  from their first active snapshot receive the complete trail.
- The Sender still does not expose per-command progress percentage; this trail
  is controller-observed geometric progress rather than a fabricated timer.
- Traversed rapid motion is also overlaid red; pending drawing remains gold and
  pending rapid remains grey.

## Files

- `hmi/live-preview.js`: SVG import, transform mapping, marker movement, and
  bounded completed-trail rendering.
- `hmi/app.js`, `hmi/index.html`, `hmi/styles.css`, `hmi/server.py`: preview
  integration, styling, serving, and update hooks.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`: mapping and serving
  coverage.
- `v2/src/ConverterV2.Sender.Core/GCodePreviewRenderer.cs`: preview transform
  metadata and stable element classes.
- `v2/src/ConverterV2.Sender.Core/GrblHalProbeContracts.cs`,
  `GrblHalStatusParser.cs`, `GrblHalControllerTransport.cs`, and
  `v2/src/ConverterV2.Sender.Service/ControllerProbeMonitor.cs`: WCO/WPos
  propagation.
- `v2/tests/ConverterV2.Tests/GrblHalProbeTests.cs` and
  `SenderMonitorTests.cs`: parser and preview metadata coverage.
