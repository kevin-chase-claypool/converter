---
id: RPSW-20261223-006
date: 2026-12-23
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - hmi/pi/turnstone-single-jpeg-camera.patch
  - /home/rpi/xytheta-hmi/xytheta-camera-service.py
  - /etc/converter-v2/camera.env
tags:
  - phone
  - remote-monitoring
  - camera
  - mjpeg
  - single-jpeg
  - tailscale
  - turnstone
  - read-only
related:
  - WSW-20261223-005
  - RPSW-20261223-005
---

# Enable the camera monitor in the Tailscale phone HMI

## Summary

The existing phone remote-control page at
`https://rpi4-hmi.tail9c7564.ts.net/` now receives the ESP32-P4 camera feed
inside the installed Turnstone camera card. No new phone page or motion
authority was added.

## Reason

The phone was already served by Tailscale Serve from the Pi's Turnstone HMI.
That UI already had a camera surface beside the live plasma/monitoring view,
but its generalized camera adapter was disabled and expected a different
device API and native MJPEG upstream. The ESP32-P4 exposes one JPEG per GET.
Adding another UI was unnecessary; the adapter needed a single-JPEG polling
compatibility path.

## Implementation

- Enabled the installed `xytheta-camera.service` environment for host
  `10.10.10.3`, port 80, `/camera/status` and `/camera/frame.jpg`.
- Applied the source-controlled compatibility patch
  `hmi/pi/turnstone-single-jpeg-camera.patch` to the installed Turnstone
  `xytheta-camera-service.py`.
- The adapter still passes native MJPEG through unchanged. When the upstream
  stream endpoint returns `image/jpeg`, it now polls one bounded, complete
  JPEG at a time and emits browser-compatible
  `multipart/x-mixed-replace; boundary=xytheta-frame` to the existing UI.
- Added `CAMERA_STREAM_POLL_INTERVAL_MS`, bounded to 100–10,000 ms and set to
  1,000 ms.
- Status normalization accepts the ESP32-P4's top-level `width` and `height`
  fields, allowing the installed UI to show 800×1280.
- The adapter remains loopback-only on `127.0.0.1:8768`; Tailscale Serve
  continues to expose only the existing authenticated tailnet HMI on HTTPS.

## Verification

- `xytheta-camera.service`: active. `/api/v1/status` returned
  `connectionState=Ready`, endpoint `10.10.10.3:80`, source resolution
  800×1280, fresh telemetry and no error.
- Adapter `/api/v1/still`: HTTP 200, 36,156-byte 800×1280 RGB JPEG.
- HMI proxy `/api/camera/still`: HTTP 200, 36,115-byte 800×1280 RGB JPEG.
- Tailscale HTTPS `/api/camera/still`: HTTP 200, 36,551-byte 800×1280 RGB
  JPEG.
- Tailscale HTTPS `/api/camera/stream`: HTTP 200 with
  `multipart/x-mixed-replace; boundary=xytheta-frame`; a 2.3-second sample
  contained 3 complete boundary frames with 3 JPEG starts and ends.
- Tailscale `/api/camera/status` returned HTTP 200/Ready from the Windows
  client.

## Struggles and rejected approaches

- The installed Turnstone release is newer than the repository portrait HMI
  and its camera adapter source is not tracked in Git. Replacing the UI with
  the repository version was rejected because it would remove newer machine
  integration. The minimal deployed change is preserved as an apply-checked
  patch.
- Native camera MJPEG did not exist; expecting the ESP32-P4 JPEG endpoint to
  satisfy the original multipart proxy failed by design. The adapter now
  translates the existing still endpoint into the stream contract the UI
  already consumes.

## Risks and follow-up

- This compatibility patch currently exists only in the installed Turnstone
  release and as a patch in this repository. A future Turnstone deployment
  must reapply or upstream it.
- Each stream client creates its own 1 fps upstream poll. The service limit is
  two clients, which the camera and wired link have ample capacity for, but a
  shared poller would be preferable if monitoring demand grows.
- The feed is an uncalibrated 800×1280 preview. The eventual IMX477 firmware
  must preserve the same `/camera/status` and `/camera/frame.jpg` contract,
  ideally with a downscaled preview endpoint for mobile bandwidth.

## Files

- `hmi/pi/turnstone-single-jpeg-camera.patch`: source-controlled patch for the
  installed Turnstone camera adapter.
- `hmi/README.md`: deployed phone-monitor behavior.
- `docs/integration/INTERFACES.md`: single-JPEG-to-MJPEG adapter contract.
- `docs/report/lab-notes/2026-12-23-phone-camera-feed.md`: deployment and
  verification evidence.
