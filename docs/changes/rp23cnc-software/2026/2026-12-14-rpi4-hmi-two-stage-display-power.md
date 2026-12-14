---
id: RPSW-20261214-002
date: 2026-12-14
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: implemented
components:
  - hmi/app.js
  - hmi/pi/xytheta-settings-service.py
  - hmi/pi/xytheta-display-power.py
  - hmi/deploy/xytheta-display-power.service
  - hmi/tests/test_display_power.py
  - hmi/tests/smoke.cjs
  - RPI4-HMI
  - Raspberry Pi Touch Display 2
tags:
  - raspberry-pi
  - hmi
  - touch-display-2
  - display-power
  - inactivity-timeout
  - dpms
  - backlight
  - wlopm
  - labwc
  - systemd
  - gt911
related:
  - hmi/README.md
  - camera-inspection/touchscreen.md
  - camera-inspection/roadmap.md
  - docs/integration/INTERFACES.md
  - docs/report/lab-notes/2026-12-14-rpi4-hmi-display-power.md
---

# Add adjustable two-stage display inactivity power

## Summary

The HMI keeps its existing touch-resume splash timer and adds a separately
adjustable display power-off timer, defaulting to 30 minutes. After screen-off
engages, a touch wakes the panel, restores the preserved brightness, and returns
directly to the current operating page.

## Reason

The previous inactivity timeout only displayed the branded splash overlay; the
Touch Display 2 panel and backlight remained powered. The owner requested a
second inactivity stage that physically turns the display off after a longer
interval while retaining touch wake. The UI also needed independent controls
for both timers rather than a fixed 30-minute value.

## Implementation

- Added `GET/POST /screen-off` to the Pi settings API with allowlisted values
  `0/1/5/15/30/60` minutes and a 30-minute default. The existing `/timeout`
  endpoint remains the 0/1/5/10/30-minute splash setting. When both stages are
  enabled, the API requires `screen_off_minutes >= timeout_minutes`.
- Updated the Pi settings UI in `hmi/app.js` (and the deployed RPi copy) with
  separate **Touch-resume splash** and **Screen power off** cards. Choices that
  violate the ordering are disabled in the UI as well as rejected by the
  backend. Setting either stage to Off disables only that stage.
- Added [`hmi/pi/xytheta-display-power.py`](../../../../hmi/pi/xytheta-display-power.py)
  and [`xytheta-display-power.service`](../../../../hmi/deploy/xytheta-display-power.service).
  The service runs as `rpi` with `input` group access, passively reads
  non-HDMI `/dev/input/event*` devices without grabbing them, and polls
  `/var/lib/xytheta-settings/screen-off-minutes.json`.
- At timeout, the service runs `/usr/bin/wlopm --off DSI-1`, which sets Wayland
  output power off, DRM DPMS Off, connector disabled, and backlight
  `bl_power=4` while preserving the saved brightness. On the first input event
  while off, it runs `wlopm --on DSI-1`, restoring DPMS and `bl_power=0`.
- The GT911 remains on its separate `touch_reg` supply. Because the service
  does not grab input events, the same touch is also delivered to Chromium,
  where the existing pointer handler dismisses any pending splash and returns to
  the current page.
- Installed `wlopm` 0.1.0 from Debian 13 and updated the deployed loopback HMI
  server's settings allowlist for `/api/settings/screen-off`.

## Verification

- `hmi/tests/test_display_power.py` passes all 8 tests on Python 3.13: timeout
  setting parsing/defaulting, input-event decoding, wlopm JSON parsing,
  timeout detection, activity reset, wake from off, Off behavior, timer
  reconfiguration, and backend error propagation.
- `node --check hmi/app.js` and `node hmi/tests/smoke.cjs` pass, including the
  new settings cards and disabled invalid screen-off choice.
- API checks: default `GET /timeout`=`5`, `GET /screen-off`=`30`; setting 30/30
  and restoring 5/30 passed; screen-off `1` under a 5-minute splash returned
  `400 Screen-off time must be at least the splash timeout`; value `7` returned
  `400 Invalid screen-off timeout`.
- Direct Wayland test: before sleep `wlopm=DSI-1 on`, DPMS On, `bl_power=0`,
  brightness 23; after `--off`, DPMS Off, output disabled, `bl_power=4`,
  brightness 23, GT911 `/dev/input/event4` present; after `--on`, DPMS On and
  `bl_power=0`, brightness 23.
- Accelerated 1-minute test: the daemon logged `inactivity timeout reached;
  screen off; timeout=1 min` at 17:25:23 while DPMS Off and `bl_power=4` were
  active. At 17:26:20 an injected Linux touchscreen event produced
  `input detected; screen on`; DPMS returned On, `bl_power=0`, and a captured
  screenshot showed the normal operating Home page rather than the splash.
- The Pi settings page was exercised with touch input, invalid choices were
  disabled, and the UI was restored to **5-minute splash / 30-minute
  screen-off**. A full system reboot preserved both files, restarted the kiosk,
  and brought `xytheta-display-power.service` active after Wayland became
  available.

## Struggles and rejected approaches

- Keeping the existing splash or writing only backlight `bl_power=4` was
  rejected because it leaves the display scanout/panel active. `wlopm` puts the
  Wayland output into DPMS off and the kernel also disables the backlight.
- Writing DRM connector `dpms` directly from sysfs was rejected because
  `/sys/class/drm/card1-DSI-1/dpms` is read-only on this kernel; `wlopm` uses
  the compositor's output-power protocol instead.
- A temporary virtual touchscreen was used to verify same-touch wake and
  splash dismissal without consuming or grabbing the real GT911 device. The
  test-only `python3-evdev` and `grim` packages were removed afterward; `wlopm`
  remains as a runtime dependency.
- During early boot the service logs one expected `Can not connect to wayland
  display` while labwc is still starting, then retries and becomes active when
  the socket appears. It does not exit or lose the timer.

## Risks and follow-up

- Physical finger contact on the real GT911 while the panel is DPMS-off has not
  yet been manually confirmed; the real event device remained present, and the
  injected Linux touchscreen event passed the full wake/dismiss path.
- The GT911 stays powered to permit touch wake, so screen-off saves panel,
  backlight, and rendering power but not the small touch-controller standby
  draw. Powering it down would require a separate physical wake control.
- `wlopm` is a new Pi runtime dependency. If the daemon is killed while the
  screen is off, systemd restarts it and it recognizes the existing off state;
  a clean stop wakes the display.
- The service is not represented in the HMI status API yet; operational state
  is visible through systemd/journal logs.

## Files

- `hmi/pi/xytheta-display-power.py`: evdev activity watcher, two-stage timer
  controller, and `wlopm` backend.
- `hmi/deploy/xytheta-display-power.service`: installed Pi service definition.
- `hmi/tests/test_display_power.py`: dependency-free display-power unit tests.
- `hmi/app.js`: adjustable splash and screen-off settings cards and validation
  helpers.
- `hmi/pi/xytheta-settings-service.py`: `/screen-off` setting read/write and
  ordering validation.
- `hmi/tests/smoke.cjs`: UI presence and invalid-choice assertions.
- `hmi/README.md`, `camera-inspection/touchscreen.md`, and
  `camera-inspection/roadmap.md`: current operating behavior, acceptance
  criteria, and remaining manual touch check.
- `docs/integration/INTERFACES.md`: settings endpoint and timer/display-power
  contract.
- `docs/report/lab-notes/2026-12-14-rpi4-hmi-display-power.md`: measurements,
  commands, screenshots, and acceptance results.
