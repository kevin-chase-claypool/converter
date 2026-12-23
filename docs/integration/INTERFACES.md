# Integration Interfaces

Logical contracts live here. Exact terminals, conductors, wire colors, voltage
domains, and verification status live in the authoritative
[`../hardware/WIRING_TABLE.md`](../hardware/WIRING_TABLE.md).

## Seam ownership

Every contract in this document joins two level-1 systems defined in
[`../architecture/SYSTEM_ARCHITECTURE.md`](../architecture/SYSTEM_ARCHITECTURE.md).
Changing one side of a seam means updating both documents in the same commit.

| Section | Systems joined |
|---|---|
| Host to grblHAL | 1 Host planning and operator to 2 Motion control |
| HMI to Pi-local settings | 1 Host operator interface to the Raspberry Pi OS host |
| Axis and unit convention | 1 to 2, binding on 3 through the measured 12.0332:1 drive ratio |
| RP23CNC to stepper drivers | 2 to 3 |
| Homing and magnetic bed calibration | 2 and 5, with the registered G54 frame handed to 1 |
| grblHAL to toolhead | 2 to 4, with completion status sourced from 5 |
| Toolhead internal interfaces | inside 4, with sensor elements owned by 5 |
| Safety invariants | 7, binding on 1-6 and 8 |

## Host to grblHAL

Transport is not yet fixed. Candidate transports are USB serial, Ethernet, and
SD card.

The converter emits:

| Command | Contract |
|---|---|
| `G21` | Millimeters |
| `G90` | Absolute positioning |
| `G94` | Units-per-minute feed mode |
| `G17` | XY plane selection |
| `G54` | P100-registered pen-at-bed-center work-coordinate frame |
| `G0 X Y A F` | Pen-up travel |
| `G1 X Y A F` | Pen-down coordinated move |
| `M3` | Toolhead ENGAGE: seek paper, then hold target force |
| `M5` | Toolhead PEN_CLEAR: release paper by load-cell threshold, then add a calibrated clearance pulse |
| `G4 P...` | Fixed toolhead settling delay |
| `G65 P115 Q0/Q1` | RP23CNC-local GP27/`PRB` completion wait, emitted by converter default since 2026-10-04; `Q0` is the opening clear check and `Q1` requires a new M3/M5 completion edge |
| `M65 P0` / `M64 P0` | Assert/release Aux0/GP28; at end of print this requests the toolhead full retract to GP2 |
| `G53 G0 X Y` | End-of-print machine-coordinate park; clears the pen off the bed. Requires a machine frame: it is only meaningful after homing (`G65 P113`/`P111`), and an unhomed controller does not build the X/Y soft-limit envelope that guards it |
| `G65 P116` | Manual PEN UP + PARK: normal M5 clear, `P115` clear proof, GP2 full-retract request, physical X/Y home, then the off-bed `G53` park |
| `M2` | Program end |

Unknown or unsupported commands must cause an explicit error during test, not
silent motion.

### Fixed-angle multi-file SVG output

The Convert page may export four separate external SVG layers as one set. The
Photo-based CMYK save path also exports its four screened inks as one set.
The files remain independent programs, but they share:

- one SVG page size from the first selected file;
- one `frame_center_mm` and scale;
- one stationary paper-space image; and
- fixed bed angles `K 0`, `Y 22.5`, `C 45`, `M 67.5` degrees.

Each layer is pre-rotated against its parked bed angle. The emitted machine X/Y
therefore cancels that rotation on paper: the picture remains stationary while
the sinusoidal direction changes. The set manifest uses
`kind: fixed-angle-layer-set`, version 2, and records the frame, reach, angle
map, per-layer A identities, and per-program bounds. Every emitted file must
pass the normal bed-step, A-rate, reach, pen-envelope, and path-tolerance
guards. This is software-coordinate evidence, not a physical registration
result.

CMYK writes `kind: cmyk-print-set`, version 7. Ordinary styles record one
`a_schedule_identity`, shared trajectory fingerprint, peak, travel, and maximum
interpolation step; every G-code header uses the `shared A trajectory` label.
All three production Wave styles instead record one
`fixed-bed-angle-*` family,
`xy_geometry_mode: shared_paper_frame_bed_rotated_xy`,
`parked_a_rotates_xy: true`, and the K/Y/C/M bed-angle map. Each file contains
exactly one startup A command (`K 0`, `Y 22.5`, `C 45`, `M 67.5` bed
degrees), then X/Y-only travel and drawing moves. The paper-frame image is
pre-rotated into the parked bed frame, so the bed restores the image position
while keeping only the sinusoid direction rotated.

The native Converter V2 workspace uses
`CmykFixedAngleGCodeGenerator`: each file establishes `X0 Y0 A0`, tilts once
to its fixed bed angle, then emits X/Y-only motion. Fixed Wave tilts pair with
machine-Y-complement paper screen angles so rows map to machine Y and
amplitude maps to machine X. Wave styles default to a per-channel row-locked
projection at the channel's screen and fixed-bed angles; the common XY
translation is removed so P100 owns centering, and each row-locked header
records row angle, projection maximum, full profile fingerprint, and zero
shared translation. The projection averages the full bed-frame correction
across the perpendicular at each along-row position, stores it in the declared
screen basis, reconstructs the bed vector, and then applies the fixed bed
rotation. Raw compensation remains an ordinary-pattern field and a
diagnostic Wave opt-out.

The desktop workspace's corner-fiducial checkbox starts unchecked. While it is
off, emitted G-code contains no `(registration mark ...)` comments and its
manifest records `registration.evaluated: false`,
`registration.status: not_evaluated`, and physical registration unverified.
Checking it emits four corner registration fiducials per ink and enables the
registration audit.

The version-1 `*.cmyk-alignment.json` contract accepts `"yellow"` or legacy
`"cyan"` as `referenceChannel`; that channel's measured displacement must be
zero. An A0 measurement is a machine-frame tip displacement `D`. For fixed
parked angle `theta`, Converter V2 applies paper-space correction
`O = -R(-theta)D` using C45 / M67.5 / Y22.5 / K0. Yellow is the production
reference for the Y-C-M-K order; importing a yellow-reference file may therefore
make cyan's correction nonzero.

`CmykSharedAGCodeGenerator` remains a low-level rotating-A parity API for
ordinary screens, with one
`A schedule shared-a-<fingerprint>` identity and a `shared A trajectory` frame
header. Its four programs sample the same paper-X bed-angle schedule before
applying per-channel screen angles, pen offsets, and raw or row-locked
compensation. Production Wave styles are rejected by that low-level generator
and use the fixed-angle workspace contract above. Native publication may include
`aTrajectoryMode: shared_paper_x_schedule` and `sharedAExactTrajectory` with the
audited fingerprint, peak, travel, maximum step, angle, and identity; this is
native manifest version 1 evidence, separate from the Python version-7
manifest fields described above. The desktop CMYK stage invokes this same
publisher, producing `<stem>-cyan.gcode`, `<stem>-magenta.gcode`,
`<stem>-yellow.gcode`, `<stem>-black.gcode`, and `<stem>-set.json` through one
transactional commit.

## HMI to Pi-local settings

The Raspberry Pi settings API is a separate allowlisted interface from the
machine-control path. It listens only on `127.0.0.1:8765`; it must not be bound
to the LAN or exposed through Tailscale Funnel. The HMI server owns a bounded
same-origin `/api/settings/*` adapter for the touch and browser surfaces.

Converter V2 may display that HMI inside a desktop WebView2 Device stage using
a configurable HTTP/HTTPS URL. This is a presentation boundary only. The
webview has no host objects, web-message bridge, file-upload authority, or
controller connection. Adjacent Device controls use the separate typed Windows
sender client. Disk-only Upload requires the authenticated sender and matching
profile; Start Print additionally requires hardware authority and fresh
safe-state evidence. The send control exposes **Upload only** and **Upload and
print**; the latter starts a new upload/validate/preflight/start sequence and
cannot reuse older Ready evidence. Loading a responsive page is not proof of Idle, pen
clearance, registration, or job acceptance.

Tailscale `1.106.5` publishes the HMI at
`https://rpi4-hmi.tail9c7564.ts.net/`, the browser console at `/desktop/`, and
the sender API at port `8443`. Serve remains tailnet-only with Funnel disabled.
`ShieldsUp=false` is required because this Tailscale version rejects Serve TCP
traffic while Shields Up is enabled. Tailscale SSH, subnet routes, and app
connectors remain disabled. HMI `8766`, settings `8765`, and sender `8767`
remain loopback-only. See [`TAILSCALE_ACCESS.md`](TAILSCALE_ACCESS.md).

The HMI web service is no longer a bare static server. It serves the fixed touch
console, the wide `/desktop/` browser console, and these same-origin paths:

| HMI route | Upstream sender contract |
|---|---|
| `GET /api/sender/events` | authenticated `GET /api/v1/events` SSE |
| `GET /api/sender/jobs/{id}/preview.svg` | authenticated bounded G-code X/Y preview |
| `GET /api/sender/status` | authenticated sender service/probe status |
| `GET /api/sender/controller` | authenticated read-only controller probe |
| `GET /api/sender/monitor` | authenticated monitor snapshot |
| `GET /api/sender/diagnostics` | authenticated sender diagnostics |
| `GET /api/sender/storage` | authenticated storage diagnostics |
| `GET /api/sender/storage/integrity` | authenticated read-only integrity results |
| `GET /api/sender/runtime-policy` | whether this HMI proxy enables runtime and protected commissioning routes |
| `POST /api/sender/controller/runtime/feed-override` | typed feed override, `10..200` |
| `POST /api/sender/controller/runtime/hold` | active-job feed hold |
| `POST /api/sender/controller/runtime/pause-after-stroke` | Sender-owned hold after next P115-confirmed pen-clear |
| `POST /api/sender/controller/runtime/resume` | active-job resume |
| `POST /api/sender/controller/runtime/stop` | active-job controlled stop |
| `POST /api/sender/jobs/{id}/start` | bodyless Validate/Preflight/Start of a permitted job |
| `POST /api/sender/work-queue/packages/{id}/print` | bodyless, owner-leased FIFO-head package Validate/Preflight/Start with Sender-owned Y→C→M→K continuation |
| `POST /api/sender/controller/commissioning/home-register` | bodyless guarded Sender `G65 P113` through the HMI-owned lease and confirmation header |
| `POST /api/sender/controller/commissioning/pen-up-park` | bodyless guarded Sender `G65 P116` through the HMI-owned lease and confirmation header |
| `GET /api/settings/status` | loopback settings `GET /status` |
| `GET /api/settings/battery` | read-only MAX17043 charge, voltage, charging, and snapshot age |
| `GET /api/settings/timeout` | loopback settings `GET /timeout` |
| `POST /api/settings/brightness` | loopback settings `POST /brightness` |
| `POST /api/settings/timeout` | loopback settings `POST /timeout` |
| `POST /api/settings/reboot` | loopback settings `POST /reboot` |
| `POST /api/settings/poweroff` | loopback settings `POST /poweroff` |
| `GET /api/camera/status` | loopback camera `GET /api/v1/status` |
| `GET /api/camera/still` | loopback camera `GET /api/v1/still` |
| `GET /api/camera/stream` | loopback camera `GET /api/v1/stream` MJPEG |

The Python proxy reads the sender token from
`$CREDENTIALS_DIRECTORY/sender-token`, supplied from
`/etc/converter-v2/sender.env` by systemd `LoadCredential`. Browser JavaScript
never sees the bearer token, owner-lease token, or raw G-code. The proxy
rejects arbitrary upstream paths and refuses a non-loopback sender URL.
Allowlisted static HMI assets carry `Cache-Control: no-store`; Converter V2's
WebView reload clears its disk/cache storage and calls a real CoreWebView2
reload so new preview/operator code replaces stale cached assets.
Settings and operator mutations require same-origin browser requests and
bounded bodies. With `--allow-runtime-controls`, the phone touch view and
laptop `/desktop/` view expose feed override, Start/Resume, Pause, Stop, and
FIFO-head package Start/Resume plus manual pen-change confirmation. The single
**Pause** button posts the fixed bodyless `pause-after-stroke` route; Sender continues
the current stroke and holds the stream only after the next acknowledged M5
and P115 pen-clear. The pending request lives in Sender memory and survives a
browser disconnect; Resume releases the same stream without a mid-stroke hold.
Job Start claims the owner lease server-side,
runs Validate/Preflight as required, calls Sender Start only from Ready, and
releases the lease before replying. Package Start/Resume maps one fixed
bodyless route to Sender `/api/v1/work-queue/packages/{id}/print`; the HMI owns
only the short-lived lease, while Sender enforces FIFO order and starts Yellow
or the first incomplete channel before owning C → M → K continuation.
Manual-mode packages enter `AwaitingPenChange` after each parked channel and
ask only for the next color in Y→C→M→K order; registration is retained.
The separate `--allow-commissioning-macros` flag requires runtime controls and
adds only the two fixed commissioning rows above. Their browser requests carry
no command, body, confirmation value or upstream path: the HMI server attaches
the token, claims/releases the owner lease and supplies the exact fixed Sender
confirmation header. The phone enables the controls only from reported hardware
authority, commissioning capability, no active job and a connected fresh Idle
probe with no active operation. Uploads, persistent settings, jogging, other
macros, recovery, and optical registration remain unavailable through the HMI
proxy.

The HMI web unit remains loopback-only behind tailnet Serve. Active release
`c281917d-20261223204621` (rollback
`99f04c16-20261223204316`) enables both proxy flags. Post-deploy
`/api/sender/runtime-policy` returned both
`runtimeControlsEnabled=true` and `commissioningMacrosEnabled=true`; the Sender
reported `grblhal-telnet`, hardware authority and commissioning capability true,
no active job or operation, and an empty work queue before a later external Pi
reboot left controller observation `Disconnected`.
After the storm power-up, the existing isolated Ethernet profile was raised
without changing its settings; the default route stayed on Wi-Fi. Both HMI
documents requested `20261222-monitor` assets, and the served scripts
passed one Pause/no After stroke, AwaitingPenChange, sequential prompt,
pause-boundary, phase/package ETA, and battery-pill checks. The battery
endpoint returned a fresh MAX17043 snapshot; the Converter embedded HMI in
`embed=monitor` mode was visually verified with no sidebar/operator controls
and no card overlap. The installed
proxy contains the fixed `/print`, `/pause-after-stroke`, and
`/api/settings/battery` routes. No motion-producing request was sent during
verification.

The active Sender release is `0a3cb029-20261223180728` (rollback
`514cd54f-dirty-20261223021152`), PID `2227`, `NRestarts=0`. It includes
non-fatal initial connect, established-poll detach/dispose cleanup, manual
pen-change mode, pause-after-stroke, and phase telemetry. The live reconnect
path is regression-tested on loopback and deployed; no physical link drop was
induced during OTA verification.

During final UI verification the Pi rebooted and its runtime
`converter-machine-eth0` profile came back as `10.10.10.1/24`,
`autoconnect=yes`, differing from the repository profile. This was not changed
by the deployment. The controller Telnet endpoint reset before its banner, so
Sender remained disconnected with no active job/operation; runtime network
settings were left untouched.

HMI deployment uses `/home/rpi/xytheta-hmi-releases/<release-id>` with
`/home/rpi/xytheta-hmi` as the atomic active symlink. Active release
`c281917d-20261223204621` and rollback
`99f04c16-20261223204316` are deployed. The OTA transaction owns only
HMI/static files, the desktop console, loopback proxy, root settings service,
units, and autostart. NetworkManager, SSH, Tailscale, sender releases,
controller, and firmware remain outside the transaction.

The Windows Converter V2 Device stage now uses
`ConverterV2.Sender.Client` for the mutation boundary. It authenticates with a
user-environment bearer token, acquires the single owner lease, uploads exact
strict-UTF-8 G-code with SHA/profile/idempotency identity, validates the stored
hash, and evaluates Preflight. It never renders or persists the token in the
repository.

The workflow gate distinguishes non-motion upload from motion authority:

| Capability | Required evidence |
|---|---|
| Upload + Validate + Preflight | planned job, authenticated sender, matching profile |
| Start Print | upload evidence, `hasHardwareAuthority=true`, current Ready safety, matching revision |
| Upload + fresh preflight + Start | hardware authority, then a new upload/validate/preflight sequence that returns Ready |
| CMYK Upload and print | authenticated sender, passed four-program manifest, `hasHardwareAuthority=true`, FIFO head, fresh safety for each channel, and verified completion before continuation |
| HMI CMYK package Start/Resume | runtime policy enabled, `hasHardwareAuthority=true`, `canStartMotion=true`, connected fresh Idle/no active operation, no active job, and target package at FIFO head |
| HMI Pause | runtime policy enabled, authority, active Running job, and a P115-confirmed clear boundary in the stream; Sender holds at that boundary |

An older Ready result cannot authorize a new upload or a combined action.
Preflight rejection reasons are shown to the operator while the job remains
Validated. Converter V2 and the HMI operator channel both reach the same
authenticated tailnet Sender; the HMI Start route reuses this safety sequence
and fails closed when authority, observation freshness, profile, or lease
evaluation does not pass.

### CMYK print packages and work queue

The Converter V2 Device stage can submit the current audited
`cmyk-print-set` as one package when `kind` is `cmyk-print-set`, `passed` is
true, the manifest profile matches the configured sender profile, and all four
referenced `c`/`m`/`y`/`k` programs match the manifest SHA-256 and byte count.
The Windows client sends one owner-leased JSON request to
`POST /api/v1/work-queue/packages`; the body carries the package name, profile,
manifest name, idempotency key, `penChangeMode` (`Automatic` or `Manual`), and
four programs. The sender canonicalizes the
programs to **Y → C → M → K**, persists all four immutable jobs, and records a
single `QueuedPrintPackage`. Failure during package creation rolls back jobs it
created; repeating the same content or idempotency key returns the existing
package.

`GET /api/v1/work-queue` and the `workQueue` field of `/api/v1/monitor`,
`/api/v1/events`, and the HMI monitor snapshot expose:

- `queue`: FIFO packages with `order: ["Y","C","M","K"]`, per-program state,
  `currentChannel`, completed count, pen-change mode, and per-program duration/
  line metadata for package ETA;
- `pastPrints`: completed packages, newest first, capped at 10;
- `maximumPastPrints: 10`.

The queue is sender-owned and ordered. `POST /api/v1/jobs/{id}/start` rejects a
program from any package behind the queue head, a package program whose earlier
Y→C→M→K channel is not complete, and any unrelated job while queued packages
wait.

`POST /api/v1/work-queue/packages/{packageId}/print` is the owner-leased
Upload-and-print continuation entry. It requires the package to be the FIFO
head, validates/preflights/starts its first incomplete Y→C→M→K channel, and
arms an in-process continuation only after that channel reaches Running. When
the trusted core `AcknowledgeJobCompletionAsync` boundary records normal M2,
sender-drained, controller-Idle, full-pen-clear, and parked evidence, the
sender adds the completed channel to the immutable job record, validates the
next channel, reads a fresh safety snapshot, and starts it only if Preflight
and Start both pass. Safety failure, Stop, or Fault disarms continuation and
sets the package to Blocked/terminal; an operator can explicitly retry.
Continuation is never persisted across a sender restart, so reboot cannot
resume motion from stale safety evidence. There is no HTTP completion route.
The real grblHAL transport now produces verified completion evidence and the
supervisor consumes it automatically; mock mode still cannot produce it, so
packages stay queued without an explicit test completion call.
Each generated channel ends with M5 PEN_CLEAR, optional commissioned full
retract, measured G53 park, and M2. Trusted completion of a registration-
preserving channel retains the existing home/P100 G54 evidence and refreshes
clear/park facts, so Y → C → M → K does not repeat Home & Register and has no
wall-clock evidence expiry. Stop/reset, fault, disconnect, Sender restart, or
a program containing a home/work-coordinate mutation still clears the evidence.

The phone touch HMI, `/desktop/` browser console, and embedded Converter V2
Device console expose the same confirmation-protected **Start package print**
or **Resume package print** action on the FIFO-head queued package. The fixed
same-origin HMI route is bodyless and uses the HMI server's owner lease; the
browser cannot choose a channel or upstream path. Non-head packages remain
disabled and show the FIFO wait. The Sender still starts Yellow first for a new
package (or the first incomplete channel on resume) and continues C → M → K
only after trusted completion and fresh safety checks.
With `penChangeMode: Manual`, trusted completion parks the channel, keeps
registration valid, clears auto-continuation, and reports
`AwaitingPenChange`; the same queue action then asks specifically for Cyan,
Magenta, or Black, one channel at a time. Confirming starts only that next
channel and rearms the stop-before-next-change behavior.

Authenticated diagnostics add read-only status/storage/integrity/support-bundle
routes. Integrity inspection never modifies or quarantines a job, and support
ZIPs exclude raw G-code plus bearer/lease secrets. Token rotation is deliberately
outside the HTTP interface: a root Pi helper checks Idle/no-active-job state,
atomically preserves non-token environment settings, restarts sender and HMI
proxy, verifies new-token health, and rolls back on failure. The Windows wrapper
updates the current user environment without printing the token.

The staged Pi sender supervisor contract is documented in
[`SENDER_SUPERVISOR_API.md`](SENDER_SUPERVISOR_API.md). Its current
implementation binds `127.0.0.1:8767`, requires a bearer token of at least 32
characters on every `/api` route, caps job uploads, and exposes job lifecycle
operations. It uses a mock job transport and reports
`hasHardwareAuthority=false`.

Each uploaded job records the converter's `bed motion` header as `XYOnly`,
`XThetaYTheta`, or `Unknown`. The pre-print registration selection is therefore
derived from the program rather than a second UI checkbox:

- `XYOnly` requires the bed center/G54 X/Y registration only, using the existing
  `G65 P111` then `G65 P100 Q3` path. Q3 remains locked pending center-only
  production review and cannot be executed by the current HMI.
- `XThetaYTheta` requires center plus outer A-index registration, using the
  verified `G65 P113` wrapper (`P111 + P100 Q0`).

No new `P1XX` macro or parallel registration implementation is introduced.

The service also has a disabled-by-default, read-only grblHAL probe. When
configured, it opens one TCP connection to the configured controller endpoint,
captures the banner, sends only `?`, and reports the latest state, alarm,
machine position, freshness, and reconnect error. The probe is separate from
the mock job transport and has no G-code, macro, jog, or motion command channel.
It is not connected to the HMI or Windows Device stage.

The service is deployed on the Pi4 under
`converter-v2-sender.service` from an atomically switched versioned release.
The deployment verified the loopback listener and mock/no-authority health
state while leaving `xytheta-hmi-web.service` active. The mock service account
has no serial-device access. OTA touches only the sender release, unit,
environment, state, service account, and sender service state; the deployment
and rollback procedure is in
[`../../v2/deploy/rpi4/README.md`](../../v2/deploy/rpi4/README.md).

All sender mutations now require one short-lived owner lease in addition to the
bearer token. The persisted job gate is
`Uploaded -> Validated -> Ready -> Starting -> Running`; Preflight and Start
require current controller Idle, home, P100 registration, pen-clear, matching
profile, plan hash, and revision. Off-bed park is optional pre-start evidence.
The default mock
configuration remains fail-closed. When the opt-in real grblHAL transport is
selected, `ControllerMachineSafetyStateSource` accepts volatile evidence
created by exact successful `G65 P113` or `G65 P116` completion messages
followed by two consecutive fresh Idle status reports. P113 records home,
registration, and pre-start pen-clear from its M5 clearance dwell while
leaving `parked=false`; P116 optionally adds P115-confirmed full retract and
off-bed park. Elapsed time does not expire this evidence; stop/reset, alarm or
transport fault, disconnect, and service restart clear it. An accepted normal
completion retains home/P100 registration and refreshes clear/park evidence
when the program used registration-preserving converter commands; a program
containing a home/work-coordinate mutation clears the retained evidence. The
provider rejects stale controller observation,
plan-hash failures, and any non-probe `Pn:` set different from the configured
exact baseline. The baseline defaults empty; the verified RP23U5XBB `ZA`
setting can be selected explicitly. The dynamic clear-ready/contact-ready
probe assertion `P` is excluded from that baseline. Its two typed
commissioning routes require the owner lease,
an exact confirmation header, explicit hardware authority, and the separate
commissioning flag. Interrupted recovery requires explicit `REVIEWED_SAFE`
confirmation and moves to Stopped, never Running. See
[`SENDER_SUPERVISOR_API.md`](SENDER_SUPERVISOR_API.md) and
[`ADR-026`](../decisions/ADR-026-single-owner-safety-gate.md).

Sender monitor snapshots and SSE events include the live `controllerProbe`
observation plus optional `activeOperation` and start time. Emit-on-change
covers controller state, position, freshness, and active operation even when
the sender job sequence is unchanged. Converter V2 uses the same commissioning
routes for guarded operator controls. With its commissioning proxy enabled,
the phone HMI sends only the two fixed relay requests after the same
capability/state gate and explicit physical confirmation. Both surfaces render
machine state and DRO from the probe and label P113/P116 as BUSY while their
foreground commissioning poller reads live status—including position, full A,
active operation, WCO/WPos when supplied, and a best-effort `$#` G54 offset
query—so the live bed/gantry view moves during the macro. Ordinary background
polling stays suspended during the exclusive foreground read.

| Endpoint | Contract |
|---|---|
| `GET /status` | Read display brightness plus separate Wi-Fi and Ethernet interface, connection/profile, state, carrier, gateways where present, and all IPv4 addresses |
| `GET /timeout` | Read the stored HMI inactivity timeout in minutes |
| `POST /brightness` | Set raw panel brightness from 1 through 31 |
| `POST /timeout` | Set inactivity timeout to 0, 1, 5, 10, or 30 minutes |
| `POST /reboot` | Request a host reboot only with body `{"confirm":"RESTART"}` |
| `POST /poweroff` | Request host power-off only with body `{"confirm":"POWER OFF"}` |

Direct browser mutations to the settings service must originate from
`http://127.0.0.1:8766` or `http://localhost:8766`. Tailnet browsers use the
HMI `/api/settings/*` adapter, which requires the request origin to match the
current HMI host and forwards only the fixed server-side route. The UI asks for
operator confirmation before restart or power-off, and the backend independently
repeats the explicit confirmation check. A second system action while one is
pending is rejected.

These settings affect only the Raspberry Pi host. A reboot or power-off request
does not prove grblHAL Idle, pen clearance, park completion, or safe loss of
motion power. During real machine integration, the controls must additionally
consult the single sender/motion supervisor before becoming enabled. Do not
expose port `8765` directly; remote settings use only the reviewed same-origin
HMI adapter.

## Pi to ESP32-P4 camera

The selected inspection camera is a separate stationary ESP32-P4-ETH device on
the isolated machine Ethernet subnet. Its planned address is
`10.10.10.20/24`; official-compatible HTTP control/UI uses port `80` and MJPEG
preview uses port `81`.

The Pi's NetworkManager profile is `converter-machine-eth0`, `eth0`,
`10.10.10.10/24`, no gateway/DNS, no default route, IPv6 and link-local
disabled, and `autoconnect=false`. On 2026-12-21 the profile was manually
activated after the switch installation: `eth0` reported carrier and connected,
RP23CNC at `10.10.10.2` answered ping and Telnet port 23 as `GrblHAL 1.1f`,
and the sender's read-only probe became fresh `Idle` at zero position. Wi-Fi
remained the management/default-route path. After the storm power-down,
`eth0` had carrier but the manual profile was inactive until re-raised on
2026-12-22; no network settings changed, and Sender connected to fresh Idle
again with hardware authority enabled. `autoconnect=false` still means a
future Pi reboot needs the same deliberate activation. See
[`MACHINE_NETWORK.md`](MACHINE_NETWORK.md) for the switch-install activation
and rollback sequence.

The Pi adapter uses `/api/get_camera_info`, `/api/capture_image`, and `/stream`
and is defined by `ConverterV2.Camera.Abstractions`. Its separate
`xytheta-camera.service` process binds only to `127.0.0.1:8768`; preview and
stills are proxied through that service rather than exposing the camera
directly to the HMI or machine controller. The root-controlled
`/etc/converter-v2/camera.env` defaults to `CAMERA_ENABLED=false`, so the
installed service performs no upstream request until an operator enables it
after physical camera/network verification.

The service exposes only `GET /healthz`, `/api/v1/status`, `/api/v1/still`, and
`/api/v1/stream`. Still responses are size-bounded. MJPEG bytes are relayed
without buffering a complete stream and concurrent stream clients are capped.
The HMI refuses a non-loopback camera-service URL and exposes only the three
fixed same-origin browser routes in the table above. No arbitrary camera URL or
config write path is reachable from a browser.

The software path is staged on RPI4-HMI. The machine Ethernet switch and
RP23CNC path are now installed and verified, but the physical ESP32-P4 camera
has not been connected or tested. The expected camera state remains `Disabled`;
if enabled before the device is present, the honest state is `Unreachable`
rather than a fabricated feed.

The camera cannot send G-code, jog, home, select a motion profile, or unlock
job controls. Camera status and capture interfaces are independent of
`IControllerTransport` and the read-only grblHAL probe. The exact API,
measurement metadata, PoE, and coverage requirements are in
[`CAMERA_DEVICE_API.md`](CAMERA_DEVICE_API.md) and
[`../../camera-inspection/STATIONARY_CAMERA_ARCHITECTURE.md`](../../camera-inspection/STATIONARY_CAMERA_ARCHITECTURE.md).

The desktop converter preselects the owner-promoted expanded centered dense-v3
host-side bed-compensation profile `f85ec410dbac` and may transform the planned
work coordinates before emission. It retains the measured `165.100 mm` field
from profile `18bfb4ed1c33` and extends its local-affine correction by
`14.900 mm` to the `180.000 mm` gantry-reach radius. The Machine-tab path
remains editable, and an empty path selects the uncompensated path. The CMYK
tab also offers an ordinary-screen **XY only + 22.5-degree ink offsets**
choice. It parks Yellow/Cyan/Black/Magenta at `0/22.5/45/67.5` bed degrees,
pre-rotates each paper-frame plate into its parked machine frame, and then
emits only X/Y drawing motion. Each file has one startup A command; the image
remains registered while the parked angles create the additive screen
orientation. The three production Wave styles (**Wave screen - equidistant
rows**,
**Variable-depth Wave - fixed baselines**, and **Variable-depth Wave -
fidelity (tone density)**) keep this profile by default through their spacing
guard, but evaluate it as a **row-locked projection**. For each
along-row coordinate, the full measured field is converted to bed
coordinates and averaged across the perpendicular coordinate. The averaged
bed vector is interpolated in the declared screen basis and reconstructed to
bed XY before the bed-angle rotation, so every parallel row receives the same
row-common displacement. The raw across-row variation is incompatible with a fixed
row lattice and is not applied. Equidistant rows also require constant
instantaneous spacing. Fixed-baseline variable depth preserves only the equal
baseline pitch, so visible row gaps may vary while rows remain ordered and
clear of the pen envelope. Unchecking the guard applies the raw field and
accepts non-uniform baselines. Other screen styles continue to inherit the raw
selected profile:

```text
G54 machine X/Y = R(theta) * bed X/Y + correction(theta, bed X/Y)
```

This is an internal host mapping, not a new controller command or unit. The
existing planner still chooses `theta`; compensation is added after that
selection and after P100 registration. P100 remains the sole owner of the
physical centre and A index. The profile declares XY coverage and a 5 mm
correction bound, and planning stops beyond either guard. Of that declared
coverage, `0-165.100 mm` comes from the dense-v3 measurements; the outer
`14.900 mm` annulus is local-affine extrapolation pending an edge-band print.

Planning converts the configured machine reach into a smaller tool-centreline
radius by reserving the active profile's maximum correction and half the
physical pen width. Every emitted `G0/G1` point is then re-read from the final
program text and rejected if the path or physical ink envelope exceeds the
configured reach. This is a host-side guard; grblHAL soft limits remain the
final controller enforcement.

Compensated G-code uses the transformed and subdivided points;
row-locked Wave G-code additionally identifies the full profile fingerprint,
projection maximum, and per-ink row angle in its header. Its set manifest
records `row_locked_projection` rather than claiming the raw field was applied.
Production Wave G-code also records the final fitted baseline pitch, origin,
row count, effective screen angle, and a per-contour row/baseline annotation.
Wave rows, including the native `waves_color` default, and separate adaptive
line-screen runs are emitted serpentine: the first row runs along +X-local and
the next row runs back along -X-local, continuing alternately. Pen-up moves
therefore step locally to the next row instead of returning across the full
artwork width. Row indices, baselines, waveform coordinates, tone response,
registration crosses, and screen identity are unchanged; the change is limited
to mark traversal order/orientation.
Manifest version 7 records the pre-fit tab pitch separately from the measured
final pitch and per-ink baseline grids, plus the common A schedule identity and
trajectory evidence. This makes the scale evidence survive global bed fit and
the final `X/Y/A` transform instead of advertising the pre-fit recipe value.
For the three production Wave styles, the same block records the fixed
bed-angle family and paper-frame image contract instead of a dynamic trajectory
fingerprint. All wrappers keep one shared paper-frame image and phase seed.
Each ink's channel coverage remains its draw mask and its screen angle is the
prescribed K/Y/C/M angle. Equidistant mode translates the same carrier to every
row. Fixed-baseline mode starts adjacent rows in antiphase so
their crests and troughs nest, while **Wave period** supplies the common base
frequency and **Period variation** tightens or stretches the local cycle with
scene tone. Fidelity instead gives every row its own tone-driven local period
and antiphase start, then gates whole tone-density cells, so bright areas use
fewer visible rows while dark areas retain a dense field. Fixed-baseline mode
reserves half the available same-column clearance per row because adjacent
local phases may differ. Both modes then apply an exact finite-segment check.
The manifest records
`wave_phase_mode: identical_translated_rows` with
`wave_row_lattice_mode: paper_frame_equidistant_rows_rotated_by_parked_a` for
equidistant mode, `paper_frame_scene_tone_rows_rotated_by_parked_a` for
fixed-baseline mode, or
`paper_frame_tone_density_rows_rotated_by_parked_a` and
`wave_phase_mode: per_row_scene_tone_variable_period_noncrossing_density` for
tone-density fidelity.
The manifest records the per-ink paper-screen angles, the fixed bed-angle map,
and the fixed-phase amplitude fraction. Registration crosses stay in the
rotated bed frame; the image mask also returns to its fixed paper position.
Source luminance is captured before Auto levels. When **Leave white areas
empty** is enabled (the default), source pixels at or above `0.995` luminance
are zeroed in every channel and remain excluded after Wave coverage smoothing.
The fidelity mode skips light candidate rows rather than moving or removing
their lattice coordinates. Shared scene darkness, normalized between its
visible 5th and 95th percentiles, controls row retention; per-ink coverage
only masks where that pen may draw. Density cells are approximately `0.75 x`
the row pitch, clamped to `0.8-1.6 mm`. Tight fidelity records a
`centerline_nonintersection` contract with a `0.0 mm` reserve and
`centerline_contact_policy: tangent_allowed_crossing_forbidden`; other Wave
modes retain the full pen-plus-edge envelope. The checker validates every
visible row pair whose bounds can interact, not only consecutive emitted row
indices, because density gaps can remove the row between two paths that still
overlap in X.
High-gain shadow retention is capped at `72 %` so alternating gaps remain for
row-local nested waveforms.
Its manifest marks
`instantaneous_gap_semantics: varies_by_design_with_tone_density`; emitted row
indices may have gaps but must still lie on the uniform final baseline grid.
Its waveform amplitude has two parts: absolute smoothed scene luminance
supplies broad depth, and unsmoothed immediate scene-luminance contrast adds
narrow spikes. Uniform dark areas therefore keep visible waves; light areas
flatten; source white remains zero. The manifest records
`wave_amplitude_mode: absolute_scene_tone_with_local_contrast_spikes`,
`wave_density_mode: shared_scene_tone_with_channel_duty_guard`, the
`wave_channel_duty_full_ratio`, the contrast spike gain, zero amplitude at
source white, the fidelity carrier scale, the local strong-contrast row stride,
and `wave_row_density_pct`.
Wave density scales row retention without moving the pitch baselines. Scene
tone remains the upper retention gate, but a separated ink whose requested duty
falls below `30 %` of that gate receives a proportional duty reduction. This
keeps weak cyan/black requests from producing the same row duty as strong
magenta/yellow requests. Fidelity can retain alternating rows in
strong-contrast cells at wider non-tight pitches so the waveform has more
compatible height.
`check_cmyk_wave_spacing.py` verifies the lattice, proves every potentially
interacting pair of visible centerlines touches at most and never crosses, and
treats the skipped rows as intentional coverage control rather than a spacing
defect.
The tight starting recipe is `0.90 mm` source pitch at `110 %` (`0.99 mm`
effective), Wave period `4 x pitch`, Period variation `100 %`, Wave density
`300 %`, Depth intensity `200 %`, Dot size `100 %`, **Rows ascending**, fixed
baselines, and source-white gating. Manifests record
`wave_lattice_min_edge_gap_mm: 0.0`, `wave_tight_lattice: true`,
`centerline_contact_policy: tangent_allowed_crossing_forbidden`, and
`wave_clearance_mode: centerline_nonintersection`.
See [`ADR-015`](../decisions/ADR-015-cmyk-fidelity-wave-density.md).
Every current G-code file also records its G54 frame center, compensation
fingerprint, compensation reserve, pen-radius reserve, planning radius, final
fitted scale, and an A-planning identity digest. CMYK planning rejects the
complete set if any of those identities differ between inks, or if a Wave
row-locked channel does not match its configured screen angle. The set manifest
stores the parsed identity per ink with the file hashes.
`tools/check_cmyk_wave_spacing.py` accepts both production styles. For
equidistant rows it measures final adjacent-gap spread. For fixed baselines it
reads the emitted row metadata, verifies the final uniform baseline grid,
checks that the row waveforms remain clear, and treats varying instantaneous
gaps as the intended depth representation rather than a failure. In
fixed-bed-angle mode it additionally requires exactly one startup A word,
checks it against the manifest map and theta ratio, proves that X/Y motion
begins afterward, and rejects every later A word.

### CMYK software-registration release gate

CMYK artwork files include four named corner crosses. Each horizontal/vertical
arm emits a stable G-code comment with its ID, pre-offset bed-frame centre, and
declared pen offset:

```text
(registration mark id=CORNER-NW arm=horizontal
 center=x,y offset=dx,dy mm)
```

This is host-side evidence carried inside the program; it adds no controller
command or machine-side parser. Before Save releases any file, the host reads
the final planned `G1` text, divides motor-shaft `A` by the emitted theta ratio,
reverses the active compensation transform, and recovers each arm centre. It
requires identical mark ID sets and at least four non-collinear marks in every
selected ink. It then removes the declared pen offset and compares the recovered
bed-frame points against the selected reference ink.

The release limit is `0.10 mm` maximum residual and `0.05 mm` RMS. The same
`0.10 mm` is converted at the measured mark radius into a rotation limit and a
scale limit. These are software-command tolerances, chosen tighter than the
machine's approximately `0.218 mm` RMS / `0.591 mm` maximum measured physical
residual so they cannot be confused with a paper-overlay guarantee. A whole
program translated by `10 mm` must fail.

The audit also proves that each configured pen offset appears in emitted
geometry exactly once and matches its declared value. G54, compensation profile,
compensation reserve, pen-radius reserve, planning radius, final fitted scale,
A-planning identity, and applicable per-ink Wave row angle must agree.

After transactional publication, the host re-reads all four files from disk and
repeats the audit. The set manifest's `registration_audit` records each ink's
matched count, centroid, translation, rotation, scale, RMS, maximum residual,
pen-offset error, and pass/fail state. `<name>-overlay.png` draws the recovered
mark centres and residual vectors. `software_registration_passed` reports the
software contract separately from `physical_overlay`, which remains pending a
four-pen print after one P100 registration. See
[`ADR-013`](../decisions/ADR-013-gcode-registration-gate.md).

Interactive preview uses nominal X/Y by default and may select the same exact
path when **Exact compensated preview (slow)** is enabled. The analyzer
converts a measured bed-frame error into a machine-frame correction with
`-R(theta) * error_bed`; it must never store the unrotated bed error as machine
X/Y. Between measured angles, the converter rotates neighboring corrections
back into the bed frame, interpolates there, and rotates the result into
machine XY. Newly saved compensated G-code marks this as
`angular interpolation bed-frame`. See
[`ADR-009`](../decisions/ADR-009-post-registration-bed-compensation.md).

### X/Y/A synchronization with compensation

Compensation remaps only machine X/Y and may subdivide a move. Ordinary
rotating/shared-A output does not change the planned A schedule or emit a
separate A-only timing segment; every emitted subdivision remains one
`G1 X Y A F` block. Stationary-angle Wave is the exception: one startup
`G1 A F` sets the parked bed, and every later travel/draw subdivision is
`G0/G1 X Y F` with no repeated A word. grblHAL's modal A position remains
unchanged.

The installed grblHAL `1.1f.20260908` configuration has `$376=1` (A is rotary)
and `$701=0` (combined linear/rotary feed uses the legacy mixed-unit vector).
The converter's feed calculation currently matches that mode. Do not enable
`$701=1` as a synchronization fix without changing and revalidating the
converter feed calculation; it changes G94 feed semantics rather than axis
coordination. Compensation can still alter junction timing and torque demand
through its X/Y remapping and subdivision. The paired physical discriminator
and source evidence are in
[`2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md`](../research/2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md).

The converter treats the geometric center of the clipped SVG as the bed-local
origin and emits it as `G54 X0 Y0`. SVG document coordinates are never passed
through as absolute controller coordinates. This requires the controller's
G54 frame to be registered so X/Y zero is the physical pen-at-bed-center point;
P100 is the production authority, while the documented manual reference is
pen-free commissioning only. After the final pen-up the program ends with a
full-retract request (`M65 P0`, `G65 P115 Q0`, `M64 P0`) that drives the pen up
to the GP2 lift-home switch, then a `G53 G0` machine-coordinate park (defaults
to the homed rest position) so the pen clears the rotating bed for paper removal.
The same clear, full-retract, and park sequence is available on demand from the
ioSender `PEN UP + PARK` button, which issues the controller macro `G65 P116`.
That macro homes X/Y through `G65 P111` before it parks, because the `G53` park
is meaningless - and unguarded by soft limits - until the machine frame exists.

## Axis and unit convention

| Axis | Physical meaning | G-code unit |
|---|---|---|
| X | Gantry X | mm |
| Y | Gantry Y | mm |
| A | Rotating-bed motor shaft | degrees |

The grblHAL build may expose a Z axis slot because the Web Builder uses a
four-axis configuration to enable A alongside X/Y. Z is unused for this machine:
do not wire a Z motor, do not home Z, and do not treat the TMAG5273 as a Z-axis
sensor. The converter defaults to the M3/M5 pen contract and emits no Z words;
the optional **Use Z axis** setting is not a production configuration for this
machine.

The converter applies the measured 12.0332:1 bed ratio (4331.97 A motor-degrees
per bed revolution). Therefore:

```text
A steps/degree = motor full-steps/rev * microsteps / 360
```

Do not multiply by 12 again in grblHAL. If this convention changes, update the
converter, firmware configuration, sample files, and this document together.

For drawing motion, the converter accounts for bed radius when choosing A
feed. A target tangential speed `v` at radius `r` requires
`A_feed = 4331.97 × v / (2πr)` motor-deg/min. The converter uses a separate
theta tangential-speed setting, retains `Feed rate` as the maximum X/Y
component speed, and derives one coordinated `F` from the longer component
duration. It caps the requested A rate with the installed `$113 = 30000`
motor-deg/min and `$123 = 4500` motor-deg/s² profile. At the exact center,
the angular plan remains capped and the achieved tangential speed is zero.
Exact preview uses the same per-segment correction and feed calculation as
emitted G-code; fast nominal preview intentionally omits the bed correction.

Updated 2026-12-21: `$113` is `30000` motor-deg/min and `$123` is `4500`
motor-deg/s², and the converter assumes the same. The earlier 80000
motor-deg/min setting asked for 110.8 bed deg/s (about 21 m/min pen-surface
speed at the rim), which the 12:1 drive cannot hold; see
`RPSW-20261001-001` and, for the planner side of the fix, `WSW-20261001-010`.
Because the planner parks the bed instead of sweeping more than 15 deg in one
segment (or at all near the bed centre), the exact-centre case no longer
relies on the cap alone.

The acceleration bound is conservative because it treats an individual block
as rest-to-rest. grblHAL look-ahead can carry velocity across blocks. The
initial M-06 pen-free repeatability smoke test passed through `F20000`; the
converter-generated inner/mid/outer-radius timing test remains required to
validate combined X/Y/A feed behavior.

### A-axis TB6600 baseline

The nominal drive is a 60T to 720T pair, but three P112 outer-index surveys
measure the installed effective ratio at 4331.97 A motor-degrees per bed
revolution (12.0332:1), not 4320. With the 1.8 degree, 200-full-step NEMA 17
and the received TB6600's **8-microstep** setting (`SW1 OFF`, `SW2 ON`,
`SW3 OFF`), the configuration is:

| Quantity | Value |
|---|---:|
| Motor pulses/revolution | 1,600 |
| Motor steps per commanded A motor-degree | 4.444444 |
| Motor degrees per bed revolution (measured) | 4,331.97 |
| Pulses per bed revolution (measured ratio) | 19,253 |
| Bed angle per pulse (measured ratio) | 0.018698 degrees |

Set the grblHAL A-axis steps-per-unit (`$103`, subject to the controller's
reported setting-number map) to **4.444444** because A commands use
motor-shaft degrees. Do not set it to 53.333333 steps per *bed* degree: that
would silently change the established host/controller contract. Eight
microsteps is the recommended starting point because the 12.0332:1 reduction already
provides fine bed resolution; 16 or 32 microsteps would increase pulse demand
and reduce incremental torque without a demonstrated plotting benefit. M-04
and M-05 passed their unloaded one-motor-revolution and full-bed-revolution
checks on 2026-09-05.

The initial ioSender screenshot from the 2026-09-05 rate-ramp session showed
`$103 = 250.000 step/deg`, but the operator corrected the setting to
`$103 = 4.44444`; the later `$$` report confirms the corrected value. M-04
then passed the one-motor-revolution check with `A360 F300` in both directions.
M-05's `A4320` check passed as a coarse unloaded reference, but the three P112
surveys later established 4331.97 A motor-degrees per bed revolution; planning
uses that measured ratio, and `A4320` is about 0.997 of a bed revolution.
Short A-axis moves are dominated by acceleration and deceleration rather than
steady speed at any of these limits (the commissioning snapshot used
`$113=5000` / `$123=10`; the installed values are now `$113=30000` /
`$123=4500` motor-deg/s²).

The continuous bed has no finite A travel, so `$133=0.000` degrees. This does
not disable A; it prevents a fictional travel envelope from being used by
ordinary finite-travel homing or soft-limit workflows. Magnetic P100
registration remains the separate A-axis reference procedure.

The angular increment is uniform across the bed; tangential increment is
`radius × 0.00032725` in the same linear unit as the radius. At 9 in from the
center, one A pulse is about 0.00295 in (0.0748 mm). A planned two-bed-
revolution index search takes `120 / bed_RPM` seconds at constant speed: 24 s
at 5 RPM, 12 s at 10 RPM, or 6 s at 20 RPM, plus ramps and detection dwell.
Commission the actual scan rate through loaded A-axis M-01/M-02 testing.

Do not use ioSender's guided Stepper calibration page as the primary A-axis
calibration method unless its target and measured values are explicitly angular
motor degrees. The current A procedure is the mechanical calculation above,
followed by M-04 (`A360` for one motor revolution) and M-05 (`A4320`, a coarse
bed-revolution reference superseded by the P112 ratio). The guided page is
appropriate for measured linear X/Y/Z
steps-per-unit calibration; it does not tune `$113` maximum rate or `$123`
acceleration.

### X/Y TB6600 baseline

Both X and Y use GT2 belts (2 mm pitch) with confirmed 20-tooth motor pulleys.
The opposite 20-tooth belt pulley is an idler and does not change this ratio.
The initial settings are 16 microsteps (`SW1 OFF`, `SW2 OFF`, `SW3 ON`) and the
motor-rated 1.5 A/phase current row (`SW4 ON`, `SW5 OFF`, `SW6 ON`). With the
200-full-step motors, the initial grblHAL values are:

```text
X steps/mm ($100) = (200 * 16) / (2 mm * 20 teeth) = 80.000000
Y steps/mm ($101) = (200 * 16) / (2 mm * 20 teeth) = 80.000000
```

M-03 remains the physical travel calibration: use measured motion to correct
either value if belt compliance, pulley geometry, or actual travel differs.
The Y-axis unloaded rate check passed its stepped `F60` through `F500` moves;
the operator selected `$111=1500` mm/min and `$121=500` mm/sec^2 as preliminary
commissioning values. The X-axis repeated-rate check likewise passed at
`$110=1500` mm/min and `$120=500` mm/sec^2. These values do not establish a
final pen-loaded plotting rate. The Y M-03 check measured exactly 100 mm for
`G1 Y100 F120` and returned to its mark with `G1 Y-100 F120`; `$101=80.000000`
is retained. X M-03 initially measured 100.36 mm at `$100=80.000000`, then a
calculated `$100=79.71303` correction was recorded. A later owner caliper
recheck selected `$100=80.000000` as the active accurate value; the earlier
correction is superseded.

## RP23CNC to stepper drivers

Each axis uses `STEP`, `DIR`, and common `ENABLE`. The final wiring table must be
copied from the exact RP23CNC revision and received driver labels.

Record the result in `docs/hardware/WIRING_TABLE.md` and mirror the final
controller pin assignments in `firmware/grblhal/config/pin-map.md`.

## Homing and magnetic bed calibration

Normal startup home and registration is a grblHAL/RP23CNC responsibility. The
verified ioSender routine sends the unified `G65 P113` command. P113 performs
M5 and a fixed dwell, physical X/Y home, then calls `G65 P100 Q0`. `$H` is a
grblHAL system command and must not appear in P100, where it executes even in
a false O-word branch. After its physical-home stage, P100 performs a
serpentine center-magnet raster, calculates an area centroid, registers G54
X0/Y0, then scans the outer magnet twice and registers G54 A0. Every startup
uses the full sequence; the physical switches define machine bounds, not the
actual bed center.

During pen-free commissioning only, a manually aligned **temporary** G54
reference may be used after X/Y physical homing. On 2026-09-06 the installed
TMAG-to-pen vector was measured as `(0.000, -30.100)` mm (`pen - TMAG`) by
aligning each point to the same center magnet. With the pen axis over that
magnet, `G10 L20 P1 X0 Y0` set temporary XY zero. After `$131` changed the
homed Y frame, the same visual center was re-established at
`MPos:-232.900,-191.200` on 2026-09-07. A manually chosen temporary `A0` was
also used for one pen-free converter run. That temporary A reference has now
been replaced: after P112's verified physical index stop, `G10 L20 P1 A0`
stored G54 A offset `17281.142` with no motion. A subsequent Q5 returned TMAG
to the center at `MPos:-232.125,-218.325,A17281.142`. At that stationary point,
`G10 L20 P1 X0 Y-29.4892` produced
`G54:-232.126,-188.835,0.000,17281.142`; `G54 G0 X0 Y0` was visually verified
with the pen tip exactly over the center magnet. Therefore G54 presently means
pen-at-center at X0/Y0 and magnetic index at A0. The temporary manual XY
reference is no longer needed: on 2026-09-24 the **production** integrated
toolhead firmware ran `G65 P113` to completion and the automated P100 Q0 path
produced the same contract, writing G54
`-232.136,-189.980,0.000,5649.193` from a center centroid at
`MPos:-232.138,-219.475` and outer A footprints spaced `4331.930` A motor
degrees against the then-current `4320 +/- 15` gate (now the measured
`4332 +/- 10`). Q3/Q4 remain locked as separate
diagnostic modes, and the operator confirmed the parked pen tip perfectly
centered over the center magnet. Evidence:
`docs/report/lab-notes/2026-09-24-e-18-m-08-p113-integrated-registration.md`;
change note `RPSW-20260924-001`.

The TMAG and pen tip have a fixed CAD/measured XY separation. P100 owns that
transformation: it records `pen - TMAG` as a commissioning-gated offset and
sets G54 so `X0 Y0` means **pen at bed center**. The converter must not add the
same offset to plot coordinates.

The Pro Micro RP2350 reads the TMAG5273 and uses the existing GP28/GP27 pair for
a two-phase protocol. The first Aux0 assertion requests a GP27 readiness ACK;
Aux0 is released and the ACK must clear; the second assertion arms GP27 as the
thresholded magnetic probe state. Therefore one GP27 edge never means
"center." grblHAL records entry and exit coordinates and computes the result.

| Interface | Contract |
|---|---|
| X/Y limit switches -> RP23CNC | Physical home/limit references for grblHAL homing |
| TMAG5273 -> Pro Micro RP2350 | Qwiic/I2C 3D Hall readings at the fixed installed sensor height |
| Pro Micro RP2350 -> host PC | Service diagnostics only; host is not in the real-time centroid loop |
| RP23CNC Aux 0 -> PC817C U2 -> Pro Micro RP2350 `GP28` | Active-low two-phase readiness/scan arm |
| Pro Micro RP2350 `GP27` -> PC817C U3 -> candidate RP23CNC `PRB` | During GP28/P100: first-phase readiness ACK, then second-phase thresholded magnetic state. Outside P100: reserved, disabled-by-default candidate for contact/clear completion status. |

The center bed magnet locates the geometric bed center after X/Y homing. The
outer bed magnet, nominally 8.9 in from center, provides the theta/A angular
index. The calibration routine should locate the geometric center of each
saturated or thresholded magnetic footprint from opposing edges; it should not
depend on an unsaturated peak.

Normal A registration records two entry/exit pairs separated by one bed
revolution, validates spacing against the measured `4332 +/- 10` A
motor-degree gate, and averages the
equivalent centers before setting G54 A0. Any inconsistent edge, sensor fault, motion alarm, or unknown
toolhead-lift state exits through the abort/fault handling path instead of
retrying automatically.

During staged M-09 commissioning, `G65 P112` is the non-registering outer-index
survey. It requires P111 then Q5 with no intervening axis motion, travels the
TMAG along +X to G53 X `-10.5` mm (about 2.2 mm inboard of the measured
`223.675804` mm radius to clear the X home pull-off), captures two A footprints,
and stops at the second-pass center. It does not issue `G10` or alter G54.

The current installed endpoint remains GP27/U3 -> RP23CNC `LIMA`. The
implemented candidate terminates that same routed return at `PRB` so
controller-resident G38 moves can capture entry and release coordinates.
That retermination is not yet authorized: F-08 must first prove direct `PRB`
polarity, X transition capture, coordinate reporting, and the installed XYZA
build's A-axis G38 behavior without motors connected, followed by an actual
GP27/U3 isolated-path test. Until then, do not reterminate the conductor or
change the normal `$H` contract.

Do not connect the Pro Micro output directly to an RP23CNC input until the
RP23CNC input polarity, voltage/current requirement, output driver, and
isolation behavior are verified in `docs/hardware/WIRING_TABLE.md`.

## grblHAL to toolhead

Minimum interface:

| Signal | Meaning | Fail-safe state |
|---|---|---|
| ENGAGE/PEN_CLEAR | grblHAL spindle/tool output pin state: M3 = engage, M5 = normal fast pen clear | PEN_CLEAR |
| TOOL_FAULT | Toolhead cannot safely draw | Active/fault |
| CONTACT_READY, optional | Contact force is stable; once asserted in `HOLD_FORCE` the level is held through the hold loop's bounded corrections and releases only after a sustained excursion beyond the 20 g relief bound; later the same GP27/U3 path may also report proven M5 clear outside P100 | Not ready |

The RP23CNC spindle `ENA` output is active-high by default, which is inverted
from the toolhead's active-low optocoupler input (M3 lights U1, whose collector
pulls GP29 low). The controller sets `$16=1` (invert spindle enable) so `M3`
pulls `ENA` low and `M5` leaves it high, which keeps the PEN_CLEAR fail-safe —
loss of controller power or optocoupler current leaves GP29 high. Verified
2026-09-23 (F-05); `F-05A` (`P115`/`PRB`) passed 2026-09-29.

Version 1 defaults to ENGAGE/PEN_CLEAR with the controller-resident
`P115.macro` acknowledgement on every ordinary M3/M5 transition (converter
default since 2026-10-04, `WSW-20261004-001`). It is not a host-PC wait: it
reads the already installed GP27/U3-to-`PRB` input, requires a fresh
low-to-high completion edge, and raises error 39 on its bounded timeout before
later motion. The fixed `G4` dwells remain one unchecked box away
(**Wait for GP27 toolhead ready**) for a controller without `P115.macro` or a
toolhead without `GP27_NORMAL_STATUS_ENABLED`. The preconditions were verified
before the default changed: the specified force, clear, and GP27 tests pass,
and F-05A passed on 2026-09-29.

The 2026-09-29 F-05A work first showed GP27/`PRB` toggling in the contact state
while the clear state stayed steady: the ready flag asserted after three
filtered conversions (about 4.7 ms) but released on a single out-of-band one
while the hold loop corrects on a 250 ms cadence. The toolhead now holds the
published level through any excursion inside the 20 g relief bound and releases
it only after 500 ms beyond it (`RPSW-20260929-001`). On that build F-05A then
passed: `Q0` accepted a verified initial clear, `Q1` observed a fresh
inactive-then-active edge after both an `M3` and an `M5` on the real toolhead,
the level held steady through `HOLD_FORCE`, and both a held-high and a
never-asserting level raised `error[39]`.

The 2026-09-25 default-on flip of the converter's **Wait for GP27 toolhead
ready** checkbox was reverted on 2026-09-27 because `F-05A` was still open and
a single handshake timeout aborted a running print mid-job. F-05A passed on
2026-09-29 and the project owner, who runs every job with both GP27 options
checked, restored the on-by-default behaviour on 2026-10-04
(`WSW-20261004-001`). The roughly hourly `error[39]` seen in real printing is
still unexplained; the recover option turns it into a lifted pen plus a console
warning, and the fixed-dwell fallback remains one unchecked box away.

`P115` now takes optional arguments so the guard's bounds can match the
installed machine instead of aborting a healthy one: `B<seconds>` completion
bound (default 5.00), `C<seconds>` release bound (default 0.50), `D<seconds>`
poll interval (default 0.02), `A<seconds>` fallback dwell, `W1` warn-only, and
`W2` recover.
The converter passes a `B` bound derived from `pen_down_first_ms` on the
program's first `M3`, whose GP2 retract seek is measured at about 7 s and
otherwise exceeds the default completion bound. `Q7` reports each phase
without erroring so the installed hardware can be measured. `W1` prints
`P115 WARNING ...`, dwells `A` seconds, and returns without `error[39]`; it is
the end-of-print full-retract fallback. `W2` prints `P115 WARNING ...`, issues
`M5` to lift the pen to the fail-safe state, dwells `A` seconds (the pen-up
clearance), and returns without `error[39]`; the converter emits it around each
normal M3/M5 transition by default since 2026-10-04. Both `W1` and `W2` mask a
stuck signal: unchecking **Lift pen and continue if the GP27 handshake times
out** restores the strict `Q0`/`Q1` behaviour that stops the program before the
next motion block.

`M5` is not the toolhead's absolute position-reference command. The planned
local `GP2` switch establishes `LIFT_HOME` only at boot, recovery, or an
explicit service action. Normal M5 uses the same load cell as M3, but detects
the no-contact release band and then applies a verified clearance pulse.

For the current bench setup, `MECHANICAL_PRELOAD_MODE` is enabled only in the
supervised firmware build. At M3, GP2 pressed means a cold/full-retract start:
the Pro Micro first closes the 12 mm gap with 10 ms full-drive DOWN pulses,
sleeping between pulses and checking the CS1238 moving average after a short
settle while far from the band, then the full 300 ms settle once force is
within about 10 g of it. Once GP2 releases it takes a clear-of-paper tare and
continues down, switching to 5 ms pulses once the normalized force rises above
about 1 g. When the settled force crosses the lower edge of the 40 g
target band (25 g) the
controller enters `HOLD_FORCE`. GP2 released means normal post-M5 clearance: it
starts from the fresh clear-state tare. The first warm M3 after boot is
fine-only and measures the clearance; later warm M3s traverse most of the
learned distance with 10 ms coarse pulses, then finish with 5 ms pulses. One
coarse pulse is credited as 2 fine pulses and the coarse budget is rounded to
the nearest pulse, leaving a 4-fine-pulse reserve for the final approach; the
pre-swap 13:1 ratio was stiction-dominated and the pulse widths must be re-measured after the
carriage/bearing swap. The coarse phase also stops if force rises above about
3 g, clear of the roughly 1 g M5 clear residual. It never enters hold from a
fixed travel time. The
approach is bounded at 100
pulses / 60 seconds and 30 pulses while GP2 remains pressed. The 75 g
hard-force ceiling remains absolute. Bound, sensor, and hard-force faults stop
the motor. M5 uses a 200 ms UP clearance move, stopping immediately if GP2 is
pressed; if GP2 stays released, the sleeping controller waits 300 ms and
captures a fresh 64-sample clear-state tare before the next normal M3. Use `p`
to read the one-shot status including `home_seek_pulses` and the `warm_ema`
learned travel, plus the `urgent_relief_count` and `urgent_relief_ms`
over-force relief totals, the `cs1238_rejects` count of dropped conversions,
and `cs1238_last_reject` (the last dropped raw). Every `SNAPSHOT`,
`FAULT_EVENT`, and `STATE_EVENT` line carries `t_ms=<millis>` so the
pen-up-to-band wall-clock latency can be read directly from the log; periodic
scrolling remains
opt-in with `v`.

The 75 g hard-force guard stops DOWN/hold operation. After inspecting a fault
and the physical pen position, `c` starts only the existing bounded UP
recovery toward GP2 and latches manual M5. A held GP29 M3 or stale serial `e`
cannot restart the seek after homing; a fresh `e` or deliberate `a` restores
engage control. The GP2/retract timeout still faults if the switch is not
reached.

GP2 full retract changes the installed load-cell preload, so it is not the
live force zero. At boot and after `c`, the controller leaves `tare_valid=0`
at GP2. M3 ignores force until a DOWN pulse first releases GP2; it then stops
for one second and takes a 64-sample CS1238 tare before evaluating paper touch.
This released, clear-of-paper baseline prevents the switch-preload force from
being interpreted as surface contact. Normal M5 clearance uses a separate
 300 ms settled, 64-sample tare because clearance itself shifts that baseline.

After initial contact, the moving-average force hold is pulse-bounded: it
sleeps the DRV8833 in the 25–55 g calibrated band. Outside that band, it
requires three same-direction filtered observations, 25 ms apart, before one
5 ms correction; either direction is then limited to once per 250 ms. It never
leaves a PWM command energized between corrections, except for an over-force
relief: above `HOLD_URGENT_RELIEF_RAW` (20 g) of excess it drives UP
continuously for at most `HOLD_URGENT_RELIEF_MAX_MS` (200 ms), stopping as soon
as the force is back inside the band. The trigger sits 5 g beyond the band edge
and relief stops at the band edge. That path is retract-only. The 75 g
hard-force guard remains independent and active.

The cold-start pulse/travel limits are provisional values revised after the
first 160 x 5 ms attempt moved only about 7.5 mm and stopped 4.5 mm above
paper; a subsequent 25 ms-only attempt made contact but tripped the then-60 g
guard by approximately 0.7 g. They
must be verified by the supervised T-01J bench test for each pen before
plotting; they are not production-qualified settings.

The planned P100 toolhead preflight is a separate commissioning-gated contract
for an installed pen, marker, or pencil: home; capture a no-contact baseline;
seek paper at limited force; perform normal M5 clear; and require a stable
clear result. Current `P100.macro` does not yet implement or wait for that
sequence, so it must not claim that tool changes are automatically validated.
No-contact force proves release, not an exact air gap; the per-tool clearance
pulse and target force require T-01J evidence.

## Toolhead internal interfaces

### Integrated Pro Micro service console

The integrated toolhead accepts one-character commands through native USB
`Serial` or service UART1 `Serial2` at 115200 baud (GP20 TX, GP21 RX): `?`
prints help; `p` emits one status snapshot; `v` toggles one-second live status
snapshots; `t` requests a CS1238 tare; `e` requests engage/M3; `l` requests
lift/M5; `a` restores automatic GP29 command input; and `c` requests fault
clear. The `p` and `v` commands do not move the actuator.

Periodic telemetry is disabled by default. The console prints startup and
pressure-state changes once; entering `FAULT` prints one detailed event record
including `cs1238_raw`, `cs1238_filtered`, `cs1238_tare`, `tare_valid`, signed
`cs1238_delta`, normalized `force_norm_raw`, configured `hard_limit_raw`, and
`lift_home`. Use `p` for
a single current reading or `v` to enable/disable the
one-second stream. `mag_samples` is the TMAG sample counter, not the CS1238
sample count. A displayed `cmd=M3` while `pressure=FAULT` is only the requested
command; the pressure fault state stops and disables the motor driver.

### CS1238 known-mass calibration

The Pro Micro is the only ADC owner: `GP0` receives CS1238 `DT`/`DRDY` and
`GP1` drives `SCK`. The sensor-only E-07D sketch exposes native USB commands
`STATUS`, `TARE`, and `CAPTURE <ms>`, and emits unfiltered
`SAMPLE,<time_us>,<cs1238_raw>` records. A PC may save/plot those records, but
its receive time is not a measurement timestamp. Pico 2, INA101KU, and the
instructor reference sensor have no role in this methodology.

The optional operator interface is the separate Windows application launched
by `e07d_cs1238_known_mass_calibration/pc_logger/run_known_mass_calibration.bat`.
It opens only the Pro Micro native-USB COM port. For each `CAPTURE`, it stores
the complete raw trace in `raw/point_*.csv`, then records a final-half raw mean
in `calibration_points.csv` for the proposed `grams = slope * raw + offset`
fit. The fit and PNG graphs are PC-side analysis artifacts, not firmware
constants or an authorization to energize the actuator.

### E-09E installed-pen scale pulse check

E-09E is a separate supervised bench sketch, not an extension of production
M3/M5 control. Because the Pro Micro's 5 V input is hardwired to its external
toolhead rail, E-09E runtime communication uses the existing 3.3 V UART1
service adapter rather than USB-C: adapter `RXD` ← `GP20`, adapter `TXD` →
`GP21`, `GND` → `TOOL_GND`, and adapter `VCC` remains disconnected. USB-C is
used only to flash the sketch with the external rail disconnected. For the
manual kitchen-scale check, Arduino IDE Serial Monitor owns the adapter COM
port at 115200 baud. E-09E accepts immediate one-character `t` (tare), `a`
(arm), `d`/`u` (one selected-duration down/up pulse), `r` (raw reading), `x`
(stop), `s` (one 5 ms down pulse then a 2.5 s settle trace), `[`/`]` (5 ms duration steps within 5–100 ms), and `?` (help/status).
The Windows application is optional and must be closed while Serial Monitor
owns the port. This avoids a second 5 V source while the N20's 6 V rail is
energized.

### E-09F guarded force-hold qualification

E-09F uses the same flash/runtime power boundary as E-09E but is a distinct,
temporary supervised automatic test. Arduino IDE Serial Monitor commands
`t`, `d`, `a`, `s`, `c`, `r`, and `x` tare, one manual 5 ms down setup pulse,
arm, seek/hold, clear, read, and abort.
Its only automatic motion is a maximum of 30 5 ms pulses per direction with a
500 ms settle, a 30 s timeout, and a raw hard-force limit. `s` seeks/holds the
E-09C precision-weight raw band for 40–60 g. `c` explicitly tests the staged
100 ms air-gap candidate after a measured clear band, then waits 500 ms for a
telemetry-only CS1238 reading before reporting completion. E-09F has no GP29/M3/M5,
GP27, or magnetic behavior and must never be used for drawing.

The `d` pulse is specifically for an approximate mechanical pen-install
procedure on actual paper. It does not infer paper contact from CS1238 data;
the latest installed trace showed that lead-screw/preload strain can enter the
raw band while the tip is still air-gapped. The observed provisional pen-clear
move is twenty guarded `u` pulses (100 ms total), about 1.75 mm after the pen
was set at its desired drawing preload.

Power boundary:

| Rail | Owner | Contract |
|---|---|---|
| 6 V toolhead rail | DIN-mounted Pololu D36V50F6 | Feeds the drag-chain toolhead power pair and DRV8833 motor supply after E-14/E-15 verification |
| 5 V toolhead logic | Toolhead-mounted Pololu S7V8F5 | Generated locally from the 6 V rail for the SparkFun Pro Micro RP2350 logic input |
| 3.3 V sensor rail | SparkFun Pro Micro RP2350 | Powers CS1238 and TMAG5273/Qwiic so signal levels remain RP2350-safe |

| Connection | Purpose |
|---|---|
| CS1238 `DT`/`DRDY` and `SCK` | Load-cell sample acquisition (channel A, 3.3 V logic) |
| DRV8833 `IN1/IN2` or phase/enable | Bidirectional DC motor command |
| DRV8833 `EEP`/sleep enable | Explicit motor-driver enable under toolhead firmware control |
| DRV8833 `ULT`/fault | Optional driver fault input to the toolhead controller |
| TMAG5273 Qwiic `SDA/SCL` | Position/reference magnetic sensor readings |

The SparkFun Pro Micro RP2350 firmware assigns `GP0/GP1` to CS1238,
`GP4/GP5/GP6/GP7` to DRV8833 control/fault, Qwiic `GPIO17/GPIO16` to TMAG5273,
`GP29` to the active-low M3/M5 input through PC817C U1, `GP27` to the
conditioned `A_HOME` output through PC817C U3's bench-verified direct/0 Ω
link, and
`GP28` to the active-low RP23CNC `Aux 0` `HOME_ARM` input through PC817C U2.
The module's local 10 kΩ pullups make an idle GP29/GP28 read HIGH and an
asserted optocoupler read LOW. The RP23CNC ENA/Aux0 state mapping remains
provisional until F-05/E-18 bench tests are complete. Core 0 owns pressure and
safety; Core 1 owns TMAG sampling and GP28/GP27 magnetic protocol. CS1238
acquisition is suspended only while a verified-lifted magnetic scan is active.
When `GP28` is inactive, Core 1 may later use GP27 to publish Core 0's stable
M3 force or verified M5-clear completion. Any GP28 assertion first forces GP27
inactive for an initial conservative 20 ms, then restores exclusive P100
readiness/magnetic ownership; F-08 must validate that interval at the selected
controller input. Faults, reset, invalid calibration, and uncommissioned
configuration all keep the normal-print status inactive.

This Pro Micro RP2350 is also the installed TMAG5273 reader and magnetic-output
owner. It is not paired with a separate RP2040 magnetic adapter.

## Safety invariants

- SW1 NC-A asserts the RP23CNC E-stop/Halt input. NC-B is individually
  insulated and unused. E-stop does not remove motor/tool 12 V; the main power
  switch is the deliberate full-power shutdown. SW1 release does not authorize
  motion.
- Reset, watchdog expiry, or invalid state commands LIFT/OFF.
- No contact found before the seek timeout causes FAULT.
- Force above the hard limit causes immediate retract or motor disable.
- Toolhead processing may never block step generation or real-time stop handling.
- Homing and E-stop behavior must be tested without a pen installed first.
