# ADR-068: Keep workflow stages separate from preparation tools

- Status: accepted
- Date: 2026-12-14
- Related: ADR-020, ADR-038, ADR-063, ADR-067

## Context

The first Converter V2 shell placed CMYK in the top horizontal navigation as a
stage between Prepare and Preview. That conflated two different concepts:

- workflow stages describe where the operator is in the job lifecycle;
- converter features/tools describe which generator transforms the artwork.

In the Python application, CMYK is a feature in the tools dashboard alongside
Picture2Plotter and the other generator families. Making CMYK a peer of
Prepare and Preview also implied that Preview could not be reached naturally
until the operator passed through the optional CMYK stage.

## Decision

Keep top-level workflow navigation limited to:

```text
Prepare -> Preview -> Device
```

Move feature selection inside Prepare:

- Add `PreparationToolCatalog` with available **Convert** and **CMYK** tools,
  plus disabled planned entries for **Picture2Plotter**, **Plotterfun**, and
  the rest of the generator migration surface.
- Model the active preparation feature in `MainViewModel` separately from the
  workflow stage. `OpenCmykCommand` selects CMYK while leaving
  `WorkflowStage` at `Prepare`.
- Show a **Converter feature** selector at the top of the Prepare settings
  pane. Disabled planned entries remain visible with status and tooltip
  context; they cannot be selected.
- Keep the Prepare tab selected for both Convert and CMYK. Returning from
  Preview preserves the selected preparation tool.
- Keep live four-ink screening inside the CMYK preparation tool. The Preview
  stage remains the saved-G-code readback/playback and plan-review stage.
- Update scene selection on `IsCmykStage` changes so switching tools restores
  the source raster/GPU scene without requiring a workflow-stage change.

This supersedes only the top-level navigation placement in ADR-063. The native
CMYK workspace, export, preview, registration, and publication contracts remain
in force.

## Consequences

- The top bar now matches the real stages of preparing, reviewing, and sending
  a job.
- CMYK is discoverable beside the other converter features instead of looking
  like a mandatory lifecycle phase.
- Planned features are visible without pretending they are executable; every
  non-Convert/non-CMYK item remains disabled until migrated.
- The roadmap records planned-motion playback as an explicit completed Preview
  item and keeps full preview/renderer fidelity as the remaining open Preview
  task.

## Verification

Debug and Release builds pass with zero warnings or errors; the complete .NET
suite passes `294/294`. Tests assert that `WorkflowStage` contains only
Prepare, Preview, and Device; that CMYK opens inside Prepare; that Preview and
Prepare navigation preserves the tool; and that CMYK appears beside disabled
Picture2Plotter, Plotterfun, and future generator entries.

Interactive WPF inspection confirmed the three top tabs, Convert and CMYK as
available selector entries, disabled planned features, the
`WORKFLOW / Prepare / CMYK` breadcrumb, the CMYK pane inside Prepare, and
preservation of CMYK when visiting Preview and returning to Prepare. The
runtime render probe passed on AMD Radeon 880M / OpenGL 4.6 with a complete
framebuffer and `NoError`.
