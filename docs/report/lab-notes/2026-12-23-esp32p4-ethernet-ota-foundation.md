# Lab Note: 2026-12-23 - ESP32-P4 Ethernet and signed OTA foundation

## Objective

Replace the UeeKKoo ESP32-P4-POE-ETH factory display demonstration with a
headless, internal-flash endpoint that is reachable on the plotter's private
Ethernet network and can accept only authenticated, rollback-capable firmware
updates from the PI4.

This bench session used the ESP32 RJ45 port connected directly to the Ethernet
adapter built into the laptop's USB hub. It did not test power over the
three-port plotter switch.

## Configuration

- Board: UeeKKoo ESP32-P4-POE-ETH, Amazon ASIN `B0FN7JQ2V8`, pre-soldered
  headers; no microSD/TF card installed.
- ESP32-P4 revision v3.2, dual-core plus LP core, 40 MHz crystal.
- Serial bridge: WCH CH343, `VID_1A86/PID_55D3`, `COM7`, driver
  `2.1.2025.7`.
- Firmware MAC: `e8:f6:0a:e8:00:6a`.
- Flash: 32 MB detected by esptool; Secure Boot and flash encryption reported
  disabled at the time of initial inspection.
- Build: ESP-IDF v5.5.4, RISC-V GCC 14.2.0.
- Static endpoint: `10.10.10.3/24`, gateway `10.10.10.1`.
- Bench PC adapter: ASIX AX88178, Windows `Ethernet 3`,
  `10.10.10.100/24`, speed forced to 10BaseT full duplex.
- OTA release URL in production firmware:
  `http://10.10.10.1:8080/xytheta-esp32p4/manifest.json`.
- Signing: ECDSA P-256; private key stored outside the repository and only the
  public key embedded in application flash.

## Initial inspection and preservation

The factory boot banner was:

```text
ESP-ROM:esp32p4-eco7-20260109
Build:Jan  9 2026
rst:0x1 (POWERON),boot:0xf (SPI_FAST_FLASH_BOOT)
```

esptool identified revision v3.2, MAC `e8:f6:0a:e8:00:6a`, and a 32 MB flash
device. The installed factory partition table named `esp-brookesia`, version
`ffc52ce`, built August 31, 2026 with ESP-IDF v5.5.5. It booted to the
application entry but emitted no network service or address; the laptop's NIC
received zero frames from it.

Before erasing, esptool read the complete 32 MB:

```text
C:\Users\jacks\.config\xytheta\esp32p4-ota\factory-esp32p4-32mb-20261223.bin
bytes:   33,554,432
SHA-256: 20847106DD7DB746DFD57A93255F1AA7FC366FC12D76D634B97D9C99B14195D8
```

The backup's first 64 KiB matched the initial partition-table sample, and its
application range at flash offset `0x110000` matched the earlier factory
application-header sample. These files remain outside Git.

## Implementation evidence

The new project is at `firmware/esp32p4_eth/`. The initial reachability build
was version 0.1.0, `xytheta_esp32p4_eth.bin`, 737,888 bytes, SHA-256
`dac107a2ea29ccc4e48a4f795d09d40784c18ae892b73963cf17e5866f3ca48b`.
The final production-configured version 0.1.1 is the same size, SHA-256:

```text
753b7f0b52ddeb0ce3693fc808326264512cd0fef3c4693c143194f8234deaf5
```

The partition table places `ota_0` at `0x20000` and `ota_1` at `0x820000`,
each 8 MiB. The image leaves 91% of the smallest slot free. A signed schema-1
manifest was generated and verified against the repository public key before
flashing:

```text
version: 0.1.0 initially; 0.1.1 final
size:    737888
```

Host release tests passed:

```text
python -m unittest discover -s tools\tests -p test_ota_release.py -v
Ran 6 tests ... OK
```

They cover valid signing/verification, tampered firmware, tampered manifest,
non-ESP input, embedded-version mismatch, and invalid version syntax.

## Flash and reachability result

After the backup completed, `idf.py -p COM7 -b 921600 erase-flash` completed a
full chip erase, followed by `idf.py -p COM7 -b 921600 flash`. esptool verified
each written range: bootloader at `0x2000`, partition table at `0x8000`, OTA
data at `0xe000`, and application at `0x20000`.

Serial output after reset:

```text
I (3225) xytheta_net: Ethernet link up: 10 Mbps, full duplex
I (3225) esp_netif_handlers: eth ip: 10.10.10.3, mask: 255.255.255.0, gw: 10.10.10.1
```

`ping -n 3 10.10.10.3` returned 3/3 replies in 1-2 ms. Windows learned
`10.10.10.3 = E8-F6-0A-E8-00-6A` as a reachable neighbor.

`GET http://10.10.10.3/health` returned HTTP 200 `application/json` with:

```json
{
  "schema": 1,
  "service": "xytheta-esp32p4-eth",
  "version": "0.1.0",
  "ethernet": {
    "link_up": true,
    "speed_mbps": 10,
    "duplex": "full",
    "mac": "e8:f6:0a:e8:00:6a",
    "ipv4": "10.10.10.3",
    "netmask": "255.255.255.0",
    "gateway": "10.10.10.1"
  },
  "ota": {
    "state": "idle",
    "detail": "ready",
    "running_partition": "ota_0"
  }
}
```

The 10 Mbps link rate is imposed by the laptop adapter's saved
`10BaseT Full_Duplex` setting. It is not evidence of the ESP32 PHY's maximum
rate.

## OTA verification

`POST /ota/check` without a release server returned HTTP 202 and then entered:

```text
state:  failed
detail: fetching manifest: ESP_ERR_HTTP_CONNECT
```

The endpoint remained healthy in `ota_0`; no update slot had been selected or
changed. This verifies a bounded, safe failure when the PI4 release server is
absent.

The complete signed staging path was then exercised with a temporary release
server on the bench laptop at `10.10.10.100:8080`. A temporary v0.1.0 build
whose fixed manifest URL was the laptop address was serial-loaded. A signed
v0.1.1 test image (same 737,888 bytes, SHA-256
`97021acc26f325a82a6d2e332326fe0865ba2f0031ae2237a4b468c8dbb45dbf`) was
published under its `xytheta-esp32p4` directory.

After `POST /ota/check`, the ESP32 reported:

```text
downloading | downloading 0.1.1 | 159744 bytes
downloading | downloading 0.1.1 | 454656 bytes
verifying   | checking image SHA-256 | 737888 bytes
rebooting   | verified 0.1.1; rebooting | 737888 bytes
```

The HTTP server recorded `GET /xytheta-esp32p4/manifest.json` and
`GET /xytheta-esp32p4/xytheta-esp32p4-eth.bin`, both 200, from
`10.10.10.3`. After restart, `/health` reported version `0.1.1`,
`running_partition: ota_1`, `ota.state: idle`, Ethernet up, and the same MAC
and IPv4 address. That demonstrates the inactive-slot write, reboot selection,
healthy-service startup, and confirmation back to idle.

The temporary laptop-address build was not left on the device. The final
v0.1.1 binary was rebuilt with the permanent PI4 manifest URL
`10.10.10.1:8080`, signed and verified, then serial-flashed. The restored
endpoint reports version `0.1.1`, `running_partition: ota_0`, OTA `idle`, and
2/2 ping replies at 1 ms. The binary contains the `.1` production URL and not
the `.100` bench URL.

## Remaining risks and next checks

- Move the board to its PoE port on the three-port plotter switch, remove USB-C
  power, confirm the expected link and static address from the PI4, and record
  PoE voltage/class compatibility.
- Repeat the proven `/ota/check` path through the actual PI4 address after
  moving the ESP32 from its direct laptop link to the plotter switch. The PI4
  address, service, and signed 0.1.1 publication are recorded in
  [`2026-12-23-esp32p4-pi4-ota-release-server.md`](2026-12-23-esp32p4-pi4-ota-release-server.md).
- Exercise rollback deliberately before relying on unattended OTA.
- Secure Boot and flash encryption are not enabled; serial access remains the
  physical recovery and overwrite path.
- No MIPI-CSI initialization or image streaming is present in version 0.1.0.
