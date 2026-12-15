# ADR-091: Share a common fixed-angle origin and align wave rows with machine Y

- Status: accepted
- Date: 2026-12-15
- Amended by: ADR-095
- Amends: ADR-056, ADR-085, ADR-090
- Related: ADR-058, ADR-086, ADR-087, ADR-088, ADR-089

## Context

The operator requested a four-pen workflow in which:

- every file starts from the same `X0 Y0 A0` work-coordinate origin;
- each color makes one initial parked A tilt (`C45 / M67.5 / Y22.5 / K0`);
- after that tilt, all travel and drawing is X/Y only;
- the lightest motor, X, carries sinusoidal amplitude while the heaviest
  motor, Y, carries row progression.

The prior fixed-angle G-code wrote the same `A` word on every travel and draw
move. That was numerically constant but did not meet the XY-only post-tilt
motion contract. In addition, using the same angle for paper screening and
bed pre-rotation produced machine-space row directions of `2 * angle`, so only
cyan had rows aligned with machine Y.

## Decision

- Every fixed-angle CMYK program first commands the common work-coordinate
  origin:

  ```text
  G1 X0 Y0 A0 F<travel> (travel)
  ```

  It then performs at most one initial tilt at `X0,Y0`:

  ```text
  G1 X0 Y0 A<bedAngle * driveRatio> F<travel> (travel)
  ```

  The second line is omitted when the channel tilt is zero. After that line,
  all travel, draw, and end-park moves contain only X/Y—no A word is emitted.
- All four files retain one shared G54 frame, frame center, registration
  crosses, reach envelope, and compensation identity. Each file explicitly
  re-establishes the same `X0 Y0 A0` origin before its own initial tilt, so
  sequential files share one registration and origin frame.
- Keep the `waves_color` initial bed tilts at C45 / M67.5 / Y22.5 / K0
  degrees. For this screen only, default paper-space screen angles are the
  machine-Y complements `(90 - bedAngle) mod 180`:

  | Ink | Paper screen angle | Initial bed tilt |
  |---|---:|---:|
  | Cyan | 45 deg | 45 deg |
  | Magenta | 22.5 deg | 67.5 deg |
  | Yellow | 67.5 deg | 22.5 deg |
  | Black | 90 deg | 0 deg |

  The mapped machine direction is `bed + screen = 90 deg` for every ink.
  Machine Y therefore runs along each sinusoid row, and machine X carries
  sinusoidal amplitude. The other fixed-angle and legacy Wave screens retain
  their prior angle maps.
- Preserve `fixed-bed-angle-per-layer`, `parked_a_rotates_xy`, P100 ownership,
  optional raw compensation, the G53 park, and all existing audits. In the
  G53 park no A word is emitted.

## Consequences

- Each file contains exactly one bed tilt after its common A0 origin; all
  subsequent motion is X/Y only.
- All four files begin from and reference the same X0 Y0 A0 origin and G54
  registration frame, enabling sequential four-pen overlay.
- Machine-space rows are vertical for all four inks. X carries oscillation
  amplitude; Y carries row progression. The amount of X travel still depends
  on signal frequency, amplitude, and necessity masking (for example, sparse
  near-straight cyan rows necessarily move X less than Y).
- Paper-space wave angles remain four distinct values, but `waves_color` now
  uses complementary screen angles rather than equal screen/bed angles.
- Physical four-pen overlay validation remains open.

## Verification

- Debug and Release suites pass `361/361`.
- The generator regression verifies every program starts with the same
  `G1 X0 Y0 A0 ... (travel)`, performs only its configured initial tilt, emits
  no A word afterward, and maps each `waves_color` screen+bed angle sum to
  90 degrees.
- Golden Sunset Manual 152%, 4 mm, 512 px export publishes four audited
  programs (`1,419` marks / `417,637` points), manifest pass, zero
  configured-reach problems. Maximum ink radii are K `177.022`, C `176.991`,
  M `176.950`, Y `176.875 mm` inside `177.8 mm`.
- Saved 152% G-code inspection confirms:
  - every file begins with `G1 X0 Y0 A0 F3000 (travel)`;
  - one initial tilt follows: C `A541.4958`, M `A812.2437`,
    Y `A270.7479`, K `A0`;
  - no subsequent move contains an A word;
  - longest machine-space row spans are C `(X 1.04, Y 174.62)`,
    M `(3.30, 352.37)`, Y `(3.05, 351.78)`, and K `(2.41, 336.20) mm`,
    confirming Y row travel and X amplitude for every ink.
- Golden Sunset 152% preview coverage is
  `0.078 / 0.507 / 0.588 / 0.402` against target
  `0.132 / 0.507 / 0.589 / 0.366`; channel/global correlation and MAE are
  `0.632/0.747/0.150` at 2 px, `0.791/0.863/0.104` at 3 px,
  `0.903/0.930/0.077` at 6 px, and `0.922/0.942/0.065` at 12 px.

## Files

- `v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs`:
  common origin, one-time A tilt, X/Y-only subsequent motion.
- `v2/src/ConverterV2.NativePlanning/CmykScreenAngles.cs`: complementary
  `waves_color` paper angles for machine-Y rows.
- `v2/src/ConverterV2.NativePlanning/CmykScreenPreviewGenerator.cs`: matching
  preview angle resolution.
- `v2/src/ConverterV2.Host/ViewModels/CmykWorkspaceViewModel.cs`: operator
  motion hint.
- Generator tests and current-state documentation.
