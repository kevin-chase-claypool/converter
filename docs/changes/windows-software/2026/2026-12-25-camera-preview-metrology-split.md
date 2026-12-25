---
id: WSW-20261225-003
date: 2026-12-25
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: verified
components:
  - hmi/pi/turnstone-single-jpeg-camera.patch
  - hmi/README.md
tags:
  - camera
  - hmi
  - phone
  - preview
  - metrology
  - pillow
  - mjpeg
related:
  - RPSW-20261225-001
  - RPSW-20261225-002
---

# Separate downscaled phone camera preview from full-resolution metrology stills

## Summary

The deployed Pi camera adapter now transcodes only its polling live-stream
path for HMI/phone monitoring. `/api/v1/still` remains the unmodified
full-resolution upstream JPEG with capture metadata. Preview defaults to
960-pixel longest edge, JPEG quality75 and a250 ms target interval, with
explicit per-part transcoded metadata. The updated service is installed and
active on RPI4-HMI with Pi `python3-pil11.1.0`.

## Reason

The incoming IMX477 produces a raw1920x1520 RGB565 frame buffer of5.84 MB,
but raw buffers are not sent to phones. Its full JPEG is expected to be
roughly0.4-1 MB; unmodified full-size MJPEG at several frames per second would
still consume substantial Tailscale/cellular bandwidth. Monitoring does not
need metrology resolution, while registration and residual capture do.

## Implementation

- Updated `xytheta-camera-service.py` polling JPEG path with configurable
  `CAMERA_STREAM_PREVIEW_ENABLED` (default true),
  `CAMERA_STREAM_PREVIEW_MAX_EDGE` (960, range320-4096),
  `CAMERA_STREAM_PREVIEW_JPEG_QUALITY` (75, range30-95) and
  `CAMERA_STREAM_PREVIEW_INTERVAL_MS` (250, range100-10000).
- Pillow lazily opens the bounded upstream JPEG, scales longest edge with
  LANCZOS, converts to L/RGB if needed, re-encodes JPEG and validates SOI/EOI.
  Native upstream MJPEG remains a direct proxy.
- Preview parts and response headers label
  `X-Camera-Preview-Transcoded:1`, max edge and quality; disabled/native
  proxy paths label0. Preview is never saved to disk or accepted by capture
  endpoints.
- `/api/v1/still` is unchanged, including full upstream bytes and
  timestamp/capture-id/uptime headers. Existing two-client limit remains.
- Deployed env explicitly enables preview with edge960/q75/interval250 and
  keeps upstream poll100 ms. Pi dependency `python3-pil11.1.0` installed.

## Verification

- HMI Python suite14/14 passed, including real Pillow transcoding of a
  1920x1520 JPEG to960x760 and disabled-preview byte identity.
- Deployed service active. Live800x1280 OV5647 measurement:
  - `/api/v1/still`:246,754 bytes,800x1280, unchanged.
  - Ten stream frames:600x960,91,732-93,659 bytes, mean92,194 bytes;
    measured2.65 fps including upstream fetch (~244 KB/s phone payload).
- The preview dimensions confirm the longest-edge rule on the current
  orientation; the expected1920x1520 IMX477 produces960x760 at the same
  configured edge.
- Patch regeneration was checked with `git apply --check` against the prior
  deployed base. V2 commit `50bbf0fc` pushed on `v2/csharp-desktop`.

## Struggles and rejected approaches

- The deployed service source was newer than the tracked v2 worktree source;
  the old copy was replaced with the actual deployed base before modifying it.
- A range-only camera stability check previously accepted a stably dark
  fallback; the absolute brightness gate remains for stability testing, but
  preview/measurement separation is a separate concern.
- Simply lowering ESP JPEG quality would degrade every consumer and still not
  scale the image. Pi-side preview-only transcoding preserves full metrology
  input.

## Risks and follow-up

Each active preview client consumes Pi CPU for resize/encode; the existing
two-client bound applies. Current measured cadence is2.65 fps, not4 fps,
because the configured250 ms sleep is in addition to upstream fetch/encode.
Tune `CAMERA_STREAM_PREVIEW_INTERVAL_MS` after IMX477 arrival and measure Pi
CPU, thermal, Tailscale throughput and phone experience. Native MJPEG input
is not transcoded yet; the current ESP polling JPEG path is.

## Files

- `hmi/pi/xytheta-camera-service.py` on `v2/csharp-desktop`: preview
  transcoding and config.
- `hmi/tests/test_camera_service.py`: Pillow/downscale/disabled-preview
  regression tests.
- `hmi/deploy/camera.env`: preview defaults.
- `hmi/README.md`: deployment and measured behavior.
- `hmi/pi/turnstone-single-jpeg-camera.patch`: updated deployable patch
  against the Turnstone adapter base.
- `docs/integration/INTERFACES.md`: monitoring vs metrology contract.
- `docs/report/lab-notes/2026-12-25-camera-preview-metrology-split.md`:
  deployed measurements.
- `docs/report/lab-notes/README.md`, `docs/project/ENGINEERING_LOG.md`:
  evidence index and milestone.
