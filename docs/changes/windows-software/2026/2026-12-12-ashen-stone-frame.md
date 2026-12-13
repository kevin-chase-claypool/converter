---
id: WSW-20261212-012
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi-prototype
  - ashen-covenant
  - stone-frame
tags:
  - ui-prototype
  - touchscreen
  - desktop
  - ashen-covenant
  - diablo-inspired
  - stone-border
  - svg
  - border-image
  - original-artwork
related:
  - WSW-20261212-011
  - hmi/prototype/README.md
---

# Add an original stone frame to Ashen Covenant

## Summary

Added a carved ash-stone border system to the Ashen Covenant touch and desktop
prototypes. The outer console uses a heavier 12 px frame; cards and workflow
tiles use a 6 px version of the same frame.

The artwork is an original repository SVG. No Diablo screenshot, texture, logo,
or other Blizzard asset is bundled.

## Reason

Owner review asked whether stone borders could make Ashen Covenant feel more
like Diablo II. Flat black cards carried the typography and palette but lacked
the chunky material boundary associated with the genre.

## Implementation

- Added `assets/stone-frame.svg` with a transparent centre, chipped ashlar
  blocks, dark mortar joints, bronze studs, and an inset bronze seam.
- Applied the frame as a CSS `border-image` so corners remain ornamental while
  straight edges repeat cleanly at different card sizes.
- Used a 12 px frame around the touch console and desktop shell.
- Used a 6 px frame around panels and workflow tiles.
- Added dark outer rings and inner shadows to seat the stone into the black
  surface without introducing a blue-toned background.
- Kept all text, safety-state colors, controls, and workflow behavior unchanged.

## Verification

- The SVG parsed as XML with a `0 0 160 160` viewBox.
- The inline JavaScript compiled with Node's VM parser.
- `git diff --check` passed.
- At native 720×1280, the touch frame measured 12 px, cards measured 6 px, and
  Chromium resolved both to `assets/stone-frame.svg`.
- Overview, Run, Register, Inspect, Camera, Tools, and Settings had no clipped
  buttons, horizontal overflow, or text below 12 px.
- All six touch-navigation buttons remained inside the frame.
- All seven desktop pages retained equal client and scroll widths; the smallest
  rendered card remained 349 px wide.
- Native touch and wide desktop renders were visually inspected for border
  weight, legibility, and content crowding.

## Struggles and rejected approaches

- A bitmap stone texture was rejected because it would be harder to license,
  scale, theme, and keep crisp at the HMI's 210 PPI density.
- Recreating a recognizable Diablo frame from game art was rejected. The asset
  uses a new block layout and ornament pattern that evokes carved stone without
  copying a Blizzard texture or interface component.
- Applying the heaviest frame to every small stat or phase cell was rejected
  because it would make dense operational screens visually noisy.

## Risks and follow-up

- The touch frame reduces the interior width by 24 px and card content width by
  12 px; all current pages were rechecked without overflow.
- Final contrast, touch feel, and perceived border depth still require review on
  the physical 7-inch display.
- Production HMI promotion must package the SVG with the browser assets and
  verify the same border-image behavior in the deployed Chromium version.

## Files

- `hmi/prototype/assets/stone-frame.svg`: original transparent-centre border art.
- `hmi/prototype/ui-directions.html`: Ashen Covenant outer, card, and tile frames.
- `hmi/prototype/README.md`: current stone-frame design contract.
- `docs/project/ENGINEERING_LOG.md`: implementation and verification record.
