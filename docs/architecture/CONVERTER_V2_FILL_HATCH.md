# Converter V2 Native Fill and Hatch

## Status

Native linear, crosshatch, diagonal-family, cubic, and uniform Wave fill is
implemented for closed-region outline artwork. Tone-driven sine gradients,
lattice families, concentric/gyroid fills, CMYK, stipple, and other advanced
patterns remain Python fallback.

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
| Pattern | `linear`, `crosshatch`, `diagonal`, `diagonal_crosshatch`, `cubic`, `waves` |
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

## Density and cancellation

Native limits:

```text
minimum spacing      0.02 mm
maximum scanlines    100,000
maximum segments     250,000
maximum Wave rows    100,000
maximum Wave samples 2,000,000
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
