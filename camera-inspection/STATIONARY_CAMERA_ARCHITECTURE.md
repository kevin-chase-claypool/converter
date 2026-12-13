# Stationary West-Side Camera Architecture

**Status:** selected baseline; Pi camera adapter/proxy and UI plumbing are
implemented, while physical ESP32 firmware and installation remain pending.

This document supersedes the moving CoreZB camera-carriage baseline in
[`architecture.md`](architecture.md) and
[`IMPLEMENTATION_PLAN.md`](IMPLEMENTATION_PLAN.md).

## Physical arrangement

- One fixed camera on an inverted-L arm on the west side of the plotter.
- Lens aimed down over the left radial half of the rotating bed.
- No camera XY carriage, camera gantry motors, or camera jog controls.
- Working height, tilt, field of view, focus, and apparent pixel pitch are TBD
  until the physical mount is measured.
- Camera-to-frame mounting must be rigid enough that a calibration remains
  stable across normal use.

## Device

The linked Amazon unit is the Waveshare ESP32-P4-ETH family with the PoE module
and pre-soldered headers. The exact delivered SKU must be reconciled with the
receipt and board label.

Published capabilities:

- ESP32-P4NRW32-class module with 32 MB PSRAM;
- 32 MB onboard flash;
- 100 Mbps Ethernet;
- two-lane MIPI-CSI supporting OV5647-class cameras;
- hardware JPEG and H.264 acceleration;
- optional PoE module.

## Imaging strategy

The camera is fixed; the rotating bed is the scanning axis.

1. Park the pen and establish a safe inspection state.
2. Set the bed to a known angle and hold it still.
3. Capture a full-resolution still or overlapping preview tiles.
4. Rotate to the next planned bed angle and repeat.
5. Associate each capture with the commanded A angle, fresh controller status,
   camera capture ID, camera monotonic timestamp, and Pi receive timestamp.
6. Reconstruct paper coordinates from the fixed camera calibration and measured
   bed-angle schedule.

Preview frames are not metrology evidence by themselves. Inspection uses
full-resolution stills whenever possible.

## Network

| Device | Planned address | Ports |
|---|---|---|
| RP23CNC/grblHAL | `10.10.10.2/24` | 23 Telnet |
| Pi `eth0` | `10.10.10.10/24` | Pi camera adapter/proxy |
| ESP32-P4 camera | `10.10.10.20/24` | 80 HTTP/API/UI, 81 MJPEG |
| Windows Ethernet | `10.10.10.100/24` optional | development access |

The wired network is isolated from the house LAN. Pi Wi-Fi remains the
management/SSH path. The Pi profile is staged as `converter-machine-eth0`
(`10.10.10.10/24`, no gateway/DNS/default route, IPv6/link-local disabled,
autoconnect false) and remains inactive until the switch is installed. See
[`MACHINE_NETWORK.md`](../docs/integration/MACHINE_NETWORK.md).

PoE is not authorized by the listing alone. Verify the delivered module's
standard/class and use only a compatible switch port.

## Live viewing

The camera must support a Mainsail-like live view on the laptop and local HMI.

```text
ESP32-P4-ETH :81 /stream
    -> isolated plotter Ethernet
    -> Pi camera proxy on loopback
    -> authenticated Tailscale Serve
    -> laptop browser

Pi camera proxy loopback
    -> local Chromium HMI
```

The camera is not exposed directly to the house LAN or Tailnet. Tailscale
provides authenticated tailnet access to the Pi proxy only. Funnel/public
exposure is not part of the design.

Tailscale is installed and authenticated on RPI4-HMI as `rpi4-hmi`. The existing
tailnet-only Serve HMI origin proxies `/api/camera/status`, `/api/camera/still`,
and `/api/camera/stream` to the loopback camera adapter. The current camera
state is `Disabled` because no physical device or machine Ethernet switch is
installed. The ESP32 ports are not published directly and Funnel is disabled.

The initial live preview may use the ESP32 MJPEG stream. It targets a bounded
preview profile suitable for browser/Tailscale bandwidth and Raspberry Pi
decode load. Full-resolution still capture remains a separate metrology path.
If MJPEG latency or bandwidth is unacceptable, WebRTC/H.264 requires a new
measured decision rather than silently changing protocols.

## Software ownership

```text
ESP32-P4 camera
  -> status, JPEG stills, MJPEG preview

Pi camera service
  -> polls device status
  -> proxies and bounds live preview
  -> proxies bounded stills with receive/device timing headers
  -> remains independent of sender/motion and exposes no command path

Pi sender/motion supervisor
  -> owns RP23CNC motion/job state
  -> provides fresh bed/controller state to the camera coordinator

HMI / Windows
  -> consume Pi-local camera APIs
  -> never connect directly to the camera for machine actions
```

The camera cannot send G-code, jog, home, change the active compensation
profile, or approve calibration.

## Coverage and calibration constraints

- A west-side camera looking over the left radial half does not prove complete
  bed coverage.
- The center, far-east radius, pen carriage, toolhead, lighting fixtures, and
  inverted-L arm can occlude regions.
- Characterize the reachable radial/angular image envelope before accepting
  inspection tolerances.
- Use independent targets for camera intrinsics, lens distortion, mounting
  angle, scale, and focus.
- The camera remains fixed relative to the machine frame after calibration.
- Rotating the bed changes which artwork region appears in view; do not assume
  the commanded A value is a calibrated optical bed angle.
- Keep physical camera calibration, bed-angle mapping, and paper registration
  as separate versioned records.

## Safety boundary

- Camera/network failure must never command motion.
- Capture operations wait for a known stationary bed state.
- Camera status cannot unlock sender Start/Stop or recovery actions.
- No automatic profile promotion or G-code modification is triggered by camera
  availability.

## Required next evidence

- Delivered board and camera SKU.
- PoE standard/class and switch compatibility.
- Link speed, DHCP/static configuration, and mDNS/device identity.
- Stable still capture at planned resolution and compression.
- MJPEG preview latency and Pi decode load.
- Tailscale Serve tailnet latency, throughput, and concurrent-viewer limits.
- Fixed mount FOV/sharpness map over the left radial half.
- Multi-angle coverage proof for the full target artwork envelope.
- Occlusion map from pen carriage, toolhead, and structure.
- Exposure timestamp behavior over Ethernet.
- Long-run stream stability and reconnect behavior.
- Physical live-view latency through the local HMI and remote Tailscale path.
