# Lab Note: 2026-12-14 - RPI4-HMI two-stage display power

## Objective

Verify that the Raspberry Pi Touch Display 2 can show the existing
touch-resume splash first and then enter a real panel-off state on a second
adjustable timeout, and that one touch wakes it directly to the current
operating page.

## Configuration

- Hardware: Raspberry Pi 4 Model B Rev 1.5, 2 GB, Touch Display 2 on
  `card1-DSI-1`, GT911 touch controller (`10-005d`) as `/dev/input/event4`.
- Software: Debian 13 (Trixie), Wayland/labwc, Chromium 156, `wlopm` 0.1.0.
- Display service: `hmi/pi/xytheta-display-power.py`, SHA-256
  `29f8936a84c70b681e94a9f1280a6db4cf18b7c470e691adec03f4f8d16a38ca`;
  unit SHA-256 `b0defc0f6da800b5e502f2d1b216e3e4dae422a5d528add30fb07ee25d021750`.
- Settings files: `/var/lib/xytheta-settings/timeout-minutes.json` and
  `/var/lib/xytheta-settings/screen-off-minutes.json`.
- Final restored UI settings: splash `5` minutes, screen power off `30`
  minutes.
- Instruments: `wlopm` output state, DRM `/sys/class/drm/card1-DSI-1/dpms` and
  `enabled`, `/sys/class/backlight/panel_backlight@1/{brightness,bl_power}`, and
  `grim` screenshots. `python3-evdev` and `grim` were temporary test tools and
  were removed after verification.

## Code, commands, and configuration used

The final settings files were:

```text
/var/lib/xytheta-settings/timeout-minutes.json:    {"minutes": 5}
/var/lib/xytheta-settings/screen-off-minutes.json: {"minutes": 30}
```

The service ran as `rpi`, with `SupplementaryGroups=input`, and:

```text
Environment=XDG_RUNTIME_DIR=/run/user/1000
Environment=WAYLAND_DISPLAY=wayland-0
ExecStart=/usr/bin/python3 /home/rpi/xytheta-hmi/xytheta-display-power.py
```

The output power commands were:

```text
wlopm --json
wlopm --off DSI-1
wlopm --on DSI-1
```

The accelerated test set both UI timers to one minute through the deployed
loopback API:

```text
POST http://127.0.0.1:8766/api/settings/timeout    {"minutes":1}
POST http://127.0.0.1:8766/api/settings/screen-off {"minutes":1}
systemctl --user restart xytheta-hmi-kiosk.service
```

The wake input was an injected Linux touchscreen, created after confirming
that the real GT911 device `/dev/input/event4` remained present while the
output was off. The injection device used `EV_KEY/BTN_TOUCH` and
`EV_ABS/ABS_MT_*` with `INPUT_PROP_DIRECT`, emitted one touch-down/report,
held for 150 ms, and emitted touch-up/tracking-id `-1`.

## Procedure

1. Query the `wlopm` output and read DRM/backlight sysfs before changing power.
2. Run `wlopm --off DSI-1`, wait 2 seconds, and read the same state plus the
   presence of `/dev/input/event4`.
3. Restore with `wlopm --on DSI-1` and read state again.
4. Exercise the settings API with values 30, 1, and 7 to verify allowed values
   and the splash/screen-off ordering constraint.
5. Set splash and screen-off to one minute, restart the kiosk so its JS timer
   reloads the value, wait past 60 seconds without touch, and verify the screen
   is physically off.
6. Inject one touchscreen event while off, verify GPIO/DRM/backlight state and
   wait briefly, then capture the running screen.
7. Use the actual settings UI to restore the screen-off card to 30 minutes and
   the splash card to 5 minutes; verify the persisted files and API responses.
8. Reboot and confirm the settings remain, the kiosk restarts, and the display
   power service becomes active after Wayland is available.

## Results

Direct output-power transition:

| State | `wlopm` | DRM `dpms` / `enabled` | `bl_power` | Brightness | GT911 `event4` |
|---|---|---|---:|---:|---|
| Before | `DSI-1 on` | `On` / `enabled` | 0 | 23 | present |
| After `--off DSI-1` | `DSI-1 off` | `Off` / `disabled` | 4 | 23 | present |
| After `--on DSI-1` | `DSI-1 on` | `On` / `enabled` | 0 | 23 | present |

The brightness value was not modified by the display-power transition, and the
GT911 event node stayed present while the panel and backlight were off.

API and UI results:

- `GET /timeout` returned `5`; `GET /screen-off` returned `30`.
- Setting screen-off to `30` succeeded. Setting it to `1` while splash was `5`
  returned HTTP 400: `Screen-off time must be at least the splash timeout`.
  Setting it to `7` returned HTTP 400: `Invalid screen-off timeout`.
- The deployed Pi settings screen showed separate **Touch-resume splash** and
  **Screen power off** cards, with invalid lower screen-off choices disabled.
  After restoring values through touch input, the selected rows were `5 min`
  and `30 min`:

  ![Restored Pi settings with 5-minute splash and 30-minute screen off](assets/2026-12-14-rpi4-hmi-display-power-settings.png)

Accelerated timer and wake:

- The display power service logged `screen-off timeout updated to 1 min` at
  17:24:23 CST.
- At 17:25:23 CST it logged `inactivity timeout reached; screen off; timeout=1 min`;
  `wlopm` reported `DSI-1 off`, DRM reported `Off`, and `bl_power=4`.
- At 17:26:20 CST the injected touch caused `input detected; screen on`;
  `wlopm` returned `DSI-1 on`, DRM returned `On`, and `bl_power=0`.
- The screen capture taken after that single wake input showed the normal Home
  operating page rather than the inactivity splash:

  ![Operating page after one touch wake](assets/2026-12-14-rpi4-hmi-display-power-wake.png)

The UI/API values were restored to `5` and `30`, and after a full system reboot
at 17:29 CST the files still contained the restored values, `xytheta-hmi-kiosk`
was active, and `xytheta-display-power.service` logged:

```text
display power guard active; screen on; timeout=30 min
```

The service retried once after the reboot because Wayland was not ready when
it first started, then connected without manual intervention.

## Difficulties and corrective actions

- The DRM connector's `/sys/class/drm/card1-DSI-1/dpms` attribute is read-only
  on this system. Direct sysfs DPMS writes were rejected; `wlopm` was used
  through the compositor's Wayland output-power protocol instead.
- Backlight-only blanking (`bl_power=4`) was rejected as the sole solution
  because the output/scanout would remain enabled. `wlopm --off DSI-1` was
  verified to set both DPMS Off and `bl_power=4`.
- A `uinput` touchscreen needed its full multitouch capability set and about
  four seconds for udev/libinput to recognize it before synthetic taps reached
  Chromium. The final virtual device produced the same wake and splash-dismissal
  path expected from the still-present GT911 device.
- `wlopm` initially could not connect during early boot before labwc exposed
  the Wayland socket. The service stayed alive, logged the connection failure
  once, retried, and became active at 17:29:20 CST.

## Interpretation

The two stages are independent and composable: the HMI keeps drawing the
existing splash at the first timeout, and the display-power service separately
puts `DSI-1` into a real DPMS/backlight-off state at the second timeout. The
touch event path remains alive while the screen is off, and one input event
restores both the panel and the current HMI page. The default 5/30-minute split
preserves the existing operator warning before the longer physical power-off.

The only unperformed acceptance action is a physical finger touch on the real
GT911 while the panel is DPMS-off. The controller node and regulator remain
present, and the injected input event passed the same Linux input to Chromium
path.

## Decisions and next action

Keep the default splash at 5 minutes and screen power-off at 30 minutes, with
the screen-off card adjustable from Off through 60 minutes. The two-stage
service is enabled at boot and the settings API rejects invalid ordering.

See `RPSW-20261214-002`, [`hmi/README.md`](../../../hmi/README.md), and
[`INTERFACES.md`](../../integration/INTERFACES.md).
