# Lab Note: 2026-12-17 - RPI4-HMI wake fullscreen repair

## Context

The owner reported that the HMI looked compressed into the northern/top half
of the physical Touch Display 2 after a screen-power cycle.

## Evidence

- Wayland output `DSI-1` was connected and enabled at `720x1280`.
- Chromium was running with `--kiosk --ozone-platform=wayland
  --force-device-scale-factor=1` and `--app=http://127.0.0.1:8766/`.
- A 720×1280 render with the splash dismissed measured:
  - viewport `720x1193` (headless window chrome reduced height only in the
    diagnostic render),
  - `.app-shell` covered the full viewport from top `0` to bottom `1193`,
  - header `64 px`, transport at the bottom, no clipped lower-half layout.
- The physical `grim` capture after restarting
  `xytheta-hmi-kiosk.service` was 720×1280 and showed the full-height Home
  interface on the entire panel.
- The display-power daemon log showed a real wake at 15:40:19 after the
  previous screen-off at 11:12:03.
- `wlrctl toplevel list` exposed the kiosk as
  `chrome-127.0.0.1__-Default: Theta Turnstone Plotter HMI`.
- `wlrctl toplevel find app_id:chrome-127.0.0.1__-Default state:fullscreen`
  returned `0` after restart.
- The guarded repair command
  `wlrctl toplevel fullscreen app_id:chrome-127.0.0.1__-Default state:-fullscreen`
  returned `1` while already fullscreen, confirming it is a no-op in the
  healthy state.
- One immediate manual `wlopm --off DSI-1`, wait 2 seconds, `wlopm --on DSI-1`,
  wait 2 seconds cycle produced an identical 720×1280 capture hash after
  restart; the transient is therefore intermittent/state-dependent rather
  than a deterministic one-cycle failure.

## Decision

After every `wlopm --on`, the display-power daemon calls the state-guarded
`wlrctl toplevel fullscreen` match. A healthy kiosk is untouched; a kiosk
reported as non-fullscreen is returned to fullscreen without restarting
Chromium or losing the current page.

## Deployment check

- The prior display-power script was backed up under
  `/var/backups/xytheta-hmi-wake-fullscreen-20261217/`.
- `wlrctl` 0.2.2 was installed from Debian 13; `grim` was installed only for
  the physical capture and removed afterward.
- The updated script was installed at
  `/home/rpi/xytheta-hmi/xytheta-display-power.py` and
  `xytheta-display-power.service` restarted successfully.
- The service reported `display power guard active; screen on; timeout=30 min`.
- Calling the installed `WaylandOutput.restore_layout()` completed without
  error; the kiosk remained fullscreen and continued serving the current page.

## Limitations

The exact labwc wake state that originally produced the half-height window was
not captured before the kiosk restart. Physical confirmation should include
one full 30-minute timeout and finger wake, plus normal use over subsequent
screen-off cycles.
