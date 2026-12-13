---
id: WSW-20261212-006
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: verified
components:
  - converter-v2
  - camera-abstractions
  - test-support
  - esp32-p4-eth
  - camera-inspection
tags:
  - camera
  - esp32-p4
  - esp32-p4-eth
  - stationary-camera
  - west-side
  - mipi-csi
  - ethernet
  - poe
  - http
  - mjpeg
  - camera-abstractions
  - loopback-test-support
related:
  - WSW-20261212-005
  - ADR-023
  - ADR-024
---

# Establish the stationary ESP32-P4 camera foundation

## Summary

Replaced the moving CoreZB camera-carriage baseline with a stationary
west-side ESP32-P4-ETH camera over the left radial half of the rotating bed.

Added a separate, disabled-by-default Pi-side camera contract and extracted the
shared loopback TCP test server used by the grblHAL fake. No camera pipeline,
firmware, or motion authority is implemented.

The contract now requires a Mainsail-like live-view path through a loopback Pi
MJPEG proxy and authenticated Tailscale Serve rather than exposing camera ports
directly.

## Reason

The selected physical installation does not move the camera. Keeping the old
CoreZB motion assumptions would introduce unnecessary camera gantry, homing,
jog, pose, and safety complexity.

The camera also must not become part of the grblHAL probe or sender transport.
It is an independent HTTP device that needs its own status, still, and preview
contract so video failure cannot affect machine-control ownership.

## Implementation

- Added `ConverterV2.Camera.Abstractions`.
- Added `Esp32P4CameraOptions`, disabled by default, with planned
  `10.10.10.20`, control port 80, stream port 81, and official Waveshare API
  paths.
- Added camera connection-state, source, resolution, image-format, device
  snapshot, still metadata, still ownership, and status/still/preview
  interfaces.
- Ensured the camera interface has no path to `IControllerTransport`,
  job start, jog, macro, or hardware authority.
- Added camera contract tests for default URLs, invalid host/path inputs, and
  stream disposal.
- Extracted `LoopbackTcpServer` from `FakeGrblHalController`; protocol fakes now
  supply only request handling while the base owns listener lifecycle,
  counters, cancellation, waits, and shutdown.
- Recorded the stationary camera decision in ADR-024 and added a focused
  current-state architecture document.
- Recorded live preview as a first-class requirement: ESP32 MJPEG port 81 to a
  bounded Pi loopback proxy to the local HMI or authenticated Tailscale Serve.
- At foundation time the Pi had no Tailscale installation. It was installed and
  authenticated later in `RPSW-20261212-003`; remote live view still depends on
  the planned Pi camera proxy and an explicit Serve route.
- Marked older moving-CoreZB sections as historical or optional and documented
  that the current Camera ZB HMI placeholders are obsolete.

## Verification

- Locked restore and Release build passed.
- Build: zero warnings and zero errors.
- xUnit v3/MTP passed `37/37`.
- New contract tests verify:
  - default control `http://10.10.10.20/...`;
  - default stream `http://10.10.10.20:81/stream`;
  - source query on JPEG capture;
  - host paths and relative API paths are rejected;
  - `CameraStill` owns and disposes its content stream.
- Existing grblHAL probe and reusable fake-controller tests still pass after the
  loopback server extraction.
- Documentation index validation covers all generated change indexes.

## Struggles and rejected approaches

- Selecting only the Amazon listing could not prove the delivered board SKU or
  PoE class. Official Waveshare documentation identifies the family and
  capabilities, while receipt/board inspection remains required.
- Adding camera polling to `ControllerProbeMonitor` was rejected because the
  camera is not a controller and must not share connection or authority state.
- Hosting MJPEG within `Sender.Service` was rejected; camera/stream failure must
  remain isolated from sender/motion service behavior.
- Exposing ESP32 ports 80/81 directly to the LAN or Tailnet was rejected. Only
  the Pi proxy should be remotely reachable, and only through authenticated
  tailnet access.
- A second fake-controller listener implementation for camera HTTP tests was
  rejected. The shared loopback base now owns that concern.
- Keeping CoreZB motion in the baseline was rejected for the stationary mount.

## Risks and follow-up

- Exact Waveshare SKU, camera module/CSI cable, PoE standard/class, and the
  selected switch port require physical verification.
- The west-side field of view does not prove full-bed coverage. FOV, focus,
  lighting, occlusion, and multi-angle overlap must be measured.
- Official video-server routes are a starting firmware contract, not calibrated
  measurement evidence.
- Camera firmware, Pi HTTP client, proxy, capture coordinator, and HMI preview
  remain unimplemented.
- Tailscale is now installed and authenticated, but ShieldsUp is enabled and no
  Serve route exists. Laptop preview still depends on the camera proxy and an
  explicit ACL-reviewed Serve configuration.
- MJPEG preview bandwidth, latency, Pi load, reconnect behavior, and
  direct-versus-DERP Tailscale paths remain to be measured.
- The current HMI still shows disabled Camera ZB/CoreZB placeholders and has not
  been redeployed for this decision.
- No Pi service or network configuration changed in this foundation milestone.

## Files

- `v2/src/ConverterV2.Camera.Abstractions/Esp32P4CameraOptions.cs`: endpoint,
  port, path, timeout, and source configuration.
- `v2/src/ConverterV2.Camera.Abstractions/CameraContracts.cs`: device status,
  source/format, still metadata, stream ownership, and interfaces.
- `v2/src/ConverterV2.Camera.Abstractions/README.md`: camera boundary and
  default endpoint contract.
- `v2/tests/ConverterV2.Tests/CameraDeviceContractTests.cs`: camera contract
  coverage.
- `v2/tests/ConverterV2.TestSupport/LoopbackTcpServer.cs`: shared test-server
  lifecycle.
- `v2/tests/ConverterV2.TestSupport/FakeGrblHalController.cs`: grblHAL fake now
  composed on the shared server.
- `docs/decisions/ADR-024-stationary-west-camera.md`: lasting design decision.
- `camera-inspection/STATIONARY_CAMERA_ARCHITECTURE.md`: current camera,
  network, scanning, and ownership baseline.
- `docs/integration/CAMERA_DEVICE_API.md`: device and Pi-side contract.
- `docs/research/2026-12-12-esp32-p4-eth-camera-foundation.md`: official
  product/repository evidence.
- `v2/src/ConverterV2.Camera.Abstractions/README.md`: camera contract and live
  stream boundary.
- `camera-inspection/README.md`, `architecture.md`, `hardware-inventory.md`,
  `IMPLEMENTATION_PLAN.md`, `roadmap.md`, and `touchscreen.md`: supersession and
  current-state documentation.
- `hmi/README.md`, `v2/README.md`, `software/README.md`,
  `docs/README.md`, `docs/architecture/CONVERTER_V2_WORKFLOW.md`,
  `docs/project/ROADMAP.md`, `docs/project/ENGINEERING_LOG.md`: integration
  navigation, current state, and evidence.
