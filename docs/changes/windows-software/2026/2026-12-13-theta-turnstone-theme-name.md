---
id: WSW-20261213-001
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
  - naming
  - theta-turnstone
  - touchscreen
  - browser-console
  - theme
  - splash
  - feature-parity
related:
  - WSW-20261212-013
  - WSW-20261212-014
  - ADR-033
  - hmi/README.md
---

# Rename the production UI theme to Theta Turnstone

## Summary

Renamed the production touch and browser visual theme from Ashen Covenant to
**Theta Turnstone**.

The user-facing brand, browser titles, splash lettering, theme stylesheets,
stone asset, CSS tokens, animation names, static allowlists, OTA packaging, and
tests now use the new name. The visual design and complete feature inventory are
unchanged.

## Reason

Owner review preferred Theta Turnstone because it sounds like a Diablo-style
equipment name while directly referencing the rotating Theta bed and stone
interface.

## Implementation

- Changed touch and desktop titles, branding, and app-bar text to Theta
  Turnstone.
- Changed the splash lettering to `THETA TURNSTONE` while retaining the XYθ
  medallion as the centerpiece.
- Renamed `ashen-theme.css` to `theta-turnstone-theme.css` and
  `ashen-desktop.css` to `theta-turnstone-desktop.css`.
- Renamed `stone-frame.svg` to `turnstone-frame.svg`.
- Renamed CSS variables from the legacy `--ash-*` prefix to `--tt-*`.
- Renamed splash classes and keyframes from `ashen-*` to `turnstone-*`.
- Updated the static server allowlist, installer required-file checks, Windows
  OTA bundler, Python asset tests, HTML theme marker, and current-state docs.
- Added historical banners to the prior Ashen Covenant change notes; archived
  records retain their original wording for audit history.

## Verification

- JavaScript syntax and both touch/desktop smoke suites pass.
- The feature inventories remain exactly 16 touch views and five desktop
  sections.
- HMI Python tests resolve the renamed theme CSS, desktop CSS, and turnstone
  SVG with correct content types.
- Browser rendering at native 720×1280 confirmed the Theta Turnstone title,
  one-line splash wordmark, correct theme marker, matching turnstone border
  asset, minimum 12 px operational text, and no horizontal overflow across all
  16 views.
- All five desktop sections rendered with the Theta Turnstone brand and renamed
  desktop stylesheet, equal content/scroll widths, and no browser console errors.
- An OTA dry-run produced a checksummed bundle containing both renamed CSS
  files, the Cinzel font/OFL pair, and `assets/turnstone-frame.svg`.
- Clean release `28346bf3-20261213131908` activated with
  `b62c8c8b-20261213044839` retained for rollback. Archive SHA-256:
  `cf9dc746f80acaee80b51184cfb702a5cf89ab94fbee1d28e252781e2fcbcc62`.
- Live tailnet rendering showed the Theta Turnstone splash/title, renamed theme
  sheet, renamed border asset, and working touch/desktop pages with no browser
  console errors. HMI, settings, kiosk, and sender services remained active;
  sender authority remained false and controller state remained Idle.

## Struggles and rejected approaches

- Updating only visible copy was rejected because stale `ashen-*` filenames,
  variables, classes, and OTA paths would leave the production code internally
  inconsistent.
- Rewriting historical change notes was rejected because those records describe
  the original implementation. They now point forward to this rename instead.

## Risks and follow-up

- External bookmarks or notes that directly reference the old CSS filenames
  will no longer resolve, but production HTML and OTA paths are fully migrated.
- Physical display readability remains an owner-review item; the deployed OTA
  and remote Chromium rendering passed.

## Files

- `hmi/index.html`, `hmi/desktop/index.html`, `hmi/app.js`: Theta Turnstone
  branding and asset references.
- `hmi/theta-turnstone-theme.css`,
  `hmi/desktop/theta-turnstone-desktop.css`: renamed theme layers and tokens.
- `hmi/assets/turnstone-frame.svg`: renamed stone asset.
- `hmi/server.py`, `hmi/tools/deploy-rpi4-hmi.ps1`,
  `hmi/deploy/install-hmi-release.sh`: renamed static/OTA paths.
- `hmi/tests/test_monitor_proxy.py`: theme asset and animation contract updates.
- `hmi/README.md`, `docs/decisions/ADR-033-theta-turnstone-production-theme.md`:
  current-state naming.
