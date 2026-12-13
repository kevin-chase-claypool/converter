# ADR-033: Adopt Ashen Covenant as the production HMI visual theme

## Status

Accepted — 2026-12-12.

## Context

The owner reviewed multiple touch and browser UI directions for the 720×1280
Raspberry Pi Touch Display 2 and wide browser console. The selected Ashen
Covenant direction uses a pure-black medieval visual language, Cinzel
typography, red/gold accents, and original carved-stone borders.

The deployed HMI already contains 16 touch views, five browser sections,
persistent feed/transport controls, sender monitoring, registration plans,
inspection workflows, Pi settings, network information, confirmations, splash
handling, and demo/offline safety states. A visual replacement must not remove
or weaken any of those interfaces.

## Decision

Use Ashen Covenant as the production visual theme for both browser surfaces.

- Keep the existing HTML structure, route inventory, application state, safety
  gates, command availability, and panel data.
- Apply the theme as dedicated CSS layers:
  `hmi/ashen-theme.css` for shared/touch styling and
  `hmi/desktop/ashen-desktop.css` for the wide browser console.
- Use pure black backgrounds, ivory body text, gold headings and focus states,
  red primary/brand accents, green Start/healthy states, amber Hold/warning
  states, and red Stop/danger states.
- Use the SIL OFL Cinzel local font for display typography and Palatino-family
  fallbacks for body copy.
- Use an original transparent-centre SVG stone border with no copied Diablo
  texture, screenshot, logo, or proprietary Exocet font.
- Serve local font and SVG assets only through the existing allowlisted HMI
  server and package them in the checksummed HMI OTA bundle.
- Render G-code path previews with the same black/gold/red visual language.

## Consequences

- Every HMI OTA must include the theme CSS, font, OFL license, and stone asset.
- The server must return a valid `font/ttf` MIME type because responses use
  `X-Content-Type-Options: nosniff`.
- Future navigation or feature changes must update the explicit 16-view touch
  and five-section desktop smoke inventories.
- The theme remains presentation-only and does not grant hardware authority.
- Physical contrast, touch comfort, and arm's-length readability still require
  on-device review.
