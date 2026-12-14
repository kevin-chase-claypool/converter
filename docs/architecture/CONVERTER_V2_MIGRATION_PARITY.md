# Converter V2 Migration Scope and Parity

## Status

Phases 1 and 2 are implemented, and phase 3 now has a bounded native vertical
slice: scope and the initial Python golden corpus are machine-readable and
enforced; Converter V2 owns a grouped settings/profile contract; and a
capability-routed native outline/fill planner can emit fixed-bed, optimized
rTheta, and tangent motion events and G-code while Python remains fallback for
unsupported features. CMYK set identity auditing, registration recovery, and
transactional four-file publication are also native, and the underlying CMYK
image preparation and composite separation are available as native color
processing, and every current native CMYK screen (`rectilinear`, `lines`,
`crosshatch`, `halftone`, `gyroid`, tonal `contours`, `stipple`, `tsp`, and all
Wave styles) is implemented. The native path can generate and audit a
four-program fixed-angle set for every screen family and a shared rotating-A
set for every ordinary screen.

The source of truth is:

- [`v2/migration/scope.json`](../../v2/migration/scope.json) for surfaces,
  migration strategy, and delivery waves;
- [`v2/migration/parity-scenarios.json`](../../v2/migration/parity-scenarios.json)
  for profiles, planner scenarios, layer sets, and images;
- `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json` for the
  generated Python reference.

## Completion definition

The default Converter V2 workflow must eventually run without Python while
preserving:

- `X/Y` millimetres and `A` motor-shaft degrees;
- effective bed ratio `12.0332:1`;
- `M3` ENGAGE, `M5` PEN_CLEAR, and `G65 P115` completion semantics;
- P100 ownership of physical registration;
- reach, pen-envelope, bed-step, A-rate, path-tolerance, and output-integrity
  guards;
- Python-equivalent generator, compensation, registration, preview, and
  persistence behavior.

The machine sender/controller track remains separate. Converter completion does
not grant motion authority.

## Surface scope

There are 23 parity-required surfaces:

| Wave | Surfaces | Purpose |
|---|---|---|
| 0 | Convert | Core SVG → fill → motion → G-code → preview pipeline |
| 1 | Flow Field, Harmonograph, Snowflake, Truchet, Text, Substitution, Postcard, Wobble, Voronoi, Path Prep, Reaction-Diffusion | Deterministic generators that can follow the core vertical slice |
| 2 | Line Draw, 3D Wireframe, SquiggleCam, Pixel Art, Layers, Stipple / TSP, Vector Trace, Kaleidoscope | Image, mesh, color-layer, and workspace features with heavier processing |
| 3 | CMYK, Plotterfun, Maps | Multi-file color production and preserved embedded web applications |

Plotterfun and Maps use the `embedded-web` strategy. Their vendored assets stay
local behind an isolated WebView2 boundary and hand off SVG or exported artwork
to the normal Converter V2 pipeline. They are not algorithm-by-algorithm C#
rewrites.

## Initial golden corpus

The current baseline records:

- twenty-six core planner scenarios: three default SVG fixtures, crosshatch,
  line-family, lattice, concentric, gyroid, terrain, and uniform Wave fill,
  a fixed 22.5-degree bed profile, the manual fixed-bed native outline slice, and
  joined/routed geometry post-processing, native linear/crosshatch fill, and
  native rTheta/DP/greedy/tangent motion plus fixed, rotating, and row-locked
  compensation;
- canonical G-code SHA-256, line/byte counts, command counts, motion labels,
  preamble, and analysed safety metrics;
- one four-channel shared-A layer set with its set identity and per-channel
  digests;
- 20 generator modules with metadata, source hashes, migration strategy, and
  wave;
- both embedded web asset trees;
- two representative PNG source identities and dimensions;
- aggregate fingerprints for core converter and generator Python sources.
- the 81-field editable Python default-settings mapping used to verify the C#
  default profile.

Source, fixture, G-code, and text-asset fingerprints normalize line endings to
LF before hashing; PNG and other binary assets hash their exact bytes.

Generator rows are intentionally `inventory-only` in this phase. Each generator
must gain parameterized output snapshots before it can change from
`python-reference` to a native implementation. This prevents the scope inventory
from being mistaken for feature parity.

## Commands

Generate and review a changed baseline:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  .\v2\tools\build_python_parity_baseline.py --write
```

Verify that the checked-in baseline still matches the current Python source,
settings, fixtures, generated G-code, layer-set identity, generator inventory,
images, and embedded web assets:

```powershell
& "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe" `
  .\v2\tools\build_python_parity_baseline.py --check
```

The same check runs through `PythonParityBaselineTests` in the .NET suite.

## Change rule

A baseline change is evidence, not cleanup. Review the diff and determine
whether it is:

1. an intentional Python behavior change that must be documented;
2. a fixture or settings update;
3. a regression that must be fixed in native code; or
4. a stale generated baseline caused by an unreviewed Python edit.

Only the first two may produce a new checked-in baseline, and both require
corresponding project documentation.

## Next phase

Phase 2 remains complete in
[`CONVERTER_V2_SETTINGS_PROFILES.md`](CONVERTER_V2_SETTINGS_PROFILES.md).
Phase 3's native Convert slice is documented in
[`CONVERTER_V2_NATIVE_CONVERT_SLICE.md`](CONVERTER_V2_NATIVE_CONVERT_SLICE.md).
Native geometry simplification/joining/routing, basic shape fill,
optimized rTheta/tangent motion, rendered-tone `sine_gradient`, planned-motion
playback, and CMYK set audit/publication are implemented;
see
[`CONVERTER_V2_GEOMETRY_POSTPROCESSING.md`](CONVERTER_V2_GEOMETRY_POSTPROCESSING.md),
[`CONVERTER_V2_FILL_HATCH.md`](CONVERTER_V2_FILL_HATCH.md),
[`CONVERTER_V2_RTHETA_MOTION.md`](CONVERTER_V2_RTHETA_MOTION.md), and
[`CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`](CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md).
Native raw and row-locked compensation are documented in
[`CONVERTER_V2_BED_COMPENSATION.md`](CONVERTER_V2_BED_COMPENSATION.md).
CMYK image preparation and separation are documented in
[`CONVERTER_V2_CMYK_SEPARATION.md`](CONVERTER_V2_CMYK_SEPARATION.md). CMYK
Wave and shared rotating-A generation, sharpening/k-only cleanup, and native
ink-profile support are now implemented. Remaining image-tone fill screens and
full theta-aware contour scheduling remain open.
Fixed-angle CMYK G-code is documented in
[`CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md`](CONVERTER_V2_CMYK_FIXED_ANGLE_GCODE.md).
Shared rotating-A CMYK sets are documented in
[`CONVERTER_V2_CMYK_SHARED_A_GCODE.md`](CONVERTER_V2_CMYK_SHARED_A_GCODE.md).
