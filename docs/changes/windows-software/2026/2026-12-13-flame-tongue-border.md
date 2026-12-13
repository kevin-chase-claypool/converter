---
id: WSW-20261213-005
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi
  - splash
  - timeout
  - theta-turnstone
tags:
  - ui
  - animation
  - splash
  - inactivity-timeout
  - flame
  - border
  - flame-tongues
  - reduced-motion
related:
  - WSW-20261213-004
  - ADR-033
  - hmi/README.md
---

# Replace the splash glow with discrete flame tongues

## Summary

Replaced the moving conic-gradient glow from the previous splash attempt with
24 discrete clipped flame tongues around the stone frame: seven along the top,
seven along the bottom, and five on each side.

Each flame has a fixed base position and independently sways/skews on a slow
cycle. The medallion and rune geometry remain steady.

## Reason

Owner review confirmed that the flowing gradient read as a moving glow rather
than a flame border. The requested effect needs recognizable fire tongues.

## Implementation

- Added 24 flame elements to the splash markup.
- Clipped each flame from a gold/orange/red radial gradient.
- Positioned seven tongues on the top edge, seven on the bottom, and five along
  each side, with each flame base seated directly against the stone frame.
- Added 7.8–10.8 second independent horizontal sway/skew animations with varied
  delays.
- Kept flame bases fixed to the stone frame; no scale or opacity animation.
- Removed the conic-gradient custom-angle border and its registered custom
  property.
- Added amber flame variables for inactivity and reduced-motion handling for
  every flame tongue.

## Verification

- Static tests require exactly 24 border-flame elements, the slow
  `turnstone-border-flame` keyframe, and reduced-motion coverage.
- Static tests reject the removed core-pulse and ward-breathe keyframes.
- Both smoke suites and `20/20` HMI Python tests pass.
- Native Chromium reports 24 flaming elements, the medallion and rune field with
  no animation, a 720 px document width, no console errors, and visible
  flame-tongue bases seated on all four sides of the stone frame.

## Struggles and rejected approaches

- The first implementation used moving conic gradients and was rejected as a
  glow rather than a flame border.
- Rotating a rectangular pseudo-element was rejected because it moves the frame
  geometry.
- Bitmap flame textures were rejected because of licensing, scaling, and Pi
  performance concerns.

## Risks and follow-up

- Flame density, color balance, and perceived speed require deployed Chromium
  and physical-display review.
- The same flame geometry and timing apply to the amber timeout variant.

## Files

- `hmi/index.html`: 24 border-flame elements.
- `hmi/theta-turnstone-theme.css`: clipped flame gradients, placement, slow
  sway/skew animation, amber palette, and reduced-motion behavior.
- `hmi/tests/test_monitor_proxy.py`: flame-count and animation contract.
- `hmi/README.md`, `ADR-033`: current splash behavior.
