# Converter V2 Sender Client

Typed Windows client for the authenticated Pi sender API.

## Configuration

```text
CONVERTER_V2_SENDER_TOKEN=<required bearer token>
CONVERTER_V2_SENDER_URL=http://127.0.0.1:8767
CONVERTER_V2_SENDER_PROFILE_ID=converter-v2-python-bridge
```

The bearer token is read from the Windows user environment and is not rendered
or stored by the client. The default URL assumes an SSH local forward; a
Tailscale Serve URL may be configured once that route exists.
The interactive Host performs the read-only sender check automatically at
startup when the token is configured; the typed client remains stateless about
when callers retry.

## Boundary

- `HttpSenderApiClient` owns authentication, the owner lease, typed responses,
  exact UTF-8 upload identity, Preflight, lifecycle, diagnostics, storage
  integrity, and support-bundle calls. It also reads controller settings and
  runtime capabilities and sends job-scoped feed override, immediate pause,
  P115-boundary `PauseActiveJobAfterStrokeAsync`, resume, and stop without an
  owner lease.
- `HomeAndRegisterAsync` and `PenUpAndParkAsync` send the two guarded
  controller commissioning routes with the owner lease and exact confirmation
  headers. They use a 12-minute request timeout so P113's roughly three-minute
  registration macro is not cut off by the normal 20-second client timeout.
- `SenderPackageUploadPlan.FromFilesAsync` reads four strict-UTF-8 programs in
  canonical Y→C→M→K order, hashes each file, and builds one package upload.
  Plans carry `SenderPackagePenChangeMode` (`Automatic` default, `Manual`
  selected by Converter V2's device checkbox), which is part of package
  identity and survives reprint. `UploadPackageAsync` sends the package with
  the owner lease and returns the queued package; `PrintPackageAsync` starts
  or, for `AwaitingPenChange`, confirms the next incomplete FIFO-head channel.
  Automatic packages keep advancing after verified completion; manual packages
  pause for the singular Cyan, Magenta, then Black prompt. `GetWorkQueueAsync`
  reads per-program duration/line metadata, pen-change mode, queue, and last-10
  history.
- `SenderWorkflowActions` enforces action ordering and the workflow gate.
- Idempotent upload retries are state-aware: existing `Validated`/`Ready`
  identities are not validated again. Combined Upload + Start resumes
  `Validated` through fresh Preflight and starts `Ready` only through the
  sender, which rechecks fresh safety evidence before motion.
- `SenderJobUploadPlan.FromGCode` accepts the active slice directly from memory;
  `FromFileAsync` remains the retained-export path. Both produce the same
  strict UTF-8 content, SHA-256, idempotency identity, and size limit.
- Upload requires a current retained export or in-memory slice, authenticated
  sender, and matching profile.
- Start requires sender hardware authority and fresh Ready safety.
- Combined Upload + Start always performs a new upload, validation, and
  Preflight before calling Start.
- Persistent controller-setting writes are not implemented.

The client never opens the RP23CNC connection and cannot create motion
authority. The deployed Sender may use the real grblHAL transport while
remaining authority/evidence gated.

Diagnostics and support bundles are authenticated read-only calls. Support
bundles exclude raw G-code and bearer/lease secrets. Token rotation remains a
separate root maintenance command.
