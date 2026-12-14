# Converter V2 Native Fill and Hatch

## Status

Native linear, crosshatch, diagonal-family, cubic, uniform Wave, dots, circles,
diamonds, hexagonal, triangular, concentric, and gyroid fill is implemented for
closed-region outline artwork, together with synthetic terrain contours.
Image-tone fill, CMYK, stipple, and other tone-driven patterns remain Python
fallback.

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
| Pattern | `linear`, `crosshatch`, `diagonal`, `diagonal_crosshatch`, `cubic`, `waves`, `dots`, `circles`, `diamonds`, `hexagonal`, `triangular`, `concentric`, `gyroid`, `terrain` |
| Wave pitch | `wave_size_mm` override or fill spacing |
| Fill source | `auto`, `shapes` |
| Shade levels | `1` |
| Keep-down bridges | No native support |
| Closed regions | Required |
| Holes | Even-odd containment |
| Image tone | Python fallback |

`Auto` resolves to shape containment because the native slice rejects image and
unsupported SVG constructs before fill.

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
