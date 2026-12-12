---
id: WSW-20261211-004
date: 2026-12-11
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - windows
  - dotnet
  - wpf
  - opengl
  - nuget
tags:
  - dotnet-10
  - wpf
  - opengl
  - opentk
  - nuget
  - licensing
  - package-compatibility
  - proof-of-concept
  - development-environment
related:
  - ADR-019
  - 2026-12-11-converter-v2-windows-dotnet-foundation
---

# Establish the Windows/.NET Converter V2 foundation

## Summary

Verified a .NET 10 x64 WPF/OpenGL development foundation for Converter V2 in a
disposable solution outside the production repository. The proof of concept
renders geometric paths on the installed AMD GPU and supports pan and zoom.
The expected NuGet stack restores, builds, and tests together with two package
corrections: deprecated `xunit` v2 is replaced by `xunit.v3`, and .NET 10 tests
run through Microsoft.Testing.Platform.

The existing Python/PySide6 converter remains the current production host and
was not modified.

## Reason

Converter V2 is intended to combine the Python converter workflow with a
C#/WPF ioSender fork. Before starting that migration, the host needed a
verified .NET SDK, WPF workload, OpenGL context, current package versions,
license review, and a runtime rendering check that did not assume compilation
implied working GPU output.

## Implementation

- Created branch worktree `C:\Users\jacks\.codex\worktrees\v2\converter` for
  `v2/csharp-desktop`; the dirty `main` checkout was left untouched.
- Installed .NET SDK `10.0.405` side-by-side under the user profile and pinned
  it in the lab's `global.json`.
- Created the disposable lab at
  `C:\Users\jacks\Documents\Claude\converter-v2-compat`.
- Added a WPF `net10.0-windows` app and xUnit v3 `net10.0-windows` tests, with
  central package versions and package lock files.
- Implemented embedded OpenGL rendering with `GLWpfControl`, OpenTK shaders,
  VBO/VAO path geometry, drag pan, cursor-centred wheel zoom, and a render
  readback mode.
- Added package probes for SVG parsing, MathNet QR solving,
  CommunityToolkit.Mvvm source-generated commands, and SignalR client
  construction.
- Recorded the full package, compatibility, licensing, and environment audit
  in the linked research report.

## Verification

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
$lab = "C:\Users\jacks\Documents\Claude\converter-v2-compat"
& $dotnet restore "$lab\ConverterV2.Compatibility.slnx" --locked-mode
& $dotnet build "$lab\ConverterV2.Compatibility.slnx" --no-restore -c Debug
& $dotnet test --solution "$lab\ConverterV2.Compatibility.slnx" --no-build -c Debug
& $dotnet "$lab\src\ConverterV2.Compatibility.Wpf\bin\Debug\net10.0-windows\ConverterV2.Compatibility.Wpf.dll" `
  --render-test "$lab\artifacts\render-evidence.json"
```

- Restore: passed.
- Build: zero warnings, zero errors.
- Tests: 8 passed, 0 failed, 0 skipped.
- OpenGL: AMD Radeon(TM) 880M Graphics, OpenGL 4.6 compatibility profile,
  GLSL 4.60, 4 paths, 1,805 vertices, complete framebuffer.
- Pixel readback: RGBA `31, 199, 235, 255`; GL error `NoError`.
- Direct framework-dependent `.exe` startup through the system x64 .NET 10
  Desktop Runtime: responsive main window.
- NuGet vulnerability scan: no vulnerable selected packages.
- NuGet deprecation scan: no deprecated selected packages after replacing
  xUnit v2.

The raw render evidence and WPF screenshot are stored under
[`docs/research/assets/`](../../../research/assets/).

## Struggles and rejected approaches

- `xunit` `2.9.3` restored and ran, but NuGet marked it deprecated in favor of
  `xunit.v3`.
- The first xUnit v3 test command failed because .NET 10 no longer supports
  direct VSTest mode for the current MTP package. Enabling MTP in `global.json`
  fixed the supported path.
- The first render test started the visible control before subscribing to its
  render event, so no frame was emitted. An explicit invalidation loop now
  drives eight frames.
- The first package-version tests confused release versions with .NET assembly
  versions; the tests were corrected while lock files remain the exact-version
  authority.
- Direct MSI removal of Visual Studio-managed .NET 11 components did not yield
  a durable uninstall. The Visual Studio Installer was the supported authority
  and completed the removal.

## Risks and follow-up

- The proof of concept verifies one AMD GPU/driver combination. Other target
  GPUs need their own context/readback check.
- The SVG probe verifies parsing only; full converter geometry parity remains
  future migration work.
- The SignalR probe builds a client but does not start live Pi telemetry.
- `Svg` is MS-PL and the native GLFW redistribution carries its own permissive
  notice. Production packaging must retain both.
- Removing .NET 11 removed the Visual Studio ManagedDesktop workload because
  Visual Studio 18.13 treats SDK 11 as its workload prerequisite. Command-line
  .NET 10 build/test remains independent of that workload decision.
- Do not start the full ioSender migration until the production solution
  boundary and existing G-code/toolhead contracts have an implementation plan.

## Files

- `docs/research/2026-12-11-converter-v2-windows-dotnet-foundation.md`: full
  environment, dependency, compatibility, license, and verification record.
- `docs/research/assets/2026-12-11-converter-v2-wpf-opengl.png`: interactive
  WPF/OpenGL rendering evidence.
- `docs/research/assets/2026-12-11-converter-v2-render-evidence.json`: raw GPU
  context and pixel-readback evidence.
- `docs/decisions/ADR-019-windows-desktop-v2-foundation.md`: lasting stack
  decision and constraints.
- `software/README.md`: current host state and V2 foundation pointer.
- `docs/README.md`: documentation routing for the new V2 foundation.
- `docs/project/ROADMAP.md`: completed foundation and migration follow-ups.
- `docs/project/ENGINEERING_LOG.md`: session chronology and verification.
