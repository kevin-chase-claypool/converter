# Converter V2 Native CMYK Fixed-Angle G-code

## Status

Converter V2 can still turn a prepared CMYK image into four
`rectilinear`, `lines`, `crosshatch`, `halftone`, `gyroid`, `contours`,
`stipple`, `tsp`, or Wave channel programs using one initial bed tilt per ink
followed by X/Y-only motion. This is now an internal/low-level native parity
API, not a CMYK workspace route: per-ink parked angles gave the fam3 files
different A trajectories and produced physical registration drift.

The desktop workspace and normal CMYK publication path use
[`CONVERTER_V2_CMYK_SHARED_A_GCODE.md`](CONVERTER_V2_CMYK_SHARED_A_GCODE.md)
for all eleven production styles. The contract below remains authoritative
only for direct callers and isolated fixed-angle generator tests.

## Pipeline

```text
prepared CMYK image
  -> four rectilinear/lines/crosshatch/halftone/gyroid/contour/stipple/TSP/Wave screens
  -> absolute per-pen XY offsets
  -> shared page-frame recentering
  -> common X0 Y0 A0 origin
  -> one per-ink fixed-bed tilt
  -> X/Y-only travel, drawing, and G53 park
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

Every direct fixed-angle style uses the same cumulative parked bed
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
- The CMYK workspace and normal export service route to the shared-A generator
  instead; fixed parked angles must not be reintroduced as a workspace option
  without a pointwise common-A replacement.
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

The complete .NET suite passes `379/379`.
