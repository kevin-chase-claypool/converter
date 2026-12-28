# Lab Note: 2026-12-28 - Desktop HMI follows the physical CCW90 IMX477 roll

## Objective

Verify that after the owner physically rolled the IMX477 camera 90°
counter-clockwise, the desktop machine-camera stage presents the raw sensor
frame directly as upright landscape without stale rotation or reflection.

## Configuration

- Camera: Arducam B0271 IMX477, firmware `0.2.29`, HMIRROR and VFLIP disabled.
- Physical mounting change: camera module rolled 90° counter-clockwise.
- Raw source: `1920x1520` upright unmirrored landscape JPEG/MJPEG.
- Pi HMI: `rpi4-hmi.tail9c7564.ts.net`, local web port `8766`.
- Verification browser: headless Chromium `156.0.8078.79`, viewport `1424x1005`.
- Page: `http://127.0.0.1:8766/desktop/?embed=monitor&verify=ccw90-landscape`.

## Code, commands, and configuration used

Presentation rule:

```css
.camera-stage .camera-feed {
  display: block;
  position: absolute;
  left: 50%;
  top: 50%;
  width: 100%;
  height: 100%;
  max-width: none;
  object-fit: contain;
  background: #000000;
  transform: translate(-50%, -50%);
}
```

Checks:

```powershell
node hmi\tests\desktop_smoke.cjs
```

```text
desktop.css f36907bb2fa4cca59d5c1b0aee32d1a9d1387026d2ccb9d6dc4a8052ec7f0ac2
index.html  75fa88f9e5a5da8d2361a95181d1b64a1416e7ce4b69280f10749c470defec44
```

Cache-busted raw capture:

```bash
curl -fsS --max-time 20 -H 'Cache-Control: no-cache' \
  -o /tmp/imx477-rotated-ccw.jpg \
  "http://10.10.10.3/camera/frame.jpg?fresh=$(date +%s%N)"
file /tmp/imx477-rotated-ccw.jpg
sha256sum /tmp/imx477-rotated-ccw.jpg
```

## Procedure

1. Run the desktop smoke test and confirm the CSS requires direct landscape
   fitting with no `rotate()` or mirror.
2. Back up and atomically deploy the CSS and cache-keyed index to
   `/home/rpi/xytheta-hmi/desktop/`.
3. Capture a cache-busted raw ESP32 frame and inspect its orientation.
4. Open the deployed embedded monitor in headless Chromium, wait for a decoded
   preview frame, scroll the machine-camera stage into view, read its computed
   transform and capture the viewport.

## Results

The smoke test passed and installed hashes matched. The direct frame was a
valid `1920x1520` JPEG of `304,994` bytes, SHA-256
`eecc8f68ba249673f471be3343aa01cd581ca9aa881679d29957775d3f3314b2`.
Inspection showed upright readable headline text and the center magnet at the
right; no capture-side rotation was needed.

The live HMI reported `naturalWidth=960,naturalHeight=760` and computed
transform `matrix(1, 0, 0, 1, -643, -441.75)`, which is translation only with
identity rotation. The `1424x1005` screenshot showed the complete live camera
stage in upright landscape; `856,153` bytes, SHA-256
`b0d7101a00f4c1e6970fceb8f3e7d0e36777fd36bc3925ef3572550d03c2448f`.

## Difficulties and corrective actions

- The previously deployed clockwise portrait rule was correct for the earlier
  sideways camera mount but wrong after the physical camera roll. It was
  replaced atomically and the stylesheet cache key was advanced.
- A direct raw request before cache-busting showed stale scene content. Using
  unique query strings and `Cache-Control: no-cache` confirmed the new paper,
  magnet and upright orientation.

## Interpretation

The desktop HMI now matches the physical camera orientation and the owner's
new reference. Raw calibration frames and the operator monitor share one
upright landscape coordinate orientation with correct chirality.

## Decisions and next action

Replace `WSW-20261228-001` with `WSW-20261228-002` as the current desktop
camera rule. Reopen any cached Device WebView. Continue manual focus tuning
using the small printed text as the sharpness target.
