---
id: WSW-20261213-009
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - planner
  - settings
  - profiles
  - python-bridge
tags:
  - converter-v2
  - python-to-csharp
  - typed-settings
  - profile-persistence
  - settings-fingerprint
  - registration
  - generator-recipes
related:
  - ADR-035
  - ADR-036
  - WSW-20261213-008
  - v2/README.md
---

# Add typed Converter V2 planner settings and profiles

## Summary

Added the grouped C# planner-settings contract and versioned profile
persistence. Converter V2 now validates settings, derives registration
requirements, persists generator recipe envelopes, computes a deterministic
planner-settings fingerprint, and sends a flat validated document through the
existing authoritative Python bridge.

Existing two-argument converter CLI behavior is unchanged. Editable process
controls and profile selection remain future UI work.

## Reason

Phase 1 froze the Python behavior, but V2 still passed only SVG and output paths
to the bridge. A native planner needs a typed representation of every operator
setting, while the bridge phase still needs to preserve current Python
validation and output.

## Implementation

- Added `PlannerSettingsProfile` and grouped records for artwork, geometry,
  fill, pen, motion, theta, machine, compensation, and preview settings.
- Added versioned `GeneratorRecipe` envelopes containing generator id, recipe
  schema, and JSON values until each generator receives a typed field schema.
- Added `PlannerSettingsProfiles` with create, load, save, validate, and Python
  resolve interfaces.
- Added deterministic planner-settings fingerprints and returned profile id and
  fingerprint from `PlanningResult`.
- Derived registration requirements from `theta.mode`; no duplicate editable
  registration mode was introduced.
- Extended `PlanningRequest` with an optional typed profile.
- `PythonPlannerBridge` now writes a temporary strict-UTF-8 settings document,
  invokes the Python shim with `--settings-file`, removes the file, and preserves
  legacy behavior when no profile is supplied.
- Extended `svg_to_gcode.pyw` with `--settings-file`; the document merges over
  `default_settings()`, rejects unknown/derived fields, validates types and
  controller limits, and still calls the existing conversion pipeline.
- Added the active profile name, mode/feed/travel summary, fingerprint, and
  derived registration contract to Prepare/Preview.
- Extended the Python parity baseline with the 81-field editable default mapping.
- Added Python tests for default round-trip, partial overrides, rejected fields,
  controller-limit coercion, configured CLI use, and legacy CLI use.
- Added .NET tests for default mapping parity, save/load, generator recipes,
  registration derivation, validation, fingerprinting, and real-bridge G-code
  digest equivalence.

## Verification

- Python settings bridge tests: `4/4` passed.
- Complete Python converter suite: `842` passed, `1` skipped.
- Python parity baseline remains current with `7` planner scenarios, `1` layer
  set, `20` generators, and the new default settings profile.
- Release build: zero warnings and errors.
- xUnit v3/MTP: `84/84` passed.
- C# default mapping matches all `81` Python editable settings fields.
- Typed production profile through the real Python planner reproduces the
  existing `sample.svg` G-code SHA-256.
- WPF/OpenGL render self-test still passes with complete framebuffer, expected
  RGBA readback, and `NoError`.

## Struggles and rejected approaches

- The first comparison used Python's full internal `Settings` object and found
  four derived fields that are intentionally not profile inputs. The parity
  baseline now records `settings_to_profile_mapping(default_settings())`
  explicitly.
- Windows delete-on-close file sharing prevented the child Python process from
  reading the temporary settings document. The bridge now writes a normal
  temporary file and explicitly deletes it after the process exits.
- Sending the flat Python field dictionary directly to WPF was rejected because
  it would spread migration-specific field names and derived-state knowledge
  across callers.
- Duplicating registration as another settings field was rejected because it
  could disagree with the emitted bed-motion mode.

## Risks and follow-up

- Python remains the final semantic validator; C# validation covers current
  safety and range invariants but must stay synchronized through parity tests.
- Generator recipes remain versioned JSON envelopes until each generator port
  introduces a strongly typed field contract.
- Profile paths and generator recipes need user-facing migration/import handling
  when editable controls and profile selection are added.
- The next phase adds editable process controls over the same module without
  changing the flat Python adapter.

## Files

- `v2/src/ConverterV2.Planning/PlannerSettings.cs`: grouped typed settings,
  registration derivation, profile and generator records.
- `v2/src/ConverterV2.Planning/PlannerSettingsProfiles.cs`: validation,
  persistence, flattening, fingerprinting, and defaults.
- `v2/src/ConverterV2.Planning/PlanningRequest.cs`,
  `PlanningResult.cs`, `PythonPlannerBridge.cs`: typed bridge integration.
- `v2/src/ConverterV2.Host/MainWindow.xaml`, `MainWindow.xaml.cs`,
  `ViewModels/MainViewModel.cs`: active profile and registration summary.
- `software/converter_core/settings.py`, `software/svg_to_gcode.pyw`: Python
  settings document contract and backward-compatible CLI.
- `software/tests/test_settings_json_bridge.py`,
  `v2/tests/ConverterV2.Tests/PlannerSettingsProfileTests.cs`: bridge,
  persistence, validation, and parity coverage.
- `v2/tools/build_python_parity_baseline.py`,
  `Fixtures/python-parity-baseline.json`: editable-default mapping.
- `docs/decisions/ADR-036-typed-planner-settings-profiles.md`: lasting seam.
- `docs/architecture/CONVERTER_V2_SETTINGS_PROFILES.md`,
  `CONVERTER_V2_MIGRATION_PARITY.md`, `CONVERTER_V2_WORKFLOW.md`,
  `v2/README.md`, `software/README.md`, `docs/project/ROADMAP.md`.
