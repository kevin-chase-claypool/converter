---
id: WSW-20261222-018
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/Assets/ConverterV2.AppIcon.svg
  - v2/src/ConverterV2.Host/Assets/ConverterV2.AppIcon.ico
  - v2/src/ConverterV2.Host/ConverterV2.Host.csproj
  - v2/src/ConverterV2.Host/MainWindow.xaml
tags:
  - converter-v2
  - desktop
  - wpf
  - icon
  - taskbar
related: []
---

# Replace the generic Converter V2 application icon

## Summary

Converter V2 now uses a purpose-built Theta Pen Plotter mark in the executable,
title bar, taskbar, and Alt-Tab surfaces instead of the generic Windows
application icon. The mark combines a cyan rotating-bed ring, the full pale
XY gantry cross, and an orange pen point on the Host's dark navy tile.

## Reason

The default Windows executable icon made Converter V2 look unfinished and
indistinguishable from a generic desktop program. The mark uses the same
visual language as the plotter views so it remains recognizable in the
taskbar.

## Implementation

- Added a transparent 256×256 SVG master with simple geometry that survives
  reduction to 16 px.
- Exported the mark at 16, 20, 24, 32, 40, 48, 64, 128, and 256 px and packaged
  all nine PNG frames into `ConverterV2.AppIcon.ico`.
- Set the Host `ApplicationIcon` so Windows embeds the icon in the executable.
- Added the ICO as a WPF resource and assigned it to `MainWindow.Icon` so the
  title bar, taskbar, and Alt-Tab presentation use the same artwork.

## Verification

- Release build completed with zero warnings and zero errors.
- Extracting the executable's associated icon returned the new dark tile,
  cyan ring, XY cross, and orange pen point; the ICO contains all nine intended
  frame sizes.
- The relaunched Host (PID `19940`) is responding, exposes distinct non-null
  small and large window-icon handles, and shows `ConverterV2.AppIcon` in the
  title-bar/taskbar surfaces.
- The first Release test pass reported 505/506 because the unrelated
  `Commissioning_endpoints_require_lease_and_exact_confirmation` process test
  exceeded its two-second Sender startup health timeout. An immediate full
  rerun passed **506/506** with no changes.

## Struggles and rejected approaches

- The first SVG draft used `feDropShadow`, which this Inkscape renderer did not
  support. The final SVG uses `feGaussianBlur`, `feOffset`, `feColorMatrix`, and
  `feMerge`, which render consistently through Inkscape 1.4.
- A raster generation workflow was skipped because a small application icon
  needs deliberate geometry and sharp small-size edges; the checked-in SVG is
  the editable source.

## Risks and follow-up

- No runtime or hardware behavior changed. Future palette or mark changes must
  update both the SVG master and checked-in multi-resolution ICO.
- The initial process-test timeout is an existing timing sensitivity in test
  infrastructure, not caused by this asset change; the unrelated full-suite
  rerun passed.

## Files

- `v2/src/ConverterV2.Host/Assets/ConverterV2.AppIcon.svg`: editable vector
  source and design intent.
- `v2/src/ConverterV2.Host/Assets/ConverterV2.AppIcon.ico`: checked-in Windows
  icon containing nine resolutions.
- `v2/src/ConverterV2.Host/ConverterV2.Host.csproj`: executable icon embedding
  and WPF resource inclusion.
- `v2/src/ConverterV2.Host/MainWindow.xaml`: explicit window icon assignment.
- `v2/README.md` and `docs/project/ENGINEERING_LOG.md`: current-state and
  deployment record.
