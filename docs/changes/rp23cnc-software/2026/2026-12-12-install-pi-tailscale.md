---
id: RPSW-20261212-003
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: verified
components:
  - pi4
  - tailscale
  - remote-access
tags:
  - pi4
  - tailscale
  - tailnet
  - magic-dns
  - remote-access
  - shields-up
  - tailscale-ssh
  - network-security
  - systemd
related:
  - RPSW-20261212-001
  - RPSW-20261212-002
  - WSW-20261212-006
---

# Add RPI4-HMI to the existing Tailscale tailnet

## Summary

Installed and authenticated Tailscale `1.106.5` on RPI4-HMI. The device is
visible in the existing tailnet as `rpi4-hmi`.

The installation deliberately does not expose the HMI, sender, settings,
camera, SSH, or other Pi services.

## Reason

The planned camera live view needs Mainsail-like access from the Windows laptop
without exposing camera ports directly to the house LAN or internet.

Tailscale provides the authenticated remote-access layer while allowing the Pi
services to remain bound to loopback.

## Implementation

- Configured the official Tailscale Debian package repository for Debian 13
  `trixie`.
- Installed `tailscale` and `tailscaled.service`.
- Enabled and started the daemon.
- Authenticated with:

```text
tailscale up
  --accept-dns=false
  --hostname=rpi4-hmi
  --shields-up=true
  --operator=rpi
```

- Did not enable subnet routes, exit-node routing, Tailscale SSH, Funnel, or
  Serve.
- Left the existing Wi-Fi SSH target and loopback service bindings unchanged.

## Verification

- `tailscaled.service`: enabled and active.
- Backend state: `Running`.
- Hostname: `rpi4-hmi`.
- MagicDNS name:
  `rpi4-hmi.tail9c7564.ts.net`.
- Tailscale IPv4: `100.124.145.14`.
- Tailscale IPv6 present.
- MagicDNS enabled for the tailnet.
- Preferences:
  - `ShieldsUp=true`;
  - `RouteAll=false`;
  - `CorpDNS=false`;
  - `RunSSH=false`;
  - operator `rpi`;
  - `WantRunning=true`.
- A Windows workstation already on the tailnet pinged `rpi4-hmi` successfully
  through the direct LAN path in `53 ms`.
- `tailscale serve status`: `No serve config`.
- Existing listeners remain:
  - SSH `0.0.0.0:22` and `[::]:22` on the host;
  - HMI `127.0.0.1:8766`;
  - settings API `127.0.0.1:8765`;
  - sender `127.0.0.1:8767`.
- ShieldsUp prevents the ordinary SSH listener from becoming an inbound
  Tailscale service. No plotter service was exposed.
- Wi-Fi remained `192.168.7.188/22`; Ethernet remained no-carrier.

## Struggles and rejected approaches

- The package repository reported Debian point-release version movement from
  `13.7` to `13.8` during `apt-get update`. This is normal metadata movement,
  and the signed repository update completed.
- Installing through the generic third-party script pipe was avoided in favor
  of the official signed Debian repository.
- Installing with DNS takeover or ordinary inbound access was rejected for this
  first step because those settings could change management/network behavior
  before any explicit Serve routes exist.
- Enabling Tailscale SSH was rejected. Existing OpenSSH over Wi-Fi remains the
  current recovery path.

## Risks and follow-up

- Root filesystem free space was about 1 GB before installation and the package
  set added about 82.5 MB. Future camera storage and package updates need
  capacity review.
- MagicDNS acceptance is disabled on the Pi itself (`CorpDNS=false`), though the
  tailnet and laptop can resolve `rpi4-hmi`.
- ShieldsUp is enabled. Before adding Tailscale Serve for camera/HMI access,
  verify how Serve behaves with this preference and enable only the intended
  loopback route.
- No Serve route, camera proxy, HMI remote page, or live preview exists yet.
- Funnel and direct ESP32 camera exposure remain prohibited.

## Files

- `hmi/README.md`: current Tailscale identity, flags, and loopback boundary.
- `camera-inspection/STATIONARY_CAMERA_ARCHITECTURE.md`: live-view path now
  reflects installed Tailscale.
- `docs/integration/CAMERA_DEVICE_API.md`: remote camera access prerequisites.
- `docs/research/2026-12-12-esp32-p4-eth-camera-foundation.md`: current host
  state.
- `docs/changes/windows-software/2026/2026-12-12-stationary-esp32-p4-camera-foundation.md`,
  `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: cross-reference and progress.
