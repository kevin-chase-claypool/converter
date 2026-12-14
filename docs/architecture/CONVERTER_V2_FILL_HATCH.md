# Converter V2 Native Fill and Hatch

## Status

Native linear, crosshatch, diagonal-family, cubic, uniform Wave, dots, circles,
diamonds, hexagonal, triangular, concentric, and gyroid fill is implemented for
closed-region outline artwork, together with synthetic terrain contours.
Rendered-tone `sine_gradient` is also native for SVG and supported raster
sources. Other image-tone fills, CMYK image separation/screening, and stipple
remain Python fallback.

## Pipeline position

```text
SVG flattening
  -> simplify / join / route
  -> native fill generation
  -> final contour ordering
  -> reach validation
  -> fixed-bed motion and G-code
```

Fill is inserted inside `GeometryPostProcessor`, so generated hatch contours
share the same ordering, safety, playback, and artifact statistics as artwork
outlines.

## Supported inputs

| Setting | Native support |
|---|---|
| Fill spacing | `0` disables fill; non-zero must be at least `0.02 mm` |
| Pattern | `linear`, `crosshatch`, `diagonal`, `diagonal_crosshatch`, `cubic`, `waves`, `dots`, `circles`, `diamonds`, `hexagonal`, `triangular`, `concentric`, `gyroid`, `terrain`, `sine_gradient` |
| Wave pitch | `wave_size_mm` override or fill spacing |
| Fill source | `auto`/`shapes` for shape fills; explicit `tone` for `sine_gradient` |
| Shade levels | `1` for shape fills; ignored by tone `sine_gradient` |
| Keep-down bridges | No native support |
| Closed regions | Required |
| Holes | Even-odd containment |
| Image tone | Native `sine_gradient`; other tone patterns fall back |

`Auto` resolves to shape containment because the native slice rejects image and
unsupported SVG constructs before shape fill. Native tone `sine_gradient`
requires an explicit `tone` source so capability routing never guesses whether
an `auto` file should use its vector regions or rendered pixels.

## Rendered-tone sine gradient

`SvgToneSurfaceReader` renders SVG or supported raster input into a bounded
darkness surface using the existing Rec. 709 luminance weights and alpha.
Bounds come from the SVG viewBox, or from raster pixel dimensions. Bitmap
dimensions independently cap at 2400 pixels.

`ToneSineGradientGenerator` then:

- uses `wave_size_mm` as row pitch, falling back to Fill spacing;
- emits one 24-sample wavelength per `2 * pitch`;
- drives amplitude from local darkness and the configured amplitude percentage;
- integrates phase increment from local darkness and the density percentage;
- stops a run at the `0.04` ink floor;
- alternates row phase and optionally joins the rows into a serpentine;
- joins only when the endpoint gap is at most two pitches and the midpoint has
  ink, so blank bands force a pen lift instead of a visible bridge.

The generated contour count, rows, and length use the same native fill
statistics and motion path as shape fill.

## Scanline algorithm

For one angle pass:

1. rotate all closed polygons by negative fill angle;
2. determine scanline range and validate line limits;
3. intersect each horizontal scanline with every polygon edge using a half-open
   crossing rule;
4. sort x crossings;
5. pair crossings `[0,1]`, `[2,3]`, etc. under even-odd containment;
6. rotate each interval back into bed coordinates;
7. append a two-point open contour.

Even-odd pairing means nested holes require no contour orientation or explicit
inside/outside owner.

Crosshatch repeats the process at angle plus 90 degrees.

The other native line families are:

| Pattern | Angle offsets from Fill angle |
|---|---|
| `diagonal` | `45` |
| `diagonal_crosshatch` | `45`, `135` |
| `cubic` | `30`, `90`, `150` |

Each family reuses the same exact even-odd scanline clipping and contributes all
of its scanlines to the existing pass/segment/length limits.

## Uniform Wave rows

`WaveFillGenerator` generates alternating-phase sinusoidal rows:

- wavelength is twice the effective Wave pitch;
- default crest amplitude is `0.42 * pitch`;
- 24 samples are emitted per wavelength;
- rows run through the rotated region bounds with half-pitch alternation;
- every row polyline is clipped to the even-odd closed region;
- clipping splits inside runs at exact polygon intersections;
- nested holes break both wave geometry and fill.

`wave_size_mm > 0` enables Waves even when the fallback fill spacing is zero.
The same `0.02 mm` minimum pitch applies.

## Lattice families

`LatticeFillGenerator` implements five clipped lattice families:

| Pattern | Native geometry |
|---|---|
| `dots` | Hex-packed tiny horizontal marks on centers inside the region |
| `circles` | Hex-packed circle outlines |
| `diamonds` | Shared-edge rhombic lattice |
| `hexagonal` | Shared-edge 60-degree hex lattice |
| `triangular` | Shared-edge triangular lattice |

Dedicated size fields override the fallback fill spacing. For circles,
diamonds, hexagons, and triangles, zero override falls back to `6 * Fill
spacing`; dots use the dot spacing or fill spacing directly.

Every generated segment/polyline is clipped against the complete even-odd
region. Shared-edge lattice segments are deduplicated before clipping. Hex,
diamond, and triangle edges are chained into longer pen-down paths; circle
arcs and dot marks retain their bounded mark-level contours.

## Concentric and gyroid

`ConcentricFillGenerator` progressively insets each polygon by the dedicated
concentric spacing, stopping on winding inversion, area growth, area collapse,
or departure from the even-odd region. A nested hole stops the ring sequence
before ink enters the hole.

`GyroidFillGenerator` evaluates the implicit cell field
`sin(x)cos(y) + sin(y)cos(x)` and emits zero-crossing segments per grid cell.
Cell size is `max(pitch / 6, 0.1 mm)` and field wavelength is twice the pitch.
Crossings are transformed into the requested fill angle and clipped with the
shared region clipper.

## Synthetic terrain

`TerrainFillGenerator` draws topographic level sets of a deterministic
three-octave gradient-noise field:

- Fill spacing remains the requested contour pitch and is required;
- terrain size sets the hill width, falling back to `8 * spacing`;
- sampling is finer than both the contour pitch and hill size;
- the level ladder is calibrated by `0.55 * pitch / hill size`, capped at 96
  levels;
- marching squares emits canonical edge crossings and stitches them into
  continuous contour lines;
- every line is clipped to the even-odd region and re-chained for pen-down
  output.

The grid is downsampled until it contains at most 262,144 cells. Image-tone
terrain—where the photograph itself is elevation—remains Python fallback.

## Density and cancellation

Native limits:

```text
minimum spacing      0.02 mm
maximum scanlines    100,000
maximum segments     250,000
maximum Wave rows    100,000
maximum Wave samples 2,000,000
maximum lattice marks 250,000
maximum lattice contours 250,000
maximum concentric rings/region 500
maximum gyroid cells 2,000,000
maximum terrain cells 262,144
maximum terrain levels 96
maximum tone sine rows 100,000
maximum tone sine samples 2,000,000
maximum tone sine contours 250,000
```

Cancellation is checked per scanline. Limit violations throw
`NativePlanningNotSupportedException`, allowing the hybrid backend to fall back
to Python.

## Statistics and preview

`NativeFillStats` records:

- pattern;
- closed-region count;
- scanline count;
- hatch segment count;
- hatch length.

The values are included in native post-processing diagnostics and plan summary.
Generated hatch moves are read back from normal G-code for playback.

## Safety

- Only closed contours create fill regions.
- All generated points pass the same planning-envelope guard.
- Hatch is clipped to the contour interval, not the bounding box.
- No blank-paper connector is added.
- Fill generation has no controller or sender authority.

## Verification

- Linear rectangle fill produces five horizontal intervals at 2 mm pitch.
- Crosshatch produces two perpendicular passes.
- Nested rectangle holes remain unfilled.
- Sub-minimum spacing and unsupported patterns reject native processing.
- Open-only artwork rejects native fill.
- Native planner reports non-zero crosshatch segments and length.
- Python parity includes a native crosshatch fill scenario.
- Diagonal-crosshatch and cubic report the expected number of scanline passes
  and native plan statistics.
- Uniform Wave rows remain inside the source polygon, preserve holes, and
  support the Wave-size override.
- Native plans generate Wave fill with row-locked compensation and report
  `WAVE_FILL` statistics.
- Python parity includes a uniform Wave fill scenario.
- All five lattice families remain inside a rotated square region and support
  dedicated size overrides.
- Native planner and Python parity scenarios cover dots, circles, diamonds,
  hexagonal, and triangular fill.
- Concentric insets remain inside the region and stop before nested holes.
- Gyroid zero-crossing segments remain inside the rotated region.
- Dedicated concentric/gyroid sizes enable fill with zero fallback spacing.
- Native planner and Python parity scenarios cover concentric and gyroid.
- Synthetic terrain is deterministic, remains inside the region, and requires
  Fill spacing even when Terrain size is set.
- Native planner and Python parity include synthetic terrain.
- SVG and raster tone surfaces reproduce a black-to-white gradient through the
  same Rec. 709 luminance rule, with transparent pixels treated as blank paper.
- Native tone sine tests cover local amplitude, ink-floor stopping, blank-band
  breaks, connected serpentines, and explicit-source routing.
- A native planner job renders `tone-sine-gradient.svg`, emits
  `TONE_SINE_GRADIENT`, and writes G-code from the generated rows.
- Raster PNG input follows the same native planner path and emits draw motion.
- Shape-source `sine_gradient` and other image-tone patterns still fall back.
