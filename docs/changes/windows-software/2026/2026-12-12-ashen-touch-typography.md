---
id: WSW-20261212-011
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi-prototype
  - ashen-covenant
  - aegis-synthesis
tags:
  - ui-prototype
  - touchscreen
  - 720x1280
  - typography
  - readability
  - native-scale
  - navigation
  - ashen-covenant
related:
  - hmi/prototype/README.md
  - docs/research/2026-11-11-portrait-hmi-design-handoff.md
---

# Enlarge Ashen Covenant touchscreen typography

## Summary

Raised the `S` and `T` 720×1280 touch views to operator-readable type sizes,
fixed the sixth navigation destination so Settings is directly reachable, and
stopped the browser prototype from shrinking the native HMI frame on normal
laptop widths.

The desktop layouts were not restyled. This remains a throwaway prototype and
has not been promoted to production HMI code or deployed to the Pi.

## Reason

Owner review of Ashen Covenant found much of the touch copy too small for the
7-inch panel. The prototype compounded that problem by scaling the entire
720×1280 frame down to fit the browser window, making already-small CSS sizes
appear smaller than they would on the physical HMI.

## Implementation

- Established a 12 px minimum for supporting touch labels.
- Raised operational body/data copy to 15–17 px, controls to 14–16 px, and
  primary headings to 22–33 px.
- Rebalanced the top bar, work area, transport deck, and navigation rows so the
  larger type does not compress the main content.
- Allowed card headers and page headers to wrap rather than clipping long status
  chips or descriptions.
- Replaced the five-item touch navigation with six direct destinations:
  Home, Run, Register, Inspect, Tools, and Settings. Camera remains reachable
  from the Home workflow tiles.
- Rendered the touch frame at native 1:1 size when the browser is at least
  720 CSS pixels wide; the page scrolls vertically instead of shrinking it.
  Narrower windows still scale to avoid horizontal cropping.

## Verification

- The inline JavaScript compiled with Node's VM parser.
- `git diff --check` passed.
- A native 720×1280 browser render was inspected on Overview and Settings.
- Browser checks covered Overview, Run, Register, Inspect, Camera, Tools, and
  Settings.
- Final computed touch text minimum was 12 px with no text below 12 px.
- The touch work area retained equal client and scroll widths, with no
  horizontal page overflow.
- Six navigation buttons remained within the 720 px frame.
- The only intrinsic overflow found was the intentionally oversized rotary-ring
  and phase connector decorations.

## Struggles and rejected approaches

- Increasing CSS sizes alone was insufficient because the laptop preview scaled
  the complete frame to roughly two-thirds size.
- Keeping the full frame visible by downscaling was rejected because it makes a
  visual-size review misleading for a physical 210 PPI display.
- Reducing content density by deleting operational data was rejected. Vertical
  scrolling inside the fixed HMI region preserves the complete workflow.

## Risks and follow-up

- The denser screens now require additional vertical scrolling.
- Final arm's-length readability still requires review on the physical Touch
  Display 2.
- Ashen Covenant remains prototype code; promotion into the production HMI,
  desktop console, tests, documentation, OTA bundle, and live kiosk is a
  separate milestone.

## Files

- `hmi/prototype/ui-directions.html`: native touch typography, wrapping,
  six-destination navigation, and 1:1 preview behavior.
- `hmi/prototype/README.md`: current prototype display and readability contract.
- `docs/project/ENGINEERING_LOG.md`: implementation and verification record.
