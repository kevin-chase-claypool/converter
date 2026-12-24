# Camera monitor frame-rate measurement: 100 ms poll interval

- Date: 2026-12-24
- Test ID: CAM-RATE-100MS
- Camera firmware: ESP32-P4 `xytheta-esp32p4-eth` 0.2.8, running `ota_1`
- Camera output: OV5647 800x1280 hardware JPEG, quality 80
- Pi service: `xytheta-camera.service` PID `6921`, active, `NRestarts=0`
- Related: `RPSW-20261224-002`, `RPSW-20261223-006`, `RPSW-20261224-001`
- Authority boundary: read-only camera status; no motion command

## Configuration change

Before:

```text
/etc/converter-v2/camera.env
CAMERA_STREAM_POLL_INTERVAL_MS=1000
```

After:

```text
/etc/converter-v2/camera.env
CAMERA_STREAM_POLL_INTERVAL_MS=100
```

Backup:
`/var/backups/xytheta-camera-stream-rate-20261224T215031Z/camera.env`.
Command sequence on RPI4-HMI:

```bash
sudo systemctl restart xytheta-camera.service
curl -fsS http://127.0.0.1:8768/api/v1/status
```

Converter's embedded monitor was reloaded to establish the browser stream.
The HMI proxy `/api/camera/status` reported `Streaming`, fresh, 800x1280, no
error. The Pi adapter status reported the same Streaming state.

## Direct upstream capacity

Before changing the adapter interval, a read-only Pi-to-ESP32 loop requested
`http://10.10.10.3/camera/frame.jpg` as fast as each request completed:

```text
requests_in_5s=74
frames_encoded before=151, after=229
frame time_total=0.039257s size=300721
frame time_total=0.083613s size=180645
frame time_total=0.054409s size=302658
```

That is about **14.8 fps** and establishes the practical ceiling of the
firmware's serialized single-JPEG path. The simultaneous existing one-frame-
per-second monitor explains the remainder of the counter increase.

## Delivered active-monitor cadence

After restart and monitor reload, `/camera/status` on the ESP32 was sampled
eight times while Converter's embedded monitor was the active stream client:

| UTC sample | `frames_encoded` | `last_jpeg_bytes` |
|---|---:|---:|
| 21:50:50.648 | 435 | 180,209 |
| 21:50:51.994 | 445 | 300,969 |
| 21:50:53.334 | 455 | 300,060 |
| 21:50:54.681 | 465 | 300,033 |
| 21:50:56.114 | 476 | 300,369 |
| 21:50:57.473 | 486 | 299,801 |
| 21:50:58.828 | 496 | 180,327 |
| 21:51:00.203 | 506 | 180,385 |

Elapsed: 9.556 s. Frames: **71**. Delivered rate: **7.43 fps**.
Successive intervals delivered 10-11 frames per 1.34-1.43 s, or
7.27-7.68 fps. The remaining time per frame over the 100 ms sleep is the
upstream request, JPEG transfer and multipart relay.

## Limits

This measured one active monitor client. The adapter permits two; each client
independently polls the firmware's guarded capture path. No long-duration
dual-client, thermal, mobile-WAN or reconnection soak was performed.
