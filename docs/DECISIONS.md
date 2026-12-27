<a id="top-of-page"></a>

# Design decisions

[Project index](https://github.com/kevin-chase-claypool/converter#project-index) · [Directory](GUIDE.md) · [Lab notes](BENCH.md) · [Design decisions](DECISIONS.md) · [Changes](changes/INDEX.md)

**Original Converter · main** · Find a topic or decision number. Check the status in each record before using it. Numbers belong to this branch.

[ADR 021–023](#group-21) · [ADR 001–020](#group-1)

<a id="group-21"></a>
## ADR 021–023

- [ADR-021: Offer optional post-print recalibration, then activate validated results immediately for future prints](decisions/ADR-021-optional-post-print-recalibration-workflow.md)
- [ADR-022: Keep planned, controller-reported and camera-observed trajectories separate](decisions/ADR-022-planned-controller-observed-trajectories.md)
- [ADR-023: Use planar covariance tensors and explicit vector frames; stage spline fitting behind real-data gates](decisions/ADR-023-covariance-aware-post-print-geometry.md)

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
- [ADR-019: Signed, PI4-hosted OTA for the ESP32-P4 Ethernet endpoint](decisions/ADR-019-esp32p4-signed-pi-ota.md)
- [ADR-020: Offline post-print calibration analysis uses the approved compensation mesh](decisions/ADR-020-offline-post-print-calibration-analysis.md)

[Back to top](#top-of-page) · [Project index](https://github.com/kevin-chase-claypool/converter#project-index)
