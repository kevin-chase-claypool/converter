---
id: WSW-20261221-012
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/Services/NativeTitleBarTheme.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml.cs
  - v2/src/ConverterV2.Host/MainWindow.xaml
tags:
  - converter-v2
  - windows
  - wpf
  - title-bar
  - dwm
  - dark-theme
  - chrome
related:
  - WSW-20261221-010
---

# Match the Converter V2 title bar to the dark application header

## Summary

Converter V2's native Windows title bar now uses the same dark palette as the
application header instead of the default white system chrome:

- Caption/background: `#0B1520`.
- Title text: `#EAF2F8`.
- Window border: `#253B4D`.

The title remains native, so minimize, maximize, close, snapping, and system
window behaviour are unchanged.

## Reason

The operator reported that the title bar was still white while the rest of the
workflow shell was dark. WPF does not theme the non-client window chrome from
the application's XAML palette, so the default Windows light title bar remained
above the `#0B1520` application header.

## Implementation

- `NativeTitleBarTheme` applies DWM attributes after the main window creates
  its HWND in `OnSourceInitialized`.
- It enables immersive dark mode using attribute 20 and falls back to the
  pre-Windows-10-20H1 attribute 19 when needed.
- On Windows 11 it also requests exact DWM caption, text, and border colours.
  These attributes use `COLORREF` `0x00BBGGRR` values and override the neutral
  dark-mode caption with the application's own palette.
- Unsupported exact-colour attributes are ignored by DWM while the immersive
  dark fallback remains applied, preserving compatibility with older supported
  Windows versions.
- No custom chrome is introduced, so native hit testing and system commands are
  preserved.

## Verification

- Debug and Release builds completed with **0 warnings, 0 errors**.
- Debug suite: **454/454 passed**.
- Release suite: **454/454 passed** when run serially.
- Live Release WPF capture confirmed the active title bar rendered in
  `#0B1520` beneath the application header, with readable light title text and
  matching border.

## Struggles and rejected approaches

- Running Debug and Release suites concurrently caused one Release
  `SenderApiClientProcessTests` loopback startup check to miss its 2-second
  health timeout while the other suite competed for the same real-process test
  path. The Release suite passed 454/454 when rerun alone; this was test-run
  contention, not a title-bar regression.
- A fully custom `WindowChrome` title bar was rejected because it would
  reimplement native caption buttons, drag/snap behaviour, accessibility, and
  DPI handling for a purely visual requirement.
- Setting only `Window.Background` was rejected because WPF background does not
  paint the operating system title bar.

## Risks and follow-up

- Exact caption/text/border colour attributes are a Windows 11 facility.
  Windows 10 receives immersive dark mode rather than the exact Converter V2
  palette. The application currently targets Windows and uses native DWM
  behaviour for the supported Windows environment.

## Files

- `v2/src/ConverterV2.Host/Services/NativeTitleBarTheme.cs`: DWM attribute
  constants and application helper.
- `v2/src/ConverterV2.Host/MainWindow.xaml.cs`: applies the theme when the
  window handle is initialized.
- `software/README.md` and `v2/README.md`: current window-chrome behavior.
- `docs/project/ENGINEERING_LOG.md`: milestone and verification evidence.
