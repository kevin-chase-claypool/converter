# ADR-074: Import measured CMYK ink transmittance profiles

- Status: accepted
- Date: 2026-12-14
- Related: ADR-053, ADR-065, ADR-067, ADR-073

## Context

The native CMYK separator and subtractive OpenGL preview already accept RGB
transmittance overrides, but the desktop workspace always supplied nominal
process values. Converter V1 could load the `cmyk-ink-profile` JSON produced
by `tools/cmyk_calibrate.py`, applying measured pen response to both
separation and multiply-preview rendering.

Without a workspace profile contract, CMYK recipes could not reproduce a
measured pen set through separation, preview, saved presets, or publication
evidence.

## Decision

Add a typed measured ink-profile path to the CMYK workspace.

- `CmykInkProfileService.Load` reads the existing Converter V1
  `cmyk-ink-profile` version `1` format. `kind`, `version`, and `inks` are
  required; calibration metadata such as `created`, `paper_rgb`, `validation`,
  and `blocks` is accepted but not interpreted.
- The `inks` object may provide any non-empty subset of `c`, `m`, `y`, and
  `k`. Each present channel must contain exactly three finite RGB
  transmittances in `0..1.5`. Values above `1.0` are clamped to `1.0` and
  values below the native separator floor are clamped to `1e-4` when used.
  Missing channels continue to use nominal process transmittances.
- `CmykWorkspaceSeparationSettings.InkProfile` stores the profile name and
  optional C/M/Y/K transmittances as part of the typed recipe.
  `CmykWorkspaceExportService.CreateImageOptions` maps them into
  `CmykSeparationOptions.Transmittances`, so preview, native preparation, and
  export share one separation result.
- The preview snapshot carries the same overrides. Subtractive rendering uses
  them as multiply colors; opaque per-channel display colors are unchanged.
- The image-preparation/separation expander exposes **Load ink profile...**
  and **Use nominal inks**. Load validates before replacing the active
  profile, preserves the previous profile on failure, clears stale publication
  results, and requests one geometry-regenerating preview. Both commands are
  gated while export is busy.
- CMYK presets embed the profile, so older presets without `inkProfile` remain
  valid and load nominal inks. The published set manifest records optional
  `inkProfile` name and normalized transmittances as publication evidence.

## Consequences

- Operators can reuse profiles produced by the existing V1 calibration tool
  without converting formats or retyping measured values.
- Separation, preview, saved presets, and export evidence agree on the same
  measured pen model.
- Returning to nominal inks is reversible and does not alter page, screen,
  registration, or image-preparation settings.
- Profiles remain transmittance measurements, not ICC color management or
  measured pressure/coverage response.

## Verification

Tests cover the checked-in calibration-format fixture, partial profiles and
nominal fallback, clamping, invalid kind/version/channel/length/range and
malformed JSON rejection, workspace one-pass application/reset and command
gating, separation/preview mapping, subtractive RGB use, preset round-trip,
and manifest evidence. Debug and Release builds pass with zero warnings or
errors; the complete .NET suite passes `314/314`. Interactive WPF inspection
loaded `cmyk-ink-profile.json`, confirmed profile status and changed preview
geometry/colors, then reset to nominal inks and verified the disabled reset
action.
