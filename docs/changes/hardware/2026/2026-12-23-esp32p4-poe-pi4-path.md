---
id: HW-20261223-001
date: 2026-12-23
category: hardware
affected_categories:
  - hardware
  - rp23cnc-software
status: verified
components:
  - esp32-p4-poe-eth
  - rpi4-hmi
tags:
  - esp32-p4
  - poe
  - ethernet
  - raspberry-pi
  - ota
  - camera-connected
related:
  - RPSW-20261223-002
  - ADR-019
---

# Verify the ESP32-P4 production PoE and PI4 path

## Summary

The ESP32-P4-POE-ETH now operates on the plotter's three-port switch without
the laptop USB connection. PoE powers the board; it links to the PI4 at
100 Mbps full duplex, is reachable at `10.10.10.3`, and completes the actual
PI4-triggered signed-manifest check as `up-to-date`. A camera has also been
physically connected, but firmware 0.1.1 contains no camera driver and exposes
no image yet.

## Reason

The earlier development build proved Ethernet and signed slot switching using
USB power and a temporary laptop release server. Production requires the board
to boot and operate over the plotter switch alone, use the actual PI4 release
service, and avoid mistaking physical camera attachment for tested camera
function.

## Implementation

No firmware or host source changed in this milestone. The board was physically
moved from the laptop-hub Ethernet adapter to the plotter switch, laptop USB
was removed, and a camera was physically attached. Current-state hardware,
camera, network, roadmap and firmware verification records were updated.

## Verification

- Laptop CH343/`COM7`: absent; laptop Ethernet adapter: disconnected.
- PI4 `eth0`: `10.10.10.1/24`, up at 1000 Mbps.
- ESP32 ping from PI4: 3/3, average 0.237 ms; MAC resolved as
  `e8:f6:0a:e8:00:6a`.
- ESP32 `/health`: version 0.1.1, link up at 100 Mbps full duplex, running
  `ota_0`.
- PI4 `POST /ota/check`: HTTP 202, followed by `up-to-date / no newer signed
  release`.
- PI4 release service logged a 200 manifest GET from `10.10.10.3`.
- Camera: physical connection reported and recorded; no initialization or
  image evidence exists in this firmware.

Raw evidence is in
`docs/report/lab-notes/2026-12-23-esp32p4-poe-pi4-path.md`.

## Struggles and rejected approaches

- A successful Ethernet link during the earlier factory-firmware check did not
  imply a network endpoint. This milestone instead required end-to-end
  PI4-to-ESP HTTP and OTA evidence with laptop USB absent.
- No camera result is claimed from the physical attachment: the current image
  does not initialize the MIPI-CSI hardware and therefore cannot prove sensor
  identity, pinout, driver compatibility or picture quality.

## Risks and follow-up

- The exact camera module and cable pinout remain to be confirmed before
  enabling OV5647 capture.
- A newer signed image downloaded and booted through the actual PI4 path, and
  deliberate rollback, remain open.
- PoE voltage/class, long-run thermal margin and camera-load current were not
  measured in this short endpoint check.

## Files

- `firmware/esp32p4_eth/README.md`: production PoE/PI4 verification status.
- `hmi/README.md` and `docs/integration/INTERFACES.md`: live PI4-to-ESP path.
- `docs/decisions/ADR-019-esp32p4-signed-pi-ota.md` and
  `camera-inspection/roadmap.md`: remaining rollout, rollback and camera work.
- `docs/hardware/BOM.md` and `camera-inspection/hardware-inventory.md`:
  production board status and physically attached/unverified camera.
- `docs/report/lab-notes/2026-12-23-esp32p4-poe-pi4-path.md`: evidence.
- `docs/report/lab-notes/README.md`, `docs/project/ENGINEERING_LOG.md`, and
  generated indexes: discovery/evidence updates.
