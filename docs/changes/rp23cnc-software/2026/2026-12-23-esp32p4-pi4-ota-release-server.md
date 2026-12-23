---
id: RPSW-20261223-002
date: 2026-12-23
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - hmi
  - firmware/esp32p4_eth/pi/xytheta-esp32p4-ota.service
tags:
  - esp32-p4
  - raspberry-pi
  - ota
  - release-server
  - networkmanager
  - static-ip
  - signed-firmware
related:
  - RPSW-20261223-001
  - ADR-019
---

# Deploy the PI4-hosted ESP32-P4 OTA release server

## Summary

RPI4-HMI now owns wired address `10.10.10.1/24` and runs the enabled,
autostarting `xytheta-esp32p4-ota.service` on that address at port 8080. It
serves the signed ESP32-P4 version 0.1.1 binary and manifest read-only and
still reaches the RP23CNC at `10.10.10.2`. Wi-Fi and Tailscale remain the
management paths with the existing default route.

## Reason

The production ESP32 firmware fetches
`http://10.10.10.1:8080/xytheta-esp32p4/manifest.json`. The earlier signed OTA
smoke test used a temporary laptop server at `.100`; the actual PI4 needed the
fixed address, persistent release directory, enabled service, correct URL
layout, and boot persistence before the plotter network could distribute
updates.

## Implementation

- Backed up NetworkManager connection file
  `converter-machine-eth0.nmconnection` under
  `/var/backups/xytheta-esp32p4-ota-20261223/`.
- Changed the profile from manual `10.10.10.10/24` to manual
  `10.10.10.1/24`; gateway, DNS, and default route remain unset and IPv6
  remains disabled.
- Enabled `connection.autoconnect` and reactivated the profile.
- Installed the repository systemd unit and enabled it at boot.
- Installed the verified signed 0.1.1 binary and manifest under
  `/var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/`, publishing the binary before
  atomically replacing the manifest.
- Corrected `firmware/esp32p4_eth/README.md` installation destinations to use
  that required subdirectory.
- Recorded the deployed wired profile and OTA service in `hmi/README.md` and
  updated the interface, ADR status, roadmap, and ESP32 current-state
  verification text.

No firmware source, signing key, firmware binary, or manifest is stored in
Git as part of this deployment. The PI4 stores only signed release artifacts,
not the private signing key.

## Verification

- `converter-machine-eth0`: active `10.10.10.1/24`, autoconnect enabled.
- RP23CNC at `10.10.10.2`: 2/2 replies before reboot and 1/1 after reboot.
- Service: enabled and active after an explicit service restart and after a
  full PI4 reboot.
- Listener: only `10.10.10.1:8080`.
- Manifest GET: HTTP 200 with content identical to the published manifest.
- Binary GET: HTTP 200, 737,888 bytes, SHA-256
  `753b7f0b52ddeb0ce3693fc808326264512cd0fef3c4693c143194f8234deaf5`.
- Manifest SHA-256:
  `af79a72db0c35075c28ec5d20e842a8b5786d78cb4bbd103b815f3d9aaeca9d9`.
- Wi-Fi and Tailscale returned after the reboot; the existing wireless default
  route remained intact.

Detailed commands, timings, and the corrected 404/autoconnect faults are in
`docs/report/lab-notes/2026-12-23-esp32p4-pi4-ota-release-server.md`.

## Struggles and rejected approaches

- The initial release files were placed one directory too high, so the fixed
  `/xytheta-esp32p4/manifest.json` URL returned 404 even though the service was
  active. Moving the files under the matching subdirectory fixed both URLs;
  the installation documentation now uses the same path.
- The inherited profile had autoconnect disabled. Enabling it was necessary
  for unattended power-cycle recovery and was confirmed by a real reboot.
- The first post-reboot wait was shorter than Wi-Fi reassociation time. The
  host returned on subsequent observation and all service, wired-network, and
  RP23CNC checks passed; no Wi-Fi settings were changed.

## Risks and follow-up

- The ESP32 remained powered and networked through the laptop bench connection
  during this deployment. Moving it to the switch's PoE port and running the
  update check through the actual PI4 remains the next physical acceptance.
- The published version equals the running ESP32 version, so the first
  production-path check should report up-to-date. A later signed newer build
  must still prove an actual PI4-hosted slot switch.
- The private signing key remains on the workstation and requires a secure
  backup. Plain HTTP on the isolated LAN provides authenticated firmware but
  no confidentiality or DoS protection.

## Files

- `firmware/esp32p4_eth/README.md`: corrected release destination and recorded
  actual PI4 deployment status.
- `hmi/README.md`: current wired address and autostarting OTA server.
- `docs/integration/INTERFACES.md`: deployed address and server endpoint.
- `docs/decisions/ADR-019-esp32p4-signed-pi-ota.md`: updated deployment status.
- `camera-inspection/roadmap.md`: narrowed remaining production acceptance.
- `docs/report/lab-notes/2026-12-23-esp32p4-pi4-ota-release-server.md`:
  deployment evidence.
- `docs/report/lab-notes/2026-12-23-esp32p4-ethernet-ota-foundation.md` and its
  change note: link to the completed PI4 server deployment.
- `docs/report/lab-notes/README.md`, `docs/project/ENGINEERING_LOG.md`, and
  generated change indexes: evidence and discovery updates.
