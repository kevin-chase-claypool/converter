# Converter V2 Camera Abstractions

Separate device contract for the stationary west-side ESP32-P4-ETH camera.

This project does not connect to hardware. It defines:

- disabled-by-default endpoint/port/path options;
- official Waveshare-compatible status, capture, and MJPEG URLs;
- camera source, resolution, format, quality, and connection-state records;
- still metadata and owned content streams;
- independent status, still, and preview interfaces.

The camera has no motion authority and does not implement
`IControllerTransport`. A future Pi camera service should own HTTP connection,
preview proxy, still capture, scan association, and error/freshness handling.

Default planned endpoint:

```text
http://10.10.10.20/api/get_camera_info
http://10.10.10.20/api/capture_image?source=0
http://10.10.10.20:81/stream
```

See [`CAMERA_DEVICE_API.md`](../../../docs/integration/CAMERA_DEVICE_API.md) and
[`STATIONARY_CAMERA_ARCHITECTURE.md`](../../../camera-inspection/STATIONARY_CAMERA_ARCHITECTURE.md).
