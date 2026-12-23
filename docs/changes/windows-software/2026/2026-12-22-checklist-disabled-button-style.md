---
id: WSW-20261222-021
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Host/MainWindow.xaml
tags:
  - converter-v2
  - print-order
  - checklist
  - wpf
  - disabled
  - styling
related:
  - WSW-20261222-019
---

# Keep disabled checklist buttons in the dark visual language

## Summary

The disabled **Send & print** checklist button no longer turns white. All
checklist buttons now use one explicit flat WPF control template: enabled
buttons remain dark, hover gets the cyan border accent, pressed gets a deeper
background, and disabled buttons stay dark with muted slate text and border.

## Reason

The final Print card was disabled because Slice and Home & Register were not
complete. Although `ChecklistButtonStyle` set a dark `Background`, WPF's
default button template replaced the disabled chrome with the system light
brush. That made the fourth card look like a different control even though it
used the same data template.

## Implementation

- Replaced the checklist button's inherited default template with a border and
  content presenter bound to the existing background, border, padding and
  foreground.
- Added explicit hover, pressed and disabled template triggers. Disabled uses
  `#162632`, `#304654` and `#718595` with opacity fixed at one.
- The style's disabled trigger remains as a property fallback for accessibility
  tools and any template consumer.

## Verification

- Release build completed with zero warnings and zero errors; Release tests
  passed **512/512**.
- A first attempt using only a `Style.Trigger` did not change rendering because
  the theme template still supplied the disabled chrome. Replacing the template
  fixed it.
- Rebuilt and relaunched Host PID `40832`; live WPF screenshot shows all four
  cards dark, with the disabled Print button visually muted rather than white.

## Struggles and rejected approaches

- Removing the command gate or making Print appear enabled was rejected; the
  button must remain disabled until its prerequisites pass.
- Reusing the native disabled presentation was rejected because it breaks the
  dark checklist palette and makes Print look like a separate widget.

## Risks and follow-up

- No command, evidence, safety or hardware behavior changed.
- If keyboard focus styling is later expanded, it should be added to this
  template rather than reintroducing theme chrome.

## Files

- `v2/src/ConverterV2.Host/MainWindow.xaml`: explicit checklist button template
  and state triggers.
- `v2/README.md` and `docs/project/ENGINEERING_LOG.md`: current-state and
  verification records.
