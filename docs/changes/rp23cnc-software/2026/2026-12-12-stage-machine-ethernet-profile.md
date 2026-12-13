---
id: RPSW-20261212-005
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - pi4-networkmanager
  - machine-ethernet
tags:
  - pi4
  - networkmanager
  - ethernet
  - static-ip
  - isolated-network
  - no-default-route
  - no-dns
  - wi-fi
  - ssh
  - rollback
  - switch
related:
  - RPSW-20261212-001
  - RPSW-20261212-002
  - RPSW-20261212-003
  - ADR-024
  - ADR-029
---

# Stage the isolated machine Ethernet profile

## Summary

Replaced the Pi's remaining Ethernet DHCP profile with one inactive
`converter-machine-eth0` profile:

```text
eth0             10.10.10.10/24
autoconnect      false
gateway          none
DNS              none
never-default    true
IPv6/link-local  disabled
```

Wi-Fi remains the only SSH, internet, DNS, and default-route path. The switch
was not connected and the profile was not activated.

## Reason

The old profile requested DHCP on `eth0` with no interface pinning. When the
switch arrived, NetworkManager could have selected an unpredictable address
and competed with the management route. The controller, Pi, and camera need a
deterministic private subnet with no internet/DNS behavior.

## Implementation

- Verified Wi-Fi was connected on `192.168.7.188/22`, `eth0` was unavailable
  with no carrier, and all Pi services were active.
- Backed up the Ethernet-only Netplan source and its NetworkManager fields under
  `/var/backups/converter-v2/networkmanager/`, mode `0600 root:root`.
- Created `converter-machine-eth0` as an inactive manual profile pinned to
  `eth0`, `10.10.10.10/24`.
- Set no gateway/DNS, `never-default=true`, `ignore-auto-dns=true`,
  link-local disabled, and IPv6 disabled.
- Disabled autoconnect on the old DHCP profile, then removed it through
  NetworkManager.
- Confirmed NetworkManager removed the old generated Netplan file.
- Reloaded profiles and ran `netplan generate` without applying a network
  change.
- Added the exact keyfile and a Python contract test to the repository.

## Verification

- `converter-machine-eth0` is the only Ethernet profile.
- Profile UUID:
  `4142d4fd-38d7-40df-9d8d-863b6acd6b46`.
- `connection.autoconnect=no`.
- `ipv4.method=manual`, `10.10.10.10/24`.
- No gateway or DNS values; `never-default=yes`.
- `ipv6.method=disabled`; IPv4 link-local is disabled.
- Profile persisted after `nmcli connection reload`.
- `netplan generate` passed.
- `eth0` remained unavailable with no address/carrier.
- Default route remained via Wi-Fi `192.168.4.1`.
- NetworkManager, SSH, settings, HMI, and sender remained active.
- Live HMI status reports Wi-Fi connected and Ethernet
  `unavailable/no carrier/no IPv4`.

## Struggles and rejected approaches

- The initial backup command used the wrong shell and did not complete cleanly;
  the Ethernet-only backup was repeated and verified before any profile change.
- The profile source is NetworkManager-generated Netplan, not a keyfile in
  `/etc/NetworkManager/system-connections`. The replacement was created through
  `nmcli`, then verified in a persistent generated keyfile.
- `netplan generate` reports a pre-existing warning that
  `/lib/netplan/00-network-manager-all.yaml` is world-readable. That package
  file contains renderer selection rather than Wi-Fi credentials and was not
  edited in this task.
- Keeping DHCP enabled was rejected because switch installation could select a
  route/address outside the documented machine plan.
- Enabling autoconnect or raising `eth0` was rejected while the physical switch
  and cable topology are not present.

## Risks and follow-up

- `10.10.10.2` currently resolves through the Wi-Fi default gateway because
  `eth0` is inactive. It must be rechecked after manual activation.
- The profile intentionally does not auto-connect yet. Switch installation
  requires the documented manual activation and cold-boot follow-up.
- Windows still needs its own `10.10.10.100/24` adapter configuration.
- No ESP32 camera or controller connectivity was tested because the switch is
  not installed.
- Restoring DHCP is possible from the root-only backup but is not the intended
  path.

## Files

- `hmi/deploy/networkmanager/converter-machine-eth0.nmconnection`: exact staged
  profile.
- `hmi/tests/test_machine_ethernet_profile.py`: static/no-default contract.
- `docs/integration/MACHINE_NETWORK.md`: current state, activation, and rollback.
- `docs/decisions/ADR-029-isolated-machine-ethernet-profile.md`: lasting
  network-boundary decision.
- `hmi/README.md`, `v2/deploy/rpi4/README.md`, `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: current state and evidence.
