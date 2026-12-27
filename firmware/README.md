# Firmware - machine controller + pen pressure

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [V2 directory](../docs/GUIDE.md) · [Lab notes](../docs/BENCH.md)

Runs on the machine side, fully separate from the host `software/`. Two
independent subsystems:

Primary RP23CNC hardware and board-support reference:
[`phil-barrett/RP23CNC`](https://github.com/phil-barrett/RP23CNC).
Current motion-controller tasks are maintained in
[`../docs/project/ROADMAP.md`](../docs/project/ROADMAP.md).

The 2026-12-21 read-only controller capture mapped Z-min to GPIO 4 and A-min
to GPIO 3. Steady `Pn:ZA` was already present during successful historical
X/Y homing, and `$1=25`, `$37=10`, and `$21=1` remain the operator's
intentional tooth-skip mitigation selection rather than accidental drift.
After the full plot completed, the live idle readback verified the requested
motion reduction as `$120=420`, `$121=255`, and `$123=4500`. Preserve these
values and record the loaded before/after result. See
[`2026-12-21-controller-input-map-and-settings-readback.md`](../docs/report/lab-notes/2026-12-21-controller-input-map-and-settings-readback.md).

| Folder | Role | Target |
|---|---|---|
| [`grblhal/`](grblhal/) | Motion control - parses the host G-code and drives the X/Y/A steppers | RP23CNC / RP23U5XBB running grblHAL on RP2350 |
| [`pen_pressure/`](pen_pressure/) | Closed-loop pen contact-force control, calibration fixtures, and TMAG5273 magnetic sensing | Toolhead-mounted SparkFun Pro Micro RP2350 |

## Why this split

Writing a G-code parser plus acceleration-aware motion planner from scratch is
the hard 80% of plotter firmware. **grblHAL already does it** and has an
RP2040/RP2350 port, so motion is configuration, not new code. The selected
motion controller is the RP23CNC / RP23U5XBB 5-axis grblHAL controller with the
Ethernet adapter. The pen-pressure loop is a distinct real-time concern. Its
controller placement is now accepted: a separate SparkFun Pro Micro RP2350 on
the toolhead owns force control and TMAG5273 sensing so those workloads remain
isolated from grblHAL motion timing. See
[`../docs/decisions/ADR-002-toolhead-placement.md`](../docs/decisions/ADR-002-toolhead-placement.md).

## Integration contract

```text
host .gcode -> grblHAL on RP23CNC: X/Y/A motion, spindle/tool output state
                                          |
                                          +-> pen-pressure MCU
                                          M3 = ENGAGE (resume force loop, seek paper)
                                          M5 = PEN_CLEAR (release paper, add clearance pulse)
```

- **Selected controller** - RP23CNC / RP23U5XBB with Ethernet adapter. Use its
  X/Y/A step-dir outputs, opto-isolated limit inputs for homing, and
  spindle-enable or another suitable digital output for the pen-pressure
  ENGAGE/LIFT signal. The spindle-enable output is active-high by default,
  which is inverted from the toolhead's active-low optocoupler input, so the
  controller sets `$16=1` (invert spindle enable); `M3` then engages and `M5`
  lifts (F-05, 2026-09-23). See
  [`grblhal/config/machine-settings.md`](grblhal/config/machine-settings.md).
- **`A` is motor-shaft degrees** - the host already applied the measured 12.0332:1 pulley
  ratio. Configure grblHAL's A steps-per-unit as *motor steps per degree*; do
  **not** reapply the ratio. Or set `Theta ratio = 1` in the host and own the
  ratio here. Pick exactly one place.
- **Settle handshake** - fixed `G4` dwells remain the default. The optional
  controller-resident `P115.macro` instead observes GP27/`PRB` after M3/M5:
  it requires a new inactive-to-active completion edge, then returns only when
  contact-ready or pen-clear is proven. Its finite timeout raises error 39
  before the following motion block; an opt-in recover mode can instead lift
  the pen (`M5`) and continue on a long print. The converter enables this
  acknowledgement path by default; fixed `G4` dwells remain the fallback when
  it is disabled. Normal `M5` ends at the load-cell release threshold plus the
  current 200 ms calibrated clearance pulse; it does not travel to
  the distant `LIFT_HOME` switch. `P115` and the toolhead GP27 output are
  enabled once F-08, force, and clearance commissioning pass; F-05A passed on
  2026-09-29, and the converter enables the option by default.
  To keep the inactive-to-active edge observable, the toolhead now holds GP27
  inactive for a guaranteed 50 ms on every M3/M5 transition
  (`GP27_TRANSITION_LOW_MS`) and
  holds the published contact-ready level through the hold loop's bounded
  corrections (release after 500 ms beyond the 20 g relief bound,
  `CONTACT_READY_LOST_MS`), so the level cannot chatter in `HOLD_FORCE`.
- **Pen full retract and park** - the end of a saved program requests the
  toolhead's full retract to the GP2 lift-home switch by asserting the already
  installed Aux0/GP28 arm (`M65 P0`), waits the toolhead's own 3.0 s
  `BOOT_LIFT_TIME_MS` retract bound, releases it (`M64 P0`), and then parks off
  the bed with a `G53 G0` machine-coordinate move. The controller file
  `macros/P116.macro` exposes the same sequence as a manual ioSender button
  (`PEN UP + PARK` -> `G65 P116`) for taking paper off between runs; it proves
  the normal M5 clearance with `P115`, then runs `G65 P111` to home X/Y before
  the park. The home is required, not optional: a `G53` park on an unhomed
  controller has no frame to park in and travels the full commanded distance
  from an unknown position, which drove the gantry into the `-Y` end on
  2026-09-30. The converter's program-end park inherits that precondition from
  the `G65 P113` that precedes every run.
- **Homing and bed registration** - X/Y physical switches establish machine
  coordinates. A controller-resident `P100.macro` then uses the existing
  Aux0/GP28 arm and GP27/U3 return to capture a full center-magnet raster,
  compute an area centroid, register G54 X0/Y0, and scan the outer magnet twice
  to register G54 A0. The Pro Micro supplies only readiness and thresholded
  magnetic state; it never claims one threshold edge is the center. Send `M5`
  and verify the toolhead is retracted before any homing or scan. The verified
  production entry point is `G65 P113`: its unified wrapper performs the safe
  pen clear and dwell, the one physical X/Y `$H`, and then `G65 P100 Q0`.
  Completion of P113 is sufficient pre-start home, registration, and
  pen-clear evidence for printing; P116 remains the optional P115-confirmed
  GP2 full-retract and off-bed park service action.
  Q3/Q4 remain locked. See
  [`grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md`](grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md).
  Two named constants, `#<axis_center_correction_x>` and `_y`, move the
  registered origin onto the bed's true rotation axis before the G54 write:
  the centre magnet is not guaranteed to sit exactly on that axis, and a
  constant error there displaces every drawing. As of 2026-11-24 the
  correction is `+1.30` mm X and `+1.51` mm Y. From the prior `2.30 / 0.31`
  source frame, this moves the parked pen 1.0 mm west and 1.2 mm north. The
  operator requested this correction after another `HOME + REGISTER` result.
  Macro validation passed. Controller deployment could not be performed on
  2026-11-24 because ports 21 and 23 on `10.10.10.2` were unreachable. Direct
  Ethernet connectivity was restored on 2026-11-26 with host
  `10.10.10.100/24` and controller `10.10.10.2`; the updated macro still needs
  upload, and the physical repeat check remains pending. The
  quantitative calibration is
   `samples/gcode/rotation-center-calibration.gcode` after `G65 P113`: its
   12-station balanced lattice repeats controls and 90/180/270 pairs across
   the bed, and `tools/fit_rotation_center.py` reads the companion CSV,
   subtracts the known pair baseline and mean control bias, then converts the
   measurements into replacement P100 constants. Its residual distinguishes a
   pure centre offset from station-dependent bed plane/runout, which the two
   constants cannot correct.
   The quicker accept/reject test remains
   `samples/gcode/center-registration-check.gcode`, or a magnet directly
   under the lifted pen that stays centred while the bed rotates. That quick
   check passed on 2026-10-01 with the earlier `+1.25` mm X value; the
   operator confirmed the 2026-10-14 values park on the magnet, but the
   quantitative rotation acceptance is only partial: the 2026-10-23
   dense 12-station sheet has a 1.421 mm A=0 Y spread across positions and a
   0.385 mm RMS centre-model residual, so P100 remains unchanged while bed
   plane/runout is separated. A second photo reproduced the spatial spread and
   the 0.37 mm RMS residual. See the M-12 lab notes under
   `docs/report/lab-notes/`. See
   `RPSW-20261014-001` and
   [`grblhal/macros/README.md`](grblhal/macros/README.md).
- **Candidate probe capture** - the 2026-09-10/11 motor-inert candidate
  proved direct and actual GP27/U3 `PRB` transitions, A-axis G38 capture, and
  the automated non-motion `G65 P100 Q1` readiness/release handshake.
  GP27/U3 is assigned to `PROBE SIG` with `$6=1`. The old `P100 Q2` branch
  proved that `$H` works from an SD macro, but Q5 subsequently revealed that
  grblHAL streams every `$H` in P100 even inside false O-word branches. P100
  now contains no `$H`; `G65 P111` owns the one intentional X/Y home before
Q5. The bounded Q5 center-magnet raster passed, placing TMAG at
`MPos:-232.013,-218.775`; it leaves G54/A unchanged. P112 now stages the
outer-index survey at G53 X `-10.5` mm (about 2.2 mm inboard of the measured
radius to clear the X home pull-off) without writing G54. Three installed
two-footprint surveys (4331.818 / 4331.930 / 4332.153) measure 4331.97 A
motor degrees per bed turn, so its bounded spacing gate is `4332 +/- 10`.
The revised installed P112 run completed
and parked at its pass-two center `MPos:-10.500,-218.363,A8610.084` without a
G54 write; the operator visually confirmed the index magnet centered beneath
the TMAG chip. With the toolhead still at that verified position, the operator
issued `G10 L20 P1 A0`; `$#` then reported `G54` A offset `17281.142`, proving
the current physical index is G54 A0 with no motion. Q0/Q3/Q4, coordinate
semantics, and normal-status timing gates remain closed before production use.
Q5 now uses a 5 mm row pitch and a requested 2000 mm/min G38 feed. The
smaller pitch doubles the number of 100 mm rows, so it improves sampling
density while the doubled requested line rate keeps total scan time comparable.
The installed X/Y motion limits were read live through ioSender on 2026-12-16:
`$110=$111=8000 mm/min`, `$120=600 mm/s^2`, and `$121=500 mm/s^2`. At operator
request all four were reduced by 30% to `$110=$111=5600 mm/min`,
`$120=420 mm/s^2`, and `$121=350 mm/s^2` for a tooth-skipping diagnostic;
ioSender Reload confirmed the new live values. A-axis motion limits were not
changed. Treat the reduced X/Y values as the current diagnostic setting until
the tooth-skip result is reviewed.

The repeatable cyan registration drift was subsequently resolved by changing
only `$1` from `25` to `255`, with `$37` still `0`. `$1=25` disabled the
stepper drivers about 25 ms after each contour stop; cyan's 2,066 loaded
M3/M5 and P115 waits then allowed unpowered carriage creep to accumulate into
a ~5 mm negative machine-Y displacement. With `$1=255`, all stepper outputs
stay enabled during those waits and cyan drew directly over yellow.
Continuous holding current increases X/Y/Z/A heat; monitor motor and driver
temperature. Do not combine `$1=255` with a selective `$37` mask.

The manual magnetic G54 frame is now physically verified. A final Q5 returned
TMAG to `MPos:-232.125,-218.325,A17281.142`; the stationary
`G10 L20 P1 X0 Y-29.4892` write produced
`G54:-232.126,-188.835,0.000,17281.142`. `G54 G0 X0 Y0` then placed the pen
tip exactly at the center magnet by visual inspection. This replaces both
temporary G54 references, but it does not unlock P100 Q0/Q3/Q4.

## Status

The RP23CNC grblHAL baseline now boots over native USB: F-01 passed on
2026-08-14 with the RP23U5XBB board target, four-axis XYZA build, W5500, and
SD/Ymodem support. Installed TB6600 signal response and unloaded X/Y/A motion
bring-up have since been partially commissioned: A M-01/M-02/M-04/M-05 and
X/Y M-01/M-02 checks passed for their documented scopes. The Y M-03 check
measured exactly 100 mm at `$101=80.000000`; the current owner-caliper-verified
X setting is `$100=80.00000`. X/Y physical homing then passed single-axis and
repeated combined tests using the east/south NC switches, with Z/A excluded.
The guarded X/Y software envelope is enabled at `$130=455.000` mm and
`$131=446.000` mm with `$20=$40=1` and hard limits disabled (`$21=0`);
controlled boundary-rejection testing remains open. Pen-free G54 magnetic
registration is hardware-verified through P113, including on the production
integrated toolhead build with the magnetic commissioning gate enabled
(`RPSW-20260924-001`, 2026-09-24); pen-loaded behavior remains open.
For guarded pen-free commissioning, the operator manually established a
temporary pen-corrected G54 X/Y reference from the center magnet on 2026-09-06;
the measured `sensor_to_pen` vector is `(0.000, -30.100)` mm. After the
guarded Y envelope changed the homed machine frame, that reference was
refreshed at `MPos:-232.900,-191.200`; the operator also chose a temporary G54
`A0` reference for a pen-free converter run, which returned exactly to its
references. This is not P100 or magnetic A registration and must be overwritten
before production drawing.
A dual-core toolhead implementation now exists at
[`pen_pressure/pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino`](pen_pressure/pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino)
for integrated control of the DRV8833, CS1238, TMAG5273, and M3/M5 command
input. Core 0 owns pressure/safety and Core 1 owns magnetic acquisition and the
two-phase readiness/scan handshake. CS1238 acquisition is suspended while the
verified-lifted magnetic mode is active. With the PC817C module, GP29 M3/M5 and GP28 `HOME_ARM`
inputs are externally pulled HIGH and optocoupler assertions pull them LOW;
the integrated sketch is configured for that active-low interface. F-05/E-18
must still establish the RP23CNC ENA/Aux0 state mapping. Compile-time safety
gates deliberately prevent uncommissioned actuator and magnetic operation.
The separate normally-open `LIFT_HOME` microswitch is installed from GP2 to
local `TOOL_GND`; the integrated firmware configures it as an active-low
pull-up input and reports it through native USB and GP20/GP21 service UART.
The service interface uses Arduino-Pico `Serial2` (hardware UART1), and the
integrated firmware prints its service-UART-ready line before other
initialization. Its telemetry writer does not require a complete record to fit
in the UART FIFO, so GP20 telemetry is not silently suppressed.
The one-shot `p` snapshot and the `v` stream also report `last_seek_travel`: the
travel of the most recent M3 contact seek in fine-pulse equivalents (10 ms
coarse pulses count as two). That single number is what makes the machine's
existing M3 seek usable as a bed-height probe - a host walks the bed, runs one
M3 per point, and reads how far the pen had to move from its M5 clearance to
touch the surface. `tools/bed_mesh_probe.py` drives that loop for the
Klipper-style bed mesh; it is a host-side service tool and adds no controller
or wiring requirement.
The current supervised bench source uses GP2 as the full-retract origin for a
single bounded M3 descend (10 ms DOWN pulses while far from the paper, then
5 ms pulses once force rises above about 1 g, each with the full 300 ms settle
near contact). It enters `HOLD_FORCE` at the lower edge of the 40 g target band,
and its moving-average hold loop uses individual 5 ms corrective pulses only
outside the 25–55 g band—never a continuous motor command; after normal M5, it
retains the short 100 ms M3 path. T-01G repeatability and T-02/T-01J powered
seek qualification remain open, so keep the RP23CNC M3/M5 harness disconnected
during initial seek validation and retain access to the toolhead power cutoff.
Smaller Arduino sketches also exist for safer bring-up, including a GP2/GP20
LIFT_HOME UART-only diagnostic with no motor-related pin activity:
[`pen_pressure/bench_motor_command/bench_motor_command.ino`](pen_pressure/bench_motor_command/bench_motor_command.ino)
tests only GP29 and the DRV8833, and
[`pen_pressure/bench_sensors/bench_sensors.ino`](pen_pressure/bench_sensors/bench_sensors.ino)
tests only the historical HX711 and TMAG5273 paths.
The prior powered pen-tip HX711 diagnostic remains available only as historical
evidence at
[`pen_pressure/e07b_hx711_actuator_steps/e07b_hx711_actuator_steps.ino`](pen_pressure/e07b_hx711_actuator_steps/e07b_hx711_actuator_steps.ino).
It uses a 3.3 V USB-to-TTL service adapter on GP20/GP21 rather than the Pro
Micro USB-C port, and limits every actuator command to one short step followed
by DRV8833 sleep. Its `r` command performs one bounded 12-down/12-up trace at
fixed 10 ms pulses, sampling HX711 after each motion so a short scale video can
be reconciled with the serial trace without a human round trip per point. This
is a temporary bench/service interface, not part of the normal plotter control
path. It must not be used to calibrate the CS1238.
The native-USB, motor-inert
[`pen_pressure/e07c_cs1238_sensor_bringup/e07c_cs1238_sensor_bringup.ino`](pen_pressure/e07c_cs1238_sensor_bringup/e07c_cs1238_sensor_bringup.ino).
characterizes the received ADC at 40/640/1280 SPS. The integrated controller
now has the matching CS1238 source backend, but all calibration and motion
gates remain false until E-07C/E-08C/E-09C evidence and a separately bounded
actuator-response test are accepted.
Use [`../docs/project/ROADMAP.md`](../docs/project/ROADMAP.md) for active
work, [`grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md`](grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md)
for P100 design/commissioning, and
[`../docs/testing/TEST_PLAN.md`](../docs/testing/TEST_PLAN.md) for acceptance
conditions.
