# ADR-029: Use one isolated, non-default machine Ethernet profile

- Status: accepted
- Date: 2026-12-12
- Refines: ADR-024

## Context

The plotter switch will connect the Pi4, RP23CNC, and ESP32-P4 camera on a
private `10.10.10.0/24` machine network. The Pi is managed through Wi-Fi and
Tailscale. A DHCP or default-route profile on `eth0` could:

- acquire an unpredictable address;
- replace or compete with Wi-Fi routing;
- send machine traffic through the house LAN gateway;
- make recovery depend on an unverified wired path.

The switch is not installed and `eth0` currently has no carrier.

## Decision

Use one NetworkManager Ethernet profile:

```text
id             converter-machine-eth0
interface      eth0
address        10.10.10.10/24
method         manual
gateway        none
DNS            none
never-default  true
IPv6           disabled
link-local     disabled
autoconnect    false while staged
```

The current address plan remains:

```text
RP23CNC/grblHAL     10.10.10.2/24
Pi eth0             10.10.10.10/24
ESP32-P4 camera     10.10.10.20/24
Windows optional    10.10.10.100/24
```

Wi-Fi remains the Pi management, internet, and SSH path. The machine network
provides only direct local routes to devices on its connected subnet.

The profile is staged but not activated. Physical installation and manual
activation must verify:

1. Wi-Fi SSH is healthy before touching Ethernet.
2. `eth0` receives `10.10.10.10/24`.
3. no gateway/default route/DNS is added.
4. `10.10.10.2`, `10.10.10.20`, and local controller/camera services are
   reachable from intended clients.
5. the default route remains through Wi-Fi until a deliberate future policy
   change.

Only after a manual bring-up and reboot check should `autoconnect=true` be
considered. Enabling it is not part of profile staging.

## Consequences

- Plugging in a switch cannot make the staged profile route internet or DNS
  traffic over the machine subnet.
- Wi-Fi remains the recovery path even if the wired network is wrong.
- Controller/camera addressing is deterministic.
- The profile requires explicit activation during physical commissioning.
- A route to `10.10.10.2` currently falls through the Wi-Fi default route
  because `eth0` is inactive; that is expected until the switch is installed
  and the profile is manually raised.

## Rollback

- Bring the profile down before changing it.
- Restore the original Ethernet profile from
  `/var/backups/converter-v2/networkmanager/20261212-netplan-eth0-before-static.yaml`
  only when specifically returning to DHCP.
- Never apply Netplan or NetworkManager changes that affect `wlan0` while it is
  the only SSH path.

## Out of scope

- Switch installation or physical cable checks.
- Enabling `autoconnect`.
- A Windows machine-network adapter.
- Camera/sender probing across `eth0`.
- Tailscale subnet routing or Serve.

## Verification

- The staged keyfile matches the intended static/no-default contract.
- NetworkManager reload preserved `autoconnect=false`, address, no
  gateway/DNS, no default route, and disabled IPv6/link-local.
- `eth0` remained unavailable with no IP and no carrier.
- Wi-Fi remained connected as the sole default route.
- NetworkManager, SSH, settings, HMI, and sender services remained active.

## Related

- [`ADR-024`](ADR-024-stationary-west-camera.md)
- [`MACHINE_NETWORK.md`](../integration/MACHINE_NETWORK.md)
- [`RPSW-20261212-005`](../changes/rp23cnc-software/2026/2026-12-12-stage-machine-ethernet-profile.md)
