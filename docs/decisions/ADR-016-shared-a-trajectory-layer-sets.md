# ADR-016: Choose a common A strategy for separate layer files

- Status: accepted and implemented
- Date: 2026-12-02
- Extended: 2026-12-03
- Updated: 2026-12-04

## Context

Multi-pass SVG layers can share the same G54 page center and still fail to
overlay because each file independently seeds the rotating-bed planner from its
own ink geometry. In the Picture2Plotter four-layer workflow, Magenta reached
approximately `-2541..+1945` motor degrees while drawing; Yellow stayed near
zero. The same failure mode remained possible in the CMYK tab because each
screen angle produced a different A trajectory even though the G54 frame was
common.

The page and bed boundary establish the geometric origin and reachable radius.
They do not establish what bed angle the planner will command at each paper
coordinate.

## Decision

The Convert page provides **Convert 4-Layer SVG Set...** for four external SVG
layers in Cyan, Magenta, Yellow, Black order. It uses fixed per-layer bed
angles. The Photo-based CMYK save path retains the shared rotating-A contract
for ordinary screens.

- All four SVGs must declare the same physical page size.
- One page-center frame and one scale are applied to every layer.
- The four-layer SVG action holds A fixed at K `0`, Y `22.5`, C `45`, and
  M `67.5` bed degrees.
- Each layer is pre-rotated into its fixed bed frame, so the paper-space image
  remains stationary while the sinusoid direction changes.
- Every four-layer SVG file has one startup A command and no later A word.
- The Photo-based CMYK save path evaluates the longest scanline and selects
  one least-demanding non-stationary A trajectory for ordinary screens.
- Ordinary CMYK layers sample that trajectory by paper X coordinate.
- The normal machine reach, pen envelope, bed-step, A-rate, and path-tolerance
  guards remain authoritative for every output file.
- Four separate G-code files and a set manifest are written. They are not
  concatenated.
- The common page frame is recorded in every G-code header. Fixed-angle SVG
  layers record one per-layer `fixed-bed-angle-<ink>-<angle>` identity instead
  of one shared `shared-a-*` fingerprint.
- CMYK retains its per-ink screen angles and row-locked compensation
  projections, but no longer lets those angles independently seed A planning.
- All three production CMYK Wave styles are explicit exceptions. They set one
  prescribed stationary A angle per file (`K 0`, `Y 22.5`, `C 45`,
  `M 67.5` bed degrees) and emit X/Y-only motion afterward. Each paper-frame
  screen is pre-rotated into the bed frame, so the parked bed restores the
  image position while leaving only the sinusoid direction tilted.
  Registration crosses follow the same bed-frame transform.
- CMYK set manifests advance to version 7 and record the actual shared
  trajectory as well as its identity.

## Consequences

Ordinary CMYK layers cannot silently receive a more aggressive A schedule than
the rest of the set. Fixed-angle external SVG layers instead guarantee one
stationary image and a known ink direction per file.

The selected trajectory is a software-coordinate contract. It does not prove
pen-tip registration, ink spread, bed runout, backlash, or paper movement;
those still require a physical four-color coupon and full print.

The stationary Wave exception shares a `fixed-bed-angle-*` family rather than a
dynamic `shared-a-*` fingerprint for all three production modes. Every file
records its one startup A command, the prescribed angle map, and
`parked_a_rotates_xy: true`. Save and the Wave checker reject any later A
motion or a mismatched angle.

## Verification

- Synthetic four-layer tests prove every planned point samples the same
  schedule and every emitted program remains inside the machine boundary.
- A real four-layer smoke test using `pen1.svg` through `pen4.svg` produced
  one fingerprint (`shared-a-02d6cbe18e57`), maximum path radius `162.8 mm`,
  zero over-tolerance moves, and a `0.158 deg` bed-trajectory peak.
- The Picture2Plotter page-frame regression run produced one non-stationary
  schedule (`shared-a-4ddcba5cf66b`) with common A ranges across all four
  layers and four strict motion-checker passes. It also proved that the
  schedule and saved-program audit must operate in page-centered/bed-frame
  coordinates respectively. See `WSW-20261202-002`.
- The CMYK shared-A regression proves all four emitted headers carry one
  `shared-a-*` identity and one schedule sample at a common paper coordinate.
- A current MainWindow CMYK `waves_even` smoke run produced
  `shared-a-597dc4ac571a` for Cyan, Magenta, Yellow, and Black; all four files
  passed `tools/check_gcode_motion.py --strict`.
- `WSW-20261203-004` extends the stationary-angle contract to `waves_even`.
  Its real Qt preview at `2.75 mm` effective pitch shows four different
  sinusoidal families while each emitted program retains one startup A angle
  and X/Y-only drawing.
- `WSW-20261203-005` corrects the image transform: each paper-frame screen is
  pre-rotated into the bed frame, so bed A restores the shared image position
  while only the screen direction changes. The same fixed-image contract covers
  tone-density fidelity.
- `WSW-20261204-003` applies the fixed-angle rule to the four-layer SVG action.
  The regenerated Picture2Plotter sample holds K/Y/C/M at
  `0/22.5/45/67.5` degrees, emits one A start per file, and passes the strict
  motion checker on all four programs.
- The full converter suite passes `776` tests with one expected skip.

## Related records

- `WSW-20261202-001`
- `WSW-20261202-002`
- `WSW-20261203-001`
- `WSW-20261203-004`
- `WSW-20261203-005`
- `WSW-20261204-003`
- ADR-010
- ADR-013
