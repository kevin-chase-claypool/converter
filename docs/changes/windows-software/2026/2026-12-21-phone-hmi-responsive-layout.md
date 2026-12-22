---
id: WSW-20261221-021
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/styles.css
  - hmi/theta-turnstone-theme.css
tags:
  - converter-v2
  - hmi
  - phone
  - responsive
  - mobile-browser
  - tailscale
related:
  - WSW-20261221-017
  - WSW-20261221-020
  - hmi/README.md
---

# Fit the touch HMI to narrow phone viewports

## Summary

The Tailscale touch HMI now has a phone-specific responsive layout that fills
the browser viewport and keeps all five DRO axes and all three transport
buttons on-screen. The live physical kiosk remains on its 720×1280 layout.

## Reason

Phone review showed a tiny, horizontally cropped kiosk layout with black side
margins. The 720×1280 UI's wide nowrap status badge and dense fixed sizing made
the mobile browser shrink a viewport that still looked like the panel UI.

## Implementation

- Added a `max-width:600px` phone breakpoint in `styles.css` and the Turnstone
  theme. It uses five small border columns, five compact DRO axes, tighter card
  padding, wrapped split headings, and a phone-sized persisted transport deck.
- The phone app bar hides the secondary read-only badge while retaining the
  machine-state badge, clamped to `46vw` with ellipsis instead of allowing a
  long running-job label to force horizontal overflow.
- Transport feed controls now use `44px / 36px / flexible slider / 36px /
  43px` columns with 40px feed controls and three equal minimum-width action
  buttons so Start, Pause, and Stop remain visible and tappable.
- Added mobile text-size adjustment suppression to avoid browser font boosting
  after rotation or status text changes.
- The existing internal touch/wheel scrolling remains the only scroll path;
  document and visible scrollbar chrome stay hidden.

## Verification

- Native in-app browser viewport checks at **390×844**, **360×800**, and
  **320×700**:
  - `document.scrollWidth` equaled viewport width at every size;
  - all five DRO axes were present;
  - transport viewport and scroll widths matched;
  - Start/Pause/Stop remained inside the viewport at all three sizes;
  - the 320px check ended with the Stop button at x=307.
- Native 390×844 and 360×800 screenshots show the header, five-axis DRO,
  current-job card, scrolling content region, feed controls, and complete
  transport buttons without horizontal clipping.
- HMI CSS contract test asserts the phone breakpoint, compact badge rule, and
  narrow transport grid.
- This change is locally staged for the next HMI archive; no Pi file was
  changed.

## Struggles and rejected approaches

Using only the previous 460px breakpoint was rejected because it retained
desktop-density font sizes, large outer borders, a 90px minimum feed slider,
and the unclamped nowrap status badge. Forcing a fixed zoom or minimum scale
was rejected because it would clip controls or defeat accessibility zoom.

## Risks and follow-up

- The main content intentionally scrolls vertically on phones because the
  complete kiosk layout cannot fit a short portrait viewport while retaining
  readable controls; the transport deck stays fixed.
- Native screenshot review with a live authenticated SSE stream and a long
  `BUSY · Running …` badge should be repeated after the queued HMI OTA.
- The desktop `/desktop/` wide console and the physical 720×1280 kiosk are
  unchanged by this phone breakpoint.

## Files

- `hmi/styles.css`: phone grid, DRO, content, queue, app-bar, and transport
  sizing.
- `hmi/theta-turnstone-theme.css`: phone theme overrides for borders and
  readable control/type sizes.
- `hmi/tests/test_monitor_proxy.py`: CSS contract coverage.
