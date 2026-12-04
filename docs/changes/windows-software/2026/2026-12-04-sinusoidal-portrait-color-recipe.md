---
id: WSW-20261204-004
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
components:
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - wave-even
  - sinusoids
  - portrait
  - color-recipe
  - face-gradient
  - saved-sidecar
  - physical-validation-pending
status: superseded
related:
  - WSW-20261204-002
  - WSW-20261204-003
  - WSW-20261204-005
---

# Tune a sinusoidal CMYK portrait recipe (superseded)

Superseded by `WSW-20261204-005`. Equidistant rows keep one fixed waveform
period, so this recipe does not meet the requirement that period vary with
image tone.

## Summary

The owner's family portrait now uses an equidistant sinusoidal CMYK Wave
recipe instead of the `waves_fidelity` source. The saved image sidecar selects
**Wave screen - equidistant rows**, a `1.20 mm` source pitch, and adjusted
exposure, gamma, GCR, and ink weights.

The live Qt preview completes with visible sine rows; halftone dots are not
part of the selected result.

## Reason

The previous `0.90 mm` fidelity recipe produced highly fragmented row masks.
It improved contrast, but the face regions had a rendered luminance spread
roughly `1.56-2.01x` the source and a preview hue error of `78.1 degrees`.
The owner also required the finished screen to remain sinusoidal rather than
switch to a halftone or stipple pattern.

## Implementation

The saved image recipe now records:

- Style: `waves_even`.
- Dot pitch: `1.20 mm` source (`1.32 mm` on paper at the `110 %` artwork
  scale).
- Dot size: `100 %`.
- Brightness: `105 %`; contrast: `110 %`.
- Ink gamma: `0.75`; GCR: `65 %`.
- Ink weights: C `100 %`, M `80 %`, Y `80 %`, K `25 %`.
- Fixed CMYK bed-angle spread from the existing Wave contract:
  K `0`, Y `22.5`, C `45`, M `67.5` degrees.

The recipe was applied through the live Qt CMYK controls and saved as the
image's `.theta-layout.json` sidecar. The source image and ink profile remain
unchanged. The sidecar is owner data under `Downloads`, not repository
content.

## Verification

- The live Qt preview reports **Wave screen - equidistant rows**, completed in
  `6.0 s`, and visibly retains sinusoidal rows.
- The saved sidecar reports `style: waves_even`, `dot_pitch_mm: 1.2`,
  `dot_size_pct: 100`, brightness `105`, contrast `110`, gamma `0.75`, GCR
  `65`, weights `100/80/80/25`, and fixed bed motion.
- A 512-pixel software comparison against the PNG and measured ink profile
  changed mean RGB MAE `0.261 -> 0.217`, lightness MAE `22.10 -> 16.13`,
  mean hue error `78.10 -> 40.25 degrees`, mean Delta-E 76 `49.26 -> 44.97`,
  and luminance MAE `0.237 -> 0.207`.
- Face-region rendered/source luminance standard-deviation ratios changed from
  `1.84/1.56/2.01/1.83` to `1.17/1.18/1.26/1.21` for child, combined family,
  left face, and right face.
- Structure correlation fell from `0.849` to `0.819`, while edge correlation
  improved from `0.387` to `0.488`. Chroma MAE worsened from `30.63` to
  `31.94`; the recipe improves tone and hue balance rather than every metric.

## Struggles and rejected approaches

- A native halftone screen was prototyped because variable dot area improved
  several colour metrics, but the owner rejected it explicitly: the output
  must remain sinusoidal.
- The prior `waves_fidelity` source remains too binary at this pen width and
  lattice. It creates noisy fragments and clips the face gradients.
- Tighter equidistant rows were considered. `1.1 mm` and `1.0 mm` reduced face
  luminance spread slightly further, but the `1.2 mm` source pitch preserved
  a clearer visible sine pattern while still materially improving hue and
  facial shading.

## Risks and follow-up

- This is preview evidence. A physical four-pass print is required to account
  for felt-tip spread, absorption, overprint, and actual pen colour.
- Even if the prescribed bed angles are fixed, an A reset or manual jog
  between ink files invalidates the shared paper frame.
- The `1.20 mm` screen produces about `249,697` preview moves and a calibrated
  controller-time estimate of `8 h 50 m`; it is not a quick draft recipe.

## Files

- `software/README.md`: records the tested sinusoidal portrait settings and
  their limits.
- `docs/project/ENGINEERING_LOG.md`: records the tuning result and rejected
  halftone direction.
- `docs/changes/windows-software/2026/2026-12-04-sinusoidal-portrait-color-recipe.md`:
  this change note.

The owner's saved image sidecar was updated separately at
`C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie.png.theta-layout.json`.
