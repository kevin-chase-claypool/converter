---
id: RPSW-20261212-007
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - sender-core
  - sender-service
  - sender-client
  - sender-storage
  - pi4-credentials
tags:
  - diagnostics
  - integrity-inspection
  - job-store
  - support-bundle
  - redaction
  - token-rotation
  - credentials
  - rollback
  - windows-client
related:
  - WSW-20261212-010
  - RPSW-20261212-006
  - ADR-025
  - ADR-026
  - ADR-031
---

# Add sender diagnostics, job integrity inspection, support bundles, and token rotation

## Summary

Added authenticated read-only diagnostics and support export for the Pi sender,
plus a rollback-safe root token-rotation workflow.

The Windows Device stage can refresh diagnostics, inspect every persisted
job's manifest/program identity, and save a redacted support bundle. Token
rotation remains outside the HTTP API and is refused unless the sender is Idle
with no active job.

## Reason

The sender had operational status but no bounded way to inspect storage
capacity, corrupt manifests/programs, release metadata, or service state as one
support artifact. Credential rotation also required manually editing the
root-only environment file and coordinating sender/HMI restarts without a
health gate.

## Implementation

- Added `SenderStorageDiagnostics`, storage integrity records, runtime/config
  records, and `SenderDiagnosticsSnapshot`.
- Extended `IJobStore` with read-only diagnostics and integrity inspection.
- Added per-file manifest/program size/hash checks without quarantine,
  deletion, or lifecycle mutation.
- Added authenticated:
  - `/api/v1/diagnostics`;
  - `/api/v1/storage`;
  - `/api/v1/storage/integrity`;
  - `/api/v1/support-bundle`.
- Added redacted ZIP export containing README, pretty JSON diagnostics, and
  per-entry SHA-256 manifest.
- Extended the Windows sender client and Device UI with diagnostics, job-store
  inspection, and support-bundle download.
- Added Pi token-rotation helper and Windows wrapper.
- Rotation refuses non-Idle/active-job state, backs up the old env file,
  preserves non-token settings, atomically rotates a new 256-bit token,
  restarts sender/HMI, verifies API/SSE/host services, and rolls back on failure.
- The Windows wrapper updates the current user environment without printing the
  token and requires a Converter V2 restart.
- Runtime diagnostics use sender-service construction time and
  `Environment.ProcessId`; a `Process.StartTime` lookup caused a slow first-call
  path on the protected Pi service and was removed.

## Verification

- Debug build passed with zero warnings/errors.
- Release build passed with zero warnings/errors.
- xUnit v3/MTP passed `72/72`.
- Tests cover:
  - storage counts/quota/quarantine;
  - valid and corrupted job identity;
  - no inspection-side quarantine or data mutation;
  - support ZIP entries and checksums;
  - exclusion of G-code and token sentinels;
  - real sender-process diagnostics/storage/integrity/bundle routes;
  - client diagnostics and bundle download.
- Token-rotation shell and PowerShell syntax checks pass.
- Release WPF self-test started the application, compiled its shaders, rendered
  five paths and 169 vertices to a complete framebuffer, and reported OpenGL
  `NoError`.
- Sender OTA from commit `4209fb12` deployed
  `4209fb12-20261213023344` as active and retained
  `5e167de9-20261213023155` as rollback. The archive SHA-256 matched
  `0aff0e9ad8ed8a674ef54eb74dbe92de54334290a4140fc85d54d89235fc6105`,
  exactly two release directories remained, and the service stayed
  mock/no-authority.
- Live authenticated diagnostics returned HTTP `200` for diagnostics, storage,
  integrity, and support bundle. Unauthenticated diagnostics returned `401`.
  Integrity reported zero jobs, `allValid=true`, and no quarantine entries.
- The 1,605-byte support bundle contained only `README.txt`,
  `diagnostics.json`, and `SHA256SUMS` and contained no token material.
- Live root token rotation completed. The prior token returned `401`, the new
  token returned `200`, the Windows user environment was updated without
  printing the token, and sender, HMI, kiosk, SSH, NetworkManager, Tailscale,
  and HMI SSE health checks passed.
- Rotation backup:
  `/var/backups/converter-v2/sender/token-rotations/20261213023454/sender.env`,
  mode `0600 root:root`.

## Struggles and rejected approaches

- Returning raw G-code in support bundles was rejected because support files
  should not contain executable artwork or user machine programs.
- Automatic quarantine during integrity inspection was rejected because
  inspection must remain read-only and race-free with active state.
- A remotely callable token-rotation API was rejected because it would create a
  credential-mutation route with a large client/recovery failure surface.
- Printing or logging the new token was rejected. The Windows helper captures
  it over SSH into the user environment while normal output contains no secret.
- Rotating during active/non-Idle sender state was rejected.
- Querying `Process.StartTime` for runtime diagnostics was rejected after the
  first live call stalled on the Pi. Storage, integrity, and bundle routes were
  individually healthy; replacing the process-start lookup made subsequent
  diagnostics calls fast and deterministic.
- The first live rotation exposed root-only temporary-file cleanup without
  `sudo`. The file was removed manually, and the Windows wrapper now uses root
  cleanup for both the uploaded helper and any token export.

## Risks and follow-up

- Other Windows users/processes need their saved token updated after rotation.
- Converter V2 must be restarted after the Windows helper changes the user
  environment because already-running processes retain the prior environment.
- Support bundle does not include system journal logs; a separate Pi log bundle
  remains future work.
- Integrity inspection reads all programs and can take time near the 256 MiB
  storage quota.
- Diagnostics expose authenticated paths/profile identities but no G-code.

## Files

- `v2/src/ConverterV2.Sender.Core/SenderDiagnostics.cs`,
  `IJobStore.cs`, `FileSystemJobStore.cs`, `InMemoryJobStore.cs`: read models
  and integrity checks.
- `v2/src/ConverterV2.Sender.Service/SenderDiagnosticsService.cs`,
  `Program.cs`: routes and ZIP builder.
- `v2/src/ConverterV2.Sender.Client/**`: typed diagnostics/bundle methods.
- `v2/src/ConverterV2.Host/**`: diagnostics controls and save-bundle workflow.
- `v2/deploy/rpi4/rotate-sender-token.sh`,
  `v2/tools/rotate-rpi4-sender-token.ps1`: root rotation and Windows helper.
- `v2/deploy/rpi4/README.md`, `hmi/README.md`: current deployed release and
  verified operational state.
- `docs/integration/SENDER_DIAGNOSTICS.md`: current contract, runbook, and live
  route/rotation evidence.
- `docs/project/ROADMAP.md` and `docs/project/ENGINEERING_LOG.md`: Task 9 status
  and milestone evidence.
- `docs/decisions/ADR-031-sender-diagnostics-and-token-rotation.md`: lasting
  boundary decision.
