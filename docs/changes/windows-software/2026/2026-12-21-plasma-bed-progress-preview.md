---
id: WSW-20261221-022
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/live-preview.js
  - hmi/styles.css
  - hmi/desktop/desktop.css
  - v2/src/ConverterV2.Sender.Core/GCodePreviewRenderer.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
tags:
  - converter-v2
  - hmi
  - live-preview
  - plasma
  - rotating-bed
  - print-progress
  - a-axis
  - sender
related:
  - WSW-20261221-019
  - WSW-20261221-020
  - WSW-20261221-021
  - docs/integration/SENDER_SUPERVISOR_API.md
---

# Render a rotating-bed plasma-style live print preview

## Summary

The live preview is now a G-code-derived plasma view rather than a gold pen-move
map. Pending drawing geometry is graphite grey; executed drawing geometry turns
white with a soft plasma glow. A white-hot head with animated sparks follows
the live Sender work position, and the bed/artwork layer rotates from live
G54 A-axis motor degrees.

## Reason

The prior X/Y path showed gold/rapid moves and a red progress trail, did not
rotate with the bed, and did not show old versus newly completed artwork in the
requested two-tone style. The operator asked for the actual G-code-formed image
to look like a fine plasma cutter completing white strokes over dark-grey
pending strokes while the bed turns.

## Implementation

- `GCodePreviewRenderer` now parses X/Y/A motion, converts each machine point
  into the rotating bed frame with `bedAngle = A / 12.03324°`, and fits the
  preview to bed-local drawing geometry. Rapid moves become nearly invisible
  background traces; drawing moves form the dark-graphite target image.
- Drawing segments are emitted both as the full graphite path and as at most
  100 command-order `completed-band` paths. Stable plasma classes, a glow
  treatment, a radial white-blue head, animated spark circles, and bed-center
  metadata are included in the preview SVG. The expensive full-SVG Gaussian
  blur filter was removed; only the small spark circles carry a tiny
  drop-shadow.
- `GrblHalControllerTransport` exposes active-job command progress, completed
  command count, and total command count through `ControllerProbeSnapshot`.
  SSE fingerprinting includes progress and controller WCO/WPos so the HMI
  receives approximately one-percent reveal updates without writing progress
  into immutable job manifests.
- `hmi/live-preview.js` rotates `.bed-layer` around the published bed center
  using live work A, reveals completed bands up to reported progress, and maps
  the stationary plasma head from live G54 X/Y. On `Completed`, all bands are
  revealed and the head freezes/hides; a new job/revision resets the view. Bed
  and head motion use `will-change: transform` plus 520ms CSS transform
  transitions, interpolating between roughly 2 Hz samples without JavaScript
  animation frames or continuous SVG attribute writes.
- Touch and desktop HMI update their displayed job progress from the probe when
  the persistent manifest still has `progressPercent: null`. The prior red
  trail implementation remains only as a fallback for an older Sender preview
  schema.
- Integer progress does not change touch/desktop structural snapshot
  signatures. Metric text, fill width/ARIA value, progress notes, and plasma
  bands patch in place, avoiding full page/SVG remounts during a job.

## Verification

- `.NET` Debug build passes with 0 warnings/errors and **490/490** tests pass.
  Coverage includes WCO/WPos, A-dependent bed-local preview output, XML-valid
  plasma classes/bands, and transport progress advancing during a delayed
  stream then reaching 100/8-of-8 at completion.
- Touch/desktop HMI syntax and smoke tests pass with progress normalization and
  live-preview mapping coverage.
- Performance pass removes full-SVG blur rasterization, moves motion to
  compositor transform transitions, and eliminates percentage-driven full-page
  rerenders in the real browser paths.
- This update is staged with both Sender and HMI; the active print and Pi
  remain untouched until the operator apply signal.
- Current local dry-run OTA artifacts at `097e7618`:
  - Sender `097e7618-dirty-20261222004726`, SHA-256
    `89bd21e482f32a56662f9b4d905c4c70e5aeb7333ec1e05716e07af54f6697b3`,
    45,338,892 bytes.
  - HMI `097e7618-dirty-20261222004744`, SHA-256
    `690f315586927f0b444daf00f6596d66c843ba0010c0ba436e2d154eb5a73024`,
    262,976 bytes.

## Struggles and rejected approaches

Rotating the old raw X/Y path around the bed center was rejected because XY
commands are machine/gantry coordinates; that would show the wrong image.
Spinning only for decoration and using sparse 500ms position samples for the
white reveal was rejected because it produces dotted progress and inaccurate
arcs. The Sender now converts with A into bed-local coordinates and exposes
lockstep command progress for the reveal.

## Risks and follow-up

- Completion bands follow acknowledged G-code commands, while the head follows
  actual controller position. Grbl planner buffering can put the white band a
  few short commands ahead of the physical hot point; the point remains the
  live physical indicator.
- Compensation corrections are applied in machine XY after the nominal bed
  rotation. Inverse nominal rotation therefore leaves sub-millimetre
  compensation displacement in the visual bed frame.
- The current pre-update print has no progress cursor or A-aware bed geometry
  and cannot be retroactively animated. New jobs opened on the Run/Overview
  page receive the full plasma progression.
- This is a visual simulation, not evidence of plasma hardware or print
  quality.

## Files

- `v2/src/ConverterV2.Sender.Core/GCodePreviewRenderer.cs`: A-aware bed-local
  geometry, graphite/white bands, plasma head/filter metadata.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs`,
  `GrblHalProbeContracts.cs`, and
  `v2/src/ConverterV2.Sender.Service/Program.cs`: live command progress and SSE
  fingerprint fields.
- `hmi/live-preview.js`: bed rotation, progress reveal, live head, and old
  schema fallback.
- `hmi/app.js` and `hmi/desktop/desktop.js`: probe progress normalization.
- `hmi/styles.css` and `hmi/desktop/desktop.css`: graphite/white plasma visual
  treatment and spark animation.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`,
  `v2/tests/ConverterV2.Tests/GrblHalControllerTransportTests.cs`, and
  `SenderMonitorTests.cs`: mapping, progress, and renderer coverage.
