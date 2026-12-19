---
id: WSW-20261218-001
date: 2026-12-18
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Host/Services/CmykImageDefaultService.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs
  - v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.PresetControls.cs
  - v2/tests/ConverterV2.Tests/CmykImageDefaultTests.cs
tags:
  - converter-v2
  - cmyk
  - image-defaults
  - sidecar
  - preset
  - artwork-recipe
  - restore
---

# Restore Converter V2 CMYK defaults for the selected image

## Summary

Converter V2 now restores a complete CMYK workspace recipe automatically when
its source image is chosen. **Save defaults for this image** writes that recipe
to a validated sidecar adjacent to the image. The Golden Sunset PNG's tuned
2.6 mm pitch, 1.8 wave-amplitude scale, and 100% period variation now load
without manually applying a preset.

## Reason

The owner tuned the CMYK workspace for one specific photograph and asked that
those values become defaults whenever that image is loaded. Global application
defaults would leak one artwork's recipe into unrelated images. The existing
Python converter already assigns image-specific recipes to an adjacent
`.theta-layout.json` sidecar, so Converter V2 needs the same ownership boundary
without changing the legacy sidecar schema.

## Implementation

- `CmykImageDefaultService` maps an image path to the adjacent
  `<image filename>.cmyk-preset.json` sidecar. It reuses the strict versioned
  preset schema and atomic writer, so unknown fields, invalid values, partial
  writes, and silent compatibility drift are rejected.
- Choosing an image looks up its sidecar before the source preview starts.
  A valid recipe is applied while preview notifications are suppressed, then
  the image and recipe produce exactly one fresh preview using the restored
  values. A missing sidecar preserves the existing workspace behavior; a
  malformed or unreadable sidecar reports a diagnostic without blocking image
  loading.
- **Save defaults for this image** is enabled only when an image is selected
  and the workspace is idle. It captures the same complete page, screen,
  image/separation, ink-profile, registration, and placement settings as a
  manual preset, writes the sidecar atomically, and reports the file name.
- The sidecar is tied to the exact image path. Moving or renaming an image
  restores its defaults only when the matching sidecar moves beside it. This
  is distinct from the Python converter's `.theta-layout.json`; Converter V2
  neither reads nor rewrites that legacy file.

## Verification

- `dotnet build ConverterV2.slnx -c Debug --no-restore`: succeeded with
  **0 warnings and 0 errors**.
- `CmykImageDefaultTests`: **4/4 passed**, covering atomic sidecar round-trip,
  exact-path ownership, automatic settings restoration before one preview
  request, save-command gating by image presence and idle state, and
  non-blocking diagnostics for an unusable sidecar.
- `CmykWorkspacePresetTests`: **8/8 passed** after separating field application
  from preview scheduling.
- Release build succeeded with **0 warnings and 0 errors**, and
  `CmykImageDefaultTests` passed **4/4** in Release.
- The complete Release suite passed **432/432** with no failures or skips.
- After relaunching the Release host, selecting
  `Golden Sunset Winter Family Selfie.png` without applying a manual preset
  displayed **Applied saved defaults**, restored the `2.6 mm` pitch, and
  returned to the tuned `708 rows / 6,810 marks` preview. Clicking **Save
  defaults for this image** rewrote the sidecar atomically; its SHA-256 matched
  the captured backup preset exactly (`33923d3f...`). The adjacent legacy
  `.theta-layout.json` remained unchanged.

## Struggles and rejected approaches

- Embedding this image's recipe under a content-hash key in application assets
  was rejected. It would make a machine-specific tuning choice part of the
  product build and would bypass the repository's established image/sidecar
  ownership model.
- Storing V2 fields inside the Python `.theta-layout.json` schema was rejected
  because its recipes differ and the Python writer rebuilds that document from
  its own controls, which could silently discard V2-only state.
- Applying the sidecar through the manual preset path was rejected for image
  selection because an already-loaded image would briefly schedule a second
  preview. Field application and preview scheduling are now separate, with one
  preview for a selection that restores defaults.

## Risks and follow-up

- Saving requires write access to the source image's directory. Existing
  sidecars remain readable from read-only media, while a failed save reports
  the filesystem error and leaves the previous sidecar unchanged.
- Copied or renamed images do not share defaults unless their sidecars are
  copied alongside them. This is intentional exact-path behavior.

## Files

- `v2/src/ConverterV2.Host/Services/CmykImageDefaultService.cs`: adjacent
  sidecar path, read, and atomic save service.
- `v2/src/ConverterV2.Host/MainWindow.xaml` and `MainWindow.xaml.cs`: save
  action and automatic restore during image selection.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs` and
  `CmykWorkspaceViewModel.PresetControls.cs`: one-preview application, command
  gating, and save feedback.
- `v2/tests/ConverterV2.Tests/CmykImageDefaultTests.cs`: sidecar and restore
  regressions.
- `v2/README.md` and `software/README.md`: Converter V2 current-state behavior.
