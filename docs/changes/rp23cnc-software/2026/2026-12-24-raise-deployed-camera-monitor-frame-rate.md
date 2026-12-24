---
id: RPSW-20261224-002
date: 2026-12-24
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - /etc/converter-v2/camera.env
  - hmi/pi/turnstone-single-jpeg-camera.patch
  - hmi/README.md
tags:
  - camera
  - mjpeg
  - single-jpeg
  - stream-rate
  - fps
  - tailscale
  - monitoring
  - camera-adapter
related:
  - RPSW-20261223-006
  - RPSW-20261224-001
---

# Raise the deployed camera monitor stream rate

## Summary

The installed Pi camera adapter now polls the ESP32-P4's single-JPEG endpoint
every **100 ms** instead of every **1000 ms**. The active HMI camera stream
was measured delivering **7.43 frames per second** over 9.556 seconds, up from
roughly one frame per second. Resolution, JPEG quality, camera firmware and
motion authority are unchanged.

## Reason

The operator asked why monitoring was slow and approved lowering the poll
interval. The OV5647 mode is nominally 50 fps, and a direct Pi-to-ESP32
single-JPEG loop measured **74 frames in 5 seconds, about 14.8 fps** after
firmware 0.2.8. The browser-facing MJPEG is synthesized by the installed Pi
adapter from that single-JPEG endpoint. Its compatibility patch explicitly
sleeps `CAMERA_STREAM_POLL_INTERVAL_MS` between upstream frames, and the
deployed config had that value at 1000 ms. The camera was therefore not the
rate limiter; the adapter's deliberate inter-frame sleep was.

## Implementation

- Backed up `/etc/converter-v2/camera.env` to
  `/var/backups/xytheta-camera-stream-rate-20261224T215031Z/camera.env`.
- Changed only `CAMERA_STREAM_POLL_INTERVAL_MS` from `1000` to `100`, the
  minimum accepted by the deployed adapter's existing 100-10,000 ms bound.
- Restarted only `xytheta-camera.service`. It is active as PID `6921` with
  `NRestarts=0`; Sender, controller, motion, HMI web assets and ESP32 firmware
  were not restarted or changed.
- The compatibility patch's native-MJPEG pass-through, bounded complete-JPEG
  checks, two-client limit, loopback-only listener and same-origin Tailscale
  proxy remain unchanged.

## Verification

- Converter's embedded monitor was reloaded; the HMI proxy and Pi adapter
  both reported `connectionState=Streaming`, endpoint `10.10.10.3:80`,
  800x1280, fresh status, no error.
- The ESP32 `/camera/status` frame counter was sampled eight times over
  9.556 seconds while the Converter stream was active. It advanced from 435
  to 506: **71 delivered frames, 7.43 fps**. Each ~1.35-second sampling
  interval advanced 10-11 encoded frames, **7.27-7.68 fps**.
- Live frames were about 180-301 KB depending on scene content. At 7.4 fps
  that is roughly 1.3-2.2 MB/s, or 11-18 Mbps, for one full-resolution
  monitoring client.
- Direct uncapped Pi-to-ESP32 GETs just before the config change completed
  74 frames in 5 seconds, about 14.8 fps, with per-frame request times
  39-84 ms. This remains the practical ceiling of the current serialized
  single-JPEG firmware path.
- No motion, controller setting, macro or ESP32 OTA was performed.

## Struggles and rejected approaches

- The deployed Python adapter rejects intervals below 100 ms, so the approved
  50-100 ms target was implemented at its lowest supported value without
  patching production Python code.
- Changing firmware JPEG quality or resolution was rejected for this pass:
  the bottleneck was the 1000 ms sleep in the Pi adapter, not sensor capture
  or ESP32 encode throughput.
- Replacing single-JPEG polling with native MJPEG/H.264 remains the larger
  future option for lower latency and higher frame rate, but it requires a
  new ESP32 streaming path and browser integration.

## Risks and follow-up

- Two simultaneous stream clients still create independent pollers and share
  the firmware capture mutex; aggregate load needs a longer soak if phone and
  desktop monitoring are used together for extended periods.
- A bright 800x1280 frame is much larger than the earlier underexposed frame.
  Remote monitoring over a poor WAN or mobile connection may prefer fewer
  frames, a lower-resolution preview, or future adaptive rate limiting.
- The deployed `camera.env` and installed adapter source remain outside this
  repository. The backup and this note record the live setting; a future HMI
  redeployment must preserve or reapply it.
- The ~15 fps ceiling is an HTTP single-JPEG measurement, not the sensor's
  50 fps internal mode or a continuous video-stream benchmark.

## Files

- `/etc/converter-v2/camera.env`: live poll interval 1000 -> 100 ms.
- `hmi/pi/turnstone-single-jpeg-camera.patch`: existing source-controlled
  compatibility patch; its deployed environment override is now 100 ms.
- `hmi/README.md`: current deployed stream cadence.
- `docs/integration/INTERFACES.md`: deployed adapter rate contract.
- `docs/report/lab-notes/2026-12-24-camera-monitor-frame-rate.md`: frame-count
  and direct-path measurements.
- `docs/project/ENGINEERING_LOG.md`: deployment and verification event.
