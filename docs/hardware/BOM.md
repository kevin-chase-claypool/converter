# Hardware Inventory

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Main directory](../GUIDE.md) · [Lab notes](../BENCH.md) · [Design decisions](../DECISIONS.md)

Physical connections are maintained in
[`WIRING_TABLE.md`](WIRING_TABLE.md), with the current power topology summarized
in [`POWER_DISTRIBUTION.md`](POWER_DISTRIBUTION.md). The BOM says what parts
exist; the wiring table says exactly how each conductor is connected and whether
it has been verified.

## Current build

**December 27, 2026** · [Build photo](https://github.com/kevin-chase-claypool/converter/blob/main/docs/images/xy-theta-plotter.png) · [Motion](#motion-hardware) · [Pi and display](#hmi-power-hardware) · [Camera](#vision-endpoint-hardware) · [Toolhead](#toolhead-hardware) · [Open questions](#open-questions)

Quantities below include purchase packs, earlier revisions and test equipment.
For one machine, count the installed assemblies here. The detailed tables
retain the ordering references and alternatives.

| Assembly | Qty | What is on the machine |
|---|---:|---|
| [Rotating bed](MECHANICAL_FRAME.md) | 1 | 18-inch PETG-CF disc, 720-tooth ring and 60-tooth drive pulley. Nominal reduction 12:1. |
| XY gantry | 1 | Two linear axes, 10 mm GT2 belts, two 20-tooth drive pulleys and a moving cable chain. Belt lengths and rail cut lengths remain open. |
| Motion channels | 3 | X, Y and A (bed rotation). One NEMA 17 and one driver per axis. The pen actuator is separate. |
| Registration magnets | 2 | Center reference and perimeter index, sensed by the toolhead TMAG5273. |
| [Controller](../../firmware/grblhal/README.md) | 1 | RP23CNC with W5500 Ethernet and grblHAL. |
| [Toolhead](TOOLHEAD_MECHANICS.md) | 1 | MGN9C carriage, spring, threaded N20, DRV8833, 300 g load cell, CS1238 and SparkFun Pro Micro RP2350. |
| Controls | 1 set | Two wired XY limit switches, one latching stop and one three-channel PC817C interface. |
| Power and electronics drawer | 1 set | S-120-12 supply, HD064RT distribution, D36V50F6 and S7V8F5 regulators, sliding tray. |
| [Operator station](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/hmi/README.md) | 1 | Raspberry Pi 4B, Touch Display 2 and X728 UPS. |
| [Machine network](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/integration/MACHINE_NETWORK.md) | 1 | Three-port PoE switch linking the Pi, RP23CNC and ESP32-P4. Exact switch model unconfirmed. |
| [Fixed camera](https://github.com/kevin-chase-claypool/converter/blob/main/CAMERA_CALIBRATION_HANDOFF.md) | 1 | West-side 3030 cantilever, ESP32-P4-POE-ETH and OV5647. No moving camera gantry. |

**Outside the installed count** — the IMX477 replacement, printable fiducial
ring, alternative motors, spare boards, Pico 2 and 5 N reference fixture.
The September actuator tests and October motor proposal do not identify
every motor fitted today.

## Motion hardware

| Qty | Item | Known information | Status | Verification needed |
|---:|---|---|---|---|
| 1 | RP23CNC / RP23U5XBB V1.01 with Assembly and Ethernet Kits | Received Brookwood Design variant `48493912129751`; front silkscreen confirms `RP23U5XBB V1.01`. Overview photographs show installed terminal strips, basic headers, and two Wiz850io sockets. Supplied Ethernet module shows a Wiznet W5500 IC and two six-pin rows. | in service | Ethernet is installed. See the [controller link test](../report/lab-notes/2026-09-28-direct-ethernet-link-bring-up.md). |
| 1 | MEISHILE `S-120-12`, Amazon ASIN B0781ZJ7GP | Received enclosed constant-voltage supply. Unit markings identify model `S-120-12` with seven terminals: `L`, `N`, protective earth, two `-V`, and two `+V`; `+V ADJ` is beside terminal 7. Listings specify 100-240 VAC input, 50/60 Hz, 12 VDC, 10 A, 120 W nominal. | in use | Supply chassis continuity documented. Loaded current and thermal margin remain open. |
| 1 | HCDC `HD064RT` DIN-rail 8-channel DC fuse distribution module | Installed module; 5-32 V DC, eight pluggable fused outputs, 20 A aggregate specification, and factory 3 A fuses. Owner allocation: `OUT1` RP23CNC, `OUT4` D36V50F6, `OUT6` X TB6600, `OUT7` Y TB6600, `OUT8` A TB6600; `OUT2`/`OUT3`/`OUT5` unused. Owner-selected starting fuse values: 3 A each for `OUT6`/`OUT7`/`OUT8`; physical fitted values remain to be confirmed. The six TB6600 branch conductors are owner-reported 20 AWG. | installed | Confirm fitted fuse values against branch measurements. See [power distribution](POWER_DISTRIBUTION.md). |
| 1 | mxuteuk `HB2-BS544` 22 mm 2NC latching mushroom E-stop | Purchased 2026-08-11. Two independent normally-closed contact pairs, push-to-stop/twist-to-release. NC-A is allocated to the manual-supported RP23CNC Halt input; NC-B is unused/insulated. | installed · E-19 passed | [Halt test](../report/lab-notes/2026-09-08-e-19-estop-iosender-configuration.md). The controller halt leaves the power rails energized. |
| 3 | STEPPERONLINE 17HS15-1504S-X1 | Bipolar NEMA 17, 1.8 deg, 1.5 A/phase, 45 Ncm, 4 wires. X/Y use confirmed GT2 20-tooth motor pulleys; A uses the 60T-to-720T (12:1) bed drive. | original set | Three motor positions total. Confirm the present model on each axis before ordering replacements. |
| 2 | LDO `42STH48-2804AH` | Planned Y- and A-axis motors. Two-phase bipolar NEMA 17, 1.8 deg, DC 2.8 A/phase rated current, 0.7 ohm phase resistance, 0.6 mH phase inductance, 4.2 kg-cm holding torque, four leads, Class H insulation. Official LDO page identifies the optional `S80` variant similarly. | proposed pair | The [earlier inventory](https://github.com/kevin-chase-claypool/converter/blob/main/camera-inspection/hardware-inventory.md) also records 42STH48-2804AC-R as acquired. Check suffix and fitted axes. Do not count these as additional axes. |
| 3 | Amazon ASIN B0FQ5GBNZ1 | Step/direction driver set, listed as TB6600. Model-specific switch settings depend on the actual driver and motor pair. | three driver positions | The wiring table identifies TB6600 units for X, Y and A. Verify the physical labels and settings, especially X/Y where earlier records name TMC2209s. |
| TBD length | KWANGIL 20 AWG 4C AMESB shielded cable, Amazon ASIN B0GVBF51Q7 | Purchased 4-conductor UL2464-style shielded cable for the X NEMA17 phase wiring; listing identifies flexible stranded tinned-copper conductors, overall shield with drain, and tinned-copper braid (`OS+Drain+TC BRD`). X is the only motor cable with a grounded sheath: driver-side Phase A is black/green and Phase B is red/white, with white continuing the motor's blue B- lead. Y/A use unshielded leads, retaining black/green and red/blue coil pairs. | purchased | Confirm received gauge/markings, flexibility in the drag chain, conductor colors, drain-wire continuity to shield, and fit through strain reliefs/connectors before any future replacement. X cable shielding is documented in the master wiring table. |
| 2 | HiLetgo KW12-3 roller-lever microswitch, Amazon ASIN B07X142VGC | One X and one Y home/limit switch, wired through COM and NC. | installed · input tested | [F-04 live input test](../report/lab-notes/2026-08-22-f-04-x-y-limit-live-input-test.md). |

Motor lead colors from the manufacturer listing:

| Phase | Positive | Negative |
|---|---|---|
| A | Black | Green |
| B | Red | Blue |

Do not energize a driver until coil pairs are confirmed with an ohmmeter.

## HMI power hardware

| Qty | Item | Known information | Status | Verification needed |
|---:|---|---|---|---|
| 1 | Raspberry Pi 4 Model B Rev 1.5, 2 GB | Runs the operator interface and Pi sender. | deployed | [Host and display test](https://github.com/kevin-chase-claypool/converter/blob/main/docs/report/lab-notes/2026-12-14-rpi4-hmi-display-power.md) |
| 1 | Raspberry Pi Touch Display 2, 7 inch | Portrait 720 × 1280 touchscreen, DSI ribbon and panel power lead. | deployed | [Touch and browser controls](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/hmi/README.md) |
| 1 | Geekworm X728 V2.5 two-cell 18650 UPS HAT | Raspberry Pi 40-pin UPS board in service on RPI4-HMI. I²C1 contains a MAX17043 fuel gauge at `0x36` and DS1307 RTC at `0x68`; GPIO16 controls charging when jumper position B (`CHG Ctrl`, SW(3)–SE(4)) is open. Position A (`Auto ON`, NW(1)–NE(2)) remains fitted. GPIO16 polarity, service reboot persistence, and a physical charge cycle were bench-verified on 2026-12-14: charging enabled at `74.88%` and disabled at `80.26%`. | verified | Identify the installed 18650 cell model/capacity; measure battery-only runtime and thermal clearance in the enclosure; integrate a verified low-battery shutdown; confirm behavior when the Pi is powered off with `CHG Ctrl` open. |

The X728 has two 18650 positions. Cell make, capacity and runtime remain unconfirmed.

## Vision endpoint hardware

| Qty | Item | Known information | Status | Verification needed |
|---:|---|---|---|---|
| 1 | Three-port Ethernet switch with PoE | Pi, controller and camera endpoint. | installed | Steloproad was shortlisted. Confirm the label and supply model. |
| 1 | Fixed camera bracket | Inverted L built from 3030 extrusion. | installed | Record extrusion lengths and mounting offsets. |
| 1 | UeeKKoo ESP32-P4-POE-ETH, Amazon ASIN `B0FN7JQ2V8`, pre-soldered headers | ESP32-P4 revision 3.2 with 32 MB flash and PSRAM, PoE module and Ethernet; boots from internal flash without USB or microSD. Signed firmware `0.2.29` runs from `ota_1` with `esp_video 2.4.1` and `esp_cam_sensor 2.4.0`, reports the IMX477 `ready` at `1920x1520`, and directly plus through the Pi returns live upright unmirrored landscape JPEG stills/preview. The fixed camera is at the closest height that clears the moving pen. | installed · PoE, OTA, IMX477 capture and safe-height limit verified | Exposure/white balance, metrology cadence, sustained load, thermal margin and measurement accuracy still need physical qualification. |
| 1 | Waveshare OV5647, ASIN `B071VSVY5X` | Adjustable-focus camera with CSI ribbon. Historically verified at `800x1280` through firmware `0.2.19`; its MMAP capture path remains compiled. | replaced by installed IMX477; retained as spare | Not re-tested after the camera swap. |
| 1 | Optical fiducial ring / integrated bed inlay | Separate revised ring files remain available. The integrated-bed 3MF puts twenty tags plus the 15-inch circle and portrait/landscape paper guides into the original Onshape bed as a 0.20 mm flush inlay, without adding thickness or cutting the magnet area. | slicer-safe integrated two-color 3MF generated; full slice verified; unprinted | [Integrated-bed print and fit notes](https://github.com/kevin-chase-claypool/converter/blob/main/camera-inspection/fiducial-ring/integrated-bed/README.md) |
| 1 | Arducam Mini 12.3MP HQ Camera IMX477 with low-distortion M12 lens, Amazon ASIN `B0B1MN721K`, Arducam model B0271 | Installed 1/2.3-inch 4056x3040 IMX477, 3.9 mm M12 lens, listed 75° horizontal FOV, F2.8, manual focus, 2-lane MIPI CSI-2, 25x24 mm board, SCCB `0x1a`, chip ID `0x0477`, physically rolled 90° counter-clockwise on the fixed west mount. Firmware `0.2.29` disables sensor mirror/flip and returns upright unmirrored `1920x1520` landscape at JPEG quality 80; the desktop HMI displays it directly with no rotation. Mount is at the closest safe height above the moving pen and was manually refocused there until headline/small text were readable. | installed · orientation, unmirrored ISP/JPEG, short-run capture, pen-clearance limit and final-height focus verified | Record exact lens-to-bed distance, then measure intrinsics/distortion, exposure/AWB quality, true FOV, bed-center-to-ring coverage, fiducial decode margin, ring installation and final metrology qualification. |

## Electronics mounting hardware

| Qty | Item | Known information | Status | Verification needed |
|---:|---|---|---|---|
| 1 | Tecmojo `14130201` sliding rack shelf, Amazon ASIN `B0BMW9V6MS` | 1U cold-rolled-steel shelf for a four-post 19-inch rack; published width 482.6 mm, shelf depth 350 mm, adjustable rack-post depth 350-500 mm, body height 44-44.45 mm, and capacity 110 lb / 50 kg. Reference STEP models and modeling limits are documented in [`cad/README.md`](cad/README.md). | drawer fitted · SKU unconfirmed | The drawer is visible in the December 27 build photo. Check the shelf label and actual travel before reusing the reference CAD. |

## Signal interface hardware

| Qty | Item | Known information | Status | Verification needed |
|---:|---|---|---|---|
| 1 | B07WFGTNQC 4-channel optocoupler isolation / voltage-converter module | Amazon listing describes 3.3 V or 5 V control inputs and a 3.6-24 V output side. That output specification does not establish safe direct compatibility with an RP2350 3.3 V GPIO input. | rejected | Retain only as a spare or bench-test item; do not use it in the RP23CNC-to-Pro-Micro harness without a separately verified 3.3 V-safe output circuit. |
| 50 | BOJACK PC817C DIP-4 optocouplers, Amazon ASIN B08CXRHDHP | Purchased 2026-08-06. Listing identifies phototransistor output, 2.54 mm DIP-4 package, and a 50% minimum CTR at `I_F = 5 mA`. Three parts are allocated to the interface board. | purchased | Inspect package markings; bench-test representative parts with the actual 5 V and 3.3 V drive circuits before installation. |
| 1 | Custom three-channel PC817C minimum-wire module, 40.16 × 22.65 mm envelope | Current source: `hardware/pc817-interface/pc817-perfboard-v2-minwire.kicad_pcb`, matching schematic, `PERFBOARD_BUILD.md`, and `PRO_MICRO_JST_HARNESS.md`. Two controller-to-toolhead channels feed GP29 and GP28; reverse GP27 sinks `A_HOME`. All parts are THT: three PC817C DIP-4, three 1N4148 clamps, `R1/R2 = 680 Ω`, `R3/R4 = 10 kΩ`, `R5 = 390 Ω`, direct wire or 0 Ω `R6`, `C1/C2 = 47 nF`, and two 1×6 2.54 mm screw terminals. C3 is omitted. The two-layer map uses 38 segments, 161.83 mm total route length, and no vias. | integrated interface tested | [P113 registration test](../report/lab-notes/2026-09-24-e-18-m-08-p113-integrated-registration.md). Check board revision before reproducing the layout. |

## Toolhead hardware

| Qty | Item | Known information | Status | Verification needed |
|---:|---|---|---|---|
| 1 | SparkFun Pro Micro RP2350 | Reads the CS1238 and TMAG5273 and controls the DRV8833. | installed | [Toolhead firmware](../../firmware/pen_pressure/README.md) |
| 1 | Amazon ASIN B0CDQSVBFC | 1024GA20/N20 threaded gearmotor, selected listing option 6 V 200 RPM, M4 x 55 mm shaft | earlier actuator | Original test motor. Its results apply only to that gearbox. |
| 1 | Replacement N20 threaded gearmotor, 6 V 400 RPM option | Ordered 2026-09-09 to evaluate a faster toolhead actuator. Exact listing, shaft, gearbox ratio, torque, and current specifications remain to be recorded on receipt. | ordered | Before fitting: inspect shaft/thread compatibility. After fitting: repeat E-05, guarded E-06/E-15, direction, GP2 travel, backlash, force, and pulse-response characterization; do not reuse 200 RPM results. |
| 1 | Replacement N20 threaded gearmotor, 6 V 1000 RPM option | The 1,000 RPM unit moved in both directions under test. The three N20 entries describe alternatives for one carriage. | installed for E-14C | [Actuator test](../report/lab-notes/2026-09-13-e-14c-drv8833-label-mapping-correction.md). Confirm the present gearbox before reordering. |
| 1 | ACEIRMC DRV8833 module, Amazon ASIN B08RMWTDLM | 3-10 V dual H-bridge module, mounted on the shared toolhead perfboard. The owner confirmed the installed board's labels: `EEP` is the low-true sleep input and `ULT` is the low-true protection/fault output. | installed · tested | [Driver and power checks](../report/lab-notes/2026-09-08-e-14-toolhead-power-path.md). |
| 1 | Pololu D36V50F6 6 V, 5.5 A step-down regulator, item 4092 | Selected for DIN-side 12 V to 6 V toolhead power regulation; manufacturer specifies fixed 6 V output, 6.5-50 V input range, typical maximum continuous output current 3.3-8 A depending on conditions, power-good output, enable input, soft start, reverse-voltage protection up to 40 V, over-current/short-circuit protection, over-temperature shutoff, and 1 x 1 x 0.375 in size | installed · measured | [E-14](../report/lab-notes/2026-09-08-e-14-toolhead-power-path.md) recorded 6.05 V. Verify thermal margin under sustained load. |
| 1 | Sakura Pigma Micron 005 drawing pen (0.20 mm tip) | The pen the machine plots with. Its tip width is the converter's `pen_diameter_mm` default (0.20 mm), which drives pen-width compensation for imported SVG artwork and the gap fill bridging tolerates, and is written into every saved program's header. | in use | Confirm the plotted line width measures about 0.20 mm on paper; keep the converter value in step with the pen actually fitted, and record any change of tip size here |
| 2 | Adjustable buck module, Amazon ASIN B085T73CSD | Purchased two-pack; listing specifies 4-38 V input, adjustable 1.25-36 V output, LED voltmeter/display, and 5 A maximum output | spare | Superseded for final 6 V toolhead rail by the Pololu D36V50F6; retain for bench/prototype use only after setting output with a meter |
| 1 | Pololu S7V8F5 5 V step-up/step-down regulator, item 2123 | Local 5 V regulator on the shared toolhead board, supplied from the 6 V rail via the two-pin JST. | installed · bench tested | See PWR-011 and PWR-012 in the wiring table. |
| 5 | Fixed 5 V buck module, Amazon ASIN B0F1WB3LJ5 | Existing modules; listing specifies 5-30 V input, approximately 1.5 A continuous and 1.8 A maximum output | spare | Retain for low-current 5 V loads; superseded for toolhead logic by the Pololu S7V8F5 buck-boost |
| 1 | Amazon ASIN B00XRRNCOO | HiLetgo HX711 24-bit load-cell ADC module | superseded | Retained for diagnostics. CS1238 is the active ADC. |
| 1 | NAU7802 load-cell ADC breakout, exact seller/revision pending receipt | Purchased 2026-09-13 before the CS1238 selection. It is not the active replacement path. | spare; not installed | Retain unmodified. Do not wire it in parallel with another load-cell ADC. |
| 2 | CS1238 load-cell ADC breakouts, HX711 form factor | The toolhead uses one CS1238 with the 300 g load cell. Channel A, gain 128, 640 SPS in the [repeat test](../report/lab-notes/2026-09-22-e-09c-cap-free-repeat.md). | one installed · one additional board reported | [Known-mass calibration](../report/lab-notes/2026-09-22-e-09c-cs1238-known-mass-calibration.md). Confirm second board allocation. |
| 1 | Raspberry Pi Pico 2 | Dedicated USB-connected dual-sensor calibration/data-acquisition controller; Pico ADC0 samples a proven-safe INA101 output and GPIO reads the toolhead CS1238. | received/owner-reported | Verify the board revision, USB data cable, 3.3 V rail, ADC reference/AGND, and final harness before recording force data. |
| 1 | Instructor-supplied 5 N strain-gauge/reference sensor and older INA101 board | Reference-force path for toolhead load-cell calibration; the INA101 is analogue signal conditioning, not an ADC. | received/owner-reported; electrical details unknown | Identify the sensor pinout, INA101 board supply rails/gain/output reference, and safe 0-3.3 V output span before connecting to Pico ADC0. |
| 1 | Amazon ASIN B07NRVML17 | uxcell 300 g wired load cell; manufacturer mapping is Red `EXC+`, Black `EXC-`, Green `SEN+`, White `SEN-`; sensitivity `0.7 ± 0.15 mV/V`, error `±0.05% F.S.` | installed · calibrated | See E-09C above. The separate 5 N reference is test equipment. |
| 1 | Amazon ASIN B0CQVG659B | SparkFun TMAG5273 Qwiic 3D Hall-effect sensor | installed · tested | [Sensor checks](../report/lab-notes/2026-08-14-e-09-tmag5273-verification.md) and [registration](../../firmware/grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md). |
| 1 | Owner-supplied compression spring | Installed 2026-09-04 as the replacement for the prior spring candidate; nominal dimensions are 0.4 mm wire diameter x 7 mm outside diameter x 25 mm free length. On 2026-09-08 its free length measured 25.00 mm outside the housing and the assembled spring-seat separation measured 20.37 mm unloaded and 1.95 mm at the lower housing endpoint (18.42 mm available compression span). | received/installed | Use 20.37 mm to 1.95 mm as the in-housing motion span; 1.95 mm is a hard endpoint, not a normal working minimum or free-spring `L_solid`. Measure LIFT/contact/selected-minimum lengths, force curve, endpoint margin, direction, and free-spring solid height or its specification in T-01A/T-01B before reusing any prior spring-dependent value. |

## Open questions

- **Motors and drivers** — record X, Y and A nameplates separately. The October Y/A proposal specifies `42STH48-2804AH`. The acquired model was reported as `42STH48-2804AC-R`. Fitted labels and driver settings remain unconfirmed.
- **Mechanics** — record the rail, belt and cable-chain lengths, bearing model, drawer SKU and fitted N20 gearbox.
- **Network and power** — record the switch SKU, PoE supply and battery labels. No separate 24 V boost stage is counted without confirmation.

## Power and protection still TBD

Confirm fitted fuse ratings, branch currents, sustained loading, thermal margin,
toolhead travel protection, shielding and strain relief. The [power record](POWER_DISTRIBUTION.md)
and [stop circuit](ESTOP_TOPOLOGY.md) document the existing arrangement.

## Compatibility gates

Match each replacement to its actual motor, driver, supply and interface.
Use the [test plan](../testing/TEST_PLAN.md) and [wiring table](WIRING_TABLE.md)
for checks after changes. Earlier HX711 tests and original motor settings
apply to those parts only.

## Source links

- RP23CNC: https://github.com/phil-barrett/RP23CNC
- Purchased RP23CNC variant: https://brookwood-design-77.myshopify.com/products/ro?variant=48493912129751
- RP23CNC board information: https://www.grbl.org/rp23u5xbb
- Archived RP23CNC user manual: [`references/RP23CNC-user-manual.pdf`](references/RP23CNC-user-manual.pdf)
- Archived RP23U5XBB assembly instructions: [`references/RP23U5XBB-assembly-instructions.pdf`](references/RP23U5XBB-assembly-instructions.pdf)
- grblHAL RP2040/RP2350 driver: https://github.com/grblHAL/RP2040
- Tecmojo electronics shelf: https://www.amazon.com/dp/B0BMW9V6MS
- Tecmojo shelf product page: https://tecmojo.com/products/tecmojo-1u-adjustable-vented-sliding-server-rack-mount-shelf-110lbs-14-16inch-adjustable-mounting-depth-4-post-universal-tray-for-19inch-av-network-equipment-rack
- Main 12 V supply: https://www.amazon.com/dp/B0781ZJ7GP
- Additional reseller data for the same ASIN: https://www.ubuy.ec/en/product/3PQED2A14-12v-10a-120w-led-driver-switching-power-supply-smps-universal-regulated-transformer-converter-ac-100v-240v-to-dc-12v-for-led-strip-lights
- Archived QR-linked documentation: [`references/MEISHILE-S-120-12-manual.pdf`](references/MEISHILE-S-120-12-manual.pdf)
- Stepper motor listing/datasheet: https://www.omc-stepperonline.com/
- TB6600 listing: https://www.amazon.com/dp/B0FQ5GBNZ1
- Selected NEMA17 shielded cable: https://www.amazon.com/AMESB-20AWG-Shielded-Cable-UL2464/dp/B0GVBF51Q7
- Toolhead motor: https://www.amazon.com/dp/B0CDQSVBFC
- Spare adjustable toolhead buck converter: https://www.amazon.com/dp/B085T73CSD
- Selected 6 V toolhead regulator: https://www.pololu.com/product/4092
- Selected local 5 V toolhead regulator: https://www.pololu.com/product/2123
- Amazon listing for selected local 5 V toolhead regulator: https://us.amazon.com/Pololu-Step-Up-Step-Down-Voltage-Regulator/dp/B01IGGMSCM
- Spare 5 V buck converter: https://www.amazon.com/dp/B0F1WB3LJ5
- Rejected B07WFGTNQC optocoupler isolation module: https://www.amazon.com/dp/B07WFGTNQC
- HX711 modules: https://www.amazon.com/dp/B00XRRNCOO
- 300 g load cell: https://www.amazon.com/dp/B07NRVML17
- TMAG5273 board: https://www.amazon.com/dp/B0CQVG659B

### Camera ordering references

- [ESP32-P4-POE-ETH board](https://www.amazon.com/dp/B0FN7JQ2V8)
- [Fitted Waveshare OV5647](https://www.amazon.com/dp/B071VSVY5X)
- [Arducam B0271 replacement](https://www.amazon.com/dp/B0B1MN721K)
