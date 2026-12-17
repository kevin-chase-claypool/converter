---
id: WSW-20261217-004
date: 2026-12-17
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.NativePlanning/CmykWaveScreen.cs
  - v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs
  - v2/src/ConverterV2.NativePlanning/CmykLineRunsGenerator.cs
  - software/converter_core/cmyk.py
  - v2/tests/ConverterV2.Tests
tags:
  - converter-v2
  - cmyk
  - serpentine
  - wave-screen
  - line-screen
  - travel-optimization
  - python-parity
related:
  - software/README.md
  - v2/README.md
  - docs/integration/INTERFACES.md
---

# Emit CMYK row-based screens in serpentine order

## Summary

CMYK G-code now traverses row-based screens in a serpentine pattern. The first
emitted row runs one way, the next row runs the opposite way, and the pattern
continues for the remainder of each channel program. Wave styles, including
the default **Wave - equidistant color match** screen, and the adaptive line
screen now reverse every second row instead of returning across the full width
for each new pen-down stroke.

## Reason

The owner observed that CMYK motion was dominated by X travel, with Y mostly
used to reach the next row. Because every wave and adaptive-line row was
emitted left-to-right, the pen had to rise at the right side and make a
full-width return to the left side before the next row. This added a large
non-printing travel move per row, especially near the northern edge, and
increased total plot time without changing printed marks.

## Implementation

- `CmykWaveScreen.SerpentineMarks` groups generated marks by their canonical
  `RowIndex`, alternates the traversal direction for each emitted row, and
  reverses both segment order and point order for every second row. Multiple
  masked segments in a reversed row are visited right-to-left as a group.
- `CmykWaveScreen` and native-only `CmykWaveColorScreen` now return their
  `Marks` through that helper. Their `Rows` collection, waveform points,
  baselines, metadata, phases, amplitudes, tone response, and row membership
  remain unchanged.
- `CmykLineRunsGenerator.SerpentineRows` applies the same traversal to
  separate row runs. Adaptive line screening now alternates direction, and
  non-connected fallback rows for rectilinear/crosshatch also use the shorter
  serpentine order. Ink-connected rectilinear/crosshatch chains retain their
  existing blank-safe stitching.
- Python `_serpentine_row_runs` and `_serpentine_wave_trails` implement the
  same ordering for `screen_channel`, preserving WaveTrail row metadata while
  reversing points for odd rows. Native/Python oracle outputs therefore remain
  point-for-point equal, and the Python parity source fingerprint was
  regenerated.
- Only pen-up traversal ordering and mark orientation change. The same marks
  are drawn with the same coordinates, order-independent tone, registration
  crosses, job package order, and G-code safety/validation contract.

## Verification

- `dotnet build ConverterV2.slnx --no-restore`: succeeded with 0 warnings and
  0 errors.
- `dotnet test --solution ConverterV2.slnx --no-build -c Debug`: **428/428**
  passed.
- New color-wave coverage verifies alternating row directions, unchanged
  canonical `Rows` left-to-right geometry, inter-row travel below 10% of row
  span, and total serpentine travel below 20% of the previous one-way order.
- New adaptive-line coverage verifies alternating directions and local
  pen-up travel between rows.
- New end-to-end WavesColor G-code coverage parses all four channel programs,
  verifies each consecutive contour reverses direction, and requires every
  row transition to be under 15% of that channel's maximum row span.
- Existing native/Python Wave and line-screen oracle tests pass after the
  matching Python traversal change; parity baseline freshness passes.
- `git diff --check`: passed.

## Struggles and rejected approaches

- Connecting adjacent rows with a pen-down bridge was rejected because it
  would draw across the inter-row gap and alter the screened artwork.
- Applying a generic nearest-endpoint/2-opt contour reorder was rejected
  because it can reorder rows, fragments, and bands unpredictably. The change
  is deliberately a deterministic row-by-row serpentine.
- Reversing the canonical `Rows` metadata was rejected because preview,
  audit, and identity consumers rely on it as geometry. Only emitted `Marks`
  order changes.
- Applying this to dot, field-contour, or TSP marks was rejected because they
  are not row sweeps and the owner's observed large return trips come from
  row-based Wave/line output.

## Risks and follow-up

- Every affected CMYK G-code set will have new hashes and must be regenerated;
  geometry equivalence is intended, but the old and new files are not
  byte-identical.
- Physical wall-clock speedup has not yet been measured. Code tests prove the
  per-row pen-up travel is local; actual total print-time reduction depends on
  artwork width, blank-row breaks, travel feed rate, and controller timing.
- Dense color-matched artwork with no mask breaks should see the largest
  reduction. Sparse art with isolated segments on each row will benefit less.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykWaveScreen.cs`: shared serpentine
  mark ordering for Wave rows.
- `v2/src/ConverterV2.NativePlanning/CmykWaveColorScreen.cs`: default
  color-matched Wave output uses serpentine marks.
- `v2/src/ConverterV2.NativePlanning/CmykLineRunsGenerator.cs`: serpentine
  separate row runs, including adaptive line output.
- `software/converter_core/cmyk.py`: matching Python row-run and Wave trail
  traversal order.
- `v2/tests/ConverterV2.Tests/CmykWaveColorScreenTests.cs`,
  `CmykLineScreenTests.cs`, `CmykFixedAngleGCodeGeneratorTests.cs`, and
  `Fixtures/python-parity-baseline.json`: screen, G-code, and parity evidence.
- `software/README.md`, `v2/README.md`,
  `docs/integration/INTERFACES.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: current behavior, interface note,
  verification follow-up, and session record.
