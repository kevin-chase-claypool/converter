# Lab Note: 2026-12-23 - Phone HMI camera monitoring

## Objective

Add the ESP32-P4 live camera view to the operator's existing Tailscale phone
remote-control page without replacing the installed Turnstone UI or adding
motion authority.

## Configuration

- Phone endpoint: `https://rpi4-hmi.tail9c7564.ts.net/`, Tailscale-only HTTPS.
- Tailscale Serve proxies `/` to loopback `127.0.0.1:8766`.
- Installed HMI already renders camera streaming and stills using
  `/api/camera/stream` and `/api/camera/still`.
- Camera upstream: `http://10.10.10.3:80`.
- Upstream status: `/camera/status`; upstream still/stream source:
  `/camera/frame.jpg`.
- Poll interval: 1,000 ms; service client limit: 2.
- Adapter bind remains `127.0.0.1:8768`.

## Procedure

1. Confirmed the repository HMI and installed Turnstone release use different
   camera integration layers and preserved the installed release.
2. Added a bounded single-JPEG polling branch to
   `/home/rpi/xytheta-hmi/xytheta-camera-service.py`; native MJPEG passes
   through unchanged.
3. Enabled the adapter for the ESP32-P4 path in
   `/etc/converter-v2/camera.env`.
4. Restarted `xytheta-camera.service` and checked status, still and stream
   through the loopback adapter, HMI proxy and Tailscale HTTPS endpoint.

## Results

The adapter reported:

```text
enabled=true
connectionState=Ready
endpoint=10.10.10.3:80
resolution=800x1280
isFresh=true
lastError=null
```

Still responses through all three paths were HTTP 200 and valid 800×1280 RGB
JPEGs. Tailscale HTTPS returned 36,551 bytes.

The Tailscale HTTPS stream returned HTTP 200 with
`multipart/x-mixed-replace; boundary=xytheta-frame`. A 2.3-second sample
contained three boundary frames and three complete JPEG start/end pairs,
confirming approximately 1 fps mobile-compatible delivery.

## Deployment records

- Backup:
  `/var/backups/xytheta-camera-single-jpeg-20261224T210923Z/`.
- Original camera service SHA-256:
  `aa677384e8ccbc2a56b5e5d2f907ce8fab44ee719539ef5330008e69e5b41699`.
- Deployed camera service SHA-256:
  `000d03ffbb48771318ed313a42264b402eda0ce89ab2be7c0b4579dd87add609`.
- Repository patch: `hmi/pi/turnstone-single-jpeg-camera.patch`; verified with
  `git apply --check`.

## Interpretation

The existing phone remote-control page can now use the camera card already
present in its Run/monitoring surface. This work did not create a second UI,
enable public exposure, change motion controls or make the preview a
calibrated measurement input.

## Risks and next action

Reapply/upstream the patch when the installed Turnstone release is next
updated. When IMX477 support lands, preserve the existing status/frame
endpoints and add a mobile preview size so phones do not receive full
metrology-resolution images.
