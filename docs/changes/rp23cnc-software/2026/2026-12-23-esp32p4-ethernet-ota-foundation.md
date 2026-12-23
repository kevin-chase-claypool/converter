---
id: RPSW-20261223-001
date: 2026-12-23
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: implemented
components:
  - firmware/esp32p4_eth
  - tools/ota_release.py
tags:
  - esp32-p4
  - ethernet
  - poe
  - ota
  - signed-firmware
  - raspberry-pi
  - static-ip
  - rollback
related:
  - ADR-019
---

# Add an ESP32-P4 Ethernet and signed OTA foundation

## Summary

Added the first project firmware for the owned UeeKKoo ESP32-P4-POE-ETH. It
replaces the factory display demonstration with a headless endpoint at static
`10.10.10.3/24`, serves health and OTA status over HTTP, stages only signed
firmware into one of two 8 MiB internal-flash slots, and leaves microSD
unused. The PI4 can trigger a pull from its fixed release directory; it never
streams directly into a running partition.

## Reason

USB enumeration and a physical Ethernet link did not make the factory
ESP-Brookesia application reachable: the laptop received zero frames from the
device. The endpoint also needs routine maintenance through its final
PoE/Ethernet connection rather than repeated enclosure access. The plotter
network is statically addressed, so a small application-owned network stack and
safe update boundary are required before camera work can begin.

## Implementation

- `firmware/esp32p4_eth/main/network.c` configures the IP101 PHY at address 1,
  reset GPIO51, SMI GPIO31/52, and static IPv4/netmask/gateway.
- `http_service.c` exposes read-only `/`, `/health`, and `/ota/status`, plus
  the narrowly scoped `POST /ota/check` trigger.
- `ota_service.c` fetches the fixed manifest, validates an ECDSA P-256
  signature over schema/version/file/size/SHA-256, enforces monotonic numeric
  versions, streams into the inactive slot, checks the signed digest, and only
  then changes boot selection.
- `partitions.csv` defines two 8 MiB OTA slots and `otadata`; no application
  or update state uses microSD.
- ESP-IDF rollback is enabled. A new image cancels pending verification only
  after Ethernet, OTA task, and HTTP server start.
- `tools/ota_release.py` creates the signing key pair, signs releases, checks
  the embedded application version, and verifies manifests/images. Its
  private key remains outside Git; the public key is embedded in firmware.
- `pi/xytheta-esp32p4-ota.service` prepares a read-only PI4 static release
  server at `10.10.10.1:8080`.
- `ADR-019` records the pull model, trust boundary, and security limits.

## Verification

- ESP-IDF v5.5.4 built the app to 737,888 bytes with 91% of the smallest 8 MiB
  slot free.
- Six signing/release tests passed, including tampered image, tampered
  manifest, invalid image/version, and embedded-version mismatch cases.
- The complete factory 32 MB flash was backed up and cross-checked before
  chip erase. The new image was serial-flashed and verified write-by-write.
- The endpoint returned 3/3 ping replies and HTTP 200 `/health`, reporting
  version, link, MAC, address, and `ota_0`.
- With no server at the configured URL, `/ota/check` failed safely in
  `fetching manifest: ESP_ERR_HTTP_CONNECT` while `ota_0` remained healthy.
- A temporary laptop-hosted server exercised the full signed path: v0.1.0
  downloaded and verified signed v0.1.1, rebooted, and reported `ota_1`
  healthy. The final v0.1.1 build was then restored with the permanent PI4
  URL and reported `ota_0` healthy.
- The actual PI4 wired interface was subsequently set to `10.10.10.1/24` and
  its read-only release service installed and enabled. It serves the signed
  0.1.1 manifest and binary with matching hashes; see `RPSW-20261223-002`.
- Full evidence is in
  `docs/report/lab-notes/2026-12-23-esp32p4-ethernet-ota-foundation.md`.

## Struggles and rejected approaches

- The factory firmware was the Waveshare ESP-Brookesia phone/display demo and
  produced no network service. Ethernet PHY link negotiation alone was
  misleading; adapter receive counters and a served HTTP response were required
  evidence.
- The first build used an unavailable 1000 Mbps enum for the P4 EMAC. The
  board is a 10/100 interface, so the code now reports only 10 or 100 Mbps.
- The bench PC could not add a temporary `10.10.10.1` alias without elevation.
  A temporary build with the laptop's actual `10.10.10.100` URL proved the
  OTA path; it was replaced by the signed production `.1` build before
  handoff rather than weakening the fixed production endpoint.
- Rejected a PI4-push design that writes an arbitrary URL directly to OTA
  flash, and rejected automatic polling that could restart the camera during
  use. The ESP32 pulls only a signed, monotonic release after explicit
  operator/PI4 trigger.

## Risks and follow-up

- The successful signed-slot switch used the laptop server. The board has since
  moved to production PoE and completed the actual PI4-triggered signed
  manifest check as up-to-date; a newer signed image through that path remains
  the rollout proof (`HW-20261223-001`).
- Production PoE/no-USB power-up and the switch path passed for the endpoint
  check; PoE class margin and sustained camera/network load remain to verify.
- An intentionally failing v0.1.2 rollback run remains to prove the configured
  automatic rollback end to end.
- The manifest signature authenticates firmware over plain HTTP but provides
  no confidentiality or DoS resistance. Secure Boot and flash encryption remain
  disabled; physical serial access is still the recovery/overwrite path.
- No MIPI-CSI capture, camera driver, or streaming interface is implemented in
  version 0.1.1.

## Files

- `firmware/esp32p4_eth/`: ESP-IDF project, configuration, public key, Pi unit,
  and operating/update documentation.
- `tools/ota_release.py`: release key/sign/verify tool.
- `tools/tests/test_ota_release.py`: host security/format regression tests.
- `firmware/README.md`: adds the independent ESP32-P4 firmware boundary.
- `camera-inspection/README.md`, `architecture.md`, `roadmap.md`, and
  `hardware-inventory.md`: current board identity and implemented network/OTA
  foundation versus future camera work.
- `docs/hardware/BOM.md`: records the physically identified board without
  claiming PoE or camera commissioning.
- `docs/integration/INTERFACES.md`: defines the PI4/ESP32 HTTP and signed-OTA
  contract.
- `docs/decisions/ADR-019-esp32p4-signed-pi-ota.md`: lasting architecture and
  security decision.
- `docs/report/lab-notes/2026-12-23-esp32p4-ethernet-ota-foundation.md`: raw
  backup, build, flash, reachability, and OTA evidence.
- `docs/project/ENGINEERING_LOG.md`: chronological session summary.
