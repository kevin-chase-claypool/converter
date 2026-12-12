# Converter V2 Windows/.NET Foundational Audit

**Audit date:** 2026-12-11

**Repository branch:** `v2/csharp-desktop`

**Scope:** .NET 10/WPF/OpenGL development foundation, NuGet compatibility,
licensing, and an isolated compatibility proof of concept. This audit does not
migrate the production Python converter or implement the full ioSender fork.

## Conclusion

The .NET 10 x64 WPF/OpenGL foundation is viable on this machine. The selected
dependencies restore and compile together, eight automated tests pass, and an
actual OpenGL render produced a valid offscreen pixel on the AMD Radeon 880M.
The proof of concept displays geometric paths in an embedded WPF viewport and
supports cursor-centred pan and zoom through shader uniforms.

The package set needs two corrections from the original proposed list:

1. Use `xunit.v3` instead of `xunit`. NuGet marks `xunit` 2.9.3 as deprecated
   and identifies it as the legacy v2 line.
2. Use xUnit v3 through Microsoft.Testing.Platform on the .NET 10 SDK. Direct
   VSTest mode is not supported for the current xUnit v3/MTP package graph on
   .NET 10.

No production C# solution exists in the repository branch, so the lab was
created outside the repository at:

```text
C:\Users\jacks\Documents\Claude\converter-v2-compat
```

The disposable source snapshot, without `bin/` or `obj/`, is:

```text
C:\Users\jacks\Documents\Claude\converter-v2-compat-2026-12-11.zip
SHA-256 EF4A4F7F53F81F6FBDD6A1A88EFC64032EE4DA81CC03117C577C59334046A60E
```

## Environment verification

| Item | Verified state |
|---|---|
| OS | Windows `10.0.26300`, x64 |
| GPU | AMD Radeon(TM) 880M Graphics |
| GPU driver | `32.0.31035.1003` |
| .NET 10 SDK | `10.0.405`, side-by-side user installation |
| .NET support phase | Active LTS; published end-of-support date `2028-11-14` |
| .NET 10 runtimes | User-local SDK runtimes `10.0.16`; system-wide `Microsoft.NETCore.App` and `Microsoft.WindowsDesktop.App` `10.0.16` |
| .NET 10 targeting packs | `Microsoft.NETCore.App.Ref`, `Microsoft.WindowsDesktop.App.Ref`, and `Microsoft.AspNetCore.App.Ref` all `10.0.16` in the user-local SDK |
| .NET 11 | Removed; no system-wide SDK or shared framework remains |
| Visual Studio | Visual Studio Community 2026 `18.13.0` |
| Visual Studio Build Tools | `18.13.0`; Roslyn compiler present, ManagedDesktopBuildTools absent |
| Visual Studio workload | ManagedDesktop removed as a dependency of the .NET 11 removal; CoreEditor remains |
| Git | `2.52.0.windows.1` |
| Git LFS | `3.7.1` |
| NuGet | Available through `dotnet nuget`; `nuget.org` source enabled; `nuget.exe` is not on `PATH` |
| `dotnet workload list` | No workloads installed |

The user-local SDK path is:

```text
C:\Users\jacks\AppData\Local\Microsoft\dotnet\dotnet.exe
```

That directory was prepended to the user `PATH`, so newly opened terminals
select .NET 10 before the system .NET installation. The lab also pins
`10.0.405` in `global.json` with `latestPatch` roll-forward.

### .NET 11 removal

The machine originally had SDK `11.0.101` and the three .NET 11 shared
frameworks installed from Visual Studio. Microsoft's supported
`dotnet-core-uninstall` tool reported that Visual Studio-managed SDKs cannot be
removed by that tool. The Visual Studio Installer is therefore the supported
removal authority.

The supported Visual Studio removal succeeded. Final inventory:

- System-wide `dotnet --list-sdks`: empty.
- System-wide .NET 8 and .NET 10 runtimes remain; no .NET 11 runtime remains.
- The x64 .NET 10 Desktop Runtime `10.0.16` was installed separately so WPF
  executables can launch without a system SDK.
- Visual Studio Community's ManagedDesktop and .NET SDK components were removed.
- Visual Studio CoreEditor and the separate Build Tools installation remain.
- The .NET 10 SDK stays side-by-side under the user profile.

This creates one explicit IDE limitation: Visual Studio 18.13 treats .NET 11 as
a prerequisite for the ManagedDesktop workload. Reinstalling that workload would
also reinstall SDK 11. Command-line/build-server development remains fully
verified with the user-local .NET 10 SDK.

## Package audit

Versions were read from the NuGet v3 package feeds on 2026-12-11. The lab uses
central package management, package lock files, and explicit target-aligned
versions where a newer package belongs to the .NET 11 release line.
Every selected version is a listed stable release, not a prerelease.

| Requested identifier | Verified version | TFM evidence | License | Direct dependencies | Result |
|---|---:|---|---|---|---|
| `OpenTK` | `4.9.4` | Meta-package; all OpenTK assemblies `4.9.4` | MIT | OpenTK compute/core/graphics/input/math/windowing/OpenAL packages | Use |
| `OpenTK.GLWpfControl` | `4.3.6` | `lib/netcoreapp3.1/GLWpfControl.dll`; package is explicitly for WPF and OpenTK 4.9.4+ | MIT | `OpenTK [4.9.4,5.0.0)` | Use |
| `CommunityToolkit.Mvvm` | `8.4.2` | `net8.0`, `net8.0-windows10.0.17763`, `netstandard2.0/2.1` | MIT | None for the selected library asset | Use |
| `Svg` | `3.4.8` | `net8.0`, `net9.0`, other older targets | MS-PL | `ExCSS 4.2.3`, `System.Drawing.Common 5.0.3` on the applicable target | Use for parsing only |
| `MathNet.Numerics` | `5.0.0` | `net6.0` and older targets | MIT | None on `net6.0` | Use |
| `Microsoft.AspNetCore.SignalR.Client` | `10.0.16` | Native `net10.0` asset | MIT | SignalR Client Core and HTTP Connections Client `10.0.16` | Use |
| `Microsoft.NET.Test.Sdk` | `18.13.0` | `net8.0` test SDK build asset | MIT | `Microsoft.CodeCoverage`, `Microsoft.TestPlatform.TestHost` | Compatibility probe |
| `xunit` | `2.9.3` | Meta-package | Apache-2.0 | xUnit v2 core/assert/analyzers | Reject: deprecated |
| `xunit.v3` | `4.0.4` | `net8.0`, `net472`; MTP v2 runner | Apache-2.0 | xUnit v3 and MTP packages `4.0.4` | Use |
| `xunit.runner.visualstudio` | `4.0.2` | `net8.0`, `net472`; runner supports xUnit v1/v2/v3 | Apache-2.0 | Test Platform Object Model on `net472` only | Compatibility probe |

### Pairwise compatibility

- **OpenTK + GLWpfControl:** compatible by construction. `GLWpfControl`
  `4.3.6` explicitly requires OpenTK `[4.9.4,5.0.0)`, so OpenTK `4.9.4` is the
  intended pair.
- **WPF + GLWpfControl:** compiled and ran under `net10.0-windows`. The actual
  WPF window created a GPU context and rendered 1,805 vertices.
- **MVVM + WPF:** `CommunityToolkit.Mvvm` source generators produced observable
  properties and a relay command; the command test passes.
- **Svg + WPF/.NET 10:** the sample parses to two paths and the expected
  200 x 160 dimensions. The library has a `System.Drawing` render path; plan to
  use it for SVG parsing and graph extraction, not as the production WPF
  renderer.
- **MathNet.Numerics + .NET 10:** its `net6.0` asset solves the lab calibration
  probe under .NET 10.
- **SignalR Client + .NET 10:** `10.0.16` selects its native `net10.0` asset and
  builds a disconnected HubConnection. The client was not started because no
  Pi telemetry endpoint is part of this environment task.
- **xUnit stack:** all packages restore and compile together. `dotnet test`
  must use MTP mode through `global.json`; direct VSTest fails on .NET 10 with
  the current xUnit v3/MTP package.

The lab's resolved graph is retained in
[`assets/2026-12-11-converter-v2-app-packages.lock.json`](assets/2026-12-11-converter-v2-app-packages.lock.json)
and
[`assets/2026-12-11-converter-v2-tests-packages.lock.json`](assets/2026-12-11-converter-v2-tests-packages.lock.json).
NuGet reported no vulnerable packages and no deprecated packages in the final
selected graph.

## Proof of concept

The disposable solution is intentionally outside the production repository.
It contains:

- `ConverterV2.Compatibility.Wpf`: WPF `net10.0-windows` application.
- `ConverterV2.Compatibility.Tests`: xUnit v3 test project.
- `Directory.Packages.props`: one source of exact package versions.
- `global.json`: .NET 10 SDK pin and Microsoft.Testing.Platform selection.
- Package lock files for the app and tests.

The WPF application demonstrates:

- `GLWpfControl` embedded in a WPF layout.
- An OpenGL 3.3 request resolved to a compatibility context from the installed
  AMD driver.
- Vertex shaders and fragment shaders for path rendering.
- GPU buffers for the bed envelope, axes, Lissajous path, and spiral path.
- Drag pan and cursor-centred wheel zoom through a projection matrix uniform.
- SVG parsing, MathNet QR solving, CommunityToolkit MVVM binding, and SignalR
  client construction.
- A `--render-test` mode that starts WPF, compiles the shaders, renders an
  offscreen triangle, reads back RGBA, writes JSON evidence, and exits.

![WPF/OpenGL compatibility lab](assets/2026-12-11-converter-v2-wpf-opengl.png)

### Render evidence

The raw readback record is
[`assets/2026-12-11-converter-v2-render-evidence.json`](assets/2026-12-11-converter-v2-render-evidence.json).

| Evidence | Result |
|---|---|
| WPF startup | Passed |
| Shader compilation/link | Passed |
| GPU vendor | `ATI Technologies Inc.` |
| GPU renderer | `AMD Radeon(TM) 880M Graphics` |
| OpenGL version | `4.6.0 Compatibility Profile Context 26.7.1.260716` |
| GLSL version | `4.60` |
| Frames completed before readback | 8 |
| Paths / vertices | 4 / 1,805 |
| Framebuffer | `814 x 683` |
| FBO status | Complete |
| Readback pixel RGBA | `31, 199, 235, 255` |
| OpenGL error | `NoError` |

This is runtime rendering evidence, not merely a successful compilation.

## Verification commands and results

The lab was verified with the side-by-side .NET 10 SDK:

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
& $dotnet restore .\ConverterV2.Compatibility.slnx --locked-mode
& $dotnet build .\ConverterV2.Compatibility.slnx --no-restore -c Debug
& $dotnet test --solution .\ConverterV2.Compatibility.slnx --no-build -c Debug
& $dotnet .\src\ConverterV2.Compatibility.Wpf\bin\Debug\net10.0-windows\ConverterV2.Compatibility.Wpf.dll `
  --render-test .\artifacts\render-evidence.json
```

Results:

- Restore: passed for both projects.
- Build: `0` warnings, `0` errors.
- xUnit v3/MTP: `8` total, `8` passed, `0` failed, `0` skipped.
- Offscreen OpenGL readback: passed.
- Interactive WPF startup, visible geometric-path rendering, drag pan, and
  cursor-centred wheel zoom: passed.
- The framework-dependent `.exe` launched directly through the system x64 .NET
  10 Desktop Runtime, created its main window, and remained responsive without
  the SDK on the system `PATH`.

The automated tests cover SVG parsing, MathNet solving, SignalR client
construction, CommunityToolkit command generation, OpenTK/GLWpfControl assembly
versions, cursor-centred viewport zoom, camera pan without scale drift, and
scene-path population.

## Production vertical-slice follow-up

The production skeleton now lives in the repository under `v2/`. It keeps
domain geometry independent of WPF, OpenTK, and the SVG library; parses and
flattens geometry through a dedicated adapter; uploads one GPU scene; and
changes only the projection uniform for pan/zoom.

The production suite contains 21 xUnit v3/MTP tests. Three representative
fixtures match the existing Python parser at `0.05` tolerance:

| Fixture | Paths | Bounds `minX,minY,maxX,maxY` |
|---|---:|---|
| `sample.svg` | 3 | `5,5,75,45` |
| `curve-roundness-test.svg` | 5 | `5,25,205,176` |
| `kindergarten-house-sun.svg` | 20 | `18,7,209,197` |

Runtime evidence from the production executable:

- AMD Radeon(TM) 880M Graphics
- OpenGL `4.6.0 Compatibility Profile Context 26.7.1.260716`
- GLSL `4.60`
- 5 paths / 169 vertices
- complete `844 x 703` framebuffer
- readback RGBA `31,199,235,255`
- `NoError`
- process exit code `0`

Interactive drag pan, cursor-centred wheel zoom, and reset were verified in the
WPF window. NuGet reports no vulnerable or deprecated selected or transitive
packages. `System.Drawing.Common` is explicitly floored at `10.0.16` because
the Svg package otherwise pulls deprecated 5.0.3 dependencies.

The desktop shell now uses `Prepare -> Preview -> Device`. The Prepare planner
button invokes the unchanged Python converter through `IPlannerBackend`; Device
loads a configurable operator HMI in review-only WebView2. Upload and Start
Print stay disabled until an authenticated single sender/motion supervisor
exists. See `ADR-020` and
[`../architecture/CONVERTER_V2_WORKFLOW.md`](../architecture/CONVERTER_V2_WORKFLOW.md).

Evidence:

- [`production render JSON`](assets/2026-12-11-converter-v2-production-render-evidence.json)
- [`pan/zoom screenshot`](assets/2026-12-11-converter-v2-production-pan-zoom.png)
- [`workflow Prepare screenshot`](assets/2026-12-11-converter-v2-workflow-prepare.png)
- [`workflow Device screenshot`](assets/2026-12-11-converter-v2-workflow-device.png)
- [`production V2 guide`](../../v2/README.md)

## Licensing

All selected direct packages are permissive:

- MIT: OpenTK, GLWpfControl, CommunityToolkit.Mvvm, MathNet.Numerics, SignalR
  Client, Microsoft.NET.Test.Sdk, Microsoft.Testing.Platform.
- Apache-2.0: xUnit v3 and the Visual Studio xUnit runner.
- MS-PL: `Svg`.
- The transitive native GLFW redistribution is under GLFW's zlib/libpng-style
  license.

Production packaging must retain the NuGet license/notice files, include the
MS-PL notice for `Svg`, and include GLFW's notice. None of the selected
packages imposes copyleft or a network-use source-disclosure obligation.

## Recommended production dependencies

Recommended initially:

```text
OpenTK 4.9.4
OpenTK.GLWpfControl 4.3.6
CommunityToolkit.Mvvm 8.4.2
Svg 3.4.8
MathNet.Numerics 5.0.0
Microsoft.AspNetCore.SignalR.Client 10.0.16
xunit.v3 4.0.4
```

`xunit.runner.visualstudio` `4.0.2` may be retained only if the chosen Visual
Studio/test-runner policy needs it. The MTP path is the verified CLI path.
`Microsoft.NET.Test.Sdk` `18.13.0` is not required by the MTP runner and should
not be added to production test projects without a concrete VSTest integration
requirement.

## Failures and corrections

- `xunit` `2.9.3` initially installed and ran under VSTest, but NuGet marked it
  deprecated and directed new projects to `xunit.v3`.
- Replacing it with `xunit.v3` exposed the .NET 10 rule that VSTest mode is no
  longer supported for the current MTP package. Adding the MTP runner section to
  `global.json` fixed the test path.
- The first render test subscribed to the GL control after it had started while
  already visible. The control's continuous-render hook did not attach after
  that state transition. An explicit invalidation loop now drives the required
  frames before readback.
- The first test assumptions compared package release versions with .NET
  assembly versions. `Svg` and CommunityToolkit intentionally expose a lower
  assembly version, so the tests now assert the actual assembly contract while
  the lock files remain the authority for exact package release versions.
- Direct MSI removal of Visual Studio-managed .NET 11 packages did not produce a
  durable uninstall. The supported Visual Studio Installer path was required
  and succeeded.

## Outstanding risks and next steps

1. Resolve the Visual Studio ManagedDesktop workload gap without reintroducing
   .NET 11, or explicitly adopt a CLI/VS Code WPF workflow for V2.
2. Re-run the environment inventory after any Visual Studio update; package
   versions in this audit are snapshots, not an automatic upgrade policy.
3. Validate GLWpfControl on the other target GPUs/drivers before treating one
   successful AMD context as a fleet-wide rendering guarantee.
4. Do not use the Svg library's GDI+ `Draw` path as the production WPF renderer;
   keep SVG parsing independent from GPU geometry submission.
5. Add a mock SignalR server test before integrating live Raspberry Pi4
   telemetry. The current probe proves client construction only.
6. Build the production C# solution on `v2/csharp-desktop` only after the
   compatibility foundation is accepted. Do not port the Python converter or
   the full ioSender fork in this milestone.
7. Preserve the existing G-code, M3/M5, homing, toolhead, and motion-safety
   contracts in [`docs/integration/INTERFACES.md`](../integration/INTERFACES.md).
8. Add production package notices and a third-party license inventory when the
   actual application package is created.

## Sources

Primary package and platform sources:

- [.NET 10 release metadata](https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json)
- [.NET 10 support policy](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)
- [OpenTK NuGet package](https://www.nuget.org/packages/OpenTK/4.9.4)
- [OpenTK.GLWpfControl NuGet package](https://www.nuget.org/packages/OpenTK.GLWpfControl/4.3.6)
- [GLWpfControl usage documentation](https://github.com/opentk/GLWpfControl)
- [GLFW license](https://www.glfw.org/license.html)
- [CommunityToolkit.Mvvm NuGet package](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2)
- [Svg NuGet package](https://www.nuget.org/packages/Svg/3.4.8)
- [Svg source repository](https://github.com/svg-net/SVG)
- [MathNet.Numerics NuGet package](https://www.nuget.org/packages/MathNet.Numerics/5.0.0)
- [SignalR client documentation](https://learn.microsoft.com/aspnet/core/signalr/dotnet-client)
- [Microsoft.NET.Test.Sdk NuGet package](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.13.0)
- [xUnit v3 NuGet package](https://www.nuget.org/packages/xunit.v3/4.0.4)
- [xUnit Visual Studio runner NuGet package](https://www.nuget.org/packages/xunit.runner.visualstudio/4.0.2)
- [.NET 10 `dotnet test` MTP guidance](https://learn.microsoft.com/dotnet/core/testing/unit-testing-with-dotnet-test)
- [Visual Studio installer command-line options](https://learn.microsoft.com/visualstudio/install/use-command-line-parameters-to-install-visual-studio)
