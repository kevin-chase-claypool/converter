# ADR-071: Report CMYK export stages and cancel before publication commit

- Status: accepted
- Date: 2026-12-14
- Related: ADR-020, ADR-063, ADR-068, ADR-070

## Context

The native CMYK desktop export already ran off the UI thread and accepted a
cancellation token, but the WPF workspace showed a generic busy message with
no Cancel action. Long tone preparation, four-channel screening and planning,
audits, and staged publication could not be distinguished by the operator.

## Decision

Add optional progress reporting to the fixed-angle generator, shared-A
generator, and transactional set publisher. Each reports named
`PlanningProgress` checkpoints for the work it performs:

- fixed-angle: screening and planning each ink in C/M/Y/K order, then internal
  audit;
- shared-A: screening all four inks, scheduling the shared trajectory,
  planning each ink, then internal audit;
- publisher: publication audit, staged program and manifest writes, commit,
  and published completion.

`CmykWorkspaceExportService.Export` maps those checkpoints into a monotonic
zero-to-one `CmykWorkspaceExportProgress` stream that also includes export
validation and image preparation/separation. The WPF workspace binds the
current stage and fraction to the publication card.

The workspace exposes **Cancel export** only while an export is active. The
command immediately enters a non-repeatable cancelling state and cancels a
per-export token linked to the window lifetime. Image preparation, screening,
planning, auditing, and staged writes observe that token. The publisher checks
for cancellation before the atomic commit; once commit begins it completes so
the four programs and manifest are never partially replaced.

Successful, failed, and cancelled exports clear the busy state. Cancellation
does not count as a failure and reports that no new CMYK programs were
published and existing output files remain unchanged.

## Consequences

- Operators can identify whether the converter is preparing tones, screening
  or planning a named ink, scheduling shared-A motion, auditing, publishing,
  or committing.
- A cancel requested during preparation, generation, auditing, or staging
  stops before publication and removes transaction temporary directories.
- A cancel request during the final commit does not interrupt the atomic file
  swap; the completed publication is reported normally.
- Progress callbacks are optional, so native generator and publisher callers
  that need no UI reporting keep the same generated output and behavior.
- The export still has no sender, upload, homing, registration, or motion
  authority.

## Verification

Tests cover monotonic stage ordering for both shared-A and fixed-angle export,
per-channel screening/planning labels, publication stages, ViewModel progress
and Cancel command gating, and cancellation during publisher staging. The
mid-publication cancellation test pre-populates an existing five-file set and
verifies that cancellation preserves every file and removes staging
artifacts.

Interactive WPF inspection showed the progress bar and current stage during a
running TSP export, exposed **Cancel export**, and confirmed the cancelled
state left no output set in the selected directory. Debug and Release builds
pass with zero warnings or errors; the complete .NET suite passes `303/303`.
The runtime render probe passed on AMD Radeon 880M / OpenGL 4.6 with a complete
framebuffer and `NoError`.
