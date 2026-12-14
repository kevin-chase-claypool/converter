# Converter V2 Native Convert Slice

## Status

The first native Convert vertical slice is executable through the WPF host.
Python remains authoritative for production profiles outside the explicit
native capability.

## Capability

| Setting or feature | Initial native support |
|---|---|
| Artwork placement | Manual, source-page frame |
| SVG geometry | Supported typed outlines flattened at the configured tolerance |
| SVG diagnostics | Native rejects the artwork rather than omitting unsupported constructs |
| Fill/hatch | All current non-tone shape fills through terrain, plus rendered-tone `sine_gradient`; other image-tone fills fallback |
| Geometry post-processing | Native simplification, open-endpoint joining, intersection routing, reversal, and greedy ordering |
| Bed compensation | Native raw field, row-lock projection, and coordinated four-angle set |
| CMYK set release | Native identity audit, registration-mark recovery, manifest, and rollback-safe publication |
| CMYK image preparation | Native raster decode, EXIF orientation, alpha-over-paper, page fit, bounded resample, tone controls, depth/paper masks, and composite-aware separation |
| CMYK screen families | Native rectilinear, adaptive lines, crosshatch, variable-radius halftone, gyroid, tonal contours, stipple, TSP, and all Wave styles |
| CMYK fixed-angle set | Native four-channel G-code, shared registration crosses, raw compensation, internal audit, and publisher handoff |
| CMYK shared rotating-A set | Native paper-X theta schedule, prescribed-theta rTheta/DP/greedy/tangent motion, raw or row-locked compensation, shared registration, audit, and publisher trajectory evidence |
| Desktop CMYK export | Prepare-stage WPF CMYK tool for one image, core screen/motion/page controls, source preview, background generation, audit, four-file publication, and output-folder handoff |
| Pen contract | M3/M5, optional `G65 P115`, no Z |
| Bed motion | Fixed XY, optimized rTheta, and tangent |
| Contour order | Greedy nearest-endpoint travel order after optional geometry transforms |
| Theta resolver | Native rTheta, Viterbi DP, and greedy |
| Center hold / reversal park | Native hold behavior without changing bed-frame artwork |
| Registration execution | Not emitted; plan is derived from the selected bed motion |
| Reach guard | Native preflight before output |
| Cancellation | Checked during read, contour build, ordering, and motion planning |
| Progress | Ordered stage updates through `PlanningProgress` |

`NativePlannerBackend.GetCapability()` is the explicit interface for this
decision. A feature is added by removing a rejection only after its tests and
parity scenario exist.

Geometry preparation details are in
[`CONVERTER_V2_GEOMETRY_POSTPROCESSING.md`](CONVERTER_V2_GEOMETRY_POSTPROCESSING.md).
Rotating-motion details and safety bounds are in
[`CONVERTER_V2_RTHETA_MOTION.md`](CONVERTER_V2_RTHETA_MOTION.md).
Compensation loading, mapping, subdivision, and reach reserve are in
[`CONVERTER_V2_BED_COMPENSATION.md`](CONVERTER_V2_BED_COMPENSATION.md).
CMYK set auditing and publication are in
[`CONVERTER_V2_CMYK_SET_PUBLICATION.md`](CONVERTER_V2_CMYK_SET_PUBLICATION.md).

## Motion program

The native planner emits a `MotionProgram` containing:

- ordered `Travel`, `PenDown`, `Draw`, and `PenUp` events;
- start/end X/Y/A machine positions;
- the corresponding bed point and bed angle;
- contour index, duration, and strategy comment;
- diagnostics, draw/travel length, estimated duration, and registration plan.

`NativeGCodeWriter` consumes the event sequence. Saved G-code readback now
reconstructs the same shared contract for planned-motion playback; see
[`CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md`](CONVERTER_V2_PLANNED_MOTION_PLAYBACK.md).

## G-code contract

The native writer emits:

```text
G21
G90
G94
G17
G54
G0 F<travel>
M5
G65 P115 Q0 A1 W2
...
G1 X Y A F<travel> (travel)
M3
G65 P115 Q1 B12 A1 W2
G1 F<draw>
G1 X Y A F<draw> (x_theta | y_theta | tangent | hold)
M5
G65 P115 Q1 A1 W2
...
M65 P0
G65 P115 Q0 A3 W1
M64 P0
G53 G1 X Y F<travel> (park home)
M2
```

`G65 P115` commands are omitted when the toolhead handshake is disabled.

The writer does not emit P111, P100, or P116 in normal artwork G-code.
Registration remains a controller/HMI action. The selected fixed-bed profile
reports the center-only registration contract in the native artifact. Native
rotating-bed profiles report the center-and-outer-index contract.

## Capability routing

```text
HybridPlannerBackend
  -> NativePlannerBackend
       supported   -> native output
       unsupported -> NativePlanningNotSupportedException
                           |
                           v
                    PythonPlannerBridge
```

Only an explicit unsupported-capability result triggers fallback. Invalid
settings, cancellation, I/O failures, or native safety rejection remain
terminal errors.

The successful `PlanningResult.Backend` identifies which adapter produced the
job. The UI planning summary displays that identity.

## Safety

- Planning envelope is `min(bed radius - margin, reach) - pen radius`.
- Any native point outside the envelope rejects the complete plan.
- Unsupported SVG constructs reject the plan.
- Unsupported fill, Z, DP/greedy resolver, or
  `parked_a_rotates_xy = false` settings reject the native capability before an
  output file is created.
- Rotating moves are subdivided in the bed frame, hold the bed for oversized
  steps, and use the same controller A-rate/tangential-speed bounds as Python.
- Compensation is added after nominal bed-angle selection, uses bed-frame
  angular interpolation, reserves its maximum correction in the reach guard,
  and rejects any final compensated point outside the ink envelope.
- Rendered-tone `sine_gradient` requires an explicit image-tone source, uses a
  bounded SVG/raster darkness surface, and shares fill statistics, contour
  ordering, reach validation, G-code, readback, and playback with shape fill.
- A CMYK set is blocked before file replacement unless all four programs share
  frame/reach/compensation/A-schedule identity and recover to the same
  non-collinear registration marks after raw or row-locked compensation is
  inverted. P100 remains the physical registration owner.
- Native CMYK separation validates finite RGB input, clamps nominal or custom
  ink transmittances, bounds total ink, applies GCR/weights/gamma, and checks
  cancellation every 4096 pixels.
- Native image preparation caps requested resolution at 4096 and prepared
  allocation at 16,777,216 pixels, never upscales a source beyond its original
  dimensions, and explicitly composites alpha over paper white.
- Native rectilinear screen marks are page-space only and are bounded to
  100,000 rows, 2,000,000 samples, and 250,000 connected marks.
- Crosshatch allows at most `max(1, levels - 1)` families and accepts connected
  chains only after the configured pen-cycle reduction threshold is met.
- Halftone inflates pitch rather than dropping marks above its cap and bounds
  overdraw to one-to-three deterministic passes.
- Field-contour screens cap their sampling grid, use canonical marching-squares
  crossings, and thin level stacks at half-spacing separation.
- Stipple/TSP use Python-compatible seeded MT19937 sampling, bounded attempt
  and point budgets, and a deterministic nearest-neighbor TSP route.
- Wave screens preserve equidistant, fixed-baseline, fidelity-density, and
  opt-in legacy geometry with source-white gating, exact pen clearance,
  explicit row metadata, and 100k-row / 2m-sample limits.
- Fixed-angle CMYK G-code requires manual placement and
  `parked_a_rotates_xy=true`, rejects row-locked compensation, applies one
  constant A per channel, and validates all ink/cross points against the native
  compensation- and pen-aware envelope.
- Shared rotating-A CMYK selects one least-demanding guide trajectory across
  all four channels, samples it by paper X, applies per-angle raw or row-locked
  compensation, subdivides by polar/compensation/schedule-step limits, and
  validates every emitted endpoint against the common planning envelope.
- No native fallback occurs after native execution has begun and failed.

## Verification

- G-code contract and motion-event assertions.
- Registration-plan derivation.
- Python reference maximum-radius comparison within `0.10 mm`.
- Pre-cancelled operation creates no output.
- Excessive scale triggers the reach guard.
- Hybrid routing selects native for supported profiles and Python only for
  explicit unsupported capabilities.
- Complete .NET suite: `279/279`.
