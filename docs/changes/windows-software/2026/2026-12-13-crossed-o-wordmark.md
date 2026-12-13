---
id: WSW-20261213-002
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
  - splash
tags:
  - ui
  - wordmark
  - crossed-o
  - theta-turnstone
  - accessibility
  - diablo-inspired
  - original-lettering
related:
  - WSW-20261213-001
  - ADR-033
  - hmi/README.md
---

# Add the TURNSTΘNE crossed-O wordmark

## Summary

Added an original crossed-O signature to the Theta Turnstone display wordmark.
Sighted users see **TURNSTΘNE** in the splash, touch app bar, and desktop brand.

The accessible name, browser titles, documentation, and technical references
continue to spell **Theta Turnstone** normally.

## Reason

The owner requested the distinctive crossed-O character associated with classic
Diablo typography. Using the Greek theta glyph creates that visual signature
while also referring to the plotter's rotating Theta/A axis. It avoids copying
Blizzard's proprietary Exocet font or logo artwork.

## Implementation

- Changed the splash wordmark to use `Θ` in `TURNSTΘNE`.
- Added a decorative `.crossed-o` treatment using the bundled Cinzel font,
  warm gold color, and subtle red/gold glow.
- Applied the same signature to the touch app-bar brand and desktop sidebar
  brand.
- Kept standard “Theta Turnstone” text in `<title>`, accessible labels,
  documentation, and test contracts.
- Added visually hidden full-spelling text to the touch app bar so assistive
  technology does not interpret the decorative theta as a misspelled O.
- Added static tests requiring the crossed-O markup and accessible names.

## Verification

- The crossed-O wordmark renders on one line at native 720×1280.
- Splash and desktop brand markup retain `aria-label="Theta Turnstone"`.
- The touch app bar exposes the standard spelling through `.sr-only` text.
- Chromium verified visible `THETA TURNSTΘNE`/`Theta TurnstΘne` branding,
  standard accessible names, a 720 px document width, and no clipped controls.
- HMI tests passed `20/20`, including checks for both visible theta markup and
  accessible naming.
- Clean release `6eda07c9-20261213132636` activated with
  `28346bf3-20261213131908` retained for rollback. Archive SHA-256:
  `ba79144637d44cf1983e0da748d122f33d6236439217e15efa5b6716ecedfaaf`.
- Live tailnet rendering showed `THETA TURNSTΘNE` in the touch splash and
  desktop brand, `Theta TurnstΘne` in the touch app bar, and the standard
  accessible spelling. HMI, settings, kiosk, and sender services remained
  active with no browser console errors.

## Struggles and rejected approaches

- Bundling Exocet or a purported Diablo font was rejected because it would use
  proprietary or unverified font artwork.
- Replacing every O in the entire interface with Θ was rejected because the
  signature would reduce readability and make technical labels inconsistent.
- Changing browser titles and documentation to `TurnstΘne` was rejected; the
  stylization is reserved for display branding.

## Risks and follow-up

- The theta glyph's size and glow passed remote Chromium review but still
  require final inspection on the physical display.
- Future localized or Unicode-limited fonts must continue to include Greek
  theta; the bundled Cinzel variable font does.

## Files

- `hmi/index.html`: splash crossed-O wordmark and accessible label.
- `hmi/desktop/index.html`: desktop crossed-O brand.
- `hmi/app.js`: touch app-bar signature plus hidden standard spelling.
- `hmi/theta-turnstone-theme.css`: crossed-O and screen-reader-only styles.
- `hmi/tests/test_monitor_proxy.py`: visible/accessibility contract.
- `hmi/README.md`, `ADR-033`: current wordmark and naming decision.
