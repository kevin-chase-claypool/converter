# ADR-024: Use a stationary west-side ESP32-P4 camera

- Status: accepted
- Date: 2026-12-12
- Supersedes: moving CoreZB camera-gantry baseline

## Context

The selected installation is a stationary camera mounted on an inverted-L arm
on the west side of the plotter. Its field of view is over the left radial half
of the rotating bed. The camera does not move with the pen gantry or a separate
camera XY carriage.

The selected Waveshare ESP32-P4-ETH family provides:

- 100 Mbps Ethernet;
- optional PoE module;
- 32 MB PSRAM and 32 MB flash on the published board variant;
- two-lane MIPI-CSI with OV5647-class camera support;
- hardware JPEG/H.264 support;
- an official simple-video-server example with HTTP control/UI on port 80 and
  MJPEG stream on port 81.

The existing design documents grew around a moving CoreZB camera carriage.
Keeping that motion assumption would add unnecessary axis, jog, pose, safety,
and firmware requirements for the selected stationary installation.

## Decision

Use the stationary west-side camera as the baseline:

- The camera has fixed mounting transforms and no motion authority.
- Bed rotation presents different angular regions of the artwork to the fixed
  camera. Full-bed coverage uses multiple stationary bed angles with overlap.
- Capture metadata associates each image with the commanded bed angle, the
  freshest controller observation, and Pi receive/monotonic timestamps.
- The camera is a separate network device, not part of grblHAL or
  `Sender.Service`.
- The planned isolated address is `10.10.10.20/24`; HTTP control/UI uses port
  80 and the official MJPEG stream uses port 81.
- The Pi will own a separate camera adapter/proxy and will be the only consumer
  exposed to the HMI and Windows analysis.
- The Pi camera proxy must support a low-latency MJPEG preview stream for
  laptop/HMI live viewing, similar in operation to a Mainsail camera card.
- Remote live view uses an authenticated Tailscale Serve path to a
  loopback-only Pi proxy. The ESP32 camera ports are never exposed directly to
  the Tailnet or public internet.
- Camera preview, still capture, or API availability never grants machine
  motion authority and never unlocks Start Print.
- The moving CoreZB camera gantry is removed from the baseline. Any future
  moving-camera option requires a new decision.

`ConverterV2.Camera.Abstractions` defines the disabled-by-default endpoint,
source information, capture metadata, and status/capture/preview interfaces.
The Pi-side adapter/proxy was added separately by ADR-034 without changing this
camera ownership or motion boundary.

## Network boundary

Isolated machine network:

```text
RP23CNC/grblHAL   10.10.10.2/24
Pi eth0           10.10.10.10/24
ESP32-P4 camera   10.10.10.20/24
Windows optional  10.10.10.100/24
```

Wi-Fi remains the Pi management path. The camera network has no internet
uplink by default. ADR-029 stages the Pi `eth0` profile as
`10.10.10.10/24`, non-autoconnecting, with no gateway, DNS, or default route.

Planned live-view path:

```text
ESP32-P4 port 81 MJPEG
    -> isolated plotter Ethernet
    -> Pi loopback camera proxy
    -> Tailscale Serve (tailnet-only HTTPS)
    -> laptop browser/HMI
```

Tailscale is installed and authenticated on RPI4-HMI. Tailnet-only Serve now
publishes the dual HMI and sender surfaces; the camera-specific proxy route
remains pending.

The Amazon listing includes a PoE module, but its exact PoE class and the chosen
switch port behavior must be verified before energizing. Do not connect a
passive/nonstandard PoE source unless the board documentation explicitly
requires it.

## Consequences

- No CoreZB motor, homing, jog, limit, or pose-acknowledgement work is required
  for the initial camera.
- Scan planning becomes rotary coverage: choose bed angles that bring each
  paper region through the fixed field of view.
- Camera calibration includes fixed intrinsics/extrinsics and paper-plane
  projection. It does not include live camera-carriage coordinates.
- Occlusion and blind regions still exist; the west mounting does not
  automatically see the full bed or center.
- Video/stream failures remain isolated from controller motion.
- Preview and still capture are separate paths. Preview may use a reduced
  resolution/compression profile, while metrology stills preserve full sensor
  resolution and timing metadata.
- The Pi proxy must bound simultaneous clients, apply backpressure, and avoid
  buffering complete MJPEG frames indefinitely.
- The current HMI's Camera ZB and CoreZB jog placeholders are obsolete for this
  baseline and must not be presented as commissioned controls.

## Verification

- `ConverterV2.Camera.Abstractions` builds.
- Default options bind to `10.10.10.20`, control port 80, stream port 81, and
  the official Waveshare API routes.
- Contract tests pass for default endpoints, invalid host/path rejection, and
  still-stream ownership.
- A disabled-by-default loopback camera adapter, fixed HMI proxy routes, fake
  camera tests, and atomic deployment plumbing now exist.
- No physical camera connection, real stream, physical capture, or field-view
  verification exists.

## Follow-up

1. Confirm the delivered board/CSI/PoE revision and standard-compliant switch
   port.
2. Build the Waveshare ESP32-P4-ETH firmware and bring up Ethernet, camera,
   still capture, and MJPEG.
3. Measure fixed mounting height, FOV, focus, lighting, and geometric coverage.
4. Implemented a separate Pi camera adapter/proxy using
   `ConverterV2.Camera.Abstractions`; see ADR-034.
5. Add authenticated Tailscale Serve for the loopback camera proxy and verify
   direct tailnet vs relayed path latency.
6. Update the HMI from legacy CoreZB placeholders to stationary-camera preview,
   capture, stream-health, and bed-angle scan controls.

## Related

- [`STATIONARY_CAMERA_ARCHITECTURE.md`](../../camera-inspection/STATIONARY_CAMERA_ARCHITECTURE.md)
- [`CAMERA_DEVICE_API.md`](../integration/CAMERA_DEVICE_API.md)
- [`ESP32-P4-ETH research`](../research/2026-12-12-esp32-p4-eth-camera-foundation.md)
- [`ADR-023`](ADR-023-read-only-grblhal-probe.md)
- [`ADR-029`](ADR-029-isolated-machine-ethernet-profile.md)
