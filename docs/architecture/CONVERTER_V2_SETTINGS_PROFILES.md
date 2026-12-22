# Converter V2 Typed Settings and Profiles

## Status

Phase 2 is implemented. Converter V2 now owns a grouped, validated C# settings
model and versioned profile persistence. The model is flattened only when the
authoritative Python planner is invoked. Editable process-control widgets and
native planning remain future work.

## Interface

The public module is
[`PlannerSettingsProfiles`](../../v2/src/ConverterV2.Planning/PlannerSettingsProfiles.cs):

```text
CreateDefault / CreateProductionDefault
Load
Save
Validate
ResolveForPython
```

Callers use `PlannerSettingsProfile` and its grouped records. The flat Python
mapping is implementation owned by the settings module.

## Typed groups

| Group | Responsibility |
|---|---|
| Artwork | Scale, fit mode, tolerance, placement, Y flip, paper, three-hole policy, optional shared frame |
| Geometry | Pen-width compensation, stroke expansion, wide-stroke fill, contour joining/routing, sine-row connection |
| Fill | Pattern, spacing, angle, per-pattern sizes, gradient depth/density, shade levels, fill source, raster resolution |
| Pen | Physical width, commands, dwell, handshake, Z compatibility |
| Motion | Draw feed, travel rate, contour ordering |
| Theta | Axis, ratio, offset, rate/acceleration limits, resolver, smoothing, center hold, wrapping |
| Machine | Bed diameter/margin, reach, end-park coordinates |
| Compensation | Profile path, row-lock policy, exact preview |
| Preview | Playback speed and display-only motion estimate |

The model is defined in
[`PlannerSettings.cs`](../../v2/src/ConverterV2.Planning/PlannerSettings.cs).

## Python seam

`PlanningRequest` accepts an optional `PlannerSettingsProfile`.
`PythonPlannerBridge`:

1. validates the typed profile;
2. flattens it to Python field names;
3. writes a temporary strict-UTF-8 settings document;
4. invokes `svg_to_gcode.pyw input.svg output.gcode --settings-file <path>`;
5. removes the temporary file;
6. returns the profile id and planner-settings fingerprint in `PlanningResult`.

The Python CLI merges the document over `default_settings()`, rejects unknown or
derived fields, coerces the explicit controller-limit object, and runs the
existing `validate_settings()` and conversion pipeline.

The old two-argument CLI remains valid and uses production Python defaults.

## Profile persistence

Profiles are JSON with `schemaVersion`, `profileId`, `displayName`, grouped
settings, and optional generator recipes.

```text
schemaVersion
profileId
displayName
settings:
  artwork
  geometry
  fill
  pen
  motion
  theta
  machine
  compensation
  preview
generatorRecipes:
  generatorId
  schemaVersion
  values
```

Enums serialize as snake-case identifiers that match Python choices. Saves use
UTF-8 without a BOM and deterministic newline output. Loads validate schema,
required groups, ranges, safety combinations, profile identity, and unique
generator ids.

Generator recipe values remain a versioned JSON envelope until each generator
port adds its strongly typed field contract. This prevents the settings model
from inventing schemas before the generator migration exists.

## Registration derivation

Registration is not a separate editable setting. `PlannerSettings` derives the
required plan from the selected bed mode:

| Bed mode | Registration requirement |
|---|---|
| `fixed` / XY only | Bed center via `G65 P111`, then `G65 P100 Q3`; no outer index |
| `optimized` / rotating | `G65 P113`, which owns center plus outer A index |

This preserves one source of truth for the emitted motion mode and HMI
registration plan.

## Default parity

The parity baseline now records `defaultSettingsProfile`, the 81-field editable
mapping produced by Python `default_settings()`. The C# default profile is
compared field-for-field against it.

`PythonPlannerBridgeTests` also sends the typed production profile through the
real Python process and requires the same `sample.svg` G-code SHA-256 as the
baseline.

## Validation

C# rejects before process start:

- non-finite or out-of-range numeric values;
- invalid shared-frame geometry;
- path-join tolerance above 5 mm or above the pen width when joining is enabled;
- invalid bed margins;
- gradient amplitudes/densities beyond their limits;
- toolhead handshake with Z motion or without `M3`/`M5`;
- invalid profile schema/id and duplicate generator recipes.

Python remains the final semantic validator during bridge migration.

## Current UI

Prepare displays:

- the typed profile name, bed mode, and feed/travel defaults;
- the full planner-settings fingerprint;
- the registration plan derived from bed motion.

The single-artwork Convert editor now exposes the V1 operator controls through
the typed `PlannerSettings` record. It has seven expandable groups:

| Group | Editable fields |
|---|---:|
| Geometry | 13 |
| Fill | 21 |
| Motion | 3 |
| Theta kinematics | 14 |
| Pen | 11 |
| Machine | 11 |
| Preview settings | 2 |

The 75 grouped fields are in addition to Convert's dedicated pen-width input.
The editor uses typed getters/setters and `PlannerSettingsProfiles.Validate`
rather than a free-form JSON editor. Each valid change raises the active profile
and immediately rebuilds the fingerprint; an invalid string or dependency
combination remains visible as a validation message and blocks both Preview
and Slice/Export until corrected. **Reset Convert settings** reloads the
production profile captured at startup.

Theta axis is intentionally displayed as the fixed `A` contract rather than an
editable choice. Controller A-rate/acceleration limits remain in the typed
profile for controller parity but are not exposed by V1's Convert sidebar;
they are not part of the 75 controls. Preview playback speed and motion
estimate scale are editable display settings but are omitted from the planning
fingerprint. The editor does not yet provide named profile save/load selection
or V1's per-artwork layout restoration; those remain follow-up migration work.

The native CMYK tool owns a separate validated `CmykWorkspaceSettings` record
for its screen, image/separation, registration, and artwork-placement controls
and persists it in strict versioned `*.cmyk-preset.json` files. Artwork
placement adds fit mode (`Inside`, `Fill`, or `Manual`), manual scale, and
offset X/Y fields; older schema-version-1 presets without those members load
with Inside, 100%, and `0,0 mm`. When native CMYK generation starts, the
selected fit mode resolves to Manual source placement in the generated
`PlannerSettingsProfile`, carrying the effective scale and paper offsets
without changing the persisted preset schema version. The default
`WavesColor` screen persists as `waves_color` in that same schema and keeps
its `FidelityDensityGain` coverage multiplier in the existing typed field.
Stipple presets are now rejected because the screen is removed from the
workspace surface; older saved presets that explicitly select it fail
validation rather than silently switching screens.
