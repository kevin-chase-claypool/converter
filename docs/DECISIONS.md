<a id="top-of-page"></a>

# Design decisions

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Directory](GUIDE.md) · [Lab notes](BENCH.md) · [Design decisions](DECISIONS.md) · [Changes](changes/INDEX.md)

**Converter V2 · v2/csharp-desktop** · Find a topic or decision number. Check the status in each record before using it. Numbers belong to this branch.

[ADR 101–113](#group-101) · [ADR 081–100](#group-81) · [ADR 061–080](#group-61) · [ADR 041–060](#group-41) · [ADR 021–040](#group-21) · [ADR 001–020](#group-1)

<a id="group-101"></a>
## ADR 101–113

- [ADR-101: Present Convert preview as upright black ink on white paper](decisions/ADR-101-convert-preview-paper-presentation.md)
- [ADR-102: Make Prepare an interactive bed-placement surface](decisions/ADR-102-interactive-prepare-artwork-placement.md)
- [ADR-103: Restore a fast nominal in-memory Preview path](decisions/ADR-103-fast-nominal-native-preview.md)
- [ADR-104: Show V1-style projected print time in Motion Review](decisions/ADR-104-calibrated-projected-print-time.md)
- [ADR-105: Phone and laptop operator controls over the authenticated HMI](decisions/ADR-105-phone-and-laptop-operator-controls.md)
- [ADR-106: Reprint completed history as a fresh queued package](decisions/ADR-106-reprint-completed-history-as-fresh-queue-package.md)
- [ADR-107: Use a transient slice for direct Convert sending](decisions/ADR-107-transient-slice-for-direct-send.md)
- [ADR-108: Explicit HMI proxy for protected commissioning macros](decisions/ADR-108-hmi-protected-commissioning-macros.md)
- [ADR-109: Home & Register satisfies pre-start pen-clear without Park](decisions/ADR-109-home-register-satisfies-preflight-pen-clear.md)
- [ADR-110: Preserve registration evidence across verified completed channels](decisions/ADR-110-preserve-registration-evidence-across-verified-channels.md)
- [ADR-111: Sequential manual pen changes and Sender-owned boundary pause](decisions/ADR-111-manual-pen-change-and-boundary-pause.md)
- [ADR-112: One Device Operator Deck and a read-only embedded monitor](decisions/ADR-112-single-device-operator-deck.md)
- [ADR-113: Both commissioning macros appear in Device Service Actions](decisions/ADR-113-both-commissioning-macros-in-device-service-actions.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="group-81"></a>
## ADR 081–100

- [ADR-081: Clip scaled CMYK artwork inside the drawable area and keep screen pitch in paper space](decisions/ADR-081-clip-artwork-to-drawable-circle-and-keep-pitch-paper-space.md)
- [ADR-082: Calibrate CMYK sine coverage and average the preview before judging color](decisions/ADR-082-coverage-calibrated-sine-color-and-temporal-preview.md)
- [ADR-083: Preserve local detail in the color-calibrated CMYK sine screen](decisions/ADR-083-preserve-local-detail-in-color-calibrated-cmyk-sine.md)
- [ADR-084: Sample within sine bands and use 5 mm default pitch for facial detail](decisions/ADR-084-sample-within-sine-bands-to-preserve-facial-detail.md)
- [ADR-085: Use a 14-inch drawable envelope and calibrate dense-pitch CMYK sine density](decisions/ADR-085-14-inch-drawable-area-and-dense-pitch-cmyk-calibration.md)
- [ADR-086: Keep calibrated CMYK sine rows equidistant with a phase-locked shared carrier](decisions/ADR-086-equidistant-shared-carrier-for-calibrated-cmyk-sine.md)
- [ADR-087: Fix calibrated CMYK sine excursion so tone cannot pull rows](decisions/ADR-087-fix-calibrated-cmyk-sine-row-amplitude.md)
- [ADR-088: Restore tone-calibrated CMYK sine detail and accept 4 mm as the production pitch](decisions/ADR-088-restore-tone-calibrated-cmyk-sine-detail.md)
- [ADR-089: Make CMYK sine row positions strictly fixed per channel](decisions/ADR-089-strictly-fixed-cmyk-sine-row-lattices.md)
- [ADR-090: Gate fixed CMYK sine row segments by channel necessity](decisions/ADR-090-gate-fixed-sine-rows-by-channel-necessity.md)
- [ADR-091: Share a common fixed-angle origin and align wave rows with machine Y](decisions/ADR-091-common-fixed-angle-origin-and-machine-y-wave-rows.md)
- [ADR-092: Derive the CMYK white-paper mask from the final adjusted image](decisions/ADR-092-derive-cmyk-white-mask-after-image-controls.md)
- [ADR-093: Make the CMYK Wave white-paper threshold adjustable at 0.98](decisions/ADR-093-adjustable-cmyk-white-paper-threshold.md)
- [ADR-094: Use one fixed nominal-band Wave lattice for every CMYK channel](decisions/ADR-094-single-nominal-band-wave-lattice-for-all-cmyk-channels.md)
- [ADR-095: Always use cumulative fixed parked angles in the CMYK workspace](decisions/ADR-095-always-use-cumulative-cmyk-parked-angles.md)
- [ADR-096: Controller-session capabilities and job-scoped runtime controls](decisions/ADR-096-controller-session-capabilities-and-runtime-controls.md)
- [ADR-098: Row-lock fixed-angle Wave compensation without changing machine-axis roles](decisions/ADR-098-row-lock-fixed-angle-wave-compensation.md)
- [ADR-099: Make CMYK corner registration fiducials optional in Converter V2](decisions/ADR-099-optional-cmyk-registration-fiducials.md)
- [ADR-100: Correct row-lock projection and fixed-angle pen offsets](decisions/ADR-100-correct-row-lock-and-fixed-angle-pen-offsets.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="group-61"></a>
## ADR 061–080

- [ADR-061: Add native CMYK Wave screens](decisions/ADR-061-native-cmyk-wave-screens.md)
- [ADR-062: Generate native shared rotating-A CMYK sets](decisions/ADR-062-native-cmyk-shared-rotating-a-gcode.md)
- [ADR-063: Add a native CMYK desktop export stage](decisions/ADR-063-native-cmyk-desktop-export-stage.md)
- [ADR-064: Expose native CMYK screen tuning and a bounded four-ink preview](decisions/ADR-064-native-cmyk-screen-tuning-preview.md)
- [ADR-065: Expose native CMYK image preparation and separation controls](decisions/ADR-065-native-cmyk-image-separation-controls.md)
- [ADR-066: Expose native CMYK per-ink pen offsets](decisions/ADR-066-native-cmyk-per-ink-pen-offsets.md)
- [ADR-067: Persist CMYK workspace settings as versioned presets](decisions/ADR-067-versioned-cmyk-workspace-presets.md)
- [ADR-068: Keep workflow stages separate from preparation tools](decisions/ADR-068-workflow-stages-and-preparation-tools.md)
- [ADR-069: Show physical bed and draw-area boundaries in preview](decisions/ADR-069-preview-machine-boundaries.md)
- [ADR-070: Import measured CMYK pen-alignment displacements](decisions/ADR-070-import-measured-cmyk-pen-offsets.md)
- [ADR-071: Report CMYK export stages and cancel before publication commit](decisions/ADR-071-cmyk-export-progress-and-cancellation.md)
- [ADR-072: Set tool-specific pen defaults and production motion rates](decisions/ADR-072-tool-pen-defaults-and-production-motion-rates.md)
- [ADR-073: Make subtractive CMYK ink simulation the default preview](decisions/ADR-073-subtractive-cmyk-preview-and-optional-motion.md)
- [ADR-074: Import measured CMYK ink transmittance profiles](decisions/ADR-074-import-measured-cmyk-ink-transmittance-profiles.md)
- [ADR-075: Port luminance sharpening and k-only neutral cleanup natively](decisions/ADR-075-native-cmyk-sharpening-and-k-only-cleanup.md)
- [ADR-076: Apply embedded ICC profiles in native CMYK preparation](decisions/ADR-076-native-cmyk-icc-color-management.md)
- [ADR-077: Apply native CMYK artwork placement after screening](decisions/ADR-077-native-cmyk-artwork-placement.md)
- [ADR-078: Add coverage-matched CMYK sine screening](decisions/ADR-078-color-matched-cmyk-sine-screening.md)
- [ADR-079: Use continuous tone-modulated CMYK sine rows and remove workspace Stipple](decisions/ADR-079-continuous-tone-modulated-cmyk-sine-and-stipple-removal.md)
- [ADR-080: Put Preview and Cancel preview controls in the shared preview box](decisions/ADR-080-shared-preview-apply-and-cancel-controls.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="group-41"></a>
## ADR 041–060

- [ADR-041: Plan native rTheta and tangent motion as bounded host-side strategies](decisions/ADR-041-native-rtheta-tangent-motion.md)
- [ADR-042: Apply raw bed compensation after native theta selection](decisions/ADR-042-native-raw-bed-compensation.md)
- [ADR-043: Project native bed compensation onto the Wave row frame](decisions/ADR-043-native-row-locked-compensation.md)
- [ADR-044: Prepare one native compensation projection set for every ink angle](decisions/ADR-044-coordinated-cross-ink-compensation-set.md)
- [ADR-045: Isolate native DP and greedy resolver selection](decisions/ADR-045-native-dp-greedy-theta-resolvers.md)
- [ADR-046: Add bounded native uniform Wave rows](decisions/ADR-046-native-uniform-wave-fill.md)
- [ADR-047: Reuse the scanline clipper for multi-angle line fills](decisions/ADR-047-native-multi-angle-line-fill.md)
- [ADR-048: Add bounded native lattice fill families](decisions/ADR-048-native-lattice-fill.md)
- [ADR-049: Add bounded native concentric and gyroid fill](decisions/ADR-049-native-concentric-and-gyroid-fill.md)
- [ADR-050: Add deterministic synthetic terrain fill](decisions/ADR-050-native-synthetic-terrain-fill.md)
- [ADR-051: Add native rendered-tone sine-gradient fill](decisions/ADR-051-native-rendered-tone-sine-gradient.md)
- [ADR-052: Audit and publish CMYK sets natively before screening migration](decisions/ADR-052-native-cmyk-set-audit-publication.md)
- [ADR-053: Use composite-aware CMYK separation natively](decisions/ADR-053-native-cmyk-composite-separation.md)
- [ADR-054: Prepare CMYK raster images inside the native planner](decisions/ADR-054-native-cmyk-image-preparation.md)
- [ADR-055: Add native rectilinear CMYK screening](decisions/ADR-055-native-cmyk-rectilinear-screen.md)
- [ADR-056: Generate native fixed-angle CMYK program sets](decisions/ADR-056-native-cmyk-fixed-angle-gcode.md)
- [ADR-057: Share native CMYK row-run screening for lines and crosshatch](decisions/ADR-057-native-cmyk-lines-crosshatch-screens.md)
- [ADR-058: Add deterministic native CMYK halftone screening](decisions/ADR-058-native-cmyk-halftone-screen.md)
- [ADR-059: Add native CMYK gyroid and tonal-contour screens](decisions/ADR-059-native-cmyk-field-contour-screens.md)
- [ADR-060: Add native CMYK stipple and TSP screens](decisions/ADR-060-native-cmyk-stipple-tsp-screens.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="group-21"></a>
## ADR 021–040

- [ADR-021: Stage ioSender as a pinned source fork](decisions/ADR-021-iosender-fork-staging.md)
- [ADR-022: Stage the Pi sender as a headless service](decisions/ADR-022-pi-sender-service-staging.md)
- [ADR-023: Add a read-only grblHAL observation boundary](decisions/ADR-023-read-only-grblhal-probe.md)
- [ADR-024: Use a stationary west-side ESP32-P4 camera](decisions/ADR-024-stationary-west-camera.md)
- [ADR-025: Persist sender jobs atomically and never auto-resume](decisions/ADR-025-atomic-persistent-sender-jobs.md)
- [ADR-026: Require one owner lease and explicit safe-state preflight](decisions/ADR-026-single-owner-safety-gate.md)
- [ADR-027: Monitor the sender through an authenticated SSE and local HMI proxy](decisions/ADR-027-sender-monitor-sse-proxy.md)
- [ADR-028: Separate disk-only upload from motion-authoritative start](decisions/ADR-028-non-motion-upload-before-start-gate.md)
- [ADR-029: Use one isolated, non-default machine Ethernet profile](decisions/ADR-029-isolated-machine-ethernet-profile.md)
- [ADR-030: Deploy the HMI and settings service as atomic releases](decisions/ADR-030-atomic-hmi-ota.md)
- [ADR-031: Keep diagnostics read-only and token rotation outside the API](decisions/ADR-031-sender-diagnostics-and-token-rotation.md)
- [ADR-032: Separate touch and browser UIs behind tailnet-only Serve](decisions/ADR-032-dual-ui-tailnet-access.md)
- [ADR-033: Adopt Theta Turnstone as the production HMI visual theme](decisions/ADR-033-theta-turnstone-production-theme.md)
- [ADR-034: Isolate the ESP32 camera behind a loopback Pi adapter](decisions/ADR-034-loopback-camera-adapter.md)
- [ADR-035: Converter V2 migration scope and parity gate](decisions/ADR-035-converter-v2-migration-scope.md)
- [ADR-036: Typed planner settings profiles with a flat Python adapter](decisions/ADR-036-typed-planner-settings-profiles.md)
- [ADR-037: Route native Convert capabilities before the Python fallback](decisions/ADR-037-native-capability-routed-convert-slice.md)
- [ADR-038: Rebuild planned motion from saved G-code for playback](decisions/ADR-038-gcode-readback-planned-motion-playback.md)
- [ADR-039: Make native geometry post-processing an explicit bounded stage](decisions/ADR-039-native-geometry-postprocessing.md)
- [ADR-040: Start native fill with bounded even-odd hatch generation](decisions/ADR-040-native-linear-crosshatch-fill.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)

<a id="group-1"></a>
## ADR 001–020

- [ADR-001: Use grblHAL for motion control](decisions/ADR-001-motion-firmware.md)
- [ADR-002: Use a Pro Micro RP2350 toolhead controller](decisions/ADR-002-toolhead-placement.md)
- [ADR-003: Controller-owned magnetic registration over the existing interface](decisions/ADR-003-controller-owned-magnetic-registration.md)
- [ADR-004: Separate normal PEN_CLEAR from absolute LIFT_HOME](decisions/ADR-004-separate-pen-clear-from-lift-home.md)
- [ADR-005: Treat Pulse Response as Per-Tool During Preflight](decisions/ADR-005-per-tool-pulse-response-preflight.md)
- [ADR-006: Use a Pro Micro-only known-mass method for CS1238 calibration](decisions/ADR-006-pro-micro-known-mass-cs1238-calibration.md)
- [ADR-007: Use a bounded GP27 acknowledgement for commissioned pen transitions](decisions/ADR-007-bounded-gp27-pen-ready-wait.md)
- [ADR-008: Cut the top-level architecture along integration seams](decisions/ADR-008-top-level-system-decomposition.md)
- [ADR-009: Optional post-registration host bed compensation](decisions/ADR-009-post-registration-bed-compensation.md)
- [ADR-010: Publish multi-program G-code sets transactionally](decisions/ADR-010-transactional-multiprogram-export.md)
- [ADR-011: Expose adaptive CMYK as a staged workspace](decisions/ADR-011-cmyk-stage-workspace.md)
- [ADR-012: Model the bed, stock, and tape margin separately](decisions/ADR-012-bed-stock-and-tape-margin.md)
- [ADR-013: Gate CMYK release on pointwise G-code registration](decisions/ADR-013-gcode-registration-gate.md)
- [ADR-014: Render simulated CMYK pen strokes as triangle ribbons](decisions/ADR-014-cmyk-preview-triangle-ribbons.md)
- [ADR-015: Separate Wave fidelity tone density from broad depth and local contrast](decisions/ADR-015-cmyk-fidelity-wave-density.md)
- [ADR-016: Choose a common A strategy for separate layer files](decisions/ADR-016-shared-a-trajectory-layer-sets.md)
- [ADR-017: Typed program-plan boundary](decisions/ADR-017-typed-program-plan-boundary.md)
- [ADR-018: Optional intersection-aware stroke router](decisions/ADR-018-intersection-aware-stroke-router.md)
- [ADR-019: Windows desktop V2 foundation](decisions/ADR-019-windows-desktop-v2-foundation.md)
- [ADR-020: Converter V2 workflow shell and planner bridge](decisions/ADR-020-converter-v2-workflow-shell.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)
