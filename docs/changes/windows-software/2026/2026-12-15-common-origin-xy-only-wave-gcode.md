---
id: WSW-20261215-004
date: 2026-12-15
category: windows-software
affected_categories:
  - windows-software
status: verified
components:
  - converter-v2
  - native-cmyk
  - fixed-angle-gcode
  - waves-color
  - preview
  - tests
tags:
  - converter-v2
  - cmyk
  - fixed-angle
  - shared-origin
  - xy-only
  - machine-y
  - amplitude
  - tests
related:
  - ADR-056
  - ADR-085
  - ADR-090
  - ADR-091
  - WSW-20261215-003
---

# Share the fixed-angle origin and make wave rows travel along machine Y

## Summary

Every fixed-angle CMYK program now starts from the same `X0 Y0 A0` origin,
performs one channel-specific initial A tilt, and contains no A words in any
subsequent travel or draw move. For `waves_color`, paper screen angles
complement the C45/M67.5/Y22.5/K0 initial tilts so every plate’s machine-space
rows travel along Y and X carries sinusoid amplitude.

## Reason

The operator needs four files printed sequentially from one registration
frame. The X motor is lightest and should carry sinusoidal amplitude; the Y
motor is heaviest and should carry row progression. The bed should make one
initial tilt for each color and otherwise remain stationary during the print.
Previously, A was repeated on every move and equal screen/bed angles only put
cyan rows on machine Y.

## Implementation

- Add an explicit common-origin travel `G1 X0 Y0 A0 F<travel> (travel)` to
  every fixed-angle program after G54 and pen-clear handshakes.
- Emit one initial tilt at X0,Y0 when the channel bed angle is nonzero:
  `G1 X0 Y0 A<bedAngle*driveRatio> F<travel> (travel)`.
- Remove A from all later travel, draw, and G53 park moves; controller modal A
  holds the initial tilt.
- Keep the shared G54/frame center/registration/compensation identity and G53
  park.
- For `waves_color`, keep initial bed tilts C45/M67.5/Y22.5/K0 and default
  paper screen angles to `(90 - bedAngle) mod 180`:
  C45/M22.5/Y67.5/K90. Combined mapping is 90 degrees, aligning rows with
  machine Y and amplitude with machine X.
- Keep other fixed-angle and legacy Wave angle maps unchanged.

## Verification

- Release and Debug suites pass `361/361`; Release build has zero warnings and
  zero errors.
- Generator tests verify identical A0 origins, one initial tilt, no later A
  words, and `screen + bed = 90 deg` for all four color plates.
- Golden Sunset Manual 152% export: four audited programs, `1,419` marks /
  `417,637` points, manifest pass, zero configured-reach problems, maximum ink
  radii K `177.022`, C `176.991`, M `176.950`, Y `176.875 mm`.
- Actual saved-file check: common `G1 X0 Y0 A0 F3000 (travel)`; initial tilts
  C `A541.4958`, M `A812.2437`, Y `A270.7479`, K `A0`; zero A words after the
  initial sequence. Longest row machine spans are C `(1.04,174.62)`,
  M `(3.30,352.37)`, Y `(3.05,351.78)`, K `(2.41,336.20) mm`.
- WPF/OpenGL runtime probe passes `64/64`, complete framebuffer, `NoError`.

## Struggles and rejected approaches

- Repeating a constant A word on every move met numeric equality but did not
  satisfy the operator’s XY-only post-tilt motion requirement.
- Using screen angle equal to bed angle made only cyan rows vertical in
  machine space; magenta/yellow split motion across X/Y and black used X for
  row progression.
- Requiring every cyan row to use the same amplitude as yellow would break
  color reproduction and necessity masking. X is assigned amplitude for every
  ink; its total distance follows each ink’s actual oscillation.

## Risks and follow-up

- Different tilts imply different paper-space wave angles after the bed turn;
  this is intentional color screening and does not change the shared G54 or
  registration crosses.
- Physical overlay and motor load validation remain open.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`
- `v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs`
- `v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs`
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`
- `v2/tests/ConverterV2.Tests/CmykFixedAngleGCodeGeneratorTests.cs`
