---
id: HW-20261229-008
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: verified
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - integrated-bed
  - 3mf
  - recovery
  - first-release
related:
  - HW-20261229-001
---

# Preserve the owner-selected first face-down integrated bed 3MF

## Summary

Recovered the exact first integrated plotter-bed 3MF from commit `b208072e`
and preserved it under a separate, unmistakable filename:

`plotter-bed-apriltag-two-color-first-face-down.3mf`

This is the original pre-flipped bed with the white AprilTags, 15-inch paper
guide and portrait/landscape guides embedded flush in the black bed surface.

The owner explicitly identified this as the version they want after later
mesh-roundness/slicing experiments changed the artifact multiple times.

## Reason

The stable output filename was overwritten by later mesh investigations. The
original release remained recoverable from Git history, so it was restored
byte-for-byte rather than regenerated with a changed toolchain or tessellation.

## Implementation

- Extracted the original blob from commit `b208072e` using `git archive`.
- Saved it under the new versioned filename above; the current experimental
  output filename remains separate.
- Did not regenerate, simplify, Boolean-union, reorient or alter the recovered
  file.
- Added its exact byte length and SHA-256 checks to the integrated-bed tests.
- Documented the owner-selected original in the integrated-bed file list.

## Verification

- Size: `4,281,267` bytes.
- SHA-256:
  `67d48df3b9acf803c7848436ddf0442514bf836031d7e4e52c27cf04d5d9e1d5`.
- ZIP integrity: passed; `3D/3dmodel.model` present.
- Original layout provenance: pre-flipped for build plate, white
  `Z=0.00-0.20 mm`, black body through `Z=15.27 mm`, total bed thickness
  unchanged.
- Original exact BRep closure: `-0.000002567 mm³`; original tag/guide
  boundary values remain as recorded by `HW-20261229-001`.

## Risks and follow-up

- The recovered file is the original dense tessellation. It is preserved
  because the owner selected it; later changes to the separate experimental
  mesh do not imply that this recovered version acquired those changes.
- The original archive is immutable evidence. Further mesh work must use
  another filename and must not overwrite it.

## Files

- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-first-face-down.3mf`.
- `tools/tests/test_integrated_bed.py`.
- `camera-inspection/fiducial-ring/integrated-bed/README.md`.
