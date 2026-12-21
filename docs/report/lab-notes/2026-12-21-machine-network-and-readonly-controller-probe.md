# Lab Note: 2026-12-21 - Isolated machine network and read-only RP23CNC probe

## Objective

Verify the newly installed isolated machine Ethernet switch, bring up the Pi
`eth0` machine-network profile, confirm RP23CNC reachability, and enable the
sender's read-only grblHAL status probe without granting motion authority.

## Configuration

- Hardware: RP23CNC, Raspberry Pi4 HMI, powered Ethernet switch; RP23CNC and
  Pi are connected to the switch. The ESP32-P4 camera was not connected or
  tested.
- Pi management path: Wi-Fi `wlan0`, `192.168.7.188/22`, default route via
  `192.168.4.1`; Tailscale remains the Windows management path.
- Pi machine path: `converter-machine-eth0`, `eth0`, `10.10.10.10/24`, no
  gateway/DNS/default route, IPv6/link-local disabled, `autoconnect=false`.
- RP23CNC: `10.10.10.2/24`, MAC `00:08:dc:12:34:56`, Telnet port `23`.
- Sender: deployed mock-only `ConverterV2.Sender.Service`, release path
  `/opt/converter-v2/sender-releases/13a49f33-dirty-20261217193816`.
- Probe settings: `Sender__ControllerProbe__Enabled=true`; all other probe
  values use defaults (`10.10.10.2:23`, 500 ms polling, 2 s stale threshold).
- Sender environment backup:
  `/etc/converter-v2/sender.env.bak-probe-20261221T205508Z`.

## Code, commands, and configuration used

Read-only network checks and profile activation on the Pi:

```bash
cat /sys/class/net/eth0/carrier
cat /sys/class/net/eth0/operstate
nmcli -t -f NAME,UUID,TYPE,DEVICE,STATE,AUTOCONNECT connection show
nmcli -t -f GENERAL.STATE,GENERAL.CONNECTION,IP4.ADDRESS device show eth0
nmcli -s connection show converter-machine-eth0
sudo -n nmcli connection up converter-machine-eth0
ip -brief addr show eth0
ip route
ping -c 3 -W 1 10.10.10.2
ip neigh show dev eth0
```

Direct read-only grblHAL check before enabling the sender probe:

```python
import socket, time
s = socket.create_connection(("10.10.10.2", 23), 3)
s.settimeout(1.5)
time.sleep(0.3)
s.sendall(b"?")
time.sleep(0.5)
print(repr(s.recv(4096)))
s.close()
```

Probe enablement and sender restart:

```bash
sudo -n cp -a /etc/converter-v2/sender.env \
  /etc/converter-v2/sender.env.bak-probe-$(date -u +%Y%m%dT%H%M%SZ)
printf '\nSender__ControllerProbe__Enabled=true\n' |
  sudo -n tee -a /etc/converter-v2/sender.env >/dev/null
sudo -n systemctl restart converter-v2-sender.service
systemctl is-active converter-v2-sender.service
```

## Procedure

1. Query NetworkManager and Linux link state on the Pi.
2. Confirm `eth0` has carrier but the staged profile is inactive.
3. Inspect the profile to verify the isolated static address and route rules.
4. Activate `converter-machine-eth0` without changing Wi-Fi.
5. Verify the Pi address, route, controller ping, and neighbor entry.
6. Open TCP `10.10.10.2:23`, send only the grblHAL real-time status query `?`,
   and record the response.
7. Confirm the sender has no active job, back up its environment file, enable
   only the read-only controller probe, and restart the sender.
8. Read the HMI-proxied sender status and verify probe freshness and state.

## Results

- Before activation, `/sys/class/net/eth0/carrier` was `1`, operstate was `up`,
  but NetworkManager reported `GENERAL.STATE:30 (disconnected)` and no address.
- `converter-machine-eth0` activated successfully.
- `eth0` became `UP` with `10.10.10.10/24`.
- The only default route remained Wi-Fi via `192.168.4.1`; the only new route
  was `10.10.10.0/24 dev eth0`.
- Ping to `10.10.10.2`: 3/3 replies, 0% loss, RTT `0.675/0.437/0.312 ms`
  (min/avg/max); neighbor MAC `00:08:dc:12:34:56` was `REACHABLE`.
- Direct TCP `?` response:

```text
\r\nGrblHAL 1.1f ['$' or '$HELP' for help]\r\n
<Idle|MPos:0.000,0.000,0.000,0.000|Bf:100,1023|FS:0,0|Pn:ZAP|Ov:100,100,100|A:|TLR:0|SD:1>\r\n
```

- After sender restart, `converter-v2-sender.service` was active.
- HMI-proxied `/api/sender/status` reported:
  - `serviceMode: mock`
  - `hasHardwareAuthority: false`
  - `canStartMotion: false`
  - `controllerProbe.enabled: true`
  - `controllerProbe.connectionState: Connected`
  - `controllerProbe.controllerState: Idle`
  - `controllerProbe.isFresh: true`
  - `machinePosition: X=0, Y=0, Z=0, A=0`
  - `lastError: null`

## Difficulties and corrective actions

- `eth0` had carrier while NetworkManager left the staged profile inactive.
  Activating `converter-machine-eth0` corrected the address and route without
  disturbing Wi-Fi or Tailscale.
- The first remote inline command attempt was mangled by local PowerShell and
  remote shell quoting before execution. Reissuing it as a here-string over SSH
  stdin applied the intended environment change.
- The post-change remote `curl` check failed because the PowerShell here-string
  retained a trailing carriage return in the URL; the sender itself was active.
  Rechecking through the Windows HMI HTTPS endpoint returned valid JSON.
- The direct controller status reported raw input field `Pn:ZAP`. Its physical
  meaning and whether it is expected at idle have not yet been verified.

## Interpretation

The physical switch, Pi `eth0`, and RP23CNC Ethernet path are operational at
sub-millisecond ping latency. The sender can now continuously observe fresh
grblHAL Idle and machine-position data through its existing read-only probe.
This is telemetry only: the sender still uses the mock job transport and cannot
stream G-code or execute macros.

## Decisions and next action

Keep the HMI/Windows runtime read-only until a real controller transport and
authoritative safety/completion provider replace the mock boundary. Confirm the
meaning of `Pn:ZAP` and review the physical safety setup before any supervised
`G65 P113` Home & Register test. The next software action is to implement and
test the real controller-session transport against `FakeGrblHalController`
before attempting physical motion.

## Related records

- Change note:
  [`HW-20261221-001`](../../changes/hardware/2026/2026-12-21-machine-network-and-readonly-probe.md)
- Engineering log:
  [`elog-20261221-machine-network-probe`](../../project/ENGINEERING_LOG.md#elog-20261221-machine-network-probe)
- Interface contract:
  [`SENDER_SUPERVISOR_API.md`](../../integration/SENDER_SUPERVISOR_API.md)
- Machine network:
  [`MACHINE_NETWORK.md`](../../integration/MACHINE_NETWORK.md)
