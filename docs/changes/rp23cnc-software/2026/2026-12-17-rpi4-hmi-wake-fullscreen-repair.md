---
id: RPSW-20261217-001
date: 2026-12-17
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: implemented
components:
  - hmi/pi/xytheta-display-power.py
  - hmi/tests/test_display_power.py
  - hmi/README.md
tags:
  - raspberry-pi
  - hmi
  - kiosk
  - display-power
  - wake
  - fullscreen
  - wlopm
  - wlrctl
  - labwc
related:
  - RPSW-20261214-002
  - docs/report/lab-notes/2026-12-17-rpi4-hmi-wake-fullscreen-repair.md
---

# Repair the kiosk fullscreen state after display wake

## Summary

The display-power wake path now verifies that the Chromium kiosk is in the
compositor's fullscreen state after turning `DSI-1` back on. If the kiosk is
not fullscreen, the service requests fullscreen for that single Chromium
toplevel without restarting the browser or losing the current HMI page.

## Reason

The owner reported that after a display-power cycle the HMI rendered as though
all content was compressed into the northern/top half of the 720×1280 panel.
A physical Wayland capture after restarting the kiosk showed the normal
full-height Home interface at 720×1280. The page CSS also filled the complete
720×1280 render viewport, while the compositor output remained configured at
`720x1280`. This isolated the issue to the kiosk's Wayland fullscreen geometry
after output wake rather than the HMI layout or DRM mode.

Restarting `xytheta-hmi-kiosk.service` restored the full-screen UI. Always
restarting the kiosk from the wake daemon would discard the operator's current
HMI page and show the startup splash again, so the repair is limited to
reasserting fullscreen only when required.

## Implementation

- Added `WaylandOutput.restore_layout()`. It runs:

  ```text
  wlrctl toplevel fullscreen app_id:chrome-127.0.0.1__-Default state:-fullscreen
  ```

  The `state:-fullscreen` match means `wlrctl` selects the kiosk only when
  labwc reports it non-fullscreen. If it is already fullscreen, `wlrctl`
  returns its no-match status (`1`) and no window state changes.
- `ScreenPowerController.tick()` calls `restore_layout()` immediately after
  `wlopm --on DSI-1` on a wake, including a wake caused by changing the
  screen-off setting from disabled to active. The service shutdown path also
  applies the guard after restoring output power.
- `wlrctl` exit codes `0` (repaired) and `1` (no matching non-fullscreen
  kiosk) are accepted. Any other result or execution failure raises
  `ScreenPowerError` and is logged by the existing retry path.
- Added `--wlrctl` and `--kiosk-app-id` options to the display-power service,
  with the installed Pi command/app-id as defaults.

## Verification

- `python -m unittest hmi.tests.test_display_power -v`: **10/10** passed,
  including wake calls layout repair, disabled-timeout wake calls repair, and
  the exact `wlrctl` command/state filter and failure mapping were verified.
- Live Pi inspection:
  - DRM connector `card1-DSI-1` is connected/enabled with mode `720x1280`.
  - The splash and post-splash page captures at a 720×1280 viewport fill the
    full panel; measured `.app-shell` covered the complete viewport.
  - A physical `grim` capture after restarting the kiosk showed the full-height
    Home interface across the entire 720×1280 panel.
  - `wlrctl toplevel find app_id:chrome-127.0.0.1__-Default state:fullscreen`
    exited `0`, and the guarded repair exited `1` (already fullscreen/no
    change), confirming the normal wake path is a no-op.
- Deployed the updated script to
  `/home/rpi/xytheta-hmi/xytheta-display-power.py` after backing up the prior
  file under `/var/backups/xytheta-hmi-wake-fullscreen-20261217/`. Installed
  `wlrctl` 0.2.2, restarted `xytheta-display-power.service`, confirmed it
  active with `display power guard active; screen on; timeout=30 min`, and
  invoked the installed `WaylandOutput.restore_layout()` successfully.
- Removed the temporary `grim` diagnostic package after physical capture;
  `wlrctl` remains installed as the runtime dependency.
- `git diff --check`: passed.

## Struggles and rejected approaches

- A single manual `wlopm --off`/`--on` cycle immediately after kiosk restart
  did not deterministically reproduce the half-height window, so the fix uses
  an idempotent state guard instead of relying on a sleep/restart timing
  guess.
- Shrinking the page or changing CSS was rejected because measured layout and
  physical capture show the interface itself fills the full 720×1280 output.
- Restarting the kiosk unconditionally on wake was rejected because it resets
  the current operating page and forces the startup splash.
- Removing `wlopm` and dimming only the backlight was rejected because the
  established display-power contract turns the DSI output/DPMS off to save
  panel and scanout power.

## Risks and follow-up

- The original transient was not reproduced in one immediate off/on cycle.
  The guard is defense-in-depth at the compositor boundary; if labwc ignores
  the request, kiosk restart remains the proven recovery.
- `wlrctl` is now a Pi runtime dependency in addition to `wlopm`. Missing or
  failed `wlrctl` execution is logged and retried; the panel itself still wakes.
- Watch for recurrence over a real 30-minute screen-off cycle plus touch wake.

## Files

- `hmi/pi/xytheta-display-power.py`: state-guarded `wlrctl` layout repair on
  wake and clean shutdown.
- `hmi/tests/test_display_power.py`: wake/repair orchestration and command
  mapping tests.
- `hmi/README.md`: current display-power wake behavior and `wlrctl` dependency.
- `docs/report/lab-notes/2026-12-17-rpi4-hmi-wake-fullscreen-repair.md`:
  physical capture and live diagnostics.
- `docs/project/ENGINEERING_LOG.md`: incident, implementation, and verification.
