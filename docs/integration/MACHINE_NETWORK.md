# Isolated Machine Ethernet Network

## Current state

RPI4-HMI is managed over Wi-Fi. The switch and machine link are installed.
After the storm power-down, `eth0` reported carrier but NetworkManager left the
manual profile inactive, as designed by `autoconnect=false`. On 2026-12-22 the
profile was brought up without changing its settings: `eth0` reports
`10.10.10.10/24`, `10.10.10.2` routes through `eth0`, and the default route
remained on Wi-Fi. The controller became reachable at `10.10.10.2:23`.

During the final Device/HMI verification the Pi rebooted. Its runtime
NetworkManager profile came back as `10.10.10.1/24` with `autoconnect=yes`;
the repository profile remains `10.10.10.10/24` with `autoconnect=false`.
That runtime change was not made by the deployment. The controller ARP entry
was reachable, but its Telnet listener accepted TCP and reset before sending a
grblHAL banner, leaving Sender `Disconnected`. The owner should confirm whether
the `.1` / autoconnect change was intentional before changing or relying on
either profile. The repository profile still requires deliberate activation
after reboot until this discrepancy is reconciled.

One staged NetworkManager profile exists:

```text
converter-machine-eth0
uuid 4142d4fd-38d7-40df-9d8d-863b6acd6b46
eth0  10.10.10.10/24
autoconnect=false
```

The source-controlled profile is
[`../../hmi/deploy/networkmanager/converter-machine-eth0.nmconnection`](../../hmi/deploy/networkmanager/converter-machine-eth0.nmconnection).

## Address plan

| Device | Address | Purpose |
|---|---|---|
| RP23CNC/grblHAL | `10.10.10.2/24` | Controller HTTP/Telnet |
| Pi4 `eth0` | `10.10.10.10/24` | Machine-side host |
| ESP32-P4 camera | `10.10.10.20/24` | Control port 80 and MJPEG port 81 |
| Windows adapter | `10.10.10.100/24` | Optional commissioning access |

There is no gateway on this subnet. Wi-Fi remains the default-route, DNS, SSH,
internet, and Tailscale path.

## Staged profile contract

- manual `10.10.10.10/24`;
- no gateway;
- no DNS;
- `ipv4.never-default=true`;
- `ipv4.ignore-auto-dns=true`;
- IPv4 link-local disabled;
- IPv6 disabled;
- `autoconnect=false`.

The DHCP `netplan-eth0` profile and its generated Netplan file were removed
after Ethernet-only backup. The static profile remained inactive through
NetworkManager reload and Netplan generation.

## Physical activation sequence

Perform only with the switch installed and a confirmed Wi-Fi SSH session:

```bash
nmcli device status
nmcli connection show converter-machine-eth0
sudo nmcli connection up converter-machine-eth0
ip -brief address show eth0
ip route show default
ip route get 10.10.10.2
ip route get 10.10.10.20
```

Required observations:

- Wi-Fi SSH remains connected throughout.
- `eth0` is up with `10.10.10.10/24` and no IPv6 address.
- a connected `10.10.10.0/24` route appears;
- the default route remains via Wi-Fi;
- no DNS changes appear;
- `10.10.10.2` resolves through `eth0`, not the Wi-Fi gateway.

Do not set `autoconnect=true` until manual activation, addressing, routes, and
the physical switch topology pass. A later intentional step may enable it for
unattended boot.

## Rollback

Bring down only the machine profile:

```bash
sudo nmcli connection down converter-machine-eth0
nmcli device status
ip route show default
systemctl is-active ssh NetworkManager
```

The previous Ethernet DHCP configuration is backed up at:

```text
/var/backups/converter-v2/networkmanager/20261212-netplan-eth0-before-static.yaml
/var/backups/converter-v2/networkmanager/20261212-netplan-eth0-before-static.txt
```

Both are `0600 root:root`. Do not restore DHCP unless deliberately reversing
this architecture.

## Related

- [`ADR-029`](../decisions/ADR-029-isolated-machine-ethernet-profile.md)
- [`INTERFACES.md`](INTERFACES.md)
- [`CAMERA_DEVICE_API.md`](CAMERA_DEVICE_API.md)
- [`hmi/README.md`](../../hmi/README.md)
