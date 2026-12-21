# Converter V2 Sender Supervisor API

## Status

This is the staged loopback contract for the future single Pi-local sender and
motion supervisor. The current implementation uses
`ConverterV2.Sender.Core.MockControllerTransport` for job state, read-only
controller settings, and job-scoped runtime controls, and always reports:

```json
{
  "serviceMode": "mock",
  "hasHardwareAuthority": false
}
```

It has an optional, disabled-by-default, read-only grblHAL Telnet probe. The
probe can connect to RP23CNC, capture the banner, send only `?`, and parse
status/alarm information. It remains a separate observation path until a real
runtime-capable controller session is enabled; it cannot stream G-code, issue
macros/jogs, or unlock controls.
The mock service was deployed to the Pi4 under
`converter-v2-sender.service` on 2026-12-12. It is enabled, listens only on the
Pi loopback interface, and remained mock/no-authority after the OTA restart.
On 2026-12-21 the isolated machine switch was installed and the Pi
`converter-machine-eth0` profile was activated at `10.10.10.10/24`. RP23CNC
at `10.10.10.2:23` returned `GrblHAL 1.1f` and fresh Idle zero position; the
deployed sender's optional read-only probe was enabled and reported
`Connected`, `Idle`, fresh, and error-free through `/api/sender/status`.
`Pn:ZAP` was present in the raw status. The operator subsequently confirmed
the carriage has no pen and is clear, so active `P` is consistent with the
toolhead's deliberate clear-ready assertion; `Z` and `A` remain unexplained.
The service still reports mock/no hardware authority and cannot start motion.

The source now also includes `GrblHalControllerTransport`, an explicit opt-in
single-connection grblHAL Telnet session with status/settings reads, lockstep
`ok`-acknowledged G-code streaming, and realtime feed/hold/resume/reset bytes.
It is mutually exclusive with the separate read-only probe and defaults off.
When that source transport is selected, its volatile evidence ledger and
`ControllerMachineSafetyStateSource` replace the mock-only unsafe provider.
Evidence is accepted only after exact `G65 P113` or `G65 P116` completion
messages followed by fresh Idle status. The deployed Pi service now runs this
transport only for read-only observation with hardware authority, runtime
controls, and commissioning disabled; it cannot start motion.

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
| Controller | Deployed: real grblHAL Telnet transport in read-only observation mode |
| Hardware authority | `false` by default and on the deployed Pi |
| Read-only probe | disabled by default and disabled on the current Pi deployment because the real transport owns the single connection |
| Real transport | opt-in `GrblHalControllerTransport`; deployed read-only on RPI4-HMI with hardware authority and commissioning off |
| Safety evidence source | default mock: `UnsafeMachineSafetyStateSource`; opt-in real transport: `ControllerMachineSafetyStateSource` |
| Asserted-input baseline | `Sender:ControllerTransport:ExpectedAssertedInputPinFlags`, default empty; bench-supported RP23U5XBB setting is `ZA` |
| Commissioning actions | source only, default off; require explicit hardware authority, owner lease, and exact confirmation header |
| Serial access | none; `converter` is not in `dialout` and `PrivateDevices=true` |
| Deployment | versioned OTA release behind an atomic symlink |
| Startup recovery | reload jobs; mark Starting/Running/Held as Interrupted |
| Persistent mutation ownership | one short-lived owner lease; 60 s default |
| Runtime controls | job-scoped feed override and hold/resume/stop; no owner lease |
| Persistent settings | read-only snapshot; writes disabled |
| Production safety gate | fail-closed without fresh controller-bound evidence, configured profile, verified stored plan, and exact expected asserted-input baseline |
| HMI monitor | authenticated SSE through `127.0.0.1:8766` |
| HMI runtime proxy | typed feed/hold/resume/stop routes; disabled by default |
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

### POST `/api/v1/controller/runtime/feed-override`

Accepts `{"percent": 10..200}` and returns the resulting runtime snapshot.
This job-scoped runtime control does not require `X-Owner-Lease` and is
rejected unless the controller is Running or Held.

### POST `/api/v1/controller/runtime/hold`
### POST `/api/v1/controller/runtime/resume`
### POST `/api/v1/controller/runtime/stop`

Typed job-scoped runtime actions with no request body and no owner-lease
requirement. They resolve the active job and delegate to the existing
supervisor hold/resume/stop state machine. They remain mock/no-hardware-
authority in this build.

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
`activeOperation` identifies why the command gate is busy.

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
- validates the immutable stored hash;
- maps server `error`/`reasons` into typed client errors;
- reads controller settings and runtime-control state;
- sends job-scoped feed override and hold/resume/stop without an owner lease;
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
timing evidence.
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
`manifestName`, and optional `idempotencyKey`.

The service validates all four before creating their immutable jobs, rolls back
jobs it created on failure, and persists one package record. Repeating the same
content/package identity or idempotency key returns the existing package. The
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

Real job lines use `JobCommandTimeoutMs` (default 30 s) so bounded P115 B12
toolhead waits can complete, and the final Idle wait uses
`JobCompletionTimeoutMs` (default 10 min). `CommandTimeoutMs` remains the
shorter timeout for control operations.

The current mock transport has no hardware authority and cannot emit completion
evidence, so live Upload-and-print calls fail closed and Upload only remains
the usable mode.

### GET `/api/v1/jobs/{id}/preview.svg`

Returns a bounded, locally generated X/Y trace from the immutable stored
G-code. Drawing moves after `M3` are blue, pen-up moves are light gray, and the
bed center is marked in red. The route requires the bearer token, returns
`image/svg+xml`, applies a content security policy, and never includes the
token. This is a toolpath preview, not the source SVG or a camera image.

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
- post-clear off-bed park confirmed;
- active profile matches the job;
- loaded plan SHA-256 and revision match the job;
- observed non-probe controller `Pn:` flags exactly match
  `Sender:ControllerTransport:ExpectedAssertedInputPinFlags`, which defaults
  empty; `P` is excluded as the toolhead's dynamic contact-ready/clear-ready
  assertion;
- no provider-supplied blocking reason.

A failure returns `409` with a `reasons` array and leaves the job `Validated`.
The default and deployed mock provider is deliberately unsafe/unavailable, so
it cannot make a real job Ready. The opt-in real transport provider reads fresh
observation plus unexpired in-memory evidence, verifies stored plan bytes
against the job SHA-256, and requires `Sender:Safety:ActiveProfileId` to match.
Evidence is invalidated by job start, stop/reset, alarm, disconnect, or service
restart. Preflight is a non-motion evaluation and is available after validated
upload under ADR-028; Start remains gated separately.

### POST `/api/v1/controller/home-register`

Available only when the source real transport is enabled with both
`EnableHardwareAuthority=true` and `EnableCommissioningActions=true`. Requires
the owner lease and:

```text
X-Commissioning-Confirm: RUN_HOME_AND_REGISTER
```

The transport requires connected fresh Idle state whose non-probe `Pn:` flags
exactly match the configured baseline, sends `G65 P113`, and records home plus
P100 registration only after observing
`[MSG:P113 HOME + REGISTER wrapper complete]` and two consecutive fresh Idle
status reports. It does not mark pen-clear or parked evidence. A missing
acknowledgement times out without recording evidence.

### POST `/api/v1/controller/pen-up-park`

Uses the same real-transport, authority, commissioning, lease, fresh-Idle, and
clear-input requirements with:

```text
X-Commissioning-Confirm: RUN_PEN_UP_AND_PARK
```

It sends `G65 P116` and records home, pen-clear, and parked evidence only after
`[MSG:P116 pen-up, home, and park complete]` followed by two consecutive fresh
Idle status reports. It preserves prior P100 registration evidence. These
routes are not mapped in mock mode. They are mapped by the current real
transport deployment but remain disabled because commissioning and hardware
authority are off. `G65 P113` has passed a supervised wireless run with the
exact `ZA` baseline and `G65 P116` has passed clear/park evidence. A corrected
wireless square job also reached automatic `Completed` and measured G53 park.
One earlier P113 attempt returned unexplained controller error39; paper
presence is not causal because it does not affect Hall-effect magnet
detection.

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
current safety evidence; stale/mismatched evidence downgrades the job to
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

## Production requirements

Before replacing the mock transport:

1. Port only the selected job/transport/status classes from staged ioSender.
2. Pin or replace all external ioSender binary references.
3. Use the verified exact `ZA` baseline for RP23U5XBB, complete supervised
   `P116` evidence, and configure a matching active profile before enabling
   job authority. Keep hardware authority and commissioning disabled outside
   reviewed tests.
4. Keep controller status/event freshness and authoritative Idle/Alarm
   invalidation, and add reconnect plus character-counting flow control.
5. Add authenticated upload/start/pause/resume/stop with idempotency keys.
6. Use the source transport completion monitor (normal M2, P115 after M5,
   measured park) in the first live drawing and validate that it reaches
   `Completed` without an external completion call.
7. Validate P116/P100 evidence alongside that live completion result.
8. Test with the grblHAL simulator and mock transport before real hardware.
9. Consolidate status observation and runtime commands into one physical
   controller-session instance before enabling a real transport.
10. Keep the service loopback-only behind authenticated Tailscale Serve or an
   equivalent proxy for Windows access.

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
The HMI runtime proxy flag remains off by default because Tailscale Serve uses
the same HMI origin. Enabling it exposes only the typed job-runtime POST routes
to every client that can reach that server.

## Integration test fixture

`ConverterV2.TestSupport.FakeGrblHalController` provides a loopback-only fake
controller for broader sender tests. It supports a configurable banner, cyclic
status responses, `ok` responses to command lines, request history, delays,
custom alarm/error/malformed responses, and forced disconnects.

The fixture is test-only. It is not included in the published Pi service and
cannot contact the real controller.
