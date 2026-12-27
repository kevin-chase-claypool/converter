# XYθ Stationary Camera Inspection & Precision Calibration

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [V2 directory](../docs/GUIDE.md) · [Lab notes](../docs/BENCH.md)

**Project index** · [Hardware inventory](hardware-inventory.md) · [Roadmap](roadmap.md)

This subproject extends the existing XYθ pen plotter with a stationary west-side
camera, image-based stroke inspection, optical rotary calibration, and a
Pi-hosted local sender/HMI on the Raspberry Pi Touch Display 2.

> **Project status:** Design and feasibility documentation. No inspection or
> compensation software is claimed implemented. Purchase status is not inferred
> from selections or shopping carts.

**Current camera baseline (2026-12-12):** one stationary ESP32-P4-ETH camera on
an inverted-L west-side arm, looking over the left radial half of the rotating
bed. See
[`STATIONARY_CAMERA_ARCHITECTURE.md`](STATIONARY_CAMERA_ARCHITECTURE.md) and
[`ADR-024`](../docs/decisions/ADR-024-stationary-west-camera.md). Moving CoreZB
sections in older documents are historical unless explicitly retained.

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
| **[Touchscreen](touchscreen.md)** | Native 720×1280 hierarchical touch HMI, Home/Run/Jog/Tools/Inspect and Back buttons |
| **[Roadmap](roadmap.md)** | Phases, milestones, verification tasks and unresolved decisions |

## Major subsystems

1. **Existing plotter:** RP23CNC/grblHAL, XY pen gantry, θ rotating 3D-printed bed, independent pen-force subsystem.
2. **Stationary camera station:** Fixed inverted-L west-side mount over the left
   radial half of the rotating bed; no camera XY carriage in the baseline.
3. **Vision node:** Selected Waveshare ESP32-P4-ETH with MIPI-CSI camera,
   100 Mbps Ethernet, and optional PoE; performance to benchmark.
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

**Inventory and compatibility → ESP32 camera/Ethernet bring-up → fixed-mount
coverage calibration → bed-angle post-print scanning → camera/bed calibration →
complete-artwork inspection → systematic error modeling → converter
compensation for future prints → independent verification → touchscreen
integration.**

See [roadmap.md](roadmap.md) for actionable checklists. Keep measurements, calibration coefficients, firmware versions, and before/after tests together when implementation begins.

## November 2026 processing split

ESP32-P4-ETH handles MIPI-CSI still capture, supported JPEG encoding, optional
lightweight image preprocessing and Ethernet delivery. Raspberry Pi 4 (2 GB)
orchestrates fixed-camera/bed-angle registration, optional paper-marker checks
and post-print artwork scans, captures and archives images, manages approved
profile versions, and drives Touch Display 2. Windows performs authoritative
stroke-to-G-code registration, geometric error analysis, and
rolling-calibration candidate fitting. Post-print multi-angle still-image
inspection is the baseline; software remains to be implemented and benchmarked.

## Post-print registration and version synchronization

After verified safe completion, every job requires **optical bed-center and Theta-zero registration** and artwork scanning while the drawing remains taped down. Paper fiducials are optional, not mandatory, and paper movement may remain ambiguous without them. The bed frame describes rotary mechanics; the paper frame describes sheet placement when observable. Keep their models separately versioned. Windows must synchronize and verify the Pi-approved calibration profile before applying compensation through the existing converter engine, and the Pi must verify the pinned profile/hash when accepting G-code. See [architecture.md](architecture.md), [calibration.md](calibration.md), and [inspection.md](inspection.md).
