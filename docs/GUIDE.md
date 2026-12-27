<a id="top-of-page"></a>

# Documentation directory

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Directory](GUIDE.md) · [Lab notes](BENCH.md) · [Design decisions](DECISIONS.md) · [Changes](changes/INDEX.md)

**Converter V2 · v2/csharp-desktop** · Switch to [Original Converter and camera firmware](https://github.com/kevin-chase-claypool/converter/blob/main/docs/GUIDE.md).

Use **Find** to search this page by board, feature or file title. For HTML diagrams, open the downloaded file with its supporting assets. Use the [wiring table](hardware/WIRING_TABLE.md) for current pin assignments.

[Project and schedule](#project) · [Converter and artwork](#software) · [Converter V2](#desktop) · [Mechanics and electronics](#hardware) · [Wiring and diagrams](#wiring) · [Motion and pen pressure](#control) · [Touchscreen and networking](#network) · [Camera and registration](#camera) · [Testing and calibration](#testing) · [Papers and presentations](#reports) · [Research and proposals](#research) · [Change history](#history) · [Credits and bundled references](#credits)

<a id="project"></a>
## Project and schedule

- [Project terminology](../CONTEXT.md)
- [Theta Pen Plotter — System Integration Project](../README.md)
- [Documentation Map](README.md)
- [Archived code-simplification snapshot](SIMPLIFICATION_PLAN.md)
- [Start Here](START_HERE.md)
- [System Architecture](architecture/SYSTEM_ARCHITECTURE.md)
- [System Data-Flow Record](architecture/SYSTEM_DATA_FLOW_RECORD.md)
- [Engineering Log](project/ENGINEERING_LOG.md)
- [PROJECT GANTT](project/PROJECT_GANTT.xlsx) · XLSX
- [Project Roadmap](project/ROADMAP.md)
- [system data flow](system_data_flow.html) · HTML
- [project management overview](../project_management_overview.html) · HTML

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="software"></a>
## Converter and artwork

- [ioSender configuration backup](../config/iosender/README.md)
- [Converter Technical Reference](HANDOFF.md)
- [Motif library](../motifs/README.md)
- [Ironwood for Turtletoy](../samples/turtletoy/ironwood.md)
- [webgl preview test](../samples/webgl_preview_test.html) · HTML
- [Host software — SVG → G-code converter](../software/README.md)
- [Generator tabs](../software/generator_tabs/README.md)
- [Plotting Maps (vendored)](../software/plotting_maps/README.md)
- [Plotting Maps application](../software/plotting_maps/index.html) · HTML

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="desktop"></a>
## Converter V2

- [Converter V2 Native Bed Compensation](architecture/CONVERTER_V2_BED_COMPENSATION.md)
- [Converter V2 Native CMYK Fixed-Angle G-code](architecture/CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md)
- [Converter V2 CMYK Composite Separation](architecture/CONVERTER_V2_CMYK_SEPARATION.md)
- [Converter V2 CMYK Set Audit and Publication](architecture/CONVERTER_V2_CMYK_SET_PUBLICATION.md)
- [Converter V2 Native CMYK Shared Rotating-A G-code](architecture/CONVERTER_V2_CMYK_SHARED_A_GCODE.md)
- [Converter V2 Native DP and Greedy Theta Resolvers](architecture/CONVERTER_V2_DP_GREEDY_RESOLVERS.md)
- [Converter V2 Native Fill and Hatch](architecture/CONVERTER_V2_FILL_HATCH.md)
- [Converter V2 Native Geometry Post-Processing](architecture/CONVERTER_V2_GEOMETRY_POSTPROCESSING.md)
- [Converter V2 Migration Scope and Parity](architecture/CONVERTER_V2_MIGRATION_PARITY.md)
- [Converter V2 Native Convert Slice](architecture/CONVERTER_V2_NATIVE_CONVERT_SLICE.md)
- [Converter V2 Planned-Motion Playback](architecture/CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md)
- [Converter V2 Native rTheta and Tangent Motion](architecture/CONVERTER_V2_RTHETA_MOTION.md)
- [Converter V2 Typed Settings and Profiles](architecture/CONVERTER_V2_SETTINGS_PROFILES.md)
- [Converter V2 Workflow Architecture](architecture/CONVERTER_V2_WORKFLOW.md)
- [Converter V2 setup, build and preview](../v2/README.md)
- [RPi4 Sender OTA Deployment](../v2/deploy/rpi4/README.md)
- [Converter V2 Forks](../v2/forks/README.md)
- [Theta ioSender Fork Staging](../v2/forks/ioSender/FORK.md)
- [ioSender changelog](../v2/forks/ioSender/changelog.md)
- [ioSender documentation](../v2/forks/ioSender/readme.md)
- [Converter V2 Camera Abstractions](../v2/src/ConverterV2.Camera.Abstractions/README.md)
- [Converter V2 Sender Client](../v2/src/ConverterV2.Sender.Client/README.md)
- [Converter V2 Pi Sender Service](../v2/src/ConverterV2.Sender.Service/README.md)
- [Converter V2 Test Support](../v2/tests/ConverterV2.TestSupport/README.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="hardware"></a>
## Mechanics and electronics

- [Hardware Inventory](hardware/BOM.md)
- [Mechanical frame and moving harness](hardware/MECHANICAL_FRAME.md)
- [Toolhead Pen Mount and Spring Mechanics](hardware/TOOLHEAD_MECHANICS.md)
- [Hardware CAD](hardware/cad/README.md)
- [MEISHILE S 120 12 manual](hardware/references/MEISHILE-S-120-12-manual.pdf) · PDF
- [RP23CNC user manual](hardware/references/RP23CNC-user-manual.pdf) · PDF
- [RP23U5XBB assembly instructions](hardware/references/RP23U5XBB-assembly-instructions.pdf) · PDF
- [PC817C minimum-wire through-hole build](../hardware/pc817-interface/PERFBOARD_BUILD.md)
- [Pro Micro JST Harness](../hardware/pc817-interface/PRO_MICRO_JST_HARNESS.md)
- [PC817C three-channel isolated interface](../hardware/pc817-interface/README.md)
- [pc817 interface v0.2 drc](../hardware/pc817-interface/pc817-interface-v0.2-drc.txt) · TXT
- [pc817 perfboard v1 drc](../hardware/pc817-interface/pc817-perfboard-v1-drc.txt) · TXT
- [pcb drc report](../hardware/pc817-interface/pcb-drc-report.txt) · TXT

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="wiring"></a>
## Wiring and diagrams

Quick views · [Top view](../plotter-top-down-wiring-schematic.png) · [Power](../power-distribution-schematic.png) · [Toolhead](../toolhead-wiring-diagram.png) · [Controller interface](../rp23cnc-pro-micro-interface-schematic.png) · [Emergency stop](hardware/estop-topology.png)

- [electronics layout and wiring](electronics_layout_and_wiring.html) · HTML
- [full wiring diagram](full_wiring_diagram.html) · HTML
- [Emergency-stop topology](hardware/ESTOP_TOPOLOGY.md)
- [Power Distribution](hardware/POWER_DISTRIBUTION.md)
- [Master Wiring Table](hardware/WIRING_TABLE.md)
- [wiring table mobile](hardware/wiring-table-mobile.html) · HTML
- [plotter photo style wiring viewer](../plotter-photo-style-wiring-viewer.html) · HTML
- [plotter pinout schematic](../plotter-pinout-schematic.html) · HTML
- [plotter top down wiring schematic viewer](../plotter-top-down-wiring-schematic-viewer.html) · HTML
- [plotter wiring schematic viewer](../plotter-wiring-schematic-viewer.html) · HTML
- [toolhead wiring diagram viewer](../toolhead-wiring-diagram-viewer.html) · HTML

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="control"></a>
## Motion and pen pressure

- [homing data flow](homing_data_flow.html) · HTML
- [Integration Interfaces](integration/INTERFACES.md)
- [ioSender-to-Converter Compatibility Review](integration/IOSENDER_CONVERTER_COMPATIBILITY_REVIEW.md)
- [p100 data movement](p100-data-movement.html) · HTML
- [Firmware - machine controller + pen pressure](../firmware/README.md)
- [Homing and Magnetic Registration](../firmware/grblhal/HOMING_AND_MAGNETIC_CALIBRATION.md)
- [grblHAL - motion control on RP23CNC / RP23U5XBB](../firmware/grblhal/README.md)
- [Archived RP23U5XBB Ethernet and grblHAL bring-up plan](../firmware/grblhal/UPCOMING_CODING_STEPS.md)
- [grblHAL Machine Configuration](../firmware/grblhal/config/README.md)
- [RP23U5XBB baseline build record](../firmware/grblhal/config/build-record.md)
- [RP23CNC Ethernet Configuration](../firmware/grblhal/config/ethernet.md)
- [RP23U5XBB Magnetic-Homing Candidate Build](../firmware/grblhal/config/homing-candidate.md)
- [RP23CNC grblHAL settings](../firmware/grblhal/config/machine-settings.md)
- [settings 2026 10 25](../firmware/grblhal/config/settings-2026-10-25.txt) · TXT
- [RP23CNC filesystem macros](../firmware/grblhal/macros/README.md)
- [controller manifest 2026 10 25](../firmware/grblhal/macros/controller-manifest-2026-10-25.txt) · TXT
- [Toolhead Control Strategy](../firmware/pen_pressure/CONTROL_STRATEGY.md)
- [Pen pressure control](../firmware/pen_pressure/README.md)
- [TRACE_SETTLE_MS tuning (E-07B fast trace)](../firmware/pen_pressure/e07b_hx711_actuator_steps/2026-09-13-trace-settle-ms-tuning.md)
- [E-07D Pro Micro-only known-mass calibration](../firmware/pen_pressure/e07d_cs1238_known_mass_calibration/README.md)
- [requirements](../firmware/pen_pressure/e07d_cs1238_known_mass_calibration/pc_logger/requirements.txt) · TXT
- [E-09F guarded CS1238 force-hold test](../firmware/pen_pressure/e09f_cs1238_guarded_force_hold/README.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="network"></a>
## Touchscreen and networking

- [Isolated Machine Ethernet Network](integration/MACHINE_NETWORK.md)
- [Sender Diagnostics, Integrity, and Token Rotation](integration/SENDER_DIAGNOSTICS.md)
- [Converter V2 Sender Supervisor API](integration/SENDER_SUPERVISOR_API.md)
- [Tailnet-only Browser and Sender Access](integration/TAILSCALE_ACCESS.md)
- [Theta Turnstone Touch Display 2 HMI — navigable frontend](../hmi/README.md)
- [HMI OTA Deployment](../hmi/deploy/OTA.md)
- [Desktop console](../hmi/desktop/index.html) · HTML
- [Touchscreen interface](../hmi/index.html) · HTML

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="camera"></a>
## Camera and registration

Start with the [fixed camera and bed calibration](https://github.com/kevin-chase-claypool/converter/blob/main/CAMERA_CALIBRATION_HANDOFF.md). The overhead CoreZB gantry was retired.

- [Historical camera implementation plan](../camera-inspection/IMPLEMENTATION_PLAN.md)
- [Historical CoreZB camera design](../camera-inspection/README.md)
- [Stationary West-Side Camera Architecture](../camera-inspection/STATIONARY_CAMERA_ARCHITECTURE.md)
- [System architecture](../camera-inspection/architecture.md)
- [Optical calibration, rotary characterization and compensation](../camera-inspection/calibration.md)
- [Camera inventory including retired hardware](../camera-inspection/hardware-inventory.md)
- [Actual ink vs projected G-code inspection](../camera-inspection/inspection.md)
- [Implementation roadmap and unresolved engineering questions](../camera-inspection/roadmap.md)
- [Raspberry Pi Touch Display 2 — HMI specification (November 2026)](../camera-inspection/touchscreen.md)
- [ESP32-P4-ETH Camera Device API](integration/CAMERA_DEVICE_API.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="testing"></a>
## Testing and calibration

- [CMYK calibration](testing/CMYK_CALIBRATION.md)
- [Recommended Test Sequence](testing/RECOMMENDED_TEST_SEQUENCE.md)
- [Test Plan](testing/TEST_PLAN.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="reports"></a>
## Papers and presentations

- [Force calibration results package](report/FORCE_CALIBRATION_RESULTS.md)
- [YYYY-MM-DD - Test title](report/LAB_NOTE_TEMPLATE.md)
- [System Integration in Robotics — report](report/README.md)
- [System Integration Robotics Paper](report/System_Integration_Robotics_Paper.docx) · DOCX
- [Abstract](report/System_Integration_Robotics_Paper.md)
- [System Integration Robotics Paper](report/System_Integration_Robotics_Paper.pdf) · PDF
- [Theta Pen Plotter Summer Progress Update](report/Theta_Pen_Plotter_Summer_Progress_Update.pptx) · PPTX
- [s](report/lab-notes/README.md)
- [independent study presentation](../independent_study_presentation.html) · HTML

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="research"></a>
## Research and proposals

- [Implemented feature: Flow-Field CMYK (structure-tensor streamline hatching)](proposals/flow-field-cmyk.md)
- [r/plotterart terrain-shading projects — survey](research/2026-10-04-r-plotterart-terrain-shading-projects.md)
- [Generated tools accuracy audit](research/2026-10-06-generated-tools-accuracy-audit.md)
- [Generator tab fidelity audit](research/2026-10-06-generator-tab-fidelity-audit.md)
- [r/plotterart SVG generators — open-source shortlist](research/2026-10-06-r-plotterart-svg-generators.md)
- [CMYK color separation for pen plotters - open-source prior art from r/plotter and r/plotterart](research/2026-10-07-cmyk-separation-prior-art.md)
- [CMYK: this converter vs the best open-source references](research/2026-10-08-cmyk-vs-open-source.md)
- [Wave-row zero points and adjacent-row clearance in open-source generators](research/2026-10-24-wave-row-zero-points-and-clearance.md)
- [Bed compensation and simultaneous X/Y/A motion](research/2026-10-25-bed-compensation-and-simultaneous-xy-a-motion.md)
- [Pi Zero 2 W camera viewing over Tailscale](research/2026-10-28-pi-zero-camera-tailscale-viewing.md)
- [Row-locked bed compensation for equidistant Wave screens](research/2026-10-30-row-locked-bed-compensation.md)
- [Portrait Plotter HMI — historical design handoff (2026-11-11)](research/2026-11-11-portrait-hmi-design-handoff.md)
- [Converter V2 Windows/.NET Foundational Audit](research/2026-12-11-converter-v2-windows-dotnet-foundation.md)
- [ESP32-P4-ETH Camera Foundation](research/2026-12-12-esp32-p4-eth-camera-foundation.md)
- [Klipper HMI and Browser UI Patterns](research/2026-12-12-klipper-hmi-ui-patterns.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="history"></a>
## Change history

- [Change Index](changes/INDEX.md)
- [Change Documentation](changes/README.md)
- [Change note template](changes/_templates/CHANGE_NOTE.md)
- [Hardware Changes](changes/hardware/README.md)
- [RP23CNC Software Changes](changes/rp23cnc-software/README.md)
- [Windows Software Changes](changes/windows-software/README.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="credits"></a>
## Credits and bundled references

- [OFL Cinzel](../hmi/assets/OFL-Cinzel.txt) · TXT
- [TURNSTONE-FONT-NOTICE · TURNSTONE FONT NOTICE](../hmi/assets/TURNSTONE-FONT-NOTICE.txt) · TXT
- [Engraving credits](../motifs/nature-engravings/CREDITS.md)
- [Nature motif credits](../motifs/nature/CREDITS.md)
- [cmyk · CMYK tab attribution](../software/generator_tabs/cmyk_NOTICE.md)
- [flow field · Flow Field tab - third-party notice](../software/generator_tabs/flow_field_NOTICE.md)
- [NOTICE · Hershey simplex font data - notice](../software/generator_tabs/fonts/NOTICE.md)
- [harmonograph · Harmonograph tab - third-party notice](../software/generator_tabs/harmonograph_NOTICE.md)
- [layers · Layers tab - third-party notice](../software/generator_tabs/layers_NOTICE.md)
- [line draw · Line Draw tab - third-party notice](../software/generator_tabs/line_draw_NOTICE.md)
- [path prep · Path Prep tab - third-party notice](../software/generator_tabs/path_prep_NOTICE.md)
- [pixel art · Pixel Art tab - third-party notice](../software/generator_tabs/pixel_art_NOTICE.md)
- [plotterfun · Plotterfun tab - third-party notice](../software/generator_tabs/plotterfun_NOTICE.md)
- [postcard · Postcard tab - third-party notice](../software/generator_tabs/postcard_NOTICE.md)
- [reaction diffusion · Reaction-Diffusion tab - third-party notice](../software/generator_tabs/reaction_diffusion_NOTICE.md)
- [snowflake · Snowflake tab - third-party notice](../software/generator_tabs/snowflake_NOTICE.md)
- [squigglecam · SquiggleCam tab - third-party notice](../software/generator_tabs/squigglecam_NOTICE.md)
- [stipple tsp · Stipple / TSP tab - third-party notice](../software/generator_tabs/stipple_tsp_NOTICE.md)
- [substitution · Substitution tab - third-party notice](../software/generator_tabs/substitution_NOTICE.md)
- [three d · 3D Wireframe tab - third-party notice](../software/generator_tabs/three_d_NOTICE.md)
- [truchet · Truchet tab - third-party notice](../software/generator_tabs/truchet_NOTICE.md)
- [vector trace · Vector Trace tab - third-party notice](../software/generator_tabs/vector_trace_NOTICE.md)
- [voronoi · Voronoi tab - third-party notice](../software/generator_tabs/voronoi_NOTICE.md)
- [wobble · Wobble tab - third-party notice](../software/generator_tabs/wobble_NOTICE.md)
- [main](../software/plotterfun_vendor/main.htm) · HTM
- [proj4js.LICENSE](../software/plotting_maps/vendor/proj4js.LICENSE.md)
- [ioSender translations](../v2/forks/ioSender/Locale/ReadMe.md)
- [ioSender translation · de-DE](../v2/forks/ioSender/Locale/de-DE/translation.txt) · TXT
- [ioSender English translation](../v2/forks/ioSender/Locale/en-US/ReadMe.md)
- [ioSender translation · en-US](../v2/forks/ioSender/Locale/en-US/translation.txt) · TXT
- [ioSender translation · hu-HU](../v2/forks/ioSender/Locale/hu-HU/translation.txt) · TXT
- [ioSender translation · pt-BR](../v2/forks/ioSender/Locale/pt-BR/translation.txt) · TXT
- [ioSender translation · ru-RU](../v2/forks/ioSender/Locale/ru-RU/translation.txt) · TXT
- [ioSender translation · uk-UA](../v2/forks/ioSender/Locale/uk-UA/translation.txt) · TXT
- [ioSender translation · zh-CN](../v2/forks/ioSender/Locale/zh-CN/translation.txt) · TXT
- [ioSender translation · zh-TW](../v2/forks/ioSender/Locale/zh-TW/translation.txt) · TXT
- [ioSender XL license](<../v2/forks/ioSender/ioSender XL/ioSender XL/license.txt>) · TXT
- [ioSender license](../v2/forks/ioSender/ioSender/ioSender/license.txt) · TXT

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)
