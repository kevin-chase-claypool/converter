# XY-Theta Pen Plotter (XYθ) · Converter

<p align="center">
  <a href="docs/images/xy-theta-plotter.png"><img src="docs/images/xy-theta-plotter.png" width="320" alt="XY-Theta pen plotter with rotating bed, overhead camera, touchscreen and extended electronics tray"></a>
</p>

**Converter** turns SVG artwork into G-code for an XY gantry and a rotating bed (θ).
I’m developing **Converter V2** and updating the hardware as I build and test the machine.

## Project index

[Original Converter](#run-the-converter) · [Converter V2](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/README.md) · [V2 hardware](#v2-hardware-additions) · [Plotter build](#plotter-build) · [Updates](#rolling-updates)

| Find a document | Original Converter and camera | Converter V2 and Pi |
|---|---|---|
| Browse by topic | [Main directory](docs/GUIDE.md) | [V2 directory](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/GUIDE.md) |
| What was tested? | [Lab notes](docs/BENCH.md) | [V2 lab notes](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/BENCH.md) |
| Why was it designed this way? | [Design decisions](docs/DECISIONS.md) | [V2 decisions](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/DECISIONS.md) |

[Wiring diagrams](docs/GUIDE.md#wiring) · [Homing and registration](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/firmware/grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md) · [Camera calibration](CAMERA_CALIBRATION_HANDOFF.md) · [Research](docs/GUIDE.md#research) · [Reports](docs/GUIDE.md#reports)

| Software | Setup and source code |
|---|---|
| **[Converter](software/)** · Original Python app | [Run Converter](#run-the-converter) · [Settings](software/README.md#settings-groups-qt-app) · [Samples](samples/) |
| **[Converter V2](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop/v2)** · C# for Windows | [Build and test](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/README.md#build-and-test) · [Run the preview](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/README.md#run-the-preview) · [Source code](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop/v2/src) |
| V2 toolpaths | [SVG workflow](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/architecture/CONVERTER_V2_WORKFLOW.md) · [Motion playback](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md) · [Sample files](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop/samples) |

### V2 hardware additions

| Hardware | Setup and integration |
|---|---|
| Raspberry Pi 4 and Touch Display 2 | [Touchscreen and browser controls](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/hmi/README.md) · [Pi sender setup](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/deploy/rpi4/README.md) |
| Ethernet switch and controller | [Machine network](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/integration/MACHINE_NETWORK.md) · [RP23CNC Ethernet settings](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/firmware/grblhal/config/ethernet.md) |
| Stationary ESP32-P4-ETH camera | [Board firmware](firmware/esp32p4_eth/README.md) · [Camera interface](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/integration/CAMERA_DEVICE_API.md) · [Bed calibration](CAMERA_CALIBRATION_HANDOFF.md) |

### Plotter build

| Assembly | Drawings and documentation |
|---|---|
| Frame and rotating bed | [Photos, video and Onshape model](https://kevin-chase-claypool.github.io/#xytheta-pen-plotter-project) · [CAD files](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop/docs/hardware/cad) · [Frame](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/MECHANICAL_FRAME.md) |
| Electronics | [Parts list](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/BOM.md) · [Wiring table](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/WIRING_TABLE.md) · [Power distribution](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/POWER_DISTRIBUTION.md) |
| Motion and pen pressure | [Toolhead](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/TOOLHEAD_MECHANICS.md) · [Firmware](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/firmware/README.md) · [Axis units and commands](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/integration/INTERFACES.md) · [System overview](#system-overview) |

### Rolling updates

The original app and camera firmware are on `main`. Converter V2 development
is on [`v2/csharp-desktop`](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop). The links above open the relevant branch directly.

- **Converter V2** — [Change notes](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/changes/INDEX.md) · [Engineering log](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/project/ENGINEERING_LOG.md) · [Roadmap](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/project/ROADMAP.md) · [Test plan](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/testing/TEST_PLAN.md) · [Documentation map](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/README.md)
- **Main** — [Change notes](docs/changes/INDEX.md) · [Engineering log](docs/project/ENGINEERING_LOG.md) · [Components](#components) · [Documentation map](docs/README.md)

## Components

These folders and the launch instructions below are for `main`.

| Folder | What it is | Language / target |
|---|---|---|
| [`software/`](software/) | Host desktop app: SVG → G-code converter with a live Qt/OpenGL preview | Python 3 + PySide6 |
| [`firmware/`](firmware/) | Machine controller (motion via grblHAL) + the pen-pressure control system | grblHAL on RP23CNC; SparkFun Pro Micro RP2350 on the toolhead |
| [`docs/`](docs/) | Design/handoff notes and the System Integration in Robotics report | Markdown |
| [`samples/`](samples/) | Example SVG inputs and generated G-code outputs | assets |

[Getting started](docs/START_HERE.md) covers the machine layout and how the
components work together. See the [documentation map](docs/README.md) for
wiring, parts and test procedures, or the [change index](docs/changes/INDEX.md)
for recent updates.

For the current fixed-west-camera, fiducial-ring and rolling calibration
state, read [`CAMERA_CALIBRATION_HANDOFF.md`](CAMERA_CALIBRATION_HANDOFF.md)
before relying on historical camera-gantry plans in `docs/HANDOFF.md` or older
`camera-inspection/` notes.

For a quick status view, open
[`project_management_overview.html`](project_management_overview.html) from the
repository root. It summarizes the active phase, current blockers, next work,
and links back to the controlling project documents.

## Run the converter

For the Python version on `main`, use the launcher below. For C# development,
see [Converter V2 build instructions](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/README.md#build-and-test).

Double-click **`converter.bat`**. It validates the explicit Python 3.13
installation and launches the Qt/OpenGL app with `pythonw.exe`, so the known
bare-`python` launcher alias cannot leave a console prompt instead of the UI.

For a terminal launch:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\pythonw.exe" `
  software\qt_svg_to_gcode.pyw
```

Set `CONVERTER_PYTHON` to another `python.exe` path if Python is installed
elsewhere.

See [`software/README.md`](software/README.md) for full usage and settings.

## System overview

```
   SVG  ──►  software/ (host)  ──►  .gcode  ──►  ioSender  ──►  RP23CNC + grblHAL  ──►  machine
                                                              │
                                                              └─ M3/M5 tool output ──►  pen-pressure MCU
```

- The host converter maps SVG artwork (bed-local coordinates) into machine
  `X/Y/A` moves for the rotating bed, and emits pen up/down as `M3`/`M5`.
- ioSender is the operator-facing G-code sender: it streams the saved G-code to
  RP23CNC over USB or Ethernet and provides the console, settings, jog, and
  status interface during setup and operation.
- grblHAL on RP23CNC parses the streamed G-code and drives the X/Y/A steppers.
- The pen-pressure system is an independent closed loop that treats the grblHAL
  `M3`/`M5` spindle/tool output state as a **mode override** (engage / lift) and
  otherwise holds a target contact force.

Use [`docs/README.md`](docs/README.md) to find the current architecture,
interfaces, tests, and open work. [`docs/HANDOFF.md`](docs/HANDOFF.md) retains
converter history and technical tradeoffs.
