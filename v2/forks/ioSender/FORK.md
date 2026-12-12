# Theta ioSender Fork Staging

## Upstream pin

- Repository: <https://github.com/terjeio/ioSender>
- Stable tag: `2.0.48`
- Commit: `288736578c8deed6301b650b1fcec78d98257dd5`
- Tag date: `2026-12-03`
- Imported: `2026-12-12`
- Imported files: `515`
- Verification: every copied file matched the tagged upstream working tree
  byte-for-byte at import time. After staging, all `515` Git blob hashes and file
  modes matched upstream tag `2.0.48`; only `FORK.md` and `upstream.json` are
  local additions.

Machine-readable metadata is in [`upstream.json`](upstream.json).

## Current status

This is a source-only staging fork. No behavior, project target, dependency, or
UI file has been changed yet. It is intentionally not part of
`v2/ConverterV2.slnx`.

The upstream solution targets `.NET Framework 4.6.2`. A local Release build
with Visual Studio Build Tools fails with `MSB3644` because the v4.6.2 reference
assemblies are not installed. The upstream tree also expects these sibling
artifacts that are not present in its repository:

| Dependency | Used by | Current issue |
|---|---|---|
| HelixToolkit.Wpf binary | GCode viewer and probing | Version/source provenance must be pinned or replaced |
| `RP.Math.dll`, `RP.Math.Vector3.dll` | Core, controls, probing, dragknife | External `Vector-master` build output |
| ToggleSwitch binary | CNC Controls | Source is not in upstream tree |
| websocket-sharp binary | CNC Core | Source is not in upstream tree |
| AForge 2.2.5 binaries | Camera subproject | Not needed for first plotter sender slice; LGPL obligations |

Do not install a framework developer pack or additional workloads merely to
make this snapshot build. The planned production path is a controlled .NET 10
migration, not preservation of the .NET Framework build environment.

## License boundary

ioSender itself is BSD 3-Clause. Its retained `LICENSE` also documents bundled
or derived dependencies:

- ToggleSwitch: MIT plus MS-PL-derived controls.
- Helix Toolkit: MIT.
- websocket-sharp: MIT.
- Vector: Code Project Open License 1.02.
- AForge camera dependencies: LGPL 3.0.

The Camera subproject is outside the first plotter-sender slice. It must remain
disabled and undistributed until the AForge/LGPL packaging decision is made.
The upstream license file must remain in every source and binary distribution.

## Migration boundary

The fork is source evidence for these capabilities:

1. G-code job loading and parsed job blocks.
2. Serial, Telnet/Ethernet, and WebSocket transport concepts.
3. Controller status, alarm, settings, and macro behavior.
4. Job streaming, hold/resume, stop, and completion semantics.
5. Program limits and G-code viewer data.

The first production integration should extract or port only the contracts
required for the plotter's Device workflow. Copying the complete ioSender shell
into Converter V2 is not the plan.

Camera, lathe/conversational, drag-knife, and unused controller families remain
outside the initial migration unless a separate requirement is accepted.

## Required migration sequence

1. Inventory public/internal types and map each one to a Converter V2 boundary.
2. Replace external binary references with pinned source or reviewed NuGet
   packages.
3. Create SDK-style .NET 10 projects for the selected core slice.
4. Preserve X/Y millimetre, A motor-degree, M3/M5, P100, and stop/fault semantics.
5. Add simulator and mock-transport tests before any real controller connection.
6. Add one authenticated job/status/action owner; no parallel sender authority.
7. Integrate Device-stage upload/start/pause/stop only after acknowledged
   safe-state and job/profile evidence pass.

## Build verification at staging

```text
MSBuild.exe ioSender\ioSender.sln /t:Build /p:Configuration=Release

Result: failed before compilation
Reason: .NET Framework v4.6.2 reference assemblies missing
```

This is expected for the unpinned upstream build and is not a Converter V2
regression. The active Converter V2 solution remains independently buildable.
