# ADR-021: Stage ioSender as a pinned source fork

- Status: accepted
- Date: 2026-12-12

## Context

Converter V2 needs the sender/operator capabilities that ioSender already
provides: G-code job loading, controller status, settings, macros, streaming,
hold/resume/stop, and program review. ADR-020 deliberately kept the webview
review-only because no single authenticated motion supervisor exists.

The latest stable upstream ioSender release is `2.0.48` at commit
`288736578c8deed6301b650b1fcec78d98257dd5`. The upstream source:

- Targets `.NET Framework 4.6.2`, not .NET 10.
- References sibling binaries that are not in the repository.
- Contains platform features not needed by the plotter.
- Includes a camera subproject with AForge/LGPL dependencies.
- Is BSD 3-Clause licensed, with additional notices for derived/bundled work.

A blind copy into the active solution or a direct switch to its full UI would
create framework, dependency, licensing, and motion-ownership ambiguity.

## Decision

Stage a byte-identical source snapshot of ioSender `2.0.48` under:

```text
v2/forks/ioSender
```

The snapshot has no local source changes and is not part of
`v2/ConverterV2.slnx`. It preserves the upstream license, notices, repository
layout, and build projects for source inspection.

Create the production migration as selected .NET 10 projects and adapters.
Copying the complete ioSender shell is not the plan. The initial candidate
boundary is:

1. G-code job and parser data.
2. Serial, Telnet/Ethernet, and WebSocket transport concepts.
3. Controller status, settings, macros, and alarms.
4. Job start, stream, hold/resume, stop, completion, and fault semantics.
5. Program limits and viewer data required by Converter V2.

Camera, lathe/conversational programming, drag-knife controls, and unused
controller families stay out of the first migration. AForge/LGPL code must not
be distributed or enabled without a separate packaging decision.

The migrated sender remains subordinate to one authenticated motion supervisor
contract. The existing grblHAL, M3/M5, P100, unit, toolhead, and safe-state
requirements remain unchanged.

## Consequences

- Upstream provenance and license material are preserved in-repository.
- Converter V2 remains independently buildable under .NET 10.
- ioSender source can be mapped and ported one subsystem at a time.
- The fork cannot be treated as production or connected to hardware until the
  selected slices build, their dependencies are pinned, and the Device gate
  receives real supervisor evidence.
- Upstream updates require an explicit tag/commit review and a new source
  snapshot; current `master` is not followed automatically.
- [`ADR-022`](ADR-022-pi-sender-service-staging.md) stages the Pi-side service
  and mock API boundary; it does not yet port the real controller transport.

## Verification

- All 515 imported files matched tag `2.0.48` byte-for-byte at staging.
- Upstream commit and tag are recorded in `upstream.json` and `FORK.md`.
- The active Converter V2 solution remains outside the staged fork.
- An upstream Release build attempt fails before compilation with `MSB3644`
  because the .NET Framework v4.6.2 reference assemblies are not installed.
- Missing binary dependencies and license classes are inventoried in
  [`../../v2/forks/ioSender/FORK.md`](../../v2/forks/ioSender/FORK.md).
