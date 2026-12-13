---
id: WSW-20261213-003
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi
  - desktop-console
  - theta-turnstone
  - font
tags:
  - ui
  - crossed-o
  - font
  - turnstone-cinzel
  - theta-turnstone
  - open-font-license
  - accessibility
  - original-lettering
related:
  - WSW-20261213-002
  - ADR-033
  - hmi/README.md
---

# Apply crossed O/o glyphs across the HMI font

## Summary

Extended the crossed-O design from the brand wordmark to every displayed
uppercase O and lowercase o.

The interface now uses an original static OFL derivative named **Turnstone
Cinzel**. Its O and o glyphs each contain two added crossbar contours. The page
markup still contains ordinary `O`/`o` characters, preserving filenames,
searching, copying, accessibility names, browser titles, and technical data.

## Reason

Owner review requested the crossed-O treatment for all O letterforms rather than
only `TURNSTONE`. Replacing visible characters with Greek theta would have
changed copied text and technical identifiers. A font-level treatment provides
the visual result without changing content.

## Implementation

- Added `tools/build_turnstone_font.py`, which creates a static 700-weight
  derivative from the OFL Cinzel variable font.
- Added horizontal and vertical crossbar contours to uppercase O and lowercase
  o while retaining the original glyph counters and proportions.
- Renamed the derivative family to Turnstone Cinzel and recorded its source,
  modification, OFL license, and non-endorsement notice.
- Switched touch, desktop, technical values, and log typography to Turnstone
  Cinzel so normal interface O/o glyphs render crossed.
- Restored ordinary O/o text in the splash, app bar, and desktop brand after
  the earlier theta-character prototype.
- Added the generated TTF, original OFL source, modification notice, and builder
  to OTA required-file checks.
- Added static tests for normal HTML spelling, the Turnstone Cinzel font URL and
  family, and serving the generated TTF as `font/ttf`.

## Verification

- The generated font preserves ordinary `O`/`o` code points and reports the
  family name Turnstone Cinzel at a 1000-unit em.
- Both O and o inspect as four contours, confirming the original counter plus
  two added crossbars.
- Rebuilding twice produced the identical SHA-256:
  `0558043ae16cb821d9efc91c4ea16836c69182bc25e57cab15399e98cb5a6946`.
- Chromium rendered crossed O/o glyphs throughout the splash, touch HMI, and
  desktop console. The DOM contained no Greek theta characters, Turnstone
  Cinzel was the computed family, and no controls or page width overflowed.
- Both Node smoke suites and `20/20` HMI Python tests passed.
- The OTA dry-run contained the original Cinzel source, OFL license,
  modification notice, and generated Turnstone Cinzel TTF.
- Clean release `1cfa74db-20261213133355` activated with
  `6eda07c9-20261213132636` retained for rollback. Archive SHA-256:
  `6b9df8ad063dd6c1ed702ba60fa7bfae63e26a8ac5ccdc486d7a375aea0d05a6`.
- The live Pi served Turnstone Cinzel as `font/ttf`; its installed SHA-256
  matched the deterministic local build. Live touch and desktop rendering
  showed crossed O/o glyphs, ordinary page text with no theta substitution, no
  overflow or clipped controls, and no browser console errors.

## Struggles and rejected approaches

- Replacing O with Θ in text was rejected because it would alter copied text,
  searching, filenames, accessibility names, and technical data.
- Modifying the variable font contours directly was rejected because added
  contour counts would not have reliable interpolation deltas.
- The first generated font changed bytes on every rebuild because FontTools
  recalculated timestamps. Disabling timestamp recalculation made builds
  deterministic.
- Bundling Exocet or a purported Diablo font was rejected because it would use
  proprietary or unverified font artwork.

## Risks and follow-up

- Technical values now use a proportional display face; long identifiers and
  tabular alignment require visual review.
- Crossbar weight and legibility passed remote Chromium review but still require
  physical-display review.
- Rebuilding requires `fontTools`; runtime deployment remains dependency-free
  because the TTF is checked in.

## Files

- `hmi/tools/build_turnstone_font.py`: reproducible deterministic font builder.
- `hmi/assets/TurnstoneCinzel-Regular.ttf`: generated all-O display face.
- `hmi/assets/Cinzel-VariableFont_wght.ttf`: unmodified OFL source.
- `hmi/assets/OFL-Cinzel.txt`, `hmi/assets/TURNSTONE-FONT-NOTICE.txt`: license
  and modification record.
- `hmi/theta-turnstone-theme.css`,
  `hmi/desktop/theta-turnstone-desktop.css`: global font application.
- `hmi/index.html`, `hmi/desktop/index.html`, `hmi/app.js`: normal O/o text.
- `hmi/deploy/install-hmi-release.sh`,
  `hmi/tools/deploy-rpi4-hmi.ps1`: OTA font requirements.
- `hmi/tests/test_monitor_proxy.py`: font and source-text contract.
- `hmi/README.md`, `ADR-033`: current font and license state.
