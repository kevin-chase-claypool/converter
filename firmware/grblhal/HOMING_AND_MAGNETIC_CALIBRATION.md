# Homing and Magnetic Registration

This is the implemented, commissioning-gated design. Source code exists, but
the magnetic motion modes remain locked until the named electrical and motion
tests provide measured constants. Do not set either commissioning lock to true
merely to make the macro run.

## Ownership and references

- RP23CNC/grblHAL owns X/Y/A motion, physical X/Y homing, probe-coordinate
  capture, centroid arithmetic, work-coordinate registration, and aborts.
- The toolhead SparkFun Pro Micro RP2350 owns pen lift/pressure control and the
  TMAG5273. There is no separate RP2040 adapter.
- X/Y limit switches establish machine coordinates only. The center magnet
  establishes the bed's actual G54 X0/Y0 after physical homing.
- The outer magnet establishes G54 A0. A commands remain motor-shaft degrees;
  one bed revolution measures 4331.97 A degrees (12.0332:1).

### Temporary manual XY reference

For guarded pen-free commissioning only, a manually aligned G54 reference may
temporarily replace a stale work offset after X/Y home. On 2026-09-06 the
operator aligned the installed TMAG and pen axis to the same center magnet and
measured `sensor_to_pen = (0.000, -30.100)` mm (`pen - TMAG`). After the
2026-09-07 conservative Y envelope was enabled, the homed machine frame
changed; the manually centered pen axis was therefore refreshed at
`MPos:-232.900,-191.200` with `G10 L20 P1 X0 Y0`. The operator also used a
temporary visual G54 `A0` reference for pen-free testing. Those historical
references have now been replaced by the 2026-09-11 magnetic registration
evidence below; do not restore them.

The controller macro is [`macros/P100.macro`](macros/P100.macro). It is invoked
from ioSender with `G65 P100 Q<mode>` after the file is copied to the RP23CNC
filesystem and the candidate build passes F-08.

The current axis-center correction is X `+1.30 mm`, Y `+1.51 mm`. It was
updated on 2026-11-24 after another `HOME + REGISTER` result required the
registered pen to move 1.0 mm west and 1.2 mm north from the prior
`2.30 / 0.31` source frame. Macro validation passed, but controller deployment
could not be performed because ports 21 and 23 on `10.10.10.2` were
unreachable on 2026-11-24. The direct Ethernet link was restored on
2026-11-26; the updated macro still requires upload, and a repeat `G65 P113`
center-magnet check remains pending.

| Mode | Purpose | Current availability |
|---:|---|---|
| `Q0` | Full registration after physical X/Y home: center raster, two-pass A index, deferred G54 writes, pen-center park | Hardware-verified through `G65 P113` |
| `Q1` | Toolhead readiness handshake only | Motor-inert machine-verified on 2026-09-11; no motion |
| `Q2` | Compatibility stop | Retired: use `G65 P111` for the one physical X/Y `$H`. `$H` system commands inside P100's false O-word branches executed during Q5. Homing configuration omits A/Z. |
| `Q3` | Center raster and G54 X/Y registration | Locked |
| `Q4` | Outer-magnet A scan and G54 A registration | Locked |
| `Q5` | Automatic center-magnet survey | Source-enabled; requires prior P111. Stops at TMAG centroid without changing G54/A. |

`P112` is a separate outer-index survey, not a P100 mode. It requires fresh
P111 followed immediately by a successful Q5, then moves the TMAG +X from the
verified center to G53 X `-10.5` mm. The measured `223.675804` mm radius would
cross the X `-10` mm home pull-off bound, so this remains about 2.2 mm inboard
on the same +X line. It captures two A footprints and stops at their second-pass
averaged center without changing G54. It accepts center-to-center spacing within
`4332 +/- 10` A motor degrees: three installed two-footprint observations
measured `4331.818`, `4331.930` and `4332.153` degrees, a repeatable
11.97-degree deviation from the nominal 4320. It is the
non-registering M-09 capture stage. The revised installed run completed and
trimmed to pass-two center `MPos:-10.500,-218.363,A8610.084` without changing
G54. The operator visually confirmed the index magnet centered beneath the
TMAG chip at that stop. With the toolhead stationary there, `G10 L20 P1 A0`
stored G54 A offset `17281.142`, so the physical index is now G54 A0; Q4
remains locked for separate automated-registration review.

The same final Q5 survey then returned the TMAG to the calculated center at
`MPos:-232.125,-218.325,A17281.142`. At that stationary TMAG location the
operator issued `G10 L20 P1 X0 Y-29.4892`, producing
`G54:-232.126,-188.835,0.000,17281.142`. The subsequent
`G54 G0 X0 Y0` moved the pen north by the measured 29.4892 mm TMAG-to-pen
offset and the operator visually verified the pen tip exactly centered on the
center magnet. Thus the active G54 now means pen-at-center at X0/Y0 and
magnetic index at A0. This is verified manual registration evidence; automated
The stale combined A path has been replaced with the verified P111/Q5/P112
sequence inside P100 Q0. Q3/Q4 remain locked as separate diagnostic modes.

The production ioSender button sends the verified unified `G65 P113` command.
P113 performs M5 and its settle dwell, owns the one physical X/Y `$H`, then
calls P100 Q0. `$H` must remain outside P100 because grblHAL streams system
commands even in false O-word branches. Q0 uses the verified Q5 center survey
and P112 index-survey values, defers G54 writes until both pass, then parks the
pen at G54 X0/Y0 with G54 A0 at the outer index.

The first combined Q0 run completed without alarm. It registered at
`MPos:-232.800,-190.025,A8661.609` with G54 work offset
`-232.801,-190.025,A8661.497`; the remaining 0.112 A motor-degree display
delta is half the 0.225-degree controller step resolution. The operator
visually confirmed the parked pen tip perfectly centered on the center magnet.
Q0 now uses F30 only for its final 2 mm TMAG centroid approach; the long return
from the outer index to center uses the verified 1500 mm/min X/Y travel rate.

On 2026-09-24 the same full P113 path was re-verified on the **production**
integrated toolhead firmware, with `MAGNETIC_CALIBRATION_VALID = true` and the
toolhead stream reporting `commission=[dir:1 pressure:1 lift:0 mag:1]`. Q0
completed the raster, centroid approach, outer two-footprint survey, and both
deferred G54 writes with no alarm. Recorded values: center centroid
`MPos:-232.138,-219.475`; G54 work offset `-232.136,-189.980,0.000,5649.193`;
outer A footprints `1264.951/1369.576` and `5597.106/5701.281`, giving a
center-to-center spacing of `4331.930` A motor degrees against the
`4320 +/- 15` gate in force at the time (now the measured `4332 +/- 10`). The A
spacing reproduced the earlier `4331.818` measurement
to within 0.112 A motor degrees, and the X centroid reproduced to 0.013 mm. The
operator confirmed the parked pen tip perfectly centered over the center
magnet, so the automated registration now carries the same physical acceptance
the 2026-09-11 manual reference had. Full record:
`docs/report/lab-notes/2026-09-24-e-18-m-08-p113-integrated-registration.md`
and change note `RPSW-20260924-001`.

Two weaknesses surfaced in that session and remain open. An earlier attempt
faulted at exactly `MAG_MAX_ARM_TIME_MS` (300000 ms) after the scan armed,
because the raster needed roughly 172 s just to reach the magnet - the arm
watchdog, not a Q0 validation, was the abort. Separately, the A spacing gate
consumed 79.5% of its `+/- 15` degree budget on both recorded runs, leaving
about 3 degrees of margin before `P100 A index spacing validation failed`.

### Candidate Q3 rectangle

On 2026-09-11, the operator jogged the TMAG sensor to the four corners of a
100 mm square around the center magnet. The G54 DRO corners were X `-47.100`
to `52.900` and Y `-74.800` to `25.200`. With the verified
`G54:-232.900,-191.200` offset, P100 records the equivalent G53 machine
rectangle as X `-280.000` to `-180.000` and Y `-266.000` to `-166.000`.
It is inside the proven X `-455..0` and Y `-446..0` envelope. These are
candidate bounds only: Q3 stays locked until row pitch, scan feed, and the
first supervised raster plan are reviewed.

The current Q5 survey parameters are 5.000 mm row pitch and a requested
2000.000 mm/min feed. That gives 21 rows across the 100 mm square; it doubles
the requested line rate while retaining comparable total scan duration. The
installed `$110/$111=1500` mm/min maximum rates have not been raised, so a
separate loaded X/Y rate test is required before 2000 mm/min can be claimed as
an achieved physical rate. The current candidate `pen - TMAG` vector is
`(0.000, -29.4892)` mm: the pen is 1.160992 in directly south of the TMAG. This is distinct from
the historical temporary G54 manual-alignment measurement; neither
`#<commissioned>` nor `#<sensor_to_pen_offset_valid>` has been released.

### Planned interchangeable-tool preflight

Before a tool change can be considered automatically safe, the P100 `Q0`
sequence needs a commissioning-gated toolhead preflight: `LIFT_HOME`, a
RAM-only no-contact load-cell baseline, limited-force seek to the actual paper,
normal M5 `PEN_CLEAR`, and stable clear-band verification. This is deliberately
not implemented in the present macro: the existing M3/M5 signal plus fixed
dwell does not yet provide an acknowledgement that lets grblHAL safely wait
for the local force result. Until that interface is implemented and T-01J
passes, the operator must run the equivalent guarded tool check and must not
assume a shared pen-tip height.

## Intended P113 / P100 Q0 data movement

This is the target commissioning-gated order. It records which controller owns
each decision and which existing signal carries the result. The present macro
does not yet implement the GP2-verified home wait or the per-run touch check.
The interactive companion is [`../../docs/p100-data-movement.html`](../../docs/p100-data-movement.html).

### 1. Start command: host to motion controller

```text
ioSender -- G65 P113 --> RP23CNC/grblHAL -- G65 P100 Q0 --> registration
```

P113 performs the safe pen-clear/dwell and physical X/Y home, then P100 begins
locally on RP23CNC. Pen-force samples do not travel to the host.
Successful completion is accepted by the Sender as pre-start home,
registration, and pen-clear evidence. P116 is an optional P115-confirmed full
retract and off-bed park action, not a prerequisite for starting a print.

### 2. Toolhead home: motion controller and Pro Micro

```text
RP23CNC GP28 -- home/ready request --> Pro Micro
Pro Micro GP2 <-- upper LIFT_HOME switch
Pro Micro GP27 -- LIFT_HOME verified --> RP23CNC
```

P100 first requests a safe M5 state and then requests the toolhead-ready
phase. The Pro Micro owns N20 motion, waits for GP2 (including the guarded
release/retrigger branch if already pressed), captures its RAM-only no-contact
baseline, and asserts GP27 only after successful `LIFT_HOME`. P100 waits for
that reply with a timeout; it does not substitute a fixed dwell for the switch
result.

### 3. Machine home: RP23CNC only

```text
RP23CNC -- $H --> X/Y motors and X/Y physical switches
```

The grblHAL homing cycle establishes gantry coordinates. The Pro Micro does
not participate in X/Y homing.

### 4. Magnetic registration: motion controller and Pro Micro

```text
RP23CNC GP28 -- magnetic-scan request --> Pro Micro
TMAG5273 ------ magnetic field samples --> Pro Micro
Pro Micro GP27 -- magnetic active/inactive --> RP23CNC
```

The second GP28 phase changes GP27 from the home-ready reply into the one-bit
magnetic state. RP23CNC performs the center raster and outer-A scans, captures
their edge coordinates, validates the geometry, and sets G54 `X0 Y0 A0`.

### 5. Per-run pen touch check: motion controller and Pro Micro

```text
RP23CNC M3 -- GP29 --> Pro Micro       request guarded contact seek
HX711/load cell --------> Pro Micro    contact/release force samples
RP23CNC M5 -- GP29 --> Pro Micro       request normal PEN_CLEAR
```

For every P100 run, the Pro Micro will seek the current paper at limited force,
reject overforce or missing contact, then run normal M5 release plus the
clearance pulse. The toolhead must return a pass/fail result through the
existing GP28/GP27 request/reply path before P100 proceeds. The exact third
request/reply phase is TBD; it is a protocol definition, not a new wire or
RP23CNC pin.

### 6. Ready state

```text
P100 --> G54 X0 Y0 A0
toolhead --> PEN_CLEAR
RP23CNC --> ready to stream drawing G-code
```

Any missing home-ready acknowledgement, failed touch check, force fault,
magnetic-handshake failure, invalid magnetic footprint, or invalid A spacing
aborts P100 and leaves plotting disabled.

## Existing three-signal interface

No additional moving-harness conductor is required.

| Controller path | Pro Micro pin | Meaning during this sequence |
|---|---:|---|
| Spindle ENA through U1 | GP29 | `M5` requests lift; `M3` is forbidden during a magnetic scan |
| Aux0 through U2 | GP28 | Two-phase magnetic arm/readiness command; during normal print a single assertion requests a full retract to GP2 |
| GP27 through U3 to candidate `PRB` | GP27 | Readiness acknowledgement first, then thresholded magnetic state |

The two-phase handshake prevents the first threshold crossing from being
mistaken for a computed center:

1. RP23CNC issues `M65 P0` while the toolhead is safe and lifted.
2. GP27 asserts only as a readiness acknowledgement.
3. RP23CNC verifies it, issues `M64 P0`, and verifies GP27 releases.
4. RP23CNC issues `M65 P0` a second time. GP27 now represents only the
   thresholded TMAG footprint during G38 moves.
5. RP23CNC issues `M64 P0` on success or any handled abort.

The 2026-09-10 direct and actual-path F-08 stages passed, so the existing blue
GP27/U3 return was moved from `LIMA` to `PRB`; this was a controller-end
retermination, not a new drag-chain wire. It does not unlock macro modes.

### GP27 normal-print-status guardrail

The same isolated GP27/U3 conductor is reserved for a possible later
contact/clear acknowledgement during normal drawing. This does not alter the
two-phase P100 protocol: while GP28 is active or the magnetic controller is
not `DISARMED`, magnetic logic exclusively owns GP27. On a new GP28 assertion,
firmware forces GP27 inactive for an initial conservative 20 ms before
publishing the first readiness ACK, ensuring that a previously active
normal-print status cannot be mistaken for a P100 reply. F-08 must validate
that interval at the selected controller input.

Outside P100, firmware can assert GP27 only after a commissioned stable-force
window (`M3`) or a commissioned proven-clear state (`M5`). The source now has
the controller-resident `P115.macro`: `Q1` requires GP27 to clear then assert
for each new M3/M5 completion, while `Q0` accepts an already-clear program
opening. It has 0.50 s stale-state and 5.00 s completion bounds and faults
with error 39 before later motion. P115 observes GP27 and dwells only; the
opt-in `W2` recover mode additionally may issue one `M5` fail-safe lift. To
make that stale-state release phase reliable, the toolhead holds GP27
inactive for a guaranteed `GP27_TRANSITION_LOW_MS` (50 ms) on every M3/M5
command edge, so the inactive-then-active completion edge is always observable
even when the physical pen move is instantaneous (e.g. an M5 that starts from
the GP2 lift switch).

While disarmed, an Aux0/GP28 assertion with the pen off GP2 is interpreted as
an end-of-print full-retract request: Core 0 drives `LIFTING` until the GP2
lift-home switch asserts, then re-asserts GP27 clear-ready. The converter emits
`M65 P0` / `G65 P115 Q0` / `M64 P0` after the final M5 so the program waits for
that acknowledgement before parking the gantry.

The output gate and converter option remain false by default, so this revision
does not change P100 behavior or live drawing. Enabling them requires F-08
polarity/endpoint evidence, E-07C/E-08C/E-09C sensor evidence, T-01H clearance
evidence, and a motor-inert P115 `PRB` assert/release/timeout test followed by
a guarded M3/M5 motion test.

## Toolhead dual-core behavior

The integrated Arduino-Pico firmware uses the RP2350's two cores:

| Core | Responsibility |
|---|---|
| Core 0 | GP29 command, CS1238 acquisition, lift/seek/force states, DRV8833 control, faults, USB diagnostics, and watchdog feed |
| Core 1 | TMAG5273 sampling, baseline and hysteresis, GP28 handshake, GP27 output, and magnetic timeout |

Shared status is fixed-size atomic data. During magnetic readiness and scan,
Core 0 requires a verified lifted state and powers down/suspends the CS1238;
pen-pressure measurement is unnecessary while the pen is up. Core 0 feeds the
hardware watchdog only while Core 1's heartbeat is fresh. A reset, stale core,
sensor failure, unsafe pressure state, M3 request during scan, or timeout
suppresses GP27 and leaves the actuator in its safe path.

The compile-time gates in
[`../pen_pressure/pro_micro_rp2350_toolhead/toolhead_config.h`](../pen_pressure/pro_micro_rp2350_toolhead/toolhead_config.h)
gate the installed direction, lift reference, force values, and magnetic
thresholds. `ACTUATOR_DIRECTION_VALID` and `PRESSURE_CALIBRATION_VALID` are
true. `MAGNETIC_CALIBRATION_VALID` was set true on 2026-09-24 (RPSW-20260924-001)
so the integrated firmware can run the E-18/M-08 verification; that run is still
pending, so the magnetic path is not yet released. `LIFT_REFERENCE_VALID`
(T-02) and `PEN_CLEAR_VALID` (T-01H) remain false; the arm therefore still
depends on a LIFTED pen with an active LIFT_HOME switch at run time.

## Center raster and centroid

After physical X/Y homing, P100 scans equal-pitch X chords in a bounded
serpentine raster. Each row records an inactive-to-active entry with `G38.3`
and an active-to-inactive exit with `G38.5`. The footprint width and midpoint
are:

```text
width_i = abs(exit_i - entry_i)
mid_x_i = (entry_i + exit_i) / 2
```

For equal Y pitch, the area-centroid approximation is:

```text
Xc = sum(mid_x_i * width_i) / sum(width_i)
Yc = sum(row_y_i * width_i) / sum(width_i)
```

For an editable diagram of the scan, chord measurements, and centroid
calculation, see
[`../../samples/svg/center-magnet-raster-math.svg`](../../samples/svg/center-magnet-raster-math.svg).

The macro rejects too few hit rows, zero area, implausible chord widths,
multiple chords on one row, missing releases, and a centroid outside the scan
bounds. It then performs the deliberately named **Centroid Approach and
Registration Pass**: approach from a fixed direction, move slowly to the
computed centroid, and set G54 X0/Y0 with `G10 L20`.

### Mandatory TMAG-to-pen XY compensation

The TMAG sensing point and pen tip are not coincident. Before Q0 or Q3 can run,
P100 requires a separate `sensor_to_pen_offset_valid` gate in addition to the
general commissioning gate. Record the installed vector in the macro as:

```text
sensor_to_pen_x = pen_X - TMAG_X
sensor_to_pen_y = pen_Y - TMAG_Y
```

At the TMAG centroid P100 assigns those values to the current G54 coordinate.
Its later `G54 G0 X0 Y0` move therefore brings the **pen**, not the TMAG, to bed
center. This correction belongs in P100; do not apply it again in the converter.

This is why GP27 never claims that one threshold edge is the center. It carries
only a one-bit sensor state; grblHAL records all coordinates and computes the
centroid after the full raster.

## Outer-magnet registration

At the commissioned outer radius, P100 rotates A in one direction and records
two entry/exit pairs. It validates each footprint width and requires the two
centers to be separated by the measured 4332 A motor degrees (`4332 +/- 10`).
It averages the equivalent index observations, approaches from the same
direction, and sets
G54 A0 with `G10 L20`.

The center raster must run before the A scan because the sensor is positioned
at the outer radius relative to the newly registered bed center.

## Required controller candidate

The unchanged baseline build has probe support disabled. The candidate recipe
[`config/homing-candidate.md`](config/homing-candidate.md) enables probe support,
NGC parameters, and expressions. It was flashed and passed the direct/actual
PRB A-axis G38 stages on 2026-09-10; it does not yet certify macro execution or
magnetic registration motion.

F-08 must prove, on the exact build:

- `PRB` idle/asserted polarity and reporting;
- `G38.3` entry and `G38.5` release capture on X;
- the probe parameter/coordinate values used by the macro;
- filesystem `G65 P100` execution with no `$H` present, plus isolated
  filesystem `G65 P111` X/Y `$H` behavior;
- A-axis G38 acceptance and `#5064` reporting;
- G53/G54 and `G10 L20` semantics for XYZA;
- safe handling of a probe state that remains active between entry and exit.

Run the direct-input motorless stage first, then the GP27/U3 isolated path.
Only after both pass may the existing return be reterminated from `LIMA` to
`PRB` and documented as installed wiring.

## Commissioning sequence

1. Complete toolhead direction, lift, HX711, and magnetic calibration tests.
2. Complete F-08 with TB6600 signal leads and motors disconnected. For the
   GP27/U3 stage before the replacement actuator is qualified, flash only
   [`../pen_pressure/p100_handshake_test/p100_handshake_test.ino`](../pen_pressure/p100_handshake_test/p100_handshake_test.ino).
   It implements the exact two-phase arm/acknowledgement/threshold protocol
   while leaving every actuator-related pin untouched. It is sufficient for
   `P100 Q1` and the isolated-path portion of F-08, but cannot authorize a
   magnetic motion scan or replace the production toolhead firmware.
3. Build and archive the accepted candidate; do not overwrite the known-good
   baseline UF2.
4. `Q1` and the old isolated Q2 X/Y home stage passed on 2026-09-11. P111 now
   owns the physical-home command because `$H` cannot safely reside in P100.
   Next,
   establish safe bounded scan coordinates, then
   bounded low-speed `Q3`, then `Q4`.
5. Install measured scan bounds, pitch, feeds, threshold, hysteresis,
   **sensor-to-pen XY offset**, outer radius, tolerances, and timeouts with
   dated evidence.
6. Set both firmware and macro commissioning gates only after their respective
   acceptance tests pass.
7. Run `Q0` repeatedly without a pen before creating the ioSender button.

Any missing edge, extra footprint, spacing error, sensor fault, unsafe lift
state, grblHAL alarm, or timeout invalidates that run. Keep the pen lifted,
preserve the diagnostic output, and require operator inspection before retry.
