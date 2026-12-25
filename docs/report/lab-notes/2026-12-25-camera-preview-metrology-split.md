# Camera monitoring preview versus metrology still split

- Date: 2026-12-25
- Service: `xytheta-camera.service` on RPI4-HMI
- Upstream: ESP32-P4 camera firmware0.2.19, OV5647 800x1280
- Deployment: Pi adapter updated; `python3-pil11.1.0` installed
- Result: passed

## Procedure

1. Copied the actual installed adapter source from RPI4-HMI as the patch base;
   the v2 worktree source was older than the deployed single-JPEG polling
   adapter.
2. Added preview-only Pillow downscale/re-encode to the polled JPEG branch.
3. Installed `python3-pil`11.1.0 on the Pi with apt.
4. Backed up the installed adapter, atomically installed the updated service,
   set preview env values and restarted only `xytheta-camera.service`.
5. Measured `/api/v1/still` and ten `/api/v1/stream` frames through the
   Tailscale HMI, decoding each frame to confirm real dimensions.

## Results

```text
service state: active
preview env: enabled=true max_edge=960 quality=75 interval_ms=250
metrology still: 246754 bytes, JPEG 800x1280
preview frames: 600x960
preview bytes: 91732, 91929, 92277, 91732, 91808, 91881, 92120, 92154,
               92178, 92206  (mean 92194)
preview cadence: 10 frames in 4.09 s, 2.65 fps including upstream fetch
estimated phone payload: about 244 KB/s
```

The preview header advertised multipart boundary `xytheta-frame`; the
per-part header carries `X-Camera-Preview-Transcoded: 1`. The outer HMI proxy
does not forward adapter response custom headers, which is expected; the
decoded dimensions600x960 are the user-visible proof of transcoding.

## Regression coverage

`python -m unittest hmi.tests.test_camera_service -v`:14/14 passed. Tests cover
the existing native MJPEG proxy, unchanged still path, real1920x1520 JPEG
transcoded to960x760, smaller output, headers, preview disable byte identity,
bounded clients and config validation.

## Limits

The current IMX477 is not installed; the measured source is the existing
OV5647. IMX477 preview size should be960x760 but actual JPEG bytes, CPU and
cadence require measurement after arrival. Each of up to two stream clients
is independently transcoded. Native upstream multipart MJPEG still passes
through without downscale; the deployed ESP path uses polled image/jpeg.

## Authority

Downscaled stream frames are monitoring-only. Registration, ink extraction
and metrology must use `/api/v1/still` or a dedicated capture session, never
the preview stream.
