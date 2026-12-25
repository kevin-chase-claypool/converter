# Converter V2 Pi Sender Service

This is the Pi-local sender service. It provides the authenticated supervisor
HTTP contract and job lifecycle with a safe mock default and an explicitly
configured real grblHAL Telnet transport.

**Safety boundary:** source defaults keep hardware authority, runtime controls,
and commissioning off. The deployed Pi configuration enables them only behind
the owner lease, safety evidence, matching profile, verified plan, exact
asserted-input baseline, and typed routes described below. The separate
read-only grblHAL Telnet probe remains disabled because the real transport owns
the single controller connection.

Do not treat a connected controller as permission to print. Job start/stop and
HMI transport controls remain authority-disabled until the separate
sender/safety gates pass.

The controller session exposes an authenticated read-only grblHAL settings
snapshot and job-scoped runtime controls. Feed override is nonpersistent and
available only while Running or Held; immediate hold, P115-boundary
pause-after-stroke, resume, and stop use the same active-job state machine
without requiring the desktop owner lease. Persistent `$` settings writes and
raw commands are not exposed.

Jobs are now persisted atomically on disk. A restart reloads uploaded jobs and
idempotency keys. Any job persisted in `Starting`, `Running`, or `Held` becomes
`Interrupted`; it is never made active or resumed automatically.

Job mutation now requires a single short-lived owner lease. A job follows:

```text
Uploaded -> Validated -> Ready -> Starting -> Running
```

With the default mock transport, the production safety source is intentionally
unavailable and fail-closed. The opt-in real transport instead uses
`ControllerMachineSafetyStateSource`, which requires a fresh connected Idle
controller, controller-bound home/P100/pre-start pen-clear evidence, a configured
matching active profile, a verified immutable plan, and controller input flags
matching the configured exact baseline. The deployed Pi release runs the real
transport with hardware authority, runtime controls, and guarded commissioning
enabled for the isolated machine network.

## Opt-in grblHAL Telnet transport source

`ConverterV2.Sender.Core` now contains
`GrblHalControllerTransport`, a single-session real Telnet transport behind
default-off configuration:

```text
Sender__ControllerTransport__Enabled=true
Sender__ControllerTransport__EnableHardwareAuthority=false
Sender__ControllerTransport__EnableRuntimeControls=false
Sender__ControllerTransport__EnableCommissioningActions=false
Sender__ControllerTransport__ExpectedAssertedInputPinFlags=ZA
Sender__ControllerTransport__CommandTimeoutMs=10000
Sender__ControllerTransport__JobCommandTimeoutMs=30000
Sender__ControllerTransport__JobCompletionTimeoutMs=600000
Sender__ControllerTransport__CommissioningTimeoutMs=600000
```

It is mutually exclusive with `Sender__ControllerProbe__Enabled=true`, because
the transport owns the one controller connection. Connection parameters reuse
the `Sender__ControllerProbe__*` host/port/timeout settings.

When enabled, the transport reads status and `$$` settings on that connection,
publishes fresh controller/probe snapshots, streams job lines one-at-a-time
awaiting `ok`, and implements feed override plus feed-hold/cycle-start/soft-reset
runtime bytes when runtime controls are separately enabled.

The job stream also stops safely at a pen-up when requested. If the program
contains `M5` followed by `G65 P115 Q0/Q1`, `pause-after-stroke` arms a
Sender-owned gate. The transport continues through the current stroke, waits
for the acknowledged clear boundary, and holds before sending the next line.
Resume releases that same gate; it does not inject a mid-stroke feed hold.

Per job it counts command kinds before streaming and publishes
`activeJobCommandPhases` in the probe: totals, completed counts, sample counts,
and exponentially weighted acknowledgement latency for Draw, Travel, Tool,
Dwell, and Other phases. Phone and desktop ETA helpers combine those live
phase estimates with the calibrated plan and expose package-remaining motion
time without counting manual pen-change waits.

Job lines use the 30-second `JobCommandTimeoutMs`, allowing P115's bounded
`B12` toolhead waits. After the last line, `JobCompletionTimeoutMs` defaults
to ten minutes while waiting for final Idle. The shorter `CommandTimeoutMs`
continues to bound control operations rather than whole drawing moves.

### Controller evidence and commissioning actions

When the real transport is selected, `ControllerMachineSafetyStateSource`
reads current controller state from the transport and volatile evidence from
its safety ledger. Evidence is recorded only from exact macro completion
messages followed by two consecutive fresh Idle status reports:

- `G65 P113` + `[MSG:P113 HOME + REGISTER wrapper complete]` records home,
  P100 registration, and pre-start pen-clear from the wrapper's M5 clearance
  dwell. It ends on the bed, so `parked` remains false.
- `G65 P116` + `[MSG:P116 pen-up, home, and park complete]` records home,
  P115-confirmed pen-clear, and optional full-retract/off-bed parked state
  while preserving prior registration evidence. Preflight does not require
  this optional park.

`G65 P113` passed a supervised wireless tailnet run on 2026-12-21 with the
expected `ZA` baseline and the operator's selected controller settings;
authority was disabled again after the run. `G65 P116` also passed, and a
corrected wireless 34-line square job reached automatic `Completed` with fresh
Idle at measured G53 park; authority was disabled after completion. One
earlier P113 attempt returned controller error39; its exact cause remains
unresolved. Paper presence is not a cause because paper does not affect the
Hall-effect magnet detection.

Those commands are available only when `Enabled`, `EnableHardwareAuthority`,
and `EnableCommissioningActions` are all explicitly true. They are blocked
before transmission unless the observed non-probe `Pn:` set exactly matches
`ExpectedAssertedInputPinFlags`. The setting defaults empty and remains
fail-closed. Set it to `ZA` only for the bench-verified RP23U5XBB baseline;
letters must be uppercase, unique, non-probe, and `P` must be omitted. Order
is normalized to the controller axis order. Both an added flag and a missing
expected flag block. Probe `P` is dynamic because the toolhead asserts
GP27/`PRB` for both `CONTACT_READY` and `CLEAR_READY`; both commissioning
macros begin with M5 and `P116` additionally requires exact `P115` clear
completion. With the baseline set to `ZA`, raw `Pn:ZAP` matches; an unexpected
`B` or missing `Z` still blocks. Evidence is held in memory until stop/reset,
alarm or transport fault, disconnect, or service restart. Starting a normal
job drops only the optional parked claim. Accepted normal completion with a
registration-preserving converter command stream restores pen-clear and parked
facts while retaining the previously established home and P100 registration,
so Y → C → M → K does not repeat P113. A completion whose stream contains a
home/work-coordinate mutation clears the retained evidence and requires fresh
commissioning.

The safety source is configured by:

```text
Sender__Safety__ActiveProfileId=<required selected machine profile>
```

Missing required evidence, a profile mismatch, plan bytes that fail their
stored SHA-256 check, a stale/non-Idle controller observation, or an
asserted-input set that differs from the configured exact baseline block
Preflight; elapsed wall time alone does not invalidate controller-bound
evidence. The real transport supplies verified job-completion evidence to the
supervisor after M2, P115-after-M5 clear, fresh Idle, and measured G53 park.

An unreachable controller no longer aborts service startup: `/healthz` remains
available and `ControllerProbeMonitor` retries at `ReconnectDelayMs`. If an
established poll fails, Sender invalidates evidence, cancels the active stream,
detaches and disposes the dead client, and opens a fresh session on a later
retry without auto-resuming the job. Character-counting flow control remains
open.

## Local run

The API token must be at least 32 characters. The service binds loopback on
port `8767` by default and refuses to start with a non-loopback URL.

```powershell
$env:CONVERTER_V2_SENDER_TOKEN = "replace-with-a-long-random-dev-token"
$env:Sender__Urls = "http://127.0.0.1:8767"
$env:Sender__StateDirectory = "$env:LOCALAPPDATA\ConverterV2\sender"
& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" run `
  --project .\src\ConverterV2.Sender.Service\ConverterV2.Sender.Service.csproj `
  --configuration Debug
```

The bearer token is required on every `/api` route. `/healthz` is available for
local readiness checks and reports both mock job authority and the separate
read-only controller-probe state.

The local HMI server on `127.0.0.1:8766` proxies the authenticated SSE stream
and fixed G-code preview route. Systemd passes the sender environment file as a
credential, so the proxy can add the bearer header upstream while browser
JavaScript never receives the token.
The HMI proxy may additionally expose fixed job-runtime routes only when
started with `--allow-runtime-controls`; the flag defaults off because the same
HMI origin is reachable through Tailscale Serve.

## Controller session routes

All routes require the sender bearer token unless noted otherwise:

| Route | Behavior |
|---|---|
| `GET /healthz` | Unauthenticated mode, authority, capabilities, runtime state, probe, lease |
| `GET /api/v1/status` | Same status with active job identity |
| `GET /api/v1/controller/settings` | Read-only `ControllerConfigurationSnapshot` |
| `GET /api/v1/controller/runtime` | Current feed percentage and action capabilities |
| `POST /api/v1/controller/runtime/feed-override` | Job-scoped target percent `10..200`, no owner lease |
| `POST /api/v1/controller/runtime/hold` | Job-scoped active-job hold, no owner lease |
| `POST /api/v1/controller/runtime/pause-after-stroke` | Hold at the next acknowledged M5/P115 pen-clear boundary, no owner lease |
| `POST /api/v1/controller/runtime/resume` | Job-scoped active-job resume, no owner lease |
| `POST /api/v1/controller/runtime/stop` | Job-scoped active-job stop, no owner lease |
| `POST /api/v1/controller/home-register` | Real transport only; owner lease plus `X-Commissioning-Confirm: RUN_HOME_AND_REGISTER`; sends `G65 P113` |
| `POST /api/v1/controller/pen-up-park` | Real transport only; owner lease plus `X-Commissioning-Confirm: RUN_PEN_UP_AND_PARK`; sends `G65 P116` |

There is intentionally no `POST /api/v1/controller/settings` route in this
milestone. Source-default and mock configurations report
`hasHardwareAuthority=false`; real runtime and commissioning routes require
their separate explicit flags and the deployed evidence gates.

## Read-only grblHAL probe

The probe is disabled by default. Enabling it does not increase
`hasHardwareAuthority` and does not replace `MockControllerTransport`.

```text
Sender__ControllerProbe__Enabled=true
Sender__ControllerProbe__Host=10.10.10.2
Sender__ControllerProbe__Port=23
Sender__ControllerProbe__PollIntervalMs=500
Sender__ControllerProbe__ConnectTimeoutMs=2000
Sender__ControllerProbe__BannerTimeoutMs=1000
Sender__ControllerProbe__StatusTimeoutMs=1000
Sender__ControllerProbe__StaleAfterMs=2000
Sender__ControllerProbe__ReconnectDelayMs=3000
```

The probe sends the grblHAL real-time status query `?` and parses `<Idle...>`,
`<Run...>`, `<Hold...>`, `<Alarm...>`, machine position, freshness, reconnect
state, and the controller banner. The service exposes the latest observation at
authenticated `GET /api/v1/controller`.

Leave it disabled until the plotter Ethernet path and switch are present. The
service survives failed/absent controller connections and keeps retrying when
the probe is enabled.

## Persistent jobs

The default Linux storage root is `/var/lib/converter-v2/sender`. Each job uses
a versioned directory:

```text
jobs/<job-id>/program.gcode
jobs/<job-id>/job.json
quarantine/<invalid-job>
```

The G-code is immutable, the manifest contains the hash/profile/state, and the
idempotency key is stored only as a SHA-256 hash. New jobs are staged and renamed
atomically. Manifest updates are flushed and atomically replaced.

Defaults:

```text
Sender__MaxJobBytes=8388608
Sender__MaxPersistedJobs=64
Sender__MaxPersistedStorageBytes=268435456
```

Startup quarantines invalid directories, removes abandoned staging directories,
loads valid jobs, and marks any `Starting`, `Running`, or `Held` job
`Interrupted`. There is no auto-resume.

## Owner lease and safety gate

Claim the single mutation lease:

```text
POST /api/v1/owner/claim
{"ownerId":"windows-converter"}
```

The response contains a random lease token and its owner/expiry snapshot.
Mutating job requests use:

```text
X-Owner-Lease: <lease-token>
```

Renew at `/api/v1/owner/renew` and release at `/api/v1/owner/release`. The
default TTL is 60 seconds. A restart or expiry clears ownership; no lease is
persisted.

Job lifecycle now requires:

1. Upload with a valid owner lease.
2. `POST /jobs/{id}/validate` verifies the immutable program hash and records
   `Validated`.
3. `POST /jobs/{id}/preflight` evaluates a fail-closed safety snapshot and
   changes the job to `Ready` only when controller, plan, profile, home,
   registration, and pen-clear evidence all match.
4. Start rechecks the same safety evidence immediately before `Starting`.

An `Interrupted` job cannot start. `POST /jobs/{id}/recover` requires header
`X-Recovery-Confirm: REVIEWED_SAFE`; it changes the job to `Stopped` only after a
current safe-state check passes. The caller must then validate/preflight it
again.

## Pi4 OTA deployment

The reviewed Windows-to-Pi4 path publishes a self-contained ARM64 release,
uploads it over interactive SSH, verifies its checksum, switches a versioned
release symlink atomically, and rolls back if restart or health verification
fails:

```powershell
.\v2\tools\deploy-rpi4-sender.ps1 `
  -RemoteHost rpi4-hmi.local `
  -User rpi
```

The Pi4 service runs from
`/opt/converter-v2/sender-releases/<release-id>` through
`/opt/converter-v2/sender`, listens only on `127.0.0.1:8767`, and uses the
explicit real-transport configuration on the isolated machine network. The
installer does not grant `dialout` access. See
[`../../deploy/rpi4/README.md`](../../deploy/rpi4/README.md) for the exact
release, rollback, and verification boundary.

## API

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/healthz` | Read service mode, hardware-authority flag, and probe state |
| `GET` | `/api/v1/status` | Read sender status plus the current probe snapshot |
| `GET` | `/api/v1/controller` | Read the latest read-only grblHAL observation |
| `GET` | `/api/v1/diagnostics` | Read status, storage, runtime, config, probe, and jobs |
| `GET` | `/api/v1/storage` | Read capacity, bytes, quota, quarantine, and free space |
| `GET` | `/api/v1/storage/integrity` | Read-only manifest/program identity inspection |
| `GET` | `/api/v1/support-bundle` | Download redacted diagnostic ZIP |
| `GET` | `/api/v1/monitor` | Read active/latest job monitor snapshot |
| `GET` | `/api/v1/work-queue` | Read FIFO CMYK package queue and last-10 past prints |
| `POST` | `/api/v1/work-queue/packages` | Atomically enqueue four programs in Y→C→M→K order |
| `POST` | `/api/v1/work-queue/packages/{id}/print` | Start and continue the FIFO-head package with fresh preflight/start safety per channel |
| `POST` | `/api/v1/work-queue/packages/{id}/reprint` | Clone a completed history package as four fresh jobs and start it through guarded FIFO printing |
| `GET` | `/api/v1/events` | Authenticated SSE `sender-state` snapshots |
| `GET` | `/api/v1/owner` | Read the active lease owner/expiry without its token |
| `POST` | `/api/v1/owner/claim` | Claim the single short-lived mutation lease |
| `POST` | `/api/v1/owner/renew` | Renew using `X-Owner-Lease` |
| `POST` | `/api/v1/owner/release` | Release using `X-Owner-Lease` |
| `GET` | `/api/v1/jobs` | List persisted jobs |
| `GET` | `/api/v1/jobs/{id}` | Read one job |
| `GET` | `/api/v1/jobs/{id}/execution-trace` | Read the finalized, hash-sealed controller telemetry trace for one job; 409 until finalized |
| `GET` | `/api/v1/jobs/{id}/preview.svg` | Render bounded X/Y preview from immutable G-code |
| `POST` | `/api/v1/jobs` | Upload raw G-code with metadata headers |
| `POST` | `/api/v1/jobs/{id}/validate` | Verify the stored job identity |
| `POST` | `/api/v1/jobs/{id}/preflight` | Evaluate current safe-state evidence |
| `POST` | `/api/v1/jobs/{id}/recover` | Review an Interrupted job as safely stopped |
| `POST` | `/api/v1/jobs/{id}/start` | Validate-gated start on the configured transport |
| `POST` | `/api/v1/jobs/{id}/pause` | Enter feed hold |
| `POST` | `/api/v1/jobs/{id}/resume` | Resume from feed hold |
| `POST` | `/api/v1/jobs/{id}/stop` | Stop and return controller to Idle |

Upload headers:

```text
Authorization: Bearer <token>
X-Owner-Lease: <lease-token>
X-Job-Name: sample.gcode
X-Profile-Id: profile-sha-or-id
Idempotency-Key: caller-generated-stable-key
Content-Type: text/plain
```

The service computes a lowercase SHA-256 of the uploaded G-code, rejects
payloads above 8 MiB by default, and stores immutable jobs on disk.
Idempotent uploads return the existing job across service restarts.

## Per-job controller execution trace

`JobExecutionTraceRecorder` follows the active job through the existing
supervisor/probe snapshots and opens no additional controller connection. It
records changed machine/work XYZAB positions, controller state/freshness,
controller-reported stream/tool/pause state, and acknowledged command
counters every 50 ms by default. These counters mean the controller accepted
a command into its planner; they are not proof that motion completed.

The artifact schema is `converter-v2-job-execution-trace-v1`:

- identity: job ID, immutable G-code SHA-256, profile ID and start/finish
  revisions;
- timing: start/finish UTC, recorder poll interval and controller-probe poll
  interval;
- bounded samples: sequence, host receipt/controller-status UTC, machine/work/
  work-offset XYZAB, controller/job/stream/tool/pause state, acknowledged
  command count/index and total count;
- explicit truncation/dropped count and fixed non-authority flags:
  controller-reported only, no physical angular truth, no independent
  measurement, no mesh update, no G-code change.

An unfinalized checkpoint is written immediately and periodically by default,
then atomically replaced on Completed/Stopped/Faulted/Interrupted with an
explicit terminal-state probe sample. A restart recovers unfinalized
checkpoints from job state. Defaults bound a trace to 100,000 samples and the
store to twice the persisted-job count and the configured job-storage budget.
Corrupt or hash-mismatched traces fail with 507 instead of being served.

`GET /api/v1/jobs/{id}/execution-trace` uses the existing bearer
authentication and returns `{ artifact, sha256 }`. It returns 404 for an
unknown job or missing trace, and 409 while recording is still unfinalized.
This raw telemetry is an input to offline alignment; it does not modify the
job, motion, safety gates or mesh.

CMYK package upload is one owner-leased JSON request containing `Y`, `C`, `M`,
and `K` program bodies plus optional `penChangeMode` (`Automatic` or `Manual`).
The supervisor canonicalizes the order, persists four
immutable jobs plus `work-queue.json`, and returns the queued package summary.
`/api/v1/monitor` and the SSE `sender-state` snapshot embed `workQueue` with the
FIFO packages and last-10 completed packages. Start order is enforced against
the FIFO head and channel order. The package print route validates/preflights/
starts the first incomplete channel and arms an in-process continuation only
after Running. Verified completion through `AcknowledgeJobCompletionAsync`
advances to the next channel only after a new safety snapshot passes; Stop,
Fault, safety rejection, or restart disarms continuation. Completed history
moves only through that core evidence hook; the mock transport supplies no
hardware authority or completion, so past-prints remains empty in mock usage.

In `Manual` mode, completion parks the channel and clears continuation instead
of advancing. The package enters `AwaitingPenChange`, and the next guarded
`/print` request confirms only the next Cyan, Magenta, or Black channel while
retaining registration. Automatic mode remains unchanged. Queue program
summaries include `estimatedDurationSeconds` and `lineCount` so UIs can show
whole-package motion remaining from live, planned, or measured completed-channel
timing; manual waits are excluded.

The owner-leased history reprint route never resets completed jobs or removes
the archived package. It verifies and reads the four stored programs, creates
fresh job identities, enqueues a new package with `reprintOfPackageId`, and
then runs the same Validate/Preflight/Start and per-channel continuation path.
The work queue must be empty, or already contain the same history item's
blocked reprint at its head, so failed retries reuse the existing copy rather
than duplicating jobs.

Optional upload header:

```text
X-Estimated-Duration-Seconds: 3600
```

The value is display metadata from 1 second through 7 days. Upload parses the
converter's existing `bed motion XY only` or `bed motion x_theta/y_theta`
header into `motionMode`. The HMI uses that field to choose center-only
`P111 + P100 Q3` or full `P113` (`P111 + P100 Q0`) registration. Q3 remains
locked in the current firmware source.

## Diagnostics and token rotation

Authenticated diagnostics expose status, runtime/config, storage capacity,
read-only per-job manifest/program integrity, and a redacted support ZIP.
Support bundles include `README.txt`, `diagnostics.json`, and `SHA256SUMS`;
they exclude the bearer/lease token and raw G-code.

Token rotation is not an API route. Run
[`rotate-rpi4-sender-token.ps1`](../../tools/rotate-rpi4-sender-token.ps1). The
root helper refuses non-Idle/active-job state, atomically rotates the root-only
environment file, restarts sender and HMI proxy, verifies both with the new
token, and restores the prior credential on failure.

## Linux publish

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
& $dotnet publish .\src\ConverterV2.Sender.Service\ConverterV2.Sender.Service.csproj `
  -c Release -r linux-arm64 --self-contained true `
  -o .\artifacts\sender-linux-arm64
```

The OTA script wraps this publish with a deterministic archive and remote
install. Deployment details are in
[`../../deploy/rpi4`](../../deploy/rpi4/README.md).
