# ADR-027: Monitor the sender through an authenticated SSE and local HMI proxy

- Status: accepted
- Date: 2026-12-12

## Context

The Pi sender exposes authenticated job and safety state on loopback port
`8767`. The touch HMI is a browser application on loopback port `8766`. A
browser cannot safely hold the sender bearer token, and a remote browser using
Tailscale Serve must use the same HMI origin instead of trying to reach the
laptop's `127.0.0.1`.

The HMI still needs low-latency, reconnecting, read-only job state so it can
open a print screen when a job starts. It must not gain a mutation path or infer
hardware authority from a responsive monitor.

## Decision

Expose one authenticated sender event stream:

```text
GET /api/v1/events
Authorization: Bearer <sender-token>
Content-Type: text/event-stream
```

Every event contains a full `SenderMonitorSnapshot` with:

- process-specific `streamId`;
- monotonically increasing `sequence`;
- event kind and timestamp;
- current sender/controller snapshot;
- active job, when one exists;
- most recently updated job for terminal-state display.

Each SSE `id` is `<streamId>:<sequence>`. A new connection is always sent the
current snapshot first, so reconnect restores the latest state even if the
sender process restarted and its sequence begins again.

The HMI server on `127.0.0.1:8766` proxies only these read-only paths:

```text
/api/sender/events
/api/sender/jobs/{id}/preview.svg
```

It reads the sender token from a systemd credential and adds the bearer header
upstream. The token is never sent to browser JavaScript, never included in a
response body, and never placed in a URL. The proxy rejects arbitrary sender
paths, source files, and non-loopback sender URLs.

The browser uses the same-origin event stream. It may auto-open the Run view
only when the active job enters `Starting`, `Running`, or `Held`; upload,
validation, or readiness alone do not change the operator's page. Transport and
registration controls remain disabled because this transport is read-only.

Sender jobs parse the existing converter header:

```text
(frame ..., bed motion XY only)
(frame ..., bed motion x_theta/y_theta)
```

The HMI maps those values to the existing registration authority:

- `XY only`: `G65 P111` then the existing center-only `G65 P100 Q3`;
- `Xθ/Yθ`: verified `G65 P113`, which performs `P111` and `P100 Q0`.

`P100 Q3` remains deliberately locked in the current firmware source. Selecting
the correct center-only sequence does not unlock it. No new `P1XX` macro or
parallel registration procedure is introduced.

## Consequences

- The browser and future Tailscale Serve route have one same-origin read model.
- Event reconnection restores a complete snapshot without requiring durable
  event history.
- Sender-token rotation requires restarting the HMI web service so systemd
  reloads the credential.
- Preview is generated from uploaded G-code X/Y moves; it is not the original
  SVG and does not include camera imagery.
- A toolpath preview, sequence number, or Job `Running` state does not grant
  hardware authority.
- The current mock transport does not report line progress or a calibrated
  duration. The UI shows those fields only when supplied.

## Out of scope

- Job upload or transport mutations from the HMI.
- Real grblHAL streaming or motion authority.
- Unlocking `P100 Q3`.
- Camera/MJPEG proxy and Tailscale Serve routes.
- HMI OTA deployment.

## Verification

- Sender core tests cover event snapshots, active versus latest job state,
  parsed motion mode, persisted timestamps/duration, and escaped path preview.
- HMI proxy tests verify token injection, token-free responses, fixed preview
  routing, source-file denial, loopback sender enforcement, and credential
  parsing.
- The HMI smoke suite verifies upload does not auto-navigate, Running/Held does,
  navigation is not repeatedly stolen for the same job, transport stays
  disabled, and XY-only/Xθ-Yθ registration plans differ.

## Related

- [`ADR-022`](ADR-022-pi-sender-service-staging.md)
- [`ADR-025`](ADR-025-atomic-persistent-sender-jobs.md)
- [`ADR-026`](ADR-026-single-owner-safety-gate.md)
- [`SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md)
- [`hmi/README.md`](../../hmi/README.md)
