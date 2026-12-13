---
id: RPSW-20261212-006
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - pi4
  - hmi
  - hmi-settings-service
  - hmi-kiosk
  - hmi-ota
tags:
  - pi4
  - hmi
  - ota
  - atomic-release
  - checksum
  - health-gate
  - rollback
  - systemd
  - settings-api
  - kiosk
related:
  - RPSW-20261212-001
  - RPSW-20261212-005
  - WSW-20261212-009
  - WSW-20261212-010
  - ADR-030
---

# Add checksummed, health-gated HMI OTA deployment

## Summary

Added a repeatable Windows-to-Pi OTA path for the HMI, sender proxy, root
settings/power API, systemd units, Chromium kiosk unit, and Labwc autostart.

The first deployment migrates `/home/rpi/xytheta-hmi` from a mutable directory
to a symlink targeting one versioned release while preserving the previous
files for automatic rollback.

## Reason

The previous HMI and settings deployments copied files directly into the live
directory and relied on timestamped backups plus manual rollback steps. A
partially copied multi-component update or missed service restart could leave
the UI and API inconsistent.

Task 8 requires the deployment to be checksummed, versioned, health-gated, and
automatically recoverable without risking SSH, Wi-Fi, or the sender.

## Implementation

- Added `hmi/tools/deploy-rpi4-hmi.ps1`.
- Added `hmi/deploy/install-hmi-release.sh`.
- Bundle includes only the explicit HMI/static/settings/unit/autostart
  allowlist.
- Added `BUILD_ID` and per-file `SHA256SUMS`.
- Remote installer verifies archive and extracted file hashes.
- Release roots are `/home/rpi/xytheta-hmi-releases/<release-id>`.
- Active path is atomically switched through a symlink.
- Existing HMI directory is moved to `legacy-<release-id>` during first OTA.
- Current units, root settings file, kiosk unit, and autostart are backed up
  under `/var/backups/converter-v2/hmi/<release-id>/`.
- Health gate covers settings JSON, HMI HTTP, sender proxy SSE, source denial,
  system services, kiosk, Wi-Fi, SSH, Tailscale, and sender.
- Failure restores the previous symlink or directory and unit files.
- Successful activation keeps active and immediate rollback HMI releases.

## Verification

- Installer shell syntax and PowerShell parser checks pass.
- Local dry run produced a `108,621`-byte archive with the intended 15-file
  bundle and checksum manifest.
- Live deployment and rollback health evidence are recorded after activation.

## Struggles and rejected approaches

- Directly copying files into a live directory was rejected because partial
  multi-component activation is not atomic.
- Replacing `/home/rpi/xytheta-hmi` without preserving the original directory
  was rejected because the first OTA needs a rollback target.
- Including NetworkManager, SSH, Tailscale, sender binaries, or controller
  configuration was rejected because those are outside HMI ownership.
- Updating only static files and leaving the root settings service/units
  untouched was rejected because the deployment bundle is one coherent
  version.

## Risks and follow-up

- Root SSH is required for the settings service and system unit installation.
- The first migration briefly stops HMI/settings/kiosk services, but leaves SSH
  and Wi-Fi untouched.
- A health failure triggers automatic rollback; if rollback itself fails, the
  installer exits nonzero with unit logs for manual recovery.
- Tailscale Serve and camera firmware remain separate.

## Files

- `hmi/tools/deploy-rpi4-hmi.ps1`: local bundle/publish command.
- `hmi/deploy/install-hmi-release.sh`: atomic activation, health, rollback.
- `hmi/deploy/OTA.md`: operator procedure.
- `docs/decisions/ADR-030-atomic-hmi-ota.md`: architecture decision.
- `hmi/README.md`, `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: current state and evidence.
