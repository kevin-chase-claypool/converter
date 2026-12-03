---
id: WSW-20261203-001
date: 2026-12-03
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/generator_tabs/cmyk_tab.py
  - software/converter_core/layer_set.py
  - software/converter_core/gcode.py
  - software/converter_core/settings.py
  - software/tests/test_cmyk_tab.py
  - tools/check_cmyk_wave_spacing.py
  - software/README.md
tags:
  - cmyk
  - shared-a
  - a-axis
  - registration
  - four-file-output
related:
  - ADR-016
  - ADR-013
  - WSW-20261202-001
---

# Share one A trajectory across CMYK ink files

## Summary

The Photo-based CMYK save path now plans one coordinate-addressable A
trajectory for its Cyan, Magenta, Yellow, and Black programs. A page coordinate
receives the same commanded bed angle in every selected ink file instead of
each screen angle seeding a separate bed plan.

## Reason

The four CMYK files already shared a page center and G54 frame, but they could
still start near different A values. The existing sample set showed first
drawing headings around `A-4.4`, `A-149.0`, `A0`, and `A-37.7` motor degrees.
That is the same set-level failure diagnosed and fixed for the four external
SVG layers: shared placement does not define a shared bed path.

## Implementation

`layer_set.py` now exposes the shared-trajectory constructor used by both the
four-SVG importer and CMYK. `cmyk_tab.py` evaluates the four screened layer
SVGs together, selects one least-demanding
non-stationary trajectory, and samples it by paper X while planning each ink.

Per-ink screen angles and row-locked bed-compensation projections remain in
effect because they define screen geometry and the compatible correction
field. They no longer choose independent A schedules. Every program records
the same `shared-a-<fingerprint>` identity and `shared A trajectory` motion
label. `gcode.py` applies the schedule's interpolation-step limit to Wave-row
emission as well.

CMYK set manifests advance from version 6 to version 7. They record the shared
identity plus trajectory fingerprint, peak, travel, maximum step, and angle.
The Wave checker requires those fields and the matching A-schedule identity in
every emitted file.

## Verification

- Focused CMYK shared-A regression confirms one identity in all four results,
  one common schedule sample at the same paper coordinate, and matching
  G-code headers.
- Existing CMYK row-lock, Wave geometry, program identity, and spacing-checker
  suites pass.
- A headless run through the real MainWindow and CMYK worker produced
  `shared-a-597dc4ac571a` for all four files. Each file passed
  `tools/check_gcode_motion.py --strict`.
- Lower A bounds differed by only `1.19` motor degrees and upper bounds by
  `3.91` degrees across the four files, with no per-ink schedule outlier.
- The complete converter suite passes `754` tests with one expected OpenGL
  context skip.
- Documentation indexes rebuild and validate.

## Struggles and rejected approaches

Sharing only the page frame was already rejected by ADR-016 and does not
constrain A. Reusing the existing per-ink Wave row schedules would leave four
different commanded trajectories. Forcing XY-only output would share the bed
but discard the requested rotating-bed workflow.

The first regression compared emitted machine X directly. That mixed rotated
machine coordinates with bed coordinates and produced a false mismatch, which
reproduced the coordinate-space lesson from the prior Picture2Plotter fix. The
final test compares schedule samples in the common paper frame.

## Risks and follow-up

This is software-coordinate evidence. It does not prove the physical pen tips,
bed following, paper stability, or wet-ink interaction align. A fresh
four-color overlay after one HOME + REGISTER remains the acceptance test.
Existing per-image recipes can still make a fixed-baseline screen fail its
uniform-grid check before A planning; that pre-existing geometry gate remains
authoritative and reports its own error.

## Files

- `software/generator_tabs/cmyk_tab.py`: shared CMYK planning, identity checks,
  and version-7 manifest evidence.
- `software/converter_core/layer_set.py`: reusable shared-A constructor.
- `software/converter_core/gcode.py`: shared-schedule Wave interpolation bound.
- `software/converter_core/settings.py`: current A-identity documentation.
- `software/tests/test_cmyk_tab.py`: real CMYK shared-schedule regression.
- `tools/check_cmyk_wave_spacing.py`: version-7 identity verification.
- `software/README.md`: operator behavior and manifest/checker contract.
- `docs/integration/INTERFACES.md`: cross-subsystem G-code contract.
- `docs/decisions/ADR-016-shared-a-trajectory-layer-sets.md`: CMYK extension.
- `docs/project/ROADMAP.md`: current milestone status.
