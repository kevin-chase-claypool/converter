# Test Plan

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [V2 directory](../GUIDE.md) · [Lab notes](../BENCH.md) · [Design decisions](../DECISIONS.md)

[Phase 1 bench worksheet](#phase-1-bench-worksheet) · [Firmware tests](#firmware-tests) · [Motion tests](#motion-tests) · [Toolhead tests](#toolhead-tests) · [Integrated tests](#integrated-tests)

For the recommended dependency and safety order for these tests, see
[`RECOMMENDED_TEST_SEQUENCE.md`](RECOMMENDED_TEST_SEQUENCE.md). This plan
remains the authoritative source for individual test pass conditions and
completion status.

## Rules

- Start with current-limited bench supplies.
- Test one subsystem at a time.
- Keep the pen and mechanics disconnected during initial motor tests.
- For every `E-*` test attempt, create or update a dated lab note using
  [`../report/LAB_NOTE_TEMPLATE.md`](../report/LAB_NOTE_TEMPLATE.md). Record
  the setup, procedure, readings, observed behavior, pass/fail disposition,
  and evidence.
- If code, a command sequence, or a machine configuration is used, include the
  exact version used in a fenced code block in that lab note. A file path or
  verbal description alone is not sufficient test evidence.
- Record every difficulty, failed attempt, unexpected behavior, and corrective
  action that enabled a retry or pass. A failed test is a result; do not tune
  around it without documenting the change.
- Record actual settings, instruments, firmware commit, result, and evidence.
- Promote connection status in `docs/hardware/WIRING_TABLE.md` only after the
  corresponding test passes.

## Phase 1 bench worksheet

| ID | Test | Expected result | Actual result | Evidence |
|---|---|---|---|---|
| E-01 | Confirm each stepper coil pair with ohmmeter | Black/green and red/blue motor-lead pairs | Partial | Owner hand-turn generated-voltage test confirmed all three 17HS15 motors have black/green and red/blue coil pairs on 2026-08-19. Latest wiring plan: X is the sole shielded motor run, with driver-side `A+`/`A-` black/green and `B+`/`B-` red/white (white -> motor blue); Y/A retain black/green and red/blue. Winding-resistance measurement and final X shield-bond continuity remain open. See `2026-08-19-e-01-y-stepper-coil-pair-test.md`. |
| E-02 | Record TB6600 labels and switch tables | Three identical, readable units | Partial | The current B0FQ5GBNZ1 product-label images map 8× = SW1/SW2/SW3 OFF/ON/OFF, 16× = OFF/OFF/ON, and 2.8 A = SW4/SW5/SW6 OFF/OFF/ON. The earlier 1.5 A transcription was wrong for this label series. Planned final settings are X 16×/1.5 A, Y 16×/2.8 A, and A 8×/2.8 A after fitting the LDO `42STH48-2804AH` motors. Photograph/confirm every physical driver label before treating it as verified. |
| E-03 | Check STEP/DIR/EN input behavior | The documented common-cathode pattern (`G` to `PUL-`/`DIR-`/`ENA-`; `Stp`/`Dir`/`En` to `PUL+`/`DIR+`/`ENA+`) works without excessive input loading | Passed | Installed X/Y/A TB6600 signal test passed 2026-09-05. `ENA+` was about 5 V idle and 0 V moving; `DIR+` held opposite states for positive/negative motion; `PUL+` reached about 5.22 V during motion. See `2026-09-05-e-03-tb6600-installed-signal-response.md`. |
| E-04 | Set driver current and microstep configuration conservatively | With all drivers unpowered: leave X unchanged and verify its physical label separately. Planned Y/A are `42STH48-2804AH` at 2.8 A/phase. Y uses 16× (`SW1 OFF`, `SW2 OFF`, `SW3 ON`); A uses 8× (`SW1 OFF`, `SW2 ON`, `SW3 OFF`); both Y/A set `SW4 OFF`, `SW5 OFF`, `SW6 ON` for 2.8 A. | TBD | The 20T GT2 Y pulley yields 80 steps/mm at 16×. The nominal 12:1 A reduction measures 12.0332:1, i.e. 19,253 pulses/bed revolution at 8×; do not increase A to 16/32× unless testing demonstrates a need. Run each motor at reduced load first and record winding/supply current, temperature, direction, and lost-step checks before integration. |
| E-05 | Measure N20 no-load current at 6 V | Stable and within supply/module range | Passed | Owner correction: aligned unloaded N20 motion current is 0.009 A. The earlier 0.043 A toolhead reading included extra mechanical load from a lead screw that was not straight against the heat-set insert; it is retained as a historical misalignment result, not the normal unloaded baseline. The repaired DRV8833 output solder joint remained reliable. No manual stall test was performed during the original E-05 run. |
| E-06 | Measure current-limited actuator stall current | Below verified DRV8833 safe limit | Passed (bounded endpoint-stall only) | With the then-installed spring (identity and compression not recorded), the N20 was commanded to retract until it could travel no farther and pressed the LIFT_HOME switch. At 6.0 V with a 0.20 A bench-supply limit it read 0.18 A at that endpoint for approximately 30 s, repeated 10 times. This is bounded endpoint-stall evidence only; it does not measure current required to hold a selected operating preload, and it does not qualify the current 0.4 mm x 7 mm x 25 mm spring. Repeat the loaded current/hold check at a known safe compression. Temperature, rail-voltage, and long-duration endurance remain outside this test scope. |
| E-07 | Calibrate load cell with a scale-force transfer test | A repeatable signed conversion from settled filtered sensor output to grams-force, with zero, residual, and hysteresis bounds | Failed for installed HX711 | The HX711 communicated and its historical 11.933 Hz/noise test passed, but clear-start scale traces on 2026-09-13 showed no-contact actuator response overlapping first contact and a large delayed post-release response. It is not a usable force authority. Preserve the evidence; supersede production qualification with E-07C through E-09C after CS1238 installation. |
| E-08 | Measure HX711 samples/s and noise | Sufficient for chosen loop bandwidth | Historical only | Two stationary 15-second GP0/GP1 HX711 windows returned 179 samples each: 11.933 Hz. Peak-to-peak noise was 300 and 484 counts; standard deviation was 69.1 and 120.5 counts. These are not NAU7802 acceptance values. |
| E-07C | Inspect and bring up replacement CS1238 | With the N20 driver unpowered, the received breakout's 3.3 V supply, ground, two-hole fit, channel-A load-cell terminal mapping, GP0/GP1 `DT`/`SCK` levels, and actual loaded `E+`--`E-` excitation are verified without any over-voltage or unintended actuator movement | Planned | Power off before replacing the HX711. Photograph the exact board; verify the required `VCC/GND/DT/SCK` and `E+/E-/A+/A-` order and that it is 3.3 V compatible. Reuse the 300 g load cell only after matching each existing wire to the board's actual channel-A labels. With the load cell attached, meter `E+`--`E-` and record load-cell bridge resistance before trusting readings: some TL431-reference CS1238 boards need a board-specific documented bridge-reference correction. Then run `e07c_cs1238_sensor_bringup`; it leaves GP2 and GP4--GP7 untouched. Do not assume a generic breakout pin order. |
| E-08C | Measure installed CS1238 rate and zero-force noise | Record the configured rate, actual samples/s, mean, RMS noise, peak-to-peak span, and missed-sample count in at least two 60-second stationary clear-state windows | Planned | Start at 40 SPS, then repeat at 640 SPS and 1280 SPS if communication remains reliable. Choose the fastest configuration whose filtered clear-state band remains separated from the lowest intended contact band. The controller cadence must be derived from this measurement, not an advertised conversion rate. |
| E-09C | Calibrate installed CS1238/load-cell with known precision masses | Partial — the cap-free 2026-09-22 loading/unloading 0–90 g repeat (20 captures) produced `R²=0.999978`, `0.132 g` RMS residual, and a 5,038.77 raw/g downward-weight scale. It supersedes the earlier cap-included run for staged candidates. E-09E confirms that installed upward pen force has the selected opposite raw direction and reaches the intended approximate 40–60 g range. | Partial | The cap-free precision-mass result is the calibration authority; its raw slope and staged thresholds are not refit from kitchen-scale readings. E-09E uses the GP20/GP21 3.3 V USB-to-TTL adapter with adapter VCC disconnected. Arduino IDE Serial Monitor at 115200 supplies bounded 5–100 ms manual pulses; it proves installed direction/range, actuator response resolution, and clear return only. Start at 5 ms. The 200 ms (estimated 3.50 mm) M5 clearance pulse (raised 2026-11-02) is open for a fresh gap measurement and no-drag run; T-01H accepted the previous 57 ms value. Proceed with bounded controller-dynamics and pen-clear tests using the precision-weight raw profile; kitchen-scale checks need only confirm the practical 40–60 g range. Pico 2, INA101KU, and the 5 N reference fixture are not used. |
| E-09F | Guarded CS1238 force-hold and pen-clear qualification | `s` reaches/holds the precision-weight 40–60 g raw band for five seconds without fault, excess pulse budget, timeout, or implausible scale motion; separate `c` reaches the 3 g clear band then proves the 100 ms candidate air-gap motion. | Partial — initial visual one-cycle clear; repeat protocol reset | Two `t`/`a`/`s` runs reported stable 40.0 g and 40.4 g scale values, passing the requested practical 40–60 g band check. The subsequent extended trace showed several invalid cycles because `t` was sent after `HOLD_COMPLETE` while the pen was still loaded. A loaded tare makes all following deltas relative to contact rather than zero force; those hold/clear outputs cannot qualify force or clearance. That trace also ended with a bounded `clear_up_pulse_budget` fault, so it does not establish repeatability. Restart each cycle only after a visibly clear, stationary pen; never tare between `HOLD_COMPLETE` and `c`. Runtime is the existing GP20/GP21 3.3 V service adapter with VCC disconnected. This temporary bench test does not enable M3/M5, GP27, or production drawing; T-01H retains its repeated-clear-cycle acceptance requirement. |
| E-09 | Read TMAG5273 through intended wiring | Stable field/position signal | Passed | Corrected GP16/SDA and GP17/SCL I2C mapping passed. Far/near/return magnitudes were 0.24/7.51/7.44 mT; stationary spans were 0.25/0.28 mT. A conservative initial magnitude threshold is 3.5 mT with 1.0 mT hysteresis, pending final scan geometry. The fully wired installed toolhead recheck on 2026-09-08 again identified the device at `0x22`, read a 0.29 mT far-field vector at 28.9 C, and produced a 20-sample far-field span of 0.29 mT. See 2026-08-14 E-09 lab note. |
| E-18 | Verify Pro Micro RP2350/TMAG5273 magnetic interface | Installed active-low Aux0/U2/GP28 and GP27/U3-to-PRB transitions with real-magnet A capture | Passed — integrated firmware | The 2026-09-10 motor-inert diagnostic passed arm/release/re-arm, local TMAG `detected=0→1→0`, and the actual GP27/U3-to-PRB state path. Real-magnet A `G38.3`/`.5` captures each returned `:1`; the blue return is at `PROBE SIG`. J1.4 measured 9.33 V released and 0.15 mV asserted relative to `CTRL_GND`. The 2026-09-24 run then exercised the same interface on the production integrated build (`commission=[dir:1 pressure:1 lift:0 mag:1]`): every `M65`/`M64` pair cycled `DISARMED→READY_ACK→WAIT_REARM→SCAN_ACTIVE→DISARMED`, and TMAG `delta` crossed `0.257→3.117→30.287→41.853→0.019` mT with the `MAG_DETECTED` status bit set then clear. See `docs/report/lab-notes/2026-09-10-e-18-motor-inert-p100-handshake.md` and `docs/report/lab-notes/2026-09-24-e-18-m-08-p113-integrated-registration.md`. |
| E-19 | Verify E-stop/Halt input | With power removed, upper NC-A `1`–`2` is continuous released/open pressed and lower NC-B is isolated/insulated. With NC-A across RP23CNC `ESTOP SIG`/`GND` and NC-compatible `$14=6` verified live, pressing SW1 enters Halt; deliberate Reset/Unlock is required after release and no automatic movement occurs. Motor/tool 12 V remains powered. | Passed | On 2026-09-08, power-off NC-A meter check beeped/continuous released and did not beep/open pressed. ioSender 2.0.47 showed `$14=6`; press produced `ALARM:10`, then twist-release → Reset → Unlock returned it to `IDLE` with no motion reported. The unused NC-B pair remains insulated; see `2026-09-08-e-19-estop-iosender-configuration.md`. |
| E-10 | Verify all rails and common references | No overvoltage or unintended backfeed | TBD | TBD |
| E-11 | Inspect and bench-test MEISHILE S-120-12 supply | Rating label photographed; terminals 1-7 match L, N, earth, -V, -V, +V, +V; approximately 12 V no-load output; +V ADJ range and protective-earth bonding documented | Partial | With the supply feeding the HD064RT fuse block and no downstream loads reported, the block input measured 12.05 VDC and an output pair also measured 12.05 VDC. Positive/negative polarity agrees with the block markings. Meter model/accuracy, supply-terminal reading, +V ADJ range, protective-earth bonding, label photo, and loaded test remain open. See 2026-08-20 E-11 lab note. |
| E-12 | Measure system 12 V current and supply temperature under motion load | Adequate current/thermal margin below the supply's 10 A, 120 W listing rating | TBD | TBD |
| E-13 | Verify supply protection and certification claims from markings/manual | Only protections and certifications printed on the unit or supported by manufacturer documentation are accepted | TBD | TBD |
| E-14 | Verify Pololu D36V50F6 6 V regulator before load connection | Input/output labels and polarity verified; fixed output measured near 6.0 V using a calibrated multimeter; enable and power-good behavior documented if used | Passed | Owner reported constant 6.05 V output with E-14 passed on 2026-09-08. |
| E-14B | Inspect the completed toolhead perfboard before its first 6 V connection | With no supply connected: continuity confirms GP4→IN1, GP5→IN2, GP6→`EEP` sleep input, and `ULT` fault output→GP7; no short exists across the incoming 6 V JST or the 5 V/3.3 V rails to ground; `CTRL_GND` remains isolated from tool ground | Partial | Continuity evidence exists, but the previous `EEP`/`ULT` role interpretation was reversed. Owner confirmed the installed board labels on 2026-09-13. Keep wires in place, reflash the corrected map, and repeat the guarded output test. |
| E-14C | Inspect and function-check ACEIRMC DRV8833 control labels | Retain GP6→`EEP` (sleep input) and `ULT` (protection/fault output)→GP7; firmware drives `EEP` HIGH to enable and reads `ULT` with `INPUT_PULLUP`; J2 state is recorded | Partial | Owner-confirmed labels corrected the earlier role reversal. Reflashed E07B `v` mode measured GP4=3.3 V, GP5=0 V, GP6/EEP=3.3 V relative to driver GND. With N20 leads removed, `o` mode produced both expected OUT1/OUT2 polarities. The driver passes; repair/re-terminate the physical N20 output pair, then repeat a guarded pulse before T-01. |
| E-15 | Characterize Pololu D36V50F6 with the actuator | 6 V remains stable; peak current stays below tested capacity with margin; ripple and temperature are acceptable during seek, hold, lift, and current-limited stall | TBD | TBD |
| E-15A | Characterize toolhead-mounted Pololu S7V8F5 logic regulator | With the regulator fed from the 6 V toolhead rail, output remains 5.0 V within tolerance while RP2350, HX711, and TMAG5273 are active and while the DRV8833/N20 actuator starts, seeks, holds, and lifts; RP2350 does not reset | Passed | The current motor-only result was supplemented by owner-reported TMAG test evidence; owner reported E-15A passed on 2026-09-08. E-15 remains the separate upstream-regulator load/ripple/current/temperature characterization. |
| E-16 | Inventory RP23CNC Assembly and Ethernet Kits | Purchased variant, PCB revision, connectors, Ethernet components, and missing/damaged parts recorded | TBD | TBD |
| E-17 | Inspect completed RP23CNC soldering | Correct orientation, complete joints, no bridges, no opens, and continuity/power-rail checks pass before board power | Passed | Magnified visual inspection found good joints and no visible bridges. With all power disconnected, both main 12 V positive-to-negative and labeled 5 V rail-to-ground checks had no continuity beep. See 2026-08-14 E-17 lab note. |

### Replacement CS1238 force-sensor sequence

The selected CS1238 is not installed and no board-specific terminal mapping is
assumed until receipt. It replaces the HX711; it does not run beside it. Keep
the DRV8833 asleep for E-07C/E-08C/E-09C. A later, separately authorized
actuator-response test must use the E-09C calibration result but is not part of
the known-mass procedure.

1. **E-07C, power-off / motor-inert bring-up.** Photograph both boards, record
   the exact CS1238 breakout revision and terminal labels, remove the HX711,
   and connect only verified 3.3 V, ground, `GP0` `DT`/`DRDY-DOUT`, `GP1`
   `SCK`, and the four channel-A load-cell conductors. Confirm the two-hole
   board fit and meter both logic lines to ground before powering. With the
   load cell connected, measure and record bridge resistance and `E+`--`E-`
   excitation; inspect the received board's reference circuit before applying
   any published board-specific modification. Flash
   `firmware/pen_pressure/e07c_cs1238_sensor_bringup`, a read-only CS1238
   sketch that leaves GP2 and GP4--GP7 inactive.
2. **E-08C, sensor quality.** With the pen clear and mechanism still, collect
   two 60-second windows at 40 SPS, then 640 SPS and 1280 SPS if reliable.
   Compute mean, RMS noise,
   peak-to-peak span, actual delivered samples/s, and missing samples. This
   selects the service/control sampling rate and a median/average window; it
   does not calibrate grams.
3. **E-09C, known-mass fit and hysteresis.** With the actuator 6 V rail
   disconnected, put the supplied precision weights through the same vertical
   force path as the pen. Use the Pro Micro's native USB port and
   `pc_logger/run_known_mass_calibration.bat` to capture 0, 5, 10, …, 70 g.
   Repeat at least three loading and three unloading passes. Preserve the
   generated `raw/` CSV files, point summary, and calibration/residual/raw-trace
   figures. Accept no coefficient until stationary noise, residuals, and
   loading/unloading separation are reviewed.
4. **Only after E-09C passes:** derive a tentative 40–60 g raw band, then
   separately map bounded actuator responses before selecting contact/hold/
   release bands or enabling force control. Pen-up safety remains a bounded
   timed lift plus physical clearance reserve; it does not wait on this sensor.

### E-07 required scale-force transfer calibration

Clamp a capped pen or other rigid non-marking dummy tool exactly as a writing
pen will be clamped. With a digital scale under the tip, gather settled
**filtered** force-sensor readings at no fewer than five gentle, known force points
covering the intended writing range. At every point record the external scale
reading in grams-force, raw sensor value, filtered sensor value, no-contact
baseline, and tool/clamp identity. Repeat at least three loading and unloading
cycles without side-loading the pen.

Fit and record the signed scale-force conversion, its residual error across
the intended range, and loading/unloading hysteresis. This is the required
mapping used to select contact, target, release, and hard-force thresholds; it
is not a claim that motor PWM, actuator travel, or spring compression is
linear. Reject force control if the conversion is not repeatable enough to
separate the intended writing band from contact/release noise and the hard
limit. A physical scale is required for this calibration and periodic
verification, but not for each print after an approved tool profile exists.

## Firmware tests

| ID | Test | Pass condition |
|---|---|---|
| F-01 | Boot and identify firmware | Correct board/driver and recorded build |
| F-02 | Parser dry run | Passed — `G21`, `G90`, zero-distance XYZA `G0`/`G1`, `M3`, `G4 P0.1`, `M5`, and `M2` each accepted. `M2` reported program end and final modal state included safe `M5`. See 2026-08-14 F-02 lab note. |
| F-03 | Output pulse check | Passed — X/Y/A each had held 0/5 V direction logic, STEP activity only during motion (about 50 mV DC-meter average), and active-low enable (5 V idle, 0 V moving). No driver, motor, or PC817 controller-side wire attached. See 2026-08-14 F-03 lab note. |
| F-04 | Limit input test | Partial — X and Y each report active only when its own NC switch is pressed, with both released inactive, in ioSender on 2026-08-22. `$5=0`; hard limits remain disabled (`$21=0`). Hard-limit alarm behavior, broken-wire response, and the unused Z/A/A-index inputs remain open. See 2026-08-22 F-04 lab note. |
| F-05 | Spindle/tool output test | Passed (direction and fail-safe) — the RP23CNC spindle `ENA` output is active-high by default, which drove the toolhead's active-low optocoupler input on at idle and made the pen dive at power-up. With `$16=1` (invert spindle enable) `ENA` sits high at idle and `M3` pulls it low, so through the PC817C interface `M3` drives the pen down and `M5` lifts it. The pen-up fail-safe holds with the controller unpowered. `ENA` meter levels at idle/M3/M5 are not yet recorded; `F-05A` passed 2026-09-29. See 2026-09-23 F-05 lab note. |
| F-05A | Validate commissioned GP27/PRB pen-transition acknowledgement | `P115 Q0` accepts a verified initial clear indication; after each M3/M5 command `P115 Q1` observes GP27/PRB inactive then active before the next motion block, and the level then stays steady through `HOLD_FORCE`. A held high, held low, or delayed signal reports `error[39]`; P115 itself issues no motion, M3/M5, Aux0, or actuator command. | Passed — 2026-09-29. `Q0` accepted the verified initial clear and `Q1` observed a fresh inactive-then-active edge after both an `M3` and an `M5` (streamed so the macro was polling through the physical transition), with the level steady in `HOLD_FORCE` on the `RPSW-20260929-001` toolhead build. Both failure paths raised `error[39]`: a held-high level returned `P115 command completion did not clear its prior ready state`, and a disconnected `PROBE SIG` conductor returned `P115 toolhead ready acknowledgement timed out`. The controller input was independently proven by dry-contacting `PROBE SIG` to `PROBE GND`. Open: the roughly hourly `error[39]` seen in real printing was not reproduced, and the converter's handshake option stays off by default pending the owner's decision. See 2026-09-29 F-05A lab note; `RPSW-20260929-002`. |
| F-06 | Settings persistence | Complete live `$$` and work-offset snapshots were captured 2026-10-25 to `firmware/grblhal/config/settings-2026-10-25.txt` and `offsets-2026-10-25.nc`. Power-cycle restoration still needs a controlled comparison before persistence is accepted. |
| F-07 | Four-axis configuration sanity check | X/Y/A are enabled, A is available for homing/motion, and the Z axis slot remains unused/unwired |
| F-08 | Motorless RP23CNC `PRB`/G38/macro feasibility | Passed — 2026-09-10 direct and actual GP27/U3 paths captured A entry/release with `G38.3`/`G38.5`; the blue return moved from `LIMA` to `PRB`. The 2026-09-24 `G65 P113` runs then verified the remaining items: filesystem `G65 P100`, `#5064` A-probe parameter semantics, coordinate registration, and the 20 ms GP27-inactive interval (`MAG_READY_ACK_DELAY_MS`). |

### F-08 motorless PRB/G38 procedure

This is a controller-input and firmware-feasibility test, not a motion test.
Disconnect the TB6600 `STEP`/`DIR`/`EN` signal leads and all motors. grblHAL may
then advance only its internal position counters while the RP23CNC step outputs
remain unloaded.

1. Power the RP23CNC and its isolated 12 V input section. Use a temporary dry
   contact or the already validated optocoupler-style sink between `PRB` and
   its isolated input ground. Do not drive the 12 V probe terminal from a
   3.3 V or 5 V logic output.
2. With no motion command active, verify the intended idle and asserted states
   in ioSender. `Pn:P` must appear only for the asserted probe state. Record
   the starting and final `$6` probe-inversion value; change it only if the
   observed state is reversed.
3. Confirm hard and soft limits are disabled for this bench test, unlock the
   controller if required, and select millimeters plus incremental motion:

   ```gcode
   G21
   G91
   ```

4. Start with `PRB` inactive. Send `G38.3 X10 F60`, assert `PRB` before the
   logical target is reached, and verify that the cycle ends with a successful
   `[PRB:...]` report.
5. Leave `PRB` asserted. Send `G38.5 X10 F60`, release `PRB` before the logical
   target is reached, and verify a second successful probe-coordinate report.
6. Repeat bounded inactive-to-active and active-to-inactive checks with an A
   target. Record whether the installed XYZA firmware accepts `G38.x A...`,
   stops on both transitions, and reports an A coordinate. Source-level support
   is not accepted as a substitute for this installed-build result.
7. After the direct `PRB` test passes, repeat the state and G38 checks through
   the actual Pro Micro GP27 -> PC817C U3 -> controller input path while
   preserving `CTRL_GND`/`TOOL_GND` isolation.
   Before the replacement actuator is qualified, use only
   `firmware/pen_pressure/p100_handshake_test/p100_handshake_test.ino` for
   this stage. It drives the real two-phase GP28/GP27 protocol, including the
   20 ms inactive interval before its ACK and threshold state during the second
   arm, but never configures or writes DRV8833, M3/M5, HX711, or LIFT_HOME
   pins. Verify `G65 P100 Q1` reports the ACK/release result and use the
   controlled dry-contact checks for every G38 transition. Do not run Q3/Q4
   with this diagnostic firmware.
8. Copy `P100.macro` to the controller filesystem. `G65 P100 Q1` passed on
   2026-09-11 and direct X/Y `$H` passed with the installed switches and fuses.
   `G65 P100 Q2` then passed with `H:1,3`, but a subsequent Q5 exposed that
   grblHAL executes every `$H` present in P100 regardless of false O-word
   branches. Copy P111 and use `G65 P111` for the single physical X/Y home;
   require `H:1,3` and its completion message. Next
   verify the expected commissioning abort for Q0/Q3/Q4, G53/G54 and `G10 L20`
   parameter semantics, and that every abort releases Aux0. The candidate Q3
   rectangle is X `-280..-180`, Y `-266..-166` in G53 machine coordinates;
   its candidate pitch/feed are 10 mm / 1000 mm/min, and its candidate
   `pen - TMAG` vector is `(0, -29.4892)` mm. Retain the Q3 lock until the
   P106 magnetic corner baseline and first observed raster plan are reviewed.
   Do not bypass the Q0/Q3/Q4 commissioning locks.
9. Before re-running Q5 after any observation of unexpected limit approaches,
   run `G65 P107` following P111. It must make exactly one G53 move to
   `MPos X=-280, Y=-266` without entering `Home` or reaching either X/Y
   switch. This isolates Q5's preposition from its handshake and raster.
10. After a passed P107, run `G65 P108`. It contains the Q5 Aux0 readiness
   handshake but no axis-motion command. It must remain Idle and report its
   completion message. Any `Home` state or X/Y motion is a stop condition.
11. After a fresh P111, run `G65 P109`. It combines P107 and P108 in Q5 order,
   but stops before every G38 raster command. It must reach `MPos X=-280,
   Y=-266` without `Home` and print its completion message.
12. After a fresh P111, run `G65 P110`. It executes only Q5's first clear G38.3
   row from G53 `X=-280` to `X=-180` at Y `-266`, then releases Aux0. It must
   never enter `Home`; require `P110 complete: clear first G38.3 row passed`.
13. After P111, run `G65 P100 Q5` only under observation. It is the automatic
   survey pass: it may traverse the candidate rectangle and stop at the
   calculated TMAG centroid, but must not change G54 or A. Record final MPos
   and the completion message before considering registration.
14. Send `G90`, reset the controller, and do not use the motorless test's
   internal coordinates as machine references.

Pass requires deterministic polarity, successful X transition captures,
an explicit pass/fail result for A probing, readable probe coordinates, and a
successful GP27/U3 path check. The documented 2026-09-10 direct and
actual-path result moved the routed U3 return conductor from `LIMA` to `PRB`.
Preserve `$6=1` unless a future measured idle/asserted observation proves the
physical input polarity changed.

### F-08 result: 2026-09-10 PRB and real-magnet GP27/U3 path

The candidate build (`grblHAL 1.1f.20260908`) reported `PRB` and accepted A-axis
G38. Direct dry-contact testing established normally-open polarity with `$6=1`.
The actual motor-inert `p100_handshake_test` path then synchronized toolhead
`detected=0 -> 1 -> 0` with controller `P` blank -> red -> blank and returned:

```text
G38.3 A30 F60 -> [PRB:0.000,0.000,0.000,11.475:1]
G38.5 A30 F60 -> [PRB:0.000,0.000,0.000,13.275:1]
```

The TB6600 branch fuses were removed and no axis moved. The initial `:0` result
was caused by the diagnostic's known five-minute scan timeout, then cleared by
disarming and reacquiring the baseline. F-08 remains open for macro/parameter
and coordinate semantics; Q3/Q4 remain prohibited.

## Motion tests

| ID | Test | Pass condition |
|---|---|---|
| M-01 | One-axis low-speed jog | Correct direction, no stalls, acceptable heating |
| M-02 | One-axis rate ramp | Documented stable max; configured below margin |
| M-03 | X/Y dimensional calibration | Initial `$100/$101 = 80.000000` steps/mm for GT2 20T pulleys at 16 microsteps; measured error is inside project tolerance after correction |
| M-04 | A-axis one motor revolution | With 8 microsteps and `$103 = 4.444444` steps per motor-degree, 360 commanded A motor-degrees gives one motor revolution |
| M-05 | Bed ratio check | Commanded A for one bed revolution: 4320 nominal, 4331.97 measured (19,253 pulses at 8×) |
| M-06 | Coordinated X/Y/A sample | Smooth motion and no lost steps. **2026-10-25:** source inspection confirms all X/Y/A endpoints share one grblHAL planner block and step-event count; installed `$701=0` changes feed interpretation only. Run `bed-compensation-motion-test.gcode` to compare parked, rotating uncompensated/compensated, normal/reverse, Y-dominant, inner-radius, and repeated motion at `F350/700/1200`, including pen-up round trips. |
| M-07 | Homing and limits | X/Y physical home passed: repeatable machine home from physical switches with Z/A excluded. A conservative X/Y software envelope is enabled; explicit near-boundary rejection/recovery remains open. |
| M-08 | Magnetic bed-center centroid raster | After X/Y physical homing, P100 produces multiple valid equal-pitch X chords, rejects malformed footprints, calculates the chord-width-weighted area centroid, performs the Centroid Approach and Registration Pass, and repeatably sets G54 X0/Y0. 2026-09-24: the 21-row 5 mm raster on the production integrated build completed with no rejected validation and wrote G54 `-232.136,-189.980` from a centroid at `MPos:-232.138,-219.475`; X reproduced the 2026-09-11 centroid to 0.013 mm, and the operator confirmed the parked pen tip perfectly centered over the center magnet. **2026-10-25:** after Y `1.30` tested almost centered, a final 0.29 mm south correction produced Y `1.01`. **2026-10-29:** iterative registration checks ended at P100 X `2.30`, Y `0.31`, a net 0.85 mm east and 0.7 mm south from the prior frame. **2026-11-24:** another `HOME + REGISTER` result required 1.2 mm north and 1.0 mm west from the tracked frame, producing P100 X `1.30`, Y `1.51`. Macro validation passes; controller ports 21/23 were unreachable, so deployment and a repeat `G65 P113` center-magnet check remain pending. |
| M-09 | Magnetic theta-index registration | At the measured outer radius, P100 finds two outer-magnet entry/exit pairs from one direction, validates spacing against the measured `4332 +/- 10` A motor degrees, approaches the equivalent averaged index, and repeatably sets G54 A0. 2026-09-24: footprints `1264.951/1369.576` and `5597.106/5701.281` gave `4331.930` A motor degrees of spacing and wrote G54 A0 at `5649.193`. 2026-09-30: a third survey gave `4332.153` (spread 0.335 across three runs) and the gate was re-derived to `4332 +/- 10`. |
| M-10 | Full startup home and registration | One ioSender `G65 P113` command clears the pen, homes physical X/Y, runs P100 Q0 to register center and A, returns to G54 X0 Y0 A0, and leaves the pen lifted. 2026-09-24: completed unattended on the production integrated firmware through `P113 HOME + REGISTER wrapper complete`, parking at `MPos:-232.138,-189.975,0.000,5649.306`. |
| M-11 | Homing abort/fault path | Missing/inconsistent magnetic edges, sensor fault, grblHAL alarm, or unknown lift state stops the current attempt, preserves diagnostics, reports status to ioSender, and requires manual recovery before retry |
| M-12 | Rotating-bed centre-offset and full-field residual calibration | After `G65 P113`, separately fit the centre-only `rotation-center-calibration.gcode` and, only if its residual remains significant, run `bed-error-map.gcode` on 15-inch round stock using one 0.20 mm pen. The current one-sheet full-field test has 37 numbered stations on 50/95/150 mm rings, four pose fiducials, an A=0 reference, fixed-position lanes at 45/90/135/180/225/270/315 degrees, and an A=0 control after the rotations. Let each of the eight `M0` pauses dry before continuing. Extract all 333 station marks with `tools\measure_bed_error_photo.py`, then run `tools\analyze_bed_error_calibration.py` with the bed mesh. Accept a planner profile only when the report is complete, the field is repeatable, leave-one-station-out RMS is at most 0.35 mm with at most 0.90 mm maximum, the improvement is at least 10 %, and every correction is within the 5 mm bound. Verify it by comparing a second sheet with `--compare-to`; require at most 0.35 mm RMS / 0.90 mm maximum, at least 30 % improvement, and no angle stage worse by more than 0.05 mm. **Historical 2026-10-23:** the previous four-angle sheet produced a 0.581 mm RMS / 1.309 mm maximum station field. Corrected profile `2cdf3731de4a` remained active until the later post-repair map. **Failed 2026-10-24:** the eight-angle sheet measured `0.306 / 0.540 mm` A0 spatial error, `0.684 / 0.901 mm` A0 control, and `0.297 / 1.032 mm` leave-one-station-out, failing the maximum gate. Its independent compensated verification changed overall RMS from `0.708` to `0.639 mm` and maximum from `1.453` to `1.574 mm`, only `9.8 %` improvement; A270 and A315 worsened. Candidate `eda33445701f` is rejected. Threshold/blur sensitivity reproduced the failure. **Post-repair 2026-10-26:** after the NE drag-chain pillar replacement, extraction resolved exactly 4 fiducials, 333 station Ls, and 74 labels. A0 spatial error was `0.324 / 0.626 mm`, A0 control was `0.209 / 0.373 mm`, and leave-one-station-out prediction was `0.212 / 0.503 mm` with `87.8 %` improvement; maximum correction is `2.988 mm`. Its independent compensated verification passed at `0.218 / 0.591 mm` overall RMS / maximum, with `87.5 %` improvement and no angle stage worse. Profile `4bad792e35ad` carried that verified inner field to the prior 13.5-inch coverage until the 2026-10-29 owner override; that optional outer annulus remains a separate open edge-band test. See the post-repair calibration and compensated-verification lab notes. |
| M-13 | Wave-screen adjacent-row spacing and boundary containment after compensation | Measure whether source rows remain adequately separated and inside the configured drawable field after compensation and planner motion. Run each troubled CMYK layer at programmed feed and, when diagnosing A motion, at low-feed XY-only with fixed registration and overhead photos. **Historical 2026-10-23:** yellow appeared clean at 455 mm/min, while magenta at 420 mm/min and black near center still failed. **2026-10-24 software path:** compensation-frame and row-tone aliasing fixes improved the source, and accurate compensated decoding kept blocks within the `0.15 mm` path budget. The full print matched its rendered source. The rotation/acceleration matrix showed no difference at `$123=6000` versus `600`. **Open-source research:** SquiggleDraw, SquiggleCam, Plotterfun, and the SquiggleDraw Inkscape CMYK version all reset phase at a row baseline and use tone-driven amplitude/frequency, but none implements general inter-row clearance. **Passed 2026-10-25:** the sixteen-patch black-pen matrix printed all four CMYK angles with A parked and under Xtheta/Ytheta; enlarged inspection found no adjacent-row crossings. The oblique photo could not measure exact edge clearance. **Failed follow-up 2026-10-25:** the full yellow Ben1 print was still visually monotonous. It used effective `2.80 mm` pitch and a converter process/file that predated the current fix. **Local-budget fix (`WSW-20261025-003`):** each row uses its own active-segment amplitude budget, blank-paper depth changes are ignored, and an exact `75 %` band-floor tolerance accepted numerical boundary noise. Real yellow passes on its first clearance attempt with `1.142 mm` median / `1.354 mm` maximum peak-to-peak height. The application-saved `11:33` set matches the corrected source exactly and passes strict motion/travel with compensation active. **Phase-lock fix (`WSW-20261026-001`):** direct comparison showed independent row phase plus the `75 %` floor had reduced median visible range to about half the original. `waves_zero` now shares one phase, varies row amplitude from scene tone, and uses only the exact pen-envelope check. Predicted median visible range rises from `0.95` to `1.93 mm`, versus `2.75 mm` for the original. **Mechanical result 2026-10-25:** the operator found that the Y drag chain climbed a stepped transition at the northeast pillar, replaced the pillar with a straight version following the 3030 extrusion, and reports the same XY-only print now looks flawless. This is the leading explanation for the historical striations but is not yet a rotating-bed pass. **Pending:** print `cmyk-wave-letter-test.gcode` on portrait 8.5 x 11 paper and verify visible row-amplitude variation, shared crest/trough positions, and no contact at all angles/pitches; then run `bed-compensation-motion-test.gcode` to localize any remaining XY/A tracking error. |

**M-13 final-machine update 2026-10-30:** the earlier paper-space
reconstruction removed the active compensation displacement and therefore
missed the printed-row defect. Direct auditing of emitted machine `X/Y` found
`0.224-0.323 mm` adjacent-gap spread across all four Ben2 inks. The default
Wave spacing guard now retains profile `18bfb4ed1c33` through a row-locked
projection, preserving the part common to every parallel row. Canonical
cyan/magenta/yellow/black final-machine spread is now
`0.002432/0.002255/0.000115/0.001541 mm`, below `0.005 mm`, with all four files
A motion. The active default is now derived profile `745e3d264cc5`, which keeps
these measured corrections and extends their declared field to the
owner-specified 184.15 mm radius. The 18-inch physical bed carries 15-inch
stock with a 0.25-inch margin on every edge, producing a 14.5-inch drawing
circle. The physical print now
verifies both exact row spacing and
whether the retained projected correction improves bed-position error. This
supersedes the earlier no-compensation workaround. A dedicated dark-tone
regression also requires full-tone depth to exceed light-tone depth while every
adjacent gap and row baseline remains unchanged. A phase-locked carrier test
also requires the shared Wave frequency to vary across the image without
changing any adjacent-row gap.

**M-13 legacy-Wave/new-mesh discriminator 2026-11-01:** use the same artwork,
page frame, pitch, pen, feed, and `XY only` motion for both passes. Keep the
Machine-tab compensation path at the expanded centered dense-v3 profile
`745e3d264cc5`; do not switch to an older profile. This profile retains the
measured `18bfb4ed1c33` field and adds the requested outer annulus. Run the
production `waves_even` file and then the explicitly labeled legacy
phase-locked depth diagnostic. The legacy pass must record
`bed_compensation.mode = raw_unconstrained` and profile fingerprint
`745e3d264cc5`; the production pass must record `row_locked_projection`.
Compare the same crop for cross-row banding. A clean legacy pass and a banded
production pass establishes the Wave-geometry regression on the current mesh.
The legacy mode's non-uniform row spacing remains an expected diagnostic
limitation.

**M-13 stationary-angle equidistant result 2026-12-03:** generate
`waves_even` with **Rows ascending**, **Preserve exact row pitch**, and
**Leave white areas empty**. Each file must show one fed startup A command at
K `0`, Y `22.5`, C `45`, or M `67.5` bed degrees, followed by X/Y-only travel
and drawing. All four programs must keep the image mask in one paper frame
while the sinusoid direction follows the prescribed angle. The fast paper
preview must show an upright portrait with four differently tilted screen
families, not four rotated copies of the portrait. Exact equidistant mode keeps
one row per pitch; this test does not claim tone-driven row count.

**M-13 stationary-angle tone-density result 2026-12-03:** select
**Variable-depth Wave - fidelity (tone density)** with **Rows ascending**,
**Preserve fixed row baselines**, and **Leave white areas empty**. Use the
tight recipe at `0.90 mm` source pitch and `110 %`, or `0.99 mm` on paper;
Wave period `4 x pitch`; Period variation `100 %`; Wave density `300 %`;
Depth intensity `200 %`; and Dot size `100 %`. Dark image regions must retain
more visible rows and
materially taller waves than light regions, while all four inks occupy the
same paper-frame image and their screen directions follow K `0`, Y `22.5`,
C `45`, and M `67.5` degrees. Isolate black to confirm the face and garment
remain upright while row-cell density, absolute-tone wave depth, and local
cycle density change with the scene. Each fidelity row must accumulate its own
period from the scene tone on that row; adjacent rows start in antiphase, and
the `0.99 mm` lattice must never reverse order. Fixed-baseline mode retains its
antiphase crest/trough nesting. The regression rejects a
uniform dark field that stays at or below `1.0 mm` median peak-to-peak and
requires the dark quarter of a vertical tone gradient to produce at least
eight more zero crossings per row than the light quarter. The physical
four-pass coupon must confirm bare source white, variable row density, dense
dark-region cycles, large nested waves, stable image placement, sinusoid
angular spread, and acceptable
overprint/registration.

**M-13 fidelity row-retention control 2026-12-03:** hold pitch, period,
variation, depth intensity, image tone, and seed fixed. Generate fidelity
screens at **Wave density** `100 %` and `200 %`. The `200 %` screen must retain
materially more candidate-row samples without moving any baseline pitch or
changing the source-white mask. This setting changes row retention only; it
does not replace Dot pitch or Period variation.
Also verify the density signal remains ordered when the scene occupies only
`0.44-0.56` darkness: the dark half must retain materially more samples than
the light half, and density cells must remain near one row pitch rather than
averaging facial features into whole-row blocks.
For the **channel-duty guard 2026-12-04**, hold scene tone and seed fixed while
varying one ink's separated coverage. A sparse plate must receive less row duty
than a dense plate; a plate above `30 %` of the scene probability must retain
the scene-derived gate. The manifest must record
`shared_scene_tone_with_channel_duty_guard` and
`wave_channel_duty_full_ratio: 0.3`. Run the saved `0.99 mm` sidecar through
`cmyk_wave_fidelity.py` at 1024 pixels and compare it with the scene-only
retention baseline. The accepted software result fixes cyan/black mean bias,
improves luminance, hue, and RGB error, and remains red for local coverage MAE,
chroma, Delta-E, and depth-delta. Do not promote those remaining gates based on
the mean-bias improvement alone.
For the `0.95 mm` pen, tight fidelity uses a centerline-nonintersection
contract with a `0.0 mm` reserve. A lower crest must be allowed to touch the
trough above it, while any crossing must fail. The `0.99 mm` lattice must retain
material waveform height and prove every visible row pair whose bounds can
interact, including pairs separated by density-skipped rows. A rotating or
stationary saved G-code set must pass `check_cmyk_wave_spacing.py` with the same
rule. This mode does not guarantee physical pen-footprint separation.

**Four-layer fixed-angle SVG result 2026-12-04:** select four Picture2Plotter
SVG layers in Cyan, Magenta, Yellow, Black order. The image must remain
stationary while the files hold K `0`, Y `22.5`, C `45`, and M `67.5` bed
degrees. Each file must contain exactly one startup A command and no drawing A
words. Decode machine X/Y back through each bed angle and confirm the four
paper-space images share the same frame. Run
`check_gcode_motion.py --strict` on all four files. A physical four-pass coupon
after one HOME + REGISTER remains required to judge ink spread and
registration.

### Converter V2 fixed-angle Wave physical overlay acceptance

Open Converter V2 **Prepare**, select the **CMYK** tool from **Converter
feature**, choose one source image and a production Wave screen. Keep the
fixed parked angles and the default row-locked compensation checked. Review
page, margin, spacing, pen, resolution, and the compensation profile.
Use the gray 18.1-inch bed and green 14.5-inch draw-area reference circles to
verify that the page and corner crosses fit the intended physical envelope.
**Corner registration fiducials (all inks)** starts unchecked; check it for
the registration overlay and cross-bearing export.
Use the live four-ink preview (toggling inks and comparing with the source
raster) to check screen orientation and the shared corner crosses; this is
bounded page-space guidance, not robot-motion or saved-G-code evidence.
Review the image tone and GCR/gamma/weight controls before generation so the
chosen separation matches the intended pen set, and load a measured ink profile
when available. Pressure-, coverage-, and paper-dependent response beyond the
RGB transmittance model remain outside this workspace.
Confirm the CMYK pen-width default is `0.95 mm` for the Tombow watercolor
pens and that **Subtractive ink simulation** is checked while **Red
pen-motion lines** is unchecked. The default preview should show a white page
with overlapping inks combining subtractively; toggling simulation off should
restore opaque channel colours, and toggling red motion on should add the
screened draw-path overlay without changing export settings.
For a measured pen set, load the `cmyk-ink-profile` JSON produced by
`tools/cmyk_calibrate.py`, confirm the measured filename/channels appear in
**MEASURED INK PROFILE**, and verify that both separation and subtractive
preview update. **Use nominal inks** must restore the baseline view. A saved
and reloaded preset must retain the profile, and a generated set manifest must
record its name and normalized transmittances.
Confirm **Sharpen luminance** and **Use black-only neutral shadows** start
unchecked with their parameter fields disabled. Enabling sharpening at the
default `70 % / 1.5 mm` should preserve hue while restoring edge detail before
screening. Enabling k-only cleanup at `70 %` shadow start and `12 %` color
tolerance should shift dark neutral overlap toward the black plate while
saturated dark regions keep their color plates; the blur radius follows half
the configured pen width. Save and reload a preset to confirm both settings
round-trip.
Enter any known per-ink X/Y corrections in the registration expander and use
the live preview to confirm the corrected artwork, then check **Corner
registration fiducials (all inks)** and confirm the corner crosses before
export.
For an alignment-sheet measurement, use the production order Yellow -> Cyan
-> Magenta -> Black and register P100 with the yellow pen. Run
`samples/gcode/cmyk-pen-alignment.gcode` once per pen on one unchanged sheet
without re-registering between pens. Record each non-yellow pen's A0
machine-frame displacement relative to yellow, create a version-1
`*.cmyk-alignment.json` with `referenceChannel: "yellow"` and yellow at
`0,0`, then import it. Confirm yellow remains zero, cyan/magenta/black are
rotated into their C45/M67.5/Y22.5/K0 parked frames. Confirm the regenerated
row-locked headers match the corrected projection and that the exact saved
files are new rather than the stale 3 mm Golden Sunset set. Legacy
cyan-reference files remain valid.
Save a `*.cmyk-preset.json` recipe after review, and reload it before repeated
runs so page, screen, separation, and registration values are reproducible.
With the checkbox checked, registration crosses are included automatically.
Generate the four-program set. Observe the publication card advance through
tone preparation, per-ink
screening and planning, audit, staged publication, and commit. Use **Cancel
export** during a long export to confirm the control becomes **Cancelling...**,
the final state reports cancellation, no partial program appears, and any
pre-existing program set remains unchanged. Confirm before motion:

- no file may contain a `shared-a-*` schedule; all four use
  `A schedule fixed-bed-angle-per-layer`;
- every file starts at `X0 Y0 A0`, has one fixed tilt at X0,Y0, and has no
  later A word;
- bed tilts are C45 / M67.5 / Y22.5 / K0 and Wave paper screen angles are the
  machine-Y complements C45 / M22.5 / Y67.5 / K90;
- longest Wave rows span machine Y and only a small/zero amplitude span appears
  on machine X;
- each Wave header says `row-locked projection max`, the expected `row angle`,
  and `shared translation 0.000,0.000 mm`;
- identity, compensation reserve, planning radius, pen offsets, and applicable
  per-channel row angles match the audit;
- the publication manifest passes fixed-angle set identity and registration;
- all four files pass `tools/check_gcode_motion.py --strict`.

With **Corner registration fiducials (all inks)** left in its default unchecked
state, confirm the live preview has no corner crosses. The exported four files
must contain no `(registration mark id=` comments; the manifest must record
`registration.evaluated: false` and `registration.status: not_evaluated`, while
fixed-tilt, row-lock, reach, and motion checks still pass. Check the option to
include registration crosses and restore the full registration gate.

Physical procedure:

1. Tape one flat sheet, place a known paper-span or ruler reference in the same
   overhead frame, and run one `G65 P113` HOME + REGISTER.
2. Confirm the intended G54 frame and pen set, record the deployed P100
   `axis_center_correction_x/y`, active compensation profile, feed override,
   `$113`, `$123`, and `$701`, and take a pre-run overhead photo.
3. Keep the P100 registration fixed. Run the four programs back-to-back in
   Y/C/M/K order at 100 % override.
   Do not sheet-shift, re-tape, re-register, or change G54 between inks.
4. Photograph the complete sheet and each corner cross from directly overhead.
5. Record ink order, elapsed times, drag, visible overprint, and whether a
   color shift behaves as a common translation, rotation, scale, or local
   radial/angular bed error.

Acceptance is a physical four-pen sheet generated with fiducials enabled, with
all four programs run under the one registered frame and all four corner
crosses measured. Passing the native
audit or motion guard is a prerequisite, not paper evidence. This validation
has not yet been performed.

**M-13 row-return discriminator 2026-11-01:** generate the same Wave layer
three times with **Row order = Planner optimized**, **Rows ascending**, and
**Rows descending**. Keep the image, page, scale, pitch, pen, feed, bed motion,
and compensation profile unchanged. Verify the ascending and descending files
finish each indexed row band before entering the next, alternate along-row
direction in a serpentine sweep, and never return to an earlier row band while
allowing pen-up travel across blank gaps inside the current row.
Print the optimized and ascending variants on the same fixed sheet. If the
quadrant-return striation disappears only in the row-ordered pass, retain that
ordering for Wave output and record the measured elapsed-time penalty. If both
passes show it, continue with the motion/overprint discriminator above.

**M-13 row-direction result 2026-11-01:** the operator reported that descending
row order significantly improved print quality. A later four-ink trial
remained good through cyan, magenta, and yellow but failed only on black. The
black failure was severe enough that the operator stopped the multi-hour print.
The black screen is the 45° channel. The row-order implementation had projected
runs onto the pre-`flip_y` screen angle; after the normal SVG Y-axis flip, the
true row axis is the opposite angle. At 45° that error collapses the along-row
projection to nearly zero, so run order and direction become unstable. The
stored earlier Jeep set remains an ascending-order artifact and must not be
treated as the later descending trial. The corrected handedness passes focused
and full converter regressions, but a fresh four-pass physical print is still
required before accepting row order as the production default.
See
`2026-11-01-m-13-cmyk-black-row-direction.md`.

**M-13 rotating-row equidistance result 2026-11-01:** the controlled
`waves_even` coupon initially kept an XY-only gap spread of `0.0001 mm` but
spread to `0.06437 mm` under Xθ/Yθ. Rows were following valid paper paths, but
each row had an independent A schedule and grblHAL's linear X/Y/A
interpolation shortened or stretched the gap between endpoints. Explicit row
modes with the spacing guard now share one bed-angle schedule at each along-row
position and add spacing-bounded interpolation subdivisions. The regression
covers ascending and descending order at 0°, 15°, 45°, and 75° and requires a
maximum spread of `0.005 mm`; the observed controlled spreads are `0.000638`,
`0.002383`, `0.001970`, and `0.002153 mm`. The shared schedules still sweep
about `52-80°` of A across the coupon. The synthetic `G1` count rises from
`1,824` to `2,735-2,982`, so print time and file size must be recorded. A fresh
four-pass Xθ/Yθ descending print remains the physical acceptance test.

### M-12 full-field bench procedure

1. Install the same Sakura Pigma Micron 005 for the whole sheet. Flatten and
   secure the sheet completely before running `G65 P113`; do not adjust tape
   after the first drawing mark. If a bubble or paper shift develops, abort and
   replace the sheet rather than retaping the active calibration. Confirm the
   toolhead clears paper, run `G65 P113`, and leave the registered `G54` frame
   untouched.
2. Plot `samples\gcode\bed-error-map.gcode`. At each of the eight `M0` pauses,
   verify the pen is lifted, wait until the previous pass is visibly dry, and
   press Cycle Start. This requires one initial start plus eight resume presses
   (nine total). The bed is returned to A=0 before every pause. For a
   fast-drying pen, `--pass-dwell-seconds 5` emits the separate `-auto`
   program with eight `G4 P5` dwells and no manual stops; it needs one initial
   Cycle Start.
3. Photograph the complete round sheet straight down. Use the four large L
   fiducials for scale, rotation, and translation; do not use the station
   labels as geometry.
4. Run `tools\measure_bed_error_photo.py` on the overhead image. It must find
   exactly four fiducials, all 333 station Ls, and 74 label glyphs and populate
   all 337 measurement rows. A small number of extra station-sized ink specks
   is tolerated; a partial or unexplained extraction does not produce a
   profile.
5. Run the analyzer with the most recent `bed_mesh_probe.py` CSV. Review the
   separate A=0 spatial, A=0 control, per-angle, leave-one-station-out, and
   height-correlation fields before accepting the profile.
6. Regenerate the calibration with `--compensation`, print it on a fresh sheet,
   and measure it with the photo tool. Compare it to the original sheet via
   `--compare-to`; require the aggregate and every angle stage to improve
   without introducing new spatial error.

Dense refinement is available as `--layout dense-91-v3`. It places 91 stations
at 30/60/90/120/148.5 mm radii with smaller L marks and lanes, producing 819
station marks plus four fiducials. Generate it with
`tools\make_bed_error_calibration.py --layout dense-91-v3`, pass the same
layout to the photo tool, and retain the layout id written in the measurement
CSV. The original `dense-91` geometry crossed 13 lanes through station-number
glyphs. The corrected `dense-91-v2` removed those crossings, but its 5 mm
lanes left only `0.5355 mm` between the closest edges of marks at one station.
The physical v2 photo changed station coordinates by about `1.0 mm` RMS when
the extraction threshold moved, and every fit failed the A0-control or
leave-one-out gates. V2 is rejected as a profile source. V3 uses 6 mm lanes and
raises the closest within-station edge separation to `1.2426 mm`.
The dense field remains an independent candidate: print it after `G65 P113`,
run the standard M-12 fit and validation gates, reprint the compensated sheet,
and compare it before changing the active default. **2026-10-29:** the first
v3 sheet did not pass, but after the P100 center adjustment a fresh centered
sheet produced identical coordinates at thresholds 20/55/80. Its candidate
`18bfb4ed1c33` passes fitting gates with `0.518 / 0.890 mm` A0 spatial error,
`0.353 / 0.783 mm` A0 control error, and `0.274 / 0.760 mm` leave-one-out error
with `50.2 %` improvement. The `1.142 mm` maximum correction remains below the
safety bound. Its independent automatic verification was repeatable and reduced
aggregate RMS from `0.550` to `0.486 mm`, but maximum error was `1.171 mm` and
improvement was only `11.6 %`. The formal gate decision is failure, but the
project owner explicitly promoted `18bfb4ed1c33`. Derived profile
`745e3d264cc5` became the default after the owner clarified the 18-inch bed,
15-inch stock, and 14.5-inch drawing geometry on 2026-11-26. Its field reaches
the owner-specified 184.15 mm radius; the outer 19.05 mm annulus is
extrapolated and still requires the edge-band test.

M-01 current evidence: on 2026-09-05 the A-axis motor completed an initial
bidirectional jog at `F120`; `A10` was counterclockwise, `A-10` was clockwise,
and supply current was approximately `0.44 A` with a 2 A limit. The Y axis then
moved north for `Y1` and south for `Y-1` at `F60`, with approximately `0.43 A`
reported for both moves. The X axis moved east for `X1` and west for `X-1` at
`F60`, with approximately `0.42 A` reported for both moves. After ten X
`+5`/`-5` cycles at `F60`, the physical carriage mark returned exactly to its
starting reference. After ten Y `+5`/`-5` cycles at `F60`, the physical Y
carriage mark also returned exactly to its starting reference. The A motor
pulley likewise returned to its starting position relative to the motor after
the repeat cycle set. No noticeable heating was reported at any X, Y, or A
motor or driver; all remained cold to the touch. **M-01 passed for the
conducted low-speed jog and return checks**, with the thermal observation
qualitative rather than instrumented. See
[`2026-09-05-m-01-a-axis-direction-jog.md`](../report/lab-notes/2026-09-05-m-01-a-axis-direction-jog.md).

M-02 current evidence: on 2026-09-05 the A-axis rate ramp completed cleanly at
`F180`, `F240`, `F300`, `F360`, `F420`, `F480`, `F540`, and `F600`. The
mechanism returned exactly to its physical reference mark at both `F480` and
`F540` and remained cool to the touch. The measured supply current at `F480`
was approximately `0.465 A`, at `F540` approximately `0.476 A`, and at `F600`
approximately `0.485 A`. An apparent `0.5 mm` offset was later traced to the
operator moving the pulley during inspection, not to a machine repeatability
failure. The operator reported an audible speed plateau near `F500` and could
distinguish `F495` from the identical-sounding `F500`, `F540`, and `F600`
commands. The initial ioSender configuration confirmed `$113 = 500.000 deg/min`,
so commands above `F500` were planner-limited by that earlier value. The operator corrected
`$103` to `4.44444`, and a later `$$` report confirms it. M-04 then passed the
one-motor-revolution check with `A360 F300` in both directions. With `$113=5000`
and `$123=10 deg/sec^2`, follow-up `A720 F5000` and `A1440 F5000` moves were
smooth but dominated by ramp-up/ramp-down; they do not select a final plotting
acceleration. The same forward/reverse check passed at `$123=25` and `$123=50`
without reported stalls or return-position errors; current and temperature were
not recorded for those steps. A later test at `$113=15000`, `F15000`, and
`$123=4000` was also reported smooth in both directions, but exact travel,
current, temperature, and return position were not recorded. A later
`$113=40000` / `F40000` forward-reverse test reportedly returned exactly to the
mark in both directions and included a sustained-speed section at `$123=4000`;
the motor remained cool to the touch afterward, but it still needs repeated
thermal evidence. A later `$113=80000` / `F80000` forward-reverse test also
reportedly returned perfectly. The operator then reported a smooth repeat at
`$123=6000`; repeated forward/reverse cycles remained non-problematic, and both
the motor and driver remained cool to the touch. Unloaded A-axis motion is
complete through the tested settings; the X-axis rate check remains. See
[`2026-09-05-m-02-a-axis-rate-ramp.md`](../report/lab-notes/2026-09-05-m-02-a-axis-rate-ramp.md).

M-05 current evidence: on 2026-09-05, with `$103 = 4.44444` and the nominal
12:1 bed reduction, the operator marked the bed against a fixed frame reference
and commanded `G1 A4320 F10000`, followed by `G1 A-4320 F10000` in incremental
mode. `A4320` is 12 motor revolutions (19,200 pulses) and was then taken as one
complete bed revolution. The bed mark returned exactly to its starting position after
each forward/reverse check, with no reported lost-step or position error.
**M-05 passed as the coarse unloaded geometric check, but the three P112 surveys
superseded the nominal 4320 with the measured 4331.97 A motor degrees per
revolution (`theta_drive_ratio = 12.03324`).** Pen-engaged force,
magnetic index repeatability, final plotting rate, and instrumented thermal
limits remain separate tests. See
[`2026-09-05-m-05-bed-ratio-check.md`](../report/lab-notes/2026-09-05-m-05-bed-ratio-check.md).

M-02 Y-axis evidence: on 2026-09-05, the operator ran matched `Y5`/`Y-5`
unloaded moves at `F60`, `F120`, `F240`, `F360`, and `F500` after establishing
`G21` and `G94`. All stepped moves completed successfully with no reported
skipped steps, stalls, or jerking. The operator then raised `$111` to `1500`
mm/min and `$121` to `500` mm/sec^2 and reported the resulting motion as
smooth and acceptable. **M-02 passed for the conducted unloaded Y-axis check
and preliminary settings; the X-axis rate check remains.** See
[`2026-09-05-m-02-y-axis-rate-ramp.md`](../report/lab-notes/2026-09-05-m-02-y-axis-rate-ramp.md).

M-03 Y-axis evidence: on 2026-09-05, with `$101=80.000000`, a relative
`G1 Y100 F120` move measured exactly 100 mm with calipers. The matched
`G1 Y-100 F120` move returned exactly to the starting reference mark. **M-03
passed for the conducted Y-axis dimensional check.** See
[`2026-09-05-m-03-y-axis-dimensional-calibration.md`](../report/lab-notes/2026-09-05-m-03-y-axis-dimensional-calibration.md).

M-02 X-axis evidence: on 2026-09-06, the operator selected `$110=1500`
mm/min and `$120=500` mm/sec^2, then ran five matched `X50`/`X-50` unloaded
moves at `F1500`. Motion was reported smooth and returned exactly to the
reference mark with no skipped-step, stall, or jerk symptom. **M-02 passed for
the conducted unloaded X-axis check and preliminary settings.** No temperature
observation was recorded. See
[`2026-09-06-m-02-x-axis-rate-ramp.md`](../report/lab-notes/2026-09-06-m-02-x-axis-rate-ramp.md).

M-03 X-axis evidence: the initial 10 mm measurement was rejected after a
longer caliper check. With `$100=80.000000`, `G1 X100 F300` initially measured
`100.36 mm`; a calculated `79.71303` correction was tried and documented.
The operator later rechecked the axis by caliper, found `$100=80.000000`
accurate, and restored that value as the active setting. **M-03 passed for the
conducted X-axis dimensional check, with `$100=80.000000` as the current
operator-verified value.** See
[`2026-09-06-m-03-x-axis-dimensional-calibration.md`](../report/lab-notes/2026-09-06-m-03-x-axis-dimensional-calibration.md)
and [`2026-09-07-converter-house-sun-and-soft-limits.md`](../report/lab-notes/2026-09-07-converter-house-sun-and-soft-limits.md).

M-06 initial evidence: on 2026-09-06, pen-free matched diagonal X/Y/A moves
were reported perfect at `F15000` and `F20000`; the X/Y carriage and A-bed
marks returned exactly to their starts. **The coordinated-motion repeatability
smoke test passed.** Converter-generated inner/mid/outer-radius timing and
geometry validation remain required. See
[`2026-09-06-m-06-xya-coordinated-smoke.md`](../report/lab-notes/2026-09-06-m-06-xya-coordinated-smoke.md).
Use [`m06-radius-sweep.svg`](../../samples/svg/m06-radius-sweep.svg) for the
next pen-free converter-generated M-06 timing and geometry run. It uses
explicit inner/middle/outer-radius polylines and a reversed middle loop so the
current planner emits both positive and negative A drawing moves. For this
toolhead-disconnected run, leave **Use Z axis** unchecked and temporarily set
both pen commands and both pen delays to blank/zero before generating the
file. Confirm the G54 XY reference and a deliberate temporary A reference,
then inspect the generated first rapid and park target before Cycle Start.
On 2026-09-08, the owner reported that this radius-sweep run completed each
path perfectly and that the post-run `G90` / `G54` / `G0 X0 Y0 A0` command
returned X, Y, and A exactly to their reference marks. This passes the reported
geometry/repeatability portion. Actual bed movement measured 1:15.05 (75.05 s)
versus a 2:40.58 (160.58 s) preview, a 2.14× preview overestimate. Repeat the
timing with like-for-like scope or record inner/middle/outer times before
calibrating the estimator.

### M-06 compensated tracking discriminator

Before another production wave print, run:

```powershell
python tools\make_bed_compensation_motion_test.py
```

Use ordinary letter/A4 paper and one black `0.8 mm` Pigma Micron. Run
`G65 P113` first, confirm `$113=30000`, `$123=6000`, `$376=1`, `$701=0`, then
Cycle Start once at 100 percent override. The program has no pauses.

The eleven-case matrix includes horizontal and vertical parked controls,
uncompensated/compensated normal sweeps, reverse sweeps, Y-dominant sweeps, an
inner-radius pair, and a repeat of the highest-risk compensated case. Every
case redraws the same bed-space path forward and backward at requested `F350`,
`F700`, and `F1200`. Each has overlapping initial/return witness crosses;
rotating pen-up moves occur before and after the traces. Four A0 frame crosses
are drawn before and after the whole matrix to reveal cumulative loss.

Interpret the result as follows:

- All cases and the final frame clean: the repaired mechanics and combined
  motion pass this discriminator; proceed to the next production wave layer.
- Only compensated cases fail: compensation-induced planner dynamics or feed
  planning remains; revise the converter before another production print.
- A fast feed overlay fails while slower overlays pass: the error is
  rate/torque limited.
- Rotating cases fail while XY-only passes: localize residual A-axis mechanics,
  belt compliance, backlash, or torque loss before changing compensation.
- Normal and reverse sweeps differ: investigate direction-dependent backlash,
  belt wind-up, or A coupling.
- Horizontal and Y-dominant cases differ: inspect carriage/drag-chain mechanics
  before changing compensation.
- Mid-radius and inner cases differ: investigate radius-dependent A feed,
  bed-centre error, and runout.
- Witness pairs separate: position was lost during a rotating pen-up move.
- Final frame differs: position was lost cumulatively somewhere in the run.

Procedure and static preflight evidence are recorded in
[`2026-10-25-m-06-compensation-sync-test-plan.md`](../report/lab-notes/2026-10-25-m-06-compensation-sync-test-plan.md).

### M-13 phase-locked wave paper check

Generate the portrait letter-size test:

```powershell
python tools\make_cmyk_wave_coupon.py --letter
```

Run
[`cmyk-wave-letter-test.gcode`](../../samples/gcode/cmyk-wave-letter-test.gcode)
once on a flat, centered, fully taped 8.5 x 11 sheet with one black `0.8 mm`
Pigma Micron. Run `G65 P113` first, confirm `$123=6000` and `$701=0`, set 100%
override, and do not move or retape the sheet during the 16-patch program.
The bed remains parked at A0.

The columns are the four CMYK screen angles. The first three rows test
phase-locked depth at `2.80`, `3.36`, and `4.20 mm`; the bottom row is an
equidistant `3.36 mm` control.

Acceptance:

- Every row in a phase-locked patch begins and crosses its baseline at the
  same horizontal position.
- Tone produces visible differences in row amplitude.
- The three pitch rows show comparable wave rhythm without a shallower
  high-frequency ripple replacing the intended depth.
- Adjacent rows remain visibly separated and never cross.
- The bottom control has exact uniform row spacing.
- All four screen angles satisfy the same criteria.

Procedure, measured geometry, and limitations:
[`2026-10-26-m-13-phase-locked-wave-depth.md`](../report/lab-notes/2026-10-26-m-13-phase-locked-wave-depth.md).

### M-13 fixed-baseline variable-depth paper check

Generate the XY-only versus rotating-bed comparison:

```powershell
python tools\make_cmyk_wave_coupon.py --fixed-baseline
```

Run
[`cmyk-variable-depth-wave-coupon.gcode`](../../samples/gcode/cmyk-variable-depth-wave-coupon.gcode)
once on ordinary paper with one black `0.8 mm` Pigma Micron. Use one
`G65 P113` registration, keep the sheet fixed, set 100 % feed override, and
record the active `$113`, `$123`, and `$701` values. The upper row is the
XY-only control. The lower row repeats the same 0-degree, `3.36 mm` and
`4.20 mm` fixed-baseline geometry under Xθ/Yθ.

Before printing, require
`python tools\check_cmyk_wave_spacing.py <generated-set.json>` to pass for a
normal four-ink set. The coupon itself is a visual discriminator and does not
have a four-ink set manifest.

Acceptance:

- Every patch has one straight, equally spaced row baseline per row index.
- Visible gaps vary by design and correlate with image depth; they are not
  evaluated as a demand for constant instantaneous pitch.
- The **Wave period** control visibly changes the base cycle width, while
  **Period variation** makes dark channel portions shorter and row amplitudes
  deeper, with light portions longer and flatter within the same patch.
- **Depth intensity** visibly increases the light-versus-dark amplitude and
  period contrast without moving any row baseline.
- A vertical tone gradient changes the **number of visible cycles** between
  light and dark rows; amplitude-only variation is a failure.
- Adjacent rows visibly nest crest-to-trough instead of translating as
  parallel curves or crossing.
- All four inks keep the same paper-frame image and phase seed. Different ink
  coverage may open or close a line, while the sinusoid family follows its
  prescribed stationary paper angle. The image mask must remain upright and
  common to all four colors.
- Each ink's post-GCR channel coverage controls where it draws. Changing GCR
  moves ink presence between black and CMY without changing the shared scene
  tone that drives period and amplitude.
- No adjacent rows touch or cross, including under Xθ/Yθ interpolation.
- At a tight pen-clearance pitch, gentler crests are accepted to make room for
  differing row phases; the exact pen-plus-edge check remains mandatory.
- The rotating-bed half produces the same row-baseline pitch and no additional
  contact defect relative to the XY-only half.

This is a new physical gate. Passing software geometry does not yet establish
ink-edge clearance or machine following quality.

### M-13 fixed-bed angular spread and white-paper acceptance

Save a four-ink `waves_fixed` set from the current image recipe, then run:

```powershell
python tools\check_cmyk_wave_spacing.py <name>-set.json
python tools\check_gcode_motion.py --strict <name>-black.gcode
python tools\check_gcode_motion.py --strict <name>-yellow.gcode
python tools\check_gcode_motion.py --strict <name>-cyan.gcode
python tools\check_gcode_motion.py --strict <name>-magenta.gcode
```

The set manifest must record `fixed_per_ink_bed_angles`,
`xy_geometry_mode: shared_paper_frame_bed_rotated_xy`,
`parked_a_rotates_xy: true`, and the K/Y/C/M map. Every file must contain
exactly one startup A command at
`0 / 22.5 / 45 / 67.5` bed degrees multiplied by the `12.03324` drive ratio.
Every later travel and drawing move must be X/Y-only.

Run the four files back to back after one `G65 P113`, without re-registering.
Keep **White paper -> Leave white areas empty** enabled.

Acceptance:

- The fast CMYK preview shows the portrait in one upright paper frame while
  black rows are at 0 degrees, yellow near 22.5, cyan near 45, and magenta
  near 67.5.
- Source-white regions outside the artwork emit no ink in any file.
- Each ink's adjacent rows remain clear on its own angle; crossings between
  deliberately different ink angles are expected.
- Registration crosses remain mutually registered.
- The physical sheet shows a stationary image, the requested sinusoid angular
  spread, and no white-area raster marks. Color-image overprint quality is a
  separate subjective gate.

Evidence for the software side is `WSW-20261203-003`; a physical four-pass
sheet remains pending.

Use [`m06-xy-theta-lettering.svg`](../../samples/svg/m06-xy-theta-lettering.svg)
as a separate pen-free visual strategy check. With the current default r-theta
resolver, its generated command list must contain both `(x_theta)` and
`(y_theta)` draw labels. Those labels describe the selected coordinated
kinematic strategy; they do not denote distinct firmware modes.

[`kindergarten-house-sun.svg`](../../samples/svg/kindergarten-house-sun.svg)
is a larger pen-free visual smoke sample: house, sun, and explicit wavy ground
lines. It is parser-safe (polylines only) and is centered in G54 by the
converter. Its pen-free generated program completed on 2026-09-07 and the
explicit `G90 G54 G0 X0 Y0 A0` return landed exactly on both reference marks.
It does not replace the controlled radius, strategy, or preview-time checks;
see [`2026-09-07-converter-house-sun-and-soft-limits.md`](../report/lab-notes/2026-09-07-converter-house-sun-and-soft-limits.md).

## Toolhead tests

| ID | Test | Pass condition |
|---|---|---|
| T-01 | Toolhead lift/clear and motor/preload physical capability | Every applicable T-01A through T-01J sub-test below is recorded. The full `LIFT_HOME` and normal `PEN_CLEAR` motions stay inside the measured mechanical and electrical envelope; retracts repeatably without a fault, hard-stop contact, unacceptable drift, or an uncommanded pen contact. |
| T-02 | Contact seek | From GP2 home, the bounded seek uses 10 ms pulses to close the 12 mm gap and 5 ms pulses once force rises above about 1 g, each followed by a 300 ms settle. It enters HOLD_FORCE when the settled force crosses the lower edge of the 40 g target band (25 g); there is no separate light-touch detection, back-off, or retune. After normal M5 clearance, the sleeping controller waits 300 ms and captures a fresh 64-sample clear-state tare, then M3 descends directly with 5 ms pulses. It must not enter hold from a timed move. The seek must complete before 100 pulses/60 seconds, or fault with driver asleep; the hard guard remains an absolute 75 g ceiling. Verify switch release within the first 30 pulses. |
| T-03 | Force hold | After E-06, E-07, E-08, T-01, and T-02: a bounded moving-average pulse controller holds the calibrated 25–55 g target band through (a) stationary contact, (b) X/Y translation, and (c) progressively faster constant A rotation. It may use only individual 5 ms corrections, after three same-direction 25 ms-separated out-of-band observations and at most once per 250 ms in either direction, except that more than 20 g of excess force triggers a bounded continuous retract-only UP relief of at most 200 ms that stops at the band edge. Log mean, 95th-percentile absolute error, peak force, pulse count/reversals, and faults. No sustained limit cycle, hard-force trip, or uncommanded contact loss is allowed. Demonstrate that the dominant bed-rotation disturbance is within the measured loop bandwidth; otherwise reduce speed or add mechanical compliance before considering feed-forward. |
| T-04 | Missing-paper fault | Seek timeout enters FAULT |
| T-05 | Overforce fault | Immediate safe response |
| T-06 | Sensor disconnect | Safe response and visible fault |

### T-01 motor/preload physical-capability sub-tests

**Purpose:** establish the measured mechanical, force, motor, and electrical
limits that the pressure controller must obey. This is a commissioning test,
not permission to change a firmware constant from a nominal spring dimension.
The previously documented spring candidate was nominally 0.027 in wire x
0.295 in outside diameter x 1.19 in free length. It was replaced on
2026-09-04. The currently installed candidate is owner-reported as 0.4 mm
wire diameter x 7 mm outside diameter x 25 mm free length. Measure the
installed part rather than assuming either catalogue/owner-reported set of
dimensions is exact.

**Safety gates:** T-01A may be performed unpowered. E-05 and the basic
open-loop direction portion of T-01 must pass before powered motion. E-06
(current-limited loaded-actuator test), E-15 (loaded 6 V rail), and E-07
(repeatable force calibration) must pass before endurance, force-envelope, or
force-control conclusions are accepted. Use a guarded travel range that stops
short of both the spring's solid height and the mechanism's hard stops. Keep a
digital scale or equivalent calibrated force fixture under the pen for every
loaded test; never hand-stall the actuator.

**Previous LIFT datum superseded (2026-09-04):** the prior spring candidate
had `L_free = 1.190 in` and a proposed `x_lift = 0.535 in`, yielding
`L_lift = 0.655 in`; the then-installed pen tip was measured 0.1885 in above
the bed. Those values are historical to the removed spring and are not
approved for the current assembly. The new 0.4 mm x 7 mm x 25 mm candidate has
no approved LIFT compression, clearance, or safe travel endpoint yet. Re-run
T-01A before powered motion into preload. Interchangeable pens and pencils
may still sit at different clamp heights.

**T-01A partial geometry result (2026-09-08):** the current spring measures
`L_free = 25.00 mm` outside its housing and `20.37 mm` installed and unloaded in its
housing, with a direct repeat of `20.29 mm` on 2026-09-09, giving approximately
`x_unloaded = 4.7 mm`. Its reported full-compression length is
`1.95 mm`. The photos confirm these are the two spring-seat separations within
the assembled mechanism: the motor-controlled compression span is therefore
`20.37 - 1.95 = 18.42 mm`. The 25.00 mm free length only establishes the
4.63 mm captured preload at the unloaded position; it is not the commanded
travel span. The 1.95 mm lower position is a hard housing endpoint, not a
normal `L_min` or a measurement of free-spring `L_solid`; it can coincide with
a housing hard stop, near coil bind, or both. Measure `L_lift`, `L_contact`, a
chosen working `L_min`, margins from the 1.95 mm endpoint, and compression
direction before powered preload motion. Obtain free-spring `L_solid` or its
specification before assigning final coil-bind margin or force limits.

**Force-path terminology (2026-09-04):** in the current geometry, the spring
is not assumed to be compressed while the pen is floating clear of the paper.
When the pen contacts the paper, the paper reaction drives the pen carriage
upward and the carriage compresses/loads the spring against the N20-side cup or
housing. Use `x_contact` and `F_contact` (the writing-force condition) for this
case. Use `F_preload` only if an intentional off-paper assembly compression is
actually measured. If the M4 heat-set/leadscrew carries the axial load without
the spring length changing, the spring is being bypassed and the mechanism is
not acting as a series-compliant force path; correct that before claiming
spring-based force control.

| Sub-test | Procedure and values to record | Pass condition / resulting control input |
|---|---|---|
| **T-01A — geometry and preload reference** | With power off, measure actual free spring length `L_free`, installed spring length at unloaded LIFT `L_lift`, at first pen contact `L_contact`, and at the greatest intended compression `L_min`. Record spring solid length `L_solid` from a manufacturer specification or a cautious dedicated compression measurement. Record the direction of compression under upward pen/paper force; do not infer it from lead-screw position alone. Calculate `x = L_free - L`, `x_lift`, `x_contact`, `x_max`, and the remaining solid-height margin `L_min - L_solid`. Photograph/mark the repeatable LIFT reference. | Every length, force direction, and safe travel endpoint is known; `L_min` remains above `L_solid` with a documented mechanical margin. These values set the firmware travel soft limits and distinguish unloaded lift from paper-contact compression. |
| **T-01B — installed spring force curve and hysteresis** | After E-07 establishes the scale-to-filtered-HX711 conversion, at no fewer than five evenly spaced compression points from the least to greatest intended compression, measure force with the spring installed in its real force path. Include the paper/scale contact condition if the spring is only loaded when the carriage is pushed upward by paper. Run at least three increasing/decreasing cycles, returning to the verified LIFT reference between cycles. Record applied force, length/position, load-cell raw reading, filtered force estimate, and any guide or linkage motion. Fit or tabulate the local force curve; do not assume a single linear rate if the mechanism is nonlinear. | Determine `F_contact = F(x_contact)` and, only if off-paper compression is intentionally present, `F_preload = F(x_lift)`, plus `F_min`, `F_max`, effective spring rate or lookup table, and increasing/decreasing-path hysteresis. The intended writing-force range is inside the measured range without coil bind, force-path bypass, or linkage slip. |
| **T-01C — static motor hold at contact force** | After E-06 and E-15, place the pen on a paper or digital-scale fixture and slowly move into contact until the selected `F_contact` is reached. Do not press the LIFT_HOME switch. Record carriage/spring position, pen force, rail voltage, motor/driver current, and motor/driver/regulator temperature at the start and after a defined hold dwell. Repeat once with the driver disabled only if the mechanism is guarded, to determine whether the leadscrew is self-locking and whether the carriage back-drives. The prior 0.18 A result was measured while pressing the LIFT_HOME switch at the travel endpoint and is not a T-01C contact-force measurement. | T-01C remains open until the selected contact force is held for the defined dwell with position/force/rail/current/temperature and drift recorded. If force remains stable with the motor disabled, the leadscrew is mechanically holding the load and active motor hold current may be near zero; if force decays, record the enabled hold current required to prevent back-drive. The endpoint-stall result remains separate bounded E-06 evidence. |
| **T-01D — retract motion reserve** | Starting from the greatest intended opposing-spring force, increase retract pulse width/PWM or speed in small documented steps. At each setting record retract time, current peak, position reached, force/clearance, and any driver fault. At the selected setting, perform at least 30 full `PEN_CLEAR`-to-work-range-to-`PEN_CLEAR` cycles with the normal payload. | Select a retract command below the first unreliable setting, with documented force/current/thermal margin. All 30 cycles reach `PEN_CLEAR` without a fault, hard-stop contact, lost reference, or uncommanded pen contact. This sets maximum retract effort and the minimum M5 dwell; it does not validate `LIFT_HOME`. |
| **T-01E — command-to-force and pulse response map** | Characterize the actuator's global motion limits with a representative pen or guarded force fixture: small up/down pulses at the intended preload and low/nominal/high force regions. Record command direction, PWM, pulse width, initial/final position, initial/final force, response delay, settle time, overshoot, and reversal/backlash. Do not assume the force change per pulse is universal across tools. Each new pen, marker, or pencil receives a short bounded response check during T-01J rather than repeating the full map unless it falls outside the established range. | Establish global minimum repeatable pulse, maximum safe pulse, directional backlash, and settle delay for the actuator. Record any per-tool force-response correction needed by T-01J. The load cell remains the force authority; these measurements bound pulse duration, correction rate, deadband, and anti-windup behavior for T-03. |
| **T-01F — control-envelope record** | Consolidate global actuator values and per-tool settings in the lab note: `L_free`, `L_solid`, `L_lift`, `L_contact`, `x_lift`, `x_max`, solid-height margin, force curve/rate, `F_preload`, global friction/stiction threshold, backlash, global minimum/maximum pulse, retract time, maximum tested current, rail-voltage minimum, temperatures, hold drift, selected dwell, and each tool's `F_target`, contact/release thresholds, and any bounded pulse override. State the source/test date for each value. | The table supplies every non-TBD physical value needed to configure force limits, travel limits, seek timeout, pulse bounds, correction cadence, LIFT dwell, and the T-03 acceptance band without pretending that one pen's pulse-to-force curve applies to every tool. Any unknown or failed value remains a commissioning gate rather than a firmware assumption. |
| **T-01G — LIFT-home switch** | Before connecting to the Pro Micro, meter-check the selected terminals: open when released and closed when the actuator flag presses the switch. Then wire the dry contact only between `GP2` and `TOOL_GND`, enable `INPUT_PULLUP`, and record at least ten slow retract cycles. Record trigger/release position relative to a documented mechanical LIFT datum, repeatability, debounce behavior, and timeout behavior if no trigger occurs. | All ten cycles report `GP2` LOW only when the moving-carriage flag presses the fixed switch, at a repeatable LIFT position before the separate mechanical backstop. A missing or implausible transition faults/stops retraction. This input is a position reference, not a hard stop; do not use it until the current spring's solid-height and backstop margins are verified. |

**T-01G partial installation result (2026-09-08):** the selected normally-open
contact meter-tested open released and continuous pressed. It is installed
between `GP2` and adjacent local `TOOL_GND`. Firmware configures GP2 with
`INPUT_PULLUP` and reports `lift_home=1` only when the switch is pressed; it
does not yet command or stop motor motion. The motor-safe UART1 diagnostic
passed at 115200 baud: `lift_home=1` pressed and `lift_home=0` released. Ten
slow powered retract cycles remain required.
Use `t01g_lift_home_uart` to isolate the GP2/GP20 path if the integrated sketch
does not produce readable service telemetry; it drives no motor-related pin.

**T-01G guarded-cycle result (2026-09-09):** With the 6.0 V supply limited to
0.20 A and the bounded E-07B service sketch at 20 ms per pulse, all ten
powered cycles released GP2 after six physical down pulses and first asserted
it after nine physical up/retract pulses. Manual `h` reads were stable at
`lift_home=1` at the pressed position. The actuator slept after every pulse.
This passes the observed switch polarity and repeatability portion only.
Trigger/release positions relative to measured spring length, the backstop
margin, stable released-state samples on every cycle, and missing-trigger
timeout/fault behavior remain open; GP2 must remain telemetry-only.

**T-01A/T-01G position result (2026-09-09):** lead-screw/heat-set-nut gap
measured `7.23 mm` at first `lift_home=1` assertion and `7.97 mm` at first
release, a `0.74 mm` observed switch window. These are not spring-seat lengths.
**Measured `L_solid` is 3.75 mm (2026-09-09):** the spring compresses only
under upward pen/paper contact force, making solid height a contact-force bound
instead of a retract-travel bound. Measure actual spring-seat lengths before
calculating preload or compression margin.
| **T-01H — M5 release and clearance pulse** | With E-07 force calibration active and a scale/paper fixture under the pen, start from stable contact and command normal M5. Record the signed filtered force trace, `F_contact_on`, `F_release_off`, release debounce, retract command, the elapsed release-to-pulse boundary, extra clearance-pulse PWM/duration, the stopped 300 ms settle plus fresh 64-sample clear-state tare, pen-tip gap after stopping, and any mark/drag during a representative pen-up travel move. The source now uses a 200 ms (estimated 3.50 mm) post-release pulse, raised from 130 ms by owner direction on 2026-11-02; do not accept the new value without measurement. Repeat at least 30 M3-contact/M5-clear cycles. `LIFT_HOME` switch contact is not expected during this test. | `F_contact_on` and `F_release_off` have a measured hysteresis margin; release is detected repeatably before the pulse; every non-GP2 cycle completes its fresh clear-state tare; the calibrated pulse leaves the pen clear throughout the representative travel without contacting the distant switch; all 30 cycles complete without fault, drag, or uncommanded paper contact. These values authorize normal high-cycle M5 `PEN_CLEAR` behavior. |
| **T-01I — saved force profile and startup baseline** | After E-07, T-01E, and T-01H produce accepted values, record a versioned calibration profile containing the load-cell slope/direction, `F_contact_on`, `F_release_off`, `F_target`, `F_max`, debounce, pulse bounds, and clearance-pulse command. Commit it only through an explicit local service action and record its identifier/checksum. Perform at least five complete power cycles. On each boot, run `LIFT_HOME`, verify the profile identifier/checksum before force control is enabled, collect a fresh no-contact baseline in RAM, and then use the scale fixture to check one low and one nominal commanded force. Query the stored profile again after every cycle. | All five boots reload the identical valid profile; each RAM baseline is within the documented no-contact/noise acceptance band; the low and nominal scale checks stay within their documented force tolerance; invalid/missing profile or implausible baseline leaves force control disabled/faulted; and the stored identifier/checksum remains unchanged until another explicit service calibration commit. This authorizes the profile for normal operation, not an automatic re-calibration. |
| **T-01J — interchangeable-tool contact and clear preflight** | For each intended pen, marker, or pencil type and its allowed clamp-height range, run: `LIFT_HOME`; no-contact baseline; guarded low-force seek to the current paper/scale fixture; a short bounded response check using the global T-01E pulse limits; normal M5 release plus clearance pulse; then a representative pen-up travel move. Record tool identity, clamp setting, first-contact force, seek travel/time, selected `F_target`, `F_contact_on`, `F_release_off`, any per-tool pulse override, clearance-pulse command, post-clear force band, mark quality, and any drag. Repeat enough M3/M5 cycles to expose stiction or missed release; never use normal M5 to reach the home switch. | Every tested tool reaches contact before its seek limit, stays below `F_max`, releases into the clear band, and completes representative pen-up travel without drag or switch contact. The load cell closes the force loop; no universal pulse-to-force curve is required. Record a separate approved target-force/clearance setting for each tool type, with a per-tool pulse override only when the bounded response check requires it. A failure leaves that tool/profile combination disabled pending correction. |

**T-01H partial result (2026-09-23):** with the pen installed and paper under
the tip, repeated `M3`/`M5` cycles were commanded through ioSender (about
10-20), jogging X/Y a few mm between each `M5` and the next `M3`. Every `M5`
left the pen clear enough that the inter-stroke jog made no mark, every `M3`
returned to contact, and no cycle faulted. This validates the staged 57 ms
clearance behavior for the supervised bench build. Still open for a full
T-01H: the measured pen-tip gap, the force trace and `F_contact_on` /
`F_release_off`, the exact cycle count, and the 30-cycle formal record. The
`PEN_CLEAR_VALID` gate stays false until that measured record exists.

**T-01H clearance evidence (2026-09-25):** several complete letter prints
exercised hundreds of `M3`/`M5` cycles with pen-up travel between strokes and
lines. After each 57 ms clearance pulse the pen settled clearly above the
paper, with no drag, marking, or stray contact observed, and the cycle count
far exceeds the 30 required. The operator measured the pen-tip gap after `M5`
at approximately 1.75 mm, and a four-cycle bench capture recorded contact at
~40-47 g (`F_contact_on`) and release clearing to ~0 g (`F_release_off`), with
the 3-window release debounce completing each time. **T-01H is accepted** and
`PEN_CLEAR_VALID` is flipped true. Neither the gap nor the thresholds depend on
the pen. See
`docs/report/lab-notes/2026-09-25-t-01h-clearance-confirmed-across-print-runs.md`.

**2026-10-02 clearance increase (re-verification open):** the operator reported
drag marks during pen-up travel on production prints at the T-01H-accepted
57 ms, so `PEN_CLEAR_EXTRA_LIFT_MS` was raised to 70 ms (about 1.2 mm at the
E-09F 1.75 mm per 100 ms rate). Release, debounce, and the fresh clear-state
tare are unchanged; the open items are a repeat no-drag run and a direct
pen-tip gap measurement on this build. `PEN_CLEAR_VALID` stays true because the
change only increases clearance above the accepted value. See
`docs/changes/rp23cnc-software/2026/2026-10-02-raise-m5-clearance-to-70ms.md`.

**2026-10-23 clearance increase (re-verification open):** the operator still
reported insufficient pen clearance between moves at 90 ms, so
`PEN_CLEAR_EXTRA_LIFT_MS` was raised to 130 ms. At the E-09F rate this targets
about 2.28 mm above the release point, 0.70 mm more than the 90 ms setting.
Release, debounce, and the fresh clear-state tare are unchanged;
`PEN_CLEAR_VALID` stays true because the change only increases clearance above
the T-01H-accepted 57 ms behavior. The outstanding acceptance checks are the
measured pen-tip gap, 30 no-drag M3/M5 cycles, first-try contact acquisition,
and confirmation that the larger warm-seek travel remains inside its bounded
budget. See `RPSW-20261023-001`.

**2026-10-29 v3 auto-sheet failure:** the completed dense v3 photo visibly
contains one long pen-up drag. It was preceded by `M5` and
`G65 P115 Q1 A1 W2`. An automated contrast check raised four additional
candidates, but visual review did not confirm them. The deployed toolhead
binary was not captured, so this does not yet prove whether the 130 ms source
setting was active. Corrected compact-photo registration and per-mark template
matching make the 819 station coordinates repeatable across thresholds, but
the resulting profile still fails the A0 spatial and leave-one-out gates.
Confirm the flashed build and rerun the 30-cycle no-drag check before changing
the clearance pulse again. See
`docs/report/lab-notes/2026-10-29-m-12-dense-v3-auto-pen-up-drag.md`.

**2026-11-02 clearance increase (re-verification open):** the project owner
directed `PEN_CLEAR_EXTRA_LIFT_MS` to increase from 130 ms to 200 ms. At the
E-09F rate this targets about 3.50 mm above release, 1.23 mm more than the
130 ms value. `PEN_CLEAR_VALID` remains true because the value only increases
clearance beyond the T-01H-accepted behavior, but the new height is not yet
physically accepted. Required evidence is a direct pen-tip gap measurement,
all 30 no-drag cycles, first-try M3 contact, confirmation that GP2 is not
pressed during ordinary M5, and a check that the longer warm seek remains
inside the 100-pulse/60-second budget. See `RPSW-20261102-001`.

Use `samples\gcode\pen-clear-no-drag-30.gcode` for that repeat. It draws 30
isolated witness strokes on ordinary paper and jogs at `F300`, `F1000`, and
`F3000`, with one initial Cycle Start and no manual pauses.

**T-02 supervised home-origin seek (source implemented; bench test pending):**
With paper/scale under the pen, adequate pen clearance, the power cutoff
reachable, and the service UART open, send `p` and confirm
`pressure=LIFTED`, `lift_home=1`, and no fault. `tare_valid=0` at full home is
expected. Send `e` once. The controller must first release GP2, report
`HOME_RELEASE_TARE_SETTLING`, wait one second, and take its released-state
tare before it evaluates surface force. It then moves in individual 10 ms DOWN
pulses while far from the paper and 5 ms pulses once force rises above about
1 g, with a 300 ms
sensing settle. Use `p` occasionally to read
`home_seek_pulses=<completed>/100`; do not turn on the continuous `v` stream
unless needed. The seek must transition to `HOLD_FORCE` when the settled force
crosses the lower edge of the 40 g target band (25 g), below the 75 g hard limit. The
switch must release within 30 pulses. A 100-pulse/60-second limit or
sensor/force error must result in
`FAULT` with the driver asleep. Keep the hand at the cutoff and do not send `c`
until the cause and physical pen position are checked. After inspection, `c`
must perform only the bounded UP recovery to GP2, never resume DOWN seeking.
It must latch manual M5 so a held GP29 M3 cannot automatically start another
seek. Do not repeat the test until the tool is visibly clear and the fault is
understood.

For every T-01 sub-test, use the lab-note template and include the exact test
sketch/build, supply current limit, PWM/pulse settings, instruments, raw
readings, photos, and unsuccessful attempts. Do not start T-02 or tune T-03
until T-01F identifies a safe working envelope, T-01G establishes a repeatable
`LIFT_HOME` reference, T-01H establishes normal M5 `PEN_CLEAR` behavior,
T-01I verifies the saved profile plus RAM-only startup baseline, and T-01J
establishes the selected interchangeable-tool settings.

**Actuator replacement hold (2026-09-09):** 6 V 400 RPM and 1000 RPM N20
replacement candidates are ordered. Pause loaded contact, force, hold, retract,
and pulse-response characterization on the installed 200 RPM motor: speed and
gear ratio can alter torque reserve, current, self-locking, backlash, and every
command-to-force result. On receipt, first verify physical compatibility and
repeat E-05, guarded E-06/E-15, direction, GP2 travel, and the T-01 envelope
for the selected motor. Sensor-only work remains valid when it does not depend
on actuator motion.

**Historical endpoint-stall observation (2026-08-30; owner clarification
2026-09-04):** with a spring installed, the owner reported approximately
0.019-0.050 A during retraction. The 0.18 A reading occurred only after the
motor retracted until it could travel no farther and pressed the LIFT_HOME
switch. It is an endpoint-stall current, not the current required to hold a
selected operating preload; no T-01C preload hold was measured. The spring
identity and compression at that test were not recorded. These observations do
not qualify the current 0.4 mm x 7 mm x 25 mm spring; repeat T-01A and the
loaded E-06/T-01C/T-01D checks after establishing its safe compression range.
Do not use a fully compressed spring or a switch-pressed stall as a normal
operating point. The normal operating measurement is the paper-contact force,
not this switch-pressed endpoint current. See
[`2026-08-30-t-01-preload-current-observation.md`](../report/lab-notes/2026-08-30-t-01-preload-current-observation.md).

## Integrated tests

- M3 seeks contact and reaches stable force before drawing.
- Normal M5 establishes `PEN_CLEAR` from the load-cell release threshold plus
  its calibrated clearance pulse before travel. Boot/recovery invokes the
  separate `LIFT_HOME` switch reference before machine homing or a magnetic
  scan move.
- E-stop and reset leave the toolhead safe.
- Toolhead workload does not create measurable lost steps or unacceptable jitter.
- Normal startup uses X/Y switches plus the full controller-resident center
  raster and A registration; no Windows converter or separate host script is
  in the real-time sequence.
- Calibration pattern dimensions, force traces, and magnetic diagnostics are
  saved for the report.
