---
id: RPSW-20261212-002
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: verified
components:
  - pi4-networkmanager
tags:
  - pi4
  - networkmanager
  - ethernet
  - ssh
  - wi-fi
  - least-privilege
  - rollback
related:
  - RPSW-20261212-001
---

# Remove the obsolete wired SSH profile

## Summary

Removed the unused `direct-ssh` Ethernet NetworkManager profile from RPI4-HMI.
SSH management remains on Wi-Fi at `192.168.7.188/22`.

A root-only backup of the deleted profile remains available for recovery.

## Reason

The `direct-ssh` profile assigned the Pi `10.10.10.2/24`, the same address as
RP23CNC. It was also unnecessary because SSH is intentionally managed through
Wi-Fi. Keeping it created an avoidable address conflict when Ethernet later
links to the plotter switch.

## Implementation

- Verified Wi-Fi `wlan0` was connected before making the change and Ethernet
  `eth0` had no carrier.
- Copied `/etc/NetworkManager/system-connections/direct-ssh.nmconnection` to
  `/var/backups/converter-v2/networkmanager/20261212-direct-ssh.nmconnection`.
- Set the backup directory to `0700 root:root` and file to `0600 root:root`.
- Verified source and backup SHA-256 hashes matched.
- Deleted UUID `638231b1-01ec-40ed-b7f4-a9e083374be1` with privileged
  `nmcli connection delete`.
- Did not edit Wi-Fi, SSH, firewall, systemd, controller, or HMI configuration.

## Verification

- `direct-ssh` no longer resolves through `nmcli`.
- Wi-Fi remained connected to its existing home-network profile with
  `192.168.7.188/22`.
- Ethernet `eth0` remained without carrier and had no IPv4 address.
- `xytheta-settings.service` and `xytheta-hmi-web.service` remained active.
- Live `/status` continued to return Wi-Fi and Ethernet information through the
  HMI API.
- The rollback backup is present with mode `0600 root:root`.

## Struggles and rejected approaches

- The first deletion attempt ran `nmcli` as the unprivileged SSH user and was
  rejected for insufficient privileges. That attempt changed nothing.
- The profile was not removed merely by deleting its file while NetworkManager
  was running. The second attempt used the explicit privileged NetworkManager
  delete operation and verified the profile disappeared.
- Restoring wired SSH as the primary management path was rejected because the
  user explicitly confirmed SSH should remain wireless.

## Risks and follow-up

- The `netplan-eth0` profile still requests DHCP and must be replaced with the
  reviewed isolated machine-network static profile before switch installation.
- The deleted profile can be restored from
  `/var/backups/converter-v2/networkmanager/20261212-direct-ssh.nmconnection`
  only as a deliberate maintenance action.
- Do not connect Ethernet before verifying the replacement `eth0` profile,
  Wi-Fi management fallback, and the intended RP23CNC address plan.

## Files

- `hmi/README.md`: current wireless SSH and Ethernet-profile state.
- `docs/changes/rp23cnc-software/2026/2026-12-12-hmi-network-information.md`:
  superseding profile follow-up.
- `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: switch-preparation progress and evidence.
