---
id: WSW-20261222-015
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
  - hmi/live-preview.js
  - hmi/plasma-renderer.js
  - hmi/styles.css
  - hmi/desktop/desktop.css
tags:
  - sender
  - telemetry
  - plasma
  - m3
  - m5
  - p115
  - webgl
  - hmi
related:
  - WSW-20261222-011
  - WSW-20261222-012
---

# Drive live plasma glow from acknowledged M3/M5 tool state

## Summary

The Sender now publishes optional `activeJobToolState` telemetry derived from
the G-code commands it already streams and acknowledges. The live plasma HMI
brightens only after pen-down toolhead acknowledgement, keeps clearing
illuminated until clear completes, and then quiets the glow/sparks during
travel while retaining the translucent full-gantry XY axes and moving pen
position.

The desktop Overview also uses acknowledged command progress and tool phase to
produce a measured ETA: converter estimate minus elapsed time is blended with
remaining commands divided by observed acknowledgement rate.

The same display telemetry now carries stream phase, latest acknowledged
command index/kind, phase start, rolling acknowledgement rate, and command
latency. Preview progress bands publish their source command range so the HMI
can reveal geometry by accepted command rather than coarse percentage alone.

## Reason

Periodic grblHAL status reports position and controller state but no `M3`/`M5`
history. The Sender already observes each accepted job line and exact
`G65 P115` acknowledgement, but kept that information inside completion/safety
logic. Consequently, the plasma glow stayed active during travel and could not
show the actual pen cycle.

## Implementation

- Added `ControllerToolState`: `Unknown`, `Clear`, `Engaging`, `Engaged`, and
  `Clearing`, plus nullable `ControllerProbeSnapshot.ActiveJobToolState`.
- `GrblHalControllerTransport.StreamJobAsync` updates the published probe
  state after each acknowledged line. Accepted `M3` is `Engaging`; accepted
  `M5` is `Clearing`; exact P115 completion moves to `Engaged` for the down
  handshake or `Clear` for Q0 / a Q1 clear command. Completion, cancellation,
  reconnect cleanup, and stop remove/reset the displayed state.
- Monitor probe fingerprints include tool state, so the existing SSE channel
  emits transitions without a new endpoint or connection.
- WebGL rendering separates head/cross visibility from glow intensity. The
  full XY axes remain during clear/engaging travel; only glow and sparks are
  gated. The SVG/CSS fallback uses a quiet `pen-clear` head class. Missing
  state from an older Sender retains the previous continuous-glow fallback.
- The always-visible center marker and matching translucent axis tint encode
  tool state: neutral gray `Unknown`, cool blue `Clear`, amber `Engaging`,
  white-hot `Engaged`, and orange `Clearing`. A clear/inactive frame draws the
  two axes plus only the colored center marker; Engaged/Clearing draws the
  full glow/spark set. The SVG fallback carries a `currentColor` center dot and
  matching state selectors.
- Added `eta-estimator.js`. Desktop Remaining/Projected finish blend the
  calibrated remaining duration with measured throughput after 100 accepted
  commands and 60 seconds; Engaged/Clearing increases confidence slightly,
  Clear/Engaging lowers it, Held bypasses wall-time throughput, and absent
  command counters preserve the original calibrated calculation.
- Added `ControllerJobStreamPhase` and `ControllerJobCommandKind` probe fields,
  1-based acknowledged command index, phase timestamp, rolling ten-second
  commands/s, and EWMA acknowledgement latency. Start, first acknowledgement,
  Hold/Run, draining, completion, stop, and fault transitions update the
  display phase; probe fingerprints preserve SSE emission.
- `GCodePreviewRenderer` now counts streamed non-blank command ordinals and
  annotates each completed band with `data-command-start/end`. The HMI reveals
  a band only when `activeJobCompletedCommands` reaches its final source
  command, retaining percentage fallback for older previews. Desktop Overview
  displays a compact execution-telemetry line.
- State is display-only, derived from commands already sent through the single
  controller transport. It adds no parser, planner, controller connection,
  acknowledgement, safety evidence, or motion authority.

## Verification

- New real-transport fake-controller test requires observed transitions
  `Engaging -> Engaged -> Clearing -> Clear`, then null after completion; the
  fake delays the handshake/draw acknowledgements long enough for probe
  observation.
- C# Debug build completed with zero warnings/errors. The full run passed 503
  tests including the new state test; two pre-existing loopback process tests
  timed out under load and both passed in a focused rerun (expected total 505).
- JavaScript syntax, WebGL renderer contract, HMI smoke, and desktop smoke
  tests pass. Renderer contract now verifies that clear/inactive glow still
  draws only the XY axes and hidden heads draw nothing.
- New ETA estimator tests cover calibrated fallback, 10,000 acknowledged
  commands, engaged versus clear confidence, Held behavior, and completed jobs.
- Renderer tests assert inactive clear still uploads one state-colored center
  point, hidden heads draw neither axes nor marker, and all five tool-state
  marker palettes differ.
- Transport tests now assert Streaming/Tool/index/rate/latency while the
  handshake is engaged and Completed phase/index after completion. Preview
  tests assert command-range attributes; HMI/ETA tests cover fallback and
  phase-sensitive estimates.

## Struggles and rejected approaches

- Inferring M3/M5 from elapsed time or progress percentage was rejected; it
  would be wrong at dwell, pause, hold, or shared-toolhead handshakes.
- Reading tool output from the periodic status report was rejected because the
  current grblHAL report format does not carry it.
- Hiding the entire marker during clear/travel was rejected; the XY cross and
  position must remain visible for spatial orientation.
- Enabling new controller polling during the active print was rejected. The
  state comes from acknowledgements the existing stream already receives.

## Risks and follow-up

- `Engaging` and `Clearing` are command/handshake states, not force-sensor
  measurements. A failed/timed-out handshake leaves display non-engaged and
  existing job fault/evidence handling remains authoritative.
- Deployment occurred only after the Plasma job reached `Completed` at
  15:15:49 and the controller was Idle. Sender OTA
  `9fa5bf8e-dirty-20261222215018` replaced PID `311654` with PID `325312`;
  `/api/v1/monitor` exposed the new tool/stream/command/rate fields. HMI OTA
  `9fa5bf8e-dirty-20261222215121` then served versioned renderer/ETA/preview
  assets containing the new palettes and command-indexed thresholds.
- A completed-job restart intentionally clears active telemetry. Repeated
  M3/P115/M5 travel cycles and real-time ETA/glow transitions still need
  observation during the next supervised plot.
- A future controller status field carrying physical tool output could refine
  this command-derived display state but would remain separate from motion
  safety authority.

## Files

- `v2/src/ConverterV2.Sender.Core/GrblHalProbeContracts.cs`,
  `GrblHalControllerTransport.cs`, and
  `v2/src/ConverterV2.Sender.Service/Program.cs`: state contract, transitions,
  probe publication, and SSE fingerprint.
- `v2/tests/ConverterV2.Tests/GrblHalControllerTransportTests.cs`: end-to-end
  fake-controller state progression.
- `hmi/live-preview.js`, `hmi/plasma-renderer.js`, `hmi/styles.css`, and
  `hmi/desktop/desktop.css`: tool-state-driven glow/cross rendering and
  old-telemetry fallback.
- `hmi/eta-estimator.js`, `hmi/desktop/desktop.js`, and
  `hmi/desktop/index.html`: measured/blended Remaining and Projected finish.
- `GCodePreviewRenderer.cs`: command-indexed completed bands.
- `hmi/tests/plasma-renderer.cjs`, `hmi/tests/smoke.cjs`,
  `hmi/tests/test_monitor_proxy.py`, `hmi/README.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, and
  `docs/project/ENGINEERING_LOG.md`: contracts, tests, and current behavior.
