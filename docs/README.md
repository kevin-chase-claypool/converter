# Documentation Map

[V2 directory](GUIDE.md) · [Lab notes](BENCH.md) · [Design decisions](DECISIONS.md)

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Getting started](START_HERE.md) · [Recent changes](changes/INDEX.md)

For the current end-to-end system data paths (normal plotting, P100 startup
registration, toolhead lifecycle, faults, and commissioning), open
[`system_data_flow.html`](system_data_flow.html). Its comparison baselines and
update procedure are in
[`architecture/SYSTEM_DATA_FLOW_RECORD.md`](architecture/SYSTEM_DATA_FLOW_RECORD.md).
For the intended P100 command/sensor/reply ownership by stage, open
[`p100-data-movement.html`](p100-data-movement.html).

## Start by task

| Task | Read first | Current source of truth |
|---|---|---|
| System architecture and subsystem dependencies | [System architecture](architecture/SYSTEM_ARCHITECTURE.md) | [Interface definitions](integration/INTERFACES.md) |
| Windows converter UI or behavior | [`../software/README.md`](../software/README.md) | Code under `software/`; behavior in `software/README.md` |
| Converter V2 Windows/.NET foundation | [`research/2026-12-11-converter-v2-windows-dotnet-foundation.md`](research/2026-12-11-converter-v2-windows-dotnet-foundation.md) | `ADR-019`; the external compatibility lab; package lock files |
| Converter V2 workflow, preparation defaults, measured CMYK ink profiles, embedded ICC conversion, adjustable final-adjusted white-paper threshold, sharpening/k-only cleanup, artwork fit/scale/placement, 14-inch drawable envelope, safe planning-circle clipping, paper-space screen pitch, strictly fixed one-band CMYK sine lattices with global phase integration and channel-necessity masking at the accepted 4 mm dense pitch, universal cumulative `C45 / M67.5 / Y22.5 / K0` fixed parked bed angles from common `X0 Y0 A0` with one initial A tilt and machine-Y wave rows, temporal preview coverage averaging, workspace Stipple removal, shared Preview/Cancel controls, subtractive export/progress/presets, and SVG/GPU shell | [`architecture/CONVERTER_V2_WORKFLOW.md`](architecture/CONVERTER_V2_WORKFLOW.md) | [`../v2/README.md`](../v2/README.md), `ADR-020`, `ADR-038`, `ADR-063`–`ADR-095`, package locks, planner/workspace tests, runtime evidence |
| Converter V2 migration scope and Python parity corpus | [`architecture/CONVERTER_V2_MIGRATION_PARITY.md`](architecture/CONVERTER_V2_MIGRATION_PARITY.md) | `ADR-035`, `v2/migration/scope.json`, `v2/migration/parity-scenarios.json`, generated Python baseline and freshness tests |
| Converter V2 typed settings and profiles | [`architecture/CONVERTER_V2_SETTINGS_PROFILES.md`](architecture/CONVERTER_V2_SETTINGS_PROFILES.md) | `ADR-036`, `ConverterV2.Planning` settings/profile records, Python settings-file bridge, persistence and default-parity tests |
| Converter V2 native Convert slice | [`architecture/CONVERTER_V2_NATIVE_CONVERT_SLICE.md`](architecture/CONVERTER_V2_NATIVE_CONVERT_SLICE.md) | `ADR-037`, `ConverterV2.NativePlanning`, explicit capability routing, motion events, native G-code, Python fallback |
| Converter V2 planned-motion playback | [`architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`](architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md) | `ADR-038`, shared `MotionProgram`, G-code readback, non-authoritative playback, completed/pending motion rendering |
| Converter V2 native geometry post-processing | [`architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md`](architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md) | `ADR-039`, simplification, endpoint joining, intersection routing/retrace, contour reversal and ordering, geometry statistics |
| Converter V2 native fill and hatch | [`architecture/CONVERTER_V2_FILL_HATCH.md`](architecture/CONVERTER_V2_FILL_HATCH.md) | `ADR-040`, `ADR-051`, closed-region fills, rendered-tone sine gradient, density caps, Python fallback for remaining advanced screens |
| Converter V2 CMYK set audit and publication | [`architecture/CONVERTER_V2_CMYK_SET_PUBLICATION.md`](architecture/CONVERTER_V2_CMYK_SET_PUBLICATION.md) | `ADR-052`, four-channel identity, registration audit, compensation inversion, rollback publication, and manifest |
| Converter V2 CMYK preparation, ICC conversion, artwork placement, separation, and screens | [`architecture/CONVERTER_V2_CMYK_SEPARATION.md`](architecture/CONVERTER_V2_CMYK_SEPARATION.md) | `ADR-053`–`ADR-055`, `ADR-057`–`ADR-061`, `ADR-076`–`ADR-096`, `ADR-098`–`ADR-100`; raster/ICC/placement/separation, adjustable final-adjusted white-paper threshold, native line/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave screens, Python parity, strictly fixed one-band sine-row lattices/phase and channel-necessity masking, fixed parked-angle G-code with machine-X amplitude/machine-Y rows, corrected row-locked Wave compensation, yellow-reference fixed-angle pen alignment, optional corner registration fiducials, accepted 4 mm dense pitch, and workspace Stipple removal |
| Converter V2 CMYK fixed-angle program set | [`architecture/CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md`](architecture/CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md) | `ADR-056`, `ADR-100`, per-ink parked angles, shared registration crosses, corrected raw/row-locked compensation, fixed-angle pen-alignment conversion, audited G-code, publisher handoff |
| Converter V2 CMYK shared rotating-A program set | [`architecture/CONVERTER_V2_CMYK_SHARED_A_GCODE.md`](architecture/CONVERTER_V2_CMYK_SHARED_A_GCODE.md) | `ADR-062`, one paper-X A schedule, prescribed-theta motion, raw/row-locked compensation, registration audit, manifest trajectory evidence |
| Klipper/RatOS touch and browser UI reference | [`research/2026-12-12-klipper-hmi-ui-patterns.md`](research/2026-12-12-klipper-hmi-ui-patterns.md) | KlipperScreen, Mainsail, Fluidd, RatOS, and plotter-specific adaptation |
| ioSender fork staging and migration boundary | [`../v2/forks/ioSender/FORK.md`](../v2/forks/ioSender/FORK.md) | `ADR-021`, upstream `2.0.48` pin, dependency and license inventory |
| Pi sender supervisor API, Windows client, monitor, and diagnostics | [`integration/SENDER_SUPERVISOR_API.md`](integration/SENDER_SUPERVISOR_API.md) | `ADR-022`, `ADR-023`, `ADR-025`–`ADR-028`, `ADR-031`, persistent jobs, owner lease, Windows client, fail-closed Start gate, read-only probe, SSE monitor, integrity/support diagnostics, token rotation |
| Tailnet HMI, browser console, and sender access | [`integration/TAILSCALE_ACCESS.md`](integration/TAILSCALE_ACCESS.md) | `ADR-032`, separate touch/browser surfaces, loopback Serve targets, no Funnel, settings proxy, rollback |
| Stationary ESP32-P4 camera boundary and loopback adapter | [`integration/CAMERA_DEVICE_API.md`](integration/CAMERA_DEVICE_API.md) | `ADR-024`, `ADR-034`, `ConverterV2.Camera.Abstractions`, Waveshare routes, fixed west-side architecture, disabled-by-default Pi proxy and HMI live view |
| Isolated plotter Ethernet | [`integration/MACHINE_NETWORK.md`](integration/MACHINE_NETWORK.md) | `ADR-029`, staged NetworkManager profile, address plan, manual activation and rollback |
| HMI and settings OTA | [`../hmi/deploy/OTA.md`](../hmi/deploy/OTA.md) | `ADR-030`, checksummed versioned release, health gate, rollback, kiosk/unit update |
| CMYK calibration print/scan analysis | [`testing/CMYK_CALIBRATION.md`](testing/CMYK_CALIBRATION.md) | `software/generator_tabs/cmyk_sheet.py`, `tools/cmyk_calibrate.py` |
| Converter algorithms or historical tradeoffs | [`HANDOFF.md`](HANDOFF.md) relevant section only | Code under `software/converter_core/`; deep rationale in `HANDOFF.md` |
| Kaleidoscope designs (image to mirrored artwork) | [`../software/README.md`](../software/README.md) | `software/qt_kaleidoscope.pyw` and `software/converter_core/kaleidoscope.py` |
| RP23CNC/grblHAL work | [`../firmware/README.md`](../firmware/README.md) | Relevant file under `firmware/grblhal/` |
| Pen-pressure firmware | [`../firmware/pen_pressure/README.md`](../firmware/pen_pressure/README.md) | `firmware/pen_pressure/` |
| Power distribution | [`hardware/POWER_DISTRIBUTION.md`](hardware/POWER_DISTRIBUTION.md) | `hardware/WIRING_TABLE.md` plus the power-only schematic |
| Frame and Y drag-chain mechanics | [`hardware/MECHANICAL_FRAME.md`](hardware/MECHANICAL_FRAME.md) | Current physical configuration and operator evidence |
| Wiring or pin assignment | [`hardware/WIRING_TABLE.md`](hardware/WIRING_TABLE.md) | `hardware/WIRING_TABLE.md` |
| Part selection or electrical rating | [`hardware/BOM.md`](hardware/BOM.md) | `hardware/BOM.md` |
| Toolhead pen mount or spring mechanics | [`hardware/TOOLHEAD_MECHANICS.md`](hardware/TOOLHEAD_MECHANICS.md) | `hardware/TOOLHEAD_MECHANICS.md` |
| Subsystem interface or units | [`integration/INTERFACES.md`](integration/INTERFACES.md) | `integration/INTERFACES.md` |
| ioSender/converter streaming readiness | [`integration/IOSENDER_CONVERTER_COMPATIBILITY_REVIEW.md`](integration/IOSENDER_CONVERTER_COMPATIBILITY_REVIEW.md) | Review plus F-02, M-06, F-05, and P100 commissioning evidence |
| Current priorities | [`project/ROADMAP.md`](project/ROADMAP.md) | `project/ROADMAP.md` |
| Test or bench work | [`testing/TEST_PLAN.md`](testing/TEST_PLAN.md) | Test plan plus `report/lab-notes/` evidence |
| Why a lasting decision was made | [`decisions/`](decisions/) | Applicable ADR |
| What changed recently | [`changes/INDEX.md`](changes/INDEX.md) | Categorized change note |
| Chronological successes and failures | [`project/ENGINEERING_LOG.md`](project/ENGINEERING_LOG.md) | Engineering log |

## Document roles

Each type has one job:

- **Current-state documents** describe how the project works now.
- **Change notes** explain one meaningful change, its verification, and risks.
- **Engineering log** records milestones, failures, measurements, and decisions
  in chronological order. Its generated topic index links to those same entries
  without copying their bodies.
- **Roadmap** tracks incomplete and completed project work.
- **ADRs** preserve decisions with lasting architectural consequences.
- **Lab notes** contain raw physical-test evidence.
- **Git history** remains the record for incidental edits and mechanical
  cleanup that do not warrant a separate narrative.

Avoid copying the same detailed explanation into multiple documents. Put the
full detail in the authoritative document and link to it elsewhere.

## Large reference documents

[`HANDOFF.md`](HANDOFF.md) is a deep technical reference and historical design
record. Search it by topic; it is not required front-to-back reading.

[`project/ENGINEERING_LOG.md`](project/ENGINEERING_LOG.md) is intentionally
append-only and will grow. Search by component, test ID, status, or error text.

## Validation

The commands below also rebuild and check the directory, lab notes by month and design decisions by number. Stage new documents with Git first so they appear in the indexes. Edit the original document titles, then regenerate the indexes. A downloaded ZIP keeps the indexes that shipped with it.

After documentation changes:

```powershell
python tools\docs_index.py --write
python tools\docs_index.py --check
```

The first command rebuilds change indexes from note metadata. The second checks
generated indexes, note metadata, duplicate IDs, and local Markdown links.
