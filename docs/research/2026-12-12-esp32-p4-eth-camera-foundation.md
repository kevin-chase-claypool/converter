# ESP32-P4-ETH Camera Foundation

## Question

What stable Pi-side and test-support boundaries are needed now for the
stationary west-side camera selected for the plotter Ethernet switch?

## Product identification

- Amazon ASIN: `B0FN7JQ2V8`.
- Listing title: ESP32-P4 PoE Ethernet AI Development Board with PoE module,
  Ethernet, MIPI-CSI/DSI, microphone, speaker header, and pre-soldered headers.
- Official family: Waveshare `ESP32-P4-ETH`; the listing corresponds to the
  PoE-equipped variant, but the exact delivered SKU still needs receipt/board
  confirmation.

## Official capabilities

Waveshare product and wiki documentation describe:

- ESP32-P4NRW32 with 32 MB PSRAM;
- 32 MB onboard NOR flash;
- 100 Mbps RJ45 Ethernet;
- optional PoE module and power header;
- two-lane MIPI-CSI, compatible with OV5647-class cameras;
- MIPI-DSI;
- hardware image/video support including 1080p30 JPEG/H.264;
- USB-C power/programming and SDIO 3.0 TF-card slot.

The product page lists SKU `32088` as `ESP32-P4-POE-ETH` with a pre-soldered
board and PoE module. The Amazon listing title matches that family, but the
physical board label/receipt remains authoritative.

## Official video-server example

Waveshare's `waveshareteam/ESP32-P4-Platform` repository contains
`examples/esp-idf/17_simple_video_server` at commit
`c943ea11a74024ca46ee57d413a7d271760d2a37`.

The example:

- uses ESP-IDF `v6.1.1` per the repository's current support table;
- explicitly supports ESP32-P4-ETH over Ethernet;
- serves its browser UI/API on port 80;
- starts camera MJPEG streams on port 81;
- exposes `/api/get_camera_info`, `/api/capture_image`,
  `/api/capture_binary`, `/api/set_camera_config`, and `/stream`;
- uses multipart MJPEG with a monotonic `X-Timestamp`;
- returns JPEG stills from the camera/encoder path.

This is a reference for the external device contract, not code imported into
Converter V2.

## Selected project architecture

- The camera is fixed on an inverted-L arm on the west side, over the left
  radial half of the rotating bed.
- The moving CoreZB camera gantry is removed from the baseline.
- Bed rotation provides angular scan coverage.
- Planned isolated address: `10.10.10.20/24`.
- Pi and camera are separate services/devices; the camera cannot affect
  grblHAL motion authority.

## Changes made now

- Added `ConverterV2.Camera.Abstractions` with disabled-by-default endpoint
  settings, camera-source/status records, still metadata, and
  status/still/preview interfaces.
- Default paths and ports follow the official Waveshare example.
- Added contract tests for endpoint composition, path validation, and still
  stream ownership.
- Extracted `LoopbackTcpServer` from `FakeGrblHalController` so a future fake
  ESP32 HTTP camera can reuse lifecycle, connection counts, wait helpers, and
  deterministic shutdown.
- Recorded stationary camera placement, network identity, API boundary, PoE
  caveat, and obsolete moving-camera assumptions in current-state docs and
  ADR-024.
- Recorded the required Mainsail-like live-view path through a loopback Pi
  camera proxy and authenticated Tailscale Serve.

## Deliberately not implemented

- ESP32-P4 firmware.
- Real HTTP camera client.
- MJPEG proxy or HMI live preview.
- Still capture and scan scheduling.
- Camera calibration and image processing.
- PoE energization or switch configuration.
- Removal/redesign of every legacy CoreZB screen asset.

## Risks and verification needed

- The official board listing does not establish the delivered PoE
  standard/class. Verify the module and switch port before power.
- The west-side half-bed view does not prove full artwork coverage. FOV,
  occlusion, focus, lighting, and multi-angle coverage must be measured.
- The official video example is a starting firmware and HTTP contract, not a
  calibrated measurement system.
- Exposure timing over Ethernet must be tested; stationary captures avoid
  motion blur but still need durable bed-angle association.
- Tailscale was absent when this foundation was authored but was subsequently
  installed and authenticated as `rpi4-hmi` with ShieldsUp enabled. Camera
  access is still blocked until an explicit loopback Serve route exists.
- MJPEG bandwidth/latency through direct LAN, Tailscale direct paths, and
  DERP-relayed paths must be measured separately.
- The current HMI Camera ZB/CoreZB placeholders are obsolete for this baseline
  and must be replaced later.

## Sources

- Amazon listing:
  https://www.amazon.com/dp/B0FN7JQ2V8
- Waveshare product:
  https://www.waveshare.com/esp32-p4-eth.htm
- Waveshare wiki:
  https://www.waveshare.com/wiki/ESP32-P4-ETH
- Waveshare docs:
  https://docs.waveshare.com/ESP32-P4-ETH
- Official examples:
  https://github.com/waveshareteam/ESP32-P4-Platform
- Simple video server:
  https://github.com/waveshareteam/ESP32-P4-Platform/tree/main/examples/esp-idf/17_simple_video_server
