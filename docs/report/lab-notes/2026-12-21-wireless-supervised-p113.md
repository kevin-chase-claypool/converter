# Lab Note: 2026-12-21 - Wireless supervised P113 HOME + REGISTER

## Objective

Verify that a Windows request over the tailnet can pass through the tailnet
HTTPS endpoint and Pi Sender to execute the real RP23CNC `G65 P113` HOME +
REGISTER macro, then return to no-authority observation without changing the
controller settings selected in ioSender.

## Configuration

- Operator confirmed the bed and travel envelope were clear and that no pen
  was installed; operator was ready at the E-stop.
- RP23CNC live settings were left unchanged: `$1=25`, `$37=10`, `$21=1`,
  `$121=300`, with steady `Pn:ZA` baseline and dynamic probe `P` asserted
  (`Pn:ZAP`).
- Pi sender release:
  `ed3a7601-dirty-20261221214123`.
- Expected asserted non-probe baseline: `ZA`.
- Runtime controls stayed disabled throughout.
- Environment backups:
  - pre-motion:
    `/etc/converter-v2/sender.env.bak-p113-20261221T214431Z`;
  - post-test:
    `/etc/converter-v2/sender.env.bak-postp113-20261221T214747Z`.

## Code, commands, and configuration used

Motion flags were enabled only for the supervised request:

```text
Sender__ControllerTransport__Enabled=true
Sender__ControllerTransport__EnableHardwareAuthority=true
Sender__ControllerTransport__EnableRuntimeControls=false
Sender__ControllerTransport__EnableCommissioningActions=true
Sender__ControllerTransport__ExpectedAssertedInputPinFlags=ZA
Sender__ControllerProbe__Enabled=false
```

The real transport must own the single controller connection. `G65 P113` is
the only motion command sent by the typed `/api/v1/controller/home-register`
route. No G-code, setting write, jog, reset, or arbitrary macro was sent.

The Windows tailnet request used the existing sender bearer token without
printing it:

```text
POST /api/v1/owner/claim
  ownerId = codex-supervised-p113
POST /api/v1/controller/home-register
  Authorization: Bearer <redacted>
  X-Owner-Lease: <redacted>
  X-Commissioning-Confirm: RUN_HOME_AND_REGISTER
```

After completion, the same environment updater restored
`EnableHardwareAuthority=false` and `EnableCommissioningActions=false` while
keeping the real transport enabled for read-only observation.

## Results

- The live tailnet request returned **HTTP 200** after **176.6 seconds**.
- The returned action was `HomeAndRegister`, command `G65 P113`, controller
  state `Idle`.
- The final controller messages included:

```text
[MSG:P100 outer magnet registered as G54 A0]
[MSG:P100 center registered so G54 X0 Y0 is pen-at-center]
[MSG:P100 HOME + REGISTER complete]
[MSG:P113 HOME + REGISTER wrapper complete]
```

- The response also contained the PRB raster and A-registration capture rows,
  ending with the second-pass A capture at `MPos A=8717.860`.
- Fresh post-move observation was connected `Idle` with no error:

```text
MPos X=-229.825 Y=-193.450 Z=0.000 A=8662.959
```

- No controller alarm was reported with the current `$21=1` hard-limit
  setting and steady `ZA` baseline during this P113 cycle.
- After the motion flags were cleared and the service restarted, health
  reported active `grblhal-telnet` observation with
  `hasHardwareAuthority=false`, `canStartMotion=false`,
  `canRunCommissioningActions=false`, and no owner lease, active job, or error.

## Difficulties and corrective actions

None during P113. During command execution the health snapshot showed stale
observation because the single-session transport intentionally held its
command gate while awaiting the controller response; it returned to fresh
Idle immediately after completion.

## Interpretation

The complete wireless control path works for a supervised commissioning
macro:

Windows -> Tailscale HTTPS -> Pi Sender -> isolated Ethernet -> RP23CNC.

The operator-selected ioSender settings were preserved and P113 completed.
This establishes that the steady asserted `ZA` baseline and current `$21=1`
setting did not prevent homing or registration in this run. It does not prove
hard-limit trip behavior, loaded tooth-skip improvement, or production motion
qualification.

P113 ends at pen-at-bed-center and does not establish pen-clear or off-bed
park evidence. Because the service restarted after the test with authority
off, the transport's volatile evidence ledger was cleared by design.

## Decisions and next action

Keep the deployed Sender read-only with no hardware authority. Preserve the
controller settings currently selected in ioSender.

The next supervised commissioning action, if desired, is `G65 P116` PEN UP +
PARK through the same typed route to exercise `P115` clear completion and
off-bed park. That requires re-enabling authority and commissioning for the
single request and again clearing them afterward. Job motion and automatic
completion remain separate, still-gated work.

## Related records

- Change note:
  [`RPSW-20261221-007`](../../changes/rp23cnc-software/2026/2026-12-21-verify-wireless-supervised-p113.md)
- Read-only deployment:
  [`RPSW-20261221-006`](../../changes/rp23cnc-software/2026/2026-12-21-deploy-real-transport-readonly.md)
- Controller settings baseline:
  [`RPSW-20261221-004`](../../changes/rp23cnc-software/2026/2026-12-21-record-controller-input-map-and-selected-motion-settings.md)
- Tactile homing baseline:
  [`2026-09-06-m-07-xy-physical-homing.md`](2026-09-06-m-07-xy-physical-homing.md)
