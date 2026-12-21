# Lab Note: 2026-12-21 - Removed-pen probe and input-flag interpretation

## Objective

Determine whether the active `P` flag in raw `Pn:ZAP` represents an unsafe
toolhead condition when the carriage has no pen and is physically clear, and
separate that observation from the unexplained `Z` and `A` flags.

## Configuration

- RP23CNC at `10.10.10.2:23`, Pi `eth0` at `10.10.10.10/24`, deployed sender
  still in mock/read-only-probe mode.
- Operator physical state: no pen installed in the carriage; carriage and
  probe path physically clear of the bed.
- Windows reaches the Pi through Tailscale and the documented deploy key
  `C:\Users\jacks\.ssh\xytheta_hmi_deploy_ed25519`. Windows cannot reach
  `10.10.10.2` directly because its active route is Wi-Fi.

## Code, commands, and configuration used

Read-only SSH reachability check using the explicit deploy key:

```powershell
ssh -o BatchMode=yes -i "$env:USERPROFILE\.ssh\xytheta_hmi_deploy_ed25519" `
  rpi@rpi4-hmi.tail9c7564.ts.net `
  "systemctl is-active converter-v2-sender.service; ip -brief addr show eth0"
```

A Pi-local Python socket opened `10.10.10.2:23`, read the banner, sent only the
grblHAL real-time status query `?`, printed the raw response, and closed.
No G-code, macro, reset, configuration write, or motion command was sent.

## Results

- `eth0` was `UP` at `10.10.10.10/24`.
- The raw controller response was:

```text
<Idle|MPos:0.000,0.000,0.000,0.000|Bf:100,1023|FS:0,0|Pn:ZAP|Ov:100,100,100>
```

- `P` remained active with no pen installed and the carriage confirmed clear.
- `Z` and `A` also remained active.
- The deployed sender was found `failed (timeout)` after an earlier stop
  operation: it received SIGTERM, logged shutdown, did not exit before the
  systemd timeout, and was killed after about 16 s. It was restarted and
  returned active in mock/read-only-probe mode with fresh Idle telemetry and
  `hasHardwareAuthority=false`.

## Interpretation

The installed toolhead deliberately asserts GP27 through U3 to RP23CNC `PRB`
for both `CONTACT_READY` during M3 and `CLEAR_READY` after M5. With no pen in
the carriage and the mechanism physically clear, active `P` is consistent
with the normal clear-ready assertion and is not evidence of contact or
clearance failure by itself.

The single `P` bit cannot distinguish contact-ready from clear-ready. Exact
`G65 P115` completion after M5 remains the controller-side proof of
pen-clear, and the sender's P116 evidence path still requires that result.

Active `Z` and `A` are separate from probe `P`. There is no configured Z
homing axis and no installed A limit sensor, so their assertion remains an
unresolved input-state question and continues to block commissioning.

## Decisions and next action

Exclude only the normal probe letter `P` from the sender's blocking input-flag
calculation. Continue to reject every other active `Pn:` letter, including
the live `Z` and `A`, so current hardware still cannot start commissioning.

No wiring, controller setting, transport deployment, or motion authority was
changed. Next, determine why the unused Z/A limit inputs read active and clear
or formally account for them before enabling P113/P116.

## Related records

- Change note:
  [`RPSW-20261221-003`](../../changes/rp23cnc-software/2026/2026-12-21-accept-normal-clear-probe-flag.md)
- Prior probe/commissioning change:
  [`RPSW-20261221-002`](../../changes/rp23cnc-software/2026/2026-12-21-controller-bound-commissioning-safety-evidence.md)
- Initial controller probe:
  [`HW-20261221-001`](../../changes/hardware/2026/2026-12-21-machine-network-and-readonly-probe.md)
- Interface contract:
  [`SENDER_SUPERVISOR_API.md`](../../integration/SENDER_SUPERVISOR_API.md)
