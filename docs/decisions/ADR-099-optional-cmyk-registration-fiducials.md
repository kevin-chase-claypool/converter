# ADR-099: Make CMYK corner registration fiducials optional in Converter V2

- Status: accepted and implemented
- Date: 2026-12-15
- Amends: ADR-013, ADR-098
- Related: ADR-016, ADR-095

## Context

Converter V2 always emitted four corner registration crosses per CMYK ink and
made their pointwise recovery a mandatory release gate. The operator needs to
turn those fiducials off for ordinary production plots where the corner marks
would be unwanted ink.

Removing registration marks changes the evidence available at publication.
Identity, paper frame, reach, row-locked compensation, and motion guards can
still be checked, but pen offset, rotation, scale, and center residuals cannot
be recovered without identifiable geometry.

## Decision

- Add a **Corner registration fiducials (all inks)** checkbox to the Converter
  V2 CMYK workspace, starting unchecked.
- Change only that workspace checkbox's initial state. Keep the existing
  `CmykWorkspaceSettings` property, native generator, preview API, and audit
  option defaults unchanged; the workspace passes its explicit checkbox state
  to them.
- Propagate the setting into live preview and both the exported program layout
  and preset files.
- When disabled, omit all four registration crosses from every ink preview and
  G-code program.
- Continue the identity, fixed-tilt, row-lock, reach, and motion checks.
- Mark the registration audit as `evaluated: false` with status
  `not_evaluated`. Do not claim registration passed; the manifest explicitly
  says `registration fiducials disabled; physical registration unverified`.
- Keep the full corner-cross audit mandatory whenever fiducials are enabled.

## Consequences

- Workspace exports produce clean plots without unwanted corner ink by default,
  or can opt in to the existing registration-cross evidence.
- Default no-fiducial sets are identifiable and motion-audited, but their
  alignment must be trusted from P100 and the unchanged physical setup rather
  than measured from emitted crosses.
- Checking the checkbox restores the existing registration gate and manifest
  evidence.

## Verification

- Fixed-angle generation without fiducials contains no registration comments,
  passes identity and motion checks, and reports registration `Evaluated=false`.
- Preview comparison verifies that disabling removes exactly 32 corner marks
  across four inks (eight arms per ink) and does not change screen marks.
- Workspace request tests verify that the checkbox starts unchecked and
  propagates its state explicitly. Export and preset tests verify unverified
  manifest status and round-trip behavior.
- Debug and Release suites pass `400/400` with zero build warnings or errors.

## Related records

- `WSW-20261215-014`
- ADR-013
- ADR-016
- ADR-098
