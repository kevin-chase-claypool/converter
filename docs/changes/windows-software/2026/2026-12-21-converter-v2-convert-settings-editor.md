---
id: WSW-20261221-002
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/ViewModels/ConvertSettingsCatalog.cs
  - v2/src/ConverterV2.Host/ViewModels/ConvertSettingsViewModel.cs
  - v2/src/ConverterV2.Host/Views/ConvertSettingsView.xaml
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/tests/ConverterV2.Tests/ConvertSettingsViewModelTests.cs
tags:
  - converter-v2
  - convert
  - settings
  - typed-profile
  - validation
  - gui
  - migration
related:
  - WSW-20261213-009
  - docs/architecture/CONVERTER_V2_SETTINGS_PROFILES.md
---

# Restore the V1 Convert settings in Converter V2

## Summary

Converter V2's single-artwork Prepare page now exposes the V1 Convert settings
instead of showing Geometry, Motion, and Theta as read-only summaries. A
grouped editor provides 75 typed controls plus the existing pen-width field.
Changes flow through the same validated planner profile used by Preview and
Plan G-code.

## Reason

The operator reported that V2 had migrated almost none of the settings used in
V1. Source inspection confirmed the gap: `PlannerSettings` already modeled the
geometry, fill, pen, motion, theta, machine, compensation, and preview values,
and `PlannerSettingsProfiles` flattened them to the Python settings contract,
but Prepare exposed only pen width as editable. The remaining cards hard-coded
or summarized defaults and explicitly called the other process controls future
migration work.

## Implementation

- `ConvertSettingsCatalog` declares the V1 Convert fields in their familiar
  groups. The editor contains 13 Geometry, 21 Fill, 3 Motion, 14 Theta, 11 Pen,
  11 Machine, and 2 Preview-settings controls. These are in addition to the
  dedicated pen-width input.
- Geometry covers scale/fit/tolerance, placement offsets, Y flip, pen-width
  compensation, stroke expansion and wide-stroke fill, endpoint joining,
  intersection routing, and their tolerances.
- Fill covers source, pattern, spacing, angle, all pattern sizes, wave/gradient
  controls, shade levels, raster sampling, and pen-down fill bridging.
- Motion and theta cover feed/travel, contour order, measured drive ratio,
  tangential speed, bed-motion mode, resolver/weight, maximum bed step,
  reversal parking, center hold, round/smoothness controls, monotonic motion,
  and revolution wrapping. Theta axis remains fixed to the `A` machine
  contract.
- Pen includes Z compatibility, cycle/up/down/first-down dwells, M3/M5
  commands, GP27 handshake, and timeout recovery. Machine includes bed/margin/
  reach, Letter paper and three-hole options, compensation profile, park
  coordinates, and exact compensated preview. Display-only playback speed and
  motion-estimate scale are editable without entering the planning fingerprint.
- `ConvertSettingsViewModel` validates each edit against the typed profile.
  Valid edits rebuild the profile and fingerprint immediately. Invalid numbers
  or dependency combinations show a field-specific message and prevent
  Preview or Plan G-code from using a stale valid value. Reset restores the
  production profile captured at startup.
- The WPF view keeps labels and help tooltips beside compact text, combo, and
  checkbox controls in expandable groups. The previous read-only Geometry,
  Motion, and Theta cards are removed.

## Verification

- `ConvertSettingsViewModelTests` passed **5/5** before the full run. They pin
  the complete 75-key contract, group counts, edit propagation into typed and
  flattened Python values, fingerprint change, invalid-value planning block,
  reset behavior, and display-only fingerprint exclusion.
- `dotnet test ConverterV2.slnx --no-restore -c Debug`: **438/438 passed**, no
  failures or skips.
- Interactive Debug WPF inspection loaded `plotropolis-1908.svg`, displayed all
  seven groups and field values, changed Tolerance `0.25 -> 0.10`, and observed
  fingerprint `01a44f96...` become `88be6840...`. Setting Tolerance to zero
  displayed `artwork.toleranceMm must be positive`; Reset restored `0.25`,
  cleared the error, and restored `01a44f96...`.
- Release build and suite were run after the final layout: **0 warnings, 0
  errors; 438/438 passed**.

## Struggles and rejected approaches

- Binding the native records directly to WPF was rejected because immutable
  typed records cannot represent partially typed invalid text and would either
  throw during editing or silently keep stale values.
- Editing a free-form JSON document was rejected because field labels,
  display-only fingerprint exclusions, and dependency validation would drift
  from `PlannerSettings`.
- Exposing theta axis as a free-text value was rejected because the typed
  contract and controller output require `A`; it remains visible as fixed
  machine context.

## Risks and follow-up

- These controls select settings but do not yet provide named profile
  save/load selection or V1's per-artwork layout restoration. Edits apply to
  the running V2 session, persistence exists at the typed API layer, and Reset
  restores startup defaults.
- Settings outside V1's Convert sidebar remain unexposed: theta controller
  rate/acceleration limits, row-locked compensation, and derived multi-ink
  schedule fields.
- Unsupported native combinations continue to route explicitly to the Python
  fallback. This UI migration does not claim native implementation for every
  newly editable setting, change any existing default, or add the remaining 20
  generator workspaces.

## Files

- `v2/src/ConverterV2.Host/ViewModels/ConvertSettingsCatalog.cs`: typed control
  definitions, labels, options, help, reads, and writes.
- `v2/src/ConverterV2.Host/ViewModels/ConvertSettingsViewModel.cs`: field
  state, validation, fingerprint updates, and Reset.
- `v2/src/ConverterV2.Host/Views/ConvertSettingsView.xaml` and `.xaml.cs`:
  grouped WPF settings surface.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs` and `MainWindow.xaml`:
  active-profile synchronization and Prepare layout.
- `v2/tests/ConverterV2.Tests/ConvertSettingsViewModelTests.cs`: V1 control
  contract and validation regressions.
- `v2/README.md`, `software/README.md`,
  `docs/architecture/CONVERTER_V2_SETTINGS_PROFILES.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and ROADMAP: current behavior
  and remaining migration scope.
