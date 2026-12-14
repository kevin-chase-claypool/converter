# ADR-083: Preserve local detail in the color-calibrated CMYK sine screen

- Status: accepted
- Date: 2026-12-14
- Amends: ADR-082
- Amended by: ADR-084
- Related: ADR-079, ADR-081, ADR-082

## Context

ADR-082 made the sine screen's overall color close to the separated photo, but
operator review found the result too soft: faces, eyes, clothing patterns, and
background features blended into the wave lattice. The `8 mm` default favored
color accuracy by minimizing the light-ink floor, while retaining fewer
independently modulated rows.

Two additional losses were present within each row:

- local channel deviations from the row mean were rendered without emphasis;
- the row-density floor calibration used the whole source image, including
  regions later clipped away by Manual placement, so ink gains were estimated
  from the wrong spatial distribution.

## Decision

- Apply a mean-preserving `1.8x` local detail contrast around each row's
  sampled channel mean before coverage calibration. After contrast and
  clipping, normalize the visible samples back to the row's target mean so the
  coarse color response does not drift.
- Compute each channel's coverage-floor gain from the prepared pixels that map
  inside the final artwork clipping circle, honoring artwork scale and X/Y
  placement offsets. This is the distribution that export actually prints.
- Change the `0.95 mm` Tombow workspace default from `8 mm` to `6 mm` paper
  pitch. This raises the Golden Sunset recipe from `301` to `403` candidate
  rows while retaining the calibrated color response.
- Keep the paper-defined pitch control: `5 mm` gives still more detail, `6 mm`
  is the default balance, and `8 mm` remains available when maximum color
  smoothness is preferred over crispness.

## Consequences

- On Golden Sunset at Manual 200%, the `6 mm` result has mean blurred RGB error
  `0.064` against `0.154` before ADR-082, while 3-pixel low-pass detail
  correlation rises from `0.716` to `0.803` (about a 12% relative improvement).
  Two-pixel correlation rises from `0.654` to `0.694`.
- The same local-detail and placement-aware changes also improve the `8 mm`
  option: color error is approximately `0.053` and 3-pixel detail correlation
  is `0.777`.
- More rows produce more G-code points. The crisp `6 mm` Golden Sunset set
  contains `896` marks and `352,450` points, up from `792` marks / `269,968`
  points at `8 mm`, while remaining within the established sample limits.
- Local contrast is bounded by row-mean normalization and therefore cannot
  accumulate unbounded tone drift. It emphasizes horizontal/within-band
  features rather than inventing data across bands.
- Physical four-pen color and overlay validation remains open.

## Verification

- `Horizontal_detail_contrast_expands_local_wave_excursion` verifies that a
  known left/right tone step produces amplified excursion on the dark side.
- Coverage-range tests retain light, middle, and dark tone accuracy, and
  low-tone row gating continues to verify full-width emitted rows.
- Debug and Release suites pass `352/352`.
- Golden Sunset publishes four audited programs at `896` marks / `352,450`
  points; configured-reach motion analysis reports zero problems and maximum
  ink radius `183.448 mm` inside `184.150 mm`.

## Amendment

ADR-084 replaces baseline-only tone sampling with probes within each band,
adds signed scene-luminance detail, returns local channel contrast to `1.4x`,
raises preview tone preparation to `512 px`, and changes the Tombow default
to `5 mm`.
