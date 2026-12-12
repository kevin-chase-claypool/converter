---
id: WSW-20261211-005
date: 2026-12-11
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - windows
  - wpf
  - dotnet
  - svg
  - opengl
  - nuget
tags:
  - converter-v2
  - production-boundary
  - wpf
  - opengl
  - opentk
  - glwpfcontrol
  - svg
  - geometry
  - pan-zoom
  - xunit-v3
  - microsoft-testing-platform
  - package-lock
related:
  - ADR-019
  - 2026-12-11-converter-v2-windows-dotnet-foundation
---

# Add the minimal production Converter V2 SVG/GPU slice

## Summary

Added the first production C#/WPF Converter V2 solution under `v2/` with
separate Domain, Svg, Preview, Host, Telemetry, IoSender.Abstractions, and Tests
projects. The running application loads SVG artwork into typed geometry,
flattens it once into GPU buffers, renders it through GLWpfControl/OpenTK, and
supports drag pan and cursor-centred wheel zoom through projection updates.

The Python converter remains the authoritative production converter. No
G-code, controller connection, job streaming, calibration, firmware, machine
motion, Python behavior, or existing interface contract changed.

## Reason

The compatibility lab proved that the .NET 10/WPF/OpenGL stack could run, but
there was no production project boundary or vertical slice inside the
repository. The next milestone needed to prove SVG parsing through an embedded
GPU preview without coupling the domain model to WPF, OpenTK, or the SVG
library, and without implying that the full ioSender or converter migration had
begun.

## Implementation

- Added `v2/ConverterV2.slnx`, SDK/test pins, central package management, and
  package locks.
- Added `ConverterV2.Domain` with typed line, cubic, quadratic, and arc
  segments, affine transforms, geometry bounds, RGB colors, and SVG scene
  records. The domain has no WPF, OpenTK, or SVG-library reference.
- Added `ConverterV2.Svg` with parsing for path commands, lines, polylines,
  polygons, rectangles/rounded rectangles, circles, ellipses, transforms, and
  same-document `<use>` references. Unsupported text/image/compositing/reference
  cases become diagnostics rather than silent approximations.
- Added `ConverterV2.Preview` with deterministic flattening, one-time VBO/VAO
  upload, OpenGL 3.3 shader pipeline, orthographic camera, projection-only
  pan/zoom, and offscreen readback.
- Added a thin `ConverterV2.Host` WPF shell with fixture/SVG loading, viewport
  input, GPU status, diagnostics, and a `--render-test` process mode that writes
  JSON and exits nonzero on failure.
- Added disconnected SignalR and ioSender placeholder boundaries with no
  connection start, sender implementation, streaming, or motion authority.
- Added three representative fixtures and a checked Python baseline plus a
  reproducible baseline-export script.
- Floored `System.Drawing.Common` at `10.0.16` because `Svg 3.4.8` otherwise
  selected a deprecated 5.0.3 transitive graph.
- Preserved authored domain colors while promoting near-black line art only on
  the dark preview surface so black SVG strokes remain visible without changing
  source geometry or colors.

## Verification

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
& $dotnet restore .\v2\ConverterV2.slnx --locked-mode
& $dotnet build .\v2\ConverterV2.slnx --no-restore -c Debug
& $dotnet test --solution .\v2\ConverterV2.slnx --no-build -c Debug
& $dotnet list .\v2\ConverterV2.slnx package --vulnerable --include-transitive
& $dotnet list .\v2\ConverterV2.slnx package --deprecated --include-transitive
```

- Locked restore: passed.
- Debug build: zero warnings, zero errors.
- xUnit v3/MTP: `16` total, `16` passed, `0` failed, `0` skipped.
- Python/C# fixtures: path counts `3/5/20`; all bounds match within the
  documented `0.05` tolerance.
- Runtime self-test process exit: `0`.
- GPU: AMD Radeon(TM) 880M Graphics.
- OpenGL: `4.6.0 Compatibility Profile Context 26.7.1.260716`.
- GLSL: `4.60`.
- Scene: `5` paths, `169` vertices, complete `844 x 703` framebuffer.
- Offscreen readback: RGBA `31,199,235,255`; OpenGL error `NoError`.
- Interactive WPF: drag pan moved the camera center from `40.0,25.0` to
  `31.2,20.6`; cursor wheel zoom changed `913%` to `1145%`; reset restored
  `40.0,25.0` / `913%`; the window remained responsive.
- NuGet vulnerability scan: no vulnerable selected or transitive packages.
- NuGet deprecation scan: no deprecated selected or transitive packages.

Evidence:

- [`render JSON`](../../../research/assets/2026-12-11-converter-v2-production-render-evidence.json)
- [`pan/zoom screenshot`](../../../research/assets/2026-12-11-converter-v2-production-pan-zoom.png)
- [`fixture baseline`](../../../../v2/tests/ConverterV2.Tests/Fixtures/python-svg-baseline.json)

## Struggles and rejected approaches

- The cached Ontoly graph and local CLI were absent in this worktree. Per the
  repository policy they were not installed or rebuilt; the design used the
  authoritative docs and scoped source inspection instead.
- The first SVG adapter treated the library's default `clip: auto` value as an
  unsupported clip path and skipped every fixture shape. The adapter now treats
  `auto`/`none` as ordinary and reports only real clip/mask/filter usage.
- The first live preview rendered authored black strokes against a dark
  surface, making the geometry nearly invisible. The preview adapter now maps
  near-black display colors to a light preview color while preserving the
  domain color.
- The initial dependency scan found deprecated transitive packages inside the
  Svg package graph. A direct `System.Drawing.Common 10.0.16` floor removed the
  old chain without changing the requested Svg version.
- The initial geometry tests confused curve extrema and sweep direction, and a
  vertex-count threshold was set above the small representative scene. Tests
  and the runtime floor were corrected to the actual, documented slice rather
  than increasing flattening density without evidence.

## Risks and follow-up

- Geometry parity covers three fixtures and only path count/bounds, not every
  SVG construct, fill/hatch behavior, fit/clip behavior, or Python preview
  coordinate.
- Clipping, masks, filters, text, images, foreign objects, external `<use>`,
  cyclic `<use>`, and non-color paint servers remain explicit preview
  diagnostics rather than ported behavior.
- The render path is verified on one AMD GPU/driver. Other target GPUs still
  require their own context/readback run.
- No live Raspberry Pi4 SignalR endpoint or mock hub integration test exists.
- Third-party packaging notices for OpenTK/GLFW, MS-PL Svg, CommunityToolkit,
  SignalR, and test packages remain required before distribution.
- The full ioSender migration remains blocked on the existing connection,
  status, streaming, stop, fault, and recovery contract work. This milestone
  grants no sender or motion authority.

## Files

- `.gitignore`: excludes .NET build/test and local V2 artifact output.
- `v2/ConverterV2.slnx`, `global.json`, `Directory.Build.props`,
  `Directory.Packages.props`: production solution, SDK/MTP, build policy, and
  central dependency versions.
- `v2/src/ConverterV2.Domain/**`: typed geometry, transforms, bounds, colors,
  scene, and flattening.
- `v2/src/ConverterV2.Svg/**`: SVG parsing adapter and unsupported-construct
  diagnostics.
- `v2/src/ConverterV2.Preview/**`: camera, GPU scene, renderer, shaders, and
  readback.
- `v2/src/ConverterV2.Host/**`: WPF shell, composition, input, SVG loading, and
  process render self-test.
- `v2/src/ConverterV2.Telemetry/**`: disconnected SignalR boundary.
- `v2/src/ConverterV2.IoSender.Abstractions/**`: non-operational placeholders.
- `v2/tests/ConverterV2.Tests/**`: fixture baseline, 16 production tests, and
  package-lock data.
- `v2/tools/export_python_svg_baseline.py`: reproducible Python geometry
  comparison.
- `v2/README.md`: production boundary, commands, scope, support, and evidence.
- `software/README.md`: current host state and V2 entry point.
- `docs/research/2026-12-11-converter-v2-windows-dotnet-foundation.md`:
  production follow-up and runtime evidence.
- `docs/research/assets/2026-12-11-converter-v2-production-render-evidence.json`:
  raw GPU context/readback record.
- `docs/research/assets/2026-12-11-converter-v2-production-pan-zoom.png`:
  interactive pan/zoom screenshot.
- `docs/decisions/ADR-019-windows-desktop-v2-foundation.md`: accepted project
  boundary and dependency floor.
- `docs/README.md`: routes readers to the production V2 guide.
- `docs/project/ROADMAP.md`: completed boundary/vertical-slice status and
  remaining renderer parity work.
- `docs/project/ENGINEERING_LOG.md`: chronological milestone and failure record.
