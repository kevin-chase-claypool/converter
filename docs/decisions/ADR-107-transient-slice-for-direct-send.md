# ADR-107: Use a transient slice for direct Convert sending

- Status: accepted
- Date: 2026-12-22
- Related: ADR-022, ADR-038, ADR-103

## Context

Converter V2 already presented OrcaSlicer-style Prepare, Preview, and Device
stages and the same split send actions, but Convert still required **Plan
G-code...** to select a local output path before either send action became
available. That save dialog was an export workflow placed in front of printing.
OrcaSlicer slices into an internal job and lets the operator send it without
first choosing where to keep a G-code file.

The authoritative native and Python planners accept an output path, and saved
G-code is also read back into `MotionProgram` for preview playback. Removing
the save dialog therefore cannot remove exact planning or turn the fast,
nominal preview into the machine output.

## Decision

- Convert's primary output action is **Slice plate**. It runs the same
  capability-routed authoritative planner and settings profile as an export.
- `TransientGcodePlanner` receives the backend's file output only in a unique
  OS-temporary directory, rejects empty or invalid UTF-8 output, reads the
  exact executable text and shared motion model back, and removes the directory
  before returning the transient plan.
- The host retains that strict UTF-8 G-code text in memory for the current
  source and settings. `HasTransientSlice` is separate from the retained
  `HasPlannedJob`/`GcodePath` export record, so the UI never claims that a local
  file was saved.
- `SenderJobUploadPlan.FromGCode` hashes and uploads the in-memory UTF-8 text
  with the same name/profile/idempotency rules and byte limit as a retained
  file upload. Sender validation, owner lease, Preflight, hardware authority,
  fresh safety evidence, and controller ownership are unchanged.
- A slice records the active planner-settings fingerprint. Source replacement,
  a settings-fingerprint change, a stale in-flight completion, or a new slice
  invalidates the previous upload eligibility before sending.
- **Export G-code...** remains an explicit optional action for a retained local
  file. Existing retained jobs can still upload by path. CMYK keeps its
  audited four-program publication and package workflow.

## Consequences

- Convert sending is two deliberate clicks, **Slice plate** then **Send to
  printer** or **Send and print**, without a save dialog. The optional export
  is no longer part of the print path.
- The sender receives exactly the bytes produced by the authoritative planner;
  no second planning implementation or controller transport is introduced.
- Temporary storage can still appear under the OS temporary directory while a
  backend is running, but no user-selected or retained G-code file exists after
  slice completion. The OS and process retain the normal temporary-file trust
  boundary.
- An in-memory slice lasts only for the current host session and source/settings
  identity. Closing the app or changing settings requires slicing again;
  retaining reusable output for later sessions remains the explicit export
  workflow.

## Verification

- `TransientGcodePlanner` tests verify exact text and motion return after the
  backend output and its directory are removed.
- Sender upload-plan tests verify direct in-memory UTF-8 hashing and identity
  without an input file.
- View-model/workflow tests verify Slice/Preview/Export dispatch, upload
  eligibility without `GcodePath`, invalidation after settings changes, and
  rejection of a slice completed against stale settings.
- The .NET suite passes **499/499** in Debug; Release build/test and the live
  WPF check are recorded in the accompanying change note.
