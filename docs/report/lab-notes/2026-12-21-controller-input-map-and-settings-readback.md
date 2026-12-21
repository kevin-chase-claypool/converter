# Lab Note: 2026-12-21 - RP23CNC input map and live settings readback

## Objective

Resolve the active `Z` and `A` letters observed in controller `Pn:` status and
capture the current motion configuration before any commissioning motion.

## Configuration

- RP23CNC / RP23U5XBB V1.01 at `10.10.10.2:23`, reached from the Pi at
  `10.10.10.10/24`.
- Operator physical state: no pen installed; carriage and probe path
  physically clear.
- Operator report: the current motion-setting changes were made intentionally
  after the earlier settings produced tooth skipping.
- The Pi sender was stopped temporarily so this diagnostic owned the only
  controller connection.
- Query transport: direct TCP from the Pi using the documented deploy key
  `C:\Users\jacks\.ssh\xytheta_hmi_deploy_ed25519`.

## Code, commands, and configuration used

The diagnostic socket read the grblHAL banner, then sent only these read-only
queries, one at a time:

```text
$I
$$
$pins
?
```

No G-code, macro, reset, setting write, or motion command was sent.

## Results

### Build and input map

`$I` reported:

```text
[VER:1.1f.20260908:]
[AXS:4:XYZA]
[SIGNALS:HSEP]
[BOARD:RP23U5XBB]
[DRIVER:RP2350@150MHz]
```

`$pins` mapped the inputs as:

```text
[PIN:7,Probe]
[PIN:6,X limit min]
[PIN:5,Y limit min]
[PIN:4,Z limit min]
[PIN:3,A limit min]
```

The corresponding live input settings were `$5=0` (limit inputs not
inverted), `$18=0` (limit pull-ups enabled), and `$21=1` (hard limits
enabled). Status remained:

```text
<Idle|MPos:0.000,0.000,0.000,0.000|Bf:100,1022|FS:0,0|Pn:ZAP|Ov:100,100,100>
```

This matches historical bench records that repeatedly showed `Pn:ZA` as the
steady baseline. The successful 2026-09-06 X/Y physical homing cycle finished
with `Pn:ZA|H:1,3`, and the 2026-09-29 F-05A clear-ready capture showed
`Pn:ZAP`. Those runs establish that the board has historically asserted both
unused limit letters while X/Y homing and probe operation still functioned.
They do not establish the electrical cause or prove that leaving hard-limit
alarms enabled with those inputs asserted is safe for a new motion.

### Operator-selected live motion settings

The full `$$` response was compared with the earlier machine-settings record.
Most motion and network settings matched, including `$103`, `$110`, `$111`,
`$113`, `$120`, `$123`, `$376=1`, and `$701=0`. The live values that differ
from the earlier record were:

| Setting | Live 2026-12-21 | Documented current state |
|---|---:|---|
| `$1` | `25` | `255`, operator-verified on 2026-12-17 |
| `$37` | `10` | `0` |
| `$21` | `1` | `0` in the recorded homing/limits table |
| `$121` | `300.000` | `350.000` after the 2026-12-16 reduction |

The operator confirmed these values are intentional tooth-skip mitigation
settings, not accidental drift or a failed restore. They are the current
operator-selected baseline and must not be automatically reverted. The earlier
`$1=25` configuration produced a repeatable approximately 5 mm cyan
registration shift under one loaded print, so this combination still needs a
controlled loaded before/after result before it is promoted as
production-qualified.

## Difficulties and corrective actions

- A first remote wrapper let Python consume the remaining shell input. It sent
  no controller query; the restart trap restored the sender.
- The next PowerShell here-string had CRLF line endings, which corrupted the
  final service-name argument and left the sender inactive. It was explicitly
  restarted and verified active in mock/read-only mode.
- Windows `Test-NetConnection 10.10.10.2` failed because the Windows Wi-Fi
  interface is not on the isolated controller subnet. The Pi-local query path
  succeeded and is the current supported diagnostic route.

## Interpretation

`Pn:ZA` is a long-standing pre-existing board/input condition, not a new fault
created by the Ethernet switch or the sender's probe. Because prior successful
X/Y homing ran with hard limits disabled and the current controller reports
hard limits enabled, the historical result does not by itself authorize a new
motion with the present settings.

The current motion configuration is an intentional operator tuning selection
following observed tooth skipping. It remains a candidate configuration until
the tooth-skip result is recorded and the earlier loaded-creep regression is
checked.

## Decisions and next action

Preserve the operator-selected settings and keep the sender and controller
read-only. Do not restore older `$$` values or run a macro from this
diagnostic.

The next steps are to record the tooth-skip before/after evidence, decide
whether exact `Pn:ZA` is an accepted permanent board baseline and how hard
limits should handle it, then configure the sender for that exact baseline
before a supervised `P113` test.

## Related records

- Change note:
  [`RPSW-20261221-004`](../../changes/rp23cnc-software/2026/2026-12-21-record-controller-input-map-and-selected-motion-settings.md)
- Earlier X/Y homing:
  [`2026-09-06-m-07-xy-physical-homing.md`](2026-09-06-m-07-xy-physical-homing.md)
- Probe handshake baseline:
  [`2026-09-29-f-05a-gp27-prb-acknowledgement-pass.md`](2026-09-29-f-05a-gp27-prb-acknowledgement-pass.md)
- Current settings:
  [`machine-settings.md`](../../../firmware/grblhal/config/machine-settings.md)
