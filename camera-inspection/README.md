# XYθ CoreZB Camera Inspection & Precision Calibration

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Main directory](../docs/GUIDE.md) · [Lab notes](../docs/BENCH.md)

> **Historical camera design; current override (2026-12-26):** The CoreZB /
> CoreXY camera gantry was removed. The current system is one fixed camera on
> an upside-down 3030 L at the west side of the rotating bed. Use
> [`../CAMERA_CALIBRATION_HANDOFF.md`](../CAMERA_CALIBRATION_HANDOFF.md),
> [`architecture.md`](architecture.md), and ADR-020/021/023 for current goals,
> hardware, capture boundary and rolling calibration. CoreZB planning text
> below is retained for project history and must not be implemented.

**Project index** · [Hardware inventory](hardware-inventory.md) · [Roadmap](roadmap.md)

This subproject extends the existing XYθ pen plotter with an independent camera gantry, image-based stroke inspection, optical rotary calibration, and a Pi-hosted local sender/HMI on the Raspberry Pi Touch Display 2.

> **Project status:** The ESP32-P4 Ethernet/signed-OTA foundation and a
> production OV5647 still endpoint are implemented and bench-verified. A
> Windows offline synthetic analysis slice now verifies profiles and executed
> trajectories, matches ink observations, fits a candidate addition to the
> existing compensation mesh, validates held-out evidence and records explicit
> future-print review without activation. Camera/Pi scanning, AprilTag and
> optical registration, ink extraction, stitched imagery, durable profile
> management and live integration remain unimplemented. Purchase status is not
> inferred from selections or shopping carts.

## Navigate the project

**Deployed HMI UI:** [hmi/README.md](../hmi/README.md) documents the Android-style
hierarchical navigation, safe demo mode, and RPI4-HMI kiosk deployment. This is
the deployed touchscreen frontend, **not** a live sender or connected optical
system.


| Document | Contents |
|---|---|
| **[Hardware inventory](hardware-inventory.md)** | Existing machine hardware, new CoreZB selections, explicitly owned items, purchase checklist and compatibility risks |
| **[Architecture](architecture.md)** | Host/ESP32-P4/RP23CNC responsibilities, Ethernet, coordinate systems and synchronization |
| **[Inspection](inspection.md)** | Captured ink vs executed G-code, projection, segmentation, error metrics and overlays |
| **[Calibration](calibration.md)** | Permanent bed AprilTag ring, optional paper fiducials, optical center/Theta-zero registration, rotary characterization and validation |
| **[Fiducial-ring prototype](fiducial-ring/README.md)** | 18.196236-inch-OD / 16-inch-ID geometry, STEP/3MF files, two-color print procedures and remaining optical/mechanical qualification |
| **[Camera qualification targets](camera-calibration/README.md)** | Temporary checkerboard, 200 mm ruler and B00-B19 tag sheet plus mounted-camera calibration/capture procedure |
| **[Touchscreen](touchscreen.md)** | Native 720×1280 hierarchical touch HMI, Home/Run/Jog/Tools/Inspect and Back buttons |
| **[Roadmap](roadmap.md)** | Phases, milestones, verification tasks and unresolved decisions |

## Major subsystems

1. **Existing plotter:** RP23CNC/grblHAL, XY pen gantry, θ rotating 3D-printed bed, independent pen-force subsystem.
2. **CoreZB:** Independently homed overhead camera XY carriage on the same machine frame.
3. **Vision node:** Owned UeeKKoo ESP32-P4-POE-ETH board with the confirmed Waveshare OV5647; headless internal-flash network/OTA and 800×1280 hardware-JPEG capture are verified over PoE. Bed-facing optical performance remains to qualify.
4. **Supervisory host:** Raspberry Pi 4 (2 GB) is the planned local G-code sender, capture coordinator and approved-calibration store; sender software and integration remain to be validated. Only one sender may control RP23CNC.
5. **Touchscreen:** Official Raspberry Pi Touch Display 2 attached directly to the Pi 4, with native resolution/orientation support.
6. **Metrology:** Camera registration, rotary-bed center/index calibration, deviation measurement and validated compensation.

## Goals

- **Finish each drawing before inspection**; then register bed center/Theta zero from outer fiducials and scan the completed artwork (paper fiducials optional) with overlapping CoreZB camera images and known stationary bed/camera positions. Use measured, repeatable errors to calibrate **future** prints.
- Compare only **executed** reference strokes against actual ink, not future planned strokes.
- Show projected path, observed ink, and quantified deviations in calibrated millimeters.
- Use the permanent outer AprilTag ring for optical center and Theta-zero registration; center and index circles or magnetic sensors are not required on the camera carriage.
- Fit multi-angle perimeter-target measurements to estimate the physical rotation center; characterize repeatable mechanical errors.
- Validate compensation on independent test patterns before integrating into a single control layer.

## Confirmed design constraints

- **No pen-force DRO:** The pen-pressure/load-cell controller is separate from ioSender.
- **Single motion authority:** Browser and ESP32-P4 must not independently stream commands to RP23CNC.
- **Real measurement vs commanded coordinates:** Step counts do not establish physical accuracy.
- **Optical reference limitations:** A center magnet may not coincide with the true rotation center; one perimeter marker does not uniquely establish all angular errors.
- **Screen fit:** Touch Display 2 native 720×1280 panel, rotate in software as required; no stretched camera image and always-visible X/Y/θ/feed DRO.
- **Safety:** Physical emergency stop independent of software.
- **Procurement honesty:** Selected/cart parts remain unconfirmed until receipts or user confirmation.

## Development order

**Inventory and compatibility → CoreZB motion → post-print image scanning → camera/bed calibration → complete-artwork inspection → systematic error modeling → converter compensation for future prints → independent verification → touchscreen integration.**

See [roadmap.md](roadmap.md) for actionable checklists. Keep measurements, calibration coefficients, firmware versions, and before/after tests together when implementation begins.

## November 2026 processing split

The ESP32-P4 now handles MIPI-CSI still capture and hardware JPEG encoding over Ethernet. Version 0.2.7 selects the confirmed Waveshare OV5647's 800×1280 portrait mode and returns clean hardware JPEGs through the PI4; version 0.2.6 used 800×800. Unmounted 30 s paced and 10 s unpaced HTTP capture checks completed without invalid frames. Optional preprocessing, focus/quality and metrology validation remain future work. Raspberry Pi 4 (2 GB) is to orchestrate optical center-first/B00-zero registration, optional paper-marker checks and post-print artwork scans, capture and archive images, manage approved profile versions, and drive Touch Display 2. Windows performs authoritative stroke-to-G-code registration, geometric error analysis, and rolling-calibration candidate fitting. Post-print tiled still-image inspection is the baseline; the camera pipeline remains to be validated and benchmarked. See [architecture.md](architecture.md).

## Post-print registration and version synchronization

After verified safe completion, every job requires **optical bed-center and Theta-zero registration** and artwork scanning while the drawing remains taped down. Paper fiducials are optional, not mandatory, and paper movement may remain ambiguous without them. The bed frame describes rotary mechanics; the paper frame describes sheet placement when observable. Keep their models separately versioned. Windows must synchronize and verify the Pi-approved calibration profile before applying compensation through the existing converter engine, and the Pi must verify the pinned profile/hash when accepting G-code. See [architecture.md](architecture.md), [calibration.md](calibration.md), and [inspection.md](inspection.md).

## December 2026 offline analysis foundation

`software/converter_core/post_print/` implements the first read-only analysis
seam behind [ADR-020](../docs/decisions/ADR-020-offline-post-print-calibration-analysis.md).
It consumes immutable job/inspection records after capture and ink extraction;
it does not operate a camera or machine. Eight synthetic tests cover pinned
profile/manifest rejection, confirmed-park capture, translation/rotation/center
residuals, overlap ambiguity, missing/extra ink, paper-shift separation,
baseline-plus-residual mesh fitting, independent held-out validation,
repeatability and explicit review. These results are software evidence only.

The optical fiducial ring now has **prototype STEP/3MF files** for the
owner-corrected `18.196236 in` OD / `16 in` ID geometry: a 20-tag `tag36h11`
layout with a 1.2 mm black base and 0.2 mm raised white foreground for one
filament swap. The outside rim was widened to match the owner-reported actual
print-bed diameter, while the 215.9 mm tag orbit, inner bore and east magnet
hole remained fixed. The generated view decodes all 20 IDs and OrcaSlicer
reports one manifold mesh.
Two print variants are provided: a pre-flipped two-material first-layer inlay
with co-planar flush white/black geometry for a manual mid-layer change with
no AMS/MMU, and a normal-orientation black-then-white relief fallback.
An east `6.127 mm` through-hole at the measured `223.675804 mm` index-magnet
radius locates the ring over the embedded bed magnet for gluing and includes
the owner-specified `0.005 in` diametral allowance. All 20 tags
remain evenly spaced at `18°`; the whole pattern is rotated `9°`, placing
`B00` at `+9°` and `B19` at `-9°` with the east magnet centered between them.
The earlier `18.000 in` OD prototype decoded all 20 tags with the mounted
IMX477. That result does not qualify the widened rim. Revised printed
dimensions/contrast, physical tape/rim fit, magnet-hole fit and repeatable
mechanical attachment remain qualification checks. See the
[`fiducial-ring prototype`](fiducial-ring/README.md).

The approved fiducials and paper-placement guides are now also integrated into
the actual Onshape plotter-bed solid. The generated pre-flipped two-color
[`integrated-bed 3MF`](fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf)
is flush within a `0.20 mm` top-face layer, keeps the original `15.27 mm`
thickness, adds no magnet knockout and is loaded by Orca as a 61-part
manifold. Its structured black core keeps slicing practical; smooth rim
geometry is Boolean-unioned into that core so the outer bed is a single closed
shell with 0.018 mm maximum chord sag. The separate fine white mesh retains
126-vertex guide circles. The owner-preset two-color headless slice completes
in 34.0 seconds. Physical print and
mounted-camera decode remain pending.
