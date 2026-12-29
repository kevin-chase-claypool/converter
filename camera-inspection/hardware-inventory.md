# Hardware inventory — XYθ plotter and CoreZB camera inspection

> **Historical procurement snapshot; current override (2026-12-28):** The
> CoreZB/CoreXY gantry rows below are canceled, not active purchases or work.
> The present camera is fixed on an upside-down 3030 L at the west side of
> the rotating bed. Firmware `0.2.28` is live with the installed Arducam B0271
> IMX477 at `1920x1520`; detection, ISP/JPEG and direct/Pi still delivery are
> hardware-verified. Current status is summarized in
> [`../CAMERA_CALIBRATION_HANDOFF.md`](../CAMERA_CALIBRATION_HANDOFF.md) and
> [`architecture.md`](architecture.md); treat old OV5647-only and CoreZB rows
> here as historical.

**Status basis:** Project conversations, not receipts. “Owned” means explicitly reported in use/possession; “selected” does not mean purchased. Quantities and exact revisions must be reconciled against orders and physical hardware.

## 1. Existing XYθ machine

| Hardware | Model / details | Status | Notes |
|---|---|---|---|
| Main controller | RP23CNC, grblHAL | Owned / in use | Ethernet to ioSender |
| Machine-side host | Raspberry Pi 4, 2 GB | Owned / being configured | Planned G-code sender, inspection computation and local HMI; Windows laptop retained for development |
| Microcontrollers | Raspberry Pi Pico 2; Pro Micro RP2350 | Used/discussed | Final role of each to verify |
| X/Y drivers | BTT TMC2209 v1.3 | Owned / in use | |
| θ driver | TB6600 | Owned / in use | 12 V initially; 24 V considered |
| Earlier stepper motors | 17HS15-1504S-X1 NEMA 17, 1.5 A, 45 N·cm | Previously used | |
| Upgraded stepper motors | LDO 42STH48-2804AC-R NEMA 17, 2.8 A | User-reported acquired | Quantity and axis assignment verify |
| Alternatives | LDO 42STH48-2504AC-REVA; NEMA 23 | Considered | Not confirmed bought |
| Rotary transmission | GT2 720-tooth bed ring, 60-tooth motor pulley | Existing design | 12:1 nominal reduction |
| Belts | GT2 10 mm | Existing design | |
| Rotary bed | ~18-inch PETG-CF printed disc, ~600 g | Fabricated / owned | Mechanical precision to characterize |
| Center magnet | Embedded center reference magnet | Owned / installed | Not guaranteed true rotation center |
| Perimeter magnet | Embedded θ index magnet | Owned / installed | |
| Z toolhead drive | N20 1024GA20 encoder motor, 6 V; 200/300/400 RPM discussed | Existing design | Exact variant verify |
| Pen force sensor | 0.3 kg load cell | Owned / in use | Separate controller; **not available in ioSender DRO** |
| Reference strain gauge | 5 N, instructor-provided | Owned / provided | |
| ADC | CS1238, 640 SPS discussed | Existing design | |
| Other analog front end | INA101KU and Pico ADC | Discussed/tested | |
| Z carriage | MGN9C | Owned / in use | Stiction noted |
| Spring | ~0.3 mm wire × 7 mm × 25 mm | Specified | Installed variant verify |
| Endstops/index | Two per axis; TMAG sensing | Existing design | |
| Joysticks | 8-way XY and Z up/down | Existing design | |
| Opto-isolator | Module under test | Owned / testing | |
| Power | 12 V, 10 A, 120 W PSU | Owned / in use | Prior peak ~40 W |
| Boost | Pololu 24 V boost | Discussed/added | Installation status verify |
| Frame | Existing frame; 3030 upgrade discussed | Existing / upgrade planned | |

## 2. CoreZB camera and control — selections vs purchases

| Hardware | Model / details discussed | Status | Verification needed |
|---|---|---|---|
| Vision MCU board | UeeKKoo `ESP32-P4-POE-ETH`, Amazon ASIN `B0FN7JQ2V8`, pre-soldered headers | **Owned / deployed and capturing** | ESP32-P4 rev v3.2 and 32 MB onboard flash identified over USB; production PoE/network, signed OTA and camera capture verified. Firmware `0.2.28` returns IMX477 `1920x1520` JPEGs directly and through the Pi still/preview adapter |
| CSI camera | Arducam Mini 12.3MP HQ IMX477 M12, model B0271 (Amazon ASIN `B0B1MN721K`) | **Installed, detected and capturing on the ESP32-P4** | SCCB `0x1a`, chip ID `0x0477`; `esp_video 2.4.1`/`esp_cam_sensor 2.4.0` reports ready at `1920x1520`, quality 80. Ten consecutive direct stills, one Pi full still and an eight-frame Pi preview sample decoded. Historical OV5647 row below is superseded |
| CSI cable | 200 mm 22-to-15-pin ribbon | **Selected; purchase unconfirmed** | Pinout, orientation, length suitability |
| Network switch | Steloproad 3-port Gigabit PoE switch, 12–48 V advertised | **Selected; purchase unconfirmed** | Actual port count, 12 V input and PoE output capability |
| Lighting | BTF-LIGHTING 12 V, 4000 K COB LED strip | **Selected; purchase unconfirmed** | Two ~500 mm stationary segments, wiring |
| Gantry structure | Independent CoreZB overhead camera XY; 3030 extrusion | **Planned** | Rail length, motor brackets, alignment |
| Motors and drivers | Two 17HS15-1504S-X1 steppers and TB6600 drivers proposed for CoreZB | **Planned; installation unverified** | Axis/controller mapping, torque and supply budget |
| Belts, pulleys, idlers | GT2/CoreXY-style | **Planned** | Belt width, geometry, tensioning |
| Linear guides | Rails and carriages | **Not finalized** | Exact size/length |
| Camera mount | Rigid, adjustable mount | **Planned** | Tilt and optical offset calibration |
| Display | Official Raspberry Pi Touch Display 2 | **User-reported in use/possession** | Direct Pi connection, orientation and enclosure |
| Display host | Raspberry Pi 4 (2 GB) | **Owned / configured** | Shared G-code sender and inspection workload; no separate display SBC |
| Network cabling | Cat6A ~10 ft, drag-chain-rated option | **Discussed; purchase unconfirmed** | Flex rating, cable routing |
| PoE injector | Standalone PoE injector | **Considered** | May not be needed with suitable switch |
| Power conversion | 12 V fused distribution, 5 V buck as needed | Existing distribution; additions planned | Load and protection calculations |
| Optical fiducial ring / integrated bed | Standalone ring: revised `18.196236 in` (`462.1843944 mm`) OD, `16 in` (`406.4 mm`) ID, 20 `tag36h11` IDs on the `215.9 mm`/18° layout. Integrated bed: the linked Onshape single-solid bed receives the same tags, a `381.0 mm` circle guide and centered `8.5 x 11 in` portrait/landscape boxes as a `0.20 mm` flush inlay. Guide strokes match the `1.5 mm` tag quiet-zone lines. Original `15.27 mm` thickness and magnet/underside geometry remain; no knockout is added. | **Integrated two-color 3MF generated; single fused black shell, Orca manifold and full owner-preset slice verified; unprinted** | `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf` is pre-flipped, grouped white material 1 plus one fused black material 2 shell, reports 61 parts / 89,490 facets in Orca, and headlessly slices in 33.99 seconds with the owner's copied presets. Max rim angular gap is 1.4286° with 0.017968 mm chord sag; white guide circles have 126 vertices. Source comparison retains 720 teeth, with 0.0085 mm RMS / 0.073 mm max radial-profile error. Physical first-layer color, drive-fit/rotation, thickness/flushness and mounted IMX477 tag decode remain qualification checks. |

## 3. Other camera alternatives discussed

| Hardware | Status | Notes |
|---|---|---|
| Arducam Raspberry Pi Camera Module 3 | **Explicitly reported owned** | Does not establish compatibility with ESP32-P4 |
| Raspberry Pi Zero 2 W | Considered | Earlier Tailscale remote camera idea |
| SparkFun ESP32-P4 PoE board | Considered | Alternative to Waveshare |
| 75° and 120° FOV lenses | Considered | Final FOV not fixed |
| 4-port / larger Ethernet switch | Considered | Four network endpoints may require more ports |

## 4. Purchase reconciliation — not yet verified

Check receipts or delivered parts before changing any selection to **Purchased**:

- [x] UeeKKoo `ESP32-P4-POE-ETH` board — one physical unit identified on 2026-12-23 by USB/chip query and the supplied listing; order date/receipt not inspected
- [ ] OV5647 adjustable-focus camera — physical camera now connected; exact model / quantity / order date still to reconcile
- [ ] 200 mm CSI cable — connector details / order date
- [ ] Steloproad PoE switch — exact listing / number of usable ports
- [ ] BTF-LIGHTING COB LED strip — length / color temperature
- [ ] 3030 extrusions, rails, belts, pulleys, motors and drivers
- [ ] Cat6A and drag-chain Ethernet cable
- [ ] 7-inch 1280×720 display and browser host
- [ ] Buck converters, fuses, fasteners and brackets

## 5. Integration checks

1. Count Ethernet endpoints: Pi 4, RP23CNC, and ESP32-P4; laptop is optional for development. Confirm switch ports before buying.
2. Verify 12 V switch input and whether it can actually supply required PoE at that input.
3. Confirm exact ESP32-P4 CSI driver and OV5647 compatibility before committing to cable/mount.
4. Confirm camera exposure timestamp can be associated with camera gantry pose and θ pose.
5. Distinguish encoder/motor command resolution from independently measured position accuracy.
6. Preserve original receipts/part numbers and record installed revision once confirmed.

## November 2026 architecture and power updates

- Retain existing **12 V, 10 A (120 W)** plotter supply as the selected system power source; do not assume a measured 120 W margin. Recalculate worst-case simultaneous motor, lighting, network, PoE, Pi and display demand before final wiring.
- Pi 4 is the **2 GB** model; inspection must use bounded image buffers and disk-backed tile storage.
- Pi 4 Touch Display 2 replaces the previously planned standalone Ethernet
  touchscreen. The Pi is stacked on a **Geekworm X728 V2.5** two-cell 18650 UPS.
  The owner identified the V2.5 board and removed the `CHG Ctrl` jumper on the
  south pair SW(3)–SE(4); the north-pair `Auto ON` jumper remains fitted. I²C1
  sees the MAX17043 fuel gauge at `0x36` and DS1307 RTC at `0x68`. GPIO16 is
  bench-verified high = charging enabled and low = charging disabled, and the
  deployed `xytheta-battery-guard.service` holds charging off at 80% and
  resumes at 75% while Linux runs. The physical cycle passed on 2026-12-14 at
  `74.88%` enable and `80.26%` disable; after cutoff the fuel-gauge estimate
  settled to `81.73%` with GPIO16 still low. Exact 18650 cell model/capacity,
  loaded runtime, safe-shutdown integration, enclosure cooling, and any
  charging-while-powered-off behavior remain to be verified or recorded.
- The owned UeeKKoo ESP32-P4-POE-ETH is the camera capture/preprocessing node; the Pi performs reference-versus-actual geometric comparison. Its headless internal-flash Ethernet, signed-OTA foundation, confirmed OV5647 capture and production PoE path are verified without microSD. Bed-facing focus, exposure and metrology remain open.
- Do not mark legacy shopping-list parts purchased without explicit confirmation; some earlier checklist entries are superseded by the new Pi/display selection.

## December 2026 optical-ring prototype

The owner directed a black background with white fiducials, then revised the
outside rim to `18.196236 in` (`462.1843944 mm`) OD to match the actual round
print-bed diameter while retaining the `16 in` (`406.4 mm`) ID. The outside
perimeter and east index magnet are intended to seat and register the ring.
The generated prototype has 20 unique `tag36h11` tags
whose centers remain at 215.9 mm radius at the unchanged 18° spacing, tilted
9° as a complete pattern. The east through-hole is 6.127 mm diameter
(`6.000 mm` nominal plus `0.005 in` diametral allowance) at the documented
223.675804 mm center-to-index-magnet radius, has 4.353 mm nominal material to
the revised outer rim, and clears over the already embedded magnet without
holding a magnet itself.
`B00` is +9° from east and `B19` is -9° (`351°`). The black base is
1.20 mm thick; raised white quiet-zone and
white data-cell geometry continues to 1.40 mm for the normal relief print.
The alternative pre-flipped two-material 3MF puts white fiducials and
complementary black background co-planar on layer 1 for a flush embedded-color
print with manual mid-layer filament change. OpenCV decoded all 20 IDs from
the generated top view, and OrcaSlicer loads both 3MFs.
The earlier 18.000-inch-OD print decoded all 20 IDs with the mounted IMX477.
Revised-rim printed-dimension/contrast checks and a repeatable fastening
method remain required before commissioning.

The separate ring is no longer required for the approved integrated design.
The `integrated-bed` output derives from the linked Onshape `Part Studio 2`
snapshot and cuts the tags and all paper guides into the existing bed top
layer. It is a two-color grouped 3MF with no added thickness and no magnet
knockout. Exact BRep closure, closed-manifold checks, Orca's `manifold = yes`
load and a complete two-color headless slice pass. The current mesh pairs a
structured lightweight black core Boolean-unioned with smooth outer-rim
geometry into one shell, plus a separate smooth white-guide mesh. The original
dense mesh stalled wall generation; simpler intermediate meshes faceted either
the guide or bed perimeter, and a contained-overlay attempt was withdrawn for
overlap/internal-wall artifacts. Only physical print/fit and optical evidence
remain.
