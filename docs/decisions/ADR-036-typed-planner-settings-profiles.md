# ADR-036: Typed planner settings profiles with a flat Python adapter

- Status: accepted
- Date: 2026-12-13
- Related: ADR-019, ADR-020, ADR-035

## Context

Converter V2 needs a typed settings and profile contract before native geometry,
fill, kinematics, compensation, or G-code planning can replace the Python
bridge. The Python `Settings` object is flat and contains both operator inputs
and derived planning state. Exposing that object directly to WPF would spread
field-name knowledge and migration-specific behavior across the UI.

Profiles also need deterministic persistence and a fingerprint suitable for
diagnostics and future job identity, while generator controls and preview-only
state must not be mistaken for converter fields owned by Python.

## Decision

Converter V2 uses grouped C# records for editable planner settings:

- artwork placement, fit, scale, tolerance, paper, and three-hole policy;
- geometry cleanup, pen-width compensation, fill bridging, and contour joining;
- fill source, pattern, spacing, tone, and raster sampling;
- pen motion, commands, dwell, Z compatibility, and toolhead handshake;
- feed, travel, and contour order;
- theta mode, resolver, limits, rate coordination, smoothing, and center hold;
- machine bed, reach, and end park;
- compensation profile selection and row-lock/exact-preview policy;
- preview-only playback and motion-estimate settings.

`PlannerSettingsProfiles` is the small public interface for:

- creating defaults;
- loading and saving versioned profiles;
- validating the profile;
- resolving the flat Python settings document and deterministic fingerprint.

The grouped model is flattened only inside `PlannerSettingsProfiles` at the
Python process seam. Callers do not construct the flat mapping.

Python remains authoritative for resolving the settings document over its
production defaults and for final semantic validation. The Python CLI accepts a
settings JSON object through `--settings-file`; the legacy
`input.svg output.gcode` invocation remains unchanged.

Registration requirements are derived from the existing typed bed-motion mode.
There is no duplicate `RegistrationMode` field that could disagree with the
emitted G-code:

- `Fixed` → center-only `G65 P111 → G65 P100 Q3`;
- rotating modes → `G65 P113` center plus outer index.

Generator-specific recipes use a versioned `GeneratorRecipe` envelope with a
generator id and JSON values. This preserves current per-tool state without
pretending all 20 generator control schemas are already migrated. Each generator
ports its values into a strongly typed recipe as that generator is implemented.

Preview-only settings remain in the C# profile but are excluded from the Python
planner settings document and planner fingerprint.

## Profile schema

Profile files are JSON with:

- `schemaVersion`;
- `profileId`;
- `displayName`;
- grouped `settings`;
- optional `generatorRecipes`.

A profile fingerprint covers the resolved planner settings sent to Python, not
the display name or preview-only controls. The profile id and fingerprint are
returned in `PlanningResult` for future job identity and diagnostics.

## Consequences

- The WPF layer can bind one typed settings model rather than flat converter
  field names.
- Default C# values are checked against Python's editable settings mapping.
- Invalid safety combinations fail in C# before a Python process starts.
- Python still performs final validation during the bridge phase.
- Profile persistence and generator recipes have a stable contract without
  duplicating Python-internal derived fields.
- Editable process-control UI is not part of this milestone; the current Prepare
  screen displays the resolved profile and fingerprint.

## Verification

- The C# default profile exactly matches Python's 81-field editable settings
  mapping.
- A typed profile routed through `PythonPlannerBridge` reproduces the existing
  `sample.svg` default G-code SHA-256.
- Save/load preserves planner fingerprint and generator recipes.
- Invalid Z/toolhead-handshake combinations and duplicate generator recipes are
  rejected before execution.
- Python tests cover mapping round-trip, partial overrides, rejection of unknown
  and derived fields, and legacy/configured CLI behavior.
