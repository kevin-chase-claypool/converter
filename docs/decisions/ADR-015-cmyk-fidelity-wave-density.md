# ADR-015: Separate Wave fidelity tone density from broad depth and local contrast

- Status: accepted and implemented
- Date: 2026-11-27
- Updated: 2026-12-03

## Context

The production Variable-depth Wave mode kept one continuous stroke on every
candidate row at a common baseline pitch. With a `0.90 mm` pen and a final
pitch near `1.26 mm`, one row contributes roughly 70% area coverage before
waveform curvature. Pen-plus-edge clearance limits how much independent row
motion can increase or decrease that coverage. The continuous screen therefore
has a narrow density range even when separation and waveform shape are
correct. On the owner's portrait, the corrected software separation had a
suitable target CMYK range while the screened composite remained substantially
too dark, and local ink coverage correlated poorly with the requested tone.

Transparent source pixels and the nominal process-ink response were also not
shared consistently through image preparation, separation, and preview. A
transparent PNG could become a false black field, and the solver could target
a different ink model from the renderer.

## Decision

CMYK image preparation composites transparency over paper white, applies EXIF
orientation, and converts valid embedded ICC profiles to sRGB before tone
analysis. CMYK separation solves against the same nominal or measured
process-ink multiply model used by the shared preview.

Add a separate production style,
**Variable-depth Wave - fidelity (tone density)** (`waves_fidelity`). It
separates absolute ink quantity from immediate image contrast:

- Candidate rows remain on the uniform baseline lattice
  `y_i = y0 + i * pitch`.
- A deterministic ordered threshold keyed by ink seed, row index, and
  along-row density cell controls whether each row's cell contributes.
- Shared normalized scene darkness controls the row-retention probability.
  The visible 5th-95th percentile range is mapped to `0-1` so compressed
  mid-tones still produce different densities. Each ink's smoothed coverage
  remains the independent mask that decides whether that pen can draw.
- A **Wave density** gain applies a bounded square-root response. It changes
  how many candidate rows survive without moving the baselines or changing
  pitch; higher values fill sparse areas while preserving the dark/light row
  ordering, and lower values deliberately open them. Above `100 %`, a
  mid-tone-centred smooth expansion makes shadow cells fill substantially
  faster than highlight cells. High-gain retention is capped at `72 %` so a
  tight shadow field keeps enough alternate-row gaps for nested amplitude.
- Density cells are about `0.75 x` one row pitch, clamped to `0.8-1.6 mm`.
  This keeps eyes, glasses, hair, and mouth-scale structure local while the
  ordered field still produces complete short strokes rather than per-pixel
  dashes.
- Fidelity uses a tight lattice allowance of `0.01 mm` beyond the physical pen
  width; other Wave modes retain the `0.25 mm` visual edge gap. With a
  `0.95 mm` pen, the exact clearance target is `0.96 mm`, so a `0.99 mm`
  effective lattice is legal without overlap. Every emitted finite segment
  still passes the exact clearance test.
- Light areas can therefore use density below the continuous one-row floor;
  dark areas retain every row.
- Absolute smoothed scene luminance supplies the broad waveform-depth signal.
  Immediate adjacent scene-luminance differences add local amplitude spikes
  on top of that base. A uniformly dark region therefore keeps visible waves,
  while a narrow dark/light edge creates a correspondingly narrow extra
  excursion.
- The contrast sample includes one source pixel on either side of each carrier
  sample, so a one-pixel edge cannot disappear between normal output samples.
  A small dead band suppresses compression or paper-texture noise.
- Shared scene tone supplies both the broad fidelity amplitude and row
  density. Per-ink coverage is not reused as a second density signal, because
  saturated separated channels otherwise keep nearly every row and flatten
  the composite into a uniform mesh.
- Coarse cells whose adjacent scene contrast is at least `38 %` retain
  alternating rows across that cell and its immediate neighbours. This local
  row thinning gives a sharp amplitude spike enough physical room that the
  pen-plus-edge envelope does not globally flatten the complete image.
- Fidelity uses one shared scene-tone phase and displacement for every row.
  This keeps the tight nested lattice parallel and permits real waveform height
  while darker cells use shorter cycles.
- The final shortest-segment pen-plus-edge clearance check remains
  authoritative.
- Existing `waves_fixed`, `waves_even`, and diagnostic recipes retain their
  prior behavior.

The set manifest records fixed-baseline tone-density semantics, and the final
coordinate checker accepts legitimate missing row indices while proving that
all emitted baselines remain on the declared uniform grid.

## Consequences

- Wave fidelity is no longer limited to the coverage range of one continuous
  stroke per row.
- Skipped rows remain physically separated by one or more whole pitches, so
  density control cannot create a new collision case.
- Ink coverage becomes spatially discontinuous at row scale. The fidelity mode
  is a photo workflow, not a claim that every row has an equal visible gap.
- Broad tone and edge contrast now have separate but additive representations.
  A uniform dark field remains visibly wavy and also keeps more rows; a light
  field flattens and may skip rows; source white is exactly zero. A strong
  edge receives an additional local amplitude spike.
- Strong edges use roughly half the candidate rows in their local contrast
  cells. This is a deliberate coverage/definition tradeoff: it buys visible
  wave height at the live `1.265 mm` pitch, where retaining every adjacent row
  leaves only `0.095 mm` nominal row-gap headroom.
- Tone-density row gaps increase M3/M5 fragmentation relative to a continuous
  row when light regions alternate. The exact program cost must be measured
  for the selected source and pitch.
- Raising Wave density fills more of the light/mid-tone field and improves
  picture readability, but lays down more ink than the separated coverage
  target would otherwise command. It is a visual-density adjustment, not a
  claim of exact process-color amount.
- The four crossing screen angles remain a hard aesthetic limit. At a
  `0.99 mm` effective pitch and `0.95 mm` pen, the composite can show
  portrait-scale tonal structure but cannot resolve photographic facial
  detail like a continuous-tone or halftone screen.
- Tight fidelity uses one shared carrier at every row baseline, so parallel
  nested rows preserve their pitch while retaining waveform height. Opposed
  row phases would leave no legal vertical budget at this spacing.
- The software composite can approach the source more closely, but physical
  felt-tip bleed, pressure, paper absorption, registration, and machine
  following error remain outside the model.

## Verification

- Red-capable oracle tests cover source detail, CIELAB/chroma/hue error,
  per-ink coverage correlation and bias, Wave amplitude/cycles/interior
  variation, depth sensitivity, and G-code row evidence.
- Focused fidelity geometry tests verify density selection, fixed-grid
  baselines, shared nested phase, local tone-driven cycle density, all four
  screen angles, shortest-segment clearance,
  visibly tall waves over uniform dark tone, flatter light tone, monotone
  contrast-spike height, one-pixel edge preservation, and a live-pitch edge
  above `0.45 mm` median peak-to-peak.
- A real four-ink save passes the final baseline/clearance checker.
- At the saved live recipe, median row peak-to-peak rises from `0.144 mm` to
  `0.485 mm`; the sidecar oracle's worst sampled region rises to `0.576 mm`
  and now clears its `0.50 mm` amplitude gate.
- The earlier `2026-12-03` recipe at `2.50 mm` source pitch, `2.75 mm`
  effective pitch, `2.5 x` Wave period, `65 %` period variation, `200 %` Wave
  density, `200 %` depth intensity, and `100 %` Dot size renders `59,427`
  preview moves. Live
  black-layer isolation shows the portrait upright with substantial nested
  waves across the dark face and clothing and longer/sparser cycles in light
  areas. It is retained as a superseded broad-wave control. A synthetic
  uniform `0.80` darkness field measures about `1.124 mm`
  median peak-to-peak after antiphase clearance, and the dark quarter of a
  vertical tone gradient produces `55` median crossings versus `29` in the
  light quarter.
- The live failed recipe remains a red fidelity baseline; the fidelity mode
  clears the Wave-persistence/amplitude checks, while color, coverage, and
  structure limits are reported rather than hidden.
- Complete converter discovery passes `776` tests with one expected
  OpenGL-context skip.
- A compressed synthetic scene spanning only `0.44-0.56` still retains more
  than twice as many samples in its dark half at `200 %` Wave density. A
  live portrait preserves structure correlation `0.283` and edge correlation
  `0.116`; the best tested `3.5 x` period raises these to `0.320` and
  `0.122`. Luminance/color gates still fail, which is why this remains an
  artistic Wave screen rather than photographic-fidelity evidence.

## Related records

- `WSW-20261127-004`
- `WSW-20261127-005`
- `WSW-20261127-006`
- `WSW-20261127-007`
- `WSW-20261203-006`
- ADR-009
- ADR-014
