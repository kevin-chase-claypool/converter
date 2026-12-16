# Converter V2 Native CMYK Fixed-Angle G-code

## Status

Converter V2 now turns a prepared CMYK image into four `rectilinear`, `lines`,
`crosshatch`, `halftone`, `gyroid`, `contours`, `stipple`, `tsp`, or Wave
channel programs using one initial bed tilt per ink followed by X/Y-only
motion. Every program explicitly establishes the same `X0 Y0 A0` G54 origin
before its tilt. The generated set contains shared registration crosses,
audit-compatible identity headers, raw or per-channel row-locked compensation,
and can be passed directly to the native CMYK publisher.

All eleven production CMYK workspace styles use this fixed-angle generator.
The companion [`CONVERTER_V2_CMYK_SHARED_A_GCODE.md`](CONVERTER_V2_CMYK_SHARED_A_GCODE.md)
remains available only as an internal native parity generator and is no longer
selectable in the desktop workspace.

## Pipeline

```text
prepared CMYK image
  -> four rectilinear/lines/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave screens
  -> absolute per-pen XY offsets
  -> shared page-frame recentering
  -> common X0 Y0 A0 origin
  -> one per-ink fixed-bed tilt
  -> X/Y-only travel, drawing, and G53 park
  -> optional raw or per-channel row-locked bed compensation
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
A(initial tilt) = bed angle * drive ratio
```

`P` is in the registered Y-up paper/page frame: `+X` is right/east and `+Y`
is up/north. The shared `CmykImageSampling` accessor maps top-down source
bitmap rows into that frame, so the same source feature produces the same
page point for all four channel screen angles. Undoing each channel's parked
bed rotation therefore overlays all four programs without mirroring or
channel-specific rotation. Registration names match this frame: NW/NE are at
high Y and SW/SE at low Y.

A is commanded only at the common origin and on the one initial tilt line
(omitted when the bed angle is zero). The controller's modal A state holds
that angle for the complete channel; no subsequent travel, draw, or park move
contains an A word. The bed angle restores the page-space image while changing
only the ink's screen direction.

Every production fixed-angle style uses the same cumulative parked bed
angles—Black `0`, Yellow `22.5`, Cyan `45`, and Magenta `67.5` degrees—so
successive layers step by `22.5` degrees with Black as the no-tilt program.
Screen orientation angles remain style-specific. Ordinary patterns use C22.5,
M67.5, Y0, and K45 degrees; the Wave styles share one seed, and `waves_color`
uses the machine-Y complements `(90 - bed) mod 180`:

| `waves_color` ink | Paper screen angle | Initial bed tilt | Mapped machine row |
|---|---:|---:|---:|
| Cyan | 45 deg | 45 deg | 90 deg (machine Y) |
| Magenta | 22.5 deg | 67.5 deg | 90 deg |
| Yellow | 67.5 deg | 22.5 deg | 90 deg |
| Black | 90 deg | 0 deg | 90 deg |

Thus machine Y advances along the sinusoid rows and machine X carries the
sinusoidal amplitude. The other Wave styles retain equal screen and bed maps.
The legacy `waves` and `waves_zero` diagnostics retain their ordinary screen
orientation map and per-channel seed offsets while still using the cumulative
fixed bed schedule.

`CmykScreenAngles` owns those default and explicit angle maps for fixed-angle
generation, low-level shared-A parity, and the desktop four-ink preview so the
screen, bed, and preview contracts cannot diverge.

The desktop workspace maps its four per-ink X/Y corrections to absolute pen
offsets. `CmykPenOffsets` supplies the same validated copies to the live
preview, which translates both marks and registration crosses before display.
An imported A0 alignment measurement stores a machine-frame pen-tip
displacement `D`; for a fixed parked bed angle `theta`, the workspace applies
the paper correction `O = -R(-theta) D`. Yellow and legacy cyan reference
files are both valid; Yellow is the production reference for the Y-C-M-K
print order, so its offset is zero and cyan/magenta/black are rotated into
their own parked frames.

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
`IncludeRegistrationMarks` defaults on; when disabled, no crosses are emitted
or shown in preview.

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
- explicit common-origin move `G1 X0 Y0 A0 F<travel> (travel)`;
- one optional initial tilt `G1 X0 Y0 A<bed*ratio> F<travel> (travel)`;
- no A word in any subsequent travel, draw, or `G53` park move;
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
`0.05 mm` RMS gates when fiducials are enabled. With fiducials disabled,
identity and motion checks still run, while registration is reported as
`Evaluated=false`, `not_evaluated`, and physically unverified.

For Wave compensation with row locking enabled, each channel gets the
projection for its own paper screen angle at its own fixed bed angle. The
projection averages the full bed-frame correction across the perpendicular at
each along-row coordinate, represents that vector in the declared screen basis
for interpolation, reconstructs it back to bed coordinates, subtracts its
common-domain mean, and rotates it by the parked angle. Every parallel row
therefore receives the same displacement at that row coordinate. P100 owns
centered registration and the raw profile cannot translate the four parked
row sets independently. The maximum projection reach reserve is shared by all
four planning headers, and the auditor reconstructs the same one-angle
projection from the expected screen and bed angle maps.

An audit failure is terminal and no program set is returned. A successful set
can be supplied unchanged to `CmykSetPublisher`.

## Safety and limits

- Manual artwork placement is required.
- `parked_a_rotates_xy` must be true.
- Wave styles default to per-angle row-locked compensation. Disabling it is a
  diagnostic raw-field mode; ordinary fixed patterns use raw compensation.
- Wave generation uses the profile pen diameter, source-white mask, exact
  segment clearance, and the `100,000`-row / `2,000,000`-sample bounds.
- Every emitted artwork and cross point is checked against the compensation- and
  pen-aware native CMYK envelope.
- The generator has no controller, sender, or motion authority.
- Wave programs are checked with an asymmetric top-left source region: after
  undoing each channel's bed rotation, all four channels land in the same
  upright page quadrant, and NW/NE registration crosses remain on high Y.

## Verification

- Four programs pass the internal identity/registration audit.
- Every program begins from the identical `G1 X0 Y0 A0 F3000 (travel)`,
  performs one optional initial tilt for its configured bed angle, and emits
  no A word in later travel, draw, or park moves.
- All four `waves_color` programs place rows along machine Y and amplitude
  along machine X while retaining four distinct paper-screen angles.
- All programs declare shared frame/reach/planning/A-schedule identity.
- Registration IDs and four-mark counts are present on every ink.
- Generated programs publish through the native transaction.
- Raw compensation produces audit-clean recovered crosses.
- Row-locked Wave compensation produces four audit-clean per-angle programs
  with zero shared translation and the expected machine X/Y roles.
- Oversized pages fail the reach guard.
- Pre-cancelled generation creates no programs.
- All four saved programs pass `tools/check_gcode_motion.py --strict`.
- Focused Python fixed-angle/registration-cross tests pass `2/2`.
- Fixed-angle routing covers rectilinear, lines, crosshatch, halftone, gyroid,
  contours, stipple, TSP, and Wave styles, including crosshatch levels,
  halftone dot controls, field-contour cell caps, seeded stipple/TSP routing,
  and the complementary `waves_color` machine-Y angle map.
- Workspace export propagation includes per-ink offsets in the emitted
  registration evidence.
- Optional progress reporting names each ink's screening and planning stage,
  followed by internal audit and completion, without changing generated
  programs.

The complete .NET suite passes `404/404`.
