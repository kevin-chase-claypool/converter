# Lab Note: 2026-12-28 - Desktop HMI upright IMX477 presentation

## Objective

Verify that the deployed desktop machine-camera view presents the installed
IMX477 with normal text and the A-axis motor at lower-left/SW after firmware
`0.2.29` removed the sensor mirror.

## Configuration

- Pi HMI: `rpi4-hmi.tail9c7564.ts.net`, local web port `8766`, desktop static
  files under `/home/rpi/xytheta-hmi/desktop/`.
- Camera: Arducam B0271 IMX477, firmware `0.2.29`, unmirrored `1920x1520`
  landscape source; MJPEG preview crosses the Pi adapter at `960x760`.
- Browser verification: Raspberry Pi Chromium `156.0.8078.79`, headless with
  a `1424x1005` viewport, live page
  `http://127.0.0.1:8766/desktop/?embed=monitor&verify=upright-imx477`.
- Source files: `hmi/desktop/desktop.css`, `hmi/desktop/index.html`.

## Code, commands, and configuration used

Presentation rule:

```css
.camera-stage .camera-feed {
  display: block;
  position: absolute;
  left: 50%;
  top: 50%;
  width: min(100cqh, 126.3158cqw);
  height: auto;
  max-width: none;
  object-fit: contain;
  background: #000000;
  transform: translate(-50%, -50%) rotate(90deg);
}
```

Smoke test:

```powershell
node hmi\tests\desktop_smoke.cjs
```

Deployment backed up the installed CSS/index under `/var/backups/`, placed
the two replacement files through temporary `.new` paths, and verified:

```text
desktop.css 30d57c4dc88eff1084d51c3033fcf2921e8187062e6162bd4a184b08cf80e73a
index.html  878534d1d744824d517dac00b36ef951431792511fde6b0cb98f59921f795ef9
```

Live inspection used Chromium's DevTools protocol to wait for the MJPEG image
to report `naturalWidth > 0`, scroll the machine-camera stage into view, read
its computed transform and capture the rendered viewport.

## Procedure

1. Run the desktop smoke test.
2. Atomically install the updated CSS and cache-keyed index without restarting
   the camera or sender services.
3. Confirm the HTTP page loads the `20261228-upright-imx477` stylesheet and
   contains the clockwise/no-reflection rule.
4. Open the live embedded monitor in headless Chromium, wait for a decoded
   `960x760` preview frame, inspect the computed transform and capture the
   rendered camera stage.

## Results

The smoke test passed. The installed hashes matched the local files. The live
page reported:

```json
{
  "naturalWidth": 960,
  "naturalHeight": 760,
  "complete": true,
  "transform": "matrix(0, 1, -1, 0, -441.75, -349.719)",
  "width": 699.4375,
  "height": 883.5
}
```

The matrix is a clockwise 90° rotation with no reflection. The 1424x1005
viewport capture showed the complete portrait image centered inside the wide
stage with black side bars, "Tombow ABT" lettering upright and readable, and
the A-axis motor at lower-left/SW. Screenshot: `710,734` bytes, SHA-256
`141c57f76f6be15662ec690c6d7d4076a56b87b853437cd4a6fc511f85c43701`.

## Difficulties and corrective actions

- A first deployed interim rule removed rotation but ran before sensor
  HMIRROR was disabled; the live image remained sideways and reversed. The
  paired firmware `0.2.29` and corrected CSS were deployed before final
  verification.
- Normal headless `--screenshot` exited before the dynamic MJPEG element had
  visible pixels. Rewaiting on `naturalWidth` through DevTools and scrolling
  the stage into view produced a reliable live-frame capture.

## Interpretation

The deployed operator view now matches the owner's accepted orientation.
Raw camera bytes remain unmirrored landscape for calibration; only the
desktop presentation rotates them clockwise into portrait.

## Decisions and next action

Keep the clockwise/no-reflection rule and cache key. Reopen any already-open
Converter V2 Device WebView so it loads the new stylesheet. Future camera
overlays and calibration must explicitly use the raw-to-portrait extrinsic
rotation documented by `WSW-20261228-001` and `RPSW-20261228-002`.
