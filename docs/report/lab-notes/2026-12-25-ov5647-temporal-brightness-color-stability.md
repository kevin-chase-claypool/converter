# OV5647 temporal brightness/color stability diagnosis

- Date: 2026-12-25
- Camera: Waveshare OV5647, 800x1280 RAW8 50 fps, hardware JPEG quality 80
- Path: ESP32-P4 10.10.10.3 -> PI4 `xytheta-camera.service` ->
  Tailscale HMI still/stream
- Firmware before: 0.2.10; exploratory 0.2.11-0.2.15; deployed candidate 0.2.16
- Result: fault reproduced; intermediate mitigations failed; 0.2.19
  dual-sensor startup restored bright frames and passed the 30-frame gate
- Change: `RPSW-20261225-001`

## Symptom and first numeric loop

The operator supplied three screenshots of the live camera card and reported
that color blinked erratically. Their cropped neutral-scene measurements
already showed the same color ratios but different exposure levels; the
second capture was visibly darker.

The repeatable live check is:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  tools\camera_color_stability.py `
  --still-url https://rpi4-hmi.tail9c7564.ts.net/api/camera/still `
  --samples 30 --interval-seconds 0.08 --verbose
```

Before any fix this command exited 1:

```text
neutral_luma_min=62.9963  neutral_luma_max=98.9712  range=35.9749
red_green_ratio_range=0.026887
blue_green_ratio_range=0.040369
jpeg_bytes_min=180071  jpeg_bytes_max=322218
```

The 30 rows visibly alternated around 96-99/255 and 63/255. The same pattern
occurred through direct Pi-to-ESP32 requests, so the proxy was not generating
the brightness change.

## Register trace

A direct Pi request loop correlated each JPEG with the rolling status fields:

```text
00 bytes=180439 exp=1554 gain= 992 neutralY=63.61
01 bytes=312854 exp=1554 gain= 544 neutralY=96.27
02 bytes=181082 exp=1554 gain=1023 neutralY=63.32
03 bytes=320632 exp=1554 gain= 992 neutralY=98.54
04 bytes=311729 exp=1554 gain= 544 neutralY=96.33
05 bytes=181219 exp=1554 gain=1023 neutralY=63.30
```

Exposure stayed at 1554 lines while the autonomous loop moved near its gain
ceiling; every third delivered state was a dark frame. JPEG size and decoded
neutral-scene luma gave independent, aligned classifications of good versus
spoiled frames.

## Exploratory firmware and rejected approaches

Signed OTA releases were deployed through the normal PI4 path at each step:

- 0.2.11: manually set `0x3503=3`, exposure 1554 lines, gain 0x0220. Result:
  perfectly steady but dark green (`Y≈30`, R/G≈0.35-0.78 depending gain).
- 0.2.12: manual mode with gain 0x03ff. Result: still dark green `Y≈29`,
  proving the status gain code alone did not describe the good automatic
  sensor state.
- 0.2.13: automatic mode with max gain 0x0220. Result: stable `~102 KB`,
  under-exposed.
- 0.2.14: automatic mode with max gain 0x03e0. Result: stable `~167 KB`,
  still dark green `Y≈28`, R/G≈0.75, B/G≈0.52.
- 0.2.15: restored automatic ceilings 0x03ff plus a low-luma frame guard.
  Result: the manual-testing state remained latched across OTA reboot; every
  raw buffer measured 29-30 luma, threshold 72, and 11/12 buffers were
  rejected per request.
- 0.2.16: added explicit `0x3503=0` startup request. OTA reboot alone still
  did not clear the latched sensor state; a physical PoE cycle is pending.
- 0.2.17: bounded the warm-up luma reference at110 and decayed it after eight
  consecutive rejections so a single 155-luma transient cannot pin the
  threshold at127. Still only dark frames.
- 0.2.18: removed the explicit `0x3503=0` write so startup matches the
  previously working automatic configuration apart from the capture filter.
  Still only dark frames.

The failed approaches are useful: the OV5647 automatic response depends on
internal state beyond the four register values previously logged. Entering
manual mode or lowering max-gain ceiling values is not a valid stabilization
strategy on this mounted camera.

## Deployed mitigation for 0.2.16

`camera_service.c` now samples RGB565 pixels from each dequeued buffer before
JPEG encoding. Warm-up establishes a high-luma reference. A frame is accepted
when its mean luma is at least the larger of 72/255 or 82 % of that reference.
Up to 12 buffers may be rejected before encoding, with each rejection counted
and exposed in `/camera/status`.

New status fields:

- `aec_agc_control` (register 0x3503; 0 means automatic)
- `last_frame_mean_luma`
- `good_luma_threshold`
- `skipped_low_luma_frames`

The signed 0.2.16 image is 1,001,920 bytes, SHA-256
`22fe413e7179078e9fdef4ff8093257c3275e6f1718ead3902f000a0c3b41c4f`.
After OTA the ESP32 reported version 0.2.16, Ethernet 100 Mb/s full duplex,
and camera ready from `ota_1`.

The operator completed the physical PoE power cycle. ESP32 uptime reset and
version0.2.16 booted, but 30 HMI samples were stable only in the dark fallback
state:

```text
neutral_bed_luma=31.64..31.84  range=0.2050
R/G=1.1187..1.1344             range=0.0157
B/G=0.8590..0.8796             range=0.0206
JPEG=179500..180740 bytes
exposure=1554/1729   gain=1023/1023   aec_agc_control=0
last_frame_mean_luma=29.3   threshold=127.1   skipped_low_luma_frames=411
```

The temporal range gates were green, but the frame was visibly dark and
unusable; this exposed that the original range-only tool was insufficient. A
72/255 absolute minimum-luma gate was added so this dark fallback now fails
instead of reporting success. Room lights were confirmed on. Deploying0.2.17
bounded the reference but still measured27-29 for every buffer;0.2.18 removed
`0x3503=0` and still returned163,255-byte dark frames with luma27 and gain
1023.

### 0.2.19 recovery and passed gate

Version0.2.19 added SCCB chip-ID detection before video initialization and
built OV5647 and IMX477 auto-detect paths together. After signed OTA and boot,
the existing sensor was detected as OV5647 chip ID0x5647 and returned to the
bright automatic state. A first burst began with one transitional frame
(neutralY68.60, gain608); a second full30-sample run measured:

```text
neutral_bed_luma=97.7878..98.5804  range=0.7926
R/G range=0.002266
B/G range=0.002224
JPEG=245595..247347 bytes
exposure=1554/1729   gain=608/1023   aec_agc_control=0
last_frame_mean_luma=109.89   threshold=90.19   skipped=0
```

All four gates (absolute minimum luma, luma range, R/G range, B/G range)
passed. The temporal blinking defect is verified fixed on the existing OV5647
in0.2.19. Calibration scripts should still discard the initial settling burst.

The IMX477 replacement support compiled in0.2.19 is hardware-untested; its
arrival/commissioning is tracked separately.

## Authority

This is read-only camera monitoring and quality gating. It issues no motion,
does not change P100 or bed compensation, and does not grant metrology or
reconciliation authority. A clean stable image is a prerequisite for later
camera calibration, not a calibration result.
