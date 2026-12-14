# ADR-067: Persist CMYK workspace settings as versioned presets

- Status: accepted
- Date: 2026-12-14
- Related: ADR-035, ADR-036, ADR-063, ADR-064, ADR-065, ADR-066

## Context

The CMYK workspace now owns a complete typed configuration covering page and
sampling, screen and motion, image preparation and separation, and per-ink
registration offsets. Those values lived only in the session. Reopening an
image or restarting the desktop application meant re-entering the entire
recipe.

The generic planner settings profile is intentionally scoped to SVG planning
and does not own CMYK screen, separation, or registration state. Flattening
the workspace into that profile would recreate the split-configuration risk
called out in the roadmap. The preset format instead needs direct, strict
ownership of `CmykWorkspaceSettings`.

## Decision

Introduce a versioned JSON `CmykWorkspacePreset` document:

- Schema version `1` contains a printable preset name and one typed
  `CmykWorkspaceSettings` object, including its nested image, separation, and
  registration records.
- Serialization uses camel-case properties, snake-case enum names, indented
  UTF-8 without BOM, and rejects unknown members so misspelled or stale fields
  fail instead of silently becoming defaults.
- Load rejects files larger than 1 MiB, malformed JSON, unsupported schema
  versions, non-finite or out-of-range workspace values, unknown enum values,
  and legacy screen styles that are not exposed by the desktop workspace.
- Save validates before touching the destination, stages a sibling temporary
  file, then replaces the destination atomically and removes the staging file
  on failure.
- `CmykWorkspaceViewModel` can create preset settings without a source image.
  Loading validates the complete preset before mutating controls, suppresses
  intermediate preview requests, applies every control, clears stale export
  results, and schedules one preview refresh when an image is present.
- The WPF source card exposes **Load preset...** and **Save preset...**
  commands. Both are disabled while export is busy. Presets do not include the
  source image, image path, source-preview selection, or per-ink visibility
  toggles.

Presets remain host-side configuration only. They carry no controller,
sender, registration, or motion authority.

## Consequences

- Operators can reuse a complete CMYK recipe across images and desktop
  sessions without relying on a Python settings file.
- Strict validation gives schema/future-version failures a clear boundary and
  prevents a saved recipe from applying only part of its settings.
- The preset document mirrors typed workspace ownership rather than the
  legacy flat settings map; future schema changes require an explicit version
  migration.
- Measured-offset import, export progress/cancellation, custom ink profiles,
  sharpening/k-only cleanup, ICC management, and physical four-pen overlay
  validation remain open.

## Verification

Debug and Release builds pass with zero warnings or errors; the complete .NET
suite passes `292/292`. Tests round-trip every typed group, verify
camel/snake-case JSON and schema identity, reject unsupported versions, legacy
styles, invalid offsets and malformed JSON, capture presets without an image,
apply them with one preview refresh while preserving the current image, clear
stale results, and gate preset commands while busy.

Interactive WPF inspection saved a preset containing page width `180 mm` and
screen spacing `2.4 mm` with no image selected, changed both controls, then
loaded the preset and confirmed both values and the loaded-preset status were
restored. The temporary inspection file was removed afterward. The runtime
render probe passed on AMD Radeon 880M / OpenGL 4.6 with a complete framebuffer
and `NoError`.
