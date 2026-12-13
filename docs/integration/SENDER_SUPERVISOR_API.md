# Converter V2 Sender Supervisor API

## Status

This is the staged loopback contract for the future single Pi-local sender and
motion supervisor. The current implementation uses
`ConverterV2.Sender.Core.MockControllerTransport` and always reports:

```json
{
  "serviceMode": "mock",
  "hasHardwareAuthority": false
}
```

It has an optional, disabled-by-default, read-only grblHAL Telnet probe. The
probe can connect to RP23CNC, capture the banner, send only `?`, and parse
status/alarm information. It cannot stream G-code, issue macros/jogs, or unlock
HMI controls.
The mock service was deployed to the Pi4 under
`converter-v2-sender.service` on 2026-12-12. It is enabled, listens only on the
Pi loopback interface, and remained mock/no-authority after the OTA restart.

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
| Controller | Mock transport only |
| Hardware authority | `false` |
| Read-only probe | disabled by default; optional Telnet `10.10.10.2:23` |
| Serial access | none; `converter` is not in `dialout` and `PrivateDevices=true` |
| Deployment | versioned OTA release behind an atomic symlink |
| Startup recovery | reload jobs; mark Starting/Running/Held as Interrupted |
| Mutation ownership | one short-lived owner lease; 60 s default |
| Production safety gate | fail-closed until real safe-state authority exists |

The Pi settings API remains on `127.0.0.1:8765`; the HMI remains on
`127.0.0.1:8766`. The sender service is a separate process.
The service refuses to start if `Sender:Urls` resolves to a non-loopback host.
The Windows OTA command, checksum, rollback, and verification boundary are in
[`../../v2/deploy/rpi4/README.md`](../../v2/deploy/rpi4/README.md).

## Routes

### GET `/healthz`

Unauthenticated local readiness check. It reports mock job/controller state,
hardware-authority status, and the separate `controllerProbe` observation.

### GET `/api/v1/status`

```json
{
  "serviceMode": "mock",
  "hasHardwareAuthority": false,
  "controllerState": "Idle",
  "activeJobId": null,
  "updatedAt": "2026-12-12T...",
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
The same idempotency key returns the existing job rather than creating a second
job, including after restart because the service stores a hash of the key.
Payloads over the configured limit return `413`.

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
- no provider-supplied blocking reason.

A failure returns `409` with a `reasons` array and leaves the job `Validated`.
The current production provider is deliberately unsafe/unavailable, so this
stage cannot make a real job Ready.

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
```

Program bytes are immutable. Manifests use schema version 2 and record profile,
hash, size, line count, lifecycle state, revision, timestamps, and hashed
idempotency key. Version-1 manifests remain readable.
New job directories and manifest updates activate through same-filesystem
rename. Startup removes abandoned staging directories; malformed, mismatched, or
hash-invalid job directories are moved to quarantine.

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
3. Replace the fail-closed production safety source with authoritative
   controller/home/registration/pen-clear/profile evidence.
4. Add controller status/event freshness and authoritative Idle/Alarm state.
5. Add authenticated upload/start/pause/resume/stop with idempotency keys.
6. Distinguish sender-drained completion from confirmed controller completion.
7. Require pen-clear/retract/park acknowledgements and the P100 frame.
8. Test with the grblHAL simulator and mock transport before real hardware.
9. Keep the service loopback-only behind authenticated Tailscale Serve or an
   equivalent proxy for Windows access.

The API must never expose raw shell commands, arbitrary macros, direct G-code
socket access, or a path that bypasses this single authority.

Tailscale is now installed on the Pi as `rpi4-hmi`, but no Serve route exists
and ShieldsUp is enabled. The sender remains loopback-only.

## Integration test fixture

`ConverterV2.TestSupport.FakeGrblHalController` provides a loopback-only fake
controller for broader sender tests. It supports a configurable banner, cyclic
status responses, `ok` responses to command lines, request history, delays,
custom alarm/error/malformed responses, and forced disconnects.

The fixture is test-only. It is not included in the published Pi service and
cannot contact the real controller.
