# Theta Pen Plotter — System Integration Project

A polar (XY + rotating-bed) pen-plotting system. SVG artwork is converted on a
host PC into G-code for a machine whose **bed rotates under an XY gantry**, with a
force-controlled pen. This repository is split into independent components so each
can be edited and iterated on its own.

## Components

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
