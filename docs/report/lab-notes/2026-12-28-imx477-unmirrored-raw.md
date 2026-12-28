# Lab Note: 2026-12-28 - Unmirror the IMX477 raw frame

## Objective

Determine whether reversed printed text originated in the ESP32 IMX477 source
or only in the desktop HMI rotation, then establish correct chirality at the
capture source.

## Configuration

- Sensor: Arducam B0271 IMX477 at SCCB `0x1a`, chip ID `0x0477`, mounted
  sideways on the fixed west-side camera bracket.
- Firmware before test: signed `0.2.28`,
  `CONFIG_CAMERA_IMX477_HMIRROR=y`, VFLIP unset.
- Firmware under test: signed `0.2.29`, both HMIRROR and VFLIP unset.
- Output: unmirrored sensor-aligned `1920x1520` landscape JPEG, quality 80.
- Reference: printed "Tombow ABT" chart on the bed and the A-axis motor at
  lower-left/SW in the operator portrait view.

## Code, commands, and configuration used

Configuration change in `firmware/esp32p4_eth/sdkconfig.defaults` and the
active `sdkconfig`:

```text
# CONFIG_CAMERA_IMX477_HMIRROR is not set
# CONFIG_CAMERA_IMX477_VFLIP is not set
```

Build, sign and verification:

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
  --version 0.2.29 `
  --private-key "$env:USERPROFILE\.config\xytheta\esp32p4-ota\signing-key.pem" `
  --output-dir release\xytheta-esp32p4
```

Capture:

```bash
curl -fsS http://10.10.10.3/health
curl -fsS http://10.10.10.3/camera/status
curl -fsS --max-time 20 \
  -o /tmp/imx477-unmirrored.jpg \
  http://10.10.10.3/camera/frame.jpg
file /tmp/imx477-unmirrored.jpg
sha256sum /tmp/imx477-unmirrored.jpg
```

## Procedure

1. Capture and rotate the `0.2.28` raw frame in temporary analysis copies to
   identify the transform that puts printed text upright.
2. Disable the sensor HMIRROR, rebuild, sign, deploy through production OTA and
   verify health/status.
3. Capture `0.2.29` raw output directly from the ESP32 and inspect the printed
   words' chirality.
4. Deploy the paired HMI clockwise-quarter-turn presentation and render the
   live desktop camera stage in headless Chromium.

## Results

The pre-fix raw frame required both a horizontal reflection and a clockwise
quarter-turn to read correctly, proving the source itself was mirrored.
Applying only the old counter-clockwise HMI rotation produced reversed words
and placed the A-axis motor at lower-right.

Firmware `0.2.29` built and verified as `1,026,240` bytes, SHA-256
`ea8613e2c83e5a2eee21f55a6a8c46c7903567d0ca0bb551a3a658207c11adf9`.
After OTA the health endpoint reported `0.2.29`, 100 Mbps full-duplex
Ethernet and camera `ready`; camera status reported IMX477 chip `1143`,
`1920x1520`, quality `80`.

The raw proof image was a valid `1920x1520` JPEG of `318,916` bytes, SHA-256
`2c3dd04bcc0af24b407f2e7328febbeed841de359493832893879f733c9570e9`.
Its text had correct left/right reading and the A-axis motor was lower-right,
as expected for an unmirrored source rotated a quarter-turn away from the
operator portrait frame.

The paired HMI verification rendered `960x760` preview pixels and reported
transform `matrix(0, 1, -1, 0, -441.75, -349.719)` (clockwise 90°, no
reflection). The screenshot showed normal "Tombow ABT" text and the A-axis
motor at lower-left, matching the owner's accepted orientation reference.

## Difficulties and corrective actions

- The first corrective attempt removed the HMI rotation only. With sensor
  HMIRROR still enabled, that left raw words reversed and sideways.
- Adding a CSS mirror was rejected: it would correct lettering while leaving
  calibration pixels mirrored and putting the physical motor reference on the
  wrong side.
- Disabling sensor HMIRROR and rotating the unmirrored raw frame clockwise in
  the presentation layer resolved both references.

## Interpretation

Raw ESP32/Pi pixels now have correct optical chirality and are safe for future
calibration and vision work. They remain rotated 90° counter-clockwise
relative to the operator portrait frame; that is an extrinsic presentation
rotation, not a mirror.

## Decisions and next action

Keep HMIRROR and VFLIP disabled. Treat raw `1920x1520` frames as unmirrored
sensor-aligned landscape pixels and apply the documented clockwise quarter
turn only when displaying the operator portrait view. See
`RPSW-20261228-002` and `WSW-20261228-001`.
