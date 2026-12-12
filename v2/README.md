# Converter V2 Desktop Skeleton

This directory contains the first production C#/WPF Converter V2 vertical
slice. It proves:

```text
SVG input -> typed geometry -> GPU-ready paths -> embedded OpenGL preview
                                                        |
                                                        +-> pan / cursor zoom
```

The Python/PySide6 converter remains the authoritative production converter.
This milestone does not generate G-code, connect to a controller, stream a
job, execute calibration, or own machine motion.

## Project boundaries

| Project | Responsibility |
|---|---|
| `ConverterV2.Domain` | Typed line, cubic, quadratic, and arc segments; affine transforms; bounds; colors; SVG scene records |
| `ConverterV2.Svg` | `Svg 3.4.8` adapter for files and shapes; transform/reference traversal; explicit unsupported-construct diagnostics |
| `ConverterV2.Preview` | One-time path flattening into GPU buffers, OpenGL renderer, camera, projection, and offscreen readback |
| `ConverterV2.Host` | Thin WPF shell, file picker, composition, viewport input, and process-level render self-test |
| `ConverterV2.Telemetry` | Disconnected SignalR client boundary only |
| `ConverterV2.IoSender.Abstractions` | Placeholder status/session/job interfaces only |
| `ConverterV2.Tests` | xUnit v3 on Microsoft.Testing.Platform |

`Domain` does not reference WPF, OpenTK, or the SVG library. The SVG adapter and
OpenGL preview meet only through domain scene records. The Python converter is
not modified.

## Build and test

Use the user-local .NET 10 SDK explicitly:

```powershell
$dotnet = "$env:LOCALAPPDATA\Microsoft\dotnet\dotnet.exe"
& $dotnet restore .\ConverterV2.slnx --locked-mode
& $dotnet build .\ConverterV2.slnx --no-restore -c Debug
& $dotnet test --solution .\ConverterV2.slnx --no-build -c Debug
```

`global.json` pins SDK `10.0.405` and selects Microsoft.Testing.Platform.
`Directory.Packages.props` owns all package versions. Restore writes and
honors a package lock file for every project.

## Run the preview

```powershell
& .\src\ConverterV2.Host\bin\Debug\net10.0-windows\ConverterV2.Host.exe
```

The default fixture is `sample.svg`. **Open SVG...** loads another file. Drag
to pan and roll the wheel over the cursor to zoom. Both gestures update the
projection uniform; they do not rebuild or re-upload the path buffers.

## Runtime render self-test

```powershell
$host = ".\src\ConverterV2.Host\bin\Debug\net10.0-windows\ConverterV2.Host.exe"
$fixture = ".\tests\ConverterV2.Tests\Fixtures\curve-roundness-test.svg"
& $host --fixture $fixture `
  --render-test ..\docs\research\assets\converter-v2-render-evidence.json
```

The process creates the WPF window and GL context, compiles shaders, renders
the scene, executes an offscreen triangle/readback probe, writes JSON evidence,
and exits nonzero on failure. A successful run reports GPU vendor, renderer,
OpenGL and GLSL versions, path/vertex counts, framebuffer status, RGBA, and GL
error.

## SVG and compatibility scope

Supported geometry includes path move/line/cubic/quadratic/arc/close commands,
lines, polylines, polygons, rectangles (including rounded corners), circles,
ellipses, cumulative transforms, and same-document `<use>` references.

Text, images, foreign objects, clipping, masks, filters, external uses, cyclic
uses, and non-color paint servers produce parser diagnostics. They are not
silently treated as equivalent plotted geometry.

The three checked fixtures are compared against the existing Python parser at
`0.05` tolerance with `flip_y=false`, fill off, stroke expansion off, and scale
`1.0`. Bounds use a `0.05` comparison tolerance. Regenerate the reference data
with the explicit Python 3.13 executable:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  .\tools\export_python_svg_baseline.py
```

## Current verification

- Production and test builds: zero warnings, zero errors.
- xUnit v3/MTP: 16 passed, zero failed or skipped.
- Python/C# fixture comparisons: `3/5/20` paths and matching bounds.
- Runtime GPU: AMD Radeon 880M, OpenGL 4.6, GLSL 4.60.
- Framebuffer: complete; readback RGBA `31,199,235,255`; `NoError`.
- Interactive drag pan, cursor-centred wheel zoom, and reset verified.
- NuGet vulnerability and deprecation scans: clean, including transitive graph.

Evidence:

- [`render JSON`](../docs/research/assets/2026-12-11-converter-v2-production-render-evidence.json)
- [`pan/zoom screenshot`](../docs/research/assets/2026-12-11-converter-v2-production-pan-zoom.png)
- [`Python/C# baseline`](tests/ConverterV2.Tests/Fixtures/python-svg-baseline.json)

## Deliberate non-goals

- No G-code or motion-planning implementation.
- No ioSender migration beyond placeholder interfaces.
- No signal connection to the Raspberry Pi4.
- No controller connection, streaming, homing, calibration, or physical motion.
- No changes to firmware, settings, Python production behavior, or machine
  interfaces.
