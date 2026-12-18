---
id: RPSW-20261217-002
date: 2026-12-17
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
status: implemented
components:
  - hmi/mockup/mockup.css
  - hmi/mockup/README.md
tags:
  - raspberry-pi
  - hmi
  - mockup
  - wi-fi
  - keyboard
  - accessibility
  - contrast
related: []
---

# Increase HMI mockup keyboard contrast and key size

## Summary

The parallel HMI mockup's on-screen Wi-Fi password keyboard now uses larger
key labels and stronger contrast so its digits and letters are easier to read
on the 720×1280 portrait touch display. The surrounding password field,
keyboard tray, Show/Hide control, and keyboard action buttons received matching
contrast and size adjustments.

## Reason

The owner requested more contrast and larger key numbers and letters on the
on-screen keyboard after reviewing the Wi-Fi network sign-in flow.

## Implementation

- Raised regular keyboard keys from 38 px to 48 px minimum height and their
  labels from 11 px to 17 px bold; the number row is 18 px and uses a brighter
  warm-gold color.
- Changed keycaps to a lighter raised brown gradient with 2 px gold borders,
  bright off-white text, a text shadow, and stronger hover and active states.
- Strengthened the keyboard tray, password display, Show/Hide toggle, and
  Space/Backspace/Clear controls with brighter borders and larger targets.
- Kept the compact narrow-screen override legible by raising keys there from
  34 px / 9 px text to 44 px / 14–15 px text.

The change is confined to the local mockup under `hmi/mockup/`; production HMI
assets were not modified.

## Verification

- Headless Chromium at the target portrait viewport opened
  **Home → System → Wi-Fi row → ShopMesh**, entered an 8-character mock
  password, and captured the rendered keyboard for visual inspection.
- Measured the regular keycap at 56×48 px with a computed 18 px bold number-row
  label, 2 px `rgb(138, 114, 68)` border, and `rgb(255, 230, 160)` text.
- The minimum calculated number-label contrast is 11.18:1 against the lighter
  top gradient stop and 15.06:1 against the darker bottom stop.
- Keyboard action targets render at 48 px tall, Connect and Cancel remain
  visible inside the 720×1280 layout, and the page has no horizontal overflow.
- `node --check hmi/mockup/app.js`, `git diff --check`, and the repository
  documentation index checks passed.

## Struggles and rejected approaches

None.

## Risks and follow-up

This was verified in a desktop Chromium viewport rather than on the physical
Pi touch panel. Confirm legibility and fingertip targeting on the actual
display before promoting the styling into the production HMI.

## Files

- `hmi/mockup/mockup.css`: larger, higher-contrast password keyboard styling.
- `hmi/mockup/README.md`: records the updated keyboard legibility.
