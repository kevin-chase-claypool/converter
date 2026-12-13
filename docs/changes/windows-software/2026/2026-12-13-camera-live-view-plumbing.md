---
id: WSW-20261213-007
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi
  - camera
  - esp32-p4
  - ota
  - tailscale
tags:
  - camera
  - mjpeg
  - loopback-proxy
  - live-view
  - disabled-by-default
  - fake-camera
  - rpi4
related:
  - ADR-024
  - ADR-034
  - WSW-20261212-009
  - RPSW-20261212-008
  - hmi/README.md
  - docs/integration/CAMERA_DEVICE_API.md
---

# Add the isolated camera live-view plumbing

## Summary

Added the camera path needed for a Mainsail-like view without exposing the
ESP32-P4 directly: a separate loopback Pi adapter, fixed same-origin HMI routes,
touch/desktop camera states, bounded still and MJPEG relaying, fake-device tests,
and atomic OTA rollback. The installed default is `Disabled`; no physical camera
request is made until the switch, ESP32, and network path are verified.

## Reason

The selected camera lives on the isolated `10.10.10.0/24` machine network. The
local HMI and remote Tailscale browser need preview and still access without
becoming another controller, exposing ESP32 ports, or coupling video failure to
sender/motion service availability.

The switch and camera are future installation steps, so the software needed a
complete fake-device path and a safe default that could be deployed now.

## Implementation

- Added `hmi/pi/xytheta-camera-service.py`, bound only to `127.0.0.1:8768`.
  It normalizes camera status, bounds still responses, relays MJPEG without
  buffering a complete stream, caps concurrent viewers, and exposes no motion,
  macro, registration, sender, or config-write route.
- Added `/etc/converter-v2/camera.env` defaults with
  `CAMERA_ENABLED=false`, `10.10.10.20:80` control, port `81` stream, a 5-second
  timeout, 10-second stale threshold, 8 MiB still bound, and two stream clients.
- Added fixed HMI routes `/api/camera/status`, `/api/camera/still`, and
  `/api/camera/stream`. The server requires a loopback camera-service URL and
  cannot proxy arbitrary browser-supplied URLs.
- Reused the existing Tailscale Serve HMI origin. No ESP32, camera port, or new
  Serve listener is exposed.
- Replaced both camera placeholders with disabled, checking, unreachable,
  stale, fault, ready, capturing, and streaming states. Preview and stills stay
  separate; overlay remains unavailable until calibration exists.
- Extended OTA to package and health-gate the camera unit/service while
  preserving an existing `camera.env`. Rollback restores the prior unit and
  removes newly created camera state if activation fails.
- Documented the camera's lack of motion authority and its complete separation
  from sender/controller state.

## Verification

- HMI Python: `37/37` tests pass.
- Touch smoke: disabled, ready, and unreachable states render correctly; ready
  preview uses `/api/camera/stream`, not the ESP32 address.
- Desktop smoke: disabled state and camera device panel render correctly.
- HMI proxy tests cover status, still metadata, MJPEG forwarding, fixed-route
  denial, and non-loopback camera URL rejection.
- Camera adapter tests cover zero upstream requests while disabled, normalized
  status, unreachable device, bounded/oversized still, MJPEG relay, loopback
  bind enforcement, and OTA configuration preservation.
- OTA dry run passed; live deployment installed release
  `3b7b1127-dirty-20261213143746` with rollback
  `3b7b1127-dirty-20261213142949`.
- Archive SHA-256:
  `f28645a7abc6a6156c54aeda3a4bab3ce729d9701c0e8dafddebe359d9d9a051`.
- Live Pi checks: `xytheta-camera.service` active/enabled, only
  `127.0.0.1:8768` listening, root-owned `0640` camera config with
  `CAMERA_ENABLED=false`, and both raw and HMI-proxied status reporting
  `Disabled`. HMI status returned in `0.004 s`, confirming the cached status
  path does not wait on device I/O.
- Deployed touch and desktop Chromium pages both rendered `Disabled`, disabled
  still capture, no stream image, and zero browser console errors.
- The release `dirty` suffix comes only from unrelated untracked paths `G-code`,
  `host`, and `ioSender`, which were neither packaged nor modified.

## Struggles and rejected approaches

- Directly pointing browser images at the ESP32 would bypass the isolated HMI
  boundary and expose camera API details to both local and tailnet clients.
- Putting camera polling in `Sender.Service` would make an optional, failure-
  prone video device part of the motion-owner process.
- A self-contained .NET camera release would consume significant Pi storage for
  a transport-only adapter; the standard-library Python service is bounded and
  already fits the existing HMI deployment model.

## Risks and follow-up

- No physical ESP32-P4, PoE negotiation, Ethernet switch, still, MJPEG stream,
  field of view, exposure metadata, Tailscale throughput, or Pi load has been
  tested.
- Enabling before the machine network is ready should show `Unreachable`; it
  must never be converted to fake imagery.
- MJPEG is the initial protocol. H.264/WebRTC requires measured evidence and a
  new decision if latency or bandwidth fails.
- Camera availability must continue to have no influence on Start, registration,
  jog, macro, recovery, or calibration approval.

## Files

- `hmi/pi/xytheta-camera-service.py`: loopback status, still, and MJPEG adapter.
- `hmi/deploy/xytheta-camera.service`, `hmi/deploy/camera.env`: hardened unit and
  disabled defaults.
- `hmi/server.py`: fixed same-origin camera proxy routes and bounds.
- `hmi/app.js`, touch CSS: responsive camera state, live view, still, reconnect.
- `hmi/desktop/desktop.js`, desktop CSS: wide camera monitoring surface.
- `hmi/deploy/install-hmi-release.sh`, `hmi/tools/deploy-rpi4-hmi.ps1`: atomic
  camera deployment, preserved config, health gate, and rollback.
- `hmi/tests/`: fake camera service, HMI proxy, and touch/desktop state coverage.
- `docs/decisions/ADR-034-loopback-camera-adapter.md`: lasting isolation decision.
- `docs/integration/CAMERA_DEVICE_API.md`, `INTERFACES.md`, `docs/project/ROADMAP.md`:
  current contract, status, and remaining physical work.
