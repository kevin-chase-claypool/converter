# OV5647 dark mounted frame: exposure and gain register readback

- Date: 2026-12-24
- Test ID: CAM-LOWLIGHT-0.2.10
- Firmware: 0.2.10, running from `ota_1` after fresh OTA reboot
- Camera: OV5647, 800x1280 RAW8, hardware JPEG quality 80
- Related: `RPSW-20261224-003`, `RPSW-20261224-001`
- Authority boundary: passive camera measurement; no motion command

## Observation

The HMI showed `Live MJPEG · Streaming` but almost no picture. The adapter
reported Streaming, fresh, endpoint `10.10.10.3:80`, 800x1280 and no error.
The operator could barely make out the blue tape. Raw stills confirmed that
this was not a UI failure.

Before diagnostic OTA:

| Check | Result |
|---|---|
| Raw JPEG luma mean | 4.95 / 255 |
| Luma range | 0-42 |
| p1 / p50 / p99 | 1 / 5 / 9 |
| JPEG size | 81,806 bytes |
| Five consecutive luma means | 4.93, 4.92, 4.97, 4.94, 4.95 |
| ESP32 frame counter before | 60,958, continuing to advance |
| ESP32 uptime | 8,320,660 ms |

An eight-times brightness enhancement showed only amplified colour noise; no
bed or tape geometry was recoverable in the raw debug view.

## Register readback

Firmware 0.2.10 reads the live sensor registers after dequeuing a frame and
reports:

```text
exposure_lines      1554   (register 0x3500..0x3502 = 0x6120, / 16)
max_exposure_lines  1729   (registers 0x3a14..0x3a15 = 0x06c1)
analog_gain         1023   (registers 0x350a..0x350b = 0x03ff)
max_gain            1023   (registers 0x3a18..0x3a19 = 0x03ff)
```

The same values were returned immediately after a fresh boot into0.2.10:

```json
{"state":"ready","ready":true,"detail":"capture ready",
 "width":800,"height":1280,"jpeg_quality":80,"frames_encoded":1,
 "last_jpeg_bytes":75567,"exposure_lines":1554,
 "max_exposure_lines":1729,"analog_gain":1023,"max_gain":1023}
```

After upgrade the raw HMI still measured RGB means5.15/4.92/1.78, luma mean
4.63, range0-47 and75,492 bytes. Thus analog gain is pinned at the maximum and
integration is already near the current maximum, yet almost no light reaches
the sensor. The dark frame is not a stale HMI image or a low ceiling left by
the vendor mode.

## Interpretation

For comparison, earlier frames under brighter illumination measured luma
64-100, with JPEGs174-304KB. The current camera is light-limited. Firmware
could trade frame rate for longer integration by extending vertical blanking,
but that does not add colour information or eliminate noise and would reduce
monitoring cadence and increase motion blur. No such long-exposure mode was
enabled in this test. Physical illumination is the direct corrective action;
an IR/visible lamp is not currently fitted.

## Resolution

The operator identified that another person had turned off the room light and
then turned it back on. With illumination restored, a fresh HMI still measured
RGB means 92.92/110.55/106.92 and luma mean **104.87**, range 1-249. Firmware
0.2.10 readback simultaneously changed from analog gain 1023 to **672 / 1023**
and `last_jpeg_bytes` from about 75 KB to **255,641 bytes**. This confirmed
both the light-starvation diagnosis and normal automatic exposure response.
The experimental slower-exposure build was discarded and never deployed; the
device remains on normal-rate 0.2.10.
