# ADR-103: Restore a fast nominal in-memory Preview path

- Status: accepted
- Date: 2026-12-21
- Related: ADR-036, ADR-037, ADR-038, ADR-101, ADR-102
- Refines: ADR-038 for interactive single-artwork Preview

## Context

The operator reported that V2 Preview was much slower than V1. V1 separated
interactive visualization from exact output:

- measure/fill once at the fitted scale;
- cache parsed/fitted geometry;
- plan and clip once;
- build nominal preview moves without compensation subdivision by default;
- do not emit or re-read G-code during Preview.

V2 Preview instead invoked the exact native/Python planner, generated
temporary executable G-code, wrote it to disk, read it back, and only then
built playback. Default Fill bed also caused the native capability check to
fall back to a fresh Python process, which made `plotropolis-1908.svg`
(`8,741` parsed paths / `53,098` vertices) take roughly `6-10 s`.

## Decision

- `NativePlannerBackend.PlanPreviewAsync` returns the in-memory
  `NativePlanningArtifact` and skips `NativeGCodeWriter` and all output file
  creation.
- `PrepareArtworkSceneBuilder.CreateFastPreviewProfile` converts Fill bed or
  Fit inside to an explicit Manual scale using the same reach-, compensation-,
  and pen-aware radius and `0.98` margin as placement. It clears bed
  compensation and pen-width geometry compensation because these are exact
  output-fidelity transforms rather than nominal placement/motion.
- A native preview clips post-processed polylines to the preview planning
  radius before reach validation. The saved native planner remains strict; the
  existing exact planner remains responsible for authoritative clipping and
  output.
- Normal Convert Preview tries this native path first. If the native capability
  rejects the profile, or Exact compensated preview is enabled, it falls back
  to `MotionPreviewPlanner` and the exact temporary-G-code readback path.
- A successful fast preview is cached in memory by source path, length,
  modification time, and fitted-profile fingerprint. An identical repeated
  Preview is a cache hit. Plan G-code and exact fallback bypass this cache.
- Fast status explicitly says it is nominal, generated no G-code, and omitted
  bed and pen-width compensation. Plan G-code remains exact and authoritative.

## Consequences

- The default 53k-vertex `plotropolis` case changed from the prior exact
  Python/G-code route at about `8.9 s` to the native in-memory route at
  `1.8-2.1 s`, roughly 4-5x faster. An unchanged repeat reported `0.00 s` and
  `Cached Fast nominal preview`.
- Fast preview is deliberately approximate. It does not include the measured
  bed-correction vector or imported pen-width stroke compensation, and its
  native contour/fill representation can differ in density from exact output.
  It is for placement, clipping, and route review. Use Exact compensated
  preview or Plan G-code for final geometry/machine-coordinate validation.
- Unsupported native settings still take the slower exact fallback. This
  change does not add a persistent Python preview worker or generalize the
  V1 geometry cache to every generator/tool profile.
- No saved G-code, planner default, registration, device gate, or authority
  contract changed.

## Verification

- `NativePlannerBackendTests` verifies PlanPreview returns a drawable program
  without creating its requested output file, and clips an over-range preview
  that the strict saved native planner rejects.
- `PrepareArtworkSceneBuilderTests` verifies the fast profile is Manual,
  removes bed/pen-width compensation, and preserves the fitted display span.
- Debug and Release suites pass **446/446**; Release builds with zero warnings
  and errors.
- Live Debug timing on `plotropolis-1908.svg`: first native preview `2.08 s`
  (repeat build `1.82 s`) versus the observed exact Python path `8.9 s`.
  The second unchanged request reported `0.00 s` from cache. The result used
  8,338 contours / 40,206 points, stayed inside the green drawable circle, and
  reported no G-code file.
