# ADR-019: Windows desktop V2 foundation

- Status: accepted for the compatibility foundation and production vertical slice; full migration pending
- Date: 2026-12-11

## Context

Converter V2 is intended to combine the existing host converter workflow with
a C#/WPF fork of ioSender. The current production host remains the Python 3.13,
PySide6, and OpenGL converter. Starting the migration without a verified native
desktop stack would mix an unproven framework foundation with converter and
sender behavior changes.

The host must render geometric paths at interactive rates, eventually carry
the existing converter's SVG and calibration capabilities, and accept
Raspberry Pi4 telemetry. The development machine is Windows x64 and has an AMD
Radeon GPU.

## Decision

Use the following stack for the isolated Converter V2 compatibility foundation:

- `.NET 10` LTS with SDK `10.0.405` and `net10.0-windows`.
- WPF for the desktop shell.
- OpenTK `4.9.4` plus `OpenTK.GLWpfControl` `4.3.6` for an embedded OpenGL
  viewport. This pair is constrained by the control's OpenTK
  `[4.9.4,5.0.0)` dependency.
- OpenGL 3.3 as the minimum requested API. CPU re-tessellation is not part of
  pan/zoom; the camera updates a projection matrix uniform.
- CommunityToolkit.Mvvm `8.4.2` for observables and commands.
- Svg `3.4.8` for SVG parsing and geometry access, not for the production WPF
  display path.
- MathNet.Numerics `5.0.0` for numerical and calibration work.
- Microsoft.AspNetCore.SignalR.Client `10.0.16`, aligned with the .NET 10 LTS
  release line rather than the newer .NET 11 package line.
- xUnit v3 `4.0.4` through Microsoft.Testing.Platform. `xunit` 2.9.3 is
  deprecated and is not a production choice.

Create the production C# solution only after this foundation is accepted. Keep
the Python converter, firmware, controller settings, calibration profiles, and
Raspberry Pi4 HMI unchanged during this compatibility phase.

The accepted production boundary is:

- `ConverterV2.Domain` for framework-independent typed geometry, transforms,
  bounds, colors, scene records, and settings contracts.
- `ConverterV2.Svg` for the `Svg` parsing/geometry adapter and explicit
  unsupported-construct diagnostics.
- `ConverterV2.Preview` for flattened GPU paths, OpenTK/GLWpfControl rendering,
  camera/projection state, and GPU resource lifecycle.
- `ConverterV2.Host` for WPF composition and operator view concerns.
- `ConverterV2.Telemetry` for the disconnected SignalR client boundary.
- `ConverterV2.IoSender.Abstractions` for placeholders only; it owns no sender
  behavior, streaming, or motion authority.
- `ConverterV2.Tests` for xUnit v3 through Microsoft.Testing.Platform.

[`ADR-020`](ADR-020-converter-v2-workflow-shell.md) adds the
Prepare/Preview/Device workflow, `ConverterV2.Workflow`,
`ConverterV2.Planning`, the Python planner bridge, and the review-only WebView2
Device boundary without changing the machine authority defined here.

The production solution lives under `v2/` and uses central package management,
per-project package lock files, and a central package-version source.
`System.Drawing.Common` is floored at `10.0.16` because `Svg 3.4.8` otherwise
selects a deprecated 5.0.3 transitive graph.

## Consequences

- The desktop and graphics stack have a runnable, tested .NET 10 foundation
  independent of the existing Python implementation.
- The production skeleton proves SVG parsing, typed geometry, one-time GPU
  upload, and projection-only pan/zoom without granting the desktop shell any
  G-code or machine-control authority.
- The GLWpfControl dependency is intentionally bounded below OpenTK 5. Review
  the pair together during future upgrades.
- A GPU context and shader compilation are not sufficient evidence by
  themselves. Accepted rendering verification must include runtime context,
  path submission, offscreen readback, and startup evidence.
- Svg's GDI+ rendering path and license obligations require explicit handling
  in production packaging.
- The test projects must use MTP mode under .NET 10; direct VSTest is not a
  supported path for the verified xUnit v3 package graph.
- The Visual Studio installer treats .NET 11 as a workload prerequisite.
  Maintaining this .NET 10-only machine removed the Visual Studio
  ManagedDesktop workload. The verified workflow is command-line first until a
  compatible IDE workload is selected without restoring .NET 11.

## Verification

The disposable lab at
`C:\Users\jacks\Documents\Claude\converter-v2-compat` restores, builds with zero
warnings and zero errors, and passes eight xUnit tests. Its WPF startup test
creates an AMD Radeon OpenGL context, compiles shaders, renders four paths and
1,805 vertices, reads back the expected offscreen pixel, and reports
`NoError`.

See
[`../research/2026-12-11-converter-v2-windows-dotnet-foundation.md`](../research/2026-12-11-converter-v2-windows-dotnet-foundation.md)
for the complete environment, package, licensing, and verification record.
