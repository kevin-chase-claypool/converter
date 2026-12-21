# Lab Note: 2026-12-21 - Wireless real-transport read-only qualification

## Objective

Deploy the current Sender release to RPI4-HMI, switch from the mock probe to
the real grblHAL Telnet transport, and verify fresh controller observation
from Windows over the tailnet without granting motion authority.

## Configuration

- Windows reaches RPI4-HMI through Tailscale.
- Pi `eth0` is `10.10.10.10/24`; RP23CNC is `10.10.10.2:23`.
- Deployed release:
  `ed3a7601-dirty-20261221214123`.
- OTA archive SHA-256:
  `e3b049f2ea886c244ad1e9313d79e5cff0bf079f7465549c3ac6c6e885e1df02`.
- Environment backup:
  `/etc/converter-v2/sender.env.bak-transport-20261221T214157Z`.
- The dirty release suffix reflects only pre-existing unrelated untracked
  workspace paths; no tracked source change was omitted.

## Code, commands, and configuration used

Deployment from the clean tracked milestone:

```powershell
.\v2\tools\deploy-rpi4-sender.ps1 `
  -RemoteHost rpi4-hmi.tail9c7564.ts.net `
  -User rpi `
  -IdentityFile "$env:USERPROFILE\.ssh\xytheta_hmi_deploy_ed25519" `
  -AllowDirty
```

After the mock/no-authority health check passed, the root-owned environment
was backed up and updated to:

```text
Sender__ControllerTransport__Enabled=true
Sender__ControllerTransport__EnableHardwareAuthority=false
Sender__ControllerTransport__EnableRuntimeControls=false
Sender__ControllerTransport__EnableCommissioningActions=false
Sender__ControllerTransport__ExpectedAssertedInputPinFlags=ZA
Sender__ControllerProbe__Enabled=false
```

The bearer token and all unrelated environment settings were preserved.
No RP23CNC setting, wiring, or controller state was written.

## Results

- The Pi service is `active`.
- Active symlink:
  `/opt/converter-v2/sender-releases/ed3a7601-dirty-20261221214123`.
- Pi-local `/healthz` reported:
  - `serviceMode: grblhal-telnet`
  - `hasHardwareAuthority: false`
  - `controllerState: Idle`
  - `canStartMotion: false`
  - `canUseRuntimeControls: false`
  - `canRunCommissioningActions: false`
  - controller probe mode `grblhal-telnet-controller`, enabled, connected
  - fresh Idle state at `MPos: 0,0,0,0`, `lastError: null`.
- Windows then requested
  `https://rpi4-hmi.tail9c7564.ts.net:8443/healthz` over the tailnet and
  received the same `grblhal-telnet` connected, fresh Idle, zero-authority
  status.

## Difficulties and corrective actions

- The installer's immediate post-restart curl printed one connection-refused
  line while the new process was starting; the installer health loop then
  passed and the service remained active and healthy.
- The installed OTA and token-rotation scripts still required
  `serviceMode:"mock"`, so they would reject a valid real-transport
  read-only deployment. Both local scripts were updated to accept either
  `mock` or `grblhal-telnet` while still requiring
  `hasHardwareAuthority:false`; `bash -n` passed for both.

## Interpretation

The complete wireless path works for observation and settings access:
Windows -> Tailscale HTTPS -> Pi Sender -> isolated Ethernet -> RP23CNC.
The Sender owns the single controller connection and reports fresh Idle
telemetry while `ZA` is accepted only as the configured exact input baseline.

This is not a motion qualification. Hardware authority, runtime controls, and
commissioning remain false, so no job, G-code, macro, or actuator command can
be emitted through this deployment.

## Decisions and next action

Keep the deployment read-only. A motion test requires a separate environment
change enabling hardware authority and commissioning, physical confirmation
that the bed and travel envelope are clear, the operator ready at the E-stop,
and acknowledgement that the current `$21=1` hard-limit setting with asserted
Z/A inputs remains the selected configuration.

## Related records

- Change note:
  [`RPSW-20261221-006`](../../changes/rp23cnc-software/2026/2026-12-21-deploy-real-transport-readonly.md)
- Sender transport:
  [`2026-12-21-opt-in-real-grblhal-controller-transport.md`](../../changes/rp23cnc-software/2026/2026-12-21-opt-in-real-grblhal-controller-transport.md)
- Deployment boundary:
  [`v2/deploy/rpi4/README.md`](../../../v2/deploy/rpi4/README.md)
