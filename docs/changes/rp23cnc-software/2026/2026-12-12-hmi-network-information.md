---
id: RPSW-20261212-001
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: verified
components:
  - hmi/app.js
  - hmi/styles.css
  - hmi/pi/xytheta-settings-service.py
  - hmi/tests/smoke.cjs
  - hmi/tests/test_settings_service.py
tags:
  - hmi
  - pi4
  - touchscreen
  - network-information
  - wi-fi
  - ethernet
  - ipv4
  - networkmanager
  - loopback
  - systemd
  - deployment
related:
  - RPSW-20261113-003
---

# Show Wi-Fi and Ethernet information on the Pi HMI

## Summary

The Pi settings screen now has a dedicated **Network information** section. It
shows the live Wi-Fi address and SSH target separately from the Ethernet
address, profile, link state, and address mode.

The controls remain read-only. No network or SSH configuration is changed from
the touchscreen.

## Reason

The HMI previously showed only the active Wi-Fi connection name, interface, and
mode. It did not expose the Pi's IP address, which made SSH and remote diagnosis
harder, and it had no place to show the forthcoming switched machine network.

## Implementation

- Extended the loopback `/status` API with `wifi` and `ethernet` records from
  NetworkManager. Each record contains interface, state, connection/profile,
  mode, IPv4 address list, gateway, and carrier where applicable.
- Preserved the original top-level `active`, `interface`, and `mode` Wi-Fi
  fields for compatibility.
- Added JavaScript normalization and HTML escaping for NetworkManager values.
- Replaced the old three-row network card with Wi-Fi and Ethernet blocks:
  - Wi-Fi displays every IPv4 address, network name, interface, state, and an
    `rpi@<address>` SSH target.
  - Ethernet displays every IPv4 address or **No IPv4 address**, profile,
    interface, cable state, and DHCP/static mode.
- Kept the settings API bound only to `127.0.0.1:8765` and made GET refreshes
  bypass browser caching.
- Added mocked backend tests and expanded the dependency-free smoke test.

## Verification

- `node --check hmi/app.js` passed.
- `node hmi/tests/smoke.cjs` passed all 16 views and asserted the network
  information, Wi-Fi address, Ethernet address, and SSH-target rows.
- Three Python network-contract tests passed:
  connected Wi-Fi plus disconnected Ethernet, multiple IPv4 addresses plus
  static Ethernet, and a missing interface.
- Python bytecode compilation passed.
- Deployment created a timestamped backup before replacing `app.js`,
  `styles.css`, and `xytheta-settings-service.py`.
- Live services remained active: `xytheta-settings.service`,
  `xytheta-hmi-web.service`, and the user `xytheta-hmi-kiosk.service`.
- Live `/status` reported:
  - Wi-Fi `wlan0`, connected, `192.168.7.188/22`, gateway
    `192.168.4.1`.
  - Ethernet `eth0`, unavailable, no IPv4 address, carrier off.
- A native Chromium render at 720×1280 showed the actual Wi-Fi address,
  `rpi@192.168.7.188`, and Ethernet **No IPv4 address / No cable** in the
  settings page. Evidence:
  [`2026-12-12-hmi-network-information.png`](../../../research/assets/2026-12-12-hmi-network-information.png).

## Struggles and rejected approaches

- The existing status endpoint returned only connection/mode metadata. Network
  address retrieval therefore moved into focused NetworkManager helpers with
  mocked contract tests rather than relying on live-Pi-only inspection.
- NetworkManager terse output supports escaped delimiters, so device and
  connection values are decoded before display and escaped again for HTML.
- The first health request during settings-service restart raced the listener
  startup and failed once. The bounded retry succeeded and the deployment only
  completed after the new address-bearing contract responded.
- A final bundled-app check attempted `node --check` on the Pi even though the
  HMI deployment intentionally has no Node.js installation. The guard restored
  the previous app immediately. JavaScript validation remained on the Windows
  development host, and the Pi deployment was repeated using checksum,
  ownership, API-health, and service checks only.
- Adding Ethernet address-changing controls was rejected while the switch is
  absent and the current NetworkManager profiles conflict. A displayed address
  is useful now; a bad remote network change could remove the only SSH path.

## Risks and follow-up

- Ethernet currently has no carrier or address because the plotter switch is not
  installed.
- The obsolete `direct-ssh` Ethernet profile at the controller address was
  removed by `RPSW-20261212-002`. Replace the separate `netplan-eth0` DHCP
  profile with one deterministic isolated machine-network profile before
  connecting the switch.
- Wi-Fi reconnection and Ethernet address editing remain unavailable on the HMI.
- The settings API remains a root-owned loopback service. Do not expose port
  8765 to the LAN.
- The screenshot uses demo mode for navigation, but the network values shown
  are fetched from the real local settings service and are not simulation data.
- The HMI still lacks a reusable atomic OTA path. This deployment used a
  timestamped backup and temporary rollback wrapper; the roadmap now records a
  versioned health-gated HMI deployment task.

## Files

- `hmi/pi/xytheta-settings-service.py`: Wi-Fi/Ethernet NetworkManager status
  collection and expanded `/status`.
- `hmi/app.js`, `hmi/styles.css`: network information section and address
  layout.
- `hmi/tests/test_settings_service.py`,
  `hmi/tests/smoke.cjs`: backend and rendered-DOM coverage.
- `hmi/README.md`, `camera-inspection/touchscreen.md`: current HMI behavior.
- `docs/integration/INTERFACES.md`: `/status` contract.
- `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: progress and chronological evidence.
- `docs/research/assets/2026-12-12-hmi-network-information.png`: native
  720×1280 visual evidence.
