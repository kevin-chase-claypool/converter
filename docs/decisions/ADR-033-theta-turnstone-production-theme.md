# ADR-033: Adopt Theta Turnstone as the production HMI visual theme

## Status

Accepted — 2026-12-12. Renamed — 2026-12-13.

## Context

The owner reviewed multiple touch and browser UI directions for the 720×1280
Raspberry Pi Touch Display 2 and wide browser console. The approved direction
uses a pure-black medieval visual language, Cinzel typography, red/gold accents,
and original carved-stone borders. It was initially named Ashen Covenant, then
renamed **Theta Turnstone** after owner review as a more equipment-like title.
The visual design and interaction model did not change.

The deployed HMI already contains 16 touch views, five browser sections,
persistent feed/transport controls, sender monitoring, registration plans,
inspection workflows, Pi settings, network information, confirmations, splash
handling, and demo/offline safety states. A visual replacement must not remove
or weaken any of those interfaces.

## Decision

Use Theta Turnstone as the production visual theme for both browser surfaces.

- Keep the existing HTML structure, route inventory, application state, safety
  gates, command availability, and panel data.
- Apply the theme as dedicated CSS layers:
  `hmi/theta-turnstone-theme.css` for shared/touch styling and
  `hmi/desktop/theta-turnstone-desktop.css` for the wide browser console.
- Use pure black backgrounds, ivory body text, gold headings and focus states,
  red primary/brand accents, green Start/healthy states, amber Hold/warning
  states, and red Stop/danger states.
- Use the SIL OFL Cinzel local font for display typography and Palatino-family
  fallbacks for body copy.
- Use an original transparent-centre SVG stone border with no copied Diablo
  texture, screenshot, logo, or proprietary Exocet font.
- Use an original OFL-derived Turnstone Cinzel font whose uppercase O and
  lowercase o glyphs contain a crossbar. Keep ordinary O/o characters in HTML
  so the accessible name, browser title, documentation spelling, filenames,
  searching, and technical text remain correct.
- Keep the current theme names in code and assets aligned to Theta Turnstone;
  historical Ashen Covenant names remain only in dated change records and Git
  history.
- Serve local font and SVG assets only through the existing allowlisted HMI
  server and package them in the checksummed HMI OTA bundle.
- Render G-code path previews with the same black/gold/red visual language.
- Keep the splash medallion, rune opacity, title glow, and hint opacity steady.
  Keep the splash and timeout screen borderless. Use only slow ring rotation,
  drifting fog, and rising embers for motion rather than scale/opacity
  breathing, framing, or flame decoration.

## Consequences

- Every HMI OTA must include the theme CSS, font, OFL license, and stone asset.
- The server must return a valid `font/ttf` MIME type because responses use
  `X-Content-Type-Options: nosniff`.
- Future navigation or feature changes must update the explicit 16-view touch
  and five-section desktop smoke inventories.
- The theme remains presentation-only and does not grant hardware authority.
- Physical contrast, touch comfort, and arm's-length readability still require
  on-device review.
