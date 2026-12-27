# XY-Theta Touch Display 2 HMI — navigable frontend

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Main directory](../docs/GUIDE.md) · [Lab notes](../docs/BENCH.md)

[Launch](#launch-on-the-pi-or-a-desktop-for-review) · [Deployed RPI4-HMI configuration](#deployed-rpi4-hmi-configuration) · [Smoke tests](#smoke-tests) · [Files](#files)

> **Camera-architecture planning override (2026-12-26):** Later sections of
> this historical November planning note request a camera CoreZB controller
> and pose API. That gantry was removed; do not implement those fields.
> Current is one fixed west-side camera and the rotating bed. See
> [`../CAMERA_CALIBRATION_HANDOFF.md`](../CAMERA_CALIBRATION_HANDOFF.md) and
> [`../camera-inspection/architecture.md`](../camera-inspection/architecture.md).

**Status: browser UI deployed to RPI4-HMI; camera preview source added in the
repository but not yet deployed; no machine backend yet.** The frontend runs
in a Chromium kiosk on the Raspberry Pi Touch Display 2. There is **no live
sender, motion supervisor, calibration store, or Windows synchronization API**
connected to these screens. The frontend deliberately never sends motor
commands, G-code, machine macros, or synthetic calibration approvals. Its
connected interactions are the allowlisted local Pi display, timeout, and
system-power settings described below, plus a read-only preview-image GET in
non-demo Camera → Preview.

## Launch on the Pi (or a desktop for review)

Run from the repository root:

    cd hmi
    python3 -m http.server 8080 --bind 127.0.0.1

Open **http://127.0.0.1:8080/** in Chromium. For a dedicated Pi kiosk, open the URL with Chromium's --kiosk flag once screen orientation, touch mapping, startup, screen blanking, and display scaling have been verified. The interface targets the official **720×1280 portrait Touch Display 2**, is responsive to smaller browser windows, and uses no external JavaScript/CSS libraries.

**Interactive demo:** open **http://127.0.0.1:8080/?demo=1** or use **Home → System status → Try interactive demo**. Every screen is marked **SIMULATION** and every motion-related interaction changes *only* local mock state. Demo exists to exercise navigation, confirmation dialogs, lockouts and scan/sync progress before backend integration. No demo state is a measurement, captured image or successful hardware command. Without demo mode, the screen says **OFFLINE** and all hardware actions are unavailable.

### Read-only repository camera preview

On the non-demo **Tools → Inspection & alignment → Camera** page, Preview mode
issues a browser `GET` to `http://10.10.10.3/camera/frame.jpg`, then retries
once per second with a cache-busting query parameter. The image is marked
**Read-only camera frame** and **uncalibrated preview only**. Frame failure
only changes the caption; it does not alter machine, scan, sync or approval
state. Still, overlay and all numerical measurements remain placeholders.

This adapter sends no camera configuration and works only where the browser
has a route to the ESP32-P4. It is available over the Pi wired network; a
Windows development session on Wi-Fi may correctly display the unavailable
caption. It does not make an unmounted camera into a bed-facing or calibrated
camera. The currently installed Turnstone release is newer, uses a different
generalized camera adapter and was not overwritten because its source is not
in this checkout.

### Deployed phone monitoring camera — 2026-12-23

The operator's existing phone remote-control page is the installed Turnstone
HMI reached through Tailscale Serve at
`https://rpi4-hmi.tail9c7564.ts.net/`. Its Run/monitoring surface already
contains a camera card beside the live plasma view.

The installed `xytheta-camera.service` on RPI4-HMI is now enabled for the
ESP32-P4 at `10.10.10.3:80`. A deployed compatibility patch,
[`pi/turnstone-single-jpeg-camera.patch`](pi/turnstone-single-jpeg-camera.patch),
adds a polling fallback: one bounded complete JPEG is fetched and emitted to
the existing UI as multipart MJPEG. Native MJPEG still passes through
unchanged. The deployed `/etc/converter-v2/camera.env` sets
`CAMERA_STREAM_POLL_INTERVAL_MS=100`, the adapter's minimum supported sleep,
so the full-resolution monitor measured 7.43 fps instead of the earlier
one-frame-per-second default. The adapter remains loopback-only; Tailscale
Serve exposes the same authenticated tailnet HMI, not the camera port
publicly.

The camera card is read-only monitoring. It has no motion, scan, calibration
or approval action. The patch is outside this repository's older portrait UI
source and must be reapplied or upstreamed with the next Turnstone release.

The same patch now separates monitoring from metrology:

- `/api/v1/still` continues to return the unmodified full-resolution upstream
  JPEG and capture metadata for measurement/capture sessions.
- `/api/v1/stream` downscales and re-encodes polled preview frames with Pillow
  (`python3-pil`). Defaults: longest edge960 px, JPEG quality75, preview
  interval250 ms. Preview frames are never written to disk and cannot enter
  registration/calibration records.
- Native upstream MJPEG remains a direct proxy and is labelled preview
  transcoded=false. A missing Pillow dependency fails the enabled polling
  preview path without changing the still route.

Measured after deployment on the current800x1280 OV5647 path: full still
246,754 bytes (800x1280), preview averaging92,194 bytes (600x960) at2.65 fps
including upstream fetch, about244 KB/s of phone payload. At the expected
1920x1520 IMX477 source the preview becomes960x760 at the configured cadence.

## Deployed RPI4-HMI configuration

The machine-side deployment on 2026-11-13 uses:

- Debian 13 (Trixie) on a Raspberry Pi 4, Raspberry Pi Touch Display 2 at the
  active DSI mode **720×1280**, Wayland/labwc, and Chromium 156.
- `/home/rpi/xytheta-hmi/` for the three static UI files, matching commit
  `a8ecec1`.
- Loopback URL **http://127.0.0.1:8766/?demo=1**. The existing
  `xytheta-settings.service` owns port 8765 for Wi-Fi, brightness, and timeout
  settings, so it was left unchanged.
- System service `xytheta-hmi-web.service` for the static Python HTTP server,
  and user service `xytheta-hmi-kiosk.service` for Chromium.
- System service `xytheta-settings.service` for the allowlisted loopback Pi
  settings and power API on port 8765.
- System service `xytheta-display-power.service` for two-stage inactivity
  display power control.
- NetworkManager profile `converter-machine-eth0` assigns wired `eth0`
  `10.10.10.1/24` with no gateway, DNS, default route, or IPv6. Wi-Fi and
  Tailscale retain management access; RP23CNC remains reachable at
  `10.10.10.2`.
- Enabled system service `xytheta-esp32p4-ota.service` serves the signed
  ESP32-P4 release read-only from
  `/var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/` on
  `http://10.10.10.1:8080/`. It holds the signed binary and manifest only;
  the firmware signing private key is not installed on the PI. With laptop USB
  disconnected, the ESP32-P4 at `10.10.10.3` is reachable through `eth0` at
  100 Mbps full duplex and its PI4-triggered update check reads this manifest.
  The service has published and rolled out signed camera firmware through
  0.2.6 via the switch; the ESP32 booted each release, returned healthy over
  Ethernet and is returning clean OV5647 hardware-JPEG stills through the PI4.
- `~/.config/labwc/autostart` to restart the singleton kiosk service after
  labwc starts. The prior QML autostart file is backed up beside it as
  `autostart.before-xytheta-web-20261113`; the QML files remain installed for
  manual fallback.

The reproducible unit and autostart files are in
[`deploy/`](deploy/). Their installed locations are:

```text
/etc/systemd/system/xytheta-hmi-web.service
/etc/systemd/system/xytheta-settings.service
/home/rpi/.config/systemd/user/xytheta-hmi-kiosk.service
/home/rpi/.config/labwc/autostart
```

Current-session verification included HTTP `200 OK`, a mapped Wayland
Chromium kiosk, one kiosk service, and the requested screens at 720×1280 with
no horizontal overflow or undersized visible buttons. A Chrome DevTools touch
test exercised Home → Tools → Optical registration, Run/Camera, Jog, Inspect →
Windows sync/Calibration profiles, explicit Back paths, and cancel/confirm
dialog dismissal. The persistent transport strip was separately verified on
all screens at 720×1280, including Start, Pause-to-Resume, and Stop-dialog
cancellation from Tools. A cold reboot and physical finger contact were not
performed in this deployment session, so boot persistence and panel-level touch
mapping remain acceptance checks.

### Native 720×1280 grid overflow repair — 2026-12-23

The deployed dark “Turnstone” release (`c281917d-20261223204621`, newer than
this checkout) displayed horizontally clipped cards, header status and STOP
button. Live Chromium diagnostics reported the correct native viewport:
`inner=720×1280`, `screen=720×1280`, `dpr=1`, `visual.scale=1`,
`bodyZoom=1`. This was a layout bug, not wrong display resolution or phone-fit
scaling.

The 720 px app shell had 12 px theme borders and 696 px usable inner width, but
its implicit CSS grid column used each row's min-content width. The computed
column became `828.078 px`; `#app-bar`, `.dro`, `#view`, `.transport` and cards
were all 828 px wide and clipped by the shell’s `overflow:hidden`.

The fix is:

```css
.app-shell { grid-template-columns: minmax(0, 1fr); }
.app-shell > * { min-width: 0; max-width: 100%; }
```

After the patch, clean-reload computed geometry is:

| Element | Width | Scroll/client width |
|---|---:|---:|
| `#app` | `720 px` | `696 / 696 px` inner |
| header, DRO, view, transport | `696 px` | equal |
| transport buttons | `214 px` each | equal; all three fit |
| cards | `660 px` | `648 / 648 px` content |

The installed release stylesheet was backed up to
`/var/backups/xytheta-hmi-layout-20261223/styles.css` and patched with these
rules. The normal `http://127.0.0.1:8766/` kiosk was restarted and confirmed
active; temporary diagnostic overrides and tools were removed. The same grid
constraints are now in repository `hmi/styles.css`, and `smoke.cjs` asserts
their presence at source level.

Follow-up: the installed Turnstone/server sources are not present in this
checkout's Git object database. Preserve or backport this rule when their
source is synchronized; a future release generated from an older stylesheet
could regress it.

### Remote access

Tailscale is not currently installed or active on RPI4-HMI. If remote access is
added, keep the HMI server bound to loopback and proxy only its port through
Tailscale Serve rather than binding Python to `0.0.0.0`. The same browser UI can
then serve both the local touchscreen and an authenticated tailnet client
without exposing another controller or camera API.

The measured browser footprint while the UI-only deployment was active was
about **384 MiB proportional set size**, with **420 MiB** total system use and
about **1.4 GiB** available on the 2 GB Pi. Recheck this budget after adding
AprilTag processing, image storage, or a live-camera path. Do not run a second
full HMI locally merely to provide remote access.

### Local Pi settings and power

**Tools → Pi settings & power** is a real local-control screen, not demo state:

- Display brightness uses the existing allowlisted backlight endpoint.
- The 0/1/5/10/30-minute touch-resume splash setting displays the branded
  CMY-ring overlay over the current page. A separate 0/1/5/15/30/60-minute
  screen power-off setting puts the panel and backlight to sleep; see
  [Two-stage inactivity and screen power](#two-stage-inactivity-and-screen-power).
- Wi-Fi connection and interface state are displayed read-only. Network
  reconnection remains unavailable in the browser until a reliable on-screen
  keyboard is configured.
- Restart Pi and Power off Pi each require an explicit confirmation dialog.
  The backend additionally requires the exact `RESTART` or `POWER OFF`
  confirmation value and accepts the POST only from the local HMI origin.

The settings API is source-controlled at
[`pi/xytheta-settings-service.py`](pi/xytheta-settings-service.py) and remains
bound to `127.0.0.1:8765`. Do not bind this root service to `0.0.0.0` or proxy
it through Tailscale Funnel. Tailscale remote access should expose only the HMI,
and should proxy the settings API separately with authentication if remote
settings are eventually required.

Power actions stop the HMI and its local services; they do not itself prove that
the plotter is idle or the pen is parked. The operator confirmation says so,
and a future motion supervisor must provide an authoritative interlock before
these controls are enabled during machine integration.

### X728 V2.5 battery charge cap

RPI4-HMI has a Geekworm X728 V2.5 two-cell 18650 UPS. Its battery fuel gauge is
a MAX17043 at I²C1 address `0x36`, and its DS1307 real-time clock is at `0x68`.
The service [`xytheta-battery-guard.service`](deploy/xytheta-battery-guard.service)
runs [`pi/xytheta-battery-guard.py`](pi/xytheta-battery-guard.py) as a separate
background host control; it is not part of the browser UI or the motion path.

The guard polls the fuel gauge every 30 seconds:

- at or above **80%**, it holds charging disabled;
- at or below **75%**, it enables charging;
- between 75% and 80%, it preserves the last valid charger state. A first boot
  or corrupt state inside that band fails closed with charging disabled;
- an invalid or missing I²C reading preserves the current GPIO output, records
  an error, and retries. Releasing GPIO16 at exit returns the open-jumper board
  to its charging-disabled default, so the cap fails closed across a service
  restart.

On the X728 V2.5, the two-position jumper block is oriented as follows:

| Position | Pins | Function |
|---|---|---|
| A, north pair | NW(1)–NE(2) | `Auto ON`; fitted |
| B, south pair | SW(3)–SE(4) | `CHG Ctrl`; **open/removed** |

With `CHG Ctrl` open, Pi GPIO16 controls charging: **high enables charging and
low disables it**. Leaving that jumper fitted overrides the cap and keeps the
battery charging whenever external power is present. Because the open-jumper
circuit needs Raspberry Pi GPIO output, charging is disabled while the Pi is
powered off; this guard enforces the 80% cap only while Linux is running.

The deployment enables the Pi's I²C bus with `dtparam=i2c_arm=on` in
`/boot/firmware/config.txt` and loads `i2c-dev` from
[`deploy/xytheta-battery.modules-load.conf`](deploy/xytheta-battery.modules-load.conf)
installed as `/etc/modules-load.d/xytheta-battery.conf`. The reproducible unit
and module file are installed as:

```text
/home/rpi/xytheta-hmi/xytheta-battery-guard.py
/etc/systemd/system/xytheta-battery-guard.service
/etc/modules-load.d/xytheta-battery.conf
```

The guard publishes a read-only snapshot at
`/run/xytheta-battery/status.json` and persists the last valid decision at
`/var/lib/xytheta-battery/state.json`. The snapshot is documented in
[`docs/integration/INTERFACES.md`](../docs/integration/INTERFACES.md); there is
no HMI button to override the cap.

On 2026-12-14, unit tests passed the 75%/80% hysteresis and fail-closed cases.
On the Pi, a controlled GPIO16 test measured `4.1538 V` with charging disabled,
`4.2275–4.2287 V` with GPIO16 high, and `4.1575 V` after returning low. The
service was enabled, restarted automatically after a full system reboot,
reported `96.08%` / `4.155 V`, and held GPIO16 low. The physical cycle then
passed: after discharge reached `74.88%`, the guard logged charging enabled at
13:55:01; after external power was restored, it logged charging disabled at
`80.26%` at 14:50:02. At 15:08:34 the MAX17043 estimate had settled to `81.73%`
while the cell voltage fell to `4.050 V` and GPIO16 remained output low, so the
charger was still off. The reported gauge percentage can therefore rest one to
two points above the control cutoff; the guard will not re-enable the charger
until the reading falls to 75%.

### Two-stage inactivity and screen power

The Pi settings page exposes two independent timers:

| Setting | Choices | Default | Effect |
|---|---|---|---|
| Touch-resume splash | Off, 1, 5, 10, 30 min | 5 min | Shows the branded splash over the current page; touch returns to that page. |
| Screen power off | Off, 1, 5, 15, 30, 60 min | 30 min | Powers off `DSI-1` and its backlight; touch wakes the current page directly. |

The screen-off time must be at least the splash time whenever both are enabled.
The settings API rejects invalid pairs, and the UI disables choices that would
violate the ordering. Setting either stage to **Off** disables that stage; a
disabled splash with screen-off still enabled returns directly to the
operating page on wake. If both timers are equal, the same wake touch also
dismisses the splash.

[`xytheta-display-power.service`](deploy/xytheta-display-power.service) runs
[`pi/xytheta-display-power.py`](pi/xytheta-display-power.py) as user `rpi` with
access to input devices. It reads
`/var/lib/xytheta-settings/screen-off-minutes.json` and monitors non-HDMI
`/dev/input/event*` devices passively without grabbing them. After the
configured idle interval it runs:

```text
wlopm --off DSI-1
```

`wlopm`, installed from Debian 13 package `wlopm`, puts the Wayland output into
DPMS off, disables the connector, and sets backlight `bl_power=4` while leaving
the saved `brightness` unchanged. The GT911 touch controller remains on its
separate `touch_reg` supply. Any subsequent input event makes the service run
`wlopm --on DSI-1`, restoring DPMS and `bl_power=0`. It then runs:

```text
wlrctl toplevel fullscreen app_id:chrome-127.0.0.1__-Default state:-fullscreen
```

This is a state-guarded fullscreen repair: it only targets the Chromium kiosk
when the compositor no longer reports it fullscreen, so a normal wake is a
no-op and the current HMI page is preserved. The wake touch also continues to
Chromium so it wakes the panel and dismisses any pending splash. If the
service exits cleanly while the screen is off, it turns the output back on and
applies the same fullscreen guard.

Install the runtime dependency with:

```sh
sudo apt-get install -y wlopm wlrctl
```

The installed files are:

```text
/home/rpi/xytheta-hmi/xytheta-display-power.py
/etc/systemd/system/xytheta-display-power.service
```

On 2026-12-14, the DPMS/backlight transition, 1-minute splash/screen-off cycle,
invalid-order API checks, and wake-to-operating-page path passed. The wake path
was exercised with an injected Linux touchscreen event after confirming the
real GT911 event device remained present; a physical finger tap after the real
30-minute timeout remains the final manual acceptance check. Raw measurements
and screenshots are in the
[display-power lab note](../docs/report/lab-notes/2026-12-14-rpi4-hmi-display-power.md).

## Navigation philosophy

**Android-style hierarchical navigation without Android's persistent navigation
bar, a drawer, or bottom-tab menu.** A root **Home** dashboard gives four large
touch tiles. Opening a tile moves into a functional screen. Each child screen
has a top-left **Back** control, the browser/system Back key works, and desktop
Escape/Backspace also navigates back (except when Backspace is editing a form
field). The header, five-axis readout, and bottom transport deck remain fixed;
body content is independently scrollable when necessary. The black deck is
sized to approximately one-sixth of the viewport height and extends to the
bottom edge; there is no persistent footer text.

The fixed **Feed Override + Start/Resume · Pause · Stop** deck is a
machine-control surface, not navigation. It remains visible on every screen
because operators must be able to adjust commanded feed, pause, or stop without
first navigating home. These actions remain disabled when no verified
sender/supervisor is connected. In the demo, Pause changes only simulated
feed-hold state.

On load, the same CMY-ring visual appears as a startup splash. It clears on
touch or automatically after four seconds. The animation uses the preserved
static ring artwork and is disabled when reduced motion is requested.

Navigation hierarchy:

    Home
      ├─ Run
      │   └─ Camera (also under Tools)
      ├─ Jog (Pen XY / Camera ZB / Rotary A)
      ├─ Tools
      │   ├─ Inspection & alignment
      │   │   ├─ Optical registration
      │   │   ├─ Fiducial diagnostics
      │   │   └─ Camera
      │   ├─ Machine setup
      │   │   ├─ Pen, homing & macros
      │   │   └─ Coordinates / work zero
      │   └─ Host & diagnostics
      │       ├─ Pi settings & power
      │       └─ System status
      └─ Inspect
          ├─ Scan progress
          ├─ Windows sync & recovery
          ├─ Inspection results
          └─ Approved calibration profiles

Light high-contrast UI, solid high-visibility feed and Start/Pause/Stop
controls, ~55px minimum command button heights, and readable disabled states.
Transport actions retain their green, amber, and red identity colors even while
disabled rather than collapsing into one generic grey. The complete persistent
feed/transport deck uses the dark operator-console background with contrasting
dark feed controls and light labels. There is no misleading fake live feed or
pen-force DRO. Global compact DRO labels are **X/Y** (pen), **A**
(rotary controller), **Z/B** (raw camera/CoreZB controller axes). In the
current project, **A is motor-shaft degrees**, not an optically verified bed
angle; do not silently relabel it as calibrated θ. The CoreZB mechanism must
not be presented as Cartesian camera X/Y until the kinematics are actually
commissioned. Actual feed reporting is distinct from commanded feed override.
The Tools hub groups destinations by operator intent rather than presenting one
undifferentiated list: inspection/alignment, machine setup, and host
diagnostics.

## Workflow implemented as UI/demo states

1. **RUN:** start/resume, feed hold, confirmation-protected stop, commanded
   override 10–200%, and reset to 100%. Feed and transport controls are
   persistently available outside the scrolling page body (demo controls only).
2. **JOG:** select Pen XY / Camera ZB / Rotary A, step 0.1/1/10, directional pad, lockout unless known-safe Idle (demo only; actual soft limits and homing not commissioned).
3. **TOOLS → Optical registration:** center-first optical orbit fit → unique B00 east-side theta datum → outer-ring fiducials. Artwork remains taped to the bed; AprilTags must be visible. No Hall/center sensor is presumed on the camera gantry. The demo progresses through 5 steps.
4. **INSPECT:** after verified normal end and safe pen park, first offer **Create a new compensation mesh after this print?** Keep-current skips the scan and releases the next job. If Analyze is chosen: optical registration → artwork scan → queued package → Windows analysis/validation → awaiting-approval card showing mesh delta and predicted RMS improvement. Only Apply activates the passing generation for future unstarted jobs; Keep Current declines it. Failure keeps the old mesh with Retry/Keep Current. In demo, System status offers a **Simulate verified job completion** test path, explicitly not an actual safety signal.
5. **SYNC:** Retry and confirmation-protected Cancel & Revert UI, pending-job lockout, and simulation of acknowledged resolution.
6. **PROFILES:** current and two prior approved generations. Candidate fitting and validation belong to Windows; Pi stores approved outcomes. Displayed demo profile IDs are illustrative, never actual profiles.

## Required production adapter (not implemented)

A **single authenticated Pi-local motion supervisor / sender** must own the RP23CNC connection, job lifecycle, CoreZB/Theta motion coordination, machine state and interlocks. The frontend must only call this supervisor; it must *not* create another independent grblHAL/ioSender connection. Before enabling any presently disabled action:

- Define a stable status/events API with freshness timestamps, controller state, pen-clear/full-retract and park acknowledgments, job hash, calibration/profile hash, camera CoreZB pose, encoder/step uncertainty, optical-registration confidence, queue checkpoint and Windows sync state.
- Define acknowledged commands, idempotency keys, rejection reasons and cancellation semantics for sender Run/Hold/Stop, protected P100/P116-style macros, jogs, camera capture, registration and synchronization. Distinguish sender stream completion from confirmed controller execution.
- Retain the existing **M2** program-end and toolhead retract/park handshake contract in docs/integration/INTERFACES.md. Completion requires normal full-program execution, sender drain, controller Idle, full pen clearance and machine-coordinate park; a textual M2 or 100%-streamed progress alone is insufficient. Physical E-stop remains independent.
- Reject jogs when machine is not safely Idle, and reject new G-code until the previous inspection outcome is committed or an explicit cancel/revert was acknowledged. No optimistic UI unlock.
- Calibrate camera intrinsics/extrinsics and CoreZB-to-machine mapping, confirm optical center/Theta zero against actual reference, protect against fiducial occlusion, and distinguish controller A coordinates from optical Theta angles.
- Store inspection metadata/images in bounded batches on Pi 4 (2GB); Windows owns full artwork-to-executed-G-code comparison and rolling candidate evaluation. The Pi handles lightweight AprilTag detection/orbit fitting and the image queue. Optional paper fiducials may help resolve paper slip but are not mandatory.
- Supply authenticated production still/overlay endpoints and bounded frame
  metadata without stretching imagery, plus scan and sync progress. The
  repository now has only an uncalibrated read-only JPEG preview; still,
  overlay, pose and measurement paths remain placeholders.

**Do not activate motion buttons merely because a server responds.** Require an audited single-authority action contract, controller and toolhead safety testing, an explicit enablement mechanism, and on-device validation.

## Smoke tests

On a development machine with Node.js, run:

    node hmi/tests/smoke.cjs

The dependency-free smoke script checks offline lockouts, all 16 views, the
persistent feed/transport deck,
Hold/Resume, confirmation-gated simulated completion, registration, scanning,
sync, and direct-link Back fallback. It passed on Node.js 25.5.0 on the Windows
development host. Node.js is not installed on RPI4-HMI, and no package was
installed solely for this test. The deployed Chromium page was instead tested
through its loopback DevTools endpoint with coordinate-level touch input.

It also guards the native 720 px layout source rule: the app grid must declare
`grid-template-columns:minmax(0,1fr)` and allow direct children to shrink to
`min-width:0`.

The 2026-12-23 smoke update also drives the operator-optional post-print
choice. A simulated verified completion shows **Keep current mesh** and
**Analyze for new mesh** before any scan. Decline leaves CAL-003 current and
performs no scan. Acceptance runs registration → scan → Windows evaluation →
finalization, then displays demo mesh-delta metrics, baseline/candidate RMS
and **Apply new mesh**. Only Apply changes the demo active generation to
CAL-004; Keep Current at that point preserves CAL-003.
These are local mock transitions, not a connected calibration backend.

The same smoke suite now exercises the non-demo camera adapter: it checks the
raw-frame URL, one-second interval, load/error captions, continued motion
lockout, and the absence of any image request in demo or still/overlay modes.

## Checks run on the first implementation

- JavaScript syntax compiled successfully.
- All 16 rendered views loaded through the navigation logic in a simulated DOM.
- Synthetic journey checked: Run → verified-completion confirmation → five registration steps → four scan increments → pending package → evaluation → submission gate unlocked.
- Start is available globally while idle, Pause while running, Resume while
  held, and Stop while running or held. The persistent strip remains visible
  on every screen.

**Not yet tested:** cold-boot persistence, physical finger/multitouch mapping,
focus trapping, touchscreen multi-hour stability, photo transfer performance,
Pi CPU/RAM during AprilTag detection, controller alarms, state staleness, any
real jog/macro/feed control, or calibration accuracy. Never confuse a tested
mock transition with a tested machine integration.

## Files

- [index.html](index.html) — accessible shell, app bar, five-axis DRO, content viewport.
- [styles.css](styles.css) — high-contrast portrait layout, nested menu cards, controls and confirmations.
- [app.js](app.js) — hierarchical router, Back support, view templates, explicit offline/demo safety behavior.
- [`deploy/`](deploy/) — installed systemd and labwc startup definitions.
- [`pi/xytheta-settings-service.py`](pi/xytheta-settings-service.py) —
  allowlisted local display, timeout, network-status, restart, and power-off
  endpoint.
- [`pi/xytheta-battery-guard.py`](pi/xytheta-battery-guard.py) — X728 V2.5
  MAX17043 reader and GPIO16 75–80% charge-hysteresis service.
- [`pi/xytheta-display-power.py`](pi/xytheta-display-power.py) —
  adjustable-time display power guard using `wlopm`.
- [`tests/test_display_power.py`](tests/test_display_power.py) — display-power
  setting, input-decoding, and timer-transition tests.
- [`assets/cmy-ring-v12.png`](assets/cmy-ring-v12.png) — preserved CMY-ring
  artwork used by the startup and inactivity splash.
- [Project HMI specification](../camera-inspection/touchscreen.md) — architecture, navigation and integration requirements.
