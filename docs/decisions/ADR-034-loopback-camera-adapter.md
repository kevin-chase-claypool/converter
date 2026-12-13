# ADR-034: Isolate the ESP32 camera behind a loopback Pi adapter

- Status: accepted
- Date: 2026-12-13
- Related: ADR-024, ADR-030, ADR-032

## Context

The stationary west-side ESP32-P4 camera will expose HTTP status/still endpoints
on port `80` and an MJPEG stream on port `81` on the isolated machine Ethernet
network. Publishing those ports directly to browsers would couple UI behavior to
device API details, expose an additional network device, and make stream
failures part of the HMI process.

The Raspberry Pi already has separate loopback services for settings and sender
monitoring, with the HMI web process owning narrow same-origin browser routes.
The camera is optional today because the switch and ESP32 have not been
installed.

## Decision

- Run camera adaptation in `xytheta-camera.service`, a separate unprivileged
  Python process bound only to `127.0.0.1:8768`.
- Keep `/etc/converter-v2/camera.env` root-controlled and default
  `CAMERA_ENABLED=false`.
- Expose only `/healthz`, `/api/v1/status`, `/api/v1/still`, and
  `/api/v1/stream` from that process.
- Let the HMI server proxy exactly `/api/camera/status`, `/api/camera/still`,
  and `/api/camera/stream`; browsers never receive or choose an ESP32 URL.
- Reuse the existing Tailscale Serve HMI origin instead of adding camera-specific
  Serve ports or exposing the ESP32 directly.
- Bound status/still sizes and simultaneous MJPEG clients. Relay stream bytes
  without buffering whole frames.
- Keep camera state and failure independent from `Sender.Service`, controller
  state, registration, job gates, and all motion authority.
- OTA the service, unit, default configuration, both UI surfaces, tests, and
  health gates together while preserving an existing `camera.env`.

Python standard library is selected for this adapter because the Pi currently
has limited storage and the service needs HTTP streaming and bounds, not the
converter's .NET planner types. `ConverterV2.Camera.Abstractions` remains the
typed contract/reference and can support a future native client if measured
requirements justify it.

## Consequences

- The UI can honestly render `Disabled`, `Unreachable`, `Ready`, `Streaming`,
  `Capturing`, `Stale`, and `Fault`.
- Camera installation does not require a new remote-access surface.
- Camera failure cannot block or alter sender/motion processing.
- The Pi maintains one additional loopback process and must be rechecked for CPU,
  memory, and stream-relay load after the real camera is installed.
- Full-resolution still metadata remains limited to information exposed by the
  device firmware; exposure timestamp and capture identity require ESP32 work.
- No automatic scan, calibration approval, job unlock, or motion occurs from
  camera availability.

## Verification

Fake-device tests cover disabled zero-request behavior, status normalization,
unreachable/error reporting, bounded stills, MJPEG relay, loopback enforcement,
and fixed HMI routes. Touch and desktop smoke tests cover disabled, ready, and
unreachable rendering and ensure browser image sources remain same-origin.

Physical PoE, Ethernet, firmware metadata, MJPEG latency, Pi load, camera
field-of-view, and Tailscale throughput remain open acceptance evidence.
