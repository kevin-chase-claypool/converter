# Converter V2 Sender Supervisor API

## Status

This is the loopback and tailnet contract for the single Pi-local sender and
motion supervisor. The source supports a mock transport for deterministic tests
and an explicit opt-in `GrblHalControllerTransport` for the real controller.
The mock remains:

```json
{
  "serviceMode": "mock",
  "hasHardwareAuthority": false
}
```

The optional read-only grblHAL Telnet probe can connect to RP23CNC, capture the
banner, send only `?`, and parse status/alarm information. It is mutually
exclusive with the real transport and remains disabled on the Pi because the
real transport owns the controller connection.

`GrblHalControllerTransport` is a single-connection grblHAL Telnet session with
status/settings reads, lockstep `ok`-acknowledged G-code streaming, and realtime
feed/hold/resume/reset bytes. Its volatile evidence ledger and
`ControllerMachineSafetyStateSource` replace the mock-only unsafe provider.
Evidence is accepted only after exact `G65 P113` or `G65 P116` completion
messages followed by fresh Idle status. It remains in memory until a
controller stop/reset, fault or transport failure, disconnect, or Sender
restart; elapsed wall time alone does not expire it.

Controller connection failure is non-fatal at Sender startup: the service
stays available for `/healthz`, authenticated reads, and HMI monitoring while
`ControllerProbeMonitor` retries at `ReconnectDelayMs`. An established poll
failure invalidates safety evidence, cancels the active stream, detaches and
disposes the dead client, and leaves the same loop free to open a fresh
controller session. It never resumes an interrupted job.

On 2026-12-21 the isolated machine switch was installed and the Pi
`converter-machine-eth0` profile was activated at `10.10.10.10/24`. RP23CNC at
`10.10.10.2:23` returned `GrblHAL 1.1f`; the Pi service was moved from the mock
and probe to `GrblHalControllerTransport` at
`5a6d3599-dirty-20261221225203`. The deployed environment enables hardware
authority, job-runtime controls, and guarded P113/P116 commissioning with
expected asserted-input baseline `ZA` and active profile
`converter-v2-python-bridge`. Evidence is volatile and cleared by restart, so
the operator refreshes required evidence with Home & Register before starting
a job. Pen Up & Park remains available as optional P115-confirmed full retract
and off-bed park. A supervised two-inch square completed automatically in
45.6 s, released the pen through full retract, and parked normally.

After the storm power-down, the existing `converter-machine-eth0` profile was
raised without changing settings on 2026-12-22. Clean Sender release
`0a3cb029-20261223180728` is active as PID `2227` with `NRestarts=0`; it
reported Connected/fresh Idle with hardware authority, no active
job/operation, and an empty queue before a later external Pi reboot changed the
runtime Ethernet profile and left controller observation disconnected. The
network profile was not modified by the deployment. HMI release
`c281917d-20261223204621` is active with one safe Pause, live battery
percentage, and desktop `embed=monitor` (assets `20261222-monitor`). Windows
Host PID `34308` was rebuilt and relaunched; Device visual verification showed
the read-only monitor and single Operator Deck without overlap or duplicate
controls.

## Runtime boundary

| Item | Current staging value |
|---|---|
| Service | `ConverterV2.Sender.Service` |
| Host | `127.0.0.1` |
| Port | `8767` |
| Authentication | `Authorization: Bearer <token>` |
| Token source | `CONVERTER_V2_SENDER_TOKEN` |
| Minimum token length | 32 characters |
| Job limit | 8 MiB by default |
| Job storage | Atomic filesystem manifests + immutable G-code |
| Controller | Deployed: real grblHAL Telnet transport |
| Hardware authority | `false` by default; enabled on the Pi behind evidence, profile, lease, and action gates |
| Read-only probe | disabled by default and disabled on the Pi because the real transport owns the single connection |
| Real transport | opt-in `GrblHalControllerTransport`; deployed on RPI4-HMI for supervised jobs and guarded commissioning |
| Safety evidence source | default mock: `UnsafeMachineSafetyStateSource`; opt-in real transport: `ControllerMachineSafetyStateSource` |
| Asserted-input baseline | `Sender:ControllerTransport:ExpectedAssertedInputPinFlags`, default empty; bench-supported RP23U5XBB setting is `ZA` |
| Commissioning actions | default off; deployed Pi enables them behind hardware authority, owner lease, exact confirmation header, Idle/no-job state, and `CanRunCommissioningActions` |
| Serial access | none; `converter` is not in `dialout` and `PrivateDevices=true` |
| Deployment | versioned OTA release behind an atomic symlink |
| Startup recovery | reload jobs; mark Starting/Running/Held as Interrupted |
| Persistent mutation ownership | one short-lived owner lease; 60 s default |
| Runtime controls | job-scoped feed override, immediate hold, P115-boundary pause-after-stroke, and resume/stop; no owner lease |
| Persistent settings | read-only snapshot; writes disabled |
| Production safety gate | fail-closed without fresh controller-bound evidence, configured profile, verified stored plan, and exact expected asserted-input baseline |
| HMI monitor | authenticated SSE through `127.0.0.1:8766` |
| HMI operator proxy | typed feed/hold/pause-after-stroke/resume/stop, guarded job Start, FIFO-head package Start/Resume plus manual pen-change confirmation, and history reprint; disabled by default |
| HMI commissioning proxy | separate default-off opt-in exposing only guarded P113 and P116; requires the operator proxy flag |
| Preview | bounded SVG generated from immutable G-code X/Y moves |
| Diagnostics | authenticated read-only status/storage/integrity/support bundle |
| Token rotation | explicit root maintenance transaction with rollback |

The Pi settings API remains on `127.0.0.1:8765`; the HMI remains on
`127.0.0.1:8766`. The HMI web service proxies the sender with a systemd
credential, so browser JavaScript never receives the sender bearer token. The
sender service remains a separate process.
The Windows Converter V2 client connects directly to the configured sender URL
with a bearer token from its user environment. It does not reuse the HMI proxy.
The service refuses to start if `Sender:Urls` resolves to a non-loopback host.
The Windows OTA command, checksum, rollback, and verification boundary are in
[`../../v2/deploy/rpi4/README.md`](../../v2/deploy/rpi4/README.md).

## Routes

### GET `/healthz`

Unauthenticated local readiness check. It reports mock job/controller state,
hardware-authority status, explicit controller capabilities, runtime-control
state, and the separate `controllerProbe` observation.

### GET `/api/v1/status`

```json
{
  "serviceMode": "mock",
  "hasHardwareAuthority": false,
  "controllerState": "Idle",
  "activeJobId": null,
  "updatedAt": "2026-12-12T...",
  "capabilities": {
    "canObserveController": true,
    "canReadSettings": true,
    "canWriteSettings": false,
    "canUseRuntimeControls": true,
    "canStartMotion": false
  },
  "runtimeControls": {
    "feedOverridePercent": 100,
    "canAdjustFeedOverride": false,
    "canPause": false,
    "canResume": false,
    "canStop": false,
    "isPersistent": false,
    "updatedAt": "2026-12-12T..."
  },
  "controllerProbe": {
    "mode": "grblhal-telnet-readonly",
    "enabled": false,
    "connectionState": "Disabled",
    "endpoint": "10.10.10.2:23",
    "banner": null,
    "controllerState": "Unknown",
    "rawControllerState": null,
    "machinePosition": null,
    "workCoordinateOffset": null,
    "workPosition": null,
    "updatedAt": "2026-12-12T...",
    "lastStatusAt": null,
    "isFresh": false,
    "lastError": null
  },
  "ownerLease": null
}
```

The top-level `controllerState` continues to describe the mock job transport.
`controllerProbe.controllerState` is the independent observed grblHAL state.
Only the latter can describe a real controller, and even a fresh `Idle` value
does not grant motion authority by itself.

### GET `/api/v1/controller`

Returns the latest `ControllerProbeSnapshot`. The endpoint is authenticated and
read-only.

### GET `/api/v1/controller/settings`

Returns the authenticated read-only `ControllerConfigurationSnapshot` from the
controller session: mode, identity, firmware, capture time, revision,
fingerprint, freshness, error, and ordered setting rows. Unknown numeric IDs
remain visible. All rows are currently read-only; there is no persistent
settings-write route.

### GET `/api/v1/controller/runtime`

Returns the current `SenderRuntimeControlSnapshot`. Feed override is
nonpersistent and adjustable only while Running or Held. `canPause`,
`canResume`, and `canStop` reflect the active job and controller state.
`canPauseAfterStroke` is true only for a Running Sender-owned job whose
program contains an `M5` followed by a `G65 P115` `Q0`/`Q1` clear boundary.
`pauseAfterStrokePending` reports an accepted pending request, and
`pausedAfterStroke` reports that the stream gate is holding at that boundary.

### POST `/api/v1/controller/runtime/feed-override`

Accepts `{"percent": 10..200}` and returns the resulting runtime snapshot.
This job-scoped runtime control does not require `X-Owner-Lease` and is
rejected unless the controller is Running or Held.

### POST `/api/v1/controller/runtime/hold`
### POST `/api/v1/controller/runtime/pause-after-stroke`
### POST `/api/v1/controller/runtime/resume`
### POST `/api/v1/controller/runtime/stop`

Typed job-scoped runtime actions with no request body and no owner-lease
requirement. They resolve the active job and delegate to the existing
supervisor hold/resume/stop state machine. The real transport keeps them
disabled unless runtime controls are configured and its current controller
state/capabilities permit the requested action.

`hold` sends the realtime feed-hold byte. `pause-after-stroke` never sends a
mid-stroke hold: it records a Sender-owned pending request, lets the current
stroke finish, and stops the stream before sending the next line once the
transport observes the acknowledged M5/P115 clear boundary. The supervisor
transitions the job from Running to Held when the gate is reached. Resume
releases that gate and continues the same stream; Stop cancels the gate and
uses the existing controlled-stop sequence.
Every operator surface exposes one **Pause** button backed by
`pause-after-stroke`; it is disabled unless that safe boundary is available.
The immediate `hold` route remains available on the API for compatibility but
has no separate button in the phone, desktop, or Converter Device UI.

### HMI operator Start proxy

`hmi/server.py` exposes `POST /api/sender/jobs/{jobId}/start` only when
`--allow-runtime-controls` is enabled. The route accepts no request body and is
same-origin-only. It reads the Sender job, claims the single owner lease with
its server-side bearer token, runs Validate and Preflight for `Uploaded`,
`Stopped`, or `Validated` states, calls Start only after `Ready`, and releases
the lease before returning the final response. It rejects `Interrupted` and
other non-startable states without attempting automatic recovery. The browser
never receives the bearer or owner-lease token.

`hmi/server.py` also exposes the bodyless, same-origin-only
`POST /api/sender/work-queue/packages/{packageId}/print` route under the same
runtime-control flag. It claims and releases the owner lease server-side around
the Sender's fixed package-print endpoint. The Sender, not the HMI, verifies
FIFO-head identity, validates/preflights/starts the first incomplete Yellow →
Cyan → Magenta → Black channel, and owns automatic continuation after trusted
completion and fresh safety evidence. The phone, desktop, and embedded
Converter Device views share `operator-controls.js` eligibility and request
policy; non-head packages and active-job/stale/policy-off states remain
disabled. For a `Manual` package the FIFO-head action becomes the singular
**Confirm pen change · Start C/M/K** control, exposing only the next channel
from Sender's `AwaitingPenChange` summary; the browser cannot choose a channel.

### Diagnostics and support routes

| Route | Contract |
|---|---|
| `GET /api/v1/diagnostics` | Status, monitor, probe, owner snapshot, storage, runtime/config, jobs |
| `GET /api/v1/storage` | Capacity, stored bytes, quota, quarantine, disk availability |
| `GET /api/v1/storage/integrity` | Read-only per-job manifest/program size/hash results |
| `GET /api/v1/support-bundle` | `application/zip` with redacted support artifacts |

Inspection never changes, quarantines, or deletes jobs. The support ZIP contains
`README.txt`, `diagnostics.json`, and `SHA256SUMS`; it excludes bearer/lease
tokens and raw G-code. See [`SENDER_DIAGNOSTICS.md`](SENDER_DIAGNOSTICS.md).

### GET `/api/v1/monitor`

Returns the current `SenderMonitorSnapshot`:

```json
{
  "streamId": "process-specific-id",
  "sequence": 12,
  "eventKind": "job-running",
  "timestamp": "2026-12-12T...",
  "status": {
    "serviceMode": "mock",
    "hasHardwareAuthority": false,
    "controllerState": "Run",
    "activeJobId": "job-id",
    "updatedAt": "2026-12-12T...",
    "capabilities": {},
    "runtimeControls": {}
  },
  "activeJob": {},
  "latestJob": {},
  "workQueue": {
    "queue": [],
    "pastPrints": [],
    "maximumPastPrints": 10
  },
  "controllerProbe": {
    "mode": "grblhal-telnet-controller",
    "enabled": true,
    "connectionState": "Connected",
    "controllerState": "Run",
    "machinePosition": {"x": -25.0, "y": 12.0, "z": 0.0, "a": 0.0},
    "workCoordinateOffset": {"x": -232.9, "y": -191.2, "z": 0.0, "a": 0.0},
    "workPosition": {"x": 207.9, "y": 203.2, "z": 0.0, "a": 0.0},
    "activeJobProgressPercent": 37,
    "activeJobCompletedCommands": 3400,
    "activeJobTotalCommands": 9189,
    "activeJobToolState": "Engaged",
    "activeJobStreamPhase": "Streaming",
    "activeJobCommandIndex": 3400,
    "activeJobCommandKind": "Draw",
    "activeJobPhaseStartedAt": "2026-12-22T...",
    "activeJobCommandsPerSecond": 4.7,
    "activeJobAcknowledgementLatencyMs": 38.2,
    "activeJobCommandPhases": [
      {
        "kind": "Draw",
        "totalCommands": 8120,
        "completedCommands": 3100,
        "sampleCount": 3100,
        "averageAcknowledgementMs": 31.4
      }
    ],
    "activeJobPauseAfterStrokePending": false,
    "activeJobPausedAfterStroke": false,
    "commissioningEvidence": {
      "homed": true,
      "registered": true,
      "penClear": true,
      "parked": true,
      "homedObservedAt": "2026-12-22T...",
      "registeredObservedAt": "2026-12-22T...",
      "penClearObservedAt": "2026-12-22T...",
      "parkedObservedAt": "2026-12-22T..."
    },
    "isFresh": true,
    "activeOperation": "Running square.gcode",
    "operationStartedAt": "2026-12-12T..."
  }
}
```

`activeJob` is null unless a job is active. `latestJob` remains populated after
Stop/Fault so the HMI can display the terminal state. `workQueue` carries FIFO
CMYK packages in canonical Y→C→M→K program order and at most 10 completed
packages. The snapshot is a complete read model; no mutation authority is
encoded in it. `controllerProbe` is composed from the live transport/probe and
may be stale or disconnected during a long commissioning macro; its
`activeOperation` identifies why the command gate is busy. Optional
`workCoordinateOffset` (`WCO`) and `workPosition` (`WPos`) let the HMI map live
`MPos - WCO` coordinates into the G54 artwork frame without a second controller
connection.

`activeJobToolState` is optional display telemetry derived solely from job
commands already acknowledged by the Sender: `Unknown`, `Clear`, `Engaging`,
`Engaged`, or `Clearing`. It is present only while an active operation owns
the probe. `M3` acknowledgement advances to `Engaging`; the exact
`[MSG:P115 toolhead completion acknowledged]` response to the following
pen-down handshake advances to `Engaged`. `M5` acknowledgement advances to
`Clearing`, while the completion handshake advances to `Clear`. Clearing stays
engaged for visualization until the clear acknowledgement arrives. Probe
fingerprints include this state so SSE emits the transition. It is not
controller feedback independent of the command stream and grants no motion or
safety authority.

Execution telemetry extends the same derived display model:

- `activeJobStreamPhase`: `Unknown`, `Queued`, `Streaming`, `Holding`,
  `Draining`, `Completed`, `Stopped`, or `Faulted`;
- `activeJobCommandIndex` and `activeJobCommandKind`: most recently
  acknowledged non-blank line and display classification (`Other`, `Tool`,
  `Dwell`, `Travel`, or `Draw`);
- `activeJobPhaseStartedAt`: when the current phase/command kind began;
- `activeJobCommandsPerSecond`: rolling ten-second acknowledgement rate; and
- `activeJobAcknowledgementLatencyMs`: exponential moving average of command
  send-to-response latency;
- `activeJobCommandPhases`: per-kind total/completed counts, sample count, and
  exponentially weighted acknowledgement latency for `Draw`, `Travel`, `Tool`
  (`M3`, `M5`, and all `G65 P115`), `Dwell`, and `Other`; and
- `activeJobPauseAfterStrokePending` / `activeJobPausedAfterStroke`: Sender
  boundary-pause state for the active stream.

These values share the probe fingerprint and SSE snapshot. Command kind is a
coarse visualization classification of the already streamed command, not a
second motion planner. The preview SVG's completed bands carry
`data-command-start` / `data-command-end`, allowing the HMI to reveal segments
only after their source command is acknowledged, with the prior percentage
threshold retained as fallback.
The phone, desktop, and Converter ETA displays derive remaining time per phase
from remaining commands multiplied by that phase's acknowledgement average,
then blend it with the calibrated plan. A whole package uses live ETA for the
active channel plus stored plan duration or the measured completed-channel
rate for future channels. Manual pen-change waiting time is excluded.

`machinePosition`, `workCoordinateOffset`, and derived `workPosition` are
latched across partial grblHAL status reports so an MPos-only report does not
erase the last WCO. Long-running P113/P116 writes release the Telnet reader
gate and use exclusive foreground status polling, allowing `?` samples during
the macro; the probe fingerprint therefore streams changing A/X/Y and
`activeOperation` through SSE. Before a commissioning action, Sender makes a
best-effort read-only `$#` query to seed the current G54 offset for preview
frame alignment; failure never blocks the guarded macro.

`commissioningEvidence` republishes the transport's volatile acknowledgement
timestamps for P113/P116 without exposing it as motion authority. It is
included in the probe fingerprint, so phone, desktop, and Converter V2 can
observe macro completion even when the action was initiated through another
authorized UI. Consumers mirror the flags without a wall-clock freshness
window; Sender restart or controller invalidation clears them. Successful P113 sets `homed`,
`registered`, and `penClear`, with `parked=false`; P116 also sets `parked=true`
and preserves registration. Preflight requires `penClear`, not `parked`.

### GET `/api/v1/events`

Authenticated `text/event-stream`. Each `sender-state` event carries a complete
`SenderMonitorSnapshot`; the SSE ID is `<streamId>:<sequence>`. A new connection
immediately receives the latest snapshot, making reconnect restoration
independent of durable event history. The service emits on job sequence changes
and on controller connection/state/position/freshness/active-operation changes,
and sends a keepalive comment every ten seconds.

The HMI does not connect directly. Its Python server on `127.0.0.1:8766`
proxies the stream, adds the bearer token from
`$CREDENTIALS_DIRECTORY/sender-token`, and returns only same-origin SSE data.

### Windows Converter V2 client

`ConverterV2.Sender.Client` implements the authenticated HTTP contract used by
the Windows Device stage. Runtime configuration is:

```text
CONVERTER_V2_SENDER_TOKEN=<bearer token>       # required, user environment
CONVERTER_V2_SENDER_URL=http://127.0.0.1:8767  # default; tailnet Serve URL supported
CONVERTER_V2_SENDER_PROFILE_ID=converter-v2-python-bridge
```

The token is never rendered, stored in the repository, or placed in a URL.
Launch arguments may override the URL and profile identity but cannot provide a
token.

The client:

- checks authenticated `/api/v1/status` and lists jobs;
- acquires/reuses/renews one owner lease;
- reads the planned G-code as strict UTF-8, enforces the 8 MiB limit, computes
  SHA-256, and builds a stable `profile:hash` idempotency key;
- uploads exact file content and the job/profile headers;
- uploads an audited four-program CMYK set as one work-queue package;
- requests sender-owned automatic printing of an uploaded package;
- selects `Automatic` or `Manual` package pen-change mode, defaulting CMYK
  packages to manual confirmation;
- validates the immutable stored hash;
- maps server `error`/`reasons` into typed client errors;
- reads controller settings and runtime-control state;
- sends job-scoped feed override, immediate hold, pause-after-stroke, and
  resume/stop without an owner lease;
- supports owner-leased Pause, Resume, and Stop job methods.

The desktop motion gate separates capabilities:

```text
planned job + authenticated sender + matching profile
    => Upload + Validate + Preflight

previous conditions + hardware authority + fresh safety
    => Start Print
```

The combined Upload + Start path requires hardware authority, always performs a
new upload/validate/preflight sequence, requires that new result to be Ready,
and only then calls Start. It cannot reuse an old Ready revision. The sender
still rechecks safety in `/start`.

Converter V2 presents these as one **Upload only / Upload and print** choice.
CMYK Upload and print performs package upload followed by the package print
route below; the sender, not the Windows client, owns continuation between
channels.

### Owner lease routes

| Method | Route | Contract |
|---|---|---|
| `GET` | `/api/v1/owner` | Return owner/expiry without the secret token |
| `POST` | `/api/v1/owner/claim` | Claim the single lease with `{"ownerId":"..."}` |
| `POST` | `/api/v1/owner/renew` | Slide expiry using `X-Owner-Lease` |
| `POST` | `/api/v1/owner/release` | Release using `X-Owner-Lease` |

Only one owner can hold the lease. The lease is in memory, expires after the
configured TTL, and clears on restart. Mutating job routes return `409` without
a current matching token.

### GET `/api/v1/jobs`

Returns uploaded job summaries newest first.

### GET `/api/v1/jobs/{id}`

Returns one job summary or `404`.

### POST `/api/v1/jobs`

The body is raw UTF-8 G-code text. Required headers:

```text
X-Owner-Lease: <lease-token>
X-Job-Name: <operator-visible filename>
X-Profile-Id: <job/profile identity>
Idempotency-Key: <stable caller key>
Content-Type: text/plain
```

The service computes the lowercase SHA-256 digest, line count, and byte size.
The optional `X-Estimated-Duration-Seconds` header records a caller-supplied
estimate from 1 second through 7 days. It is display metadata, not controller
timing evidence. Converter V2 now sends the calibrated Motion Review projected
duration with both **Send to printer** and **Send and print** for single
G-code; it is distinct from unavailable transport progress percentage.
The same idempotency key returns the existing job rather than creating a second
job, including after restart because the service stores a hash of the key.
Payloads over the configured limit return `413`.

Upload also parses the first generated `bed motion` header:

- `XY only` becomes `motionMode: "XYOnly"`;
- `x_theta/y_theta` or `bed motion tangent` becomes
  `motionMode: "XThetaYTheta"`;
- missing/unrecognized headers become `Unknown`.

The HMI maps `XYOnly` to center-only registration through the existing
`G65 P111` then `G65 P100 Q3`. `P100 Q3` remains locked in the current firmware
source. It maps `XThetaYTheta` to verified `G65 P113`, which performs `P111` and
`P100 Q0`.

### GET `/api/v1/work-queue`

Returns `SenderWorkQueueSnapshot` directly: FIFO `queue` packages, newest-first
`pastPrints`, and `maximumPastPrints: 10`. Each package exposes its canonical
`order` (`Y,C,M,K`), four program summaries and states, `currentChannel`,
`currentJobId`, and completed count. This is an authenticated read-only route.

### POST `/api/v1/work-queue/packages`

Requires the current owner lease and JSON. Exactly four `programs` entries are
required with unique channels `Y`, `C`, `M`, and `K`; the service canonicalizes
them to Yellow, Cyan, Magenta, Black order regardless of request order. Each
program carries `channel`, `name`, `gcode`, and optional
`estimatedDurationSeconds`; package fields are `name`, `profileId`,
`manifestName`, optional `idempotencyKey`, and optional `penChangeMode`
(`Automatic` or `Manual`, default `Automatic`).

The service validates all four before creating their immutable jobs, rolls back
jobs it created on failure, and persists one package record. Repeating the same
content/package identity or idempotency key returns the existing package;
`penChangeMode` is part of package identity and is preserved by reprint. Queue
program summaries also expose `estimatedDurationSeconds` and `lineCount` for
package-remaining estimates. The
route returns `201` with a `SenderPackageSummary`. A request above the bounded
package body limit returns `413`; malformed or missing channels return `400`.

Start order is authoritative in the core supervisor. Only the first incomplete
Y→C→M→K program of the FIFO head package may start; attempts to start another
channel, a later package, or an unrelated job return `409`.

### POST `/api/v1/work-queue/packages/{packageId}/print`

Requires the current owner lease and selects Upload-and-print for the FIFO-head
package. The supervisor idempotently returns the active summary if that
package's automatic print is already running/held; otherwise it validates and
preflights the first incomplete Y→C→M→K program and starts it. Continuation is
armed only after that program reaches `Running`; a rejected preflight or start
leaves the package `Blocked` with no motion.

After each channel produces trusted completion evidence, the real grblHAL
transport supplies normal-program-end, sender-drained, controller-Idle,
P115-after-M5 full-pen-clear, and measured G53-park evidence to
`AcknowledgeJobCompletionAsync`. The supervisor validates the next channel,
takes a fresh safety snapshot, and starts it only when Preflight and Start both
pass. The mock transport still relies on an explicit test completion call.
Stop, Fault, a
safety rejection, or a Start failure disarms continuation. The continuation
set is process-local and deliberately cleared at startup, so a sender restart
never resumes a package from stale safety evidence; the operator must issue a
new guarded print request. After K completes, the package moves to `pastPrints`.
Each generated channel ends with M5 clear, optional commissioned full retract,
measured G53 park, and M2. Accepted completion of a registration-preserving
channel keeps the established G54 registration valid, so C → M → K does not
repeat P113 and no elapsed-time blocker is applied. One package therefore
requires one Home & Register before Y.

With `penChangeMode: Manual`, trusted completion of Y, C, or M leaves that
channel parked, clears process-local continuation, and reports package state
`AwaitingPenChange` with the single next `currentChannel`. A new guarded
`/print` request is the operator's confirmation: it validates/preflights/starts
only that next channel and rearms the same one-channel boundary. `Automatic`
packages retain unattended continuation. Manual waits are operator-controlled
and excluded from motion ETA.

Real job lines use `JobCommandTimeoutMs` (default 30 s) so bounded P115 B12
toolhead waits can complete, and the final Idle wait uses
`JobCompletionTimeoutMs` (default 10 min). `CommandTimeoutMs` remains the
shorter timeout for control operations.

The default mock transport has no hardware authority and cannot emit completion
evidence, so Upload-and-print calls fail closed outside the explicitly
configured real transport and Upload only remains the usable mode.

### POST `/api/v1/work-queue/packages/{packageId}/reprint`

Requires the current owner lease and a bodyless request. The source must be a
completed package in the last-10 `pastPrints` history. A reprint never resets
the archived package or its completed jobs: it reads each immutable source
program through the hash-verifying job store, creates four fresh job IDs with
the same program identity and metadata, and enqueues a fresh package whose
`reprintOfPackageId` identifies the history source and whose `penChangeMode`
matches the source package.

The route requires the work queue to be empty before creating the copy, or an
existing queued reprint of the same source at the FIFO head. That second case
is the retry path when validation, preflight, Start, or safety blocks the first
attempt: the blocked copy is reused instead of creating duplicate jobs.
Another queued package or an unrelated active job returns `409` without side
effects.

After persisting the fresh package, the supervisor invokes the same guarded
FIFO package print flow: Validate, Preflight, fresh safe-state check, Start,
and per-channel continuation after trusted completion evidence. A safety
rejection leaves the fresh copy `Blocked` with a reason and no motion; a later
request for the same history item retries that copy. The source history record
remains unchanged.

### GET `/api/v1/jobs/{id}/preview.svg`

Returns a bounded, locally generated plasma-style trace from immutable G-code.
Machine X/Y/A motion is inverse-rotated by `A / 12.03324°` into bed-local
geometry. Pending drawing is graphite, up to 100 command-order completed bands
are white with a lightweight luminous treatment, and a white-hot head plus
sparks are positioned from live work X/Y while the bed layer rotates from live
work/full A with client-side transform interpolation. During P113/P116 the
same view renders the neutral/cyan gantry cross and live bed even though the
latest job is Completed. Stable classes and
data attributes publish the bed transform and center. The route requires the
bearer token, returns `image/svg+xml`, applies a content security policy, and
never includes the token. This is a G-code-derived visual preview, not the
source SVG, a camera image, or evidence of plasma hardware.

### POST `/api/v1/jobs/{id}/validate`

Requires the owner lease. Re-reads the immutable G-code and verifies its stored
SHA-256 before moving:

```text
Uploaded or Stopped -> Validated
```

### POST `/api/v1/jobs/{id}/preflight`

Requires the owner lease. Evaluates current machine safety evidence and moves
`Validated -> Ready` only when all conditions match:

- controller connected and fresh;
- controller Idle;
- X/Y home confirmed;
- P100 registration confirmed;
- pen clearance confirmed;
- active profile matches the job;
- loaded plan SHA-256 and revision match the job;
- observed non-probe controller `Pn:` flags exactly match
  `Sender:ControllerTransport:ExpectedAssertedInputPinFlags`, which defaults
  empty; `P` is excluded as the toolhead's dynamic contact-ready/clear-ready
  assertion;
- no provider-supplied blocking reason.

A failure returns `409` with a `reasons` array and leaves the job `Validated`.
The default mock provider is deliberately unsafe/unavailable, so it cannot
make a real job Ready. The deployed service uses the opt-in real transport
provider, which reads fresh controller observation plus controller-bound
in-memory evidence, verifies stored plan bytes against the job SHA-256, and
requires `Sender:Safety:ActiveProfileId` to match. Stop/reset, alarm or
transport fault, disconnect, and service restart clear the evidence. Starting
a job clears only optional parked state; an accepted normal completion retains
home/P100 registration and refreshes clear/park facts when the command stream
is registration-preserving. A completion containing a home/work-coordinate
mutation clears the retained evidence. Preflight is a non-motion
evaluation and is available after validated upload under ADR-028; Start remains
gated separately.

### POST `/api/v1/controller/home-register`

Available only when the source real transport is enabled with both
`EnableHardwareAuthority=true` and `EnableCommissioningActions=true`. Requires
the owner lease and:

```text
X-Commissioning-Confirm: RUN_HOME_AND_REGISTER
```

The transport requires connected fresh Idle state whose non-probe `Pn:` flags
exactly match the configured baseline, sends `G65 P113`, and records home plus
P100 registration plus pre-start pen-clear only after observing
`[MSG:P113 HOME + REGISTER wrapper complete]` and two consecutive fresh Idle
status reports. It sets `parked=false` because the wrapper ends on the bed. A
missing acknowledgement times out without recording evidence.

### POST `/api/v1/controller/pen-up-park`

Uses the same real-transport, authority, commissioning, lease, fresh-Idle, and
clear-input requirements with:

```text
X-Commissioning-Confirm: RUN_PEN_UP_AND_PARK
```

It sends `G65 P116` and records home, pen-clear, and parked evidence only after
`[MSG:P116 pen-up, home, and park complete]` followed by two consecutive fresh
Idle status reports. It preserves prior P100 registration evidence and is
optional for Preflight. These
routes are not mapped in mock mode. They are mapped by the current real
transport deployment and remain conditionally available only while hardware
authority and commissioning enablement are true. `G65 P113` has passed a
supervised wireless run with the exact `ZA` baseline and `G65 P116` has passed
clear/park evidence. A corrected wireless square job also reached automatic
`Completed` and measured G53 park. One earlier P113 attempt returned
unexplained controller error39; paper presence is not causal because it does
not affect Hall-effect magnet detection.

### HMI fixed commissioning routes

The HMI server can relay only the two routes above when started with both
`--allow-runtime-controls` and `--allow-commissioning-macros`:

```text
POST /api/sender/controller/commissioning/home-register
  -> POST /api/v1/controller/home-register
POST /api/sender/controller/commissioning/pen-up-park
  -> POST /api/v1/controller/pen-up-park
```

Requests must be same-origin and bodyless. The HMI server claims the owner
lease with its credential, attaches the exact fixed
`X-Commissioning-Confirm` value, allows up to 610 seconds for the guarded
Sender action, and releases the lease. Browser JavaScript supplies neither
the Sender token, lease token nor confirmation value and cannot choose a
command or upstream path. The commissioning flag is off by default and is
rejected unless runtime controls are also enabled. Enabling it on the deployed
unit therefore intentionally extends authenticated tailnet operator authority
to these two protected actions. The Sender's hardware-authority,
commissioning-enablement, fresh-Idle, active-operation, exact-input-baseline
and exact-completion-message checks remain mandatory.

### POST `/api/v1/jobs/{id}/recover`

Requires the owner lease and header `X-Recovery-Confirm: REVIEWED_SAFE`.
`Interrupted -> Stopped` only after the same current safety checks pass. The
caller must then Validate and Preflight again. Recovery never resumes a job.

### POST `/api/v1/jobs/{id}/start`

Mock transition:

```text
Ready           -> Starting -> Running
Controller Idle -> Run
```

`Starting` is persisted before the mock transport call so a process failure
during start cannot be mistaken for an unstarted upload. Start re-evaluates
current safety evidence; missing/mismatched evidence downgrades the job to
`Validated` and rejects Start.

### POST `/api/v1/jobs/{id}/pause`

```text
Running -> Held
Run     -> Hold
```

These `/jobs/{id}` pause/resume/stop routes require the owner lease. The
separate `/api/v1/controller/runtime/hold|resume|stop` routes are job-scoped
operator controls and do not require it.

### POST `/api/v1/jobs/{id}/resume`

```text
Held -> Running
Hold -> Run
```

### POST `/api/v1/jobs/{id}/stop`

```text
Running or Held -> Stopped
Run or Hold     -> Idle
```

The active job pointer clears when stopped.

`Starting`, `Running`, or `Held` jobs reload as `Interrupted`. Interrupted jobs
cannot Start; explicit reviewed-safe recovery moves them to `Stopped`.

## Persistent storage

Each job is stored under `Sender:StateDirectory`:

```text
jobs/<job-id>/program.gcode
jobs/<job-id>/job.json
quarantine/<invalid-job>
work-queue.json
```

Program bytes are immutable. Manifests use schema version 3 and record profile,
hash, size, line count, lifecycle state, revision, motion mode, optional
estimated duration, start/finish timestamps, and hashed idempotency key.
Version-1 and version-2 manifests remain readable.
New job directories and manifest updates activate through same-filesystem
rename. Startup removes abandoned staging directories; malformed, mismatched, or
hash-invalid job directories are moved to quarantine.

`work-queue.json` uses schema version 1 and atomically replaces the ordered
queued-package list plus the last-10 completed-package history. A malformed
queue document is first moved under `quarantine/` and the queue starts empty
rather than silently reordering or fabricating history.

Defaults are 64 jobs and 256 MiB persisted storage. The service returns `507`
when either limit would be exceeded.

## Failure model

| HTTP | Meaning |
|---:|---|
| `400` | Invalid metadata, missing G-code, or oversized content |
| `401` | Missing or invalid bearer token |
| `404` | Job not found |
| `409` | Lease, lifecycle, or safety gate rejected the action |
| `413` | Upload body exceeds configured limit |
| `507` | Persistent job count or storage quota exceeded |

## Production configuration and remaining requirements

The Pi runs the real transport only with hardware authority,
job-runtime controls, guarded commissioning, the bench-supported exact `ZA`
baseline, and a matching active safety profile. The source defaults remain
mock/off outside that reviewed configuration. Production work must preserve:

1. The selected job/transport/status classes from staged ioSender and pinned
   external binary references.
2. Volatile evidence: restart, start, stop/reset, alarm, or disconnect clears
   it; P113 is refreshed explicitly before job authority is used, while P116 is
   optional service evidence.
3. Controller status/event freshness and authoritative Idle/Alarm invalidation.
   Initial connection retry and established-link detach/reconnect are covered;
   character-counting flow control remains open.
4. Authenticated upload/start/pause/resume/stop with idempotency keys and the
   owner-lease boundary.
5. Automatic completion from normal M2, P115 after M5, and measured park. The
   first supervised live drawing reached `Completed` without an external
   completion call after 45.6 s.
6. P113/P116 evidence validation alongside normal job completion.
7. Simulator/mock coverage before hardware changes and guarded real-hardware
   tests for motion-affecting changes.
8. One physical controller session for observation and runtime commands; the
   read-only probe must stay off while the real transport owns that session.
9. Loopback-only service authority behind authenticated tailnet access or an
   equivalent proxy.

The API must never expose raw shell commands, arbitrary macros, direct G-code
socket access, or a path that bypasses this single authority.

The authenticated tailnet sender endpoint is:

```text
https://rpi4-hmi.tail9c7564.ts.net:8443
```

Windows can also use an SSH local forward. A configured URL being syntactically
valid is not proof of reachability, authority, or safety. See
[`TAILSCALE_ACCESS.md`](TAILSCALE_ACCESS.md).

Token rotation is intentionally not an API route. Use
`v2/tools/rotate-rpi4-sender-token.ps1`; the root helper refuses active/non-Idle
state, preserves non-token environment settings, restarts sender and HMI proxy,
verifies new-token health, and rolls back on failure.

Tailscale Serve publishes only HMI port `8766` and sender port `8767` as
tailnet-only HTTPS targets. Funnel and Tailscale SSH remain disabled. The local
HMI proxy returned `event: sender-state` from loopback port `8766`; its web unit
loads the sender credential through systemd.
The HMI runtime and commissioning proxy flags remain off by default in the
generic CLI because Tailscale Serve uses the same HMI origin. The deployed Pi
unit intentionally enables both for authenticated phone/laptop operator use.
It exposes only the typed feed/hold/pause-after-stroke/resume/stop, job Start,
FIFO-head package Start/Resume plus manual pen-change confirmation, history
reprint and two fixed
commissioning routes above to clients that can reach the tailnet-only HMI.

## Integration test fixture

`ConverterV2.TestSupport.FakeGrblHalController` provides a loopback-only fake
controller for broader sender tests. It supports a configurable banner, cyclic
status responses, `ok` responses to command lines, request history, delays,
custom alarm/error/malformed responses, and forced disconnects.

The fixture is test-only. It is not included in the published Pi service and
cannot contact the real controller.
