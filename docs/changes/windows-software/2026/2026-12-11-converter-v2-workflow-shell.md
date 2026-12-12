---
id: WSW-20261211-006
date: 2026-12-11
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - windows
  - wpf
  - webview2
  - planner
  - workflow
tags:
  - converter-v2
  - workflow
  - orca-workflow
  - prepare-preview-device
  - python-bridge
  - planner
  - webview2
  - motion-authority
  - wpf
  - opengl
related:
  - ADR-019
  - ADR-020
  - CONVERTER_V2_WORKFLOW
  - 2026-12-11-converter-v2-production-skeleton
---

# Structure Converter V2 around a Prepare/Preview/Device workflow

## Summary

Restructured Converter V2 from a single preview window into a three-stage
workflow:

```text
Prepare -> Preview -> Device
```

Prepare and Preview share the GPU viewport. Prepare exposes the migration map
and planner controls; Preview reports plan results and validation state; Device
lazily embeds the HMI through WebView2.

Added a working `IPlannerBackend` bridge that invokes the existing Python 3.13
converter and saves its G-code without changing the Python implementation.
Upload and Start Print remain visibly disabled because no authenticated single
sender/motion supervisor exists.

## Reason

The first production slice proved SVG rendering but did not reflect the
operator's actual sequence or create a path for migrating the original
converter's generator and planner features. The new shell provides stable UI,
application, and planner seams while keeping Python authoritative.

The Pi HMI currently has no sender, upload route, or live motion backend.
Connecting its webview directly to hidden browser actions would bypass the
documented ownership and safety boundary. The desktop therefore separates
review from authority.

## Implementation

- Added `ConverterV2.Workflow` with stage, feature-migration, and
  Upload/Start Print gate concepts.
- Added `ConverterV2.Planning` with `IPlannerBackend`, planning request/result
  records, and process-isolated `PythonPlannerBridge`.
- The bridge launches the explicit Python 3.13 executable and unchanged
  `software/svg_to_gcode.pyw input.svg output.gcode` path with redirected
  output, timeout, cancellation, and output-file verification.
- Added OrcaSlicer-style Prepare, Preview, and Device navigation.
- Prepare combines artwork source, shared OpenGL viewport, migration map,
  planner bridge, and read-only current process defaults.
- Preview reports saved output, line count, size, elapsed time, re-plan action,
  and the motion-authority gate.
- Device adds a lazy WebView2 host with configurable URL, navigation status,
  no host objects, no web messages, no DevTools, and blocked pop-ups.
- Upload and Start Print disable themselves from `WorkflowGateEvaluator` until a
  planned job and authenticated motion supervisor both exist.
- Added `--device-url` startup configuration and runtime URL editing.
- Added a bounded migration sequence for the 20 original generator tabs and
  all planner settings/families.

## Verification

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
& $dotnet restore .\v2\ConverterV2.slnx --locked-mode
& $dotnet build .\v2\ConverterV2.slnx --no-restore -c Debug
& $dotnet test --solution .\v2\ConverterV2.slnx --no-build -c Debug
```

- Restore/build: passed; zero warnings and zero errors.
- Tests: `21` total, `21` passed, `0` failed, `0` skipped.
- Planner integration test: authoritative Python bridge generated G-code from
  `sample.svg` with `G21`, `G90`, `G94`, `G17`, `G54`, `M3`, and `M5`.
- Workflow tests: Upload/Start disable without motion authority and enable only
  when both a plan and authenticated supervisor are present.
- Runtime render self-test: exit `0`, 5 paths, 169 vertices, RGBA
  `31,199,235,255`, `NoError`.
- Runtime workflow inspection: Prepare and Preview share the responsive GPU
  viewport; Device lazily loaded the real local HMI in WebView2.
- Device inspection: Upload and Start Print were visibly disabled with the
  single-authority reason.

Evidence:

- [`Prepare workflow`](../../../research/assets/2026-12-11-converter-v2-workflow-prepare.png)
- [`Device webview`](../../../research/assets/2026-12-11-converter-v2-workflow-device.png)
- [`workflow architecture`](../../../architecture/CONVERTER_V2_WORKFLOW.md)

## Struggles and rejected approaches

- Directly triggering HMI Upload/Start controls through injected JavaScript or
  undocumented webview calls was rejected. The HMI has no motion backend, and
  bypassing its disabled controls would create an unsafe false authority.
- A native C# copy of the planner was not started. The existing Python planner
  is bridged behind `IPlannerBackend` so future ports can be compared without
  changing the current authoritative output.
- The initial workflow test set referenced filesystem APIs without explicit
  `System.IO` imports and used an `IsInitialized` property name that hid a WPF
  member. Both compile failures were corrected before verification.
- Ontoly remained unavailable; the architecture used the documented
  cross-subsystem authorities and scoped source inspection.

## Risks and follow-up

- The Device page can render any configured HTTP/HTTPS HMI, but no authenticated
  desktop-to-supervisor API, upload protocol, or motion action exists.
- The planner bridge uses fixed Python defaults. Editable C# settings, profiles,
  generator controls, fill behavior, native planner parity, and complete output
  digests remain future work.
- Preview still displays source geometry, not generated planned-motion playback.
- The WebView2 URL may require a Pi proxy/Tailscale Serve endpoint because the
  documented HMI server is loopback-only on the Pi.
- Third-party notices must add WebView2/Edge runtime terms before distribution.

## Files

- `v2/src/ConverterV2.Workflow/**`: stage, migration, and action-gate model.
- `v2/src/ConverterV2.Planning/**`: planner boundary and Python bridge.
- `v2/src/ConverterV2.Host/**`: workflow shell, WebView2 Device stage, planner
  command, and startup URL.
- `v2/tests/ConverterV2.Tests/**`: planner integration, workflow gate, and
  updated solution coverage.
- `v2/Directory.Packages.props`, project files, and package locks:
  `Microsoft.Web.WebView2 1.0.4370.26` plus new project boundaries.
- `v2/README.md`: workflow, planner bridge, Device URL, verification, and scope.
- `software/README.md`: current V2 host workflow and migration boundary.
- `docs/architecture/CONVERTER_V2_WORKFLOW.md`: full stage/planner/motion
  architecture.
- `docs/decisions/ADR-020-converter-v2-workflow-shell.md`: lasting workflow,
  planner bridge, WebView2, and gating decision.
- `docs/integration/INTERFACES.md`: review-only desktop webview boundary.
- `docs/README.md`, `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: navigation and status updates.
- `hmi/README.md`: desktop review-only webview note.
- `docs/research/assets/2026-12-11-converter-v2-workflow-prepare.png` and
  `docs/research/assets/2026-12-11-converter-v2-workflow-device.png`: runtime
  visual evidence.
