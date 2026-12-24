---
id: WSW-20261224-002
date: 2026-12-24
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/desktop/desktop.css
  - hmi/desktop/index.html
  - hmi/tests/desktop_smoke.cjs
tags:
  - hmi
  - desktop
  - live-plasma
  - camera
  - responsive-layout
  - css
  - converter-v2
  - embedded-hmi
related:
  - WSW-20261224-001
  - WSW-20261222-028
---

# Size live plasma and machine camera as equal responsive monitor stages

## Summary

On the desktop console, the **Live monitor preview** plasma stage and the
**Machine camera** stage now fill the available width together and always have
the same displayed width and height. In Converter V2's embedded read-only
Device monitor their two cards are also identical in total size. Previously the
plasma stage stopped growing at 620 px wide while the camera stage filled the
card, and the two stages had different aspect ratios.

## Reason

The embedded monitor showed a small live-plasma panel stranded at the left of
a full-width card, followed by a much larger 16:9 camera panel. The operator
asked for both views to resize with the window and remain equally sized. A
fixed pixel cap and separate aspect ratios cannot satisfy that at different
window widths.

## Implementation

- `hmi/desktop/desktop.css` defines one shared
  `--desktop-monitor-aspect: 320 / 220` value. Both `.job-preview.live-preview`
  and `.camera-stage` use `width: 100%` with that shared aspect ratio, so equal
  available card widths produce equal stage widths and heights at every window
  size.
- Removed the live plasma stage's inherited 620 px maximum by giving its live
  class `width: 100%`. Static job-preview thumbnails keep their existing
  sizing.
- The rotated camera frame is 1.6:1 after turning, wider than the shared
  monitor stage. `.camera-stage .camera-feed` now uses
  `width: min(100cqh, 62.5cqw)`, which fits the whole frame by both stage
  dimensions. In the shared 320:220 stage the picture fills the width with
  narrow black bars above and below instead of clipping the sides.
- Changed the plasma WebGL overlay selector from `.plasma-preview .plasma-webgl`
  to `.live-preview > .plasma-webgl`. The canvas is a sibling of the
  `.plasma-preview` SVG rather than a descendant, so the old selector never
  matched and the 320×220 canvas sat unstyled below the SVG. It is now an
  absolute `inset: 0` layer at 100% width and height that scales with the
  responsive plasma stage. Touch HMI styles were not changed.
- `hmi/desktop/index.html` advances the desktop stylesheet cache key to
  `20261224-equal-monitor-stages`.

## Verification

- `node hmi/tests/desktop_smoke.cjs` passed. The smoke test asserts the shared
  aspect variable, full-width live plasma sizing, the same ratio on the camera
  stage, the two-dimension camera fit, and the full-size WebGL overlay.
- Static files were installed to `/home/rpi/xytheta-hmi/desktop/` as
  `root:root 0644`; no service restart was required. Final installed SHA-256:
  `desktop.css`
  `b4f2f8be434396d1d5212fb252a2e15a29001e596689c0d0ffe9a2a388078c83`,
  `index.html`
  `3bd4536604639b82249e1a38a681b41d50c3a635254792995955e7bf99ff2be8`.
  These match the committed worktree files. The previous files are backed up
  in `/var/backups/xytheta-hmi-equal-monitor-stages-20261224T212906Z/`.
- A live headless-Chromium render of
  `https://rpi4-hmi.tail9c7564.ts.net/desktop/?embed=monitor&verify=equal-stages`
  requested `desktop.css?v=20261224-equal-monitor-stages`, with no injected
  test styles, and streamed 800×1280 camera frames. Measured live stages:

  | Browser viewport | Live plasma stage | Machine camera stage | Camera picture | Cards equal |
  |---|---|---|---|---|
  | 1440×1100 | 1304×896.5 px | 1304×896.5 px | 1302×813.75 px | Yes |
  | 1000×900 | 864×594 px | 864×594 px | 862×538.75 px | Yes |
  | 900×800 | 772×530.75 px | 772×530.75 px | 770×481.25 px | Yes |
  | 700×800 | 572×393.25 px | 572×393.25 px | 570×356.25 px | Yes |
  | 640×800 | 554×380.875 px | 554×380.875 px | 552×345 px | Yes |
  | 480×800 | 394×270.875 px | 394×270.875 px | 392×245 px | Yes |

  The camera picture stayed fully inside its stage at every width with no
  clipping. The WebGL canvas rect matched the SVG rect exactly at every width
  (for example 1300×892.5 px at 1440), with computed `position: absolute` and
  `z-index: 2`. The full screenshot showed both responsive cards filling the
  monitor width with the plasma preview sharp and the landscape camera frame
  complete.
- Full `/desktop/` mode was also checked at 1440×1100: both stages measured
  1054×724.625 px. Its Current print card is taller than the camera card
  because it also contains operator controls, progress, and metrics; the two
  media stages themselves remain equal. No motion or camera setting changed.

## Struggles and rejected approaches

- Keeping the live preview at 320:220 but only removing its 620 px cap made it
  responsive but left it taller than the 16:9 camera stage. Keeping 16:9 for
  both would force the natively 320×220 plasma SVG into wide letterboxing and
  shrink its visible drawing. One shared 320:220 stage keeps the plasma drawing
  edge-to-edge and costs only narrow top/bottom bars for the wider camera
  frame.
- Cropping the rotated camera image to fill 320:220 was rejected because the
  camera monitors the bed and artwork; the complete field of view must remain
  visible.
- Leaving the WebGL layer on the old descendant selector would have scaled only
  the SVG and left the plasma glow/cross overlay detached from the resized
  stage. Live computed-style inspection confirmed the sibling canvas now fills
  the same rectangle.

## Risks and follow-up

- Because both stages preserve the plasma's 320:220 ratio, a wide maximized
  window makes the stacked monitor tall and scrollable. This is the direct
  tradeoff of keeping both views equally sized, full-width, and uncropped.
- The plasma SVG and WebGL canvas scale with CSS; the renderer still uses its
  bounded 320×220-times-pixel-ratio backing buffer. The glow remains
  deliberately soft when enlarged, and no frame-rate regression was measured.
- An already-open embedded monitor keeps its old stylesheet until reopened or
  reloaded, when the new cache key above requests this layout.
- The shared touch HMI stylesheet still contains the older
  `.plasma-preview .plasma-webgl` selector. The desktop monitor is fixed here;
  the phone/touch surface needs its own visual check before changing it.

## Files

- `hmi/desktop/desktop.css`: shared responsive aspect, full-width live plasma,
  camera two-dimension fit, and correctly anchored plasma WebGL overlay.
- `hmi/desktop/index.html`: desktop stylesheet cache key for the new layout.
- `hmi/tests/desktop_smoke.cjs`: CSS contract checks for equal responsive
  monitor stages.
- `hmi/README.md`: current-state desktop monitor sizing behavior.
- `docs/project/ENGINEERING_LOG.md`: live measurements and deployment evidence.
