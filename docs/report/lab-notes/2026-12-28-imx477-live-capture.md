# Lab Note: 2026-12-28 - IMX477 live capture on the ESP32-P4 endpoint

## Objective

Determine whether the installed Arducam B0271 IMX477 can operate with the
ESP32-P4 camera firmware and deliver live frames through the existing network
and Pi monitoring routes.

## Configuration

- Device: UeeKKoo/Waveshare ESP32-P4 PoE Ethernet board, ESP32-P4 rev v3.2,
  32 MB PSRAM, 32 MB flash.
- Camera: Arducam B0271 IMX477 M12, SCCB `0x1a`, chip ID `0x0477`, installed
  with the owner-reported correct 15-pin FPC connection.
- Endpoint: `10.10.10.3`, static Ethernet, PoE through the plotter switch.
- Pi host: `rpi4-hmi.tail9c7564.ts.net`; deployed camera adapter at
  `127.0.0.1:8768`.
- Firmware: ESP-IDF `5.5.4`, `esp_video 2.4.1`, `esp_cam_sensor 2.4.0`,
  `esp_ipa 2.3.0`, `esp_h264 1.3.8`; signed application version `0.2.28`.
- Release image: `1,026,240` bytes, SHA-256
  `dd09c067790a8c8d2987427e6c940118eaaa544bff2202f59b07c46f351a97ce`.
- Camera output: IMX477 `1920x1520` RAW10, 2x2-binned mode, ISP RGB565,
  hardware JPEG quality `80`.

## Code, commands, and configuration used

Source: `firmware/esp32p4_eth` at the `RPSW-20261228-001` working revision.

```powershell
$idfRoot="$env:USERPROFILE\.espressif\esp-idf-v5.5.4"
$idfPy="$env:USERPROFILE\.espressif\python_env\idf5.5_py3.13_env\Scripts\python.exe"
$env:IDF_PATH=$idfRoot
$env:IDF_PYTHON_ENV_PATH="$env:USERPROFILE\.espressif\python_env\idf5.5_py3.13_env"
$env:ESP_ROM_ELF_DIR="$env:USERPROFILE\.espressif\tools\esp-rom-elfs\20241011\"
Set-Location firmware\esp32p4_eth
& $idfPy "$idfRoot\tools\idf.py" build

& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" tools\ota_release.py sign `
  --image firmware\esp32p4_eth\build\xytheta_esp32p4_eth.bin `
  --version 0.2.28 `
  --private-key "$env:USERPROFILE\.config\xytheta\esp32p4-ota\signing-key.pem" `
  --output-dir release\xytheta-esp32p4
```

The signed binary and manifest were copied to the Pi release directory in
binary-before-manifest order and update was triggered with:

```text
curl -fsS -X POST http://10.10.10.3/ota/check
```

Endpoint and Pi verification commands:

```bash
curl -fsS http://10.10.10.3/health
curl -fsS http://10.10.10.3/camera/status

for i in 01 02 03 04 05 06 07 08 09 10; do
  curl -fsS --max-time 30 \
    -o "/tmp/imx477-stability-$i.jpg" \
    http://10.10.10.3/camera/frame.jpg
done

curl -fsS --max-time 30 \
  -o /tmp/imx477-pi-still.jpg \
  http://127.0.0.1:8768/api/v1/still

curl -sS --max-time 4 \
  -D /tmp/imx477-pi-stream.headers \
  -o /tmp/imx477-pi-stream.bin \
  http://127.0.0.1:8768/api/v1/stream
```

## Procedure

1. Read `/health` and `/camera/status` after the signed OTA reset.
2. Request `/camera/frame.jpg` directly from the ESP32 and inspect the JPEG
   header and bytes.
3. Request ten successive full-resolution frames, validate each with
   `file`/Pillow, and compute per-frame mean R/G/B statistics.
4. Request the unchanged full-resolution still through the Pi adapter.
5. Capture four seconds of the Pi preview stream and decode each multipart
   JPEG to verify dimensions and stability.

## Results

After OTA, `/health` reported version `0.2.28`, Ethernet link up at 100 Mbps
full duplex, and camera state `ready`. `/camera/status` reported:

```json
{
  "state": "ready",
  "ready": true,
  "detail": "capture ready",
  "sensor": "IMX477",
  "sensor_chip_id": 1143,
  "low_luma_guard_enabled": false,
  "width": 1920,
  "height": 1520,
  "jpeg_quality": 80,
  "frames_encoded": 0,
  "last_jpeg_bytes": 0
}
```

The first direct JPEG was valid baseline RGB `1920x1520`, `364,310` bytes,
SHA-256
`1f31ef34e7bd48ad7b7d1ec747d47ebd76f747a76ffb85ea802feed812b9f86b`.

The ten-frame run produced unique hashes and valid `1920x1520` RGB JPEGs:

```text
bytes: 365736, 364853, 366502, 365928, 366144,
       366203, 366339, 366453, 366218, 366758
mean R: 33.53, 33.30, 33.65, 33.59, 33.82,
        33.71, 33.74, 33.90, 33.72, 33.81
mean G: 78.39, 77.99, 78.71, 78.69, 79.02,
        78.91, 78.88, 79.15, 78.94, 79.01
mean B: 55.82, 55.40, 56.02, 56.01, 56.32,
        56.25, 56.22, 56.45, 56.23, 56.33
frames_encoded after run: 11
```

The Pi `/api/v1/still` route returned valid `1920x1520` RGB JPEG,
`367,348` bytes, SHA-256
`856b9dd90c96fac0e13e5384fb8d9c971988bcbbb632a49596ea27542b126512`.

The preview response advertised `multipart/x-mixed-replace`,
`X-Camera-Preview-Transcoded: 1`, max edge `960` and JPEG quality `75`.
Four seconds contained eight decodable `960x760` RGB JPEGs totaling `627,791`
bytes, about `157 KB/s` on Pi loopback. The last seven frame means were
stable within R `32.92-33.10`, G `77.08-77.33`, B `54.78-55.00`; the first
frame was slightly higher at R `33.87`, G `78.82`, B `56.13`.

## Difficulties and corrective actions

- Firmware `0.2.19` detected the IMX477 and reported stream-on, but completed
  no frames because the port used the older `esp_video 2.2.0` stack. Upgrading
  to `esp_video 2.4.1` with `esp_cam_sensor 2.4.0` made frames complete.
- Firmware `0.2.25`/`0.2.26` failed after stream-on because the warm-up loop
  requeued USERPTR buffers without restoring `m.userptr` and `length`.
  Firmware `0.2.27` restored the selected buffer pointer/length on every
  requeue and reached `ready`, but the image was a neon diagnostic pattern.
- The IMX477 had retained its colour-bar test pattern across the software
  reset while continuously powered. Firmware `0.2.28` writes `0x0600 = 0`
  during every mode selection; the repeat result is the live bed image and
  ten valid captures above.

## Interpretation

The installed camera and ESP32-P4 now have a live, working capture stack at
the configured full resolution. The existing ESP32 JPEG endpoint, Pi
full-resolution still proxy and downscaled preview route can all consume the
IMX477 frame without changes to their HTTP contracts.

This result proves capture, ISP conversion, hardware JPEG, PSRAM buffer use,
and basic short-run stability. It does not qualify focus, distortion,
exposure/white balance, field coverage, measurement cadence or long-run
thermal/bandwidth margin.

## Decisions and next action

Use firmware `0.2.28` or newer for the installed IMX477. Continue with the
guided camera bring-up gates against the mounted camera, then install the
fiducial ring before beginning optical calibration and covariance collection.
See `RPSW-20261228-001`.
