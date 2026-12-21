---
id: HW-20261221-001
date: 2026-12-21
category: hardware
affected_categories:
  - hardware
  - rp23cnc-software
  - windows-software
status: verified
components:
  - docs/integration/SENDER_SUPERVISOR_API.md
  - docs/integration/INTERFACES.md
  - docs/report/lab-notes/2026-12-21-machine-network-and-readonly-controller-probe.md
  - v2/deploy/rpi4/README.md
  - hmi/README.md
tags:
  - machine-network
  - ethernet
  - rp23cnc
  - raspberry-pi
  - grblhal
  - readonly-probe
  - commissioning
related:
  - RPSW-20261212-005
  - ADR-029
  - docs/integration/MACHINE_NETWORK.md
---

# Bring up isolated machine Ethernet and read-only RP23CNC probe

## Summary

The operator installed and powered the isolated Ethernet switch and connected
the Raspberry Pi4 HMI and RP23CNC. The Pi `converter-machine-eth0` profile was
activated at `10.10.10.10/24`, RP23CNC was reached at `10.10.10.2:23`, and the
deployed sender's read-only grblHAL probe was enabled and verified fresh Idle.

The app remains mock-only: `hasHardwareAuthority=false`,
`canStartMotion=false`, and no motion or macro command channel exists.

## Reason

The machine network profile had been staged but inactive while waiting for the
physical switch. Enabling the read-only probe was explicitly gated on physical
installation and verification of that path.

## Implementation

- Activated NetworkManager profile `converter-machine-eth0` on Pi `eth0`.
  Wi-Fi and Tailscale remained the management/default-route path.
- Backed up `/etc/converter-v2/sender.env` to
  `/etc/converter-v2/sender.env.bak-probe-20261221T205508Z`.
- Added only `Sender__ControllerProbe__Enabled=true`; default probe endpoint
  remained `10.10.10.2:23`.
- Restarted `converter-v2-sender.service`. No code or firmware was changed.
- No motion, registration, homing, or macro command was sent.

## Verification

- Pi HMI network status: `eth0` connected, carrier true, profile
  `converter-machine-eth0`, address `10.10.10.10/24`, no gateway.
- Ping to `10.10.10.2`: 3/3 replies, 0% loss, RTT `0.312-0.675 ms`.
- Controller neighbor MAC `00:08:dc:12:34:56` was `REACHABLE`.
- Direct TCP query on port 23 returned `GrblHAL 1.1f` and
  `<Idle|MPos:0.000,0.000,0.000,0.000|...|Pn:ZAP|...>`.
- Sender service active; HMI-proxied status reported probe enabled, connected,
  fresh Idle, position zero, and no error.
- `canStartMotion=false`, `canWriteSettings=false`, `serviceMode=mock`, and
  `hasHardwareAuthority=false` remained unchanged.

## Struggles and rejected approaches

- `eth0` reported physical carrier before activation while NetworkManager still
  reported disconnected. Raising the already-reviewed static profile resolved
  addressing without changing Wi-Fi.
- The status includes raw `Pn:ZAP`; it was recorded without assuming the pin
  meaning or treating it as a motion-ready signal.
- Direct manual `G65 P113` execution was rejected for this milestone because
  the sender still has no real command transport, safety provider, or motion
  authority, and the physical input state had not been reviewed.

## Risks and follow-up

- `converter-machine-eth0` still has `autoconnect=false`; after a Pi reboot an
  operator must raise it again unless a deliberate persistence change is made.
- `Pn:ZAP` requires explanation before any motion test.
- The sender remains mock/fail-closed. Real controller transport, authoritative
  safety/completion evidence, and supervised registration execution remain
  required.
- The camera was not connected or enabled, and switch/PoE behavior with the
  ESP32-P4 remains untested.

## Files

- `docs/report/lab-notes/2026-12-21-machine-network-and-readonly-controller-probe.md`:
  exact commands and raw evidence.
- `v2/deploy/rpi4/README.md`, `docs/integration/SENDER_SUPERVISOR_API.md`,
  `docs/integration/INTERFACES.md`, `hmi/README.md`: deployed read-only probe
  and machine-network state.
- `docs/project/ENGINEERING_LOG.md` and `docs/project/ROADMAP.md`: milestone
  evidence.
