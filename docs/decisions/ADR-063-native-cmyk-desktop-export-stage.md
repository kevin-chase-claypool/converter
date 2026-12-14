# ADR-063: Add a native CMYK desktop export stage

- Status: accepted; top-level stage placement superseded by ADR-068
- Superseded by: ADR-068 (navigation placement only)
- Date: 2026-12-14
- Related: ADR-016, ADR-020, ADR-037, ADR-056, ADR-061, ADR-062

## Context

Converter V2 had complete native CMYK preparation, screening, fixed-angle
generation, shared rotating-A generation, registration audit, and transactional
four-file publication behind tests and library APIs. The WPF host exposed only
the single-SVG workflow, so an operator could not produce a native CMYK set or
run the pending physical overlay check from the desktop application.

The full Python CMYK tuner has many advanced controls and a live four-ink
preview. Reproducing all of them before exposing any native path would delay
the first useful operator workflow and keep physical validation blocked.

## Decision

Add a dedicated `CMYK` workflow stage between `Prepare` and `Preview`.

- The stage accepts one common raster image and shows an in-memory source
  preview.
- It exposes the eleven production screen styles, shared rotating-A or fixed
  parked-angle motion, raw or row-locked compensation, page geometry, margin,
  screen spacing, pen width, resolution, seed, and row-locked compensation.
- Production Wave styles force fixed parked angles in the UI, preserving
  ADR-016.
- `CmykWorkspaceExportService` owns the bounded desktop orchestration: image
  preparation, typed profile derivation, native screening/planning, internal
  audit, transactional publication, and result formatting.
- The host runs export work off the UI thread, reports failures without
  partially replacing files, and exposes the output folder after success.
- The stage has no sender, upload, homing, registration, or motion authority.
- Advanced separation, image, per-ink, Wave tuning, and four-ink screen
  previews remain future workspace work rather than being silently emulated.

## Consequences

- Operators can now generate the four audited files needed for physical
  overlay validation from the Windows desktop application.
- The native backend and GUI agree on Wave's fixed-angle exception and on the
  shared-A/fixed-angle publication contracts.
- The first workspace deliberately exposes production defaults for advanced
  controls not yet shown. Those controls need explicit typed UI rather than
  hidden Python round-tripping.
- A physical four-pen sheet after one `G65 P113` is still required and has not
  been performed by this decision.

## Verification

Workspace tests cover stage navigation, Wave-driven fixed-angle selection,
numeric validation, command gating, shared-A publication, fixed-angle Wave
publication, cancellation, and output evidence. The WPF runtime render-probe
passes with an AMD Radeon 880M / OpenGL 4.6 context. The complete .NET suite
passes `279/279`.
