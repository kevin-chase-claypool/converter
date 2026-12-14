# Converter V2 Native CMYK Fixed-Angle G-code

## Status

Converter V2 now turns a prepared CMYK image into four `rectilinear`, `lines`,
`crosshatch`, `halftone`, `gyroid`, `contours`, `stipple`, `tsp`, or Wave
channel programs using one fixed bed angle per ink. The generated set contains
shared registration crosses, audit-compatible identity headers, raw
compensation when configured, and can be passed directly to the native CMYK
publisher.

Ordinary screens that should rotate A through one set-wide schedule use the
companion [`CONVERTER_V2_CMYK_SHARED_A_GCODE.md`](CONVERTER_V2_CMYK_SHARED_A_GCODE.md).
The four production Wave styles stay on this fixed-angle generator.

## Pipeline

```text
prepared CMYK image
  -> four rectilinear/lines/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave screens
  -> absolute per-pen XY offsets
  -> shared page-frame recentering
  -> per-ink fixed-bed pre-rotation
  -> optional raw bed compensation
  -> four corner registration crosses
  -> audit-compatible G-code
  -> native set identity/registration audit
  -> CmykSetPublisher
```

## Fixed-angle mapping

For page point `P`, frame center `C`, and pen offset `O`:

```text
bed = P + O - C
machine = R(bed angle) * bed + compensation
A = bed angle * drive ratio
```

The A value stays constant for the complete channel. The bed angle therefore
restores the page-space image while changing only the ink's screen direction.

Default native angles are:

| Ink | Screen / bed angle |
|---|---:|
| Cyan | 22.5 deg |
| Magenta | 67.5 deg |
| Yellow | 0 deg |
| Black | 45 deg |

Production Wave styles (`waves_even`, `waves_fixed`, `waves_fidelity`, and
`waves_color`) use their own native angle map instead: C45, M67.5, Y22.5, K0
degrees. The screen and bed maps default to that same map, and all four
channels share one Wave seed. The legacy `waves` and `waves_zero` diagnostics
retain the ordinary fixed-angle defaults and per-channel seed offsets.

`CmykScreenAngles` owns those default and explicit angle maps for fixed-angle
generation, shared-A generation, and the desktop four-ink preview so the
screen, bed, and preview contracts cannot diverge.

The desktop workspace maps its four per-ink X/Y corrections to absolute pen
offsets. `CmykPenOffsets` supplies the same validated copies to the live
preview, which translates both marks and registration crosses before display.

Callers may supply separate screen and bed angle maps, absolute pen offsets,
page dimensions, margin, frame center, screen style, crosshatch levels, and
line/screen spacing. Wave controls include path tolerance, variable-spacing
opt-in, frequency variation, period, period variation, depth intensity, and
fidelity density gain; `RespectPaperMask` defaults on. Stipple/TSP use the
profile pen diameter; a base `Seed` resolves per ink as `Seed + channelIndex`
in C/M/Y/K order.

## Registration crosses

Each channel receives four page-corner crosses named `CORNER-NW`, `CORNER-NE`,
`CORNER-SW`, and `CORNER-SE`. Every mark has horizontal and vertical arms.

The cross inset is `max(2, min(margin, 8) / 2)` and the half-arm is
`max(0.5, min(2.5, inset - 0.4))` millimetres. The declared center is the page
corner relative to the shared frame center. The configured pen offset is applied
once to the emitted points and recorded separately in the G-code comment.

## G-code contract

Each program declares:

- G21/G90/G94/G17/G54;
- theta ratio and per-channel fixed offset;
- reach guard, compensation reserve, pen radius, and planning radius;
- optional full bed-compensation fingerprint;
- `program scale 1.000000000, A schedule fixed-bed-angle-per-layer`;
- shared frame center;
- M3/M5 pen transitions and optional P115 completion handshakes;
- end park through `G53 G1`.

The planning radius reserves the profile's maximum compensation vector and
half the pen width before artwork clipping. After compensation is mapped, the
generator validates the final centerline plus pen radius against the actual
machine reach, so the reserve remains protective without rejecting valid
sub-reserve correction.

P111/P100/P116 execution is not inserted. P100 remains the physical registration
owner.

## Audit and publication

After writing the four programs, the generator immediately runs
`CmykSetAuditor`. It requires exactly four channels, a shared frame/reach/
compensation/scale/A schedule, four non-collinear crosses, one pen-offset
application, and registration residuals below the existing `0.10 mm` maximum /
`0.05 mm` RMS gates.

An audit failure is terminal and no program set is returned. A successful set
can be supplied unchanged to `CmykSetPublisher`.

## Safety and limits

- Manual artwork placement is required.
- `parked_a_rotates_xy` must be true.
- Row-locked compensation is rejected for the fixed-angle generator.
- Wave generation uses the profile pen diameter, source-white mask, exact
  segment clearance, and the `100,000`-row / `2,000,000`-sample bounds.
- Every emitted artwork and cross point is checked against the compensation- and
  pen-aware native CMYK envelope.
- The generator has no controller, sender, or motion authority.

## Verification

- Four programs pass the internal identity/registration audit.
- Every channel uses one constant A value for its configured bed angle.
- All programs declare shared frame/reach/planning/A-schedule identity.
- Registration IDs and four-mark counts are present on every ink.
- Generated programs publish through the native transaction.
- Raw compensation produces audit-clean recovered crosses.
- Oversized pages fail the reach guard.
- Pre-cancelled generation creates no programs.
- All four saved programs pass `tools/check_gcode_motion.py --strict`.
- Focused Python fixed-angle/registration-cross tests pass `2/2`.
- Fixed-angle routing covers rectilinear, lines, crosshatch, halftone, gyroid,
  contours, stipple, TSP, and Wave styles, including crosshatch levels,
  halftone dot controls, field-contour cell caps, seeded stipple/TSP routing,
  and the production Wave angle map.
- Workspace export propagation includes per-ink offsets in the emitted
  registration evidence.
- Optional progress reporting names each ink's screening and planning stage,
  followed by internal audit and completion, without changing generated
  programs.

The complete .NET suite passes `317/317`.
