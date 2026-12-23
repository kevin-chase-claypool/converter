---
id: WSW-20261222-020
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - v2/src/ConverterV2.Sender.Core/GrblHalTelnetClient.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs
  - hmi/live-preview.js
  - hmi/plasma-renderer.js
tags:
  - sender
  - grblhal
  - live-preview
  - webgl
  - plasma
  - commissioning
  - p113
  - p116
  - gantry
  - rotating-bed
related:
  - WSW-20261221-022
  - WSW-20261221-019
  - WSW-20261222-015
  - RPSW-20261222-002
---

# Animate bed and gantries during Home & Register and Park

## Summary

The live plasma preview now continues receiving controller positions while
P113 or P116 is running. The bed layer rotates from live full/work A and the
translucent full X/Y gantry cross tracks live work X/Y even though the latest
job is already `Completed`. The preview caption changes to
`LIVE COMMISSIONING · bed + gantry position`, and the commissioning gantry uses
a cyan palette without plasma sparks or engaged glow.

## Reason

The operator asked whether the bed turns during Home & Registration and said
the view would also be valuable for showing where the gantries are. A live
P113 observation exposed two gaps:

- Sender held the Telnet reader gate while waiting for the long `G65` response,
  so no `?` status queries arrived during the macro. Positions froze at the
  starting park until completion.
- HMI live-preview treated only active job states as motion-active, hid the
  gantry marker for a Completed latest job, and required WCO before enabling
  bed rotation.

## Implementation

- `GrblHalTelnetClient.SendCommandLineWithoutAcknowledgementAsync` writes the
  long commissioning line and releases the line/read gate immediately.
- Commissioning switches to exclusive foreground status polling until the
  exact terminal message and two fresh Idle reports arrive. Background poll
  ticks stay out of the reader; `[MSG:]`, `ok`, and protocol errors are seen by
  the foreground poll.
- `GrblHalControllerTransport` latches latest MPos and WCO independently across
  partial grblHAL reports and derives current work position from them. Before a
  commissioning action it makes a best-effort read-only `$#` query to seed the
  current G54 X/Y/A offset. Failure of that optional query never blocks motion.
- HMI `live-preview.js` recognizes exact P113/P116 `activeOperation`, keeps
  the WebGL/SVG gantry visible as motion-active with the latest Completed job,
  maps work X/Y when covered by the latest preview, and falls back to full
  machine A for bed rotation when WCO is momentarily unavailable.
- `plasma-renderer.js` adds a cyan commissioning palette. Both HMI styles add
  the matching fallback marker colour. Cache assets advance to
  `20261222-livecommission`.

## Verification

- New transport test holds a fake P113 response open for 1.5 seconds and feeds
  changing MPos plus alternating WCO reports. It asserts live Run/A/WCO/work
  position while the task is still incomplete, then asserts P113-only evidence.
- New parser coverage extracts the G54 offset from `$#` output. HMI helper tests
  prove P113 activation with a Completed job, optional WCO work mapping,
  machine-A fallback, and the full-gantry commissioning palette selector.
- Release build completed with zero warnings and zero errors. The Release suite
  passed **512/512**. Node syntax/smoke and desktop smoke passed; HMI Python
  passed **75/75**.
- Sender `a1951488-dirty-20261223000928` (PID `331678`) and HMI
  `a1951488-dirty-20261223000955` are active. The served desktop HTML references
  `live-preview.js?v=20261222-livecommission`; Sender reports connected fresh
  Idle with no active job or operation, non-null latched `workCoordinateOffset`
  and derived `workPosition`, and cleared commissioning evidence after restart.
- No autonomous commissioning motion was triggered for testing. Final live
  bed/gantry movement remains an operator-supervised check on the next P113 or
  P116 run.

## Struggles and rejected approaches

- Sending extra `?` bytes while another method owned the reader was rejected;
  concurrent readers would race over the Telnet stream. The foreground poller
  remains the single reader during the long command.
- Mapping raw machine X/Y directly onto the job preview was rejected because
  the preview is in G54 work coordinates. Sender instead latches/derives WCO;
  A alone can safely fall back to machine coordinates for physical bed angle.
- Enabling plasma glow/sparks during commissioning was rejected. P113's pen is
  commanded clear and P116 is a clear/retract operation; the cyan cross and
  neutral marker communicate position without claiming tool engagement.

## Risks and follow-up

- If `$#` is unavailable and the controller emits no WCO, the bed still tracks
  machine A, but the X/Y gantry cross cannot be placed accurately in the G54
  preview and remains hidden until a work frame is known.
- The view is display-only. It does not prove termination, clear state,
  registration accuracy, or motion authority.
- A job preview must already exist for the bed layer/SVG; commissioning
  visualization intentionally reuses the latest completed job drawing.

## Files

- `GrblHalTelnetClient.cs`: non-blocking long command write.
- `GrblHalControllerTransport.cs`,
  `GrblHalControllerTransport.Commissioning.cs`, and
  `GrblHalStatusParser.cs`: exclusive live polling, WCO/MPos latching, `$#`
  parsing, and position snapshots.
- `hmi/live-preview.js`, `hmi/plasma-renderer.js`, `hmi/styles.css`, and
  `hmi/desktop/desktop.css`: commissioning motion and palette.
- `hmi/index.html`, `hmi/desktop/index.html`, and HMI proxy/AST tests: versioned
  asset delivery.
- `ControllerCommissioningTests.cs`, `GrblHalProbeTests.cs`, and
  `FakeGrblHalController.cs`: delayed concurrent response and telemetry tests.
- API/interface, HMI, Sender Service, roadmap, and engineering-log documents.
