# Lab Note: 2026-12-28 - Desktop Machine camera digital zoom

## Objective

Verify monitoring-only 1×/2×/4× digital zoom on the live desktop MJPEG feed,
including Converter V2's embedded overview path.

## Configuration

- Pi desktop HMI local origin: `http://127.0.0.1:8766`.
- Page: `/desktop/?embed=monitor&verify=digital-zoom`.
- Browser: headless Chromium `156.0.8078.79`, viewport `1424x1005`.
- Camera transport: live Pi-loopback MJPEG, natural preview `960x760`.
- Installed CSS:
  `998cef5b49075c846b461e6918f2e4122e164000a9464c881cee51c31d608eae`.
- Installed JS:
  `7c0d65951ba56a614ba5a9081612c5fd5ad923e30bd95cdbf49f30401c054f84`.
- Installed index:
  `bfd3379f995c04210ffeead23096dd75a7e66803cee3a198ab46311970f78f06`.

## Code and commands used

Uploaded the three static files to `/tmp`, backed up installed files under
`/var/backups/xytheta-hmi-camera-zoom-*`, then atomically installed them under
`/home/rpi/xytheta-hmi/desktop/`. No service restart was needed.

Smoke test:

```powershell
node hmi\tests\desktop_smoke.cjs
```

Live browser evaluation used Chromium DevTools `Runtime.evaluate` to inspect
buttons, click `[data-camera-zoom="2"]` and `[data-camera-zoom="4"]`, wait for
the rebuilt MJPEG element to receive a frame, and read its computed transform.

## Procedure

1. Run smoke checks and install CSS/JS/index atomically.
2. Reload the embedded monitor with cache ignored.
3. Wait for a `960x760` MJPEG frame and verify buttons `1×`, `2×`, `4×`.
4. Click 2× and 4×, verify class, transform and `aria-pressed`.
5. Capture the live 4× viewport.

## Results

Default state reported class `camera-feed`, transform
`matrix(1,0,0,1,-643,-441.75)`, and `1×` pressed.

After clicking 2×:

```text
class camera-feed camera-zoom-2
transform matrix(2, 0, 0, 2, -643, -441.75)
buttons 1x false, 2x true, 4x false
```

After clicking 4×:

```text
class camera-feed camera-zoom-4
transform matrix(4, 0, 0, 4, -643, -441.75)
buttons 1x false, 2x false, 4x true
```

Natural source size remained `960x760` throughout, proving enlargement was
presentation only. The live 4× capture showed enlarged printed detail and the
`Live MJPEG · Streaming` label. Screenshot: `629,622` bytes, SHA-256
`3c919a31acb06fec95091845da900a1cbb4328a9467755616bec600026fac94b`.

## Difficulties and corrective actions

- The first installation exposed controls only on the full Camera page.
  CDP testing of `embed=monitor` found no buttons. The helper was moved into
  both overview and full-page render paths and the cache key was advanced;
  repeated live testing then found all three buttons and verified transforms.

## Interpretation

Operators can enlarge the existing monitoring stream for focus and visual
checks without new Pi compute, network bandwidth, raw-frame changes or
metrology side effects. Zoom is centered and cannot recover detail absent from
the 960x760 preview.

## Decisions and next action

Keep 1× as the default. Use 2×/4× only for visual monitoring/focus. Reopen
already-loaded embedded WebViews to fetch the new cache key. Add pan only if
operators need to inspect off-center regions at high zoom.
