---
id: WSW-20261221-011
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/ViewModels/ConvertSettingsViewModel.cs
  - v2/src/ConverterV2.Host/Views/ConvertSettingsView.xaml
  - v2/src/ConverterV2.Host/Views/ConvertSettingsView.xaml.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/tests/ConverterV2.Tests/ConvertSettingsViewModelTests.cs
tags:
  - converter-v2
  - prepare
  - convert
  - feature-settings
  - process-settings
  - geometry
  - fill
  - layout
related:
  - WSW-20261221-002
  - WSW-20261221-010
  - docs/architecture/CONVERTER_V2_WORKFLOW.md
---

# Split Convert Geometry and Fill into Feature settings

## Summary

Converter V2's right-hand **Feature settings** panel now contains the actual
Convert generation controls:

- **Geometry** with 13 controls.
- **Fill** with 21 controls.

The left **Process settings** panel retains the typed profile/fingerprint,
planner backend and authority summary, pen width, and the Motion, Theta
kinematics, Pen, Machine, and Preview settings groups.

Both panels are backed by the same `ConvertSettingsViewModel`, so edits,
validation, fingerprints, reset, and planning use one source of truth.

## Reason

The previous Process/Feature layout moved the entire `ConvertSettingsView` to
the left panel. That left Feature settings with only the feature selector and
source artwork card. The operator identified the missing feature controls and
accepted moving Geometry and Fill into that panel.

Geometry and Fill describe what the active Convert feature generates for the
selected artwork. Motion, theta behaviour, pen timing, machine limits, bed
compensation, and preview display are process-level settings shared across
artwork.

## Implementation

- `ConvertSettingsViewModel` exposes `FeatureGroups` (Geometry and Fill) and
  `ProcessGroups` (Motion, Theta kinematics, Pen, Machine, and Preview
  settings). The partitions contain references to the same group and field
  objects as `Groups`.
- `ConvertSettingsView` now receives its displayed groups from a `Groups`
  dependency property instead of binding directly to the DataContext's full
  `Groups` collection.
- A `ShowHeader` dependency property hides the explanatory/reset card in the
  right feature instance. The left process instance keeps **Reset Convert
  settings** and the explanatory card. Validation messages remain visible in
  both instances so an invalid edit is shown beside the controls being edited.
- The Convert feature heading is renamed **Artwork and generation**. The source
  artwork card stays first, followed by the Geometry and Fill expanders.
- No setting definitions, defaults, validation rules, profile persistence,
  fingerprint rules, or planner routing changed.

## Verification

- `ConvertSettingsViewModelTests` pins the partition: right Feature settings
  contains Geometry (13) and Fill (21), 34 fields total; left Process settings
  contains Motion (3), Theta kinematics (14), Pen (11), Machine (11), and
  Preview settings (2), 41 fields total. The concatenated partitions equal the
  complete seven-group editor.
- `dotnet test ConverterV2.slnx --no-build --no-restore -c Debug`: **454/454
  passed**.
- Release build completed with **0 warnings, 0 errors**; the Release suite also
  passed **454/454**.
- Live Release WPF inspection showed Geometry and Fill in the right Feature
  settings panel beneath the source artwork card, and Motion, Theta kinematics,
  Pen, Machine, and Preview settings in the left Process settings panel. The
  reset header appeared only on the left.

## Struggles and rejected approaches

- Duplicating the editor markup or adding two independent settings view models
  was rejected because it could drift validation and fingerprint state between
  panels.
- Moving only the Fill expander was rejected because Geometry contains the
  scale, fit, artwork offsets, and path preparation that directly define the
  selected artwork's generated feature.
- Moving Pen or Machine into Feature settings was rejected because those
  controls describe physical machine/process behaviour rather than artwork
  generation.

## Risks and follow-up

- Preview settings remain in Process settings. They can later move to the
  Preview stage if display preferences should be separated from planning
  settings.
- Group expansion state is held on the shared group view models. Because the
  two panels own disjoint groups, expanding or collapsing a visible group does
  not affect the other panel.

## Files

- `v2/src/ConverterV2.Host/ViewModels/ConvertSettingsViewModel.cs`: feature and
  process group partitions.
- `v2/src/ConverterV2.Host/Views/ConvertSettingsView.xaml` and `.xaml.cs`:
  bindable group source and optional header.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: right panel now renders Feature
  groups; left renders Process groups.
- `v2/tests/ConverterV2.Tests/ConvertSettingsViewModelTests.cs`: partition and
  coverage regression.
- `software/README.md`, `v2/README.md`,
  `docs/architecture/CONVERTER_V2_WORKFLOW.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior and evidence.
