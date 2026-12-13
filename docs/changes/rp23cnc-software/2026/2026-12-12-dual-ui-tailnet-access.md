---
id: RPSW-20261212-008
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - pi4-tailscale
  - hmi-web
  - desktop-console
  - pi-settings
  - converter-v2-host
tags:
  - tailscale
  - tailnet
  - serve
  - browser-ui
  - touch-ui
  - settings-proxy
  - remote-access
  - windows-environment
related:
  - RPSW-20261212-003
  - RPSW-20261212-006
  - RPSW-20261212-007
  - WSW-20261212-010
  - ADR-027
  - ADR-032
---

# Add separate touch and browser consoles over tailnet-only Serve

## Summary

Added a wide browser console at `/desktop/` while retaining the fixed
720×1280 touch console at `/`. Both are served by the same Pi HMI process and
share the read-only sender monitor.

Added tailnet-only HTTPS routes for the HMI and sender, a same-origin Pi settings
proxy, reusable Serve configuration with rollback, and Converter V2 environment
support for the desktop Device URL.

## Reason

The touch UI is intentionally dense and portrait-oriented. It is not an
effective desktop-browser workflow when the same system is accessed from the
laptop. The sender and HMI also remained loopback-only, so Converter V2 could
not use the completed client and diagnostics without a tunnel.

## Implementation

- Added `hmi/desktop/` with a sidebar-based overview, jobs, network,
  diagnostics, and camera-placeholder browser views.
- Kept `/` as the Touch Display 2 console without changing its navigation model.
- Added bounded same-origin `/api/settings/*` routes to the HMI server for
  status, timeout, brightness, restart, and power-off.
- Kept `xytheta-settings.service` bound to `127.0.0.1:8765`.
- Added path, body-size, response-size, JSON, and same-origin checks.
- Added Tailscale Serve configuration for:
  - HMI `443 -> 127.0.0.1:8766`;
  - sender `8443 -> 127.0.0.1:8767`.
- Added a root Pi helper and Windows wrapper with backup, health checks,
  no-Funnel/no-SSH/no-route checks, Shields Up handling, Windows MagicDNS,
  persistent Converter URLs, and rollback.
- Added `CONVERTER_V2_DEVICE_URL`; command-line `--device-url` and
  `--sender-url` continue to override environment values.
- Updated the HMI OTA to package and health-check the browser console and
  settings proxy.

## Verification

- .NET release build: zero warnings/errors.
- .NET tests: `74/74`.
- HMI Python tests: `16/16`.
- Touch HMI Node smoke: passed.
- Desktop browser Node smoke: passed.
- PowerShell parser and Bash syntax checks: passed.
- Clean HMI OTA `c0cc8929-20261213031921` activated with rollback
  `7c5c8adc-20261213022255`. Archive SHA-256:
  `7312d3550ddbbd818f9ab9be6d46df2afca735475f59f42b817d521c2c5cc22b`.
- Tailscale Serve helper completed with root backup:
  `/var/backups/converter-v2/tailscale/serve/20261213T031936Z/`.
- From Windows: touch HMI `200`, desktop HMI `200`, settings proxy `200`,
  unauthenticated sender `401`, authenticated sender `200`.
- Serve reports both routes as `tailnet only`; Funnel is inactive,
  `ShieldsUp=false`, `RunSSH=false`, no advertised routes, and only the two
  explicit tailnet listeners.
- The desktop console rendered live sender state, Wi-Fi
  `192.168.7.188/22`, Ethernet `eth0 unavailable`, brightness/timeout, and no
  browser console errors.
- Sender, HMI, settings, kiosk, SSH, NetworkManager, and Tailscale services
  remained active. Exactly two HMI releases remain.

## Struggles and rejected approaches

- Serve initially appeared broken. Packet capture showed valid Windows SYN
  packets followed by Tailscale peer rejection. The Pi preference was
  `ShieldsUp=true`; disabling it enabled Tailscale Serve traffic.
- Disabling the Codex Windows firewall rule did not affect the failure and was
  restored.
- Tailscale discovery pings and peer API worked while ordinary TCP timed out.
  Packet capture showed repeated valid SYNs and a Tailscale peer rejection,
  identifying the Pi Shields Up preference rather than Windows firewall or the
  HMI.
- User-agent/viewport switching was rejected in favor of explicit routes.
- Exposing the raw settings service or binding applications to `0.0.0.0` was
  rejected.
- Funnel and Tailscale SSH were rejected.

## Risks and follow-up

- Tailnet ACLs remain the remote identity boundary.
- The browser console is read-only; upload/start remain in Converter V2.
- Camera remains a placeholder pending ESP32-P4 bring-up and the Pi MJPEG proxy.
- A future motion-authority UI must use the single sender/safety supervisor.

## Files

- `hmi/desktop/**`: wide browser console.
- `hmi/server.py`: desktop allowlist and settings proxy.
- `hmi/app.js`: same-origin settings path.
- `hmi/deploy/configure-tailscale-serve.sh`: Pi route/security helper.
- `hmi/tools/configure-rpi4-tailscale-serve.ps1`: Windows orchestration.
- `v2/src/ConverterV2.Host/StartupOptions.cs`: Device URL environment support.
- `docs/integration/TAILSCALE_ACCESS.md`: current operational contract.
- `docs/decisions/ADR-032-dual-ui-tailnet-access.md`: lasting boundary decision.
