# ADR-031: Keep diagnostics read-only and token rotation outside the API

- Status: accepted
- Date: 2026-12-12

## Context

The sender now has persistent jobs, an owner lease, safety gates, OTA releases,
and a Windows/Mobile monitor surface. Operators need enough state to diagnose
storage, identity, service, and credential problems without exposing G-code,
tokens, or a remote mutation path.

The bearer token is root-owned in
`/etc/converter-v2/sender.env` and loaded by both the sender service and the HMI
proxy. An in-band API token-rotation route would create a high-value endpoint
and could leave clients with mismatched credentials.

## Decision

### Diagnostics

Expose authenticated, loopback-only read endpoints:

```text
GET /api/v1/diagnostics
GET /api/v1/storage
GET /api/v1/storage/integrity
GET /api/v1/support-bundle
```

Diagnostics may include:

- service/controller/probe status;
- active/latest job summaries;
- build/runtime/process metadata;
- non-secret sender configuration;
- storage capacity, file-system availability, and quarantine counts;
- read-only per-job manifest/program integrity results.

Diagnostics never include:

- bearer or lease tokens;
- raw uploaded G-code;
- controller commands or arbitrary files;
- motion, macro, or shell access.

Storage integrity inspection does not quarantine, repair, delete, or change a
job. It reports a read-only result.

### Support bundle

The authenticated ZIP contains:

```text
README.txt
diagnostics.json
SHA256SUMS
```

`diagnostics.json` includes job summaries and storage-integrity results, not
program contents. The Windows client limits the bundle to 5 MiB and saves it
through an explicit file picker.

### Token rotation

Token rotation is a root maintenance command, not an API route. The Windows
helper uploads a Pi-side rotation script, which:

1. authenticates with the current token;
2. refuses non-Idle or active-job state;
3. backs up the root-only environment file;
4. generates a new 256-bit token;
5. atomically replaces the token while preserving other environment settings;
6. restarts sender and HMI proxy;
7. verifies new-token API access, sender health, HMI SSE, kiosk, SSH,
   NetworkManager, and Tailscale;
8. rolls back the prior environment and services on failure.

The new token is never printed in logs or normal command output. By default the
Windows helper captures it over SSH, writes it to the current user's environment,
and asks the operator to restart Converter V2. `-SkipWindowsEnvironmentUpdate`
supports rotation from a different administration host.

## Consequences

- Diagnostics can be attached to support reports without sharing executable
  G-code or credentials.
- The Windows Device stage gains read-only diagnostics, integrity inspection,
  and support-bundle download controls.
- A rotation briefly restarts sender and HMI proxy but does not change Wi-Fi,
  SSH, Tailscale, network, controller, or job storage configuration.
- Existing authenticated clients using the old token stop working after a
  successful rotation until their token is updated.
- Rotation backups are root-only and retained in a bounded local history.

## Out of scope

- Remote journal/log aggregation.
- Automatic credential distribution to multiple clients.
- Job deletion or pruning from the diagnostics API.
- Controller/motion repair actions.
- Tailscale Serve.

## Verification

- Storage and integrity tests cover valid, missing, corrupt, and quarantined
  entries without mutation.
- Support-bundle tests verify required entries and absence of G-code/token
  sentinels.
- Process-level client tests cover all new authenticated routes.
- Token-rotation script tests cover syntax; live rotation verifies service
  health and rollback-capable environment replacement.

## Related

- [`SENDER_DIAGNOSTICS.md`](../integration/SENDER_DIAGNOSTICS.md)
- [`SENDER_SUPERVISOR_API.md`](../integration/SENDER_SUPERVISOR_API.md)
- [`RPSW-20261212-007`](../changes/rp23cnc-software/2026/2026-12-12-sender-diagnostics-token-rotation.md)
