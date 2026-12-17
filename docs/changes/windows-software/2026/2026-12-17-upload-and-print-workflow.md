---
id: WSW-20261217-003
date: 2026-12-17
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - v2/src/ConverterV2.Host/ViewModels/DeviceSendChoice.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Sender.Client
  - v2/src/ConverterV2.Sender.Core
  - v2/src/ConverterV2.Sender.Service
  - hmi/app.js
  - hmi/desktop/desktop.js
  - v2/tests/ConverterV2.Tests
tags:
  - converter-v2
  - orca-style
  - upload-only
  - upload-and-print
  - work-queue
  - ycmk
  - safety-gate
  - automatic-continuation
related:
  - WSW-20261217-001
  - WSW-20261217-002
  - docs/integration/SENDER_SUPERVISOR_API.md
  - software/README.md
  - v2/README.md
---

# Add Orca-style Upload only and Upload and print send modes

## Summary

Converter V2 now presents one workflow-aware send button with an **Upload only**
or **Upload and print** dropdown, matching the familiar OrcaSlicer send model.
For single G-code, Upload and print runs the existing fresh preflight/start
path. For CMYK, it uploads the four-program package, validates/preflights/starts
Y, and lets the sender advance C → M → K only after verified completion and a
fresh safety check for each channel. Both HMI queue views show whether a
package is Upload only, auto-print armed, or blocked from continuing.

## Reason

The previous Device stage split single-job sending across separate upload and
upload-and-start buttons, while CMYK offered only upload. The owner wanted one
consistent choice: store the result on the HMI without printing, or upload and
begin printing immediately.

For CMYK, starting all four programs during the upload request would violate
the sender's one-active-job, FIFO, and fresh-safety contracts. The print intent
therefore has to be owned by the sender and progress one channel at a time.

## Implementation

- Added `DeviceSendChoice`/`DeviceSendIntent` and a shared Device dropdown with
  **Upload only** and **Upload and print**. The action button label follows the
  selected workflow and intent.
- Convert **Upload only** keeps the existing upload/validate/non-motion
  preflight path. Convert **Upload and print** reuses the existing fresh
  upload → validate → preflight → start path and requires reported hardware
  authority.
- CMYK **Upload only** preserves the package-only queue behavior. CMYK **Upload
  and print** uploads the audited package and calls the new owner-leased
  `POST /api/v1/work-queue/packages/{packageId}/print` route.
- `SenderSupervisor.PrintPackageAsync` validates, preflights, and starts the
  first incomplete Y→C→M→K channel of the FIFO head package. The call is
  idempotent while that package's automatic print is active.
- The supervisor arms an in-process continuation only after the first channel
  reaches `Running`. When the trusted controller-completion adapter calls
  `AcknowledgeJobCompletionAsync`, the supervisor records the verified
  completion and then validates/preflights/starts the next channel with a new
  safety snapshot.
- Safety blocks, Start failures, Stop, and Fault disarm the continuation.
  Preflight/Start failures leave the package `Blocked` until an operator retries
  through the same guarded path. Continuation is deliberately not persisted
  across a sender restart, so a reboot cannot resume motion from stale
  preflight evidence.
- `SenderPackageSummary` exposes `autoPrintArmed` and
  `autoPrintBlockedReason`. The touch Run and desktop Jobs queue cards render
  **Upload only**, **Auto-print armed**, or **Auto-print blocked** notes so the
  operator can see which execution path the package is following.
- The sender core uses shared validation/preflight/start helpers so explicit
  job actions and automatic queue continuation enforce the same checks and
  state transitions.

## Verification

- `dotnet build ConverterV2.slnx --no-restore`: succeeded with 0 warnings and
  0 errors.
- `dotnet test --solution ConverterV2.slnx --no-build -c Debug`: **425/425**
  passed. New coverage includes:
  - complete automatic Y → C → M → K starts and final Past prints entry;
  - upload-only does not arm C after Y completes;
  - unsafe initial Y and unsafe auto-advance preflight block without motion;
    restoring safety and retrying resumes at the correct channel;
  - non-head package print attempts are rejected;
  - manual Running has no automatic continuation;
  - a Stopped channel can be revalidated and restarted through a new guarded
    print request;
  - leased package-print client request and real loopback service failure
    mapping;
  - dropdown command gating and emitted Upload only/Upload and print intent for
    both workflows.
- HMI syntax checks and both Node smoke suites passed with fixtures covering
  Upload-only, armed auto-print, and blocked auto-print queue cards.
- Sender OTA release `13a49f33-dirty-20261217193816` installed and is active
  on RPI4-HMI in mock/fail-closed mode. An authenticated probe of the new
  package-print route without a lease returned `409`, confirming the live route
  and owner-lease gate.
- The live touch `app.js` was patched incrementally rather than replaced,
  preserving its separate `screenOffMinutes` display-power code while adding
  `queueExecutionNote`. Current queue CSS and desktop JS/CSS were installed;
  sender and HMI services remain active and the HMI serves the updated files.
- Converter V2 was rebuilt and the updated `ConverterV2.Host.exe` launched
  successfully with its responsive main window for live UI inspection.
- `git diff --check`: passed.

## Struggles and rejected approaches

- Starting Y, C, M, and K together was rejected because only one job can own
  the controller and each later channel needs fresh safety evidence.
- Client-only orchestration was rejected because it would end after Y with no
  trusted component available to continue after a later controller completion.
- Persisting automatic continuation across sender restart was rejected because
  it could resume physical motion from stale preflight authority. Restart
  remains fail-closed and requires an explicit retry.

## Risks and follow-up

- The deployed mock transport still has `hasHardwareAuthority=false` and no
  controller-completion adapter. **Upload and print** is therefore visible but
  disabled in live mock mode; Upload only remains usable.
- The real controller-completion adapter must call the existing
  `AcknowledgeJobCompletionAsync` evidence boundary. Once connected, the core
  continuation path exercised by tests can advance the full package.
- Automatic continuation state is process-local by design. A sender restart
  mid-package leaves the queue interrupted/blocked for operator review rather
  than resuming automatically.

## Files

- `v2/src/ConverterV2.Host/ViewModels/DeviceSendChoice.cs`,
  `MainViewModel.cs`, `MainWindow.xaml`, and `MainWindow.xaml.cs`: dropdown,
  workflow/intent gating, labels, and operation dispatch.
- `v2/src/ConverterV2.Sender.Client/SenderClientContracts.cs` and
  `HttpSenderApiClient.cs`: leased `PrintPackageAsync`.
- `v2/src/ConverterV2.Sender.Core/SenderSupervisor.cs`,
  `SenderSupervisor.Safety.cs`: safety-gated YCMK start/continuation,
  completion-driven advance, block/retry, Stop/Fault disarm, and process-local
  continuation.
- `v2/src/ConverterV2.Sender.Service/Program.cs`: package print route.
- `hmi/app.js`, `hmi/desktop/desktop.js`, `hmi/styles.css`,
  `hmi/theta-turnstone-theme.css`, `hmi/desktop/desktop.css`, and HMI smoke
  suites: visible Upload-only/armed/blocked execution notes.
- `v2/tests/ConverterV2.Tests/WorkQueueTests.cs`,
  `SenderMainViewModelTests.cs`, `SenderApiClientTests.cs`, and
  `SenderApiClientProcessTests.cs`: queue lifecycle, safety, UI command, client,
  and process coverage.
- `software/README.md`, `v2/README.md`,
  `docs/integration/INTERFACES.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, sender client/service READMEs,
  `hmi/README.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior, interface, status, and
  safety boundaries.
