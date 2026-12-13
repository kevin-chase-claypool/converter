---
id: WSW-20261212-013
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi
  - desktop-console
  - ashen-covenant
  - gcode-preview
  - hmi-ota
tags:
  - ui
  - touchscreen
  - browser-console
  - ashen-covenant
  - stone-border
  - cinzel
  - feature-parity
  - font-mime
  - gcode-preview
  - ota
related:
  - ADR-033
  - hmi/README.md
---

> **Naming supersession (2026-12-13):** The theme was renamed to
> **Theta Turnstone**; see `WSW-20261213-001`. The record below retains the
> original implementation name.

# Promote Ashen Covenant into the production HMI

## Summary

Applied the selected Ashen Covenant visual theme to the production 720×1280
touch HMI and wide `/desktop/` browser console while preserving the complete
existing workflow.

The change adds original stone borders, the local SIL OFL Cinzel font, pure
black surfaces, red/gold accents, operator-scale touch typography, and a
matching dark G-code preview. It does not rename routes, remove panels, or
change motion authority.

## Reason

Owner review selected the Ashen Covenant direction from the interactive
prototypes. Production promotion required an implementation that changed the
visual language without losing the active UI's monitoring, registration,
camera, inspection, tools, profiles, diagnostics, network, Pi settings, power,
transport, or confirmation features.

## Implementation

- Added shared `ashen-theme.css` and desktop-specific `ashen-desktop.css` theme
  layers over the existing production layouts.
- Added the original transparent-centre `stone-frame.svg`; the touch shell uses
  a 12 px frame and cards/navigation use smaller carved borders.
- Added the local variable Cinzel font and its SIL Open Font License.
- Enforced pure black backgrounds with gold headings, ivory body text, and
  semantic green/amber/red safety colors.
- Increased touch operational copy and control sizing while retaining all 16
  routes and the persistent feed/transport deck.
- Updated the browser brand/title and splash copy to Ashen Covenant.
- Recolored sender G-code previews to a black field with gold drawing paths,
  subdued rapid lines, and a red bed-center mark.
- Extended the allowlisted static server for theme CSS and font formats and
  added explicit font MIME types for use with `nosniff`.
- Added the theme files and assets to the Windows OTA bundler and Pi installer
  required-file checks.
- Added an explicit feature inventory to the touch and desktop smoke suites.

## Verification

- Current baseline smoke suites passed before the theme work.
- The release solution built with zero warnings and zero errors; .NET tests
  passed `74/74`.
- Touch and desktop JavaScript syntax checks passed.
- Touch smoke passed and asserts exactly 16 views, four Home tiles, three tool
  groups, seven tool destinations, persistent transport/feed controls, network
  addresses, power controls, registration modes, demo lifecycle, and Back
  fallback.
- Desktop smoke passed and asserts exactly five sections and the presence of
  live metrics, current job, persisted history, browser policy, network,
  diagnostics, runtime, storage, integrity, support, camera, and read-only
  controls.
- HMI Python tests passed `18/18`, including theme CSS, Cinzel `font/ttf`, and
  stone SVG serving with the expected content types.
- Chromium rendered all 16 touch views at native 720×1280. There was no
  horizontal overflow, no clipped visible button, the font and stone asset
  loaded, and operational text minimum measured 12 px after the final jog-label
  correction.
- Chromium rendered all five desktop sections at 1280×900 with no horizontal
  content overflow or clipped visible controls.
- Live tailnet review found that the legacy `.network-block.ethernet` selector
  had higher specificity than the initial black override and retained its old
  light background. The production theme now explicitly covers that selector;
  the Wi-Fi and Ethernet blocks were rechecked as black with gold headings.
- Browser interaction verification passed Home → Run, feed increment/reset,
  Start, Pause/Resume, Stop confirmation/cancel, and the three-group/seven-link
  Tools hub.
- A clean OTA dry-run initially exposed that the root `ashen-theme.css` was
  checked as required but not copied into the bundle. After adding the explicit
  copy, a repeated dry-run produced a checksummed archive containing both theme
  CSS files, the font/OFL pair, and the stone SVG.
- The final clean release `b62c8c8b-20261213044839` activated with
  `4003d74d-20261213044540` retained for rollback. Archive SHA-256:
  `5faa6949860041da4ef0d8f6ad5e0f2056f1032b25b6c5882e589f100a521232`.
- Live tailnet checks returned active HMI/settings/kiosk services, the Ashen
  theme CSS at HTTP `200`, Wi-Fi `192.168.7.188/22`, Ethernet unavailable/no
  cable, and sender mode `mock` with `hasHardwareAuthority=false` and controller
  `Idle`. Touch and desktop Chromium rendered without console errors.

## Struggles and rejected approaches

- Copying the prototype HTML directly was rejected because it did not contain
  all production state, backend, settings, and safety behavior.
- Replacing the production navigation with the prototype's reduced layout was
  rejected because it would lose active views and controls.
- Served TTF files without an explicit MIME type would be unsafe/incorrect
  under `X-Content-Type-Options: nosniff`; the server now emits `font/ttf`.
- The first OTA dry-run found the missing root-theme copy before upload. This
  is why archive-content verification is part of the deployment gate.
- Bundling a bitmap texture or recognizable Diablo artwork was rejected in
  favor of an original scalable SVG and open-license font.

## Risks and follow-up

- Physical readability, stone-border contrast, and touch feel remain to be
  checked on the 7-inch display after deployment.
- The theme increases vertical content height on the Tools, Run, and Settings
  screens; scrolling remains available inside the fixed view while transport
  controls stay visible.
- Font rendering and `border-image` behavior passed in the deployed Pi
  Chromium release; final physical-display contrast remains an operator-review
  item.

## Files

- `hmi/ashen-theme.css`, `hmi/desktop/ashen-desktop.css`: production theme.
- `hmi/index.html`, `hmi/desktop/index.html`, `hmi/app.js`: theme/brand wiring.
- `hmi/assets/stone-frame.svg`: original stone border asset.
- `hmi/assets/Cinzel-VariableFont_wght.ttf`, `hmi/assets/OFL-Cinzel.txt`: font
  and license.
- `hmi/server.py`: allowlisted theme/font serving and MIME type.
- `hmi/tools/deploy-rpi4-hmi.ps1`,
  `hmi/deploy/install-hmi-release.sh`: OTA packaging requirements.
- `hmi/tests/smoke.cjs`, `hmi/tests/desktop_smoke.cjs`,
  `hmi/tests/test_monitor_proxy.py`: feature-parity and theme/asset checks.
- `v2/src/ConverterV2.Sender.Core/GCodePreviewRenderer.cs`: dark preview theme.
- `docs/decisions/ADR-033-ashen-covenant-production-theme.md`: lasting design
  decision.
