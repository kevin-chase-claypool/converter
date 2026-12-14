---
id: WSW-20261214-015
date: 2026-12-14
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - wpf-host
  - cmyk
  - export
  - cancellation
  - tests
tags:
  - converter-v2
  - gui
  - wpf
  - cmyk
  - export
  - progress
  - cancellation
  - transactional-publication
  - tests
related:
  - ADR-020
  - ADR-063
  - ADR-068
  - ADR-071
  - WSW-20261214-007
---

# Add per-stage CMYK export progress and cancellation

## Summary

The Prepare-stage CMYK workspace now reports named export stages with a
monotonic progress bar and exposes an explicit **Cancel export** control while
generation is running. Cancellation stops before the atomic publication commit
and leaves existing output files unchanged.

## Reason

Native CMYK export can spend noticeable time preparing a high-resolution
image, screening and planning four inks, auditing the set, and staging files.
The workspace previously showed only a generic busy message and offered no
operator cancel action, so progress and safe stopping were invisible.

## Implementation

- Added optional `PlanningProgress` reporting to the fixed-angle generator,
  shared-A generator, and `CmykSetPublisher`.
- Fixed-angle export reports screening and planning for C/M/Y/K in sequence;
  shared-A export reports four screenings, shared trajectory scheduling, four
  channel plans, and both internal and publication audits.
- Added `CmykWorkspaceExportProgress` stage/fraction mapping across validation,
  image preparation/separation, native generation, audit, staged writes, and
  commit.
- Added workspace progress state, command gating, and **Cancel export** in the
  publication card. The command changes to **Cancelling...** and disables
  repeated requests until the worker exits.
- Added a per-export cancellation source linked to window lifetime. Main-window
  close and the Cancel command both cancel preparation, generation, auditing,
  and staged publication work.
- Preserved the atomic commit boundary: cancellation is checked before commit,
  while a commit already underway completes its four-program plus manifest
  swap.
- Distinguished cancellation from failure in the publication status and
  retained `Open output folder` gating based on a current successful result.

## Verification

- Debug and Release builds: zero warnings and zero errors.
- Complete xUnit v3/MTP suite: `303/303` passed.
- Tests verify monotonic ordered progress for shared-A and fixed-angle modes,
  all per-ink screening and planning stages, both audit phases, staged
  publication, ViewModel command gating, and the non-repeatable cancelling
  state.
- Mid-publication cancellation preserves a pre-existing four-program plus
  manifest set byte-for-byte and removes transaction staging/backup
  directories.
- Interactive WPF inspection showed `Preparing tones and CMYK separation`,
  `Screening Magenta ink`, a moving progress bar, and **Cancel export** during
  a running TSP export. Clicking Cancel produced `CMYK generation cancelled.`
  and no output set was created.
- WPF runtime render probe: AMD Radeon 880M, OpenGL 4.6, complete framebuffer,
  RGBA `31,199,235,255`, and `NoError`.

## Struggles and rejected approaches

- Treating cancellation as an ordinary generation failure was rejected
  because it obscured the safe, non-error outcome and left no operator-facing
  confirmation that files were unchanged.
- Passing cancellation through the commit loop was rejected. A partially
  swapped set would violate the transactional publication contract; commit is
  therefore the non-interruptible atomic boundary.
- Reporting one flat busy state for the full export was rejected because it
  could not show whether the work was in image separation, a specific ink,
  shared-A scheduling, audit, or file publication.

## Risks and follow-up

- Native screening and planning work within a single ink still report only at
  channel-stage boundaries; sub-channel progress would require deeper screen
  generator instrumentation.
- Custom ink transmittance profiles, sharpening/k-only neutral cleanup, ICC
  color management, and physical four-pen overlay validation remain open.

## Files

- `v2/src/ConverterV2.Host/Services/CmykWorkspaceExportService.cs`: overall
  stage mapping and progress contract.
- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`,
  `CmykSharedAGCodeGenerator.cs`, and `CmykSetPublisher.cs`: optional native
  progress checkpoints and cancellation guard before publication.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: progress,
  cancelling state, and commands.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `.xaml.cs`: progress bar,
  Cancel control, per-export token, and cancellation outcome.
- `v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs`: stage-order, control
  gating, and publication-preservation tests.
- `docs/decisions/ADR-071-cmyk-export-progress-and-cancellation.md`: decision.
- Workflow, roadmap, README, test-plan, architecture, documentation-map, and
  engineering-log updates.
