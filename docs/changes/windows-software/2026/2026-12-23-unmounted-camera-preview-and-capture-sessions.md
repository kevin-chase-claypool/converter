---
id: WSW-20261223-005
date: 2026-12-23
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: implemented
components:
  - software/converter_core/post_print/capture_session.py
  - hmi/app.js
  - hmi/styles.css
  - hmi/tests/smoke.cjs
  - camera-inspection/camera-calibration/README.md
tags:
  - camera
  - unmounted
  - read-only
  - hmi
  - preview
  - capture-session
  - checksum
  - esp32-p4
related:
  - WSW-20261223-004
  - RPSW-20261223-004
---

# Add a read-only unmounted camera preview and bounded capture sessions

## Summary

The repository HMI can now display the ESP32-P4's raw JPEG on its non-demo
Camera page in Preview mode and retry once per second when it is unavailable.
The screen labels the feed read-only and uncalibrated and keeps every motion,
scan, sync and approval action disabled.

The post-print package now also records a bounded sequence of stills in one
durable session. Each frame keeps its existing independent image/metadata
pair; `session.json` records every checksum and dimensions and preserves the
completed prefix if a later GET fails.

## Reason

The camera is powered and connected but still unmounted and facing the
ceiling. That state permits electrical capture and image-display integration,
but no camera-pose, focus, alignment or calibration claim. Wiring the
read-only path now removes a placeholder from the HMI and gives mounted
qualification a reproducible capture record.

## Implementation

- `hmi/app.js` renders `<img id="camera-preview">` only in non-demo Camera →
  Preview. It GETs `http://10.10.10.3/camera/frame.jpg` every 1,000 ms with a
  cache-busting query, captions successful frames as uncalibrated, and changes
  only that caption on failure.
- Demo, still and overlay modes issue no image request. Leaving the page or
  choosing another mode clears the refresh interval. No motion or camera
  configuration endpoint is called.
- `post_print.capture_session` wraps 1–1,000 sequential calls to the existing
  GET-only `capture_camera_still`. Sessions refuse non-empty directories,
  bound the interval to 0–3,600 s, sleep only between frames, and atomically
  write `session.json` with `motion_commanded:false`.
- A failed frame writes a `failed` manifest containing the completed prefix
  and failed index, then raises `CaptureSessionError` carrying that manifest.
- `post_print.__init__` exports the session API. The HMI smoke test now checks
  the URL, timer, captions, motion lockout and no-GET rules.

## Verification

- Focused Python regression: **10/10 passed** for capture sessions, still
  capture, camera math and interactive background save.
- Full converter regression: **881 tests passed** in 253.541 s with 2 expected
  optional-dependency skips.
- `node hmi/tests/smoke.cjs`: passed offline gates, all 16 views, transport
  lockouts, settings, splash, Back fallback, demo lifecycle and the new
  read-only camera adapter checks.
- Through the existing Tailscale-to-Pi-to-ESP32 route, `GET /health` returned
  200 for firmware 0.2.6 with Ethernet at 100 Mb/s full duplex and camera
  `ready`; `/camera/status` reported 800×800, quality 80.
- After the still-attached lens cap was removed, one fresh 800×800 RGB JPEG
  was 66,325 bytes in 15.079 ms with SHA-256
  `da30cafb97a9ff1bb3563d1ad796dc232015c6ee0008ec93b7e819583d22f258`.
  Five consecutive uncapped GETs all returned 200 in 15.227–15.405 ms with
  67,366–67,993 bytes and five distinct checksums.
- The workstation had no direct route to the isolated camera VLAN; the
  successful device checks ran from the Pi. These results prove valid live
  image delivery only, not optical qualification.

## Struggles and rejected approaches

- Initial captures were nearly black and uniform. The camera was functioning;
  the lens cap was still on. Removing it produced normal visible structure.
  Dark/uniform output therefore triggers input-occlusion diagnosis, not an
  exposure conclusion.
- The preview was kept as one browser GET of the existing JPEG endpoint.
  Adding camera controls, MJPEG, processor load, pose metadata or measurement
  overlays would exceed unmounted, read-only evidence and remain future work.

## Risks and follow-up

- The repository HMI change was not deployed to the Pi's installed Turnstone
  release and no browser-level remote test was performed. The Node DOM smoke
  test and Pi-to-ESP32 GETs are separate evidence.
- `capture_camera_session` is HTTP-server tested but was not itself invoked
  against the real device in this session; the equivalent five-GET device
  sequence passed via curl. Run one session against its final network path
  before using the manifest as production evidence.
- The uncapped ceiling image is visibly soft and workshop lighting is uneven.
  Neither focus nor exposure is qualified until the camera faces the prepared
  paper targets under the intended lighting.
- One-second preview bandwidth, thermal stability, concurrent capture and
  multi-hour kiosk stability were not benchmarked. The observed ~67 KB JPEG
  is small relative to the 100 Mb/s link, but that does not replace a sustained
  target-hardware test.

## Files

- `software/converter_core/post_print/capture_session.py`: bounded durable
  capture sessions.
- `software/converter_core/post_print/__init__.py`: public exports.
- `software/tests/test_post_print_capture_session.py`: success, failure-prefix
  and validation tests.
- `hmi/app.js`, `hmi/styles.css`, `hmi/tests/smoke.cjs`: read-only preview and
  smoke coverage.
- `hmi/README.md`, `software/README.md`, `docs/integration/INTERFACES.md`,
  `camera-inspection/camera-calibration/README.md`,
  `camera-inspection/roadmap.md`: current contracts and status.
- `docs/report/lab-notes/2026-12-23-camera-preinstall-qualification-kit.md`:
  raw unmounted electronic evidence.
