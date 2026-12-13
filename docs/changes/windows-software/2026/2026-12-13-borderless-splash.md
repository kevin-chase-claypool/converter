---
id: WSW-20261213-006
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
  - borderless
  - reduced-motion
related:
  - WSW-20261213-004
  - WSW-20261213-005
  - ADR-033
  - hmi/README.md
---

# Make the splash and timeout screen borderless

## Summary

Removed the stone frame and all flame-border elements from startup and
inactivity. The XYθ medallion, rune field, branding, and status content now
float directly over the full-screen black/ember background.

## Reason

Owner review rejected both the moving-glow and discrete flame-border attempts.
The requested direction is a simpler borderless splash/timeout composition.

## Implementation

- Removed the 24 border-flame elements from splash markup.
- Removed all flame color variables, clipped flame shapes, placement rules,
  sway/skew animation, and reduced-motion references.
- Removed the stone border image and border width from `.splash-content`.
- Changed splash content to transparent, borderless layout padding.
- Retained the XYθ centerpiece, counter-rotating rune rings, ambient fog, and
  rising embers.
- Kept all prior breathing removal: medallion, runes, title, divider, and hint
  remain steady.

## Verification

- Static tests require exactly 12 background embers and no border-flame markup.
- Static tests reject border-flame CSS/keyframes and verify transparent,
  borderless splash content.
- Both smoke suites and `20/20` HMI Python tests pass.
- Native Chromium reports `0 px` splash border, no border image, transparent
  content background, zero flame elements, 12 background embers, no
  medallion/rune animation, a 720 px document width, and no console errors.
- Existing startup/timeout timing, touch dismissal, reduced motion, and content
  semantics remain unchanged.
- Deployed release `c5019252-dirty-20261213135801` retained
  `57d21117-20261213134926` for rollback. Archive SHA-256:
  `abc25d8110315ee60798ec8db47efd6dd1190245de732db25ce76646a42bfc27`.
- The release ID carries `dirty` only because unrelated untracked workspace
  items `G-code`, `host`, and `ioSender` were deliberately left untouched.
  Those paths are outside the HMI bundle and were not packaged.
- Live tailnet rendering confirms zero border, no border image, transparent
  splash content, zero flame elements, 12 embers, fixed medallion/runes, active
  services, and no browser console errors.

## Struggles and rejected approaches

- Moving conic gradients read as a glow.
- Discrete clipped flame tongues read as floating torches rather than a
  borderless composition.
- Keeping the stone frame while removing flames still left a visible card-like
  boundary, so the frame was removed too.

## Risks and follow-up

- Borderless contrast and spacing passed remote deployed Chromium review but
  still require physical-display review.
- The timeout variant now differs by amber rune color rather than border color.

## Files

- `hmi/index.html`: flame-border markup removed.
- `hmi/theta-turnstone-theme.css`: borderless splash/timeout layout and dead
  flame CSS removal.
- `hmi/tests/test_monitor_proxy.py`: borderless/flame-removal contract.
- `hmi/README.md`, `ADR-033`: current splash behavior.
