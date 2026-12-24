# OV5647 mounted-view brightness: firmware 0.2.8 exposure/gain ceilings

- Date: 2026-12-24
- Test ID: CAM-EXP-0.2.8
- Firmware: 0.2.7 before; signed 0.2.8 after, running from `ota_1`
- Camera: OV5647 MIPI-CSI, 800x1280 RAW8, hardware JPEG quality 80
- Endpoint: `10.10.10.3:80` through Pi camera adapter and Tailscale HMI
- Related: `RPSW-20261224-001`, `docs/changes/rp23cnc-software/2026/2026-12-24-restore-ov5647-exposure-and-gain-ceilings.md`
- Authority boundary: read-only camera measurement; no motion command

## Configuration and procedure

The camera was mounted facing the bed and the operator reported the image very
dim. One JPEG before the change was fetched through
`https://rpi4-hmi.tail9c7564.ts.net/api/camera/still`. Pillow decoded the RGB
image and counted an 8-bit luminance histogram (`L = RGB -> grayscale`).
Crop, focus, lighting, orientation, resolution, and JPEG quality were not
changed during this comparison.

The firmware change writes these OV5647 registers after `esp_video_init`:

```text
I2C address 0x36
0x3a14 <- 0x06    AEC max exposure high
0x3a15 <- 0xc1    AEC max exposure low  (0x06c1 = 1729 lines, VTS - 4)
0x3a18 <- 0x03    AGC max gain high
0x3a19 <- 0xff    AGC max gain low      (0x03ff)
```

Build/deploy commands used the user-local ESP-IDF 5.5.4 environment and
production signer:

```powershell
. "$env:USERPROFILE\.espressif\esp-idf-v5.5.4\export.ps1"
Set-Location firmware\esp32p4_eth
idf.py build
Set-Location ..\..
python tools\ota_release.py sign `
  --image firmware\esp32p4_eth\build\xytheta_esp32p4_eth.bin `
  --version 0.2.8 `
  --private-key "$env:USERPROFILE\.config\xytheta\esp32p4-ota\signing-key.pem" `
  --output-dir release\xytheta-esp32p4
python tools\ota_release.py verify `
  --manifest release\xytheta-esp32p4\manifest.json `
  --public-key firmware\esp32p4_eth\main\ota_public_key.pem `
  --image-dir release\xytheta-esp32p4
```

The signed binary was copied to `/var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/`
before the manifest was atomically renamed, then `POST /ota/check` queued the
update. The Pi4 backup is
`/var/backups/xytheta-esp32p4-ota-0.2.7-20261224T214456Z/`.

## Measurements

| Sample | Luma mean | Min-Max | p1 / p50 / p95 / p99 | Pixels below 16 | JPEG bytes |
|---|---:|---:|---|---:|---:|
| 0.2.7 before | 8.15 | 1-24 | 5 / 8 / 11 / 12 | 99.83% | 43,685 |
| 0.2.8 after-1 | 97.89 | 5-233 | 53 / 94 / 146 / 166 | 0% | 291,451 |
| 0.2.8 after-2 | 100.01 | 1-235 | 54 / 96 / 149 / 167 | 0% | 304,073 |
| 0.2.8 after-3 | 64.26 | 4-153 | 36 / 62 / 94 / 104 | 0% | 173,961 |
| 0.2.8 after-4 | 100.19 | 4-231 | 54 / 96 / 149 / 167 | 0% | 303,730 |

Sample SHA-256 prefixes: before `042c947f9533`; after
`1b30635b3387`, `5c9c4334fead`, `07785c8b2377`, `34b2a2512d02`.
All four after-files were 800x1280 valid RGB JPEGs with distinct content.

The signed 0.2.8 image is 1,000,192 bytes, SHA-256
`a2a5bc8566779c8a2cf0329860c12dac794146b64de851173764fe7abcf881d3`.
After OTA the device reported version 0.2.8 from `ota_1`, camera `ready`,
Ethernet 100 Mb/s full duplex, and 800x1280 quality80. After the Converter
monitor was reloaded, `/api/camera/status` reported `Streaming`, fresh, and the
ESP32 frame counter advanced 19 -> 20 -> 21 over successive one-second polls.

## Observation and limits

The mounted still is visibly a green textured bed surface with a clear blue
tape region after rotation. It is bright enough to monitor but noisy and
green-tinted; lighting, white balance, focus, and optical calibration remain
separate work. One of four post-upgrade samples was lower (64.26); a longer
stability/rate soak was not performed. No motion or controller-setting test
was part of this procedure.
