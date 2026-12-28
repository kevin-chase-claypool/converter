# XYtheta ESP32-P4 Ethernet endpoint

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Main directory](../../docs/GUIDE.md) · [Lab notes](../../docs/BENCH.md)

This is the first project firmware for the UeeKKoo/Waveshare ESP32-P4 PoE
Ethernet development board. It replaces the display-oriented factory demo with
a headless, PoE-powered service on the plotter's private Ethernet switch.

The firmware is intentionally limited to the commissioning foundation:

- IP101 Ethernet PHY at address 1, PHY reset GPIO51, SMI MDC GPIO31 and MDIO
  GPIO52.
- Static IPv4 address `10.10.10.3/24`, gateway `10.10.10.1`.
- Read-only `GET /`, `GET /health`, and `GET /ota/status`.
- `GET /camera/status` and a hardware-JPEG `GET /camera/frame.jpg` when a
  supported MIPI-CSI sensor starts.
- Operator-triggered, signed OTA through the Raspberry Pi at `10.10.10.1`.
- Two 8 MiB OTA application slots in the onboard 32 MB flash and automatic
  rollback unless the new image brings up its services.

The microSD/TF slot is not initialized or required. Boot code, the network
application, configuration, and both OTA slots all live in internal flash.

## Current verification

The board is deployed on the plotter switch with PoE supplying power; the
laptop sees neither USB serial nor its direct Ethernet link. The signed 0.1.1
foundation first passed bench slot switching, then production PoE and the
actual PI4-triggered manifest check.

Versions 0.2.0 through 0.2.8 add, diagnose, tune and warm up the optional OV5647
MIPI-CSI/ISP capture path. Each signed release was delivered through the
permanent PI4 over the switch; Ethernet and OTA stayed healthy. After both
ribbon ends were inspected/reseated and PoE was cycled, SCCB address `0x36`
appeared and version 0.2.4 captured valid 800x800 frames.

Version 0.2.6 first returned a clean 800x800 hardware JPEG at quality 80:
75,642 bytes, HTTP 200, about 16 ms capture/transfer time, SHA-256
`f487f73d62adc4a26b0c70c553f4de52daa1bfbfbbb701059b8992c0e7c1db98`.
The image showed the ceiling toward which the camera is intentionally pointed.

Version 0.2.7 selected the already-compiled OV5647
800x1280 RAW8 sensor mode as the default instead of 800x800; the 800x800 mode
remains compiled but is not runtime-selectable. The signed image is 999,664
bytes with SHA-256
`9845b3eca35ddde972617f0f543de4e92ce8a9ca51f725a0bb72955b9316e5c1`.
With the camera unmounted and ceiling-facing, `/camera/status` reported
800x1280 at JPEG quality 80, and `/camera/frame.jpg` returned a valid 800x1280
RGB hardware JPEG. Five checksummed session captures all completed in that
mode.

Version 0.2.8 restored the OV5647 exposure/gain ceilings. It keeps the same 800x1280 mode, HTTP
contract and JPEG quality, and restores the OV5647 sensor's internal auto
exposure/gain ceilings after `esp_video_init`: maximum exposure is 1729 lines
(`0x06c1`, VTS - 4) and maximum analog gain is `0x03ff`. The vendor 800x1280
RAW8 setting had left those ceilings at `0x0040` and `0x0022`, producing a
mean luma of only 8.15/255 with maximum 24 after the camera was mounted facing
the bed. The signed image is 1,000,192 bytes with SHA-256
`a2a5bc8566779c8a2cf0329860c12dac794146b64de851173764fe7abcf881d3`.
Through the Pi HMI still route, four post-upgrade 800x1280 JPEGs measured mean
luma 64.26-100.19 with p99 104-167, and the live HMI camera returned to
`Streaming` with the device frame counter advancing at its one-second preview
poll. Exposure/gain ceilings are firmware constants, not a runtime API.

Version 0.2.10 is running from `ota_1` and adds read-only exposure diagnostics
to `/camera/status`: `exposure_lines`, `max_exposure_lines`, `analog_gain` and
`max_gain`. The signed image is 1,000,880 bytes with SHA-256
`1ee930031ca849ac7f173ccfc980a131dc642546c4b08442c1a8b58c2833eb08`.
Under the later dark mounted scene it reported `exposure_lines=1554`,
`max_exposure_lines=1729`, `analog_gain=1023`, `max_gain=1023`, and the raw
800x1280 JPEG measured mean luma 4.63/255. The sensor was therefore already at
maximum analog gain and about 90% of maximum exposure; the image was
light-starved rather than capped by the restored ceilings. A short-lived 0.2.9
reported the exposure register before its 1/16-line fractional scaling was
applied and is superseded by 0.2.10.

A 30-second 2 Hz unmounted soak completed 60/60 valid JPEGs while the camera
stayed `ready`; median latency through the complete Windows-over-SSH tunnel
was 69.667 ms. A subsequent unpaced 10-second Pi-to-ESP32 loop completed
157/157 requests at 15.61 effective frames/s, about 53.5 KB and 6.68 Mb/s
payload. These rates describe this serialized HTTP test, not the sensor's
50 fps internal mode or a video-streaming transport. No device temperature
telemetry is exposed, so thermal margin is not claimed. Automatic rollback of
an intentionally bad image remains to exercise.

Version 0.2.16 is deployed from `ota_1` to address temporal brightness/color
blinking observed in the live feed. On the mounted bed scene the original
OV5647 automatic loop alternated full-frame states: neutral-bed luma was
roughly `96-99/255` on good frames and `63/255` on spoiled frames, with JPEG
size alternating between about `312-322 KB` and `180 KB`. The capture boundary
now measures sampled RGB565 frame luma before JPEG encoding. It maintains a
high-luma reference, rejects buffers below the larger of `72/255` or `82 %` of
that reference, and retries up to 12 buffers before encoding. This preserves
the sensor's calibrated automatic exposure/gain/white-balance response while
preventing known dark buffers from reaching monitoring or metrology.

`/camera/status` also reports `aec_agc_control`, `last_frame_mean_luma`,
`good_luma_threshold` and `skipped_low_luma_frames`. Startup explicitly writes
`0x3503=0` to leave any persistent manual AEC/AGC state. The signed 0.2.16
image is 1,001,920 bytes with SHA-256
`22fe413e7179078e9fdef4ff8093257c3275e6f1718ead3902f000a0c3b41c4f`.

Exploratory manual-capture and lower gain-ceiling builds (0.2.11 through
0.2.15) were rejected: they held a dark green OV5647 response after entering
manual mode. A physical PoE power cycle is required to clear that latched
sensor state before judging the restored automatic behavior; the post-cycle
live stability gate remains open until that evidence is recorded.

The physical power cycle was completed and verified by uptime reset. Room
lights were confirmed on, but the recovered OV5647 still emitted only dark
frames: RGB565 sampled mean luma was 27-32, gain read 1023/1023, exposure read
1554/1729, and JPEGs were about 163-181 KB. Version 0.2.16 also exposed a
reference bug: warm-up could accept a 155-luma transient, raising the
acceptance threshold to127 so legitimate ~96 frames were rejected. Version
0.2.17 bounded the reference and added decay after repeated rejections;
version 0.2.18 removed the exploratory `0x3503=0` restart write so startup
matches the previously working automatic configuration. Neither restored a
bright frame because all raw post-startup buffers measured below72.

Current 0.2.18 image: 1,002,048 bytes, SHA-256
`d8c1d07154ce41abe814fffd5766d1a9834e092dee2753aaac93928f4d7e90e2`.
The temporal gate can read green while the camera is stably dark because all
30 frames lie in the same low-luma fallback state; it is not a successful
exposure result. Camera brightness/color stability therefore remains an open
hardware/software diagnosis rather than a verified fix.

Version 0.2.19 resolves that open state on the existing OV5647 and prepares
the IMX477 replacement:

- The camera service probes SCCB before `esp_video_init`, distinguishes
  OV5647 (`0x36`, chip ID `0x5647`) from IMX477 (`0x1a`, chip ID `0x0477`) and
  removes the temporary probe handle before driver initialization. Only the
  OV5647 path receives OV-specific register writes/readback and the low-luma
  filter; IMX477 keeps driver/ISP tuning with the guard off until measured.
- `/camera/status` adds `sensor`, `sensor_chip_id` and
  `low_luma_guard_enabled` while preserving existing fields.
- The local `components/esp_cam_sensor_imx477` is a GPL-2.0-only port of the
  standalone driver from `dwilson2547/esp32-p4-camera` commit
  `ac2ff97b114d9f2f240554378e3d149e49b9d1a0`, adapted to installed
  `esp_cam_sensor2.2.0`/IDF5.5.4. Its primary mode is `1920x1520 RAW10`,
  2x2-binned full field, nominally38 fps; it also contains a non-production
  full-frame raw test mode. Both driver files are in the ELF with separate
  OV5647/IMX477 IPA profiles.
- The signed 0.2.19 image is 1,013,328 bytes, SHA-256
  `9f277db13d3e5b3cfdf0fe0e68723ebbfe00d98d1e31bee6fc15c008d5138ff3`.
  It was deployed through the production OTA and booted from `ota_0`.
- OV5647 live verification on 0.2.19: detected chip ID `0x5647`, ready at
  800x1280, a 30-frame steady run measured neutral luma97.79-98.58
  (range0.793), R/G range0.00227, B/G range0.00222 and JPEG245.6-247.3KB.
  Gain settled near608/1023, exposure1554/1729,
  `good_luma_threshold=90.19`, `skipped_low_luma_frames=0`; the stability
  command passed all absolute/range gates. The first post-OTA sample was a
  transitional68.6-luma frame, followed by29 stable frames.
- At `0.2.19`, IMX477 support was compile-only and not yet hardware-verified.

Version `0.2.28` makes the installed Arducam B0271 IMX477 live:

- Raised `espressif/esp_video` to `2.4.1` and the local GPL-2.0-only driver's
  `espressif/esp_cam_sensor` dependency to `2.4.0` while retaining ESP-IDF
  `5.5.4`. OV5647 stays on MMAP; IMX477 uses a contiguous 256-byte-aligned
  PSRAM arena with three RGB565 USERPTR buffers. Warm-up and capture requeues
  restore the pointer and length selected by the dequeued buffer index.
- IMX477 startup explicitly disables the sensor test pattern on every mode
  selection. This prevents a colour-bar pattern from an earlier diagnostic
  firmware from surviving an OTA reset while the camera remains powered.
- The signed `0.2.28` image is `1,026,240` bytes, SHA-256
  `dd09c067790a8c8d2987427e6c940118eaaa544bff2202f59b07c46f351a97ce`.
  It was deployed through the production Pi OTA and booted `ota_0`.
- Live `/camera/status` reports `IMX477`, chip ID `1143`, `ready`,
  `1920x1520`, JPEG quality `80`, low-luma guard off and an advancing encoded
  frame count. Ten consecutive direct requests returned valid `1920x1520`
  RGB JPEGs of `364,853-366,758` bytes; the first image showed the bed and its
  mounted hardware, not a test pattern.
- The deployed Pi `/api/v1/still` route returned an unchanged `1920x1520`
  JPEG. Its `/api/v1/stream` route returned eight decodable `960x760`
  transcoded frames in a four-second local sample (about `157 KB/s`). This
  verifies the camera endpoint and Pi monitoring adapter, not an end-to-end
  phone/Tailscale throughput benchmark.
- Focus, lens distortion/intrinsics, exposure and white balance, field
  coverage at bed height, metrology cadence and sustained thermal/bandwidth
  margin remain qualification work. The OV5647 path remains compiled but was
  not re-tested after the camera swap.

The raw live-capture procedure and measurements are in the
[2026-12-28 IMX477 lab note](../../docs/report/lab-notes/2026-12-28-imx477-live-capture.md)
and [RPSW-20261228-001](../../docs/changes/rp23cnc-software/2026/2026-12-28-imx477-compatible-stack-live-capture.md).

Version `0.2.29` removes the IMX477 sensor mirror:

- `CONFIG_CAMERA_IMX477_HMIRROR` and VFLIP are both unset, so printed text has
  correct left/right chirality in direct ESP32 and Pi stills. The signed
  `0.2.29` image is `1,026,240` bytes, SHA-256
  `ea8613e2c83e5a2eee21f55a6a8c46c7903567d0ca0bb551a3a658207c11adf9`.
- Raw `1920x1520` frames remain landscape and are rotated 90°
  counter-clockwise relative to the operator portrait frame because the
  sensor is mounted sideways. The desktop HMI applies a clockwise 90°
  presentation rotation and no reflection. The raw API bytes remain
  unmirrored for calibration.
- Evidence: `RPSW-20261228-002`, `WSW-20261228-001` on `v2/csharp-desktop`,
  and
  [2026-12-28 IMX477 unmirrored raw](../../docs/report/lab-notes/2026-12-28-imx477-unmirrored-raw.md).

Build and hardware verification results are recorded in the
[2026-12-23 ESP32-P4 Ethernet and OTA foundation change note](../../docs/changes/rp23cnc-software/2026/2026-12-23-esp32p4-ethernet-ota-foundation.md).
The repository status, verification evidence, and remaining risks are
authoritative there and in the
[laboratory note](../../docs/report/lab-notes/2026-12-23-esp32p4-ethernet-ota-foundation.md).

## Build and first installation

ESP-IDF v5.5.4 is the tested toolchain. The project embeds
`main/ota_public_key.pem`; the matching private key stays outside the
repository.

```powershell
. "$env:USERPROFILE\.espressif\esp-idf-v5.5.4\export.ps1"
Set-Location firmware\esp32p4_eth
idf.py set-target esp32p4
idf.py build
```

On the first installation, preserve the complete factory flash before erasing
it. The first flash changes the partition table, so do not rely on the old
factory `otadata` area being empty.

```powershell
idf.py -p COM7 erase-flash
idf.py -p COM7 flash
idf.py -p COM7 monitor
```

The board enumerates through its CH343 USB-to-UART bridge as `COM7` on the
current workstation. USB-C is only the provisioning and recovery path in the
final installation.

## Network behavior

The endpoint uses:

| Property | Value |
|---|---|
| Address | `10.10.10.3` |
| Netmask | `255.255.255.0` |
| Gateway | `10.10.10.1` |
| HTTP | TCP port 80 |
| Hostname | `xytheta-esp32p4` |

The planned PI4 address is `10.10.10.1`; the RP23CNC remains at
`10.10.10.2`. Same-subnet traffic does not require the gateway to answer, but
the PI4 should own `.1` in the finished network.

`GET /health` returns application version, uptime, Ethernet link/speed/duplex,
MAC and IPv4 configuration, and OTA state:

```bash
curl http://10.10.10.3/health
```

When the camera is ready, `GET /camera/frame.jpg` waits for a completed V4L2
frame, encodes it with the ESP32-P4 hardware JPEG engine, and returns one
`image/jpeg`. `GET /camera/status` reports dimensions, quality, encoded-frame
count, and initialization detail. Camera errors do not fail the network or OTA
services.

There is no automatic update polling. The PI4 or an operator explicitly starts
each update check.

## Signed OTA releases

The signer uses ECDSA P-256. `tools/ota_release.py sign` signs a canonical
description containing the schema, monotonic numeric version, filename, byte
length, and SHA-256 digest. It also checks that the version embedded in the
ESP-IDF application descriptor matches the requested release version.

The firmware accepts only:

- a schema-1 manifest signed by the embedded public key;
- a filename under the fixed PI4 manifest directory;
- an image no larger than one OTA slot;
- a version numerically newer than the running image;
- exactly the signed byte count and SHA-256.

The fixed manifest URL is
`http://10.10.10.1:8080/xytheta-esp32p4/manifest.json`. The signed-image scheme
authenticates firmware even though the private plotter LAN uses plain HTTP.
The HTTP transport is not confidential, and physical serial access can still
overwrite an unsecured-boot device.

On the development PC:

```powershell
python tools\ota_release.py sign `
  --image firmware\esp32p4_eth\build\xytheta_esp32p4_eth.bin `
  --version 0.1.1 `
  --private-key "$env:USERPROFILE\.config\xytheta\esp32p4-ota\signing-key.pem" `
  --output-dir release\xytheta-esp32p4
python tools\ota_release.py verify `
  --manifest release\xytheta-esp32p4\manifest.json `
  --public-key firmware\esp32p4_eth\main\ota_public_key.pem `
  --image-dir release\xytheta-esp32p4
```

For the next release, increase `version.txt`, rebuild, sign with the same new
version, and publish only the resulting two files. Never regenerate the key
pair for an existing fleet: changed public keys require a serial installation.
Back up the private key securely and do not commit it. The PI4 only needs the
signed `manifest.json` and `.bin`; keeping the private key on the development
workstation is preferable.

## PI4 release server

Configure the PI4 Ethernet interface as `10.10.10.1/24`; use its actual
NetworkManager connection name rather than copying a guessed interface name.
Copies of the service unit and the release directory are deliberately separate
from the private signing key.

```bash
sudo install -d -m 0755 /var/lib/xytheta-esp32p4-ota/xytheta-esp32p4
sudo install -m 0644 firmware/esp32p4_eth/pi/xytheta-esp32p4-ota.service \
  /etc/systemd/system/xytheta-esp32p4-ota.service
sudo systemctl daemon-reload
sudo systemctl enable --now xytheta-esp32p4-ota.service
```

Publish the binary before its manifest so a reader never sees a manifest for a
file that has not arrived:

```bash
sudo install -m 0644 release/xytheta-esp32p4/xytheta-esp32p4-eth.bin \
  /var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/xytheta-esp32p4-eth.bin
sudo install -m 0644 release/xytheta-esp32p4/manifest.json \
  /var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/manifest.json.new
sudo mv /var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/manifest.json.new \
  /var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/manifest.json
```

Trigger a check and inspect progress:

```bash
curl -fsS -X POST http://10.10.10.3/ota/check
curl -fsS http://10.10.10.3/ota/status
```

The ESP32 downloads into the inactive slot, verifies the digest, updates
`otadata`, and restarts. The bootloader initially marks the new application
pending verification. The application cancels automatic rollback only after
Ethernet, OTA task, and HTTP service all start. A crash, failed service start,
or watchdog reset before confirmation returns control to the previous slot.

## Source layout

| Path | Responsibility |
|---|---|
| `main/network.c` | ESP32 EMAC, IP101 PHY, static IPv4, link status |
| `main/http_service.c` | Health and OTA control HTTP routes |
| `main/ota_service.c` | Manifest parsing, signature/hash verification, dual-slot update |
| `main/camera_service.c` | SCCB sensor selection, MIPI-CSI/ISP capture, PSRAM frame buffers and hardware JPEG |
| `main/app_main.c` | Boot sequence and rollback confirmation boundary |
| `partitions.csv` | Two 8 MiB OTA slots in onboard flash |
| `pi/xytheta-esp32p4-ota.service` | Read-only PI4 release HTTP service |
| `../../tools/ota_release.py` | Key generation, signing, and release verification |

The firmware currently provides the transport-level camera endpoint and
hardware-JPEG still/preview source. Post-print pose capture, archived
metrology packaging and calibration are separate Pi/Windows responsibilities.
