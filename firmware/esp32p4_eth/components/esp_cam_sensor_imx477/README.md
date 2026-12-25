# IMX477 sensor component for the XYtheta ESP32-P4 endpoint

This is a local, non-registry port of the standalone IMX477 component from
[`dwilson2547/esp32-p4-camera`](https://github.com/dwilson2547/esp32-p4-camera),
commit `ac2ff97b114d9f2f240554378e3d149e49b9d1a0`.

Only the sensor component is vendored; none of that project's display,
microSD or application code is included. The driver is **GPL-2.0-only** because
its register tables derive from the Linux IMX477 driver. See `LICENSE.md`,
`LICENSE-GPL-2.0.txt` and the source-file notices.

## Hardware scope

- Sony IMX477 / Raspberry Pi HQ-compatible M12 module, I2C SCCB address `0x1a`,
  chip ID `0x0477`.
- Two-lane 24 MHz MIPI-CSI input.
- Primary ISP mode: `1920x1520 RAW10`, 2x2 binned full field, nominally 38 fps.
- A full-resolution `4056x3040 RAW10` mode is present for raw experiments; it
  is not an ISP/JPEG production mode because the width exceeds the P4 ISP
  limit.

## Local integration changes

- Declares compatibility with the repository's installed
  `espressif/esp_cam_sensor 2.2.x` / ESP-IDF 5.5.4 rather than the upstream
  project's newer stack.
- Registers `cfg/imx477_default.json` with the ESP-IPA build when
  `CONFIG_CAMERA_IMX477` is enabled.
- Keeps the upstream linker-section auto-detect registration and both OV5647
  and IMX477 enabled so `esp_video_init` can select whichever sensor answers.

The sensor has not yet been fitted, detected or calibrated on this machine.
Compile evidence is not hardware bring-up evidence.
