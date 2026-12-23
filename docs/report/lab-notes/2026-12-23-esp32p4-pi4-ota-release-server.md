# Lab Note: 2026-12-23 - PI4-hosted ESP32-P4 OTA release server

## Objective

Install the signed ESP32-P4 release service on the actual RPI4-HMI, place its
wired Ethernet interface at `10.10.10.1/24`, publish the verified version
0.1.1 release, and confirm the service and wired addressing survive restart and
reboot without disturbing Wi-Fi/Tailscale management or the RP23CNC link.

## Configuration

- Host: `RPI4-HMI`, Debian 13, kernel `6.18.60+rpt-rpi-v8`.
- Management path during deployment: Wi-Fi `wlan0` at `192.168.7.188/22` and
  Tailscale `100.124.145.14`; SSH key
  `C:\Users\jacks\.ssh\xytheta_hmi_deploy_ed25519`.
- Wired interface: `eth0`, NetworkManager profile `converter-machine-eth0`,
  link up at 1000 Mb/s.
- Previous wired address: manual `10.10.10.10/24`, no gateway/DNS/default
  route, IPv6 disabled, autoconnect off.
- Deployed wired address: manual `10.10.10.1/24`, no gateway/DNS/default
  route, IPv6 disabled, autoconnect on.
- RP23CNC through the same switch: `10.10.10.2/24`, ping 2/2 before and 1/1
  after reboot at sub-millisecond round-trip times.
- ESP32-P4: still on its direct bench link to the laptop hub at
  `10.10.10.100/24`; it was not moved to the switch in this session.
- Service: `xytheta-esp32p4-ota.service`, enabled, read-only Python static
  server on `10.10.10.1:8080`.
- Release directory on PI:
  `/var/lib/xytheta-esp32p4-ota/xytheta-esp32p4/`.

## Procedure

1. Connect to the PI4 over its existing Wi-Fi management address with the
   dedicated deployment key.
2. Record the NetworkManager profile and copy its connection file to
   `/var/backups/xytheta-esp32p4-ota-20261223/`.
3. Change only `ipv4.addresses` from `10.10.10.10/24` to
   `10.10.10.1/24`, reactivate `converter-machine-eth0`, and confirm the RP23CNC
   still answers at `.2`.
4. Verify the final signed 0.1.1 binary locally against the embedded public
   key, transfer the unit/binary/manifest over the management link, and
   install them.
5. Install the binary first, then install the manifest as `.new` and rename it
   into place so readers never see a manifest for an absent image.
6. Enable and start the unit, then test manifest/binary HTTP responses and
   hashes from the PI itself.
7. Restart the unit, enable NetworkManager autoconnect, reboot the PI, wait for
   management access to return, and repeat address/service/HTTP checks.

The key address command was:

```bash
sudo nmcli connection modify converter-machine-eth0 \
  ipv4.addresses 10.10.10.1/24 connection.autoconnect yes
sudo nmcli connection up converter-machine-eth0
```

The service unit is the repository file
`firmware/esp32p4_eth/pi/xytheta-esp32p4-ota.service`, installed at
`/etc/systemd/system/xytheta-esp32p4-ota.service`.

## Results

The wired profile reports `10.10.10.1/24`, `connection.autoconnect=yes`, and
no default route. The default route remains through Wi-Fi, so adding the wired
plotter network did not change general Internet routing. SSH management
remained available throughout the address change.

The service is `enabled` and `active`, with its only listener:

```text
10.10.10.1:8080
```

The published release matches the workstation-signed final production
artifacts:

```text
binary:   737,888 bytes
SHA-256:  753b7f0b52ddeb0ce3693fc808326264512cd0fef3c4693c143194f8234deaf5
manifest SHA-256:
          af79a72db0c35075c28ec5d20e842a8b5786d78cb4bbd103b815f3d9aaeca9d9
```

After both `systemctl restart` and a full PI reboot:

```text
enabled=enabled
active=active
listen=10.10.10.1:8080
manifest HTTP 200
binary HTTP 200, 737,888 bytes
RP23CNC 10.10.10.2: 1/1 reply
```

The first post-reboot automated wait window was shorter than the PI's Wi-Fi
reassociation time and reported the host unavailable. A further 20-second
observation showed mDNS, Wi-Fi, and Tailscale restored; the post-reboot checks
above then passed with uptime reported as zero minutes. This was startup
latency, not a persistent service failure.

## Difficulties and corrective actions

- The first HTTP request from the PI returned 404 because the release files
  had been installed at the root of
  `/var/lib/xytheta-esp32p4-ota/`, while the fixed firmware URL includes the
  `/xytheta-esp32p4/` path segment. The files were moved into that
  subdirectory, and the repository installation commands were corrected.
- The inherited NetworkManager profile had `connection.autoconnect=no`.
  Although the active connection survived a service restart, it would not
  have been guaranteed after a PI power cycle. Autoconnect was enabled and a
  real reboot verified the wired address and OTA service returned.

## Remaining acceptance

The PI4 server is ready, but the ESP32 remained on its laptop bench link. Move
it to the plotter switch's PoE port, disconnect USB-C power, and verify from
the PI4:

```bash
curl -fsS http://10.10.10.3/health
curl -fsS -X POST http://10.10.10.3/ota/check
curl -fsS http://10.10.10.3/ota/status
```

The currently published 0.1.1 version equals the running version, so that
first production-path check should report up-to-date without rewriting a
slot. A subsequent signed newer release can then verify a real PI4-hosted
download and reboot, followed by a deliberate bad-image rollback test.
