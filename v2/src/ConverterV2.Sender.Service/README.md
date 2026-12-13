# Converter V2 Pi Sender Service

This is the first staged Pi-local sender service. It provides an executable
HTTP contract and job lifecycle using a mock controller transport.

**Safety boundary:** this build has `hardwareAuthority=false`. It has an
optional, disabled-by-default, read-only grblHAL Telnet probe. When enabled, the
probe can connect to `10.10.10.2:23`, capture the banner, send only `?`, and
parse fresh status/alarm information. It has no G-code, macro, jog, or motion
command channel.

Do not treat a connected probe as permission to print. Job start/stop and HMI
transport controls remain mock-only until the separate sender/safety gates pass.

Jobs are now persisted atomically on disk. A restart reloads uploaded jobs and
idempotency keys. Any job persisted in `Starting`, `Running`, or `Held` becomes
`Interrupted`; it is never made active or resumed automatically.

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

The Pi4 service currently runs from
`/opt/converter-v2/sender-releases/<release-id>` through
`/opt/converter-v2/sender`, listens only on `127.0.0.1:8767`, and reports mock
mode with no hardware authority. The installer does not grant `dialout` access
in this stage. See [`../../deploy/rpi4/README.md`](../../deploy/rpi4/README.md)
for the exact deployment, rollback, and verification boundary.

## API

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/healthz` | Read mock mode, hardware-authority flag, and read-only probe state |
| `GET` | `/api/v1/status` | Read sender status plus the current probe snapshot |
| `GET` | `/api/v1/controller` | Read the latest read-only grblHAL observation |
| `GET` | `/api/v1/jobs` | List in-memory jobs |
| `GET` | `/api/v1/jobs/{id}` | Read one job |
| `POST` | `/api/v1/jobs` | Upload raw G-code with metadata headers |
| `POST` | `/api/v1/jobs/{id}/start` | Start the mock job |
| `POST` | `/api/v1/jobs/{id}/pause` | Enter mock hold |
| `POST` | `/api/v1/jobs/{id}/resume` | Resume mock hold |
| `POST` | `/api/v1/jobs/{id}/stop` | Stop and return controller to Idle |

Upload headers:

```text
Authorization: Bearer <token>
X-Job-Name: sample.gcode
X-Profile-Id: profile-sha-or-id
Idempotency-Key: caller-generated-stable-key
Content-Type: text/plain
```

The service computes a lowercase SHA-256 of the uploaded G-code, rejects
payloads above 8 MiB by default, and stores immutable jobs on disk.
Idempotent uploads return the existing job across service restarts.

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
