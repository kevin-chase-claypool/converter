# ADR-066: Expose native CMYK per-ink pen offsets

- Status: accepted
- Date: 2026-12-14
- Related: ADR-016, ADR-052, ADR-056, ADR-062, ADR-064, ADR-065
- Refined by: ADR-070 (measured alignment import)

## Context

The native fixed-angle and shared rotating-A CMYK generators already apply one
absolute paper-space XY offset per ink to both artwork marks and registration
crosses. The registration auditor verifies that offset from the saved
G-code. The desktop workspace did not expose those values, so physical
alignment corrections found from a printed overlay could not be entered in the
native workflow.

The live four-ink preview also showed unshifted screen geometry and crosses.
Without applying the same offsets, an operator could not judge whether a
correction brought the four inks and registration marks into alignment.

## Decision

Add `CmykWorkspaceRegistrationSettings` to the common workspace settings:

- Each C/M/Y/K ink has a finite `CmykWorkspacePenOffset(Xmm, Ymm)` in paper
  millimetres, bounded to +/-20 mm to match the established tuner range.
- One `CreatePenOffsets` mapper feeds fixed-angle and shared-A native options.
  `CmykPenOffsets.Resolve` centralizes validation, channel defaults, and array
  copies for both generators and the preview generator.
- `CmykScreenPreviewGenerator` translates both screened marks and shared
  registration-cross arms by the same per-channel offset. The offset is
  applied after screening and preview capping, so counts and geometry remain
  deterministic.
- The WPF workspace adds a compact four-row X/Y offset expander with
  paper-space direction guidance. Changes debounce and refresh the preview;
  invalid or out-of-range values restore the source raster with a message.
- Offsets remain operator-entered corrections. P100 remains the physical
  registration owner, and no controller or automated measurement authority is
  added.

## Consequences

- Operators can enter measured per-pen corrections and see their effect in
  the live preview before publishing the four audited programs.
- Fixed-angle, shared-A, preview, G-code registration comments, and manifest
  audit evidence share one offset interpretation.
- The preview now includes paper-space pen offsets but still omits final bed
  rotation and compensation transforms; it remains non-authoritative.
- Persisted preset round-trip, export progress/cancellation, an automated
  measured-offset helper, custom ink profiles, sharpening/k-only cleanup, ICC
  management, and physical four-pen overlay validation remain open.

## Verification

Debug and Release builds pass with zero warnings or errors; the complete .NET
suite passes `288/288`. Tests map all eight offset fields, reject values above
the limit, translate every preview mark and registration-cross point by the
configured channel offset, and verify fixed/shared G-code contains the mapped
per-ink offset.

Interactive WPF inspection with `001-leaf-1.png` confirmed the expander layout,
a `+5 mm` cyan X offset visibly moved cyan marks and cyan registration crosses
relative to the other inks, and `+21 mm` restored the source image with a
validation message. The runtime render probe passed on AMD Radeon 880M /
OpenGL 4.6 with a complete framebuffer and `NoError`.
