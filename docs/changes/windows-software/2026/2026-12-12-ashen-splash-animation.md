---
id: WSW-20261212-014
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi
  - splash
  - timeout
  - ashen-covenant
tags:
  - ui
  - animation
  - splash
  - inactivity-timeout
  - touchscreen
  - ashen-covenant
  - svg
  - css
  - reduced-motion
related:
  - WSW-20261212-013
  - ADR-033
  - hmi/README.md
---

> **Naming supersession (2026-12-13):** The theme and splash were renamed to
> **Theta Turnstone**; see `WSW-20261213-001`. The record below retains the
> original implementation name.

# Add the XY-theta soul-forge splash animation

## Summary

Added an original Diablo-inspired startup and inactivity animation centered on
a prominent golden **XYθ** medallion.

Counter-rotating abstract rune rings, a sixfold star, a red ward pulse, and
rising embers surround the centerpiece. The inactivity variant changes the
machinery to amber while preserving the existing touch-to-resume behavior.

## Reason

Owner review requested a more dramatic Diablo II-style animation for the splash
and timeout screen, with XYθ as the dominant centerpiece. The animation needed
to remain original, lightweight, and compatible with the existing four-second
startup dismissal and inactivity behavior.

## Implementation

- Added an inline SVG rune ring with invented abstract glyph forms and no copied
  Diablo symbols or artwork.
- Enlarged the central `XYθ` medallion and made it the strongest visual element
  through Cinzel typography, warm gold text, red inner shadow, a slow ward pulse,
  and an expanding halo.
- Added independently rotating outer/inner sigil groups, flickering rune
  groups, an animated sixfold star, and an ambient fog layer.
- Added twelve CSS embers with varied paths, sizes, timing, and delays.
- Added a timeout-specific amber rune/medallion treatment.
- Preserved the existing CMY-ring image as a dimmed, slowly counter-rotating
  background rather than removing the established splash asset.
- Disabled all new animation and removed embers under
  `prefers-reduced-motion`.

## Verification

- The splash was rendered in Chromium at native 720×1280.
- `XYθ` measured `108 px` in a `291 px` central medallion within a `560 px`
  sigil stage.
- The outer ring reported the `ashen-orbit` animation, the core reported
  `ashen-core-pulse`, twelve ember elements loaded, and the rune color resolved
  to Ashen red.
- The document remained exactly 720 px wide with no page-level horizontal
  overflow.
- Static HMI tests were extended to require the rune-ring/core markup, the three
  principal keyframes, and the reduced-motion rule.
- The final release `b62c8c8b-20261213044839` deployed successfully with
  `4003d74d-20261213044540` retained for rollback. The live touch HMI rendered
  the XYθ medallion and animated rune field at native 720×1280 with no browser
  console errors.

## Struggles and rejected approaches

- Using an animated bitmap or recognizable Diablo animation was rejected in
  favor of an original vector/CSS sigil.
- Making the outer rings the brightest element was rejected. XYθ remains the
  largest and highest-contrast centerpiece while the rings provide secondary
  motion.
- A continuously accelerated/decaying animation was rejected because the splash
  can also represent an indefinite inactivity timeout; the loop is designed to
  remain calm after the first entrance.

## Risks and follow-up

- The remote deployed Chromium render passed, but physical GPU/CPU load,
  thermal behavior, and perceived motion still require on-device observation.
- The timeout variant shares the same animation loop and changes only its
  accent colors; reduced-motion behavior is the accessibility fallback.
- Physical-display brightness and perceived motion remain owner review items.

## Files

- `hmi/index.html`: inline rune-ring SVG, XYθ core, and ember layer.
- `hmi/ashen-theme.css`: startup/timeout keyframes, medallion treatment, fog,
  runes, and reduced-motion handling.
- `hmi/tests/test_monitor_proxy.py`: splash animation contract coverage.
- `hmi/README.md`: current splash behavior.
