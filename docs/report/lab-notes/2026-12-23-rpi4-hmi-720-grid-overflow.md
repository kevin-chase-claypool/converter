# Lab Note: 2026-12-23 - Diagnose and repair RPI4-HMI 720×1280 grid overflow

## Objective

Determine whether the photographed Raspberry Pi Touch Display 2 HMI was using
the wrong resolution or scale, and repair the visible right-side clipping.

## Hardware / deployment configuration

- DSI output: Raspberry Pi Touch Display 2, native `720×1280` portrait.
- Live release symlink:
  `/home/rpi/xytheta-hmi -> /home/rpi/xytheta-hmi-releases/c281917d-20261223204621`.
- Services: `xytheta-hmi-web.service` active and
  `xytheta-hmi-kiosk.service` active.
- Chromium 156 kiosk:
  `--kiosk --ozone-platform=wayland --force-device-scale-factor=1 --app=http://127.0.0.1:8766/`.
- Live release uses the dark Turnstone stylesheet and additional
  `server.py`, camera and sender services not present in this checkout.

## Browser measurements through temporary diagnostic override

The kiosk was restarted with a runtime-only override loading the same page
with `?hmiDiag=1`. Live client diagnostics reported:

```json
{
  "inner": [720, 1280],
  "screen": [720, 1280],
  "visual": [720, 1280, 1],
  "dpr": 1,
  "client": [720, 1280],
  "coarse": false,
  "hoverNone": false,
  "touchPoints": 10,
  "plan": null
}
```

So display resolution, orientation, device pixel ratio and phone-fit scaling
were all correct.

## Computed-layout diagnosis

A temporary localhost Chromium debugging port supplied exact DOM geometry:

```text
#app: x=0 width=720 clientWidth=696 scrollWidth=828 border=12
#app-bar: width=828.078
.dro: width=828.078
#view: width=828.078
.transport: width=828.078
.card: width=792.078 (inside view)
.transport-actions button: width=258.016 each
```

`#app` is a CSS grid with rows but no explicit column template. Its implicit
`auto` column used the max min-content width (`828.078 px`) instead of the
available 696 px inner width. The shell's `overflow:hidden` then clipped the
right side of the header, values, cards and STOP button.

## Fix tested and deployed

Runtime style injection first verified:

```css
.app-shell { grid-template-columns: minmax(0, 1fr); }
.app-shell > * { min-width: 0; max-width: 100%; }
```

Computed geometry after the fix and clean reload:

```text
#app: width=720 scrollWidth=696 clientWidth=696
#app-bar/.dro/#view/.transport: x=12 width=696 scrollWidth=696 clientWidth=696
.transport-actions button: width=214 each
.card: width=660 scrollWidth=648 clientWidth=648
```

The live stylesheet was backed up:

```text
/var/backups/xytheta-hmi-layout-20261223/styles.css
```

The two rules were appended to the installed release stylesheet and the normal
kiosk URL reloaded. A `720×1280` framebuffer capture showed full header status,
right-aligned values and all three transport buttons including STOP.

The same constraints were added to repository `hmi/styles.css`; smoke test
source assertions prevent their accidental removal.

## Cleanup and final state

- Runtime diagnostic override removed.
- Chromium debug port 9222 closed.
- Temporary `grim` and `python3-websocket` packages removed.
- Normal kiosk restarted and active at `http://127.0.0.1:8766/`.
- Local diagnosis captures retained only under ignored working evidence:
  `work/hmi-diagnosis/hmi-current.png` and `hmi-fixed-live.png`.

## Verification

```powershell
node hmi\tests\smoke.cjs
```

Result: passed, including explicit `grid-template-columns:minmax(0,1fr)` and
child `min-width:0` CSS assertions.

## Risk

The installed Turnstone/server release ID is not present in this checkout's
Git object database. The live fix is backed up and documented, but its
upstream source must receive/retain the CSS rule before generating a future
release.
