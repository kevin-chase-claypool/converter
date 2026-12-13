# Converter V2 Workflow Architecture

## Purpose

Converter V2 organizes host work around the sequence an operator actually
performs, while keeping planning, device review, and motion authority separate.
The workflow is intentionally similar to OrcaSlicer at the stage level:

```text
Prepare -> Preview -> Device
```

The visual similarity does not redefine machine ownership. The existing Python
converter, grblHAL, P100, toolhead, ioSender, and future single motion supervisor
retain their documented responsibilities.

## Stage contracts

### Prepare

Prepare answers: what artwork is being plotted, which generator supplied it,
which process settings apply, and what plan will be produced?

Current implementation:

- Loads SVG into the typed domain model.
- Shows the shared OpenGL geometry viewport.
- Lists the bounded migration map from the original converter.
- Displays read-only representative planner defaults.
- Runs the authoritative Python planner through `IPlannerBackend`.
- Produces a saved `.gcode` file without sending it anywhere.

Future implementation:

- Native/bridged generator tabs from the original 20-tool Python surface.
- Editable geometry, fill, layer, pen, machine, and theta settings profiles.
- Side-by-side Python/native parity results during the planner port.
- Artwork placement handles, page/fit controls, and material/pen profiles.

### Preview

Preview answers: is the planned job valid and what will the machine execute?

Current implementation:

- Shows plan status, line count, output size, elapsed time, and output path.
- Reuses the same source-geometry viewport without re-uploading it.
- Shows the motion-authority gate and remaining migration boundary.

Future implementation:

- Planned X/Y/A path playback and travel/pen-state layers.
- Planner warnings for reach, bed-step, A-rate, path tolerance, toolhead
  handshake, compensation, and registration identities.
- Layer/fill/generator inspection and saved G-code readback.
- Expected time, pen cycles, and parsed command summary.

### Device

Device answers: what does the operator console show, and which device actions
are currently permitted?

Current implementation:

- Lazily initializes WebView2 only when the stage opens.
- Loads a configurable HTTP/HTTPS HMI URL.
- Disables host objects, web messages, DevTools, and pop-up creation.
- Shows the real HMI in review-only mode.
- Disables Upload and Start Print whenever plans or motion authority are absent.

Future implementation:

- Connect the Device page only to an authenticated Pi-local sender/motion
  supervisor API.
- Upload an immutable planned-job artifact with hash/profile identity.
- Enable Start Print only after an acknowledged preflight that includes current
  Idle, homing/registration, pen-clear state, selected profile, and job revision.
- Surface Pause, Resume, Stop, cancellation, recovery, and completed-park state
  through the same supervisor.

## Project boundary

| Project | Workflow responsibility |
|---|---|
| Domain | Immutable geometry and scene records |
| Svg | Source-artwork adapter |
| Workflow | Stage concepts, feature migration map, action-gate evaluation |
| Planning | Planner contract and Python process bridge |
| Preview | GPU scene, camera, render, and readback |
| Host | WPF composition, file dialogs, stage views, WebView2, planner command |
| Camera.Abstractions | Separate ESP32-P4 status, full-resolution still, and live-preview contract; no motion authority |
| IoSender.Abstractions | Future status/session/job contracts, no implementation |
| Telemetry | Pi SignalR client boundary, no motion authority |
| Tests | Geometry, planner bridge, workflow gate, package, and render checks |

## Planner migration sequence

### Phase A - bridge the authoritative planner

- Keep `software/` unchanged.
- Invoke the existing `svg_to_gcode.pyw` entry point through a process boundary.
- Verify modal setup, `M3`/`M5`, units, and output-file creation.
- Treat Python output as the golden result.

### Phase B - migrate settings and feature adapters

- Define typed C# planner settings with one source of supported values.
- Add profiles for source artwork, fill, pen, motion, theta, compensation, and
  registration.
- Route settings through the Python bridge first and compare equivalent output.
- Inventory the 20 generator tabs by dependency and parity difficulty.

### Phase C - port geometry and planning incrementally

- Port pure geometry and transforms before motion planning.
- Compare path count, vertices, bounds, ordering, and final G-code digests with
  explicit tolerances.
- Port fill and generator families behind the same `IPlannerBackend` contract.
- Keep the Python backend selectable until the complete corpus passes.

### Phase D - native planner default

- Require all preserved contracts and generated-file digests to pass.
- Retain a Python comparison backend for regression diagnosis.
- Remove the bridge from the default workflow only through a separate accepted
  decision.

## Motion-authority gate

The workflow gate is intentionally stricter than UI connectivity:

```text
plan ready
    AND
authenticated single sender/motion supervisor
    AND
fresh safe-state acknowledgements
    AND
job/profile identity match
    =>
Upload / Start Print available
```

The current implementation has no supervisor adapter, so both actions remain
disabled even when a planned job exists. A loaded web page is not evidence of
authority.

## Verification

- `PythonPlannerBridgeTests` executes the real Python converter on
  `sample.svg`.
- Workflow tests verify the plan and motion-authority gate combinations.
- Runtime render evidence continues to require an actual WPF/OpenGL context and
  offscreen readback.
- Visual evidence covers the Prepare and Device stages.

## Related authorities

- [ADR-019](../decisions/ADR-019-windows-desktop-v2-foundation.md)
- [ADR-020](../decisions/ADR-020-converter-v2-workflow-shell.md)
- [ADR-021](../decisions/ADR-021-iosender-fork-staging.md)
- [ADR-022](../decisions/ADR-022-pi-sender-service-staging.md)
- [ADR-023](../decisions/ADR-023-read-only-grblhal-probe.md)
- [ADR-024](../decisions/ADR-024-stationary-west-camera.md)
- [ADR-025](../decisions/ADR-025-atomic-persistent-sender-jobs.md)
- [ADR-026](../decisions/ADR-026-single-owner-safety-gate.md)
- [Integration interfaces](../integration/INTERFACES.md)
- [Sender supervisor API](../integration/SENDER_SUPERVISOR_API.md)
- [HMI current-state guide](../../hmi/README.md)
- [ioSender fork staging](../../v2/forks/ioSender/FORK.md)
- [Converter V2 guide](../../v2/README.md)
