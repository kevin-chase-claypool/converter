# Converter V2 Pi Sender Service

This is the first staged Pi-local sender service. It provides an executable
HTTP contract and job lifecycle using a mock controller transport.

**Safety boundary:** this build has `hardwareAuthority=false`. It does not open
serial, Telnet, WebSocket, or RP23CNC connections and cannot move hardware.
Do not install it as the production sender or enable the HMI transport controls
until the real transport and safety tests pass.

## Local run

The API token must be at least 32 characters. The service binds loopback on
port `8767` by default and refuses to start with a non-loopback URL.

```powershell
$env:CONVERTER_V2_SENDER_TOKEN = "replace-with-a-long-random-dev-token"
$env:Sender__Urls = "http://127.0.0.1:8767"
& "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe" run `
  --project .\src\ConverterV2.Sender.Service\ConverterV2.Sender.Service.csproj `
  --configuration Debug
```

The bearer token is required on every `/api` route. `/healthz` is available for
local readiness checks and reports the mock mode.

## API

| Method | Route | Purpose |
|---|---|---|
| `GET` | `/healthz` | Read mock mode, controller state, and hardware-authority flag |
| `GET` | `/api/v1/status` | Read current sender/controller status |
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
payloads above 8 MiB by default, and stores jobs in memory in this stage.
Idempotent uploads return the existing job.

## Linux publish

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
& $dotnet publish .\src\ConverterV2.Sender.Service\ConverterV2.Sender.Service.csproj `
  -c Release -r linux-arm64 --self-contained false `
  -o .\artifacts\sender-linux-arm64
```

Deployment templates are in [`../../deploy/rpi4`](../../deploy/rpi4/README.md).
