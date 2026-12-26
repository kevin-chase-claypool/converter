# Raspberry Pi Touch Display 2 — HMI specification (November 2026)

> **Historical HMI planning override (2026-12-26):** CoreZB DRO, camera-pose
> fields and homing steps below are retired with the removed gantry. Current
> camera state is the fixed west-side camera; see
> [`../CAMERA_CALIBRATION_HANDOFF.md`](../CAMERA_CALIBRATION_HANDOFF.md).
> Do not implement CoreZB controls from this historical specification.

**Implementation status:** The standalone frontend lives in
[../hmi/](../hmi/README.md) and is deployed as an RPI4-HMI Chromium kiosk on
the Touch Display 2. It has navigation, responsive layout and an explicitly
marked interactive simulation. It is **not attached to a live sender, motor
controller, camera or calibration service.** Hardware actions remain disabled
outside mock mode.

## Device and design system

- Official Touch Display 2 connected directly to Raspberry Pi 4 (2 GB);
  **720×1280 portrait** is active on RPI4-HMI under Wayland/labwc. Chromium is
  pinned to device scale 1 and the rendered UI has been checked at that exact
  viewport. Physical finger/multitouch mapping and cold-boot persistence remain
  open.
- Material/Android-inspired **hierarchical screens**, **not** Android's bottom navigation/menu drawer and **not** four persistent tabs. Large **Home** buttons lead to Run, Jog, Tools and Inspect. Nested features have an explicit Back button; browser/system Back and Escape also work.
- Light high-contrast interface, readable typography, strong disabled states,
  and large touch targets; the compact app bar, five-axis readout, and transport
  strip remain fixed. The content area scrolls when necessary.
- A full-screen CMY-ring startup and inactivity splash provides explicit
  touch-to-continue behavior. The startup view clears on touch or after four
  seconds; the inactivity view retains its explanatory timeout state.
- A fixed bottom **Feed Override + Start/Resume · Pause · Stop** deck is
  available on every screen. It is a machine-control surface rather than
  navigation and remains fully disabled until the single sender/supervisor
  provides verified state. Physical E-stop remains independent.

## Navigation tree

    Home
      Run
        Camera view
      Jog
        Pen XY / Camera ZB / Rotary A (mode selector inside Jog)
      Tools
        Inspection & alignment
          Optical registration
          Fiducial diagnostics
          Camera
        Machine setup
          Pen tools and protected macros
          Coordinate references and work zero
        Host & diagnostics
          Pi settings and power
          System status
      Inspect
        Scan progress
        Windows synchronization / recovery
        Stroke comparison results
        Calibration profile history

These are feature screens, not permanent nav tabs. Back returns to the prior page; a deep-linked screen falls back to its parent.

## Persistent information

- Header: current screen name, Back if nested, and **real/simulation/offline** connection indicator.
- Compact raw-controller DRO: **X/Y pen axes**, **A rotary controller axis**, **Z/B CoreZB raw axes**; no invented pen force reading. In the existing repository A uses **motor-shaft degrees**; it is not the same thing as optically verified bed θ. Final controller-to-bed conversion must be explicit.
- Context state: connection certainty and the next-G-code submission gate appear
  in the header/page content. There is no persistent footer strip. Never infer
  permission from incomplete status.
- No unverified WPos/MPos toggle. Do not present user-selectable camera Cartesian X/Y until the mechanical CoreZB kinematic transform has been implemented and checked.

## Functional screens

### Run
- File, progress, ETA when credible, and camera preview/still thumbnail. Global
  feed override, Start/Resume, Pause, and Stop remain available outside the
  scrolling body.
- Stop confirmation with **Cancel — Do Nothing**; state-aware enablement.
- Persistent feed override 10–200%, ±10%, and 100% reset; distinguish commanded
  override from actual reported feed.
- New job remains locked until previous post-print calibration/synchronization transaction is resolved and Pi acknowledged.

### Jog
- Pen XY, camera raw ZB, or rotary A selection; increments 0.1/1/10, direction arrows.
- Lockouts for Run, Hold, inspection, errors, controller uncertainty, disconnected state and uncommissioned Z/B soft limits. The frontend demo changes displayed numbers only.
- No direct browser-to-controller stream; only one sender/motion authority.

### Tools
- The hub divides destinations into **Inspection & alignment**, **Machine
  setup**, and **Host & diagnostics** groups so operators can scan by intent
  without adding another navigation level.
- Optical registration with steps: (1) home CoreZB and establish calibrated pose; (2) estimate **physical bed center first** from multi-angle ring observations; (3) align uniquely coded B00 to the east station for optical θ=0°; (4) inspect ring; (5) save confidence/measurements. **Drawing/paper remains taped down**. All 20 peripheral tags must be unobstructed as needed.
- Fiducial diagnostics: 20 distinct B00–B19 identities, visibility/quality/position and capture errors.
- Camera: selectable preview, still and overlay views, no stretched image, clearly separated fake/real imagery.
- Protected controller macros: existing P100/P116 registration and pen park flows where still applicable, with safety confirmations. Preserve physical retract/park semantics; M5 alone does not prove full retract.
- Coordinate frames and diagnostics: X/Y/A/Z/B, optical center and zero, calibration uncertainty and camera-to-machine mapping.
- Pi settings: real local brightness and inactivity controls, read-only network
  status, and separately confirmed restart/power-off actions. These settings
  are allowlisted Pi controls rather than motion or inspection commands.
  The two-stage inactivity policy uses the existing 0/1/5/10/30-minute
  touch-resume splash plus a separate 0/1/5/15/30/60-minute display power-off
  timer (default 30 minutes). Screen-off must not precede the splash when both
  are active. The screen-off stage uses Wayland DPMS plus backlight off and
  returns directly to the current operating page on touch.
  The X728 V2.5 battery charge cap is a separate background Pi service, not an
  HMI toggle or motion control; the frontend must not offer a direct override
  of the 75–80% hysteresis policy.

### Inspect
- After normal program end **M2**, sender-drained completion, controller Idle and confirmed full pen clearance/park, first ask **“Create a new compensation mesh after this print?”**. Keep-current is the default and skips scanning. Only Analyze starts optical registration, ring check and artwork capture. The HMI reflects scanning, waiting for Windows, evaluating, **awaiting approval with mesh-delta and validation-change metrics**, applied/kept or failure/recovery. Never prompt as safely completed after an abort or mere "100% streamed" indication.
- Scanning progresses through bounded still-image captures; images and machine poses are queued persistently on the Pi until resolved. Registration does not require removing the completed drawing. Dedicated paper fiducials are **optional**; ambiguous paper slip must be reported rather than aligned away.
- Windows receives queued captures and the executed-stroke manifest, compares expected G-code to observed ink and evaluates calibration candidates. **Windows**, not the Pi, is the authoritative full-artwork analysis and model-fitting host.
- Sync view shows pending transaction, connectivity and progress. **Retry Sync** and confirmation-protected **Cancel Sync & Revert**, with acknowledgment and rollback to last approved profile. New-job gate releases only after committed/acknowledged resolution.
- Profiles show N current, N−1 and N−2 approved generations; automatically prune older unreferenced generations. No unverified metrics or fake approvals.

## Integration and safety boundaries

- The motion, sender, camera, and inspection UI remains **front-end only** and
  offline-disabled. The separately allowlisted Pi settings API may change local
  brightness/timeout or request system power after explicit confirmation.
  Optional demo mode does not turn simulated machine actions into real ones.
- A Pi-hosted **single sender/motion supervisor** must provide trustworthy status, event timestamps, image endpoints, fault codes, commands, acknowledgments and explicit job lock state. The browser, ESP32-P4 and Windows must not independently own motion.
- Existing program end uses **M2**, not generic M30. Honor machine-coordinate park and toolhead handshake from [../docs/integration/INTERFACES.md](../docs/integration/INTERFACES.md). Physical E-stop is separate.
- Pi 4 handles lightweight AprilTag detection, rotary orbit fitting, capture coordination and sync queue; heavy observed-vs-expected matching and rolling profile evaluation run on Windows.
- No real motion actions enabled until their actual controller semantics, limits and physical interlocks have been validated and the backend adapter implemented.

## Acceptance and testing

- Navigable Home/Run/Jog/Tools/Inspect and nested paths; explicit Back and OS/keyboard Back support; no bottom nav or drawer.
- Readable 720×1280 layout across all screens; check overflow, touch sizes,
  dialogs, and persistent Start/Pause/Stop state changes on the actual Pi.
- Verify simulations never send commands and cannot be confused with real hardware telemetry.
- Test normal M2 completion, early M2, hold, abort, alarm, reset, disconnect, failed pen park and uncertain camera/controller status; reject unsafe inspection starts.
- Test registration failure on occluded/missing B00/tags and CoreZB not homed; verify optically determined center then zero and correct controller coordinates.
- Test queuing across disconnections, restart persistence, retry, cancel/revert, profile mismatch and no premature next-job unlock.
- Test image acquisition/AprilTag CPU and RAM on the **2 GB Pi 4**, bounded image memory and UI responsiveness.
- Test display brightness, both inactivity timers, splash dismissal, physical
  touch wake from panel-off, invalid ordering rejection, and both power
  confirmation dialogs. Exercise valid restart/power-off only during an
  approved maintenance window with motion stopped.

See [../hmi/README.md](../hmi/README.md) for local launch and demo instructions.
