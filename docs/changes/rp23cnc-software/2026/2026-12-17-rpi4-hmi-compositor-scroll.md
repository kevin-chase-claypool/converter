---
id: RPSW-20261217-002
date: 2026-12-17
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: verified
components:
  - hmi/styles.css
  - hmi/deploy/xytheta-hmi-kiosk.service
  - hmi/README.md
tags:
  - raspberry-pi
  - hmi
  - touch-display-2
  - chromium
  - scroll-performance
  - compositor
  - kiosk
related:
  - RPSW-20261217-001
  - RPSW-20261214-002
---

# Promote the HMI scroll viewport to a compositor layer

## Summary

The Theta Turnstone HMI's independently scrolling `.view` now declares
`will-change: scroll-position`. On the physical RPI4-HMI, this removes the
multi-hundred-millisecond touch-scroll stalls without changing the theme,
content, layout, or control behavior. The kiosk service also starts Chromium
with `--start-fullscreen` in addition to `--kiosk` so a user-service restart
reliably maps the interface at the full 720×1280 panel size.

## Reason

The owner reported that swiping up and down on the physical Touch Display 2
was slow and choppy.

The deployed Theta Turnstone page was measured directly on RPI4-HMI through a
loopback Chromium DevTools session. A persistent temporary `uinput`
touchscreen injected 60 Hz finger swipes on the longest scrolling page
(Pi settings at 720×1280), while an in-page `requestAnimationFrame` probe
measured frame intervals. The idle page held 60 fps (120 frames in 1.983 s,
zero intervals above 33 ms), but scrolling produced repeated long stalls.

Baseline swipe measurements across five alternating up/down runs:

- 4–13 rendered frames over each 1.0–1.6 s observation window.
- Maximum frame intervals of 301–1382 ms.
- Median frame intervals as high as 316 ms.
- 3–6 intervals above 50 ms per swipe.

The Pi was not thermally throttled (`43.3°C`, CPU at 1.8 GHz), memory was
available (about 1.2 GiB available), JavaScript work stayed near zero, and
browser metrics reported zero layout/style recalculation during scrolling.
This isolated the delay to Chromium's paint/compositing path rather than app
logic or controller polling.

## Implementation

- Added one declaration to the existing `.view` rule in `hmi/styles.css`:

  ```css
  will-change: scroll-position;
  ```

- Added `--start-fullscreen` beside `--kiosk` in
  `hmi/deploy/xytheta-hmi-kiosk.service`.
- Left the Turnstone theme's `border-image`, gradients, custom font, and
  shadows unchanged because they are part of the visual identity and are no
  longer needed to solve the scroll stalls.

No JavaScript, DOM, controller, sender, or data-path behavior changed.

## Verification

Controlled CSS-only bisection on the physical Pi kiosk, one variable at a time
against the same synthetic finger swipe:

| Variant | Frames per swipe | Maximum interval |
|---|---:|---:|
| Baseline | 4–13 | 301–1382 ms |
| `contain: layout paint` only | 8–15 | 351–1066 ms |
| `touch-action: pan-y` only | 13–16 | 366–634 ms |
| Remove `border-image` only | 21–33 | 133–350 ms |
| `will-change: scroll-position` only | 81–90 | 50.0–50.8 ms |
| `will-change` + remove `border-image` | 78–87 | 50.0–66.7 ms |

`will-change: scroll-position` alone restored a 16.7 ms median frame interval,
removed all multi-hundred-millisecond stalls, and was not improved further by
removing theme paint. After installing the updated `styles.css` into the active
Pi release and reloading, five runs on the deployed stylesheet produced 84–87
frames per swipe, a 16.7 ms median, 34.2–50.0 ms maximum, and zero intervals
above 50 ms. An equivalent transform promotion produced similar frames but was
rejected in favor of the purpose-built scroll hint.

- After adding `--start-fullscreen`, the kiosk reported `innerWidth=720`,
  `innerHeight=1280` through DevTools and a physical `grim` capture showed the
  complete 720×1280 interface.
- Before that flag, a kiosk restart mapped the window at 700×525 and the
  guarded `wlrctl` call did not restore fullscreen. `wlrctl` state reporting
  was inconsistent after restart, so browser viewport dimensions and the
  physical capture are the authoritative fullscreen evidence.
- `node --check` for the HMI scripts, HMI smoke tests, `git diff --check`, and
  repository documentation index checks were run for the final change.

## Struggles and rejected approaches

- Disabling the stone `border-image`, gradients, or shadows was rejected
  because those alterations remove the approved visual theme while still
  leaving the scroll path dominated by compositor stalls.
- `contain`, `touch-action`, and layout containment alone did not materially
  improve the swipe measurement.
- Adding a JavaScript touch/scroll handler was rejected because it would
  increase main-thread work and cannot improve native compositor scrolling.
- Leaving `--start-fullscreen` out was rejected after the audit restart proved
  that `--kiosk` alone did not reliably remap the window to full size.

The temporary Chromium debugging flag, `uinput` injector, `python3-evdev`, and
`grim` package were removed after measurement.

## Risks and follow-up

- `will-change: scroll-position` keeps one bounded scroll layer alive. At the
  720×1280 target this is a small compositor-memory cost and is preferable to
  per-frame full-shell repaint stalls.
- The remaining occasional 33–50 ms interval during injected swipes was not
  removed by any tested variant and requires real-finger confirmation before
  claiming perfect 60 fps feel.
- The deployed `app.js` predates the `v2/csharp-desktop` worktree's runtime
  control changes. This focused fix changes only `styles.css` and the kiosk
  unit; reconcile the full HMI bundle before the next OTA.

## Files

- `hmi/styles.css`: compositor hint for the scrollable `.view` element.
- `hmi/deploy/xytheta-hmi-kiosk.service`: reliable fullscreen startup flag.
- `hmi/README.md`: current-state scroll-layer and kiosk startup documentation.
