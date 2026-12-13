# Klipper HMI and Browser UI Patterns

Accessed 2026-12-12.

## Question

What UI structure and interaction patterns do established Klipper-based 3D
printers use, especially RatOS/Rat Rig machines, and which parts should inform
the separate Theta Pen Plotter touch and desktop interfaces?

## Conclusion

The strongest Klipper pattern is not one UI stretched across every device. It is
two complementary surfaces over one machine state:

- a touch-first local console with a small number of large tasks and
  state-specific controls;
- a denser browser console with left navigation, job/history/files, configurable
  panels, camera, diagnostics, and persistent global status/actions.

RatOS follows that pattern directly. It packages Klipper and Moonraker, installs
KlipperScreen for a local touch display, and ships a customized Mainsail
dashboard. Its Mainsail theme defines different layouts for desktop, tablet,
mobile, and widescreen devices, and changes which macro groups are visible in
standby, paused, and printing states.

For the plotter, the right adaptation is:

- keep the 720×1280 console task-first, large-target, and shallow;
- make the browser UI information-dense and configurable;
- keep connection, controller, job, authority, network, and physical E-stop
  status permanently visible;
- change available panels/actions by machine state;
- map Klipper’s print/temperature/tool panels to plot job, registration,
  pen-clearance/force, camera, and diagnostics panels;
- do not imitate Klipper’s printer-specific controls that have no plotter
  equivalent.

## KlipperScreen: touch-first local console

### Product boundary

KlipperScreen describes itself as a native touchscreen GUI that talks to Klipper
through Moonraker. It can run on the printer host or on another device. This is
a dedicated operator interface, not a compact version of the browser UI
([KlipperScreen README](https://github.com/KlipperScreen/KlipperScreen)).

The implementation is GTK-based, as shown by the GTK imports in the
[main-menu source](https://github.com/KlipperScreen/KlipperScreen/blob/master/panels/main_menu.py).

### Layout and information hierarchy

The official main-menu screenshot shows:

- a persistent top strip with temperatures and clock;
- a left rail with distinct icon entry points and a temperature graph;
- a right-side grid of large labels: Homing, Temperature, Actions,
  Configuration, and Print;
- large icons, generous spacing, and color-coded action groups.

Source:
[KlipperScreen Main Menu](https://github.com/KlipperScreen/KlipperScreen/blob/master/docs/img/panels/main_panel.png).

This is a task launcher, not a dashboard. The user chooses a physical job with a
finger, then moves one level into a focused panel.

### Job-status screen

KlipperScreen’s Job Status panel shows current-print information and exposes
additional speed, extrusion, and time detail by tapping status buttons. The
official screenshot shows the file name/state, progress ring, thumbnail, speed
and time information, and four large bottom actions:

- Pause;
- Cancel;
- Fine Tuning;
- Settings.

Sources:

- [Job Status documentation](https://klipperscreen.github.io/KlipperScreen/Panels/Job_status/)
- [Job Status screenshot](https://github.com/KlipperScreen/KlipperScreen/blob/master/docs/img/panels/job_status.png)

The source confirms the same hierarchy: filename, LCD message, progress text,
thumbnail, a status-information grid, and a separate large button grid. It also
switches the visible controls based on printer state
([job_status.py](https://github.com/KlipperScreen/KlipperScreen/blob/master/panels/job_status.py)).

### Navigation and configuration

KlipperScreen supports two default menu contexts:

- `__main` while the printer is idle;
- `__print` while a job is active.

Menu entries can open built-in panels, call configured macros conditionally, use
submenus, show icons, and enable/hide items with Jinja conditions. The title bar
can also include configured sensors
([Configuration](https://klipperscreen.github.io/KlipperScreen/Configuration/)).

This is valuable for the plotter: Idle and Running should not expose the same
navigation or action set.

### Themes

KlipperScreen themes are directories containing SVG/PNG icons and CSS. Themes can
change the window background, buttons, icon set, and other GTK styling
([Theming](https://klipperscreen.github.io/KlipperScreen/Theming/)).

The reusable idea is a controlled dark theme with a small number of semantic
accent colors, not unlimited decoration inside the primary controls.

## Mainsail and Fluidd: browser-first consoles

### Mainsail

Mainsail describes itself as a lightweight, responsive web interface organized
around an “intuitive and consistent design philosophy.” Its features include:

- desktop/tablet/mobile layouts;
- file management and browser editing;
- print history/statistics;
- job queue;
- G-code viewer/progress;
- multiple webcams and timelapse;
- configurable dashboard;
- macro management;
- themes and custom CSS.

Sources:

- [Mainsail README](https://github.com/mainsail-crew/mainsail)
- [Dashboard organization](https://docs.mainsail.xyz/features/dashboard-organisation)
- [Print history](https://docs.mainsail.xyz/features/history)

The dashboard documentation is particularly relevant:

- users can show, hide, and reorder panels;
- the configuration is stored separately by device class;
- different device classes can have different column layouts;
- panels and subpanels can collapse while retaining their last state;
- macro groups can appear as dashboard panels and can be limited by printer
  state.

The official screenshot shows the resulting information density:

- persistent left navigation;
- central current-job card with preview/thumbnail, position, progress, speed,
  estimate, and console;
- camera panel;
- configurable macro and machine panels;
- persistent top-level emergency action.

Source:
[Mainsail official screenshot](https://github.com/mainsail-crew/docs/blob/master/assets/img/screenshot.png).

### Fluidd

Fluidd emphasizes responsive layout, user-arrangeable panels, built-in color
themes, and multiple-printer management
([Fluidd README](https://github.com/fluidd-core/fluidd)).

Its customization documentation gives a concrete desktop/mobile rule:

- desktop uses a multi-column dashboard;
- mobile collapses to one column;
- cards can be dragged between columns and hidden;
- dark/light mode and a custom primary color are independent controls;
- custom CSS/background assets are supported.

Source:
[Fluidd customization](https://raw.githubusercontent.com/fluidd-core/fluidd/master/docs/docs/customize.md).

Fluidd is a useful model for configurable panels, but its printer-specific card
set should not be copied wholesale.

## What RatOS/Rat Rig actually does

### Packaging boundary

RatOS describes itself as a preconfigured Raspberry Pi image for running
Klipper, Mainsail, and Moonraker
([RatOS README](https://github.com/Rat-OS/RatOS)).

The official RatOS site now describes browser control/monitoring through
Mainsail or Fluidd, plus a point-and-click configuration application
([RatOS site](https://os.ratrig.com/)).

The image source separately includes and installs KlipperScreen:
[RatOS KlipperScreen installer](https://github.com/Rat-OS/RatOS/blob/master/src/modules/klipperscreen/start_chroot_script).

This confirms a deliberate two-surface deployment:

- KlipperScreen on the physical touch panel;
- Mainsail/Fluidd in the browser.

### RatOS does not replace Mainsail

The `RatOS-theme` repository contains Mainsail configuration and styling:

- `default.json`;
- `custom.css`;
- icon/logo assets.

Source:
[RatOS theme files](https://github.com/Rat-OS/RatOS-theme).

This means Rat Rig standardizes the workflow by configuring an upstream browser
client, rather than maintaining a wholly separate browser application.

### Device-class layouts

RatOS `default.json` defines separate layouts for:

- `desktopLayout1`;
- `desktopLayout2`;
- `tabletLayout1`;
- `tabletLayout2`;
- `mobileLayout`;
- `widescreenLayout1`;
- `widescreenLayout3`.

It also configures collapsible panels, a mini console, macro groups, and a
primary RatOS color of `#99F321`.

Source:
[RatOS Mainsail defaults](https://github.com/Rat-OS/RatOS-theme/blob/master/default.json).

This is the strongest adoption candidate: device classes can share one state
model and API while receiving intentionally different panel order and density.

### State-aware macro groups

RatOS macro groups record separate visibility decisions for standby, paused,
and printing. For example, its Filament group is visible in all three states,
while Scripts and Debug are primarily standby actions.

Source:
[RatOS macro groups](https://github.com/Rat-OS/RatOS-theme/blob/master/default.json).

For the plotter, the equivalent is not a generic macro wall. It is a state-aware
set such as:

- Idle: Register, Inspect bed, Home, Open job history;
- Ready/Validated: Review registration, inspect pen, Start remains safely
  gated;
- Running: current job, camera, pause/stop only when authority permits;
- Held/Faulted: recovery, diagnostic evidence, explicit safe actions;
- Maintenance: network, updates, service diagnostics, logs.

### Visual language

The official RatOS Mainsail image is a dark charcoal/near-black browser shell
with:

- persistent left sidebar;
- broad central job/camera/control workspace;
- right-side temperature/console/diagnostic panels;
- lime primary accent;
- orange movement controls;
- bright red emergency stop;
- dense technical graphs and monospace console text.

Source:
[RatOS Mainsail image](https://github.com/Rat-OS/RatOS/blob/master/site/static/img/mainsail.png).

The important pattern is semantic color discipline:

- neutral dark surfaces;
- one brand/active color;
- one movement/service color;
- red reserved for unsafe or emergency actions.

It does not glow every border or turn every metric into neon.

## Other printer-specific KlipperScreen implementations

### Strongest touch-UI reference: StarStack fork

StarStackCo maintains a KlipperScreen fork specifically for StarStack printers.
It is one of the best available references for a production printer touch UI
because it does not merely recolor upstream KlipperScreen
([repository](https://github.com/StarStackCo/KlipperScreen-starstack)).

Its documented changes include:

- replacing the stock main menu/job status with a state-aware `ss_home`;
- a persistent left rail and STOP control that no page can cover;
- idle, printing, paused, done, error, starting, and shutdown states;
- job time/finish time, queue, warnings, and material-aware print confirmation;
- a first-power-on setup flow and guided tour;
- touch-sized keyboard;
- ghost-touch filtering and periodic repaint for a noisy/older panel;
- separate controls, settings, network, power, updates, movement, bed mesh, and
  filament panels;
- UI changes delivered through the Mainsail update manager.

Source:
[StarStack fork changes](https://github.com/StarStackCo/KlipperScreen-starstack/blob/starstack/FORK_CHANGES.md).

Plotter lesson: this is the closest model for our 720×1280 display. A persistent
safety rail, state-specific home screen, large in-page confirmations, and a
first-run setup/tour are more valuable than making every screen visually
distinct.

### FLSUN Speeder Pad configuration

The community FLSUN Speeder Pad project roots and configures the pad around
official Klipper/Moonraker, Mainsail for the web UI, and KlipperScreen for the
screen UI. It also adds automated macros with notifications to KlipperScreen.

Sources:

- [FLSUN Speeder Pad repository](https://github.com/Guilouz/Klipper-Flsun-Speeder-Pad)
- [FLSUN Speeder Pad wiki](https://github.com/Guilouz/Klipper-Flsun-Speeder-Pad/wiki)

Status: community-maintained configuration, not an official FLSUN application.

Plotter lesson: useful when a touch display and browser UI share machine macros.
For the plotter, registration/maintenance actions should publish progress and
error notifications to both surfaces from one command state.

### Creality Sonic Pad: SonicPad-Debian

SonicPad-Debian is a community Debian image for the Creality Sonic Pad. It
preinstalls Klipper, Moonraker, and KlipperScreen, and uses KlipperScreen for the
initial Wi-Fi setup before allowing browser/SSH access.

Sources:

- [SonicPad-Debian repository](https://github.com/Jpe230/SonicPad-Debian)
- [SonicPad-Debian flashing docs](https://github.com/Jpe230/SonicPad-Debian/blob/main/docs/flashing.md)

Status: community OS replacement; explicitly not endorsed by Creality. Stock
Sonic Pad firmware is not this KlipperScreen interface.

Plotter lesson: the physical HMI can own first-run network setup, but documented
browser recovery and a known fallback path remain mandatory. The project reports
KlipperScreen interface/IP-display bugs, reinforcing the need for our separate
network status page and SSH recovery path.

### Sovol SV06 Ace stock-touchscreen installer

The Sovol SV06 ACE installer brings KlipperScreen to the printer's stock
Linux/framebuffer touch panel without adding an HDMI display or tablet. It uses
Xvfb, direct framebuffer copy, a touch-event bridge, and NetworkManager, and
provides scripts to switch back to the stock MKS interface.

Sources:

- [Sovol SV06 ACE KlipperScreen installer](https://github.com/R8CEH/klipperscreen_sovol_sv06_ace)

Status: community installer tested against a specific firmware version, with
explicit equipment/configuration warnings. It is not an official Sovol UI.

Plotter lesson: hardware-specific display plumbing must be isolated from the UI
itself. For our official DSI display this is less demanding, but the switch-back
idea is still valuable: keep one explicit rollback path from experimental UI
releases to the last known-good touch interface.

### Prind container stack

Prind packages Klipper, Moonraker, Mainsail/Fluidd/OctoPrint, and optional
KlipperScreen into Docker profiles. KlipperScreen is an optional display profile
with its own X11 setup, while the browser UI runs independently.

Source:
[Prind supported applications](https://github.com/mkuf/prind#supported-applications).

Plotter lesson: retain hard separation between sender/controller state,
presentation surfaces, and display runtime. Prind is a deployment reference,
not a visual design reference.

### AndroidKlipperScreen

AndroidKlipperScreen forwards the KlipperScreen X display to an Android tablet
through XSDL and ADB/Wi-Fi. It is useful as an experiment for repurposing a
tablet as a second operator display.

Source:
[AndroidKlipperScreen](https://github.com/naruhaxor/AndroidKlipperScreen).

Status: community write-up/installer with acknowledged reconnect and reboot
work-in-progress issues.

Plotter lesson: we should prefer a normal browser on tablets over Android X
forwarding. It preserves reliability and gives us the desktop/mobile web layout
without another renderer/service.

### Adjacent alternative: QlipperSqreen

QlipperSqreen is a framebuffer touchscreen dashboard for Qidi printers running
Klipper/Moonraker and is explicitly described as a KlipperScreen alternative for
tiny displays.

Source:
[QlipperSqreen](https://github.com/saascrash/QlipperSqreen).

It does not use KlipperScreen, but it is useful as a contrast for extremely
small displays. Our 720×1280 panel has enough space for the richer
KlipperScreen-style hierarchy.

### Comparison

| Project | Relationship to KlipperScreen | Best idea to borrow |
|---|---|---|
| RatOS / Rat Rig | Installs KlipperScreen; browser UI is themed Mainsail/Fluidd | Device-class layouts and state-aware panel groups |
| StarStack | Maintained printer-specific KlipperScreen fork | Persistent safety rail, state-specific home, guided setup, queue |
| FLSUN Speeder Pad | Community Klipper stack using KlipperScreen + Mainsail | Macros publish progress/notifications to both UIs |
| SonicPad-Debian | Community Sonic Pad image with KlipperScreen preinstalled | Touch-first first-run network setup plus browser recovery |
| Sovol SV06 ACE installer | KlipperScreen on stock touchscreen, with switch-back | Hardware adapter isolation and explicit interface rollback |
| Prind | Optional KlipperScreen container profile | Runtime separation between browser, touch, and machine services |
| AndroidKlipperScreen | Projects KlipperScreen display to Android | Tablet reuse idea only; browser is preferable |
| QlipperSqreen | Alternative to KlipperScreen, not KlipperScreen | Compact fallback for very small displays |

## Recommended next design decision

The strongest path is now:

1. Use **StarStack’s touch hierarchy** as the primary 720×1280 interaction
   reference: persistent safety rail, state-specific home/job screen, one-level
   task pages, in-page confirmations, and guided setup.
2. Use **RatOS/Mainsail/Fluidd** as the desktop information architecture:
   persistent left navigation, configurable state-aware panels, separate
   dashboard layout per device class, job history, camera, and diagnostics.
3. Use the dark futuristic prototypes only as visual skins over those proven
   structures.
4. Build one plotter-specific state model that decides:
   - which panels are visible;
   - which actions are available;
   - what the safety rail shows;
   - how registration and pen-clearance progress appear on both surfaces.

## Plotter adaptation

| Klipper/RatOS pattern | Plotter adaptation | Do not copy |
|---|---|---|
| Current print card | Current plot job, artwork/path preview, mode, revision, angle, progress, elapsed/remaining | Nozzle, filament, temperatures, layers |
| Temperature graph | Pen force, XY/A following error, stream latency, controller freshness | Heater graphs with no plotter sensor |
| Controls panel | Registration, home, pen-clear, park, jog only with authority | Extrude, retract, fan, heater controls |
| Webcam panel | West-side ESP32-P4 live camera and latest still | Multiple printer cameras by default |
| Macro groups | Reviewed plotter maintenance/registration groups, state-filtered | Arbitrary macro console in normal operator UI |
| Console | Advanced diagnostics with fixed/allowlisted commands | Raw command input exposed to every tailnet user |
| G-code files/history | Converter output jobs, immutable hash, completed/failed plot history | Filament estimates and slicer metadata |
| Emergency Stop | Persistent physical E-stop state and machine stop authority | A browser button that only pretends to stop motion |
| Device-class layouts | Distinct touch, desktop, tablet layouts | One card grid compressed onto every display |
| Themes | Dark default with semantic status colors and optional presets | Themes that alter safety/status meaning |

## Recommended design brief

### 720×1280 touch UI

Use KlipperScreen’s navigation and task size, but not its exact card grid.

```text
Persistent top status strip
  Sender | Controller | State | Pen | Network | Physical E-stop

Main area
  Idle:     2x3 large task grid
  Running:  current job + angle/status visualization + progress/time
  Held:     recovery and safe actions
  Fault:    cause, evidence, recovery

Persistent bottom area
  Start/Monitor | Register | Camera | Tools
```

Rules:

- one primary task per screen;
- 64 px or larger touch targets;
- maximum two navigation levels for normal work;
- secondary evidence via explicit drill-downs;
- status and physical safety state always visible;
- no dense settings tables on the touch panel.

### Wide desktop browser UI

Use Mainsail/Fluidd/RatOS’s information architecture:

```text
Persistent left rail
  Overview | Jobs | Files/History | Machine | Diagnostics | Camera | Settings

Central configurable workspace
  Current job | Registration | Plot preview | Job queue/history

Right rail
  Camera | Controller/probe | Pen force | Network | Alerts

Persistent global strip
  Connection | Hardware authority | Physical E-stop | Alerts
```

Rules:

- use a dark neutral base, not a wall of neon;
- allow collapsible/reorderable panels after the base workflow is stable;
- save separate layouts for desktop, tablet, and mobile;
- default desktop to high information density and touch to low density;
- use state-aware panel visibility;
- preserve one obvious current job and one obvious safety state.

## Visual direction implication for the nine prototypes

The most Klipper/RatOS-aligned structures are:

- touch: Command Deck or Orbital Command, after reducing glow and increasing
  neutral contrast;
- desktop: Industrial Terminal or Grid Zero for technical density;
- intermediate: Holographic Studio or Mission Timeline for artwork/job-centric
  views;
- avoid making Cyber Cabinet’s heavy skeuomorphism the default across every
  panel; it works as a specialized maintenance or machine-state skin.

The final design should borrow structural ideas, not copy a single prototype
unchanged.

## Source list

- Klipper, Features:
  <https://github.com/Klipper3d/klipper/blob/master/docs/Features.md>
- KlipperScreen README:
  <https://github.com/KlipperScreen/KlipperScreen>
- KlipperScreen panels:
  <https://klipperscreen.github.io/KlipperScreen/Panels/>
- KlipperScreen Job Status:
  <https://klipperscreen.github.io/KlipperScreen/Panels/Job_status/>
- KlipperScreen Configuration:
  <https://klipperscreen.github.io/KlipperScreen/Configuration/>
- KlipperScreen Theming:
  <https://klipperscreen.github.io/KlipperScreen/Theming/>
- Mainsail README:
  <https://github.com/mainsail-crew/mainsail>
- Mainsail dashboard organization:
  <https://docs.mainsail.xyz/features/dashboard-organisation>
- Mainsail history:
  <https://docs.mainsail.xyz/features/history>
- Fluidd README:
  <https://github.com/fluidd-core/fluidd>
- Fluidd customization:
  <https://github.com/fluidd-core/fluidd/blob/master/docs/docs/customize.md>
- RatOS README:
  <https://github.com/Rat-OS/RatOS>
- RatOS site:
  <https://os.ratrig.com/>
- RatOS KlipperScreen installer:
  <https://github.com/Rat-OS/RatOS/blob/master/src/modules/klipperscreen/start_chroot_script>
- RatOS Mainsail defaults:
  <https://github.com/Rat-OS/RatOS-theme/blob/master/default.json>
- RatOS Mainsail screenshot:
  <https://github.com/Rat-OS/RatOS/blob/master/site/static/img/mainsail.png>
- StarStack KlipperScreen fork:
  <https://github.com/StarStackCo/KlipperScreen-starstack>
- StarStack fork changes:
  <https://github.com/StarStackCo/KlipperScreen-starstack/blob/starstack/FORK_CHANGES.md>
- FLSUN Speeder Pad configuration:
  <https://github.com/Guilouz/Klipper-Flsun-Speeder-Pad>
- SonicPad-Debian:
  <https://github.com/Jpe230/SonicPad-Debian>
- Sovol SV06 ACE KlipperScreen installer:
  <https://github.com/R8CEH/klipperscreen_sovol_sv06_ace>
- Prind:
  <https://github.com/mkuf/prind>
- AndroidKlipperScreen:
  <https://github.com/naruhaxor/AndroidKlipperScreen>
- QlipperSqreen:
  <https://github.com/saascrash/QlipperSqreen>
