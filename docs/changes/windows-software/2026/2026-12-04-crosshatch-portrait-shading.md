---
id: WSW-20261204-010
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - Golden Sunset Winter Family Selfie.png.theta-layout.json
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
  - docs/decisions/ADR-015-cmyk-fidelity-wave-density.md
tags:
  - cmyk
  - crosshatch
  - portrait
  - facial-shading
  - wave-limits
  - runtime-tradeoff
  - saved-sidecar
  - physical-validation-pending
related:
  - WSW-20261204-009
  - WSW-20261204-008
  - ADR-015
---

# Switch portrait shading to crosshatch

## Summary

The owner's saved family portrait now selects **Crosshatch levels** instead of
a continuous Wave screen. The change restores visible cheek, nose, and clothing
shading, at the cost of a substantially longer estimated plot.

## Reason

The continuous equal-row Wave recipes passed aggregate colour and structure
metrics, but all three faces still rendered as nearly flat orange-red fields.
At the saved paper pitch, the pen-plus-edge contract left only about
`0.1 mm` of practical Wave travel. Raising Period variation and Depth
intensity changed the sinusoid winding and local height without changing the
average inked area enough to read as facial shading.

Tone-density Wave experiments also remained unusable on this source. The
coarse row gate produced rectangular four-ink patches, while reducing that
gate washed the midtone faces out. A conventional stacked-line screen is the
appropriate visual mechanism when tone must be represented by ink quantity.

## Implementation

The external image sidecar
`C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie.png.theta-layout.json`
now stores:

- Style: `crosshatch`.
- `1.20 mm` Dot pitch and `8` Hatch levels at `110 %` artwork scale.
- Auto levels on, saturation `100 %`, contrast `125 %`, brightness `105 %`.
- Unsharp mask `100 %` with a `1.5 mm` radius.
- Ink gamma `0.75`, GCR `90 %`.
- C/M/Y/K weights `115/50/50/55 %`.
- Leave-white-empty enabled; the existing pen offsets, fixed bed
  kinematics, layer selection, and registration marks are retained.

The `waves_even` implementation and its recipe remain available. This change
does not alter Wave geometry, G-code, or the fidelity oracle.

## Verification

- The Converter preview visibly shows tonal transitions through the faces and
  clothing rather than the flat Wave field.
- The live preview completes in `14.4 s` and reports an estimated controller
  time of `19h 8m 52s`.
- Pen-down counts are C `4178`, M `3931`, Y `5115`, and K `4974`.
- At 512 pixels the production screen composite reports RGB MAE `0.250`,
  lightness MAE `21.25`, chroma MAE `30.30`, hue error `39.95 degrees`,
  Delta-E 76 `44.85`, structure correlation `0.684`, and edge correlation
  `0.171`.
- Child/left/right face luminance-spread ratios are
  `1.504/1.511/1.527`; the shading is visible but remains higher contrast than
  the source.
- The saved sidecar was read back from disk and inspected after writing.

## Struggles and rejected approaches

- Raising equal-row Wave `Period variation` to `150 %` and `Depth intensity`
  to `250 %` increased waveform movement but left the faces flat.
- Larger Wave pitches exposed slightly more amplitude but reduced facial
  structure and edge correlation.
- Fidelity tone-density attempts produced a rectangular cross-screen mesh and
  changed several coarse regions at once.
- A per-cell contrast override correction was tested and rejected. Once true
  tone gating was exposed, the midtone faces lost too much coverage.
- Crosshatch at eight UI levels is slightly less structured than the
  ten-level headless benchmark, but it is the strongest recipe available
  through the production control range.

## Risks and follow-up

- `19h 8m 52s` is too long to accept without a partial physical timing check.
- Crosshatch is a visual shading solution, not a continuous Wave result. It
  does not satisfy a requirement that every output row remain sinusoidal.
- Felt-tip spread, overprint, registration, and paper absorption remain
  unverified. Print a small face-and-clothing coupon before the full portrait.
- The source-side rendering remains more contrasty than the photograph; a
  physical coupon should determine whether saturation or black weight needs a
  small correction.

## Files

- `Golden Sunset Winter Family Selfie.png.theta-layout.json`: external saved
  image recipe now selecting crosshatch and the tested colour controls.
- `software/README.md`: records the current portrait recipe, Wave limitation,
  metrics, and runtime warning.
- `docs/project/ENGINEERING_LOG.md`: records the failed Wave response attempts,
  accepted crosshatch result, and physical-validation requirement.
- `docs/decisions/ADR-015-cmyk-fidelity-wave-density.md`: records the observed
  limit and the recipe-level crosshatch fallback without changing Wave
  semantics.
