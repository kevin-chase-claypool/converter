# Theta Turnstone Touch Display 2 HMI — navigable frontend

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [V2 directory](../docs/GUIDE.md) · [Lab notes](../docs/BENCH.md)

[Launch](#launch-on-the-pi-or-a-desktop-for-review) · [Deployed RPI4-HMI configuration](#deployed-rpi4-hmi-configuration) · [Smoke tests](#smoke-tests) · [Files](#files)

**Status: touch and browser UIs deployed to RPI4-HMI with live machine status,
phone/laptop operator controls, and an installed, disabled-by-default camera
adapter.** The fixed touch frontend runs in a Chromium kiosk on the Raspberry
Pi Touch Display 2. A separate wide browser console is available at `/desktop/`.
Both surfaces share the operator policy and same-origin requests in
`operator-controls.js`: feed override, Start for an uploaded job, Pause/Resume,
single-button safe **Pause**, confirmation-protected Stop, guarded FIFO-head package
Start/Resume/pen-change confirmation, guarded history Reprint, and the touch
console's two protected controller macros.
Home & Register includes pen-clear and is
sufficient to print; Pen Up & Park is optional full retract/off-bed park. The Pi-local HMI server keeps the Sender
bearer token and temporary owner lease server-side, so neither browser receives
either credential.
Both phone and desktop headers show a live HMI battery percentage from the
X728 MAX17043 fuel gauge; **Pi settings** adds charge state, cell voltage, and
reading age. Low or stale readings change the battery pill to a warning.

The selected **Theta Turnstone** visual theme uses pure black surfaces with
red/gold status accents, original carved-stone vector borders, the SIL OFL
Turnstone Cinzel display font, and operator-sized touch typography. The theme
is a separate CSS layer over the existing production layouts, so all routes,
safety gates, controls, confirmations, and data panels remain intact. It does
not bundle Diablo artwork, textures, logos, or the proprietary Exocet font.
The independently scrolling `.view` opts into Chromium's compositor scroll
layer with `will-change: scroll-position`, avoiding full-shell repaint stalls
while swiping the themed interface.

The server's `--allow-runtime-controls` and
`--allow-commissioning-macros` flags are off by default for generic checkouts
and enabled by the deployed unit. The runtime flag exposes only the fixed typed
job-runtime routes, one job Start route, and one FIFO-head package Start/Resume
route. The separate commissioning flag adds
only Home & Register (`G65 P113`) and Pen Up & Park (`G65 P116`) through the
Sender's existing guarded routes; it requires the runtime flag. Neither flag
exposes a generic Sender passthrough, bearer token, G-code upload, jogging,
optical registration, recovery, or persistent `$` controller-setting writes.

The Pi-local .NET 10 sender at `127.0.0.1:8767` owns the single real grblHAL
Telnet transport. The HMI receives live controller state, position,
freshness, and active operation through the authenticated monitor. Its
operator channel calls the Sender's typed runtime actions and performs Start
through the same owner-lease Validate -> Preflight -> Start path as Converter
V2. For the two protected macros, the HMI claims and releases the owner lease
server-side and forwards the Sender's exact confirmation header. The Sender
remains authoritative for commissioning enablement, hardware authority, the
fresh Idle/no-active-operation gate, asserted-input baseline, and exact macro
completion evidence.

The camera baseline is a stationary west-side ESP32-P4-ETH over the left radial
half of the bed. The legacy Camera ZB/CoreZB jog and axis placeholders remain
disabled because the selected camera has no motion carriage.

The camera page now uses a separate Pi-local adapter on `127.0.0.1:8768` for
status, bounded JPEG stills, and MJPEG preview. Both UI surfaces call only the
fixed same-origin `/api/camera/*` routes; the ESP32 address is never a browser
fetch target and its ports remain on the isolated machine network. The root
configuration `/etc/converter-v2/camera.env` defaults to
`CAMERA_ENABLED=false`, so the currently installed adapter makes **no upstream
request** until the switch and camera are physically verified.

### Monitoring preview versus metrology still

The `image/jpeg` polling path used by the ESP32-P4 separates these uses:

- `GET /api/v1/still` remains the unchanged full-resolution upstream JPEG with
  its capture metadata and is the only metrology/capture source.
- `GET /api/v1/stream` downscales/re-encodes polled frames for HMI/phone
  monitoring when `CAMERA_STREAM_PREVIEW_ENABLED=true`. Defaults are longest
  edge960 px, JPEG quality75 and a250 ms preview interval (bounded below the
  upstream100 ms poll). The part header includes
  `X-Camera-Preview-Transcoded: 1`; disabling preview sends the original JPEG
  with value0. Native upstream MJPEG remains a direct proxy and is labelled
  transcoded0.
- Preview transcoding requires Pi package `python3-pil`. It never writes to
  disk, changes the camera, or becomes eligible for registration/measurement.
  Preview clients remain bounded to the existing two-client limit.

At1920x1520 the raw camera buffer is5.84 MB, but phone view receives only
the960x760/q75 JPEG sequence, not raw frames or full-size metrology stills.
The configured250 ms preview interval plus upstream fetch produced a measured
2.65 fps on the current800x1280 OV5647 path: full still246,754 bytes
(800x1280) versus previews averaging92,194 bytes (600x960), or about244 KB/s
of phone payload. Tune `CAMERA_STREAM_PREVIEW_INTERVAL_MS` rather than
changing the metrology still path.

## Launch on the Pi (or a desktop for review)

Run from the repository root:

    cd hmi
    CONVERTER_V2_SENDER_TOKEN="replace-with-the-sender-token" \
      python3 server.py --root . --port 8080 \
      --sender-url http://127.0.0.1:8767 \
      --camera-url http://127.0.0.1:8768 \
      --allow-runtime-controls \
      --allow-commissioning-macros

Open **http://127.0.0.1:8080/** for the touch console or
**http://127.0.0.1:8080/desktop/** for the browser console. For a dedicated Pi
kiosk, open the touch URL with Chromium's --kiosk flag once screen orientation,
touch mapping, startup, screen blanking, and display scaling have been verified.
The touch interface targets the official **720×1280 portrait Touch Display 2**.
The desktop interface uses a wide sidebar layout and remains usable on narrower
browser windows.

The browser console monitors:

- live connection, controller, job, authority, sender build, and event state;
- a persistent machine-state badge, Home **Machine status** card, and live
  X/Y/Z/A DRO sourced from the Sender controller observation;
- position-only SSE updates patch the DRO and position text in place, so the
  current page, touch state, and scroll position stay stable between pen moves;
  the fixed touch shell locks document overflow and hides scrollbar chrome
  while preserving touch/wheel scrolling inside long views;
- explicit active-operation text for commissioning macros (`BUSY · Home &
  Register`, `BUSY · Pen Up & Park`) and running jobs, including stale-link
  periods while the single controller command gate is busy;
- current job progress, elapsed/estimated time, profile, bed mode, revision,
  immutable identity, line count, size, and timestamps;
- inline Run-page plasma-style preview: graphite pending strokes turn white
  with glow as Sender command progress advances, the white-hot/spark head
  follows live G54 X/Y, and the A-aware bed-frame artwork rotates from live
  work-A motor degrees. The published SVG remains the sharp artwork source;
  its bed layer is composited on the GPU, while a transparent WebGL canvas
  renders the additive plasma glow, white core, and fourteen procedural sparks
  as point sprites. The same WebGL frame draws two full-viewport translucent
  gantry axes, one horizontal at the interpolated pen Y and one vertical at
  pen X, intersecting at the live pen point without covering the completed
  artwork. When the Sender publishes `activeJobToolState`, the plasma glow and
  sparks appear only after the engaged toolhead acknowledgement and remain
  until clear completes; during clear/engaging travel the XY axes remain but
  the glow is quiet. The center marker and matching axis tint encode state:
  neutral gray `Unknown`, cool blue `Clear`, amber `Engaging`, white-hot
  `Engaged`, and orange until acknowledged `Clearing`. Older telemetry without
  this field keeps the previous
  continuous active-job glow fallback. A `requestAnimationFrame`
  motion clock interpolates and
  bounds velocity prediction between the Sender's roughly 500 ms telemetry
  samples, driving bed rotation and head position from the same frame clock.
  This avoids restarting a 520 ms CSS transition on every sample. Browsers
  without WebGL retain the SVG/CSS head animation and matching full-gantry
  translucent cross as the fallback. The vector
  preview supports mouse-wheel or trackpad
  zoom, phone pinch zoom, drag panning, double-click reset, and a fixed
  − / percentage / + overlay. Its SVG camera group zooms to 16× with
  non-scaling strokes so detail stays sharp;
- FIFO CMYK package work queue in visible **Y → C → M → K** order with
  per-program state plus **Upload only**, **Auto-print armed**, or
  **Auto-print blocked** execution notes, **Awaiting pen change** between
  manually changed colors, confirmation-protected FIFO-head
  **Start package print** / **Resume package print** /
  **Confirm pen change · Start C/M/K** actions on both surfaces,
  and a last-10 completed-package **Past prints** history with
  confirmation-protected **Reprint** actions;
- controller connection/freshness/state, machine position, active operation,
  and read-only controller-probe health;
- a compact read-only controller-settings subset on **System status**,
  including controller identity, firmware, freshness, configuration
  fingerprint, homing enable/cycle flags, and X/Y steps, max rates, and
  accelerations;
- sender runtime and release metadata;
- storage capacity, quota, quarantine, and integrity;
- detailed Wi-Fi/Ethernet addresses, profiles, modes, gateways, and carrier;
- camera adapter/device health, MJPEG preview, bounded stills, and explicit
  disabled/unreachable/stale states.

The `/desktop/` **Overview** is intentionally an away-operator dashboard rather
than a technical status dump: it shows an operator summary, print status, job
state, reported progress, elapsed time, estimated total, remaining
time, projected finish, and the same rotating plasma progress preview. It retains a
camera view only when the camera is enabled and available. An operator deck at
the top of Overview and on the Jobs page provides feed −10/+10/100/slider and
Start or Resume, Pause, and Stop. Start and Stop require a second confirmation
click. The current-print preview supports the same wheel/pinch zoom, drag pan,
reset control, and sharp vector rendering as the touch view. Sender build,
runtime, storage, probe details, persistence diagnostics, and network
configuration live under **Jobs**, **Network**, and **Diagnostics** instead of
competing with print status on Overview.

The desktop **Live monitor preview** and **Machine camera** stages share one
responsive geometry (`--desktop-monitor-aspect: 320 / 220`). Both fill the
available card width and always have the same displayed width and height as
the window resizes; in Converter V2's embedded `?embed=monitor` Device pane
their two cards are also identical in size. The plasma SVG and its WebGL glow
and gantry-cross overlay scale together across the full stage. The machine
camera presents the installed IMX477's `1920x1520` frames directly as upright
landscape in both the live MJPEG preview and the last still. The camera module
was physically rolled 90° counter-clockwise on its fixed mount, and firmware
`0.2.29` keeps sensor mirror/flip disabled, so raw words already read normally.
The HMI applies no rotation or reflection. The complete picture is fitted
inside the shared landscape stage without cropping. This applies to
`/desktop/` and Converter V2's embedded Device pane; the separate touch HMI
camera presentation is unchanged. API stills, MJPEG bytes and calibration
frames share the same unmirrored upright landscape orientation.

The desktop Machine camera toolbar provides **1× / 2× / 4× / 10× digital zoom**
for close visual focus checks. **1×** remains the low-bandwidth live MJPEG
preview. Selecting **2×, 4× or 10×** switches that browser view to the
full-resolution `1920x1520` `/api/camera/still` source, refreshed about once
per second, then scales those full sensor pixels around the stage center.
This preserves much more detail than enlarging the `960x760` MJPEG preview and
requires only the requesting browser to poll stills while zoomed; it does not
crop or alter raw stills, the MJPEG stream or metrology evidence. The default
remains 1×. Higher zoom is a monitoring/focus aid, not a metrology record.

Overview also exposes **Protected commissioning** whenever the HMI proxy and
Sender allow it: **Home & Register (G65 P113)** and **Pen Up & Park (G65 P116)**.
Each requires a second confirmation click and remains disabled unless hardware
authority, commissioning capability, policy enablement, fresh connected Idle,
and no active job all hold. The embedded Converter V2 Device webview receives
the same desktop console and macros. Home & Register alone completes the
printing prerequisite; Pen Up & Park is marked optional. During either running
macro, live plasma keeps polling controller X/Y/full A and shows the rotating
bed plus translucent full-gantry cross even when the latest job is Completed.

Desktop **Remaining** and **Projected finish** use `eta-estimator.js`: the
converter's calibrated duration minus elapsed time is blended with measured
acknowledgement throughput from `activeJobCompletedCommands /
activeJobTotalCommands`. Confidence grows after 100 acknowledged commands and
60 seconds, rises during an acknowledged engaged/clearing phase, and lowers
during clear/engaging travel. Held jobs use the calibrated remainder without
counting held wall time as production throughput. If command counters are
missing, the original calibrated-plan calculation remains the fallback.

While a new Sender supplies it, the Overview summary also shows display-only
execution telemetry: streaming phase, current coarse command kind/index,
rolling acknowledgement rate, and average acknowledgement latency. Plasma
completed bands use the preview's `data-command-start/end` attributes and the
latest acknowledged command index; percentage progress remains the fallback
for older previews.

When the touch HMI at `/` is opened from a phone browser, viewports at or below
600 CSS pixels use a phone-specific compact layout: the shell fills the
viewport, the secondary read-only badge is omitted, the persistent status link
stays compact, all five DRO axes remain visible, and the fixed transport deck
uses three equal-width Start/Pause/Stop buttons with a flexible feed slider.
Only the content region scrolls vertically. This breakpoint was verified at
390×844, 360×800, and 320×700 without document or transport horizontal
overflow; the physical 720×1280 kiosk retains its original layout.
The shortened preview caption leaves the top-right zoom controls unobstructed.
If a coarse-pointer phone reports a wide portrait layout viewport (for example
after Chrome's desktop-site mode or a browser accessibility override),
`viewport-fit.js` normalizes the page to a 480 CSS-pixel logical width and uses
CSS `zoom` to expand its layout box to the reported 980 px layout viewport.
Chrome's existing 0.4199 visual scale then maps that box to the physical 412 px
phone width with normal phone-scale text and controls. Because media queries
still see the 980 px layout viewport, the compact phone header, DRO, cards, and
transport rules are also selected explicitly by `html.phone-fit-active`.
The normal `https://rpi4-hmi.tail9c7564.ts.net/` URL is the canonical phone
address and requires no query parameter. `?hmiDiag=1` is only an optional
read-only viewport diagnostic. The exact 720×1280 kiosk and landscape
viewports are excluded, and resize/orientation changes recalculate the fit.

Every touch page now keeps a clickable **STATUS** control in the fixed app
header. It shows the basic current state without opening a card: connecting or
offline, alarm, active job state with reported progress, busy, or ready/idle,
plus a colored status dot and chevron. Tapping it opens **Run** and returns to
the detailed current-job view; tapping it while already on Run returns to the
top. The control replaces the previous static machine badge, stays available
on the phone-fitted layout, and exposes the fuller state in its accessible
label. On the startup and inactivity-timeout splash, the XYθ core is reduced to
34% of the rune stage with a 44–58 px phone font cap so the logo no longer
dominates the overlay.

Start becomes available only when the HMI runtime proxy is enabled, hardware
authority and `canStartMotion` are true, the controller is connected/fresh and
Idle, no job is active, and the current job is Uploaded, Validated, Ready, or
Stopped. The confirmation explains that the Pi will validate and preflight
before motion. Pause/Resume/Stop and feed controls follow the matching
Sender-reported runtime capability. The browser receives no raw G-code, bearer
token, or owner-lease token.

Both views expose one **Pause** button. It posts the fixed Sender-owned
`pause-after-stroke` route: the requested state survives page/network
disconnects, the current stroke continues, and the stream holds only after the
next acknowledged `M5` plus `G65 P115` pen-clear. The UI shows **Pause queued**
while pending and **Paused safely at pen-up** after the boundary; Resume
continues from that boundary without sending a mid-stroke hold. Pause stays
disabled when no Running job has a P115 clear boundary; Stop remains the
immediate controlled-stop command. There is no separate **After stroke**
button.

The desktop console also supports the presentation-only query
`?embed=monitor`. That mode hides its sidebar/navigation and omits Operator
Controls and Protected Commissioning, leaving live status, position, preview,
progress, current print, camera, and battery for Converter V2's read-only
Device pane. Normal phone and `/desktop/` pages remain full operator consoles;
embed mode adds no API authority.

Each queued package card exposes one **Start package print** action for a
Queued package or **Resume package print** for the next incomplete channel of a
Blocked/InProgress package without an active job. It is enabled only for the
FIFO head when runtime controls and `canStartMotion` are enabled, hardware
authority is present, the controller is connected/fresh and Idle with no active
operation, and no job is active. Every later package stays disabled with a
FIFO-waiting note. Confirmation explains that Yellow starts first (or the first
incomplete channel on resume) and that C → M → K advance in the Sender only
after verified completion and fresh safety checks; the physical E-stop remains
independent. The phone, laptop console, and embedded Converter V2 Device view
all show the same queued-package action.

Packages uploaded with manual pen-change mode enter **AwaitingPenChange**
after every verified channel park. The prompt is sequential and singular:
after Y completes it asks only for the Cyan pen, after C only Magenta, and
after M only Black. Confirmation uses **Confirm pen change · Start C/M/K**;
the Sender retains registration, starts only that next channel, and clears and
parks it before the following prompt. Automatic-advance packages keep the
previous Y → C → M → K behavior.

Current print ETA is phase-aware: acknowledged command timing is grouped into
Drawing, Travel, Pen, Dwell, and Other work and blended with the calibrated
plan. Queue cards and overview also show estimated whole-package motion
remaining; manual pen-change waits are excluded because their duration is
operator-controlled.

The touch **Pen tools** page enables **Home & Register** and **Pen Lift & Park**
only when the commissioning proxy policy is enabled, the Sender reports
hardware authority plus `canRunCommissioningActions=true`, no job is active,
and the controller observation is connected, fresh, Idle and not already
executing an operation. The operator must confirm the physical setup in a
second dialog. The phone never sends G-code or the confirmation header:
it posts a bodyless request to one of two fixed HMI routes. The HMI server adds
the server-side token, owner lease and exact Sender confirmation value. A
missing or stale controller, active job, capability-off response, policy-off
response or operator-action failure leaves both controls disabled.

Each completed **Past prints** card has a **Reprint** control on both touch and
laptop views. It is enabled only when relay runtime controls are enabled,
hardware authority and `canStartMotion` are reported, the controller is
connected/fresh and Idle, no job is active, the work queue is empty (or already
holds the same history item's blocked reprint at its head), and the source is
still in history. Confirmation explains that the HMI will create a fresh
four-job Y → C → M → K copy and run the normal Validate, Preflight, fresh
safety gate and Start sequence. The archived package and its completed jobs
are never reset. A queued reprint is reused on retry, so a blocked attempt
does not duplicate jobs; another queued package leaves Reprint disabled.

The System status settings card is strictly read-only; full controller
settings remain read-only in Converter V2, and persistent `$` edits and raw
controller commands are not exposed by the HMI.

The production `server.py` requires a valid sender token because it owns the
fixed sender proxy as well as the static files.

**Interactive demo:** open **http://127.0.0.1:8080/?demo=1** or use **Home → System status → Try interactive demo**. Every screen is marked **SIMULATION** and every motion-related interaction changes *only* local mock state. Demo exists to exercise navigation, confirmation dialogs, lockouts and scan/sync progress before backend integration. No demo state is a measurement, captured image or successful hardware command. Without demo mode, the page shows the live sender monitor; job-runtime, Start and protected-macro controls work only when their proxy flags and Sender capabilities both allow them, while remaining hardware actions stay unavailable.

## Deployed RPI4-HMI configuration

The machine-side deployment on 2026-11-13 uses:

- Debian 13 (Trixie) on a Raspberry Pi 4, Raspberry Pi Touch Display 2 at the
  active DSI mode **720×1280**, Wayland/labwc, and Chromium 156.
- `/home/rpi/xytheta-hmi` is the atomic symlink to
  `/home/rpi/xytheta-hmi-releases/<release-id>/`, which contains the static UI,
  settings service, and deployment units from one verified release.
- Loopback URL **http://127.0.0.1:8766/**. The existing
  `xytheta-settings.service` owns port 8765 for Wi-Fi, brightness, splash, and
  screen-power settings.
- Chromium starts with `--kiosk` at the full 720×1280 display size; the
  display-power wake path reapplies fullscreen through `wlrctl` only when the
  compositor reports that the kiosk lost that state.
- System service `xytheta-hmi-web.service` for the Python static/proxy server,
  and user service `xytheta-hmi-kiosk.service` for Chromium. The web unit
  explicitly enables both the job-runtime and fixed commissioning-macro
  proxies.
- System service `xytheta-settings.service` for the allowlisted loopback Pi
  settings and power API on port 8765.
- System service `xytheta-camera.service` for the disabled-by-default camera
  adapter on loopback port 8768.
- System service `xytheta-display-power.service` for two-stage inactivity
  display power control.
- System service `xytheta-battery-guard.service` for the X728 V2.5 75–80%
  charge-hysteresis guard.
- `~/.config/labwc/autostart` to restart the singleton kiosk service after
  labwc starts. The prior QML autostart file is backed up beside it as
  `autostart.before-xytheta-web-20261113`; the QML files remain installed for
  manual fallback.

The web unit uses `LoadCredential=sender-token:/etc/converter-v2/sender.env`.
The Python server reads the token from `$CREDENTIALS_DIRECTORY` and adds the
`Authorization` header only on loopback requests to the sender. It serves only
the allowlisted HMI files plus the routes below. Static HMI entry points,
scripts, and styles carry `Cache-Control: no-store`, so Converter V2's embedded
WebView reload picks up a newly deployed release instead of retaining stale
preview code. Both entry pages also version every script/style URL and send
`Clear-Site-Data: "cache"` on the HTML response; a phone/PWA that already has
the old document open must close or fully reload it once before those new asset
URLs can take effect:

```text
/api/sender/events
/api/sender/jobs/{id}/preview.svg
/api/sender/status
/api/sender/controller
/api/sender/controller/settings
/api/sender/controller/runtime
/api/sender/runtime-policy
/api/sender/monitor
/api/sender/diagnostics
/api/sender/storage
/api/sender/storage/integrity
/api/settings/status
/api/settings/battery
/api/settings/timeout
/api/settings/screen-off
/api/settings/brightness
/api/settings/reboot
/api/settings/poweroff
/api/camera/status
/api/camera/still
/api/camera/stream
```

With `--allow-runtime-controls`, the HMI server additionally exposes only:

```text
POST /api/sender/controller/runtime/feed-override
POST /api/sender/controller/runtime/hold
POST /api/sender/controller/runtime/pause-after-stroke
POST /api/sender/controller/runtime/resume
POST /api/sender/controller/runtime/stop
POST /api/sender/jobs/{jobId}/start
POST /api/sender/work-queue/packages/{packageId}/print
```

The feed endpoint accepts only JSON with one integer `percent` from `10` to
`200`; the hold/pause-after-stroke/resume/stop routes accept no request body.
These are job-scoped
runtime actions, not persistent controller settings. They do not require the
desktop owner lease, so the phone or laptop HMI can adjust or pause an active
job. The Sender service owns the controller boundary and final action gate.

The Start route is also bodyless and same-origin-only. The HMI server reads the
job, claims the single owner lease with its server-side token, runs Validate
and Preflight when the job state requires them, invokes Start only after Ready,
and releases the lease before returning the final job JSON. It accepts only
Uploaded, Validated, Ready, or Stopped jobs; Interrupted jobs require the
separate reviewed recovery flow.

The package-print route is bodyless, same-origin-only, and accepted only for
the FIFO-head package. The HMI server claims and releases the same owner lease
around the Sender's fixed `/api/v1/work-queue/packages/{packageId}/print`
route. Browser input cannot choose a channel, command, or upstream path. The
Sender remains authoritative for FIFO order, Validate, Preflight, freshly
arming automatic continuation after Yellow starts, and advancing C → M → K
only after trusted channel-completion and safety evidence.

With both `--allow-runtime-controls` and `--allow-commissioning-macros`, the
HMI server adds exactly two more bodyless same-origin routes:

```text
POST /api/sender/controller/commissioning/home-register
POST /api/sender/controller/commissioning/pen-up-park
```

The HMI server maps these fixed paths to the Sender's
`/api/v1/controller/home-register` and `/api/v1/controller/pen-up-park` routes.
It claims the owner lease with its server-side token, adds
`X-Commissioning-Confirm: RUN_HOME_AND_REGISTER` or
`RUN_PEN_UP_AND_PARK` itself, waits up to 610 seconds for the Sender's guarded
completion response, then releases the lease. Browser input cannot select a
command, confirmation value, header, macro number or upstream path. The Sender
still verifies real-transport enablement, hardware authority, commissioning
enablement, fresh Idle state, exact non-probe asserted-input baseline and the
macro's exact completion message followed by fresh Idle evidence.

### Operator-proxy deployment boundary

Both flags are intentional startup decisions because the same HMI origin is
published through Tailscale Serve. The deployed unit enables them because the
authenticated tailnet phone and laptop are intended to have the same typed
operator authority as Converter V2, including the two protected commissioning
actions. `--allow-commissioning-macros` is rejected unless
`--allow-runtime-controls` is also present. Do not enable either flag on a
deployment that must remain remotely monitor-only. Enabling them exposes the
typed routes above to every HMI client that can reach that server; the Tailnet
ACLs are the identity boundary. Persistent `$` settings, arbitrary G-code,
jogging, optical registration, recovery and any other macro remain unavailable
through this proxy.

The kiosk starts at the live monitor URL, not forced demo mode. **Home → System
status → Try interactive demo** remains available for simulation review.

The manual pen-change, single safe Pause, phase-aware ETA, live MAX17043
battery percentage, monitor-only embedded presentation, cache-busted asset,
phone, and desktop HMI OTA was deployed on 2026-12-22. Active release:

```text
c281917d-20261223204621
```

Previous rollback release:

```text
99f04c16-20261223204316
```

The archive SHA-256 was
`c319e05dad3786177495aca30440ad6e8db1c23877bcec92f47285c151dfee8f`.
Exactly two HMI releases remain. The active release is built from clean commit
`c281917d`; the rollback keeps clean `99f04c16`. The bundle contains only the
allowlisted HMI/deployment paths; unrelated workspace changes, including
untracked `G-code`, `host`, and `ioSender`, are not included.

Post-deploy verification showed the HMI web, user kiosk, settings, camera,
display-power, battery-guard and Sender services active. Tailnet
`/api/sender/runtime-policy` returned
`{"runtimeControlsEnabled":true,"commissioningMacrosEnabled":true}`. Both
entry documents requested `20261222-monitor` assets; the served phone and
desktop scripts contain one Pause button with no After stroke control,
`AwaitingPenChange`, sequential Cyan/Magenta/Black prompts, safe pause-boundary
handling, a 30-second-refresh battery percentage pill, phase/package ETA, and
desktop `embed=monitor` presentation.
`operator-controls.js` maps its single `canPause` policy to Sender's
`canPauseAfterStroke` capability and exposes package pen-change eligibility;
`server.py` maps the fixed pause-after-stroke and package routes.
The installed unit invokes `server.py` with both proxy flags.
`/api/sender/monitor` reported no active job/operation and an empty queue.
Sender `0a3cb029-20261223180728` remains active as PID `2227` with zero
restarts. HMI `c281917d-20261223204621` is active as PID `3255` with zero
restarts. `/api/settings/battery` returned a fresh `82.4%`, `4.08 V`, not
charging. Converter Device visual verification confirmed that `embed=monitor`
hides the sidebar/navigation and all operator/commissioning controls, shows
the live overview, metrics, battery and dedicated preview without overlap, and
leaves Operator Controls to the Windows Operator Deck. One installer curl probe
timed out at 3 seconds after receiving data, so page, script, service, visual,
and endpoint checks were repeated independently and passed. No homing, macro,
job, or motion command was sent. The Pi rebooted during verification with an
externally changed machine profile (`10.10.10.1/24`, `autoconnect=yes`), so
Sender was left `Disconnected` and that network change was not modified here;
see [`../docs/integration/MACHINE_NETWORK.md`](../docs/integration/MACHINE_NETWORK.md).

### HMI OTA

The HMI bundle has a repeatable root OTA sequence. From the repository root:

```powershell
.\hmi\tools\deploy-rpi4-hmi.ps1 `
  -RemoteHost 192.168.7.188 `
  -User rpi `
  -IdentityFile "$env:USERPROFILE\.ssh\xytheta_hmi_deploy_ed25519"
```

The OTA packages the static UI, HMI proxy, root settings/power service,
loopback camera adapter, display-power and battery-guard helpers, their system
units and module-load configuration, desktop browser console, proxy routes,
kiosk unit, Labwc autostart, and assets. It preserves an existing camera
configuration, creates a disabled default only when absent, verifies the archive
and per-file SHA-256 sums, atomically switches a versioned release, health-checks
the HMI/desktop/settings/screen-off/sender/camera paths and helper services,
and restores the prior release and units on failure. It does not modify Wi-Fi,
Ethernet, SSH, Tailscale, sender binaries, or controller settings.

See [`deploy/OTA.md`](deploy/OTA.md).

The reproducible unit and autostart files are in
[`deploy/`](deploy/). Their installed locations are:

```text
/etc/systemd/system/xytheta-hmi-web.service
/etc/systemd/system/xytheta-settings.service
/etc/systemd/system/xytheta-camera.service
/etc/systemd/system/xytheta-display-power.service
/etc/systemd/system/xytheta-battery-guard.service
/etc/modules-load.d/xytheta-battery.conf
/etc/converter-v2/camera.env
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

The 2026-12-12 read-only monitor deployment replaced the static web command
with `server.py`. Verification after restart showed:

- `xytheta-hmi-web.service` and `xytheta-hmi-kiosk.service` active;
- sender release `4209fb12-20261213023344` active/enabled with
  `hardwareAuthority=false`;
- `LoadCredential`, `PrivateDevices=yes`, and `NoNewPrivileges=yes` on the HMI
  web unit;
- loopback `/api/sender/events` returned `event: sender-state`;
- loopback `/api/settings/status` returned the live Wi-Fi and Ethernet snapshot;
- loopback `/api/camera/status` returned the disabled camera snapshot;
- both `/` and `/desktop/` returned HTTP `200`;
- `/server.py` returned `404`;
- the kiosk `ExecStart` used the live `http://127.0.0.1:8766/` URL.

### Remote access

Tailscale `1.106.5` is installed and authenticated as `rpi4-hmi`: the device has
tailnet IPv4 `100.124.145.14` and MagicDNS name
`rpi4-hmi.tail9c7564.ts.net`. Tailscale Serve publishes only:

```text
https://rpi4-hmi.tail9c7564.ts.net/          -> 127.0.0.1:8766 touch console
https://rpi4-hmi.tail9c7564.ts.net/desktop/  -> 127.0.0.1:8766 browser console
https://rpi4-hmi.tail9c7564.ts.net:8443      -> 127.0.0.1:8767 sender API
```

Camera status, stills, and MJPEG use the same authenticated HMI HTTPS origin
through `/api/camera/*`; port `8768` and ESP32 ports `80`/`81` are not published
through Serve.

`ShieldsUp=false` is required for Serve TCP traffic with Tailscale `1.106.5`.
Funnel, Tailscale SSH, subnet routes, exit-node advertising, and app connectors
remain disabled. The HMI and settings processes still bind only to loopback.
See [`../docs/integration/TAILSCALE_ACCESS.md`](../docs/integration/TAILSCALE_ACCESS.md).

Converter V2 renders the browser console in its WebView2 Device stage through
`CONVERTER_V2_DEVICE_URL`. That remains review-only: the webview receives no
host-object or upload bridge, and Start Print stays disabled until the single
authenticated sender/motion supervisor and its acknowledgements exist.

The measured browser footprint while the UI-only deployment was active was
about **384 MiB proportional set size**, with **420 MiB** total system use and
about **1.4 GiB** available on the 2 GB Pi. The disabled camera adapter adds no
upstream polling or streaming load. Recheck memory, CPU, relay throughput, and
storage after enabling the physical camera, AprilTag processing, or image
storage. Do not run a second full HMI locally merely to provide remote access.

### Local Pi settings and power

**Tools → Pi settings & power** is a real local-control screen, not demo state:

- Display brightness uses the existing allowlisted backlight endpoint.
- The 0/1/5/10/30-minute **Touch-resume splash** setting displays the Theta
  Turnstone splash over the current page; touch returns to that page.
- The 0/1/5/15/30/60-minute **Screen power off** setting puts `DSI-1` and its
  backlight to sleep; touch wakes directly to the current page. When both are
  enabled, screen-off must be at least as long as the splash timeout.
- **Network information** displays Wi-Fi and Ethernet separately. Each block
  reports interface, connection/profile, state, and every current IPv4 address;
  Ethernet also reports cable carrier, and Wi-Fi supplies the ready-to-use SSH
  target. The 2026-12-12 deployment showed Wi-Fi `192.168.7.188/22` and
  Ethernet `eth0` with **No IPv4 address / No cable** before the switch was
  installed.
- Network information is read-only. Reconnection and address changes remain
  unavailable in the browser until a reliable on-screen keyboard and a reviewed
  wired-network profile are configured.
- SSH management uses the Pi's Wi-Fi address. The obsolete wired `direct-ssh`
  NetworkManager profile was removed on 2026-12-12 after a root-only backup was
  created. The remaining `netplan-eth0` DHCP profile was then replaced by the
  inactive `converter-machine-eth0` profile: `eth0`, `10.10.10.10/24`, no
  gateway/DNS/default route, IPv6 disabled, and `autoconnect=false`.
- On 2026-12-21 the switch was installed and
  `converter-machine-eth0` was manually activated: `eth0` is connected at
  `10.10.10.10/24`, RP23CNC responds at `10.10.10.2`, and fresh Idle telemetry
  is available through the Sender. After the storm power-down on 2026-12-22,
  `eth0` again had carrier while the profile remained inactive because
  `autoconnect=false`; it was raised manually without editing settings.
  Another Pi reboot still requires the same activation. Wi-Fi remains the
  management and internet path.
- Restart Pi and Power off Pi each require an explicit confirmation dialog.
  The backend additionally requires the exact `RESTART` or `POWER OFF`
  confirmation value and accepts the POST only from the local HMI origin.

The settings service is source-controlled at
[`pi/xytheta-settings-service.py`](pi/xytheta-settings-service.py) and remains
bound to `127.0.0.1:8765`. The HMI server exposes only fixed same-origin
`/api/settings/*` proxy paths, enforces JSON size/origin checks, and does not
allow arbitrary settings-service access. Do not bind this root service to
`0.0.0.0`, expose port `8765` through Serve, or enable Funnel.

The display-power service runs as `rpi` with passive access to non-HDMI input
events. It uses `wlopm --off DSI-1` at the configured timeout and
`wlopm --on DSI-1` on wake, preserving backlight brightness. After wake it
state-guards the Chromium kiosk with:

```text
wlrctl toplevel fullscreen app_id:chrome-127.0.0.1__-Default state:-fullscreen
```

The battery guard reads the X728 V2.5 MAX17043 fuel gauge at I²C address
`0x36`, disables charging at or above 80%, resumes at or below 75%, and holds
the last valid state inside that band. A first boot or corrupt state inside the
band fails closed with charging disabled. It publishes read-only state at
`/run/xytheta-battery/status.json`; the HMI has no charger override. The
settings service validates that snapshot and exposes `/api/settings/battery`
through the same-origin proxy. Phone and desktop HMI headers refresh the
battery pill every 30 seconds; a missing, failed, or older-than-90-second
reading is shown as unavailable or stale rather than reusing an old percent as
current.

Power actions stop the HMI and its local services; they do not itself prove that
the plotter is idle or the pen is parked. The operator confirmation says so,
and a future motion supervisor must provide an authoritative interlock before
these controls are enabled during machine integration.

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
touch or automatically after four seconds.

The current banner is an original soul-forge animation centered on a large
golden **XYθ** medallion. Counter-rotating abstract rune rings, a sixfold inner
star, a steady red ward, and rising embers surround the centerpiece. The
inactivity variant shifts the rune machinery to amber.

The splash and timeout are borderless: the sigil and status content float
directly on the full-screen black/ember background with no stone frame, card,
or flame overlay. Core, rune, title, and hint opacity remain fixed; motion comes
only from slow ring rotation, drifting fog, and rising embers rather than
scale/opacity breathing. The animation uses inline SVG/CSS and keeps the
preserved CMY ring as a subdued backdrop. All motion stops and embers disappear
when reduced motion is requested.

The interface uses an original crossed-O typeface: every displayed uppercase
**O** and lowercase **o** in Turnstone Cinzel has a crossbar, including the
brand and normal interface text. The underlying HTML still contains ordinary
`O`/`o` characters, so filenames, accessible names, searching, and technical
data remain correct. The derived static font is built from the OFL Cinzel
variable font by `tools/build_turnstone_font.py`; its modification notice and
original license are packaged beside the font.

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

Theta Turnstone high-contrast UI, solid high-visibility feed and
Start/Pause/Stop controls, ~55px minimum command button heights, and readable
disabled states.
Transport actions retain their green, amber, and red identity colors even while
disabled rather than collapsing into one generic grey. The complete persistent
feed/transport deck uses a black stone-and-bronze operator-console treatment
with contrasting controls and labels. There is no misleading fake live feed or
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

1. **RUN:** live sender state opens this page automatically when the
   active job enters `Starting`, `Running`, or `Held`. It shows the job name,
   profile, revision, state, elapsed time, optional estimate/progress, path
   preview, work queue, last-10 past prints, fault/hold/recovery status, and the
   required registration plan. The fixed transport deck and desktop operator
   deck provide feed override, Start/Resume, Pause, and confirmation-protected
   Stop under Sender-reported authority and state. The FIFO-head queued package
   exposes guarded **Start package print** / **Resume package print**, and
   completed history cards expose guarded **Reprint**, on both views.
2. **TOOLS → Pen tools:** in live mode, **Home & Register** sends only guarded
   `G65 P113` through the Sender commissioning route; **Pen Lift & Park** sends
   only guarded `G65 P116`. Both require the adjacent policy, Sender capability,
   fresh Idle/no-active-job state and explicit physical confirmation. Demo mode
   remains local simulation only.
3. **JOG:** select Pen XY / Camera ZB / Rotary A, step 0.1/1/10, directional pad, lockout unless known-safe Idle (demo only; actual soft limits and homing not commissioned).
4. **TOOLS → Optical registration:** center-first optical orbit fit → unique B00 east-side theta datum → outer-ring fiducials. Artwork remains taped to the bed; AprilTags must be visible. No Hall/center sensor is presumed on the camera gantry. The demo progresses through 5 steps.
5. **INSPECT:** after verified normal end and safe pen park, optical registration → artwork scan → queued still-image package → Windows analysis and validation → Pi commit or cancel/revert acknowledgment → gate release. In demo, System status offers a **Simulate verified job completion** test path, explicitly not an actual safety signal.
6. **SYNC:** Retry and confirmation-protected Cancel & Revert UI, pending-job lockout, and simulation of acknowledged resolution.
7. **PROFILES:** current and two prior approved generations. Candidate fitting and validation belong to Windows; Pi stores approved outcomes. Displayed demo profile IDs are illustrative, never actual profiles.

A pre-print registration page derives its sequence from the existing G-code
header, not a duplicated UI choice:

| Converter mode | Registration plan |
|---|---|
| `XY only` | `G65 P111`, then existing center-only `G65 P100 Q3`; outer A index not required |
| `Xθ / Yθ` | verified `G65 P113`, which performs `P111 + P100 Q0` for center and outer index |

`P100 Q3` remains intentionally locked in the current firmware source. The HMI
selects and explains that center-only path without unlocking it. No new `P1XX`
macro is introduced.

## Required production authority for remaining locked actions

A **single authenticated Pi-local motion supervisor / sender** owns the RP23CNC connection, job lifecycle, CoreZB/Theta motion coordination, machine state and interlocks. Both HMI surfaces call only this supervisor through fixed proxy routes and never create another independent grblHAL/ioSender connection. The two protected commissioning actions use the Sender's existing `G65 P113` and `G65 P116` routes described above. Before enabling any remaining disabled action:

- Extend the stable status/events API with authoritative pen-clear/full-retract
  and park acknowledgments, homing/P100/Q3-mode evidence, camera pose,
  encoder/step uncertainty, optical-registration confidence, and sync state.
- Define acknowledged commands, idempotency keys, rejection reasons and cancellation semantics for remaining jogs, camera capture, registration and synchronization. Distinguish sender stream completion from confirmed controller execution.
- Retain the existing **M2** program-end and toolhead retract/park handshake contract in docs/integration/INTERFACES.md. Completion requires normal full-program execution, sender drain, controller Idle, full pen clearance and machine-coordinate park; a textual M2 or 100%-streamed progress alone is insufficient. Physical E-stop remains independent.
- Reject jogs when machine is not safely Idle, and reject new G-code until the previous inspection outcome is committed or an explicit cancel/revert was acknowledged. No optimistic UI unlock.
- Calibrate camera intrinsics/extrinsics and CoreZB-to-machine mapping, confirm optical center/Theta zero against actual reference, protect against fiducial occlusion, and distinguish controller A coordinates from optical Theta angles.
- Store inspection metadata/images in bounded batches on Pi 4 (2GB); Windows owns full artwork-to-executed-G-code comparison and rolling candidate evaluation. The Pi handles lightweight AprilTag detection/orbit fitting and the image queue. Optional paper fiducials may help resolve paper slip but are not mandatory.
- Camera status, bounded JPEG still, and MJPEG preview plumbing exists. Physical
  device bring-up, calibrated overlay data, scan control, and sync progress
  remain unavailable; a preview frame is not metrology evidence.

**Do not activate motion buttons merely because a server responds.** Require an audited single-authority action contract, controller and toolhead safety testing, an explicit enablement mechanism, and on-device validation.

## Smoke tests

On a development machine with Node.js, run:

    node hmi/tests/smoke.cjs
    node hmi/tests/desktop_smoke.cjs
    python -m unittest discover -s hmi/tests -p "test_*.py" -v

The dependency-free smoke script checks offline lockouts, all 16 views, live
snapshot restoration, upload-versus-Run navigation, transport lockout,
mode-specific registration, the persistent feed/transport deck,
Hold/Resume, confirmation-gated protected commissioning macros, simulated
completion, registration, scanning, sync, and direct-link Back fallback. It
passed on Node.js 25.5.0 on the Windows development host. Node.js is not
installed on RPI4-HMI, and no package was installed solely for this test. The
Python suite checks token injection and absence, the fixed preview and
commissioning routes, default-off policy, lease and confirmation-header
handling, cross-origin/body rejection, source-file denial, loopback
sender/camera enforcement, camera disabled/ready/unreachable states, bounded
still and MJPEG relay behavior, and systemd credential parsing. The `78/78`
Python suite passed on the Windows development host. The deployed Chromium page is
tested through its loopback DevTools endpoint with coordinate-level touch input.
The 2026-12-12 network-information deployment was rendered natively at
720×1280; see
[`2026-12-12-hmi-network-information.png`](../docs/research/assets/2026-12-12-hmi-network-information.png).

## Current automated checks

- All JavaScript files pass `node --check`.
- The feature inventory requires exactly 16 rendered touch views and five
  desktop sections; the smoke suites fail if a page, home tile, tool group,
  settings panel, persistent transport control, or desktop monitoring panel is
  removed.
- Live snapshot tests verify latest-state reconnect, no navigation on Upload,
  one-time Run navigation on start, no repeated navigation for the same active
  job, and disabled transport throughout monitoring.
- Snapshot stability tests verify position-only updates preserve both the Run
  page DOM and scroll position while refreshing the DRO; state/progress changes
  preserve scroll and navigation resets it. CSS contract checks lock document
  overflow and hide `.view` scrollbars.
- Live-preview tests cover the published SVG transform, `MPos - WCO`, work-A,
  plasma bands, live progress, bounded interpolation between samples, and the
  WebGL point-sprite draw contract. The HMI proxy allowlist includes only the
  fixed `live-preview.js` and `plasma-renderer.js` assets plus the authenticated
  preview route.
- Both registration plans are covered: XY-only produces `P111 + P100 Q3` and
  Xθ/Yθ produces `P113 → P111 + P100 Q0`.
- The HMI proxy passes the sender bearer token upstream, never returns it, and
  serves only fixed sender event/preview paths plus allowlisted static files.
- Commissioning tests prove both macro routes are disabled by default, require
  the runtime-control flag, accept no body, reject cross-origin and unlisted
  paths, claim/release the owner lease, and send only the exact Sender
  confirmation header for each fixed action. No lease or Sender token reaches
  the response.
- Package-queue tests prove the new print action is default-disabled and
  rejects cross-origin, bodies, and suffixes; when enabled it claims/releases
  the owner lease around the fixed `/print` route. Touch and desktop smoke
  suites cover FIFO-head enablement, non-head waiting, active-job lockout,
  second-click confirmation, bodyless POST, package-response handling, and
  retained auto-print state.
- The camera adapter makes zero upstream requests while disabled, normalizes
  device status, bounds still size and client count, relays MJPEG bytes without
  buffering a full stream, and rejects non-loopback configuration.
- HMI camera tests cover the fixed status/still/stream routes and reject
  arbitrary upstream paths. Touch/desktop smoke tests cover disabled, ready,
  and unreachable rendering without direct ESP32 image URLs.
- A real loopback sender process returned `200` SSE and SVG preview responses
  with `hardwareAuthority=false`; the uploaded job parsed as `XYOnly`.
- HMI smoke tests verify the two inactivity cards, allowlisted ordering, and
  disabled invalid choices. The Python tests cover settings validation,
  display timeout/wake/fullscreen repair, battery hysteresis/fail-closed state,
  camera relay behavior, sender proxying, and systemd credential parsing.
- The staged machine Ethernet keyfile test verifies manual `10.10.10.10/24`,
  no gateway/DNS/default route, IPv6 disabled, and autoconnect false. The
  separate 2026-12-21 bench run activated that profile and verified RP23CNC
  ping, TCP port 23, grblHAL Idle status, and the sender's fresh read-only
  controller probe.

**Not yet tested:** physical ESP32-P4 status/still/MJPEG, camera PoE and switch
port compatibility, real live-view latency and Pi load, camera field of view,
physical finger/multitouch mapping, focus trapping, touchscreen multi-hour
stability, photo transfer performance, Pi CPU/RAM during AprilTag detection,
controller alarm recovery, a motion-producing POST through the new HMI
commissioning proxy, real jog or HMI feed/hold/resume controls, or calibration
accuracy. The underlying Sender P113/P116 commissioning routes have supervised
bench evidence, but the final phone-to-HMI proxy macros must be exercised only
during a planned, physically supervised test. Never confuse a fake camera or
mock transition with machine integration.

## Files

- [index.html](index.html) — accessible shell, app bar, five-axis DRO, content viewport.
- [styles.css](styles.css) — portrait layout, nested menu cards, controls and confirmations.
- [theta-turnstone-theme.css](theta-turnstone-theme.css) — pure-black/red/gold production theme,
  Cinzel typography, stone borders, readable touch-scale overrides, and the
  XYθ-centered splash/timeout animation.
- [app.js](app.js) — hierarchical router, Back support, view templates, explicit offline/demo safety behavior.
- [live-preview.js](live-preview.js) — inline SVG rotating-bed plasma reveal
  plus renderer-neutral interpolated job and P113/P116 bed/gantry motion.
- [plasma-renderer.js](plasma-renderer.js) — WebGL point-sprite glow/core/spark
  renderer; no motion authority or controller access.
- [eta-estimator.js](eta-estimator.js) — display-only blend of calibrated
  remaining plan time and acknowledged command throughput.
- [sender-client.js](sender-client.js) — same-origin EventSource and reconnect state.
- [server.py](server.py) — allowlisted static server plus token-isolated
  sender proxy and fixed loopback camera proxy.
- [`tests/test_settings_service.py`](tests/test_settings_service.py) — mocked
  NetworkManager contract tests for Wi-Fi/Ethernet address reporting.
- [`tests/test_monitor_proxy.py`](tests/test_monitor_proxy.py) — fake sender,
  bearer isolation, preview, path, and credential tests.
- [`tests/test_machine_ethernet_profile.py`](tests/test_machine_ethernet_profile.py)
  — static/no-default machine-network contract.
- [`pi/xytheta-camera-service.py`](pi/xytheta-camera-service.py) — separate
  loopback ESP32 status, still, and MJPEG adapter with no motion interface.
- [`tests/test_camera_service.py`](tests/test_camera_service.py) — fake-camera
  disabled, ready, unreachable, still, stream, bound, and config tests.
- [`deploy/`](deploy/) — installed systemd and labwc startup definitions.
- [`deploy/install-hmi-release.sh`](deploy/install-hmi-release.sh) — Pi-side
  checksum, health gate, atomic activation, and rollback.
- [`deploy/OTA.md`](deploy/OTA.md) — HMI OTA operator and recovery procedure.
- [`tools/deploy-rpi4-hmi.ps1`](tools/deploy-rpi4-hmi.ps1) — Windows bundle and
  SSH deployment command.
- [`deploy/networkmanager/converter-machine-eth0.nmconnection`](deploy/networkmanager/converter-machine-eth0.nmconnection)
  — staged isolated machine Ethernet profile.
- [`deploy/xytheta-camera.service`](deploy/xytheta-camera.service) and
  [`deploy/camera.env`](deploy/camera.env) — hardened loopback camera unit and
  disabled-by-default device configuration.
- [`pi/xytheta-settings-service.py`](pi/xytheta-settings-service.py) —
  allowlisted local display, timeout, network-status, restart, and power-off
  endpoint.
- [`pi/xytheta-display-power.py`](pi/xytheta-display-power.py) — passive input
  watcher, `wlopm` power control, and wake fullscreen repair.
- [`pi/xytheta-battery-guard.py`](pi/xytheta-battery-guard.py) — X728 V2.5
  MAX17043 reader and GPIO16 75–80% charge-hysteresis service.
- [`tests/test_display_power.py`](tests/test_display_power.py) and
  [`tests/test_battery_guard.py`](tests/test_battery_guard.py) — dependency-free
  timing, wake, fullscreen, decoding, hysteresis, and fail-closed tests.
- [desktop/theta-turnstone-desktop.css](desktop/theta-turnstone-desktop.css) — wide browser-console
  theme over the existing five-section desktop layout.
- [`assets/turnstone-frame.svg`](assets/turnstone-frame.svg) — original transparent-centre
  carved-stone border used by both UI surfaces.
- [`assets/Cinzel-VariableFont_wght.ttf`](assets/Cinzel-VariableFont_wght.ttf)
  — original OFL display-font source.
- [`assets/TurnstoneCinzel-Regular.ttf`](assets/TurnstoneCinzel-Regular.ttf) —
  generated crossed-O display font used by the UI.
- [`assets/OFL-Cinzel.txt`](assets/OFL-Cinzel.txt) and
  [`assets/TURNSTONE-FONT-NOTICE.txt`](assets/TURNSTONE-FONT-NOTICE.txt) —
  font license and modification notice.
- [`tools/build_turnstone_font.py`](tools/build_turnstone_font.py) —
  reproducible OFL derivative builder.
- [`assets/cmy-ring-v12.png`](assets/cmy-ring-v12.png) — preserved CMY-ring
  artwork used by the themed startup and inactivity splash.
- [Project HMI specification](../camera-inspection/touchscreen.md) — architecture, navigation and integration requirements.
