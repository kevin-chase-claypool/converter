---
id: WSW-20261212-003
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - pi4
  - sender
  - ota
  - systemd
tags:
  - converter-v2
  - pi4
  - sender
  - ota
  - deployment
  - linux-arm64
  - self-contained
  - systemd
  - atomic-release
  - rollback
  - checksum
  - least-privilege
  - loopback
related:
  - WSW-20261212-002
  - ADR-022
  - SENDER_SUPERVISOR_API
---

# Deploy the mock Pi sender by atomic OTA

## Summary

Added a repeatable Windows-to-Pi4 OTA path for the staged sender service and
deployed release `6b9cbfaa-20261212220048`. The mock service is active and
enabled under systemd, remains bound only to Pi loopback, and has no
hardware-authority or serial-device access.

## Reason

The sender had only local publish and manual systemd templates. Updating the
SSH-only Pi required a reviewable path that could preserve the existing HMI,
avoid partial release activation, prove that the uploaded artifact matched the
Windows build, and recover automatically from a bad service start.

The mock stage also must not accumulate future hardware privileges. The first
installer granted `dialout` even though this release cannot open a controller,
so the deployment was tightened before final verification.

## Implementation

- Added `v2/tools/deploy-rpi4-sender.ps1`. It requires an explicit
  `-AllowDirty` override, publishes a self-contained `linux-arm64` service,
  bundles the systemd unit, computes the archive SHA-256, and uses interactive
  SCP/SSH authentication without embedding credentials.
- Added `v2/deploy/rpi4/install-sender-release.sh`. It validates the release ID
  and checksum, extracts into a staging directory, verifies the apphost and
  unit, applies `0755` to the native launcher, and moves the complete directory
  into the versioned release root.
- Added atomic symlink activation, service enable/restart, a 30-second health
  gate, prior-release rollback, first-install disable on failure, and temporary
  file cleanup.
- Runtime-specific publish adds a `linux-arm64` section to package-lock files.
  The OTA client snapshots and restores the exact repository lock bytes around
  publish so the normal cross-platform locked restore remains authoritative.
- Token creation is root-only and initial-only. The existing
  `/etc/converter-v2/sender.env` is preserved with mode `0600` across updates.
- The mock-only installer now removes any `dialout` membership from the
  dedicated `converter` account. Serial access must be reintroduced only with a
  separately reviewed transport and safety gate.
- The systemd unit uses `PrivateDevices=true` in addition to
  `NoNewPrivileges=true`, `ProtectSystem=strict`, and `ProtectHome=true`.
- Documented the current Pi state, exact touched paths, rollback behavior,
  operator commands, and hardware-transport acceptance boundary.

## Verification

- PowerShell parser and `bash -n` checks passed for both deployment scripts.
- Locked restore, Release build with zero warnings/errors, `27/27` tests,
  selected/transitive NuGet vulnerability and deprecation scans, and the
  622-note documentation index check passed.
- A dry-run self-contained publish completed and left all lock files unchanged.
- A first OTA attempt produced a non-executable apphost because the Windows
  archive did not preserve its mode. Service verification rejected the release
  and no usable new release was activated.
- Locked restore caught a separate publish side effect: the initial OTA client
  left runtime-specific entries in three package-lock files. The client was
  corrected to snapshot and restore their exact bytes; a dry-run publish then
  left the worktree unchanged.
- The corrected installer deployed release `6b9cbfaa-20261212220048`.
  The service is active and enabled.
- `GET /healthz` returned
  `{"serviceMode":"mock","hasHardwareAuthority":false,"controllerState":"Idle",...}`.
- `ss` reported only `127.0.0.1:8767`.
- `/etc/converter-v2/sender.env` is `0600 root:root`;
  `/var/lib/converter-v2/sender` is `0750 converter:converter`.
- Both `id -nG converter` and the running service process report only the
  `converter` group, with no `dialout` membership.
- `systemctl show` reports `PrivateDevices=yes` and `NoNewPrivileges=yes`.
- `xytheta-hmi-web.service` remained active throughout deployment.
- The active symlink resolves to
  `/opt/converter-v2/sender-releases/6b9cbfaa-20261212220048`.

## Struggles and rejected approaches

- Copying a Windows-created tar directly to a fixed release directory was
  rejected after its permissions proved non-portable. The installer now stages,
  verifies, fixes the apphost mode, and only then activates a complete release.
- Replacing the service in place was rejected because a failed publish or start
  would leave no known-good release behind.
- Storing the SSH password or bearer token in script parameters, logs, or the
  repository was rejected. SSH authentication remains interactive and the
  generated API token remains root-only on the Pi.
- Keeping the staging service in `dialout` was rejected as unnecessary
  privilege while the transport is mock-only.

## Risks and follow-up

- Jobs are still in memory and disappear on restart.
- The API still has no controller transport, status parser, acknowledged
  safe-state, P100 registration, pen-clear, completion, park, or recovery path.
- The Windows Device stage and HMI are not connected to this API.
- Old release directories are intentionally retained for rollback and will
  eventually need an operator-reviewed retention policy.
- SSH host-key trust remains managed by the operator's normal `known_hosts`;
  verify the Pi fingerprint before the first deployment.
- Token rotation is not automated. Rotate the root-only environment file and
  restart the sender as a deliberate maintenance action.

## Files

- `v2/tools/deploy-rpi4-sender.ps1`: repeatable Windows OTA client.
- `v2/deploy/rpi4/install-sender-release.sh`: checksum, staging, activation,
  health, and rollback installer.
- `v2/deploy/rpi4/README.md`: current Pi deployment and safety boundary.
- `v2/src/ConverterV2.Sender.Service/README.md`: service-local OTA command.
- `v2/README.md`, `software/README.md`: current Converter V2 deployment state.
- `docs/integration/INTERFACES.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`: runtime/deployment contract.
- `docs/project/ROADMAP.md`, `docs/project/ENGINEERING_LOG.md`: progress and
  chronological evidence.
