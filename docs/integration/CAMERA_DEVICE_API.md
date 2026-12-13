# ESP32-P4-ETH Camera Device API

## Status

The Pi-side software adapter, same-origin HMI proxy, touch/desktop live-view
states, and OTA plumbing are implemented for the stationary west-side camera.
`ConverterV2.Camera.Abstractions` remains the typed contract/reference, while
the deployed adapter is a deliberately small standard-library Python process.
No physical ESP32-P4 firmware, switch installation, or camera verification has
been completed yet.

The camera has no machine-motion authority.

## Planned device

| Item | Current plan |
|---|---|
| Device | Waveshare ESP32-P4-ETH family with PoE module |
| Camera | OV5647-class MIPI-CSI |
| Address | `10.10.10.20/24` |
| Control/API/UI | HTTP port `80` |
| MJPEG stream | HTTP port `81` |
| Pi config section | `Camera:Esp32P4` |
| Enabled default | `false` |

The exact delivered board revision and PoE class remain verification items.

## Official-compatible routes

These routes follow the Waveshare/ESP-IDF simple-video-server example:

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/api/get_camera_info` | Source, resolution, frame rate, format, and quality metadata |
| `GET` | `/api/capture_image?source=0` | One JPEG still |
| `GET` | `/api/capture_binary?source=0` | Optional raw sensor frame for diagnostics |
| `GET` | `/stream` on port 81 | `multipart/x-mixed-replace` MJPEG preview |
| `POST` | `/api/set_camera_config` | JPEG format/quality configuration |

The official example's MJPEG part includes monotonic `X-Timestamp` data. The
project firmware must preserve full-resolution still capture and add stable
capture identity/timing headers before measurement use.

## Measurement metadata requirements

Each inspection still should expose or accompany:

- capture ID;
- camera source index;
- exposure completion timestamp from a monotonic camera clock;
- camera uptime milliseconds;
- sensor identity, resolution, format, and JPEG quality;
- firmware/build identity;
- actual preview/still dimensions;
- Pi receive time.

The Pi adds:

- requested and observed bed angle;
- freshest controller-probe state and timestamps;
- paper/bed calibration profile identities;
- scan tile ID and overlap-plan identity.

Do not substitute Pi receive time for camera exposure time when the bed is
moving. The initial scan plan holds the bed stationary during exposure.

## Pi-side boundary

`Esp32P4CameraOptions` defaults:

```text
Enabled=false
Host=10.10.10.20
ControlPort=80
StreamPort=81
StatusPath=/api/get_camera_info
CapturePath=/api/capture_image
StreamPath=/stream
SourceIndex=0
```

Interfaces:

- `ICameraStatusSource`
- `ICameraStillSource`
- `ICameraPreviewSource`

These are separate from `IControllerTransport` and cannot issue motion.

The deployed adapter is `hmi/pi/xytheta-camera-service.py`, managed by
`xytheta-camera.service` on `127.0.0.1:8768`. It implements the corresponding
fixed routes:

| Method | Pi adapter route | Contract |
|---|---|---|
| `GET` | `/healthz` | Process health; succeeds while disabled |
| `GET` | `/api/v1/status` | Normalized camera-device snapshot |
| `GET` | `/api/v1/still` | Bounded JPEG with capture/receive metadata headers |
| `GET` | `/api/v1/stream` | Bounded-client MJPEG relay |

Configuration lives in root-controlled `/etc/converter-v2/camera.env`. The
installed file defaults `CAMERA_ENABLED=false`; disabled status and health paths
perform zero upstream requests. Existing configuration is preserved by HMI
OTA. The service rejects non-loopback binds and arbitrary URL input.

When enabled, one background poller refreshes the device snapshot. The status
endpoint returns that cached state immediately, so an unreachable camera cannot
block the local kiosk, laptop UI, or OTA health gate for the full HTTP timeout.

Directional bounds:

- status body maximum `256 KiB`;
- still maximum `8 MiB` by default;
- at most `2` simultaneous MJPEG clients by default;
- stream data relayed in `16 KiB` chunks without waiting for a complete stream;
- connection/status timeout `5 s`, stale after `10 s`, status cache `3 s`.

These are software limits, not measurements of the eventual ESP32 device.

## HMI and Windows access

The Pi camera service must proxy or rebroadcast the camera preview and stills
to the HMI. The browser should not depend directly on the ESP32 API:

- keeps one Pi-local camera/session state;
- avoids exposing additional devices to the Windows LAN adapter;
- allows bounded capture queues and health/error reporting;
- lets offline inspection continue if preview closes;
- prevents stream API details from becoming HMI navigation concerns.

## Mainsail-like live view

The required live-view path is:

```text
ESP32-P4 :81 /stream
    -> Pi loopback camera proxy
    -> Tailscale Serve HTTPS
    -> laptop
```

The local HMI consumes the same Pi proxy over loopback.

Initial requirements:

- browser-compatible multipart MJPEG;
- bounded clients and frame/backpressure policy;
- stream reconnect with stale/error state;
- no public Funnel exposure;
- tailnet identity/ACL as the remote access boundary;
- camera stream failure cannot affect sender/motion service;
- configurable preview resolution/frame rate so Tailscale and Pi load remain
  bounded;
- full-resolution stills bypass the preview downscale path.

Tailscale `1.106.5` is installed and authenticated on RPI4-HMI as `rpi4-hmi`.
Tailnet-only Serve already publishes the touch/browser HMI and sender. Remote
camera preview uses the existing HMI HTTPS origin rather than a new Serve route:

```text
/api/camera/status   -> Pi camera /api/v1/status
/api/camera/still    -> Pi camera /api/v1/still
/api/camera/stream   -> Pi camera /api/v1/stream
```

The ESP32 port `80`/`81` endpoints are never exposed directly to the tailnet or
internet. Both UI surfaces show disabled, unreachable, stale, fault, ready, or
streaming state; camera readiness never unlocks registration, sender, or motion
controls.

## Failure model

The UI/service camera states are:

```text
Disabled
Unreachable
Ready
Streaming
Capturing
Stale
Fault
```

A stale or disconnected camera:

- cannot start a scan;
- cannot produce measurement evidence;
- does not change controller state;
- does not command motion;
- cannot unlock the next G-code submission.

## Network and power

- Use the isolated machine subnet only. The Pi's inactive
  `converter-machine-eth0` profile is staged at `10.10.10.10/24` with no
  gateway/DNS/default route; see [`MACHINE_NETWORK.md`](MACHINE_NETWORK.md).
- Use a standards-compliant PoE switch port only after verifying the PoE
  module's class and voltage.
- Keep the USB-C power path available for bench commissioning.
- Preserve the board's 100 Mbps Ethernet link; it is sufficient for JPEG/MJPEG
  preview and still transfer subject to measured frame size and duty cycle.
