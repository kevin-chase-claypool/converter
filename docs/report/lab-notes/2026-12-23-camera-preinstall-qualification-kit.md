# Lab Note: 2026-12-23 - Prepare mounted-camera qualification kit and GUI manifests

## Objective

Complete all useful software and printable-target work before the OV5647 is
mounted facing the bed tomorrow. The permanent fiducial ring remains absent;
no physical optical result is claimed here.

## Configuration

- Primary Python: `C:\Users\jacks\AppData\Local\Programs\Python\Python313\python.exe`.
- Optional checkerboard/OpenCV environment: Python 3.12 with OpenCV contrib
  4.13.
- OV5647 endpoint through Pi4 last reported `ready`, 800×800 hardware JPEG,
  quality 80; camera remains ceiling-facing and unmounted.
- Temporary targets under `camera-inspection/camera-calibration/`.

## Software verification

### GUI and converter sidecars

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" -m unittest `
  software.tests.test_background_save software.tests.test_job_manifest -v
```

Result: **7/7 passed**.

- The Qt background conversion worker planned once, wrote unchanged
  compensated G-code and emitted `small.job.json`.
- The sidecar pinned profile fingerprint, G-code SHA-256, source hash and the
  stable contour-derived strokes.
- `convert_file` and real-plan tests pass; uncompensated output pins an
  explicit identity profile rather than claiming a v2 source profile.

### Camera math

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" -m unittest `
  software.tests.test_post_print_camera_model -v
```

Result: **3/3 passed**.

Synthetic `fx=620/fy=625`, `cx=398/cy=407`, Brown-Conrady radial/tangential
distortion and a perspective plane homography round-trip through
plane→projection→distorted pixel→undistortion→plane to better than `1e-7 mm`
in the four tested points. Intrinsics JSON round-trip and canonical SHA-256
also pass. These are model invariants, not measured OV5647 values.

The optional `calibrate_camera_from_checkerboards` adapter imports
successfully in the Python 3.12 OpenCV environment. Real calls await printed
views.

### Read-only still capture

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" -m unittest `
  software.tests.test_post_print_still_capture -v
```

Result: **2/2 passed**.

A local HTTP server recorded exactly one `GET /camera/frame.jpg`. Capture
validated the decoded 32×24 JPEG, wrote a checksummed image and metadata with
`motion_commanded:false`, left no `.part` files, and rejected non-JPEG,
oversized and path-traversal capture IDs.

### Printable targets

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  tools\cad\generate_camera_targets.py
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" -m unittest `
  tools.tests.test_camera_targets -v
```

Result: generator succeeded; **1/1 passed**.

Generated vector files:

- 10×7 black/white checkerboard at 20 mm square pitch (9×6 inner corners);
- 200 mm ruler with 10 mm ticks and 20 mm labels;
- all 20 temporary `tag36h11` patterns with 1.5 mm modules and one-module
  quiet zones.

Manifest SHA-256 hashes, XML validity, 35 black checker squares, 20 ID labels
and exact black-module counts pass. Print at 100% actual size and measure the
paper output before use.

### Full converter regression

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" -m unittest discover `
  -s software/tests -v
```

The earlier pre-install run passed **878 tests** in 250.207 s. After adding the
read-only preview and capture-session workstream, the final run passed **881
tests** in 253.541 s, with 2 expected skips for optional dependencies. This
includes the GUI sidecar, camera-model, still/session capture, workflow/store
and synthetic-promotion coverage. The documentation index was also rebuilt
and checked successfully.

### Unmounted live-image check after lens-cap removal

The workstation had no route to the isolated `10.10.10.0/24` camera VLAN.
Read-only checks therefore ran over the existing Tailscale management path to
RPI4-HMI and from there to the wired ESP32-P4 at `10.10.10.3`.

`GET /health` returned HTTP 200 for firmware `0.2.6`, Ethernet link up at
100 Mb/s full duplex, and camera state `ready`. `GET /camera/status` returned
`800×800`, JPEG quality 80. The first images were nearly black and uniform;
the operator identified the still-installed lens cap. That observation is
only an input-occlusion diagnosis, not an exposure finding.

After cap removal, a fresh `GET /camera/frame.jpg` returned HTTP 200,
`image/jpeg`, 66,325 bytes in 15.079 ms. Pillow decoded it as 800×800 RGB JPEG
with channel extrema `(0–255, 3–255, 0–255)`, mean RGB
`(39.24, 42.57, 24.20)` and visible workshop structure. SHA-256 was
`da30cafb97a9ff1bb3563d1ad796dc232015c6ee0008ec93b7e819583d22f258`.

Five consecutive uncapped GETs then all returned HTTP 200 in
15.227–15.405 ms, with 67,366–67,993 bytes and five distinct SHA-256 values.
The ESP32 status counted 13 encoded frames and the JPEG remained valid and
visibly structured. This confirms the live electrical JPEG path with the
camera unmounted and ceiling-facing. It does not qualify focus, exposure,
orientation, mounted working distance, intrinsics, pixels/module or tag
decode.

The new `capture_session` regression passed three tests: three sequential
checksummed images with one manifest and two waits; a forced second-request
failure preserving the first image and writing a failed manifest; and count,
interval, ID and non-empty-directory guards. The HMI smoke suite also passes
the repository's read-only one-second preview adapter without enabling motion
or issuing requests in demo/still/overlay modes.

### Native 800×1280 mode and sustained unmounted capture

The OV5647 driver already compiled both 800×800 and 800×1280 RAW8 modes, but
the existing `sdkconfig` selected 800×800. Firmware version 0.2.7 changes only
the selected default to 800×1280 (format index 0). ESP-IDF 5.5.4 built a
999,664-byte image; `tools/ota_release.py` signed it with the existing
production key and verified it against the embedded public key. SHA-256:
`9845b3eca35ddde972617f0f543de4e92ce8a9ca51f725a0bb72955b9316e5c1`.

The PI4 OTA server's 0.2.6 files were backed up under
`/var/backups/xytheta-esp32p4-ota-0.2.6-20261224T022150Z/`. Publishing the
signed binary first and manifest atomically, then posting `/ota/check`,
rebooted the ESP32-P4 from `ota_1` to `ota_0`. `/health` reported version
0.2.7, Ethernet up at 100 Mb/s full duplex and camera ready. `/camera/status`
reported 800×1280, quality 80.

A fresh `/camera/frame.jpg` returned HTTP 200, 53,677 bytes in 60.3 ms at the
Pi. Pillow decoded an 800×1280 RGB JPEG with channel extrema 0–255 and the
expected unmounted portrait view. The real `capture_camera_session` function
was exercised through a temporary SSH tunnel: five of five captures completed
with 800×1280 dimensions, 53,510–53,756 bytes and five distinct SHA-256
values; manifest SHA-256 was
`221f9a0805347204ea8bb94acd227a216b548a39636abaf9130854b522d5cbee`.

Two sustained read-only GET loops followed:

| Test path | Duration / pacing | Result | Latency | Payload |
|---|---|---|---:|---:|
| Windows→Tailscale/SSH tunnel→Pi→ESP32, 800×1280 | 30 s at 2 Hz requested | 60/60 valid, all unique hashes, camera stayed ready | median 69.667 ms, p95 93.656 ms | 53.3–53.9 KB/frame |
| Pi→ESP32 local wired link, 800×1280 | 10 s, next GET immediately after previous | 157/157 basic-valid JPEGs | median 64.703 ms, p95 107.634 ms | 15.61 effective frames/s, 6.68 Mb/s |

The latter is a serialized HTTP capture loop, not a hardware-streaming
benchmark; it does not establish the sensor's 50 fps internal mode or video
transport. Neither `/health` nor `/camera/status` exposes device temperature,
so no temperature rise or thermal margin is claimed. The camera still faced
the ceiling and appeared slightly soft and unevenly lit in this mode.

### Print-ready target package

US Letter PDFs and matching HTML/SVG sources were generated under
`camera-inspection/camera-calibration/print-ready/` with a hash manifest and
operator print instructions. Digital checks found one 612×792 pt page per
PDF, checker squares of 19.812–20.066 mm at 100 dpi (one raster pixel is
0.254 mm), a 200.152 mm ruler span, and all twenty tag IDs at 200 dpi.

The Canon TS6300 was reported offline and its Windows scaling path could not
be verified. No sheet was physically printed or measured in this session.
The operator must print at 100% / Actual Size and measure the resulting pitch,
ruler span and coded module before using the sheets.

## Tomorrow's mounted-camera evidence to collect

1. Raw stills before and after focus/exposure/white-balance lock.
2. At least eight tilted checkerboard views; save real `CameraIntrinsics` JSON
   and RMS reprojection error.
3. Ruler pixels/mm at centre, edge and intended outer-fiducial radius.
4. Temporary tag-sheet decode at representative positions/orientations;
   record pixels per 1.5 mm module and missed IDs.
5. HMI/read-only capture package with absent ring; verify insufficient-evidence
   outcome and unchanged active profile.
6. With the selected 800×1280 mode now confirmed electrically, measure its
   actual orientation, field of view and pixel/module once facing the bed.

## Outcome

The operator-facing GUI save path, camera numeric model, read-only capture and
temporary optical targets are ready for tomorrow. None substitutes for mounted
focus, real intrinsics, physical paper scale or the installed ring.
