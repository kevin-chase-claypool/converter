---
id: WSW-20261204-014
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - Golden Sunset Winter Family Selfie.png.theta-layout.json
  - software/README.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - cmyk
  - crosshatch
  - portrait
  - k-only-shadow
  - moire
  - saved-sidecar
  - registration
  - physical-validation-pending
related:
  - WSW-20261204-013
  - WSW-20261204-012
  - WSW-20261204-010
---

# Retune the K-only portrait cleanup

## Summary

The saved family portrait keeps its previously tuned `1.10 mm`, eight-level
crosshatch recipe, but the K-only neutral-shadow gates now start at `75 %`
darkness with `12 %` color tolerance. All-ink registration crosses are also
enabled.

## Reason

The initial `65 % / 10 %` cleanup was chosen to retain dark-cloak detail, but
the owner reported that it no longer matched the portrait tuning that had
worked previously. The lower shadow start moved enough C/M/Y coverage out of
midtones to change the face shading. Raising only the threshold restored the
midtones but left more colored residual in the deepest neutral overlaps.

## Implementation

- Preserve the saved image controls, `1.10 mm` dot pitch, eight hatch levels,
  seed `7`, `0.95 mm` pen, `110 %` artwork scale, and fixed per-ink bed angles.
- Enable **Use black-only neutral shadows** at `75 %` shadow start and `12 %`
  color tolerance.
- Enable **Corner crosses (all inks)** so the four-file save can pass software
  registration preflight.
- Keep the general K-only control defaults at `70 % / 12 %`; these values are
  a saved-image tuning override.

## Verification

- The sidecar was read back after saving and reports `crosshatch`, `1.10 mm`,
  eight levels, seed `7`, `fixed_ink_offsets`, K-only cleanup `75 % / 12 %`,
  and registration marks enabled.
- The live preview completes in `10.2 s` and reports an estimated controller
  time of `19h 3m 38s`.
- Live C/M/Y/K pen-down counts are `1181/3678/5053/7848`.
- The `65 % / 10 %` preview softened the previously accepted face treatment;
  `75 % / 10 %` retained the faces but showed more color in the deepest dark
  neutral regions. `75 % / 12 %` is the retained software-preview compromise.

## Struggles and rejected approaches

- Replacing the whole tuned recipe would discard the image controls that
  previously worked. Only the new cleanup gates and missing registration
  setting were changed.
- Keeping `65 % / 10 %` reduced more dark overlap but continued to alter the
  midtone separation.
- Raising the threshold without widening neutral acceptance left avoidable
  chromatic residual in the darkest cloak and hair regions.

## Risks and follow-up

- This is live software-preview acceptance, not physical-print verification.
- A face-and-cloak coupon remains required to judge dark-neutral fringe,
  transition halos, overprint, and registration after bed-angle changes.
- The estimated `19h 3m 38s` run is long enough to justify a partial timing
  test before committing to the full portrait.

## Files

- `C:\Users\jacks\Downloads\Golden Sunset Winter Family Selfie.png.theta-layout.json`:
  saved portrait retune, K-only gate override, and registration setting.
- `software/README.md`: current saved recipe and live preview result.
- `docs/project/ENGINEERING_LOG.md`: chronological retune decision and evidence.
