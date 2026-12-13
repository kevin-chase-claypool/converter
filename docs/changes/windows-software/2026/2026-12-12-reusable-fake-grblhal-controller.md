---
id: WSW-20261212-005
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - test-support
  - grblhal
  - sender
tags:
  - converter-v2
  - test-support
  - fake-controller
  - grblhal
  - sender
  - loopback
  - integration-tests
  - status-query
  - command-response
  - reconnect
  - protocol-errors
related:
  - WSW-20261212-004
  - ADR-023
  - SENDER_SUPERVISOR_API
---

# Add a reusable fake grblHAL controller

## Summary

Added `ConverterV2.TestSupport`, a dependency-free test-only project containing
a reusable loopback TCP base and fake grblHAL controller.

The fake supports configurable banners, real-time status queries, line-based
commands, status sequences, custom responses, delays, forced disconnects,
request history, counters, and deterministic shutdown.

## Reason

The read-only probe task originally embedded its TCP server inside one test
class. Later transport, state-machine, persistence, and service tests would
otherwise duplicate socket parsing and race-prone setup.

A shared fixture gives those tests one consistent controller behavior and lets
failure scenarios be expressed as explicit handler results instead of ad hoc
network code.

## Implementation

- Added `tests/ConverterV2.TestSupport` to `ConverterV2.slnx`.
- Added `LoopbackTcpServer` for shared ephemeral listener lifecycle,
  connection counters, wait helpers, cancellation, and deterministic shutdown.
- Added `FakeGrblHalController` on that base, accepting `\r`, `\n`, and `\r\n`
  command endings.
- Added `FakeGrblHalControllerOptions` for banner, cyclic status responses,
  default command response, and custom request handling.
- Added request records distinguishing `StatusQuery` from `CommandLine`, with
  connection number, request number, status-query number, and payload.
- Added response records supporting one or more lines, delay, and
  `closeAfterResponse`.
- Added thread-safe connection, active-connection, status-query, and ordered
  request-history observations plus asynchronous wait helpers.
- Removed the old inline fake server from `GrblHalProbeTests` and reused the
  shared fixture for banner and reconnect coverage.
- Documented the fixture as test-only and non-deployable.

## Verification

- Locked restore passed after adding the new project and lock file.
- Release build passed with zero warnings and zero errors.
- xUnit v3/MTP passed `34/34`.
- Reused fixture preserved the existing probe banner, `?`-only status, and
  reconnect tests.
- New fake-controller tests verified:
  - CRLF-terminated `G21` and CR-only `G90` requests received `ok`;
  - `?` received the configured Idle status;
  - ordered request history distinguished command and status kinds;
  - a custom `error:9` response closed the connection and surfaced as
    `GrblHalProtocolException`.

## Struggles and rejected approaches

- A direct extraction of the first fake server would not support future command
  tests. The reusable fixture now parses both immediate `?` bytes and newline
  terminated command lines.
- Fixed test-only response strings inside the probe test were replaced with
  options and a handler delegate while preserving the exact reconnect behavior.
- Building a full second motion planner in the fake would conflict with the
  project boundary. Command lines receive deterministic test responses, but the
  fixture does not claim grblHAL motion, modal, or safety behavior.

## Risks and follow-up

- The fake handles one active TCP connection at a time. Multi-client ownership
  tests will need an explicit concurrency policy rather than accidental
  parallel clients.
- It is a protocol test double, not the official grblHAL simulator and not
  evidence that real streaming, planning, limits, homing, or controller alarms
  behave correctly.
- Future state-machine tests should add scenario helpers on top of the custom
  handler rather than bypassing it with another socket implementation.
- The project is test-only and does not change the deployed Pi service.

## Files

- `v2/tests/ConverterV2.TestSupport/FakeGrblHalController.cs`: reusable
  loopback server and protocol handling.
- `v2/tests/ConverterV2.TestSupport/LoopbackTcpServer.cs`: shared socket
  lifecycle and connection-test base.
- `v2/tests/ConverterV2.TestSupport/FakeGrblHalContracts.cs`,
  `v2/tests/ConverterV2.TestSupport/FakeGrblHalControllerOptions.cs`: public
  request/response contracts and scenario configuration.
- `v2/tests/ConverterV2.TestSupport/README.md`: usage and test-only boundary.
- `v2/tests/ConverterV2.Tests/GrblHalProbeTests.cs`: probe tests now consume the
  shared fixture.
- `v2/tests/ConverterV2.Tests/FakeGrblHalControllerTests.cs`: command-line,
  status, request-history, and protocol-error coverage.
- `v2/ConverterV2.slnx`,
  `v2/tests/ConverterV2.Tests/ConverterV2.Tests.csproj`,
  `v2/tests/ConverterV2.Tests/packages.lock.json`: solution and locked restore.
- `v2/README.md`, `software/README.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`: current verification and test
  boundary.
- `docs/project/ROADMAP.md`,
  `docs/project/ENGINEERING_LOG.md`: focused-task progress and evidence.
