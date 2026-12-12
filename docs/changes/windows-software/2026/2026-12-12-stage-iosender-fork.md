---
id: WSW-20261212-001
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - converter-v2
  - iosender
  - windows
  - wpf
  - sender
  - licensing
tags:
  - iosender
  - fork
  - source-import
  - net-framework-462
  - net10-migration
  - sender
  - transport
  - streaming
  - license-review
related:
  - ADR-020
  - ADR-021
  - IOSENDER_CONVERTER_COMPATIBILITY_REVIEW
---

# Stage stable ioSender source as a Converter V2 fork

## Summary

Staged the stable ioSender `2.0.48` source under
`v2/forks/ioSender` at upstream commit
`288736578c8deed6301b650b1fcec78d98257dd5`.

The source snapshot is byte-identical to the tagged upstream and intentionally
outside `v2/ConverterV2.slnx`. It establishes reproducible source evidence for
the future sender/job/status/transport migration without enabling controller
connection, upload, Start Print, or motion authority.

## Reason

Converter V2 still lacks a production sender implementation. Directly enabling
the review-only Device webview or inventing a second controller path would
bypass the documented single-authority and safe-state requirements.

ioSender already contains the required sender concepts, but its stable upstream
targets `.NET Framework 4.6.2`, depends on missing sibling binaries, includes
unneeded platform features, and carries additional camera/LGPL code. A pinned
source fork provides a controlled starting point for selective migration.

## Implementation

- Selected release tag `2.0.48`, not moving upstream `master`.
- Imported 515 files into `v2/forks/ioSender`, excluding upstream `.git`.
- Added `FORK.md` with upstream pin, build status, dependency gaps, licensing,
  and the planned migration boundary.
- Added `upstream.json` with machine-readable repository, tag, commit, import
  date, file count, target framework, and license.
- Added `v2/forks/README.md` as the source-snapshot index.
- Kept the fork outside the active Converter V2 solution.
- Did not install the .NET Framework 4.6.2 developer pack or restore Visual
  Studio desktop workloads.

Candidate .NET 10 migration slices:

1. GCodeJob/parser/job-limit records.
2. Serial, Telnet/Ethernet, and WebSocket transport concepts.
3. Controller status, settings, macros, alarms, and event state.
4. Stream/start/hold/resume/stop/completion/fault semantics.
5. Program-limit and viewer data needed by Converter V2.

Camera, lathe/conversational programming, drag-knife, and unused controller
families stay out of the first migration.

## Verification

- Upstream stable tag and commit were queried from GitHub.
- Source snapshot and destination inventories both contained 515 files.
- Every relative path and SHA-256 content hash matched the tagged clone.
- All `515` staged Git blob hashes and file modes matched upstream tag `2.0.48`;
  only `FORK.md` and `upstream.json` are local additions.
- `ConverterV2.slnx` remains independent of the fork.
- Active Converter V2 Release build/tests remain unaffected.
- Upstream Release build attempt:

```text
MSBuild.exe ioSender\ioSender.sln /t:Build /p:Configuration=Release

Result: failed before compilation
Reason: MSB3644, .NET Framework v4.6.2 reference assemblies missing
```

The failure is recorded as a known upstream-build/environment limitation rather
than bypassed by installing an unapproved framework workload.

## Struggles and rejected approaches

- Upstream `master` was rejected as the staging baseline because it is newer
  than stable tag `2.0.48`.
- A Git submodule pointing to upstream was rejected because local fork changes
  would require a separate owner-controlled repository remote that does not yet
  exist.
- Importing the full ioSender UI directly into the active solution was rejected.
  It mixes .NET Framework 4.6.2, missing binary dependencies, unneeded
  subsystems, camera/LGPL code, and a second sender UI.
- Installing the .NET Framework 4.6.2 developer pack merely to reproduce the
  old build was rejected. The production direction is .NET 10.

## Risks and follow-up

- The fork is not buildable in the current environment as-is.
- HelixToolkit, ToggleSwitch, Vector, and websocket-sharp binaries need pinned
  source, NuGet packages, or a reviewed alternative.
- AForge/Camera is LGPL and must remain disabled/undistributed until the
  license and product requirement are separately accepted.
- Vector uses CPOL 1.02; its packaging obligations need review if retained.
- A selected .NET 10 migration must preserve all machine contracts and pass
  simulator/mock transport tests before real controller use.
- The future sender remains subordinate to one authenticated motion supervisor;
  the fork does not grant motion authority.

## Files

- `v2/forks/README.md`: fork index and staged-source policy.
- `v2/forks/ioSender/**`: byte-identical upstream `2.0.48` source snapshot.
- `v2/forks/ioSender/FORK.md`: provenance, dependency, license, and migration
  boundary.
- `v2/forks/ioSender/upstream.json`: machine-readable upstream pin.
- `v2/README.md`, `software/README.md`: current V2 fork state.
- `docs/decisions/ADR-020-converter-v2-workflow-shell.md`: link to the staged
  sender source and unchanged Device gate.
- `docs/decisions/ADR-021-iosender-fork-staging.md`: fork staging decision.
- `docs/README.md`, `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: navigation, status, and chronology.
