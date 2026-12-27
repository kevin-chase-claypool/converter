# XY-Theta Pen Plotter (XYθ)

I built this plotter with an XY gantry and a rotating bed. To draw a circle
centered on the bed, I can hold the pen at a fixed radius and turn the paper
one revolution. **Converter** turns SVG artwork into G-code for the three axes
(X, Y and A).

**[Converter V2](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop/v2)** is where I'm working now. I update the software
and machine as I build and test them. The links below follow the
`v2/csharp-desktop` branch unless marked `main`.

[Latest changes](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/changes/INDEX.md) · [Engineering log](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/project/ENGINEERING_LOG.md) · [Open work](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/project/ROADMAP.md) · [Photos, video and CAD](https://kevin-chase-claypool.github.io/#xytheta-pen-plotter-project)

| What you're looking for | Where to find it |
|---|---|
| Converter V2 for Windows | [Build and test](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/README.md#build-and-test) · [Run the preview](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/README.md#run-the-preview) · [C# source](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop/v2/src) |
| Artwork and toolpaths | [Sample files](https://github.com/kevin-chase-claypool/converter/tree/v2/csharp-desktop/samples) · [SVG workflow](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/architecture/CONVERTER_V2_WORKFLOW.md) · [Motion playback](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md) |
| Mechanical build | [Frame](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/MECHANICAL_FRAME.md) · [Toolhead](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/TOOLHEAD_MECHANICS.md) · [Parts list](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/BOM.md) |
| Electronics | [Wiring table](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/WIRING_TABLE.md) · [Power distribution](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/hardware/POWER_DISTRIBUTION.md) |
| Motion and pen pressure | [Firmware](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/firmware/README.md) · [Axis units and commands](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/integration/INTERFACES.md) · [Test plan](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/testing/TEST_PLAN.md) |
| Raspberry Pi and camera | [Pi setup](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/v2/deploy/rpi4/README.md) · [Camera interface](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/integration/CAMERA_DEVICE_API.md) · [Calibration notes on main](CAMERA_CALIBRATION_HANDOFF.md) |
| Python version on `main` | [Run Converter](#run-the-converter) · [Settings](software/README.md) · [Source](software/) |

[Full V2 documentation map](https://github.com/kevin-chase-claypool/converter/blob/v2/csharp-desktop/docs/README.md) · [Components on main](#components) · [System overview](#system-overview)

## Components

These folders and the launch instructions below are for `main`.

| Folder | What it is | Language / target |
|---|---|---|
| [`software/`](software/) | Host desktop app: SVG → G-code converter with a live Qt/OpenGL preview | Python 3 + PySide6 |
| [`firmware/`](firmware/) | Machine controller (motion via grblHAL) + the pen-pressure control system | grblHAL on RP23CNC; SparkFun Pro Micro RP2350 on the toolhead |
| [`docs/`](docs/) | Design/handoff notes and the System Integration in Robotics report | Markdown |
| [`samples/`](samples/) | Example SVG inputs and generated G-code outputs | assets |

New contributors and AI sessions should begin with
[`docs/START_HERE.md`](docs/START_HERE.md). It links the hardware inventory,
engineering log, master wiring table, architecture, interface contracts,
roadmap, test plan, and the categorized
[`change index`](docs/changes/INDEX.md).

For the current fixed-west-camera, fiducial-ring and rolling calibration
state, read [`CAMERA_CALIBRATION_HANDOFF.md`](CAMERA_CALIBRATION_HANDOFF.md)
before relying on historical camera-gantry plans in `docs/HANDOFF.md` or older
`camera-inspection/` notes.

For architecture, dependency, impact, or cross-subsystem investigations using
the local Ontoly graph, begin with the reusable
[`ONTOLY_PROMPT.md`](ONTOLY_PROMPT.md). It pairs graph evidence with the
authoritative interface, wiring, and commissioning records.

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
