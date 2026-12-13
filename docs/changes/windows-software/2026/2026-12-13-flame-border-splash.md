---
id: WSW-20261213-004
date: 2026-12-13
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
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
  - reduced-motion
related:
  - WSW-20261212-014
  - WSW-20261213-003
  - ADR-033
  - hmi/README.md
---

# Replace splash breathing with a slow flame border

## Summary

Removed the breathing scale/opacity effects from the splash and inactivity
screen. The XYθ medallion, rune opacity, title glow, divider, and hint text now
hold steady.

The new motion is a slow fire gradient flowing around the splash's stone frame,
with the existing counter-rotating rings, drifting fog, and rising embers.

## Reason

Owner review disliked the breathing presentation. They requested a live, slow
flame animation around the border instead.

## Implementation

- Removed medallion pulse, halo expansion, core flare, rune ignition/flicker,
  title glow, divider shimmer, and hint pulse animations.
- Added registered custom angle `--turnstone-flame-angle` and two masked
  pseudo-element border rings around the splash content.
- Animated soft and sharp conic fire gradients at different slow speeds. Geometry
  remains fixed; only the gradient angle changes.
- Changed fog animation from scale/opacity breathing to slow translation.
- Reduced ember brightness flicker from `0.7–1.55` at `0.7 s` to a gentler
  `0.82–1.22` at `1.8 s`.
- Added amber flame variables for the inactivity variant.
- Extended reduced-motion handling to cover both flame-border pseudo-elements.

## Verification

- Static tests require the flame-angle property, soft/sharp flame keyframes,
  masked splash pseudo-elements, and reduced-motion coverage.
- Static tests reject the removed core-pulse and ward-breathe keyframes.
- Chromium at native 720×1280 reports no animation on the medallion, runes, or
  ward ticks; the soft and sharp border layers report the flame animations.
- Full-frame captures 1.8 seconds apart show the flame colors travelling around
  the stone frame while the medallion and rune geometry remain fixed.
- Splash markup and all existing startup/timeout behavior remain unchanged, with
  no browser console errors.
- Clean release `2f2cf6e5-20261213134037` activated with
  `1cfa74db-20261213133355` retained for rollback. Archive SHA-256:
  `cbd34f4ed27d5234ed98f394d18cb4ea945db3073b0a33b90afe29b120a5d2ce`.
- Live tailnet captures 1.8 seconds apart show the flame border moving around a
  fixed medallion. HMI, settings, kiosk, and sender services remained active
  with no browser console errors.

## Struggles and rejected approaches

- Rotating the rectangular pseudo-element itself was rejected because it would
  rotate the border geometry away from the stone frame.
- Animating opacity or scale was rejected as another breathing effect.
- A bitmap fire texture was rejected because it would add licensing, scaling,
  and high-Pi-load concerns.

## Risks and follow-up

- Blurred fire pseudo-elements passed remote deployed Chromium review but still
  require physical-display performance review.
- The amber timeout palette shares the same mechanics as the red startup border.

## Files

- `hmi/theta-turnstone-theme.css`: steady core/runes, flame border, fog, and
  reduced-motion behavior.
- `hmi/tests/test_monitor_proxy.py`: flame/no-breathing contract.
- `hmi/README.md`, `ADR-033`: current splash behavior.
