# ADR-020: Converter V2 workflow shell and planner bridge

- Status: accepted
- Date: 2026-12-11
- Refined by: ADR-028

## Context

Converter V2 must combine the original Python converter workflow, a future
native planner, operator status, and the Raspberry Pi HMI without creating a
second motion authority. The first desktop vertical slice exposed only a single
preview window and did not organize the work around the operator's sequence.

OrcaSlicer's useful property is not its visual style. It is the stage-based
workflow: prepare an object and process, inspect the resulting plan, then manage
the device. Converter V2 needs the same separation while preserving the
plotter-specific contracts:

- Python remains the authoritative converter until native parity is proven.
- G-code `X`/`Y` are millimetres and `A` is motor-shaft degrees.
- `M3` engages, `M5` clears, and P100 owns physical registration.
- The browser, desktop, HMI, and camera must not create competing controller
  connections or job lifecycles.

## Decision

Use three top-level workflow stages:

1. **Prepare** - artwork, generators, process settings, machine contract, and
   planning.
2. **Preview** - plan result, validation, and future motion playback.
3. **Device** - a lazy, configurable WebView2 view of the HMI plus gated device
   actions.

The Prepare and Preview stages share one OpenGL viewport. Switching stages must
not rebuild GPU geometry. Device mode replaces the viewport with the webview.

Add two production boundaries:

- `ConverterV2.Workflow` owns stage and feature-migration concepts plus the
  operator-action gate. It has no machine implementation.
- `ConverterV2.Planning` owns `IPlannerBackend`, planning request/result
  records, and the process-isolated `PythonPlannerBridge`.

The first planner bridge invokes the existing
`software/svg_to_gcode.pyw input.svg output.gcode` path using the explicit
Python 3.13 executable. It does not copy planner logic or alter output. Native
geometry, fill, kinematics, compensation, registration, and validation replace
the bridge only behind parity evidence.

The Device stage uses `Microsoft.Web.WebView2` and initializes only when opened.
The URL is editable and defaults to the documented loopback HMI demo address.
WebView2 has host objects and web messages disabled. It can display and navigate
to an operator-served HMI, but it receives no direct controller or file-upload
authority from the desktop.

The motion boundary is:

- Disk-only Upload requires a planned job, one authenticated sender, and a
  matching job/profile identity.
- Start Print additionally requires authoritative hardware control and fresh
  safe-state evidence.
- The supervisor exposes the stable action, acknowledgement, stale-state
  rejection, revision, and safe-state contracts that enforce both layers.

## Consequences

- The operator gets a recognizable Prepare -> Preview -> Device workflow before
  the full native converter or ioSender migration is complete.
- The existing Python converter remains usable as the planner while V2 grows a
  native settings and feature surface.
- A server outage or responsive webview cannot enable upload or print actions.
- Uploading an immutable planned job does not grant motion authority; Start
  remains fail-closed.
- The desktop cannot implement direct upload by injecting JavaScript or calling
  undocumented HMI routes. The future supervisor API is the required seam.
- Preview currently validates source geometry and displays plan metadata. Native
  G-code playback, fill/generator migration, and post-print inspection remain
  separate milestones.
- [`ADR-021`](ADR-021-iosender-fork-staging.md) stages ioSender `2.0.48` as
  source evidence for the future sender/supervisor migration; it does not
  enable Device actions.
- [`ADR-028`](ADR-028-non-motion-upload-before-start-gate.md) separates
  disk-only upload from the motion-authoritative Start gate.

## Verification

- The solution builds with zero warnings and errors.
- The workflow and planner suite passes xUnit v3 through
  Microsoft.Testing.Platform.
- `PythonPlannerBridgeTests` runs the authoritative Python planner on a fixture
  and verifies the generated modal setup plus `M3`/`M5` commands.
- Workflow tests prove upload requires an authenticated sender and matching
  profile while Start additionally requires hardware authority and fresh safe
  state.
- Runtime inspection verifies all three stages, shared GPU preview, lazy
  WebView2 HMI load, and visibly disabled device actions.

Evidence:

- `WSW-20261211-006`
- `../research/assets/2026-12-11-converter-v2-workflow-prepare.png`
- `../research/assets/2026-12-11-converter-v2-workflow-device.png`
