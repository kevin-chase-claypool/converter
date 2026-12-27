# Pen pressure control

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Main directory](../../docs/GUIDE.md) · [Lab notes](../../docs/BENCH.md)

[Force-control strategy](#force-control-strategy) · [RP2350 implementation](#sparkfun-pro-micro-rp2350-dual-core-implementation) · [Open verification](#open-verification)

Independent closed-loop control of pen contact force, on its own MCU. Driven by
the grblHAL spindle-enable line as a **mode override**, not a position command.

## Current contract and behavior source

`M3` requests contact seek and force hold; `M5` requests normal `PEN_CLEAR`.
The converter uses the controller-side `P115` acknowledgement path by default:
after each M3/M5 transition it requires GP27/PRB to release and then reassert,
so the next drawing move cannot use a stale ready level. A fixed `G4` dwell is
the opt-out fallback when the handshake is disabled; `Pen up ms` is the fallback
wait and does not set the toolhead's physical clearance.

[`CONTROL_STRATEGY.md`](CONTROL_STRATEGY.md) is the authoritative behavior
document for state transitions, force thresholds, per-tool preflight, profile
persistence, and tuning policy. This README owns current firmware status,
implemented pin assignments, staged sketches, and commissioning gates.

## Open verification

The upstream D36V50F6 6 V supply gate (E-14, constant 6.05 V), toolhead
perfboard inspection (E-14B), DRV8833/J2 mapping gate (E-14C), and S7V8F5
logic-rail gate (E-15A) passed on 2026-09-08. E-15 remains separate: it must
measure loaded D36V50F6 current, ripple, and temperature before force-control
work.

- Complete the T-01A through T-01J motor/preload physical-capability sequence
  in [`docs/testing/TEST_PLAN.md`](../../docs/testing/TEST_PLAN.md) before
  choosing travel limits, force limits, LIFT dwell, or correction-pulse bounds.
  T-01A currently establishes an in-housing spring-seat range of 20.37 mm
  unloaded to 1.95 mm at the lower hard endpoint (18.42 mm compression span).
  The 25.00 mm free length establishes 4.63 mm captured preload only; 1.95 mm
  is not spring solid height and is not an approved powered preload limit.
- Do not enable a firmware LIFT_HOME reference until T-01G verifies the planned
  `GP2`/`TOOL_GND` normally-open switch input and separate mechanical
  backstop margin.
- T-01H accepted normal M5 `PEN_CLEAR` at 57 ms on 2026-09-25 (release
  hysteresis, debounce, and clearance all measured). The clearance lift runs
  only *after* the configured near-zero CS1238 release band is stable. The
  pulse is now 200 ms, raised from 130 ms on 2026-11-02 at the owner's
  direction after the previous clearance was still insufficient. At E-09F's
  1.75 mm per 100 ms observation, 200 ms targets about 3.50 mm above the
  release point. The new gap, no-drag behavior, and first-try M3 contact are
  open pending re-measurement. A 2026-10-29 dense calibration sheet still
  showed faint ink on commanded pen-up travel after `M5` and `P115`; the
  installed binary was not captured. Confirm the deployed 200 ms build and
  repeat the 30-cycle no-drag test before accepting the new value.
- Do not enable stored force-control parameters until T-01I proves that the
  accepted profile survives power cycles and that a fresh no-contact baseline
  stays RAM-only.
- Do not allow an interchangeable pen/pencil to plot until T-01J validates its
  contact/release preflight and its selected target-force/clearance settings.
- The installed HX711 failed the required E-07 transfer test and is retained
  only as diagnostic evidence. The selected CS1238 breakout will replace it on
  the same 300 g load cell, in the same two-hole HX711-form-factor footprint.
  It retains GP0→`DT`/`DRDY-DOUT` and GP1→`SCK`; it requires a new driver and
  a measured rate/noise/force-path qualification (E-07C through E-09C) before
  any force threshold or control gain is selected. The earlier NAU7802 purchase
  is retained as a spare, not the active design. This is an occasional
  service-calibration activity, not a scale check required before every print.
- The motor-inert CS1238 bring-up source is now available at
  [`e07c_cs1238_sensor_bringup/e07c_cs1238_sensor_bringup.ino`](e07c_cs1238_sensor_bringup/e07c_cs1238_sensor_bringup.ino).
  It uses native USB `Serial` only, leaves GP2 and GP4--GP7 untouched, and has
  no actuator command path. Before interpreting its output, E-07C must measure
  the *actual connected* load-cell excitation at `E+`--`E-`; some common
  CS1238 breakouts use a TL431-based bridge reference whose stock resistor
  arrangement may be unsuitable for a low-impedance load cell. The exact
  received board determines whether its documented reference modification is
  needed. This is a qualification check, not an approved circuit change.
- E-07D now uses only the Pro Micro and CS1238 with known precision masses.
  GP0/GP1 resume their intended CS1238 `DT`/`SCK` roles. The sensor-only sketch
  retains raw samples for a load/unload fit; its companion Windows program at
  `e07d_cs1238_known_mass_calibration/pc_logger/` guides capture through one
  native-USB COM port and writes raw CSV records plus report figures. It
  records the measured downward motor-mount weight fit separately from its
  explicitly approximate opposite-direction pen-force projection. Pico 2,
  INA101KU, and the instructor reference board are removed from the calibration
  method.
- The E-07B `r` fast-trace method is hardware-validated as a bounded bench
  procedure. A second, correctly clear-started 10 ms trace reached 59.3 g and
  returned to 0.0 g before the scale auto-off timer. It solves the manual
  workflow timing problem, but it also proved the present HX711 value cannot
  serve as pen force: 25.0 g occurred at essentially the same delta as zero
  force, and the HX711 remained strongly loaded after physical release. Do
  **not** enable automatic approach, a target, or a force limit until the
  load-cell force path/signal discrepancy is isolated.
- Complete actuator travel, stall, seek-timeout, and safe-fault testing.
- Normal-print GP27 status and the converter's **Wait for GP27 toolhead ready**
  option are no longer gated on F-05A: installed PRB polarity and `P115`
  timeout behavior passed on 2026-09-29, T-01H proves normal M5 clearance, and
  the CS1238/actuator gates prove truthful contact and clear status. The macro
  itself is bounded and raises controller `error[39]`, and F-05A confirmed both
  the fresh inactive-then-active edge and that a held-high or never-asserting
  level raises that error. The converter enables the handshake by default. See
  the 2026-09-29 F-05A lab note.
- Complete the remaining E-18/F-08 macro and coordinate stages for the Pro
  Micro RP2350 magnetic-output path. The 2026-09-10 motor-inert diagnostic
  passed installed Aux0/U2/GP28, local TMAG scan state, controller-visible PRB
  transitions, and real-magnet A-axis G38 entry/release through GP27/U3.
  `G65 P100 Q1`, parameters/coordinates, and all motion modes remain open.

## Force-control strategy

The target is a slow pulse-based P/PI trim loop. The former approximately
11.93 Hz HX711 result is historical only; select the CS1238 loop cadence from
its measured installed rate and noise, not its advertised maximum rate. The
full rationale, characterization sequence, anti-windup bounds, and rotating-bed policy live in
[`CONTROL_STRATEGY.md`](CONTROL_STRATEGY.md). Do not tune from this README;
choose measured limits only after the named tests pass.

## SparkFun Pro Micro RP2350 dual-core implementation

The integrated separate-MCU bench firmware lives in
[`pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino`](pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino).
It targets the Arduino IDE with the SparkFun Pro Micro RP2350 board selected.

Prototype wiring assumptions mirror `docs/hardware/WIRING_TABLE.md`:

| RP2350 pin | Connection |
|---|---|
| `GP29` / `A3` | M3/M5 command input from PC817C U1. The module has an external 10 kΩ pullup to local 3.3 V; an asserted optocoupler pulls GP29 LOW. |
| `GP27` / `A1` | Conditioned output through U3. During every GP28/P100 state except fully `DISARMED`, it is exclusively the magnetic readiness/threshold state. Only while fully `DISARMED` does it report contact/clear completion to installed `PRB`; normal-print status is enabled. |
| `GP28` / `A2` | Two-phase arm input from PC817C U2. An assertion pulls GP28 LOW: first arm requests readiness ACK, release clears it, second arm exposes threshold state on GP27. During normal print (`DISARMED`, pen not at GP2) the same assertion requests a full retract to the GP2 lift-home switch for end-of-print paper clearance. |
| `GP2` | `LIFT_HOME` normally-open microswitch to local `TOOL_GND`. Firmware uses `INPUT_PULLUP`; the raw pin is HIGH when released and LOW when pressed. Telemetry reports the semantic state as `lift_home=0` released and `lift_home=1` pressed/home. The current implementation reports this in native-USB and GP20/GP21 service-UART telemetry only; it does not yet control motor motion. |
| `GP4` | DRV8833 `IN1` |
| `GP5` | DRV8833 `IN2` |
| `GP6` | Confirmed DRV8833 `EEP` low-true sleep input; drive HIGH to enable |
| `GP7` | Confirmed DRV8833 `ULT` low-true protection/fault output; `INPUT_PULLUP`, LOW is fault |
| `GP0` | CS1238 `DT`/`DRDY-DOUT` (channel A) |
| `GP1` | CS1238 `SCK` |
| Qwiic `GPIO16/GPIO17` | TMAG5273 `SDA/SCL` |

The integrated sketch divides work across the RP2350 cores. Core 0 owns the
pressure state machine, CS1238, DRV8833, GP29, faults, telemetry, and watchdog.
Core 1 owns the TMAG5273, GP28 two-phase arm/readiness handshake, and GP27
output arbitration. Every armed, release-wait, or re-arm P100 state suppresses
normal-print status; Core 1 first forces GP27 inactive for 20 ms before issuing
a fresh magnetic ACK. Only in fully `DISARMED` state can it expose Core 0's
stable-contact or proven-clear status, and only when the explicit gate is
enabled. On every M3/M5 command edge while disarmed, it also holds GP27
inactive for a guaranteed `GP27_TRANSITION_LOW_MS` (50 ms) before reasserting
the ready status, so `P115 Q1` always sees a fresh inactive-then-active edge.
Once contact-ready is published in `HOLD_FORCE`, that level is held through
the hold loop's bounded corrections: it releases only after the filtered force
stays outside the 20 g urgent-relief bound for `CONTACT_READY_LOST_MS`
(500 ms), so neither a single out-of-band conversion nor one correction cycle
can drop it. The 2026-09-29 bench capture showed GP27/`PRB` toggling in
`HOLD_FORCE` before this hysteresis was added; see `RPSW-20260929-001`.
An Aux0/GP28 assertion while disarmed and healthy requests a full retract to
the GP2 lift-home switch (Core 0 drives `LIFTING` until GP2), used for
end-of-print paper clearance. Fixed-size atomics carry status between cores.
During a magnetic scan, a verified lifted state is required and the CS1238 is
powered down because pressure measurement is unnecessary.

The integrated CS1238 backend configures channel A, gain 128, and 640 SPS. It
uses nonblocking `DT`/`DRDY` readiness followed by a CS123x `forceRead()`, then
forms a candidate 16-sample raw moving average. E-09C's 2026-09-22 cap-free
20-point downward-weight repeat supplied staged, signed raw candidates for a
35 g contact, 50 g target, 70 g hard limit, ±5 g target-ready band, and 3 g
clear band. Its fit was 5,038.77 raw/g with `R²=0.999978` and 0.132 g RMS
residual. The selected upward pen-reaction assumption makes force increase as
raw decreases. The earlier pen-cap run is retained as historical raw evidence
only. The one-COM-port calibration application provides an installed-pen
kitchen-scale raw-direction check. By the 2026-09-22 follow-up setting, the
current supervised integrated build uses a 40 g target (201,551 raw) and a
75 g hard-force limit (377,908 raw); its ±15 g target-ready band is therefore
approximately 25–55 g. The target was 45 g / ±15 g until 2026-09-30, when the
operator lowered it to 40 g; a 2026-09-29 38 g / ±10 g trial had already been
rejected, and the same-day ±10 g band was widened back to ±15 g. These are
selected operating settings, not a new fit
of the calibration data. The loop still uses the fresh boot tare and 16-sample
moving average, after the unchanged 100 ms mechanical preload. The 70 g value
remains in the original E-09C calibration record and the separate E-09F
diagnostic sketch; it is not the integrated build's limit. This permits the
supervised test only; production use still requires integrated direction and
installed-pen checks.

For a normal M5 from contact, Core 0 uses `RELEASE_TO_CLEAR`: it retracts only
until the filtered CS1238 residual remains in the configured no-contact band
for the required windows. It then enters `CLEARANCE_LIFT` and continues N20
retraction for `PEN_CLEAR_EXTRA_LIFT_MS` (currently 200 ms), rechecks the clear
band, then stops/sleeps for `PEN_CLEAR_TARE_SETTLE_MS` (currently 300 ms) and
takes a fresh 64-sample clear-state tare before reaching `LIFTED`/possible
`CLEAR_READY`. This resets the unloaded baseline shifted by the clearance
motion before the next M3. At boot or after a
fault reset, the supervised mechanical-preload build drives UP until GP2
asserts, then stops immediately; a 3000 ms timeout faults if GP2 never
asserts. This timeout is a runaway bound, not the ordinary M5 clearance move.
The normal-M5 force-release path remains separately gated pending T-01H.

The supervised `MECHANICAL_PRELOAD_MODE` uses a single bounded descend instead
of the earlier two-touch sequence. M3 steps DOWN in 5 ms pulses with a short
settle while far from the band and the full 300 ms settle within about 10 g of
it, then enters `HOLD_FORCE` once the settled force crosses the lower edge of
the 40 g target band (25 g). When M3 begins at GP2, the
controller first closes the 12 mm gap with 10 ms full-drive pulses; after GP2
releases it takes its clear-of-paper tare, then continues down, switching to
5 ms pulses once the force reads above about 1 g. After a normal M5 it starts
from the fresh clear-state tare. The first warm M3 after boot descends with
5 ms pulses to measure the clearance; later warm M3s traverse most of that
learned distance with 10 ms coarse pulses, then finish with 5 ms pulses. One
coarse pulse is credited as 2 fine pulses (the 10 ms / 5 ms time ratio) and the
coarse budget is rounded to the nearest pulse, leaving a 4-fine-pulse reserve
for the final approach. The learned distance is a moving average of the warm
seek's travel, so it tracks clearance drift; the pre-swap 13:1 ratio was
stiction-dominated, and the pulse widths must be re-measured after the
carriage/bearing swap. The warm coarse phase also stops early if
force rises above about 3 g, a gate set clear of the roughly 1 g M5 clear
residual so a high-residual cycle cannot skip the coarse travel. It
never enters hold from a fixed travel time. The approach is bounded at 100
pulses / 60 seconds and 30 pulses without GP2 releasing; any limit, sensor
loss, or overforce stops/sleeps the driver and enters `FAULT`. The 75 g
hard-force guard is absolute. M5 keeps the 200 ms UP clearance move and stops
at GP2. After an inspected fault, `c` initiates a bounded UP-only recovery to
GP2, latches manual M5, and cannot restart contact seeking until a fresh `e`
command or deliberate `a` return to GP29 control.

GP2 itself changes the installed load-cell preload, so full home is not the
force zero. From GP2, M3 first drives DOWN until GP2 releases, then stops for
one second and takes its 64-sample tare while still clear of paper. Surface
force is ignored until that tare completes. A `p` snapshot at full home may
therefore show `tare_valid=0`; this is expected. Ordinary M5 clearance takes
its own short fresh clear-state tare, so the following normal M3 starts from
that current unloaded baseline rather than a prior-stroke tare.

Once initial contact has been found, `HOLD_FORCE` leaves the driver asleep
inside the calibrated 25–55 g moving-average band. Outside that band it waits
for three same-direction out-of-band observations, 25 ms apart, before one
5 ms UP or DOWN pulse. Both directions share the 250 ms correction cadence.
Every hold pulse stops and sleeps before a fresh later trend can request the
next one. That bounded cadence only provides about 15 ms of drive per second,
so when the held force exceeds the target by `HOLD_URGENT_RELIEF_RAW`
(currently 20 g) the controller instead drives UP continuously, stopping once
the force is back inside the band or after `HOLD_URGENT_RELIEF_MAX_MS`
(200 ms). The trigger sits 5 g beyond the band edge and relief stops at the
band edge, so an ordinary in-band excursion cannot start it. The relief path
is retract-only and cannot increase force. This is the current supervised
anti-hunting behavior, not a production-qualified tuning result.

The 100-pulse limit and the 5 ms/10 ms pulse widths are supervised bench
candidates: the original 160 x 5 ms attempt covered only about 7.5 mm, while
the first 25 ms-only attempt contacted correctly but briefly exceeded the
then-60 g
hard limit after contact. They do not establish a universal per-pen travel
response. T-01J must validate
the seek and clearance with each tool before plotting. The quiet `p` snapshot
reports `home_seek_pulses=<completed>/<limit>` and `warm_ema=<learned travel>`,
`urgent_relief_count=<activations> urgent_relief_ms=<total driving time>`, plus
`cs1238_rejects=<dropped conversions>` and `cs1238_last_reject=<last dropped
raw>`; every `SNAPSHOT`, `FAULT_EVENT`, and `STATE_EVENT` line also carries
`t_ms=<millis>` so pen-up-to-band wall-clock latency can be read directly from
the log. Seek progress, over-force relief activity, and rejected CS1238
conversions can therefore be checked without enabling the scrolling live
stream.

A CS1238 conversion is dropped before it can reach the force filter when it
falls outside the physical plausibility band or sits more than twice the
hard-force delta from the live tare. Isolated glitches are therefore absorbed;
16 consecutive implausible conversions (one full 16-sample filter window,
about 25 ms at 640 SPS) raise a `CS1238 reading implausible` fault so a
persistent sensor failure still stops the machine. Conversions taken while the
motor is actively PWM-driving do not count toward that streak, because motor
drive bit-bangs the GP0/GP1 interface and produces transient glitches rather
than a sensor-health signal. A genuinely dead sensor still faults through the
read-timeout/online path.

The temporary service interface is `Serial2` / hardware UART1 on GP20 (TX) and
GP21 (RX) at 115200 baud. The integrated sketch immediately writes `Theta
toolhead service UART ready` after configuring that interface, before pressure
or magnetic initialization. Native USB `Serial` and UART1 `Serial2` accept the
same one-character commands (`?`, `p`, `v`, `t`, `e`, `l`, `a`, `c`); use
UART1 for runtime control when the external rail is powering the Pro Micro.
Output is quiet by default: startup and pressure-state changes print once, and
entering `FAULT` emits a single detailed record containing the CS1238 raw,
filtered, tare, tare-valid flag, signed and normalized deltas, and active hard
limit. `p` prints one snapshot; `v` toggles
one-second live snapshots on
and off. The telemetry field `mag_samples` is the magnetometer sample counter,
not the CS1238 count. Completed records are written directly to UART; do not
reintroduce an `availableForWrite() >= full_record_length` gate, because the
UART FIFO can be smaller than a complete record and silently suppress output.

The firmware defaults to a safe lift/stop behavior and supports serial
diagnostics. The current supervised bench build enables only the actuator
direction, pressure-calibration, and mechanical-preload gates; lift-reference,
normal-clear, magnetic, and GP27 production gates remain false. Do not install the pen or connect the
RP23CNC M3/M5 line until motor direction, load-cell polarity, and input polarity
are verified on the bench. The integrated sketch is configured for the PC817C
module's active-low GP29/GP28 output; F-05 and E-18 must still verify the
RP23CNC-side ENA and Aux0 state mappings before the controller harness is
connected.

For staged bring-up, use the smaller sketches first. Each Arduino sketch must be
opened from its own folder:

| Sketch | Purpose | Libraries |
|---|---|---|
| [`bench_motor_command/bench_motor_command.ino`](bench_motor_command/bench_motor_command.ino) | Tests only `GP29`, DRV8833 `IN1/IN2`, `EEP`, and `ULT` with manual serial commands and short automatic M3/M5 pulses. | none beyond Arduino core |
| [`e07_hx711_calibration/e07_hx711_calibration.ino`](e07_hx711_calibration/e07_hx711_calibration.ino) | Tests only HX711 raw readings, tare, force sign, and known-mass calibration; keeps the motor driver inactive. | HX711 Arduino Library by Bogdan Necula / bogde |
| [`e07b_hx711_actuator_steps/e07b_hx711_actuator_steps.ino`](e07b_hx711_actuator_steps/e07b_hx711_actuator_steps.ino) | GP20/GP21 `Serial2` service-UART test: single sleeping actuator pulses with pre-enable and during-drive `ULT` fault telemetry, HX711 diagnostics, read-only active-low GP2 `LIFT_HOME` reports, and two meter modes. `r`, after a clear-state `t` tare, runs a bounded 12-down/12-up 10 ms trace with timestamped HX samples and `x` abort. `v` holds logic states without motor motion. `o` holds each OUT1/OUT2 polarity for 30 seconds and is permitted only while both N20 leads are disconnected. | HX711 Arduino Library by Bogdan Necula / bogde |
| [`e07c_cs1238_sensor_bringup/e07c_cs1238_sensor_bringup.ino`](e07c_cs1238_sensor_bringup/e07c_cs1238_sensor_bringup.ino) | E-07C/E-08C native-USB sensor-only CS1238 bring-up. It provides raw sample/tare, 40/640/1280 SPS selection, 60-second Welford RMS-noise windows, and an internal-short diagnostic. It does not configure GP2 or GP4--GP7 and contains no motor, DRV8833, M3/M5, or TMAG code. | CS123x by FMazz97, 1.1.0 |
| [`e07d_cs1238_known_mass_calibration/e07d_cs1238_known_mass_calibration.ino`](e07d_cs1238_known_mass_calibration/e07d_cs1238_known_mass_calibration.ino) | Pro Micro-only E-07D known-mass CS1238 calibration. Its `pc_logger/run_known_mass_calibration.bat` companion opens a one-COM-port Windows capture/fit/graph application. Neither program configures motor, DRV8833, M3/M5, or TMAG pins. | CS123x by FMazz97, 1.1.0; Windows app: pyserial and matplotlib |
| [`e09e_cs1238_pen_scale_pulse/e09e_cs1238_pen_scale_pulse.ino`](e09e_cs1238_pen_scale_pulse/e09e_cs1238_pen_scale_pulse.ino) | Dedicated installed-pen/kitchen-scale direction check after E-09C. Its runtime service link is UART1 (`GP20` TX / `GP21` RX) through the existing 3.3 V USB-to-TTL adapter, with adapter VCC disconnected; USB-C is flash-only while the external toolhead rail is disconnected. Arduino IDE Serial Monitor at 115200 supports immediate `t`, `a`, `d`, `u`, `r`, `x`, `s`, `[`, `]`, and `?` shortcuts: tare, arm, individual supervised 5–100 ms N20 pulses, raw read, stop, one 5 ms pulse plus a 2.5 s settle trace, duration adjustment in 5 ms steps, and help. It checks `ULT`, sleeps after every pulse, and blocks lift when GP2 is pressed. It has no M3/M5, GP27, continuous drive, or automatic force seeking. | CS123x by FMazz97, 1.1.0 |
| [`e09f_cs1238_guarded_force_hold/e09f_cs1238_guarded_force_hold.ino`](e09f_cs1238_guarded_force_hold/e09f_cs1238_guarded_force_hold.ino) | Temporary E-09F supervised automatic test using the E-09C precision-weight profile. After explicit tare/arm, `s` applies at most 30 5 ms corrections per direction with 500 ms settling to seek/hold the 40–60 g raw band for five seconds; `c` releases to the 3 g raw band then applies one explicit 100 ms candidate air-gap pulse. It has 30 s timeout, 70 g raw hard limit, ULT/GP2 checks, and sleeps between pulses. It does not configure GP29/M3/M5, GP27, or magnetic logic. | CS123x by FMazz97, 1.1.0 |
| [`e05_historical_03f6c00/e05_historical_03f6c00.ino`](e05_historical_03f6c00/e05_historical_03f6c00.ino) | Verbatim copy of historical commit `03f6c00` E-05 source: GP7 is driven high as sleep, GP6 is `INPUT_PULLUP` fault, followed by automatic 500 ms first and reverse pulses. Use only as an A/B historical reproduction, with clear travel in both directions. | none beyond Arduino core |
| [`e05_legacy_manual_steps/e05_legacy_manual_steps.ino`](e05_legacy_manual_steps/e05_legacy_manual_steps.ino) | Manual COM8/`Serial2` version of the historical GP7-high / GP6-`INPUT_PULLUP` roles. `u`/`d` use selected 100–1000 ms pulses in 100 ms increments; it never automatically issues a reverse motion. | none beyond Arduino core |
| [`e08_hx711_rate_noise/e08_hx711_rate_noise.ino`](e08_hx711_rate_noise/e08_hx711_rate_noise.ino) | Measures actual stationary HX711 sample rate and raw-count noise in one quiet 15-second UART result; keeps the motor driver inactive. | HX711 Arduino Library by Bogdan Necula / bogde |
| [`e09_tmag5273_verification/e09_tmag5273_verification.ino`](e09_tmag5273_verification/e09_tmag5273_verification.ino) | Verifies TMAG5273 I2C identity, on-demand magnetic vector, and stationary field stability through the intended Qwiic wiring; keeps the motor driver inactive. | SparkFun TMAG5273 Arduino Library |
| [`bench_sensors/bench_sensors.ino`](bench_sensors/bench_sensors.ino) | Tests HX711 raw readings and TMAG5273 Qwiic telemetry without energizing the motor driver. | HX711 and SparkFun TMAG5273 |
| [`p100_handshake_test/p100_handshake_test.ino`](p100_handshake_test/p100_handshake_test.ino) | Motor-inert F-08/E-18 diagnostic for the actual GP28 two-phase arm and GP27 readiness/threshold return. It never configures or writes DRV8833, M3/M5, HX711, or LIFT_HOME pins. | SparkFun TMAG5273 |
| [`t01g_lift_home_uart/t01g_lift_home_uart.ino`](t01g_lift_home_uart/t01g_lift_home_uart.ino) | Motor-safe T-01G diagnostic: reads GP2 with `INPUT_PULLUP` and writes a fixed 115200-baud `lift_home` line only through GP20/GP21 UART1. | none beyond Arduino core |
| [`pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino`](pro_micro_rp2350_toolhead/pro_micro_rp2350_toolhead.ino) | Dual-core integrated pressure/safety and magnetic-readiness/threshold controller for GP29, GP28, GP27, DRV8833, CS1238, and TMAG5273. Its CS1238 threshold/sign placeholders and all motion gates are disabled. | CS123x by FMazz97, 2.0.3; SparkFun TMAG5273 |

Recommended CS1238 bench order: run `e07c_cs1238_sensor_bringup` first, then
the motor-inert `e07d_cs1238_known_mass_calibration` known-mass workflow. The
historical `bench_sensors` sketch remains only for preserving its HX711/TMAG
diagnostic evidence. For F-08/E-18 before the replacement actuator is installed,
`p100_handshake_test` may validate the real
GP28/GP27 handshake with no actuator-related pin activity. It is diagnostic
firmware only: it does not authorize P100 `Q3`/`Q4`, does not establish a safe
lift, and must be replaced with `pro_micro_rp2350_toolhead` before actuator or
production-P100 work. Run `bench_motor_command` with the actuator unloaded,
then flash `pro_micro_rp2350_toolhead` only after the sensor signs, motor
direction, and command polarity are known.

Arduino IDE must use these libraries:

| Library Manager name | Version checked | Purpose |
|---|---:|---|
| `HX711 Arduino Library` by Bogdan Necula / bogde | 0.7.5 | HX711 load-cell ADC |
| `CS123x` by FMazz97 | 2.0.3 | CS1238 load-cell ADC |
| `SparkFun TMAG5273 Arduino Library` | 2.0.0 | TMAG5273 Qwiic Hall sensor |
| `SparkFun Toolkit` | 1.2.0 | Dependency installed by the SparkFun TMAG5273 library |

Historical HX711 sketches require Bogde's `HX711 Arduino Library`; do not
install or select Rob Tillaart's separate `HX711` library for those sketches
because it also provides `HX711.h` and can create an ambiguous include. The
integrated controller instead requires CS123x 2.0.3.
