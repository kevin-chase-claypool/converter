# ADR-065: Expose native CMYK image preparation and separation controls

- Status: accepted
- Date: 2026-12-14
- Related: ADR-037, ADR-053, ADR-054, ADR-063, ADR-064

## Context

Converter V2 already implemented raster preparation, tone processing, and
composite-aware CMYK separation in `ConverterV2.NativePlanning`. The desktop
workspace accepted only page geometry and resolution, so operators could not
tune tonal range or ink balance before screening and exporting.

The native preparation and separation options are also used by the Python
workflow. Exposing them requires one typed desktop contract that preserves
native units and sends identical options to the live preview and exported
programs. It must not silently imply support for still-unimplemented features
such as ICC management, sharpening, k-only neutral cleanup, or measured ink
transmittance profiles.

## Decision

Extend `CmykWorkspaceSettings` with nested image and separation records:

- `CmykWorkspaceImageSettings` owns auto levels, percentile clip, saturation,
  contrast, and brightness controls.
- `CmykWorkspaceSeparationSettings` owns GCR, target-luminance gamma, C/M/Y/K
  coverage weights, total-ink limit, and coordinate-descent iteration count.
- `CmykWorkspaceExportService.CreateImageOptions` maps those typed values to
  `CmykImagePreparationOptions` and `CmykSeparationOptions`. Both preview and
  export call this same mapping before screening.
- The WPF workspace places the controls in an image-preparation and separation
  expander. Auto-level clipping is disabled when auto levels are off.
- Every control validates finite values and bounded ranges before preview or
  export. Changes debounce and regenerate the existing four-ink preview; valid
  settings remain non-authoritative and retain the preview caps from ADR-064.
- Unsupported preparation features stay absent from the UI. Native nominal
  transmittances remain in use because custom ink-profile selection is not yet
  a typed workspace setting.

## Consequences

- Operators can tune tone and ink separation in the native desktop workflow
  and see the resulting screened geometry before export.
- Screen and separation settings remain distinct typed groups, which provides
  the structure needed for later preset persistence without flattening the
  configuration.
- Export still runs the full configured resolution and screen cap while the
  live preview remains bounded.
- Per-ink offsets/registration tuning, preset persistence, export progress and
  cancellation, custom ink profiles, sharpening, k-only neutral cleanup, and
  ICC handling remain open. Physical four-pen overlay validation is still
  required.

## Verification

Debug and Release builds pass with zero warnings or errors; the complete .NET
suite passes `287/287`. Tests map every new control to the typed settings,
reject out-of-range values, and compare preview/export geometry with native
preparation using non-default image and separation values.

Interactive WPF inspection with `001-leaf-1.png` confirmed the expander layout,
brightness changed the live preview from `46` to `48` marks, GCR changed the
preview from `83` to `84` rows, and gamma `0.1` returned to the source raster
with a validation message. The runtime render probe passed on AMD Radeon
880M / OpenGL 4.6 with a complete framebuffer and `NoError`.
