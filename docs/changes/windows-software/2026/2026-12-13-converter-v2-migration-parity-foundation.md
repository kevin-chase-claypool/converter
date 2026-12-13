---
id: WSW-20261213-008
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - migration
  - parity
  - python-bridge
  - generators
tags:
  - converter-v2
  - python-to-csharp
  - migration-scope
  - golden-corpus
  - gcode-digest
  - layer-set
  - generator-inventory
  - embedded-web
related:
  - ADR-019
  - ADR-020
  - ADR-035
  - WSW-20261211-006
  - v2/README.md
---

# Establish Converter V2 migration scope and parity baseline

## Summary

Defined the complete Converter V2 migration surface and added a reproducible
Python golden corpus. Converter V2 now has machine-enforced evidence for core
planner profiles, G-code digests and command/safety metrics, a four-channel
shared-A layer set, all 20 generator modules, two representative images, and
the Plotterfun/Maps embedded web assets.

This phase does not port the native conversion engine. It freezes the Python
behavior that every later port must match.

## Reason

The C# workflow shell already invokes Python for production G-code. Without an
explicit inventory and parity gate, generators or calibration behavior could be
silently omitted while the desktop migration appeared complete. The separate
Kaleidoscope, Plotterfun, and Maps tools also needed a clear migration strategy.

## Implementation

- Accepted `ADR-035`: migration is complete only when the default in-scope
  workflow runs without Python and preserves machine contracts.
- Added `v2/migration/scope.json` with 23 parity-required surfaces: core
  Convert, 20 generators, Kaleidoscope, and Maps.
- Classified all 20 generators into waves 1-3. Plotterfun and Maps remain local
  vendored web applications behind the future WebView2 boundary.
- Added `v2/migration/parity-scenarios.json` with five core profiles/scenarios,
  one four-channel shared-A layer set, and two deterministic image fixtures.
- Added `v2/tools/build_python_parity_baseline.py`, which records:
  - core, generator, image, and embedded-web source fingerprints;
  - resolved settings and fingerprints;
  - canonical G-code SHA-256, line/byte counts, command and motion-label
    counts, preamble, and analysed safety metrics;
  - shared-A schedule and layer-set identity with per-channel digests;
  - generator metadata, source hashes, migration strategy, and wave;
  - representative PNG identity and dimensions.
- Added `--check` mode with a unified diff and non-modifying failure when source
  behavior or generated evidence is stale.
- Added .NET tests for baseline freshness, all 20 generators, all 23 scope
  surfaces, both embedded web asset trees, images, G-code, and shared-A channel
  identity.
- Added the parity corpus to the V2 migration map and current-state docs.

## Verification

- Python parity command:
  `build_python_parity_baseline.py --check`.
- Result: baseline current with `5` planner scenarios, `1` layer set, and `20`
  generators.
- `dotnet build .\ConverterV2.slnx --no-restore -c Release`: zero warnings,
  zero errors.
- xUnit v3/MTP: `77/77` passed.
- Baseline scope count: `23`.
- Generator inventory: `20`.
- Embedded web asset trees: `plotterfun` and `maps`.
- Representative images: two PNG fixtures with recorded dimensions and hashes.
- Shared-A scenario:
  `shared-a-4b311149c13b`, four channel programs.

## Struggles and rejected approaches

- The Ontoly Software Graph cache and CLI are absent in this worktree, so the
  scope assessment used the accepted architecture documents, migration catalog,
  and direct source structure rather than claiming graph coverage.
- Plotterfun and Maps already own complex interactive browser algorithms.
  Rewriting either in C# would add risk without improving the converter
  pipeline, so their local web assets are retained as an explicit strategy.
- Generator inventory alone is insufficient for parity. Each generator remains
  `inventory-only` until parameterized output snapshots are added with its port.

## Risks and follow-up

- The current corpus seeds the system but does not yet include every SVG
  construct, every generator output recipe, CMYK manifests, compensation
  fixture families, or malformed-input cases. Those are added per phase and
  surface.
- Any intentional Python behavior change now requires a reviewed baseline diff
  and matching documentation.
- Python remains the production planner and migration oracle.
- Phase 2 must define the typed C# settings/profile model against these recorded
  fields before native geometry, fill, or motion planning begins.

## Files

- `v2/migration/scope.json`: machine-readable migration surface and strategy.
- `v2/migration/parity-scenarios.json`: profiles, scenarios, images, and layer
  set configuration.
- `v2/tools/build_python_parity_baseline.py`: deterministic generate/check tool.
- `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`: checked-in
  Python oracle.
- `v2/tests/ConverterV2.Tests/PythonParityBaselineTests.cs`: freshness and
  inventory tests.
- `v2/src/ConverterV2.Workflow/FeatureMigrationCatalog.cs`: visible migration
  status.
- `docs/decisions/ADR-035-converter-v2-migration-scope.md`: accepted scope.
- `docs/architecture/CONVERTER_V2_MIGRATION_PARITY.md`: corpus workflow,
  completion definition, and change rule.
- `docs/architecture/CONVERTER_V2_WORKFLOW.md`, `v2/README.md`,
  `docs/project/ROADMAP.md`: current-state migration guidance.
