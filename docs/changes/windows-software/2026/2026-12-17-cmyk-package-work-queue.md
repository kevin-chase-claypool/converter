---
id: WSW-20261217-001
date: 2026-12-17
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/Services/CmykPrintPackageUploadPlan.cs
  - v2/src/ConverterV2.Sender.Client
  - v2/src/ConverterV2.Sender.Core
  - v2/src/ConverterV2.Sender.Service
  - hmi/app.js
  - hmi/desktop/desktop.js
  - RPI4-HMI
tags:
  - converter-v2
  - cmyk
  - package-upload
  - work-queue
  - past-prints
  - ycmk
  - sender-service
  - hmi
  - idempotency
  - persistence
related:
  - v2/README.md
  - software/README.md
  - docs/integration/INTERFACES.md
  - docs/integration/SENDER_SUPERVISOR_API.md
  - hmi/README.md
---

# Upload CMYK sets as a Y→C→M→K work-queue package

## Summary

Converter V2 now uploads an audited four-program CMYK set as one package
instead of four independent uploads. The Pi sender atomically persists the
package as four immutable jobs in canonical **Yellow → Cyan → Magenta → Black**
order, enforces that channel order at Start, and exposes the FIFO work queue
plus a persisted **last-10 past prints** history to the touch and desktop HMIs.

## Reason

A CMYK plot is one physical result produced by four related G-code programs.
The previous sender stored only unrelated single jobs and allowed any job to be
processed independently. The HMI showed one current/latest job and a generic
job list, so it could not present the intended four-step work order or retain
a bounded print-package history. The owner requested OrcaSlicer-style package
upload and visible YCMK ordering.

## Implementation

- Added **Upload CMYK package · Y → C → M → K** to the Converter V2 Device
  actions. It is enabled only when the CMYK workspace has a passed exported set
  and the Pi sender is authenticated.
- Added `CmykPrintPackageUploadPlan.FromManifestAsync`: it validates
  `kind=cmyk-print-set`, `passed=true`, manifest profile identity, all four
  `c`/`m`/`y`/`k` paths, SHA-256 hashes, and byte counts before reading the
  strict-UTF-8 programs into one `SenderPackageUploadPlan`.
- Added sender package contracts and `FileSystemWorkQueueStore` /
  `InMemoryWorkQueueStore`. `POST /api/v1/work-queue/packages` accepts one
  owner-leased JSON package containing exactly four unique channels, creates
  the four immutable jobs, rolls back jobs created by a failed package attempt,
  and persists one ordered package record. Repeated content or idempotency
  identity returns the existing package.
- The sender exposes `GET /api/v1/work-queue` and embeds `workQueue` in
  `/api/v1/monitor` and the SSE snapshot. Each package contains `order`
  `["Y","C","M","K"]`, per-program state, `currentChannel`, completed count, and
  timestamps.
- `StartAsync` now rejects any package program whose earlier Y→C→M→K program is
  incomplete, any program from a package behind the FIFO head, and unrelated
  jobs while a package is waiting. Completed packages enter `pastPrints`;
  `FileSystemWorkQueueStore` atomically persists the queue/history and trims
  history to the newest 10 packages.
- Completed history can move only through the trusted core
  `AcknowledgeJobCompletionAsync` method with normal-M2, sender-drained,
  controller-Idle, full-pen-clear, and parked evidence. No HTTP route can mark
  completion, and the mock transport deliberately cannot produce that evidence.
- Added Work queue and Past prints panels to both `/` touch Run and `/desktop/`
  Jobs views. Each package renders its four channel states in Y → C → M → K
  order; the desktop diagnostics retains full persisted-program records.

## Verification

- `dotnet build ConverterV2.slnx --no-restore`: succeeded with 0 warnings and
  0 errors.
- `dotnet test --solution ConverterV2.slnx --no-build -c Debug`: **416/416**
  passed. New coverage includes package idempotency, channel validation,
  strict queue/channel Start order, completion-evidence gating, 10-entry
  history retention across 12 completed packages, filesystem restart
  persistence, malformed queue-document quarantine, manifest hash/profile
  validation, Windows client package JSON, MainViewModel command gating, and
  process-level real sender package upload, work-queue read, monitor embedding,
  and `work-queue.json` persistence.
- `node --check hmi/app.js`, `node --check hmi/desktop/desktop.js`, and
  `node --check hmi/sender-client.js` passed.
- Both Node smoke suites passed, including visible Y → C → M → K channel chips,
  queued package state, last-10 Past prints rendering, and desktop diagnostics
  retaining full program records.
- The ARM64 sender OTA
  `a05a641b-dirty-20261217185111` installed and remained active/mock-only on
  RPI4-HMI. The live legacy HMI monitor at `/api/sender/monitor` returned
  `workQueue:{queue:[],pastPrints:[],maximumPastPrints:10}`, and the live touch
  and desktop files serve the new queue renderers. The live touch `app.js` was
  patched over the existing display-power build and still contains its
  `screenOffMinutes` settings.

## Struggles and rejected approaches

- Reusing the existing single-job upload endpoint four times would leave four
  independent jobs and no package identity or ordering. A package record now
  references the four immutable job IDs, while deterministic ids/idempotency
  plus rollback preserve atomic observable behavior without duplicating G-code
  storage.
- Treating an HMI click or HTTP Pause/Stop as Completed was rejected. Completion
  requires the existing M2/drain/Idle/pen-clear/park evidence; the core hook is
  intentionally absent from HTTP and unfulfilled by the mock transport.
- Automatically starting the next channel from this feature was deferred:
  doing so without a real completion source would either create motion without
  fresh safety evidence or pretend the mock transport completed a physical
  print. The roadmap now tracks that integration explicitly.

## Risks and follow-up

- The deployed sender remains mock/fail-closed. Package upload and HMI queue
  visibility work, but no job can Start or Complete there, so Past prints stays
  empty until the real controller transport supplies completion evidence.
- There is no package cancel/remove route yet; a Stopped/Faulted package blocks
  the FIFO head until a future maintenance flow is defined.
- Each package occupies four of the existing persisted job slots and quota.
  The current 64-job limit therefore holds at most about 16 packages without
  administrative cleanup; storage diagnostics show the pressure.
- Automatic fresh-preflight/start of C, M, and K after each verified completion
  is not implemented and is recorded as the next queue-lifecycle task.
- The Pi HMI had a newer display-power UI from the main line that is not yet
  merged into `v2/csharp-desktop`; the live queue UI was applied without
  running the v2 HMI OTA transaction, which would currently replace those
  display-power files. Reconcile the two HMI lines before the next v2 HMI OTA.

## Files

- `v2/src/ConverterV2.Sender.Core/WorkQueueContracts.cs`,
  `IWorkQueueStore.cs`, `InMemoryWorkQueueStore.cs`,
  `FileSystemWorkQueueStore.cs`, and `SenderSupervisor.cs`: package contracts,
  persistence, ordering, completion boundary, and monitor snapshot.
- `v2/src/ConverterV2.Sender.Service/Program.cs` and service README: routes,
  file-store registration, and documented API.
- `v2/src/ConverterV2.Sender.Client/SenderClientContracts.cs`,
  `HttpSenderApiClient.cs`, and README: package plan, leased upload, and queue
  read.
- `v2/src/ConverterV2.Host/Services/CmykPrintPackageUploadPlan.cs`,
  `MainWindow.xaml`, `MainWindow.xaml.cs`, and `MainViewModel.cs`: manifest
  verification, Device action, and command/status wiring.
- `v2/tests/ConverterV2.Tests/WorkQueueTests.cs`,
  `CmykPrintPackageUploadPlanTests.cs`, `SenderApiClientTests.cs`,
  `SenderApiClientProcessTests.cs`, and `SenderMainViewModelTests.cs`: queue,
  history, persistence, manifest, client, process, and command coverage.
- `hmi/app.js`, `hmi/desktop/desktop.js`, `hmi/styles.css`,
  `hmi/theta-turnstone-theme.css`, `hmi/desktop/desktop.css`, and both smoke
  suites: visible work queue and last-10 history.
- `v2/README.md`, `software/README.md`, `docs/integration/INTERFACES.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, `hmi/README.md`, and
  `docs/project/ROADMAP.md`: current behavior, API, boundaries, and follow-up.
