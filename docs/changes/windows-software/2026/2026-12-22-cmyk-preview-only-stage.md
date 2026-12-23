---
id: WSW-20261222-022
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/tests/ConverterV2.Tests/CmykWorkspaceTests.cs
tags:
  - converter-v2
  - cmyk
  - preview
  - workflow
  - gpu
  - wpf
related:
  - WSW-20261222-020
  - ADR-101
---

# Make CMYK Preview only enter the Preview stage

## Summary

Choosing **Preview only** while CMYK is active now switches to the top-level
**Preview** stage, keeps the four-ink screened GPU view visible, and refreshes
the screen preview. The CMYK process and feature sidebars remain available with
`PREVIEW / PROCESS` and `PREVIEW / CMYK` headings; generic single-artwork
playback/plan panels stay hidden for CMYK.

## Reason

CMYK preview generation was already live inside Prepare, so the menu command
raised another preview request and finished without an obvious visual change.
The operator expected **Preview only** to open Preview as it does for Convert.
The view-model regression reproduced the defect: the preview request fired,
but `SelectedStage` remained `Prepare`.

## Implementation

- `PreviewAction` now sets `SelectedStage = Preview` before executing the CMYK
  preview command. The top Preview tab uses the same stage path.
- Added `IsCmykPreviewSurface` (`CMYK selected && not Device`) to drive the
  screened viewport, source-image fallback, publication/preview status, and
  both CMYK sidebars in Prepare and Preview. `IsCmykStage` remains the
  Prepare-only feature classification.
- Added `IsSingleArtworkPreviewStage` for the generic motion-review panels so
  they do not overlap CMYK. Stage-specific CMYK headings describe the active
  view.
- MainWindow applies the cached/generated CMYK GPU scene whenever
  `IsCmykPreviewSurface` is active, including after `Preview only` regenerates
  the snapshot.

## Verification

- Regression-first proof:
  `Preview_only_action_enters_preview_stage_for_cmyk` failed before the fix
  with `Expected: Preview`, `Actual: Prepare`.
- After the fix, the test asserts Preview stage, non-Prepare state,
  `IsCmykPreviewSurface=true`, generic preview panels disabled, and one
  regenerated CMYK preview request.
- Release build completed with zero warnings and zero errors; the full Release
  suite passed **513/513**. A Debug full run hit one unrelated existing
  grblHAL streaming-process timeout; the focused CMYK test and final Release
  run were clean.
- Live WPF verification loaded `001-leaf-1.png`, opened **More actions**, and
  clicked **Preview only**. The top Preview tab became active, `PREVIEW / CMYK`
  appeared in the right sidebar, and the screened four-ink GPU preview remained
  visible.

## Struggles and rejected approaches

- Merely forcing a second regenerated preview was rejected because the user
  was already looking at the live Generate workspace and saw no transition.
- Making `IsCmykStage` true during Preview was rejected because that flag
  represents the Prepare-only feature semantics and would collide with generic
  Preview panels. A separate preview-surface predicate preserves both models.
- Switching to Preview without applying the CMYK GPU scene was rejected; the
  existing stage property handler would otherwise restore the single-artwork
  source scene.

## Risks and follow-up

- No CMYK screen calculation, separation, export, G-code, safety gate, or
  hardware behavior changed.
- Preview stage deliberately retains CMYK settings rather than showing the
  single-artwork Motion review playback card; CMYK generation remains the
  audited output path.

## Files

- `MainViewModel.cs`: CMYK preview-surface state, Preview-stage transition, and
  stage-specific headings.
- `MainWindow.xaml`: viewport/sidebar binding and generic Preview-panel
  separation.
- `MainWindow.xaml.cs`: CMYK scene application during Prepare and Preview.
- `CmykWorkspaceTests.cs`: red-to-green Preview-only regression.
- `v2/README.md` and `docs/project/ENGINEERING_LOG.md`: current behavior and
  verification record.
