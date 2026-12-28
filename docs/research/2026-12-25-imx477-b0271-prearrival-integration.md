# Arducam B0271 IMX477 pre-arrival integration map

- Date: 2026-12-25
- Camera: Arducam mini IMX477, Amazon `B0B1MN721K`, model B0271
- Status: installed and live in firmware `0.2.29`; detection, unmirrored raw
  output, ISP, hardware JPEG and direct/Pi still delivery verified. Optical
  and metrology qualification remain open.

## Post-arrival verification (2026-12-28)

- The earlier compile-only port targeted `esp_video 2.2.0`; it detected the
  sensor and accepted stream-on but completed no MIPI frames.
- Firmware `0.2.28` uses `esp_video 2.4.1` with `esp_cam_sensor 2.4.0` on
  ESP-IDF `5.5.4`, a contiguous PSRAM USERPTR arena and explicit sensor
  test-pattern disable. `/camera/status` reports `IMX477`, chip ID `0x0477`,
  `ready`, `1920x1520`, JPEG quality `80`, and an advancing frame count.
- Ten consecutive direct requests returned decodable `1920x1520` RGB JPEGs
  of `364,853-366,758` bytes. The first live frame showed the mounted bed
  scene. Pi `/api/v1/still` returned the unchanged full frame, and the Pi
  preview route returned eight `960x760` frames in a four-second local
  sample.
- Evidence: `RPSW-20261228-001` and
  [`2026-12-28-imx477-live-capture.md`](../report/lab-notes/2026-12-28-imx477-live-capture.md).
- Orientation correction `0.2.29`: sensor HMIRROR/VFLIP are unset. The camera
  module was then physically rolled 90° counter-clockwise, giving upright
  unmirrored landscape raw pixels. Desktop HMI change `WSW-20261228-002`
  supersedes the earlier clockwise correction and displays the frame directly.
  Evidence: `RPSW-20261228-002`, `HW-20261228-001`, and
  [`2026-12-28-imx477-ccw90-safe-height.md`](../report/lab-notes/2026-12-28-imx477-ccw90-safe-height.md).

## Known hardware

- Sony IMX477,1/2.3-inch,4056x3040 maximum,1.55um pixels.
- 2-lane MIPI CSI-2, I2C/SCCB address0x1a, chip ID0x0477.
- 3.9mm M12 lens,75° horizontal FOV,F2.8,manual focus.
- 25x24mm board, listing includes150mm15-pin-to-22-pin and80mm22-pin FPC.
- Current ESP32-P4 endpoint: GPIO7/8 SCCB,I2C100kHz after integration;
  static Ethernet/OTA unchanged.

## Software foundation originally staged (now upgraded)

- Local GPL-2.0-only `esp_cam_sensor_imx477` component derived from community
  commit `ac2ff97b114d9f2f240554378e3d149e49b9d1a0`, adapted to existing
  ESP-IDF5.5.4/esp_cam_sensor2.2.0.
- IMX477 primary mode1920x1520 RAW10,2x2-binned full field,~38fps.
- IMX477 IPA JSON registered and present in generated firmware configuration.
- Both OV5647 and IMX477 detect functions in ELF; runtime camera service
  probes both addresses and records `sensor`/`sensor_chip_id`.
- OV5647 register tuning/readback/low-luma guard are skipped for IMX477.
- Firmware0.2.19 deployed through signed OTA. Existing OV5647 is detected and
  passes the30-frame brightness/color gate.

## Arrival bring-up order

1. Power down; inspect the included FPC orientation/pin count and ESP32 CSI
   connector. Do not force the22-pin end into the15-pin board connector.
2. Fit the IMX477 module; boot0.2.19; query `/camera/status`.
   Acceptance: sensor=`IMX477`, chip ID=`0x0477`, ready, expected1920x1520
   after ISP, no OV register diagnostics/low-luma flag.
3. Capture one still; verify orientation, color, exposure and JPEG. Hardware
   JPEG expected near480KB only after measured quality; do not assume.
4. Watch allocation: three MMAP frame buffers are about17.5MB; JPEG output
   about4.4MB; PSRAM32MB. If ENOMEM/fragmentation occurs, implement the
   driver-proven contiguous USERPTR PSRAM arena.
5. Measure luma/color stability with the stability tool. Its generic pixel
   metrics apply, but thresholds/tuning must be measured for IMX477; no OV
   guard is enabled.
6. Measure focus/FOV at the installed height, camera intrinsics/distortion,
   bed-plane homography and pixels/mm. Confirm western fiducials and bed
   centroid can be observed through the planned rotation schedule.
7. Measure directional uncertainty from repeated tag corners (or the
   detector's subpixel covariance) and propagate it with
   `camera_model.propagate_pixel_covariance_to_plane` into
   `FiducialObservation.covariance_mm2`. Verify that covariance-weighted ring
   fits agree with observed repeatability; keep scalar fallback if the
   measured covariance is not trustworthy.
8. Commission the B00-B19 ring and recheck A-D as independent points. Keep
   any A-D checkpoint advisory rather than feeding it into the ring fit.

## Remaining unverified risks

- Detection, framing, PSRAM/JPEG operation and live delivery are verified;
  focus, lens distortion/intrinsics, exposure and white-balance quality,
  field coverage at bed height and metrology cadence still require the
  guided bring-up gates.
- GPL-2.0-only driver means combined firmware distribution must preserve the
  licence/source notices and GPL obligations.
- Short-run direct capture and Pi-loopback preview are measured; sustained
  thermal, long-duration Ethernet/stream and end-to-end phone/Tailscale
  margin remain open.
- Optical coverage/scale cannot be inferred solely from the listed `75°H`;
  verify on the actual mounted geometry and remove lens distortion in
  calibration.
